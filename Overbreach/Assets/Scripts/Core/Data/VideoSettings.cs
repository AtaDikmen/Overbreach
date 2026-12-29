using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Core.Data
{
    [Serializable]
    public struct VideoSettings
    {
        private const  string                       PrefKey = "VideoSettings.v1";
        private static UniversalRenderPipelineAsset _runtimePipeline;

        public bool       Windowed;
        public Vector2Int Size;
        public bool       VSync;
        public int        FrameRate;
        // Retain the v1 field so existing players who disabled shadows keep that choice.
        private const int DefaultShadowDistance = 50;
        public        int ShadowDistance;
        public bool Shadows
        {
            get => ShadowDistance > 0;
            set => ShadowDistance = value ? DefaultShadowDistance : 0;
        }

        public static VideoSettings Defaults => new()
                                                {
                                                    Size           = new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height),
                                                    FrameRate      = -1,
                                                    ShadowDistance = DefaultShadowDistance
                                                };

        public static List<Vector2Int> GetSizes()
        {
            var sizes = new List<Vector2Int>();
            foreach(var resolution in Screen.resolutions)
            {
                var size = new Vector2Int(resolution.width, resolution.height);
                if(size.x >= 800 && size.y >= 600 && !sizes.Contains(size)) sizes.Add(size);
            }
            if(!sizes.Contains(Defaults.Size)) sizes.Add(Defaults.Size);
            return sizes;
        }

        public static VideoSettings Load()
        {
            if(!PlayerPrefs.HasKey(PrefKey))
            {
                var current = Defaults;
                current.Windowed = Screen.fullScreenMode == FullScreenMode.Windowed;
                var size                                   = new Vector2Int(Screen.width, Screen.height);
                if(GetSizes().Contains(size)) current.Size = size;
                return current;
            }

            var saved                                       = JsonUtility.FromJson<VideoSettings>(PlayerPrefs.GetString(PrefKey));
            if(!GetSizes().Contains(saved.Size)) saved.Size = Defaults.Size;
            saved.Shadows = saved.ShadowDistance > 0;
            return saved;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Restore()
        {
            if(!Application.isBatchMode && PlayerPrefs.HasKey(PrefKey)) Load().Apply();
        }

        public void Save()
        {
            Apply();
            PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }

        private void Apply()
        {
            var mode = Windowed ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow;
            if(!Application.isEditor && (Screen.fullScreenMode != mode || Screen.width != Size.x || Screen.height != Size.y))
                Screen.SetResolution(Size.x, Size.y, mode);

            QualitySettings.vSyncCount  = VSync ? 1 : 0;
            Application.targetFrameRate = VSync ? -1 : FrameRate;

            // Keep the project's shared render pipeline asset unchanged.
            if(!_runtimePipeline && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset source)
            {
                _runtimePipeline               = UnityEngine.Object.Instantiate(source);
                _runtimePipeline.hideFlags     = HideFlags.DontSave;
                QualitySettings.renderPipeline = _runtimePipeline;
            }
            if(!_runtimePipeline) return;
            _runtimePipeline.shadowDistance = ShadowDistance;
        }
    }
}
