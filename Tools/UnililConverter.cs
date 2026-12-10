#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace nur_ieren.Unilil
{
    public enum BindingStatus { Direct, Renamed, Stepped, Unsupported, Kept }

    public sealed class BindingRecord
    {
        public string clip;
        public string path;
        public string sourceProperty;
        public string targetProperty;
        public string material;
        public BindingStatus status;
        public string note;
    }

    public static class UnililConverter
    {
        enum ResolveResult { NotMaterial, Missing, Ok }

        sealed class PlannedFloat { public EditorCurveBinding binding; public AnimationCurve curve; }
        sealed class PlannedObject { public EditorCurveBinding binding; public ObjectReferenceKeyframe[] keys; }

        sealed class ClipPlan
        {
            public AnimationClip source;
            public readonly List<PlannedFloat> floats = new List<PlannedFloat>();
            public readonly List<PlannedObject> objects = new List<PlannedObject>();
            public bool changed;
        }

        // Animator / VRC Avatar Descriptor の「Controllerが入っている場所」1つ分
        sealed class ControllerSlot
        {
            public string label;
            public RuntimeAnimatorController current;
            public AnimatorController original;   // 生成物なら元のController。そうでなければcurrentと同じ
            public Action<RuntimeAnimatorController> assign;
        }

        static readonly string[] DescriptorLayerFields = { "baseAnimationLayers", "specialAnimationLayers" };

        public static void DryRun(GameObject root) { Run(root, false); }
        public static void Convert(GameObject root) { Run(root, true); }

        static void Run(GameObject root, bool write)
        {
            if (root == null)
            {
                Notify("ヒエラルキーでアバターのルートを選択してください。");
                return;
            }
            if (EditorUtility.IsPersistent(root))
            {
                Notify("シーン上のアバターを選択してください（プロジェクト内のPrefabアセットは対象外です）。");
                return;
            }

            var profile = write ? LilToonRemapProfile.LoadOrCreateAsset() : LilToonRemapProfile.LoadOrDefault();
            try
            {
                RunInternal(root, write, profile);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Notify("処理中にエラーが発生しました。Consoleを確認してください。\n（Controllerは元の参照に戻してあります）\n" + e.Message);
            }
            finally
            {
                if (profile != null && !EditorUtility.IsPersistent(profile))
                {
                    UnityEngine.Object.DestroyImmediate(profile);
                }
            }
        }

        static void RunInternal(GameObject root, bool write, LilToonRemapProfile profile)
        {
            var outDir = UnililPaths.GeneratedRoot + "/" + AssetFolderUtility.SafeName(root.name);
            var warnings = new List<string>();
            var records = new List<BindingRecord>();

            foreach (var a in root.GetComponentsInChildren<Animator>(true))
            {
                if (a.gameObject == root) continue;
                warnings.Add("子オブジェクトのAnimatorは対象外: " + AnimationUtility.CalculateTransformPath(a.transform, root.transform));
            }

            // 1. Controllerの置き場所を集め、生成物なら元のControllerを特定する
            var slots = CollectSlots(root);
            var originals = new List<AnimatorController>();
            foreach (var slot in slots)
            {
                var cur = slot.current as AnimatorController;
                if (cur == null)
                {
                    warnings.Add("AnimatorController以外は対象外: " + slot.label + " (" + slot.current.name + ")");
                    continue;
                }

                var original = ResolveOriginal(cur, warnings);
                if (original == null) continue;

                slot.original = original;
                if (!originals.Contains(original)) originals.Add(original);
            }

            if (originals.Count == 0)
            {
                Notify("変換対象のAnimatorControllerが見つかりません。\n（Animatorの参照、またはVRC Avatar Descriptorのレイヤーを確認してください）");
                return;
            }

            // 2. 解析（この段階では何も書き込まない）
            var allClips = new HashSet<AnimationClip>();
            foreach (var original in originals) allClips.UnionWith(ClipsOfController(original));

            var plans = new Dictionary<AnimationClip, ClipPlan>();
            var changedClips = new HashSet<AnimationClip>();
            foreach (var clip in allClips)
            {
                var plan = BuildPlan(clip, root.transform, profile, records);
                plans[clip] = plan;
                if (plan.changed) changedClips.Add(clip);
            }

            var needCopy = originals.Where(o => ClipsOfController(o).Overlaps(changedClips)).ToList();
            var reportBody = BuildReport(root, write, outDir, originals, needCopy, allClips, changedClips, records, warnings);
            var summary = BuildSummary(allClips.Count, changedClips.Count, needCopy.Count, records, warnings);

            if (!write)
            {
                Debug.Log(reportBody);
                Notify(summary + "\n\n詳細はConsoleを確認してください。");
                return;
            }

            // 3. 変換
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("nur_ieren Unilil: Convert");
            int undoGroup = Undo.GetCurrentGroup();

            // 割り当てを変更したスロットを記録し、途中で失敗したら元の参照へ戻す
            var assignedSlots = new List<ControllerSlot>();
            void AssignTracked(ControllerSlot slot, RuntimeAnimatorController controller)
            {
                slot.assign(controller);
                if (!assignedSlots.Contains(slot)) assignedSlots.Add(slot);
            }

            try
            {
                // まず元のControllerへ戻す。以降で生成物を削除しても、参照が空にならない
                foreach (var slot in slots)
                {
                    if (slot.original != null && slot.current != slot.original) AssignTracked(slot, slot.original);
                }

                bool anyChanged = changedClips.Count > 0;
                var prepareError = PrepareOutputFolder(outDir, anyChanged, root.name);
                if (prepareError != null)
                {
                    Undo.CollapseUndoOperations(undoGroup);
                    Notify(prepareError + "\n" + outDir);
                    return;
                }

                if (!anyChanged)
                {
                    Undo.CollapseUndoOperations(undoGroup);
                    Debug.Log(reportBody);
                    Notify("変換が必要なバインディングはありませんでした。元のControllerを参照しています。");
                    return;
                }

                var manifest = new GeneratedAssetManifest
                {
                    sourceRoot = root.name,
                    generatedAt = DateTime.Now.ToString("s")
                };

                var clipMap = new Dictionary<AnimationClip, AnimationClip>();
                foreach (var clip in changedClips)
                {
                    clipMap[clip] = WriteClip(plans[clip], outDir, manifest);
                }

                var controllerMap = new Dictionary<AnimatorController, AnimatorController>();
                foreach (var original in needCopy)
                {
                    var copy = CopyController(original, outDir, clipMap, manifest);
                    if (copy != null) controllerMap[original] = copy;
                    else Debug.LogWarning("[nur_ieren] Controllerの複製に失敗: " + original.name);
                }

                // 4. 生成したControllerをシーンに割り当てる
                foreach (var slot in slots)
                {
                    if (slot.original != null && controllerMap.TryGetValue(slot.original, out var copy))
                    {
                        AssignTracked(slot, copy);
                    }
                }

                manifest.Write(outDir);
                File.WriteAllText(AssetFolderUtility.ToFullPath(outDir + "/Report.md"), reportBody, Encoding.UTF8);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
            catch
            {
                // 生成Controllerの割り当て後・manifest書き込み前に失敗しても、元の参照へ戻す
                foreach (var slot in assignedSlots)
                {
                    if (slot.original != null) slot.assign(slot.original);
                }
                Undo.CollapseUndoOperations(undoGroup);
                throw;
            }
            Undo.CollapseUndoOperations(undoGroup);

            Debug.Log(reportBody);
            Notify(summary + "\n\n出力先: " + outDir + "\n詳細はConsoleとReport.mdを確認してください。");
        }

        // ---------------------------------------------------------------- Controllerの置き場所

        // 注意: SDKのクラスは参照せず、型名とSerializedPropertyで扱う。
        // 'baseAnimationLayers' 'specialAnimationLayers' 'animatorController' はVRChat SDK 3.x系のフィールド名（要確認）。
        static List<ControllerSlot> CollectSlots(GameObject root)
        {
            var slots = new List<ControllerSlot>();

            var animator = root.GetComponent<Animator>();
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                slots.Add(new ControllerSlot
                {
                    label = "Animator",
                    current = animator.runtimeAnimatorController,
                    assign = c =>
                    {
                        Undo.RecordObject(animator, "nur_ieren: Animator Controller");
                        animator.runtimeAnimatorController = c;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
                    }
                });
            }

            foreach (var comp in root.GetComponents<Component>())
            {
                if (comp == null || comp.GetType().Name != "VRCAvatarDescriptor") continue;

                var so = new SerializedObject(comp);
                foreach (var field in DescriptorLayerFields)
                {
                    var layers = so.FindProperty(field);
                    if (layers == null || !layers.isArray) continue;

                    for (int i = 0; i < layers.arraySize; i++)
                    {
                        var slotProp = layers.GetArrayElementAtIndex(i).FindPropertyRelative("animatorController");
                        if (slotProp == null) continue;

                        var cur = slotProp.objectReferenceValue as RuntimeAnimatorController;
                        if (cur == null) continue;

                        var capturedComp = comp;
                        var capturedField = field;
                        var capturedIndex = i;
                        slots.Add(new ControllerSlot
                        {
                            label = "VRCAvatarDescriptor." + field + "[" + i + "]",
                            current = cur,
                            assign = c => AssignDescriptorSlot(capturedComp, capturedField, capturedIndex, c)
                        });
                    }
                }
            }

            return slots;
        }

        static void AssignDescriptorSlot(Component comp, string field, int index, RuntimeAnimatorController controller)
        {
            var so = new SerializedObject(comp);
            var layers = so.FindProperty(field);
            if (layers == null || index >= layers.arraySize) return;

            var slotProp = layers.GetArrayElementAtIndex(index).FindPropertyRelative("animatorController");
            if (slotProp == null) return;

            slotProp.objectReferenceValue = controller;
            so.ApplyModifiedProperties();   // SerializedObject経由なのでUndoに記録される
            PrefabUtility.RecordPrefabInstancePropertyModifications(comp);
        }

        static AnimatorController ResolveOriginal(AnimatorController current, List<string> warnings)
        {
            var path = AssetDatabase.GetAssetPath(current);
            if (!path.StartsWith(UnililPaths.GeneratedRoot + "/", StringComparison.Ordinal)) return current;

            // path = <GeneratedRoot>/<name>/Controllers/x.controller
            var controllersDir = Path.GetDirectoryName(path).Replace('\\', '/');
            var folder = Path.GetDirectoryName(controllersDir).Replace('\\', '/');

            var manifest = GeneratedAssetManifest.Read(folder);
            ManifestEntry entry = manifest != null
                ? manifest.entries.Find(e => e.kind == "controller" && e.generatedPath == path)
                : null;

            if (entry == null)
            {
                warnings.Add("生成物の元を特定できません: " + path);
                return null;
            }

            var original = AssetDatabase.LoadAssetAtPath<AnimatorController>(entry.originalPath);
            if (original == null) warnings.Add("元のControllerが見つかりません: " + entry.originalPath);
            return original;
        }

        // ---------------------------------------------------------------- 解析

        static ClipPlan BuildPlan(AnimationClip clip, Transform root, LilToonRemapProfile profile, List<BindingRecord> records)
        {
            var plan = new ClipPlan { source = clip };

            foreach (var b in AnimationUtility.GetCurveBindings(clip))
            {
                var curve = AnimationUtility.GetEditorCurve(clip, b);
                var rec = new BindingRecord
                {
                    clip = clip.name,
                    path = b.path,
                    sourceProperty = b.propertyName,
                    status = BindingStatus.Kept
                };
                var outBinding = b;
                var outCurve = curve;

                Material mat;
                string baseProp;
                string channel;
                var result = ResolveMaterialBinding(root, b, out mat, out baseProp, out channel);

                if (result == ResolveResult.NotMaterial)
                {
                    rec.note = "マテリアル以外のバインディング（変更なし）";
                }
                else if (result == ResolveResult.Missing)
                {
                    rec.status = BindingStatus.Unsupported;
                    rec.note = "Renderer / Material が見つからない（パスを確認）";
                }
                else if (!ShaderFamilyDetector.IsLilToonFamily(mat.shader))
                {
                    rec.material = mat.name;
                    rec.note = "lilToon系以外のマテリアル（対象外）";
                }
                else
                {
                    rec.material = mat.name;
                    var shader = mat.shader;
                    var entry = profile.Find(baseProp);

                    string target = null;
                    bool renamed = false;
                    if (entry != null && !string.IsNullOrEmpty(entry.target) && shader.FindPropertyIndex(entry.target) >= 0)
                    {
                        target = entry.target;
                        renamed = true;
                    }
                    else if (shader.FindPropertyIndex(baseProp) >= 0)
                    {
                        target = baseProp;
                    }

                    if (target == null)
                    {
                        rec.status = BindingStatus.Unsupported;
                        rec.note = "lilToon側に対応プロパティがない" + (entry != null ? "（" + entry.note + "）" : "");
                    }
                    else if (!ChannelFits(shader.GetPropertyType(shader.FindPropertyIndex(target)), channel))
                    {
                        rec.status = BindingStatus.Unsupported;
                        rec.note = "プロパティ型がチャンネル指定と合わない";
                    }
                    else
                    {
                        bool stepped = profile.IsStepped(baseProp) || profile.IsStepped(target);
                        if (stepped) outCurve = MakeStepped(curve);
                        if (renamed)
                        {
                            outBinding.propertyName = "material." + target + (channel.Length > 0 ? "." + channel : "");
                        }

                        rec.targetProperty = target;
                        rec.status = renamed ? BindingStatus.Renamed : stepped ? BindingStatus.Stepped : BindingStatus.Direct;

                        var notes = new List<string>();
                        if (renamed) notes.Add("名前を変換");
                        if (stepped) notes.Add("整数扱い（定数補間・四捨五入）");
                        if (!renamed && !stepped) notes.Add("存在を確認（機能は未確認）");
                        if (entry != null && !entry.verified) notes.Add("要検証: " + entry.note);
                        rec.note = string.Join(" / ", notes);

                        plan.changed |= renamed || stepped;
                    }
                }

                plan.floats.Add(new PlannedFloat { binding = outBinding, curve = outCurve });
                records.Add(rec);
            }

            foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(clip))
            {
                plan.objects.Add(new PlannedObject
                {
                    binding = b,
                    keys = AnimationUtility.GetObjectReferenceCurve(clip, b)
                });

                if (b.propertyName.StartsWith("m_Materials", StringComparison.Ordinal))
                {
                    records.Add(new BindingRecord
                    {
                        clip = clip.name,
                        path = b.path,
                        sourceProperty = b.propertyName,
                        status = BindingStatus.Kept,
                        note = "マテリアル差し替え（差し替え先のシェーダーは未確認・変更なし）"
                    });
                }
            }

            return plan;
        }

        static ResolveResult ResolveMaterialBinding(Transform root, EditorCurveBinding b, out Material mat, out string baseProp, out string channel)
        {
            mat = null;
            baseProp = null;
            channel = "";

            const string prefix = "material.";
            if (!b.propertyName.StartsWith(prefix, StringComparison.Ordinal) || b.type == null || !typeof(Renderer).IsAssignableFrom(b.type))
            {
                return ResolveResult.NotMaterial;
            }

            var rest = b.propertyName.Substring(prefix.Length);
            int dot = rest.LastIndexOf('.');
            if (dot > 0 && IsChannel(rest.Substring(dot + 1)))
            {
                channel = rest.Substring(dot + 1);
                rest = rest.Substring(0, dot);
            }
            baseProp = rest;

            // AnimationClipのパスは、Animatorのあるルートからの相対パス
            var t = string.IsNullOrEmpty(b.path) ? root : root.Find(b.path);
            var renderer = t != null ? t.GetComponent(b.type) as Renderer : null;
            if (renderer == null) return ResolveResult.Missing;

            // "material." 付きのカーブは、Rendererの最初のマテリアルに作用する想定
            var mats = renderer.sharedMaterials;
            if (mats == null || mats.Length == 0 || mats[0] == null) return ResolveResult.Missing;

            mat = mats[0];
            return ResolveResult.Ok;
        }

        static bool IsChannel(string s)
        {
            switch (s)
            {
                case "r": case "g": case "b": case "a":
                case "x": case "y": case "z": case "w":
                    return true;
                default:
                    return false;
            }
        }

        static bool ChannelFits(ShaderPropertyType type, string channel)
        {
            return channel.Length == 0 || type == ShaderPropertyType.Color || type == ShaderPropertyType.Vector;
        }

        static AnimationCurve MakeStepped(AnimationCurve src)
        {
            var keys = src.keys;
            for (int i = 0; i < keys.Length; i++)
            {
                keys[i].value = Mathf.Round(keys[i].value);
            }

            var curve = new AnimationCurve(keys) { preWrapMode = src.preWrapMode, postWrapMode = src.postWrapMode };
            for (int i = 0; i < curve.length; i++)
            {
                AnimationUtility.SetKeyBroken(curve, i, true);
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Constant);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Constant);
            }
            return curve;
        }

        // ---------------------------------------------------------------- 生成

        // 成功したらnull、失敗したら理由のメッセージを返す
        static string PrepareOutputFolder(string outDir, bool createSubFolders, string sourceRootName)
        {
            if (AssetDatabase.IsValidFolder(outDir))
            {
                var existing = GeneratedAssetManifest.Read(outDir);

                // manifestの無いフォルダ（手動で作ったもの）は消さない
                if (existing == null) return "既存フォルダが生成物ではないため中止しました（manifestがありません）:";

                // 同名アバター等で生成先が衝突した場合、別アバターの生成物を消さない
                if (existing.sourceRoot != sourceRootName)
                {
                    return "既存フォルダは別のアバター（" + existing.sourceRoot + "）の生成物のため中止しました:";
                }

                AssetDatabase.DeleteAsset(outDir);
                var full = AssetFolderUtility.ToFullPath(outDir);
                if (Directory.Exists(full))
                {
                    Directory.Delete(full, true);
                    AssetDatabase.Refresh();
                }
            }

            if (createSubFolders)
            {
                AssetFolderUtility.EnsureFolder(outDir + "/Clips");
                AssetFolderUtility.EnsureFolder(outDir + "/Controllers");
            }
            return null;
        }

        static AnimationClip WriteClip(ClipPlan plan, string outDir, GeneratedAssetManifest manifest)
        {
            var src = plan.source;
            var path = AssetDatabase.GenerateUniqueAssetPath(outDir + "/Clips/" + AssetFolderUtility.SafeName(src.name) + ".anim");

            var gen = new AnimationClip { frameRate = src.frameRate };
            AssetDatabase.CreateAsset(gen, path);

            gen.wrapMode = src.wrapMode;
            AnimationUtility.SetAnimationClipSettings(gen, AnimationUtility.GetAnimationClipSettings(src));
            AnimationUtility.SetAnimationEvents(gen, AnimationUtility.GetAnimationEvents(src));

            foreach (var f in plan.floats) AnimationUtility.SetEditorCurve(gen, f.binding, f.curve);
            foreach (var o in plan.objects) AnimationUtility.SetObjectReferenceCurve(gen, o.binding, o.keys);

            EditorUtility.SetDirty(gen);
            manifest.entries.Add(new ManifestEntry
            {
                kind = "clip",
                originalPath = AssetDatabase.GetAssetPath(src),
                generatedPath = path
            });
            return gen;
        }

        static AnimatorController CopyController(AnimatorController original, string outDir,
            Dictionary<AnimationClip, AnimationClip> clipMap, GeneratedAssetManifest manifest)
        {
            var src = AssetDatabase.GetAssetPath(original);
            var dst = AssetDatabase.GenerateUniqueAssetPath(outDir + "/Controllers/" + AssetFolderUtility.SafeName(original.name) + ".controller");
            if (!AssetDatabase.CopyAsset(src, dst)) return null;

            AssetDatabase.SaveAssets();
            var copy = AssetDatabase.LoadAssetAtPath<AnimatorController>(dst);
            if (copy == null) return null;

            // 複製側のStateとBlendTreeの参照だけを差し替える（元のControllerは変更しない）
            VisitControllerStates(copy, s => { s.motion = ReplaceMotion(s.motion, clipMap); });
            EditorUtility.SetDirty(copy);

            manifest.entries.Add(new ManifestEntry { kind = "controller", originalPath = src, generatedPath = dst });
            return copy;
        }

        static Motion ReplaceMotion(Motion m, Dictionary<AnimationClip, AnimationClip> map)
        {
            var clip = m as AnimationClip;
            if (clip != null)
            {
                AnimationClip next;
                return map.TryGetValue(clip, out next) ? next : clip;
            }

            var tree = m as BlendTree;
            if (tree != null)
            {
                var children = tree.children;
                for (int i = 0; i < children.Length; i++)
                {
                    children[i].motion = ReplaceMotion(children[i].motion, map);
                }
                tree.children = children;
                EditorUtility.SetDirty(tree);
                return tree;
            }

            return m;
        }

        // ---------------------------------------------------------------- Controller走査

        static void VisitStateMachine(AnimatorStateMachine sm, Action<AnimatorState> visit)
        {
            if (sm == null) return;
            foreach (var cs in sm.states)
            {
                if (cs.state != null) visit(cs.state);
            }
            foreach (var sub in sm.stateMachines)
            {
                VisitStateMachine(sub.stateMachine, visit);
            }
        }

        static void VisitControllerStates(AnimatorController c, Action<AnimatorState> visit)
        {
            foreach (var layer in c.layers)
            {
                VisitStateMachine(layer.stateMachine, visit);
            }
        }

        static HashSet<AnimationClip> ClipsOfController(AnimatorController c)
        {
            var set = new HashSet<AnimationClip>();
            VisitControllerStates(c, s => CollectClips(s.motion, set));
            return set;
        }

        static void CollectClips(Motion m, HashSet<AnimationClip> set)
        {
            var clip = m as AnimationClip;
            if (clip != null)
            {
                set.Add(clip);
                return;
            }

            var tree = m as BlendTree;
            if (tree != null)
            {
                foreach (var ch in tree.children) CollectClips(ch.motion, set);
            }
        }

        // ---------------------------------------------------------------- 報告

        static string BuildSummary(int clipCount, int changedCount, int copyCount, List<BindingRecord> records, List<string> warnings)
        {
            var sb = new StringBuilder();
            sb.AppendLine("解析したクリップ: " + clipCount + " / 変換されるクリップ: " + changedCount);
            sb.AppendLine("複製されるController: " + copyCount);
            sb.AppendLine("変換: " + records.Count(r => r.status == BindingStatus.Renamed || r.status == BindingStatus.Stepped)
                          + " / 対応不可: " + records.Count(r => r.status == BindingStatus.Unsupported)
                          + " / 要検証を含む: " + records.Count(r => r.note != null && r.note.Contains("要検証")));
            if (warnings.Count > 0) sb.AppendLine("警告: " + warnings.Count + "件");
            return sb.ToString().TrimEnd();
        }

        static string BuildReport(GameObject root, bool write, string outDir,
            List<AnimatorController> originals, List<AnimatorController> needCopy,
            HashSet<AnimationClip> allClips, HashSet<AnimationClip> changedClips,
            List<BindingRecord> records, List<string> warnings)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# nur_ieren Unilil 互換レポート: " + root.name);
            sb.AppendLine(write ? "モード: 変換（出力先 " + outDir + "）" : "モード: ドライラン（何も書き込んでいません）");
            sb.AppendLine("対象Controller: " + string.Join(", ", originals.Select(o => o.name)));
            sb.AppendLine("解析したクリップ: " + allClips.Count + " / 変換されるクリップ: " + changedClips.Count);
            sb.AppendLine("複製されるController: " + needCopy.Count);
            foreach (BindingStatus s in Enum.GetValues(typeof(BindingStatus)))
            {
                sb.AppendLine(s + ": " + records.Count(r => r.status == s));
            }

            if (warnings.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("## 警告");
                foreach (var w in warnings) sb.AppendLine("- " + w);
            }

            sb.AppendLine();
            sb.AppendLine("## バインディング");
            foreach (var r in records)
            {
                var p = string.IsNullOrEmpty(r.path) ? "(root)" : r.path;
                sb.Append("- [" + r.status + "] " + r.clip + " : " + p + "/" + r.sourceProperty);
                if (r.targetProperty != null) sb.Append(" -> " + r.targetProperty);
                if (r.material != null) sb.Append(" (material: " + r.material + ")");
                if (!string.IsNullOrEmpty(r.note)) sb.Append(" - " + r.note);
                sb.AppendLine();
            }
            return sb.ToString();
        }

        static void Notify(string message)
        {
            Debug.Log("[nur_ieren] " + message);
            EditorUtility.DisplayDialog("nur_ieren / Unilil", message, "OK");
        }
    }
}
#endif
