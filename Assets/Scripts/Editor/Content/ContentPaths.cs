namespace DramaPuzzle.EditorTools.Content
{
    /// <summary>Quy ước thư mục nội dung level trong project (giống cấu trúc folder Art trên Drive).</summary>
    public static class ContentPaths
    {
        public const string LevelsRoot = "Assets/Content/Levels";
        public const string CatalogAsset = LevelsRoot + "/LevelCatalog.asset";
        public const string BackgroundDir = "Background";
        public const string CharactersDir = "Characters";
        public const string EndingDir = "Ending Image";
        public const string DifficultyFile = "difficulty.txt";

        public static string LevelFolder(string id, string root = LevelsRoot) => $"{root}/{id}";
        public static string LevelJson(string id, string root = LevelsRoot) => $"{LevelFolder(id, root)}/level.json";
        public static string LayoutJson(string id, string root = LevelsRoot) => $"{LevelFolder(id, root)}/{id}.layout.json";
        public static string PackageAsset(string id, string root = LevelsRoot) => $"{LevelFolder(id, root)}/{id}.package.asset";
    }
}
