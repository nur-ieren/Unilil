#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace nur_ieren.Unilil
{
    [Serializable]
    public sealed class ManifestEntry
    {
        public string kind;           // "clip" or "controller"
        public string originalPath;
        public string generatedPath;
    }

    // 生成フォルダに置く台帳。これがあるフォルダだけ、再生成で削除してよい
    [Serializable]
    public sealed class GeneratedAssetManifest
    {
        public const string FileName = "nur_ieren_manifest.json";

        public string tool = "nur_ieren.Unilil";
        public string sourceRoot;
        public string generatedAt;
        public List<ManifestEntry> entries = new List<ManifestEntry>();

        public static GeneratedAssetManifest Read(string assetFolder)
        {
            var full = AssetFolderUtility.ToFullPath(assetFolder + "/" + FileName);
            if (!File.Exists(full)) return null;
            return JsonUtility.FromJson<GeneratedAssetManifest>(File.ReadAllText(full));
        }

        public void Write(string assetFolder)
        {
            var full = AssetFolderUtility.ToFullPath(assetFolder + "/" + FileName);
            File.WriteAllText(full, JsonUtility.ToJson(this, true));
        }
    }

    public static class AssetFolderUtility
    {
        public static string ToFullPath(string assetPath)
        {
            return Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));
        }

        public static void EnsureFolder(string assetFolder)
        {
            var parts = assetFolder.Split('/');
            var current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                var next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        public static string SafeName(string name)
        {
            var safe = string.Join("_", name.Split(Path.GetInvalidFileNameChars())).Trim();
            return string.IsNullOrEmpty(safe) ? "Avatar" : safe;
        }
    }
}
#endif
