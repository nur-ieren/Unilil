using UnityEditor;
using UnityEngine;

namespace nur_ieren.Unilil.NDMF
{
    // Tools / Window は使わず、メニューバー直下の nur_ieren から操作する
    public static class UnililNdmfMenu
    {
        const string PrefabFolder = UnililPaths.Root + "/Prefabs";
        const string PrefabPath = PrefabFolder + "/Unilil.prefab";

        [MenuItem(UnililPaths.MenuRoot + "/Add Unilil to Selected Avatar", false, 10)]
        static void AddToSelectedAvatar()
        {
            var avatar = Selection.activeGameObject;
            if (avatar == null || EditorUtility.IsPersistent(avatar))
            {
                EditorUtility.DisplayDialog("nur_ieren / Unilil", "ヒエラルキーでアバターのルートを選択してください。", "OK");
                return;
            }

            if (avatar.GetComponentInChildren<UnililWidenTargets>(true) != null)
            {
                EditorUtility.DisplayDialog("nur_ieren / Unilil", "このアバターには、すでにUnililが配置されています。", "OK");
                return;
            }

            var prefab = LoadOrCreatePrefab();
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, avatar.transform);
            Undo.RegisterCreatedObjectUndo(instance, "nur_ieren: Add Unilil");
            Selection.activeGameObject = instance;
        }

        [MenuItem(UnililPaths.MenuRoot + "/Create Unilil Prefab", false, 11)]
        static void CreatePrefab()
        {
            var prefab = LoadOrCreatePrefab();
            Selection.activeObject = prefab;
            EditorGUIUtility.PingObject(prefab);
        }

        static GameObject LoadOrCreatePrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab != null) return prefab;

            AssetFolderUtility.EnsureFolder(PrefabFolder);

            var temp = new GameObject("Unilil");
            try
            {
                temp.AddComponent<UnililWidenTargets>();
                prefab = PrefabUtility.SaveAsPrefabAsset(temp, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(temp);
            }
            return prefab;
        }
    }
}
