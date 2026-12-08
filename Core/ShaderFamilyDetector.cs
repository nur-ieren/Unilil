#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

namespace nur_ieren.Unilil
{
    // lilToon系の判定。lilToon本体へのasmdef参照は持たない。
    //   Family  : lilToon本体 + 派生（例: "Sigmal00/Uzumore/lilToon"）
    //   Base    : lilToonパッケージ内のシェーダー
    //   Derived : Family のうち Base ではないもの
    public static class ShaderFamilyDetector
    {
        // lilToonのマテリアルが持つバージョン用プロパティ（未検証: 派生シェーダーにも含まれる想定。無くても名前判定にフォールバック）
        const string SignatureProperty = "_lilToonVersion";

        static readonly string[] BasePackagePrefixes =
        {
            "Packages/jp.lilxyzw.liltoon/",
            "Assets/lilToon/"
        };

        public static bool IsLilToonFamily(Shader shader)
        {
            if (shader == null) return false;
            if (shader.name.IndexOf("lilToon", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return shader.FindPropertyIndex(SignatureProperty) >= 0;
        }

        // シェーダーアセットの場所で判定する（lilToonを別の場所へ移している環境では派生と誤判定される）
        public static bool IsLilToonBase(Shader shader)
        {
            if (!IsLilToonFamily(shader)) return false;

            var path = AssetDatabase.GetAssetPath(shader);
            foreach (var prefix in BasePackagePrefixes)
            {
                if (path.StartsWith(prefix, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        public static bool IsLilToonDerived(Shader shader)
        {
            return IsLilToonFamily(shader) && !IsLilToonBase(shader);
        }
    }
}
#endif
