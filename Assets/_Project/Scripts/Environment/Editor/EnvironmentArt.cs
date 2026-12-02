using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GardenWise
{
    // shared look of every scene (integration + owner 3): sunlight, sky and fog, and the decor around the garden.
    // The decor is the prefab Prefabs/Environment/Environment, made by hand from the CC0 models of Art/ThirdParty/PolyHaven
    // (hedge, flower borders, potting corner, rocks, garden things) with real textures for the lawn, gravel and soil.
    // The sky is the Poly Haven HDRI "noon_grass" (Art/Environment/Mat_Env_Sky). Nothing is generated here.
    // Used by "Build Test_Garden Scene" and "Build Main Scene".
    public static class EnvironmentArt
    {
        private const string ArtFolder = "Assets/_Project/Art/Environment";
        private const string EnvironmentPrefab = "Assets/_Project/Prefabs/Environment/Environment.prefab";

        // places the decor prefab in the open scene and returns the instance
        public static GameObject CreateEnvironment()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnvironmentPrefab);
            if (prefab == null)
            {
                Debug.LogError(EnvironmentPrefab + " is missing");
                return new GameObject("Environment");
            }
            return (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        }

        public static Shader LitShader()
        {
            Shader urp = ThirdPartyImport.IsUrp() ? Shader.Find("Universal Render Pipeline/Lit") : null;
            return urp != null ? urp : Shader.Find("Standard");
        }

        // soft round dot for the particles (splash, dust, sparkles), alpha blended
        public static Material ParticleMaterial()
        {
            string path = ArtFolder + "/Mat_FX_Particle.mat";
            EnsureFolder(ArtFolder);

            bool urp = ThirdPartyImport.IsUrp();
            Shader shader = Shader.Find(urp ? "Universal Render Pipeline/Particles/Unlit" : "Legacy Shaders/Particles/Alpha Blended");

            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            if (material.shader != shader) material.shader = shader;

            material.mainTexture = DotTexture();
            if (urp)
            {
                // transparent, alpha blended, no depth write
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", 0f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)RenderQueue.Transparent;
                material.color = Color.white;
            }
            else
            {
                material.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Texture2D DotTexture()
        {
            string path = ArtFolder + "/Tex_FX_Dot.png";
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            const int size = 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float alpha = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha * alpha);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);

            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // last step of every scene builder: URP post-processing when the project uses URP
        // (UrpLook is only compiled when the URP package is installed, so it is called by name)
        public static void FinishScene()
        {
            Type look = Type.GetType("GardenWise.UrpLook, GardenWise.URP.Editor");
            if (look == null) return;
            System.Reflection.MethodInfo apply = look.GetMethod("ApplyToOpenScene");
            if (apply != null) apply.Invoke(null, null);
        }

        // ================= light, sky and fog =================

        public static void ApplyLighting()
        {
            Light sun = null;
            foreach (Light light in Object.FindObjectsByType<Light>())
            {
                if (light.type == LightType.Directional) sun = light;
            }
            if (sun == null)
            {
                sun = new GameObject("Directional Light").AddComponent<Light>();
                sun.type = LightType.Directional;
            }

            // warm sun and soft shadows (the seasons then move it during the game)
            sun.name = "Sun";
            sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            sun.color = new Color(1f, 0.93f, 0.8f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;

            RenderSettings.sun = sun;
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(ArtFolder + "/Mat_Env_Sky.mat");

            // three ambient colours: blue sky above, green-grey horizon, brown ground below
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.74f, 0.9f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.66f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.33f, 0.29f, 0.24f);

            // light haze: gives depth and hides the edge of the world
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.76f, 0.84f, 0.9f);
            RenderSettings.fogDensity = 0.008f;

            ApplyQuality();
        }

        // smooth edges (4x MSAA), sharper shadows and textures seen at an angle
        // saved in ProjectSettings/QualitySettings.asset for the current quality level
        private static void ApplyQuality()
        {
            QualitySettings.antiAliasing = 4;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.High;
            QualitySettings.shadowDistance = 45f;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
