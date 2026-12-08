#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace nur_ieren.Unilil
{
    [Serializable]
    public sealed class RemapEntry
    {
        public string source;     // アニメーション側のプロパティ名
        public string target;     // lilToon側の名前。空なら同名で存在確認のみ
        public bool stepped;      // 補間せず段階的に切り替える（Int / Toggle相当）
        public bool verified;     // 実際のシェーダーで存在と機能を確認済みか
        public string note;
    }

    public sealed class LilToonRemapProfile : ScriptableObject
    {
        public List<RemapEntry> entries = new List<RemapEntry>();

        public RemapEntry Find(string source)
        {
            foreach (var e in entries)
            {
                if (e.source == source) return e;
            }
            return null;
        }

        public bool IsStepped(string name)
        {
            var e = Find(name);
            return e != null && e.stepped;
        }

        // ドライラン用。保存済みがあればそれを、無ければ保存しない一時オブジェクトを返す
        public static LilToonRemapProfile LoadOrDefault()
        {
            var asset = AssetDatabase.LoadAssetAtPath<LilToonRemapProfile>(UnililPaths.ProfileAsset);
            if (asset != null) return asset;

            var temp = CreateDefault();
            temp.hideFlags = HideFlags.HideAndDontSave;
            return temp;
        }

        // 変換用。無ければ作成して保存する
        public static LilToonRemapProfile LoadOrCreateAsset()
        {
            var asset = AssetDatabase.LoadAssetAtPath<LilToonRemapProfile>(UnililPaths.ProfileAsset);
            if (asset != null) return asset;

            AssetFolderUtility.EnsureFolder(UnililPaths.ProfileFolder);
            asset = CreateDefault();
            AssetDatabase.CreateAsset(asset, UnililPaths.ProfileAsset);
            return asset;
        }

        static LilToonRemapProfile CreateDefault()
        {
            var p = CreateInstance<LilToonRemapProfile>();

            // 確認済み: Uzumore の _UzumoreCorrectNormals は [Toggle] のIntで、HLSLのif分岐に使われている
            p.entries.Add(new RemapEntry
            {
                source = "_UzumoreCorrectNormals", target = "", stepped = true, verified = true,
                note = "Toggle(Int)。補間すると途中値で分岐が切り替わるため段階切り替えにする"
            });

            // 未検証の候補。実際のlilToonで存在と機能を確認してから verified を true にする
            p.entries.Add(new RemapEntry
            {
                source = "_Glossiness", target = "_Smoothness", stepped = false, verified = false,
                note = "Standard→lilToonの名前候補（要確認）"
            });
            p.entries.Add(new RemapEntry
            {
                source = "_Metallic", target = "", stepped = false, verified = false,
                note = "lilToon側の対応先が未定。同名があれば同名で扱う"
            });

            return p;
        }
    }
}
#endif
