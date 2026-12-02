using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace GardenWise
{
    // URP look of the game (only compiled once the URP package is installed: see GardenWise.URP.Editor.asmdef)
    // - pipeline: 4x MSAA, shadows up to 45 m, HDR, ambient occlusion (SSAO) on the renderer
    // - post-processing profile: soft bloom, neutral tone mapping, a bit more contrast and colour, warm white balance, light vignette
    // - every scene built by GardenWise gets a global Volume and post-processing on its cameras
    // - when the project targets Android (Meta Quest): no SSAO, no HDR, no post-processing, shorter shadows, Tile-Only Mode
    public static class UrpLook
    {
        private const string ProfilePath = "Assets/_Project/Art/Environment/PostFX_Profile.asset";
        private const string DefaultPostProcessDataGuid = "41439944d30ece34e96484bdb6645b55";

        [MenuItem("GardenWise/Setup URP Look (open scene)")]
        public static void SetupFromMenu()
        {
            ApplyToOpenScene();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("URP look applied. Save the scene (Cmd+S).");
        }

        // called by name by EnvironmentArt.FinishScene at the end of every scene builder
        public static void ApplyToOpenScene()
        {
            ConfigurePipeline();

            VolumeProfile profile = GetProfile();
            Volume volume = Object.FindAnyObjectByType<Volume>();
            if (volume == null) volume = new GameObject("Global Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;

            foreach (Camera camera in Object.FindObjectsByType<Camera>())
            {
                UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = !IsQuest();
            }
        }

        // the Quest renders natively on Android: full-screen effects cost too much there
        private static bool IsQuest()
        {
            return EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android;
        }

        private static void ConfigurePipeline()
        {
            UniversalRenderPipelineAsset asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset == null) asset = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (asset == null)
            {
                Debug.LogWarning("No URP asset in Project Settings > Graphics: run Window > Rendering > Render Pipeline Converter first.");
                return;
            }

            bool quest = IsQuest();
            asset.msaaSampleCount = 4;
            asset.shadowDistance = quest ? 20f : 45f;
            asset.supportsHDR = !quest;
            EditorUtility.SetDirty(asset);

            SerializedProperty renderers = new SerializedObject(asset).FindProperty("m_RendererDataList");
            if (renderers != null && renderers.arraySize > 0)
            {
                ScriptableRendererData data = renderers.GetArrayElementAtIndex(0).objectReferenceValue as ScriptableRendererData;
                if (data != null)
                {
                    SetAmbientOcclusion(data, !quest);
                    SetTileOnlyMode(data, quest);
                }
            }
            AssetDatabase.SaveAssets();
        }

        // Tile-Only Mode suits the Quest GPU but forbids SSAO, HDR and the PC post-processing:
        // left on for PC, the editor (and the VR simulator) renders a black screen
        private static void SetTileOnlyMode(ScriptableRendererData data, bool quest)
        {
            SerializedObject serialized = new SerializedObject(data);
            SerializedProperty tileOnly = serialized.FindProperty("m_TileOnlyMode");
            if (tileOnly != null) tileOnly.boolValue = quest;

            SerializedProperty postProcessData = serialized.FindProperty("postProcessData");
            if (postProcessData != null)
            {
                string path = AssetDatabase.GUIDToAssetPath(DefaultPostProcessDataGuid);
                postProcessData.objectReferenceValue = quest ? null : AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
            }
            serialized.ApplyModifiedProperties();

            foreach (ScriptableRendererFeature feature in data.rendererFeatures)
            {
                if (feature != null && feature.GetType().Name == "OnTilePostProcessFeature")
                {
                    feature.SetActive(quest);
                    EditorUtility.SetDirty(feature);
                }
            }
            EditorUtility.SetDirty(data);
        }

        // SSAO on the PC (added the same way as the "Add Renderer Feature" button), removed on the Quest
        private static void SetAmbientOcclusion(ScriptableRendererData data, bool enabled)
        {
            Type ssaoType = Type.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion, Unity.RenderPipelines.Universal.Runtime");
            if (ssaoType == null) return;

            SerializedObject serialized = new SerializedObject(data);
            SerializedProperty features = serialized.FindProperty("m_RendererFeatures");
            SerializedProperty map = serialized.FindProperty("m_RendererFeatureMap");

            for (int i = features.arraySize - 1; i >= 0; i--)
            {
                ScriptableRendererFeature existing = features.GetArrayElementAtIndex(i).objectReferenceValue as ScriptableRendererFeature;
                if (existing == null || existing.GetType() != ssaoType) continue;

                if (enabled)
                {
                    existing.SetActive(true);
                    EditorUtility.SetDirty(existing);
                    return;
                }

                // Quest: the feature is removed, not just switched off. A switched-off SSAO stays in the renderer
                // but its shaders are stripped from the build, so URP fails to start on the headset (black screen)
                features.GetArrayElementAtIndex(i).objectReferenceValue = null;
                features.DeleteArrayElementAtIndex(i);
                if (map != null && i < map.arraySize) map.DeleteArrayElementAtIndex(i);
                serialized.ApplyModifiedProperties();
                AssetDatabase.RemoveObjectFromAsset(existing);
                Object.DestroyImmediate(existing, true);
                EditorUtility.SetDirty(data);
                AssetDatabase.SaveAssets();
                serialized.Update();
            }
            if (!enabled) return;

            ScriptableRendererFeature feature = (ScriptableRendererFeature)ScriptableObject.CreateInstance(ssaoType);
            feature.name = "ScreenSpaceAmbientOcclusion";
            AssetDatabase.AddObjectToAsset(feature, data);

            string guid;
            long localId;
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out guid, out localId);

            serialized.Update();
            features.arraySize++;
            features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
            if (map != null)
            {
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            }
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(data);
        }

        private static VolumeProfile GetProfile()
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile != null) return profile;

            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);

            Bloom bloom = Add<Bloom>(profile);
            bloom.intensity.Override(0.35f);
            bloom.threshold.Override(1.05f);
            bloom.scatter.Override(0.6f);

            Tonemapping tonemapping = Add<Tonemapping>(profile);
            tonemapping.mode.Override(TonemappingMode.Neutral);

            ColorAdjustments colour = Add<ColorAdjustments>(profile);
            colour.postExposure.Override(0.15f);
            colour.contrast.Override(12f);
            colour.saturation.Override(15f);

            WhiteBalance white = Add<WhiteBalance>(profile);
            white.temperature.Override(8f);

            Vignette vignette = Add<Vignette>(profile);
            vignette.intensity.Override(0.22f);
            vignette.smoothness.Override(0.45f);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static T Add<T>(VolumeProfile profile) where T : VolumeComponent
        {
            T component = profile.Add<T>(true);
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }
    }
}
