using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using nadena.dev.ndmf;
using nadena.dev.ndmf.animator;
using UnityEditor;
using UnityEngine;

namespace nur_ieren.Unilil.NDMF
{
    // アバター内のギミック（AnimationClip）が lilToon系マテリアルのプロパティを動かしているとき、
    // 同じ動きを「lilToon関連（派生）マテリアルを持つ他のRenderer」へも複製する。
    // シェーダーとマテリアルには触らず、ビルド用に複製されたクリップだけを書き換える。
    public class WidenLilToonTargetsPass : Pass<WidenLilToonTargetsPass>
    {
        public override string DisplayName => "Unilil: lilToon関連マテリアルへ拡張";

        sealed class TargetInfo
        {
            public Renderer renderer;
            public string path;
            public string excludeReason;
        }

        sealed class Addition
        {
            public VirtualClip clip;
            public EditorCurveBinding binding;
            public AnimationCurve curve;
            public string sourcePath;
            public string targetPath;
            public string baseProp;
            public string group;        // 拡張先 + プロパティ（チャンネルは含めない）
        }

        protected override void Execute(BuildContext context)
        {
            var components = context.AvatarRootObject.GetComponentsInChildren<UnililWidenTargets>(true);
            if (components.Length == 0) return;

            var settings = components[0];
            var log = new StringBuilder();
            log.AppendLine("[Unilil] lilToon関連マテリアルへの拡張レポート");
            try
            {
                if (components.Length > 1) log.AppendLine("警告: Unililが複数配置されています。最初の1つだけを使います。");
                Process(context, settings, log);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                log.AppendLine("エラー: " + e.Message + "（変更されるのはビルド用のコピーだけです）");
            }
            finally
            {
                Debug.Log(log.ToString());
                foreach (var c in components) UnityEngine.Object.DestroyImmediate(c);
            }
        }

