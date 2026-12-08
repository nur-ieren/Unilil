using AtelierKafka.ShaderComposer.Editor;
using UnityEditor;

namespace nur_ieren.Unilil.Addons.EyeContactFX
{
    // UzumoreShader の機能を ShaderComposer のモジュールとして登録する。
    // 実在する "Sigmal00/Uzumore/..." とは別名の家族("AtelierKafka/Composed/...")を生成させるため、同名シェーダーは増えない。
    [InitializeOnLoad]
    public static class UzumoreComposerModule
    {
        public const string Id = "Uzumore";
        public const string ShaderFolder = UnililPaths.Root + "/Addons/EyeContactFX/Shaders";

        public static ComposerModule Module { get; private set; }

        static UzumoreComposerModule()
        {
            var module = new ComposerModule
            {
                Id = Id,
                DisplayName = "UzumoreShader (Unilil)",
                Order = 300,   // EyeContactFX(200)の後。EyeContactFXが動かした頂点を、最後に押し戻す
                PropertiesFile = ShaderFolder + "/UzumoreProperties.lilblock",
                MacrosFile = ShaderFolder + "/UzumoreMacros.hlsl",
                InsertFile = ShaderFolder + "/UzumoreInsert.hlsl",
                ShaderTarget = 3.5f,
                LilToonVersion = "2.3.4",
            };

            module.Hooks["LIL_CUSTOM_PROPERTIES"] = "UZUMORE_CUSTOM_PROPERTIES";
            module.Hooks["LIL_CUSTOM_TEXTURES"] = "UZUMORE_CUSTOM_TEXTURES";
            module.Hooks["LIL_CUSTOM_VERT_COPY"] = "UZUMORE_CUSTOM_VERT_COPY";
            module.Hooks["LIL_CUSTOM_VERTEX_OS"] = "UZUMORE_CUSTOM_VERTEX_OS";
            module.Hooks["BEFORE_AUDIOLINK"] = "UZUMORE_BEFORE_AUDIOLINK";
            module.Hooks["BEFORE_MATCAP"] = "UZUMORE_BEFORE_MATCAP";
            module.Hooks["BEFORE_FOG"] = "UZUMORE_BEFORE_FOG";

            Composer.Register(module);
            Module = Composer.Find(Id);
        }
    }
}
