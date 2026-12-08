#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace nur_ieren.Unilil
{
    // Tools / Window は使わず、メニューバー直下の nur_ieren から操作する
    public static class UnililMenu
    {
        [MenuItem(UnililPaths.MenuRoot + "/Dry Run (Analyze Avatar)", false, 100)]
        static void DryRun()
        {
            UnililConverter.DryRun(Selection.activeGameObject);
        }

        [MenuItem(UnililPaths.MenuRoot + "/Convert Avatar Gimmicks", false, 101)]
        static void ConvertGimmicks()
        {
            UnililConverter.Convert(Selection.activeGameObject);
        }

        [MenuItem(UnililPaths.MenuRoot + "/Open Generated Folder", false, 200)]
        static void OpenGeneratedFolder()
        {
            AssetFolderUtility.EnsureFolder(UnililPaths.GeneratedRoot);
            var folder = AssetDatabase.LoadAssetAtPath<Object>(UnililPaths.GeneratedRoot);
            Selection.activeObject = folder;
            EditorGUIUtility.PingObject(folder);
        }
    }
}
#endif