        static void Process(BuildContext context, UnililWidenTargets settings, StringBuilder log)
        {
            var services = context.Extension<AnimatorServicesContext>();
            var remapper = services.ObjectPathRemapper;

            // 1. ビルド中の全クリップ
            var clips = new List<VirtualClip>();
            var seen = new HashSet<VirtualClip>();
            foreach (var controller in services.ControllerContext.GetAllControllers())
            {
                foreach (var node in controller.AllReachableNodes())
                {
                    var clip = node as VirtualClip;
                    if (clip != null && !clip.IsMarkerClip && seen.Add(clip)) clips.Add(clip);
                }
            }

            // 2. 拡張先の候補になるRenderer
            var targets = new List<TargetInfo>();
            foreach (var r in context.AvatarRootObject.GetComponentsInChildren<Renderer>(true))
            {
                var info = new TargetInfo { renderer = r, path = remapper.GetVirtualPathForObject(r.gameObject) };
                if (settings.excludeRenderers.Contains(r))
                {
                    info.excludeReason = "除外指定（Renderer）";
                }
                else if (r.sharedMaterials.Any(m => m != null && settings.excludeMaterials.Contains(m)))
                {
                    info.excludeReason = "除外指定のマテリアルを含む";
                }
                targets.Add(info);
            }

            // 3. 既にアニメーションされているマテリアルプロパティ（拡張前のスナップショット）
            var animated = new HashSet<string>();
            foreach (var clip in clips)
            {
                foreach (var b in clip.GetFloatCurveBindings())
                {
                    string p, c;
                    // チャンネル(.r .g ...)ではなくプロパティ単位で「既に制御されている」を判定する
                    if (TryParseMaterialBinding(b, out p, out c)) animated.Add(b.path + "|" + p);
                }
            }

            // 4. 計画
            var additions = new List<Addition>();
            var notes = new List<string>();
            var noted = new HashSet<string>();
            int sourceBindings = 0;

            foreach (var clip in clips)
            {
                foreach (var b in clip.GetFloatCurveBindings().ToList())
                {
                    string baseProp, channel;
                    if (!TryParseMaterialBinding(b, out baseProp, out channel)) continue;
                    if (settings.excludeProperties.Contains(baseProp)) continue;

                    var go = remapper.GetObjectForPath(b.path);
                    var source = go != null ? go.GetComponent(b.type) as Renderer : null;
                    if (source == null) continue;
                    if (IsUnderAny(source, settings.excludeSourceObjects)) continue;
                    if (!SourceIsBaseLilToon(source, baseProp, channel)) continue;

                    var curve = clip.GetFloatCurve(b);
                    if (curve == null) continue;
                    sourceBindings++;

                    foreach (var t in targets)
                    {
                        if (t.renderer == source) continue;

                        string reason;
                        if (!AcceptsTarget(t, baseProp, channel, settings.includeBaseLilToon, out reason))
                        {
                            AddNote(notes, noted, "[対象外] " + t.path + " / " + baseProp + " : " + reason, t.path + "|" + baseProp + "|x", reason);
                            continue;
                        }

                        if (animated.Contains(t.path + "|" + baseProp))
                        {
                            AddNote(notes, noted, "[スキップ] " + t.path + " / " + baseProp + " : 他のギミックが既に制御している", t.path + "|" + baseProp + "|animated", "x");
                            continue;
                        }

                        additions.Add(new Addition
                        {
                            clip = clip,
                            binding = new EditorCurveBinding
                            {
                                path = t.path,
                                type = t.renderer.GetType(),
                                propertyName = b.propertyName
                            },
                            curve = curve,
                            sourcePath = b.path,
                            targetPath = t.path,
                            baseProp = baseProp,
                            group = t.path + "|" + baseProp
                        });
                    }
                }
            }

            // 5. 競合: 同じ(拡張先, プロパティ)を別々の拡張元が取り合う場合は、どちらも適用しない。
            //    チャンネル(.r .g ...)ごとではなくプロパティ単位で落とす（色の一部だけが動くのを防ぐ）
            var conflictGroups = new HashSet<string>(
                additions.GroupBy(a => a.group)
                         .Where(g => g.Select(a => a.sourcePath).Distinct().Count() > 1)
                         .Select(g => g.Key));
            foreach (var group in conflictGroups)
            {
                var sources = additions.Where(a => a.group == group).Select(a => a.sourcePath).Distinct();
                notes.Add("[競合] " + group.Replace("|", " / ") + " : 複数の拡張元(" + string.Join(", ", sources) + ")が同じ対象を指しているため適用しません");
            }
            additions = additions.Where(a => !conflictGroups.Contains(a.group)).ToList();

            // 6. 適用（reportOnlyなら何もしない）
            bool apply = !settings.reportOnly;
            var applied = new List<Addition>();
            var failed = new List<Addition>();
            if (apply)
            {
                // クリップ単位で適用し、失敗したクリップは追加済み分を取り消して他のクリップを続ける。
                // 対象はビルド用に複製されたクリップ（VirtualClip）だけなので、取り消しも複製側に閉じる。
                foreach (var group in additions.GroupBy(a => a.clip))
                {
                    var appliedToClip = new List<Addition>();
                    try
                    {
                        foreach (var a in group)
                        {
                            a.clip.SetFloatCurve(a.binding, CopyCurve(a.curve));
                            appliedToClip.Add(a);
                        }
                        applied.AddRange(appliedToClip);
                    }
                    catch (Exception e)
                    {
                        foreach (var a in appliedToClip)
                        {
                            try { a.clip.SetFloatCurve(a.binding, null); }
                            catch { /* 取り消し自体が失敗しても、他のクリップの処理は続ける */ }
                        }
                        failed.AddRange(group);
                        notes.Add("[失敗] " + group.Key.Name + " : 適用中にエラー（" + e.Message + "）。このクリップへの追加は取り消しました");
                    }
                }
            }

            log.AppendLine("モード: " + (apply ? "適用" : "レポートのみ（クリップは変更していません）"));
            log.AppendLine("クリップ数: " + clips.Count + " / 拡張元バインディング: " + sourceBindings + " / " + (apply ? "追加" : "追加予定") + ": " + (apply ? applied.Count : additions.Count) + (failed.Count > 0 ? " / 失敗: " + failed.Count : ""));
            foreach (var a in (apply ? applied : additions))
            {
                log.AppendLine("[" + (apply ? "追加" : "追加予定") + "] " + a.clip.Name + " : " + a.sourcePath + " -> " + a.binding.path + " / " + a.binding.propertyName);
            }
            foreach (var n in notes) log.AppendLine(n);
        }

