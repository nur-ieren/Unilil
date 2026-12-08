using nadena.dev.ndmf;
using nadena.dev.ndmf.animator;
using nur_ieren.Unilil.NDMF;

[assembly: ExportsPlugin(typeof(UnililNdmfPlugin))]

namespace nur_ieren.Unilil.NDMF
{
    public class UnililNdmfPlugin : Plugin<UnililNdmfPlugin>
    {
        public override string QualifiedName => "nur-ieren.unilil";
        public override string DisplayName => "Unilil";

        protected override void Configure()
        {
            // ギミックPrefab（Modular AvatarのMerge Animatorなど）が統合された後の、最終的なAnimatorを対象にする。
            // 最適化系（AAOはOptimizingフェーズ）より前に実行される。
            var seq = InPhase(BuildPhase.Transforming).AfterPlugin("nadena.dev.modular-avatar");
            seq.WithRequiredExtension(typeof(AnimatorServicesContext), s =>
            {
                s.Run(WidenLilToonTargetsPass.Instance);
            });
        }
    }
}
