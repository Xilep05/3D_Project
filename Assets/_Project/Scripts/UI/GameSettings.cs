using System;
using UnityEngine;

namespace GardenWise
{
    // player options saved with PlayerPrefs (per computer / per headset), applied when they change
    public static class GameSettings
    {
        public static readonly string[] QualityNames = { "Low", "Medium", "High" };
        private static readonly int[] QualityLevels = { 1, 3, 5 };

        public static event Action Changed;

        public static float MouseSensitivity
        {
            get { return PlayerPrefs.GetFloat("gw_mouse", 2f); }
            set { PlayerPrefs.SetFloat("gw_mouse", Mathf.Clamp(value, 0.5f, 5f)); Save(); }
        }

        public static bool InvertY
        {
            get { return PlayerPrefs.GetInt("gw_invert", 0) == 1; }
            set { PlayerPrefs.SetInt("gw_invert", value ? 1 : 0); Save(); }
        }

        public static float FieldOfView
        {
            get { return PlayerPrefs.GetFloat("gw_fov", 70f); }
            set { PlayerPrefs.SetFloat("gw_fov", Mathf.Clamp(value, 55f, 95f)); Save(); }
        }

        public static float MasterVolume
        {
            get { return PlayerPrefs.GetFloat("gw_volume", 0.8f); }
            set { PlayerPrefs.SetFloat("gw_volume", Mathf.Clamp01(value)); Save(); }
        }

        public static bool ShowHints
        {
            get { return PlayerPrefs.GetInt("gw_hints", 1) == 1; }
            set { PlayerPrefs.SetInt("gw_hints", value ? 1 : 0); Save(); }
        }

        // index in QualityNames
        public static int Quality
        {
            get { return PlayerPrefs.GetInt("gw_quality", Application.isMobilePlatform ? 1 : 2); }
            set { PlayerPrefs.SetInt("gw_quality", Mathf.Clamp(value, 0, QualityNames.Length - 1)); Save(); }
        }

        public static bool Shadows
        {
            get { return PlayerPrefs.GetInt("gw_shadows", 1) == 1; }
            set { PlayerPrefs.SetInt("gw_shadows", value ? 1 : 0); Save(); }
        }

        public static bool PostProcessing
        {
            get { return PlayerPrefs.GetInt("gw_post", 1) == 1; }
            set { PlayerPrefs.SetInt("gw_post", value ? 1 : 0); Save(); }
        }

        public static bool Fullscreen
        {
            get { return PlayerPrefs.GetInt("gw_fullscreen", 1) == 1; }
            set { PlayerPrefs.SetInt("gw_fullscreen", value ? 1 : 0); Save(); }
        }

        public static void ResetToDefaults()
        {
            foreach (string key in new[] { "gw_mouse", "gw_invert", "gw_fov", "gw_volume", "gw_hints", "gw_quality", "gw_shadows", "gw_post", "gw_fullscreen" })
            {
                PlayerPrefs.DeleteKey(key);
            }
            Save();
        }

        // settings that live outside the game objects: volume, quality, shadows, post-processing, window
        public static void ApplyGlobal()
        {
            AudioListener.volume = MasterVolume;

            int level = QualityLevels[Mathf.Clamp(Quality, 0, QualityLevels.Length - 1)];
            if (level < QualitySettings.names.Length && QualitySettings.GetQualityLevel() != level)
            {
                QualitySettings.SetQualityLevel(level, true);
            }

            Light sun = RenderSettings.sun;
            if (sun != null) sun.shadows = Shadows ? LightShadows.Soft : LightShadows.None;

            // the Quest keeps post-processing off, it costs too much in a headset
            bool post = PostProcessing && !Application.isMobilePlatform;
            foreach (Camera cam in Camera.allCameras)
            {
                SetPostProcessing(cam, post);
            }

            if (!Application.isMobilePlatform && Screen.fullScreen != Fullscreen) Screen.fullScreen = Fullscreen;
        }

        // URP keeps this flag on its own camera component; found by name so the game also compiles without URP
        private static void SetPostProcessing(Camera cam, bool on)
        {
            Type type = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (type == null || cam == null) return;

            Component data = cam.GetComponent(type);
            if (data == null) return;

            System.Reflection.PropertyInfo property = type.GetProperty("renderPostProcessing");
            if (property != null) property.SetValue(data, on);
        }

        private static void Save()
        {
            PlayerPrefs.Save();
            ApplyGlobal();
            Changed?.Invoke();
        }
    }
}