        static void AddNote(List<string> notes, HashSet<string> noted, string line, string dedupeKey, string reason)
        {
            if (reason == null) return;              // 無関係なRenderer（lilToon関連でない）は記録しない
            if (noted.Add(dedupeKey)) notes.Add(line);
        }

        // ---------------------------------------------------------------- 判定

        // 拡張元（= lilToon指定のギミック）: 動かされているプロパティを持つ、lilToon本体（ベース）のマテリアルがある。
        // 派生マテリアルを直接動かしているギミックは、すでに派生を意識したものなので拡張元にしない。
        static bool SourceIsBaseLilToon(Renderer source, string prop, string channel)
        {
            foreach (var m in source.sharedMaterials)
            {
                if (m == null || m.shader == null) continue;
                if (ShaderFamilyDetector.IsLilToonBase(m.shader) && SupportsBinding(m, prop, channel)) return true;
            }
            return false;
        }

        static bool IsUnderAny(Renderer r, List<GameObject> roots)
        {
            foreach (var root in roots)
            {
                if (root != null && r.transform.IsChildOf(root.transform)) return true;
            }
            return false;
        }

        // 拡張先: 関連する派生マテリアルがあり、同じアニメーションが効いて困るスロットがない
        // reason が null のときは「そもそも無関係」、それ以外は「関連するが対象外にした理由」
        static bool AcceptsTarget(TargetInfo t, string prop, string channel, bool includeBase, out string reason)
        {
            reason = null;
            bool anyDerived = false, anyBase = false, mixed = false;

            foreach (var m in t.renderer.sharedMaterials)
            {
                if (m == null || m.shader == null) continue;
                if (!SupportsBinding(m, prop, channel)) continue;   // このプロパティを持たないスロットには効かない

                if (!ShaderFamilyDetector.IsLilToonFamily(m.shader)) mixed = true;
                else if (ShaderFamilyDetector.IsLilToonBase(m.shader)) anyBase = true;
                else anyDerived = true;
            }

            if (!anyDerived && !(includeBase && anyBase)) return false;

            if (t.excludeReason != null) { reason = t.excludeReason; return false; }
            if (mixed) { reason = "lilToon以外のスロットにも作用してしまう"; return false; }
            return true;
        }

        static bool SupportsBinding(Material m, string prop, string channel)
        {
            var shader = m.shader;
            int index = shader.FindPropertyIndex(prop);
            if (index < 0) return false;
            if (channel.Length == 0) return true;

            var type = shader.GetPropertyType(index);
            return type == UnityEngine.Rendering.ShaderPropertyType.Color
                || type == UnityEngine.Rendering.ShaderPropertyType.Vector;
        }

        // "material.<プロパティ>[.チャンネル]" 形式のバインディングだけを扱う
        static bool TryParseMaterialBinding(EditorCurveBinding b, out string baseProp, out string channel)
        {
            baseProp = null;
            channel = "";

            if (b.type == null || !typeof(Renderer).IsAssignableFrom(b.type)) return false;

            const string prefix = "material.";
            if (!b.propertyName.StartsWith(prefix, StringComparison.Ordinal)) return false;

            var rest = b.propertyName.Substring(prefix.Length);
            int dot = rest.LastIndexOf('.');
            if (dot > 0 && IsChannel(rest.Substring(dot + 1)))
            {
                channel = rest.Substring(dot + 1);
                rest = rest.Substring(0, dot);
            }

            baseProp = rest;
            return rest.Length > 0;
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

        static AnimationCurve CopyCurve(AnimationCurve src)
        {
            return new AnimationCurve(src.keys) { preWrapMode = src.preWrapMode, postWrapMode = src.postWrapMode };
        }
    }
}
