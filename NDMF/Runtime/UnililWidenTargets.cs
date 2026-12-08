using System.Collections.Generic;
using UnityEngine;
#if UNILIL_NDMF_RUNTIME
using nadena.dev.ndmf;
#endif

namespace nur_ieren.Unilil
{
    // アバターに置く設定コンポーネント（ビルド時にNDMFプラグインが読み取り、処理後に取り除く）
    // INDMFEditorOnlyを実装することで、VRChat SDKの検証で
    // 「クライアントで除去されるコンポーネント」として警告されないようにする。
    // （NDMF 1.7.2未満ではインターフェースがRuntimeアセンブリに無いため、実装しない）
    [DisallowMultipleComponent]
    [AddComponentMenu("nur_ieren/Unilil/Unilil Widen lilToon Targets")]
#if UNILIL_NDMF_RUNTIME
    public sealed class UnililWidenTargets : MonoBehaviour, INDMFEditorOnly
#else
    public sealed class UnililWidenTargets : MonoBehaviour
#endif
    {
        [Tooltip("ONにすると、lilToon専用ツール（EyeContactFXなど）が、UzumoreShaderなどのlilToon関連マテリアルでも動くようにします。")]
        public bool supportTools = true;

        [Tooltip("ONの間は、Consoleにレポートを出すだけで、クリップは変更しません。（ギミックの拡張のみ）")]
        public bool reportOnly = true;

        [Tooltip("ONにすると、lilToon本体（ベース）のマテリアルも拡張先に含めます。OFFなら派生シェーダーだけです。")]
        public bool includeBaseLilToon = false;

        [Tooltip("このオブジェクト配下のRendererは、拡張元にしません。（例: ギミック自身の演出用マテリアル）")]
        public List<GameObject> excludeSourceObjects = new List<GameObject>();

        [Tooltip("拡張先にしないRenderer。")]
        public List<Renderer> excludeRenderers = new List<Renderer>();

        [Tooltip("このマテリアルを含むRendererは、拡張先にしません。（アニメーションはRenderer単位で効くため）")]
        public List<Material> excludeMaterials = new List<Material>();

        [Tooltip("拡張しないプロパティ名。例: _Color")]
        public List<string> excludeProperties = new List<string>();
    }
}
