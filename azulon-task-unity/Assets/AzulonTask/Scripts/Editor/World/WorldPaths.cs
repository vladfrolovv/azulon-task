namespace AzulonTask.World.Editor
{
    /// <summary>Where the world builders read art from and write assets to.</summary>
    internal static class WorldPaths
    {
        public const string Kenney = "Assets/AzulonTask/Art/Kenney";
        public const string Materials = "Assets/AzulonTask/Art/Materials/World";
        public const string Rendering = "Assets/AzulonTask/Art/Rendering";
        public const string Prefabs = "Assets/AzulonTask/Prefabs/World";
        public const string Sandbox = "Assets/AzulonTask/Prefabs/World/Sandbox";
        public const string VanPrefab = Prefabs + "/Van.prefab";
        public const string WorldPrefab = Prefabs + "/World.prefab";
        public const string SandboxConfig = Sandbox + "/SandboxGameConfig.asset";
        public const string SandboxScene = "Assets/AzulonTask/Scenes/Sandbox_World.unity";
    }
}
