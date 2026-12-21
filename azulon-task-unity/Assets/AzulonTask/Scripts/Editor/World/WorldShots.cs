using System.IO;
using UnityEngine;

namespace AzulonTask.World.Editor
{
    /// <summary>Renders a camera into a PNG under Logs/Shots, for checking the look from batch mode.</summary>
    internal static class WorldShots
    {
        public const string Folder = "Logs/Shots";

        public static string Render(Camera camera, string name, int width = 1600, int height = 900)
        {
            Directory.CreateDirectory(Folder);
            var rt = RenderTexture.GetTemporary(new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4, sRGB = true });
            var previousTarget = camera.targetTexture;
            var previousAspect = camera.aspect;
            camera.targetTexture = rt;
            camera.aspect = (float)width / height;
            camera.Render();
            var previousActive = RenderTexture.active;
            RenderTexture.active = rt;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            texture.Apply();
            RenderTexture.active = previousActive;
            camera.targetTexture = previousTarget;
            camera.aspect = previousAspect;
            RenderTexture.ReleaseTemporary(rt);
            var path = Path.Combine(Folder, name + ".png");
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            return path;
        }
    }
}
