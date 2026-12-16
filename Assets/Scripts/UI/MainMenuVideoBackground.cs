using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace SilentWorld.UI
{
    using SilentWorld.Audio;
    /// <summary>
    /// Plays a looping background VideoClip onto a full-screen RawImage via a managed RenderTexture.
    /// Cleans up its RenderTexture automatically on destroy.
    /// </summary>
    [DisallowMultipleComponent]
    public class MainMenuVideoBackground : MonoBehaviour
    {
        [SerializeField] private VideoPlayer videoPlayer = null;
        [SerializeField] private RawImage targetImage = null;
        [SerializeField] private VideoClip videoClip = null;
        [SerializeField] private bool muteVideoAudio = true;

        private RenderTexture runtimeTexture;

        private void Awake()
        {
            if (videoPlayer == null) videoPlayer = GetComponent<VideoPlayer>();
            if (targetImage == null) targetImage = GetComponent<RawImage>();
            if (videoPlayer == null || targetImage == null || videoClip == null) return;

            int width = videoClip.width > 0 ? (int)videoClip.width : 1920;
            int height = videoClip.height > 0 ? (int)videoClip.height : 1080;

            runtimeTexture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
            {
                name = "RT_MainMenuVideoBG"
            };
            runtimeTexture.Create();

            targetImage.texture = runtimeTexture;
            targetImage.color = Color.white;

            videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            videoPlayer.targetTexture = runtimeTexture;
            videoPlayer.isLooping = true;
            videoPlayer.playOnAwake = true;
            videoPlayer.skipOnDrop = true;
            videoPlayer.audioOutputMode = muteVideoAudio ? VideoAudioOutputMode.None : VideoAudioOutputMode.Direct;

#if UNITY_WEBGL && !UNITY_EDITOR
            // WebGL browsers stream MP4 reliably via URL from StreamingAssets and require async Prepare() before Play()
            videoPlayer.source = VideoSource.Url;
            videoPlayer.url = System.IO.Path.Combine(Application.streamingAssetsPath, "MainMenu_Combined.mp4");
            videoPlayer.prepareCompleted += OnWebGLVideoPrepared;
            videoPlayer.Prepare();
#else
            videoPlayer.source = VideoSource.VideoClip;
            videoPlayer.clip = videoClip;
            videoPlayer.Play();
#endif

            AspectRatioFitter fitter = targetImage.GetComponent<AspectRatioFitter>();
            if (fitter != null && height > 0)
            {
                fitter.aspectRatio = (float)width / height;
            }

            // Start eerie dark ambient horror bed on Main Menu
            if (HorrorSoundscapeManager.Instance == null)
            {
                GameObject ambGo = new GameObject("MainMenuHorrorAudio");
                HorrorSoundscapeManager mgr = ambGo.AddComponent<HorrorSoundscapeManager>();
                mgr.SetMainMenuMode(true);
            }
        }

        private void OnWebGLVideoPrepared(VideoPlayer vp)
        {
            if (vp != null) vp.Play();
        }

        private void OnDestroy()
        {
            if (videoPlayer != null)
            {
                videoPlayer.prepareCompleted -= OnWebGLVideoPrepared;
                videoPlayer.Stop();
                videoPlayer.targetTexture = null;
            }

            if (targetImage != null && targetImage.texture == runtimeTexture)
            {
                targetImage.texture = null;
            }

            if (runtimeTexture != null)
            {
                runtimeTexture.Release();
                Destroy(runtimeTexture);
                runtimeTexture = null;
            }
        }
    }
}
