#if UNITY_EDITOR
namespace nur_ieren.Unilil
{
    // Unilil が使うパスはすべてここに集約する（フォルダを移す場合はRootだけ直す）
    public static class UnililPaths
    {
        public const string Root = "Assets/nur_ieren/Unilil";
        public const string GeneratedRoot = Root + "/Generated";
        public const string ProfileFolder = Root + "/Profiles/lilToon";
        public const string ProfileAsset = ProfileFolder + "/LilToonRemapProfile.asset";
        public const string MenuRoot = "nur_ieren/Unilil";
    }
}
#endif
