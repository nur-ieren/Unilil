using System;
using System.Collections.Generic;
using System.Linq;
using AtelierKafka.EyeContactFX;
using AtelierKafka.EyeContactFX.Editor;
using AtelierKafka.ShaderComposer.Editor;
using nadena.dev.ndmf;
using UnityEngine;

[assembly: ExportsPlugin(typeof(nur_ieren.Unilil.Addons.EyeContactFX.UzumoreHostingPlugin))]

namespace nur_ieren.Unilil.Addons.EyeContactFX
{
    // EyeContactFX は、ShaderComposer が知っているシェーダーにしか効果を足せない。
    // Prepare（Resolvingフェーズ）で目のスロットのシェーダーを検証するため、その前に、
    // 目を含むRendererの UzumoreShader マテリアルを、ShaderComposer上の同等のUzumoreシェーダーへ載せ替える。
    // 載せ替えるのはビルド用のマテリアルの複製だけで、元のマテリアルやアセットは変更しない。
    public class UzumoreHostingPlugin : Plugin<UzumoreHostingPlugin>
    {
        public override string QualifiedName => "nur-ieren.unilil.eyecontactfx";
        public override string DisplayName => "Unilil: EyeContactFX support";

        protected override void Configure()
        {
            InPhase(BuildPhase.Resolving)
                .BeforePlugin("jp.atelierkafka.eyecontactfx")
                .Run("Unilil: host UzumoreShader on ShaderComposer", HostUzumoreMaterials);
        }

        static readonly string[] UzumorePrefixes = { "Hidden/Sigmal00/Uzumore/", "Sigmal00/Uzumore/" };

        public static void HostUzumoreMaterials(BuildContext context)
        {
            var root = context.AvatarRootObject;

            // 設置のきっかけは、アバター上のUnililのPrefab（対応ツール機能がON）
            var unilil = root.GetComponentsInChildren<UnililWidenTargets>(true).FirstOrDefault(c => c.supportTools);
            if (unilil == null) return;

            var ecf = root.GetComponentsInChildren<EyeContactFXSettings>(true)
                .FirstOrDefault(s => s.enabled && s.gameObject.activeInHierarchy);
            if (ecf == null) return;

            Transform left, right;
            try
            {
                EyeContactFXBaker.ResolveEyes(ecf, root, out left, out right);
            }
            catch (InvalidOperationException)
            {
                return;   // 目ボーンの不備は EyeContactFX 自身が分かりやすく報告する
            }

            var module = UzumoreComposerModule.Module;
            if (module == null) return;

            var renderers = SelectRenderers(ecf, root, left, right);
            var cache = new Dictionary<Material, Material>();
            int hosted = 0;

            foreach (var renderer in renderers)
            {
                var materials = renderer.sharedMaterials;
                bool changed = false;
                for (int slot = 0; slot < materials.Length; slot++)
                {
                    var source = materials[slot];
                    if (source == null || source.shader == null) continue;

                    Material replacement;
                    if (!cache.TryGetValue(source, out replacement))
                    {
                        replacement = Host(context, module, source);
                        cache[source] = replacement;
                    }
                    if (replacement == null) continue;

                    materials[slot] = replacement;
                    changed = true;
                    hosted++;
                }
                if (changed) renderer.sharedMaterials = materials;
            }

            if (hosted > 0)
            {
                Debug.Log("[Unilil] EyeContactFX対応: " + hosted + " スロットのUzumoreShaderマテリアルを、ShaderComposer上の同等のシェーダーへ載せ替えました。", ecf);
            }
        }

        // EyeContactFXBaker.Prepare と同じ対象の決め方（指定があればそれ、なければ全SkinnedMeshRenderer）。
        // 指定がない場合は、目ボーンを持たないメッシュ（目の補正対象にならない）を除く。
        static List<SkinnedMeshRenderer> SelectRenderers(EyeContactFXSettings ecf, GameObject root, Transform left, Transform right)
        {
            var result = new List<SkinnedMeshRenderer>();
            if (ecf.renderers != null && ecf.renderers.Length > 0)
            {
                foreach (var r in ecf.renderers.Distinct())
                {
                    if (r != null && r.transform.IsChildOf(root.transform)) result.Add(r);
                }
                return result;
            }

            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var bones = r.bones;
                if (bones != null && (bones.Contains(left) || bones.Contains(right))) result.Add(r);
            }
            return result;
        }

        // UzumoreShaderのマテリアルなら、ShaderComposer上の同等マテリアル（複製）を返す。対象外・失敗は null
        static Material Host(BuildContext context, ComposerModule module, Material source)
        {
            string suffix;
            if (!TryGetUzumoreSuffix(source.shader.name, out suffix)) return null;

            var variant = ComposerVariants.FromSuffix(suffix);
            if (variant == null || !ComposerVariants.IsStandard(variant))
            {
                Debug.LogWarning("[Unilil] " + source.shader.name + " は ShaderComposer 上で再現できないバリエーションです（対応: Opaque / Cutout / Transparent 系）。", source);
                return null;
            }

            string error;
            var shader = Composer.Compose(variant, new[] { module }, out error);
            if (shader == null)
            {
                Debug.LogWarning("[Unilil] " + source.shader.name + " を ShaderComposer 上へ載せ替えられません: " + error, source);
                return null;
            }

            // new Material(source) はカスタムレンダーキューも引き継ぐ。EyeContactFX自身と同じ作り方
            var replacement = new Material(source) { name = source.name + "_UzumoreComposer", shader = shader };
            ObjectRegistry.RegisterReplacedObject(source, replacement);
            context.AssetSaver.SaveAsset(replacement);
            return replacement;
        }

        static bool TryGetUzumoreSuffix(string shaderName, out string suffix)
        {
            foreach (var prefix in UzumorePrefixes)
            {
                if (shaderName.StartsWith(prefix, StringComparison.Ordinal))
                {
                    suffix = shaderName.Substring(prefix.Length);
                    return suffix.Length > 0;
                }
            }
            suffix = null;
            return false;
        }
    }
}
