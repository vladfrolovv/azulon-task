using System.IO;
using UnityEditor;

namespace AzulonTask.Editor.Content
{
    public static class ContentPaths
    {
        public const string Content = "Assets/AzulonTask/Content";
        public const string Items = Content + "/Items";
        public const string Rules = Content + "/Rules";
        public const string Settings = Content + "/Settings";
        public const string GameConfig = Content + "/GameConfig.asset";
        public const string Icons = "Assets/AzulonTask/Art/Kenney/Icons";

        public static void EnsureFolder(string folder)
        {
            folder = folder.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(folder))
                return;

            var parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
