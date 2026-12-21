using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AzulonTask.World.Editor
{
    /// <summary>Creates the world's materials, sky, exhaust puff texture and post-processing profile.</summary>
    internal static class WorldLookBuilder
    {
        private const string LitShader = "Universal Render Pipeline/Lit";

        public static Material Lit(string name, Color color, float smoothness = 0.15f, Texture texture = null, Color? emission = null)
        {
            var path = $"{WorldPaths.Materials}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find(LitShader));
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = Shader.Find(LitShader);
            material.SetColor("_BaseColor", color);
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", 0f);
            if (emission.HasValue)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission.Value);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else
            {
                material.DisableKeyword("_EMISSION");
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        public static Texture2D Texture(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);

        public static Material Facade(string name, string texture) =>
            Lit(name, Color.white, 0.12f, Texture($"{WorldPaths.Kenney}/City/Textures/{texture}"));

        public static Material Sky()
        {
            var path = $"{WorldPaths.Rendering}/WorldSky.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Skybox/Procedural"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetFloat("_SunDisk", 2f);
            material.SetFloat("_SunSize", 0.035f);
            material.SetFloat("_SunSizeConvergence", 6f);
            material.SetFloat("_AtmosphereThickness", 0.75f);
            material.SetColor("_SkyTint", new Color(0.6f, 0.66f, 0.78f));
            material.SetColor("_GroundColor", new Color(0.78f, 0.72f, 0.66f));
            material.SetFloat("_Exposure", 1.25f);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>A soft round puff with transparent edges, for the exhaust.</summary>
        public static Material Puff()
        {
            var texturePath = $"{WorldPaths.Materials}/ExhaustPuff.png";
            if (!File.Exists(texturePath))
            {
                const int size = 64;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    var d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size, size) * 0.5f) / (size * 0.5f);
                    var a = Mathf.Clamp01(1f - d);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
                }

                File.WriteAllBytes(texturePath, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(texturePath);
                var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }

            var path = $"{WorldPaths.Materials}/ExhaustPuff.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetTexture("_BaseMap", Texture(texturePath));
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Warm, soft grading: gentle bloom, a touch of contrast and saturation, a light vignette.</summary>
        public static VolumeProfile VolumeProfile()
        {
            var path = $"{WorldPaths.Rendering}/WorldVolumeProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile)
            {
                foreach (var component in profile.components.ToArray())
                    Object.DestroyImmediate(component, true);
                profile.components.Clear();
            }
            else
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }

            var tonemapping = Add<Tonemapping>(profile);
            tonemapping.mode.Override(TonemappingMode.Neutral);

            var bloom = Add<Bloom>(profile);
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(0.3f);
            bloom.scatter.Override(0.65f);
            bloom.tint.Override(new Color(1f, 0.93f, 0.85f));

            var color = Add<ColorAdjustments>(profile);
            color.postExposure.Override(0.05f);
            color.contrast.Override(10f);
            color.saturation.Override(14f);
            color.colorFilter.Override(new Color(1f, 0.97f, 0.92f));

            var white = Add<WhiteBalance>(profile);
            white.temperature.Override(12f);
            white.tint.Override(3f);

            var split = Add<ShadowsMidtonesHighlights>(profile);
            split.shadows.Override(new Vector4(0.97f, 0.94f, 1.04f, 0.02f));
            split.highlights.Override(new Vector4(1.06f, 1.0f, 0.9f, 0f));

            var vignette = Add<Vignette>(profile);
            vignette.intensity.Override(0.26f);
            vignette.smoothness.Override(0.45f);
            vignette.color.Override(new Color(0.18f, 0.12f, 0.1f));

            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static T Add<T>(VolumeProfile profile) where T : VolumeComponent
        {
            var component = profile.Add<T>();
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }
    }
}
