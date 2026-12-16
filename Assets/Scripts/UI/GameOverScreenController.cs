using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SilentWorld.UI
{
    using SilentWorld.Core;

    /// <summary>
    /// Drives GameOverScreen.unity: restores time/cursor state, displays dynamic DeathReason and survival tip,
    /// renders a crimson edge vignette, plays a low horror sting/heartbeat fade, and handles Retry / Main Menu.
    /// </summary>
    [DisallowMultipleComponent]
    public class GameOverScreenController : MonoBehaviour
    {
        [Header("Scene & Loader")]
        [SerializeField] private AsyncSceneLoader sceneLoader = null;
        [SerializeField] private string gameplaySceneName = "main";
        [SerializeField] private string mainMenuSceneName = "MainMenu";

        [Header("UI References")]
        [SerializeField] private RawImage vignetteOverlay = null;
        [SerializeField] private Text deathReasonText = null;
        [SerializeField] private Text tipText = null;

        private const string DefaultTip = "Tip: Normal walking [WASD] is slow and silent — only [Shift] sprinting and [E] sonar attract enemies.";

        private Texture2D crimsonVignetteTexture;
        private AudioSource audioSource;
        private AudioClip deathStingClip;

        private void Start()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (sceneLoader == null) sceneLoader = FindFirstObjectByType<AsyncSceneLoader>();

            if (deathReasonText != null)
            {
                string reason = string.IsNullOrWhiteSpace(GameSessionStats.DeathReason)
                    ? "You perished in the darkness."
                    : GameSessionStats.DeathReason;
                deathReasonText.text = reason;
            }

            if (tipText != null && string.IsNullOrWhiteSpace(tipText.text))
            {
                tipText.text = DefaultTip;
            }

            ApplyCrimsonVignette();
            PlayDeathSting();
        }

        private void ApplyCrimsonVignette()
        {
            if (vignetteOverlay == null) return;

            const int size = 128;
            crimsonVignetteTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "GameOverCrimsonVignette_Runtime",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = (((y + 0.5f) / size) - 0.5f) * 2f;
                for (int x = 0; x < size; x++)
                {
                    float dx = (((x + 0.5f) / size) - 0.5f) * 2f;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float edge = Mathf.Clamp01((dist - 0.42f) / 0.85f);
                    float smooth = edge * edge * (3f - 2f * edge);
                    byte a = (byte)Mathf.RoundToInt(smooth * 0.48f * 255f);
                    pixels[y * size + x] = new Color32(239, 68, 68, a);
                }
            }

            crimsonVignetteTexture.SetPixels32(pixels);
            crimsonVignetteTexture.Apply(false, true);
            vignetteOverlay.texture = crimsonVignetteTexture;
            vignetteOverlay.color = Color.white;
        }

        private void PlayDeathSting()
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 0f;
            audioSource.playOnAwake = false;
            audioSource.volume = 0.62f;

            AudioClip studioClip = Resources.Load<AudioClip>("Audio/Horror/SFX_GameOver_Cue");
            if (studioClip != null)
            {
                audioSource.PlayOneShot(studioClip, 0.85f);
                return;
            }

            deathStingClip = CreateHorrorStingClip();
            if (deathStingClip != null)
            {
                audioSource.PlayOneShot(deathStingClip, 0.8f);
            }
        }

        private static AudioClip CreateHorrorStingClip()
        {
            const int sampleRate = 22050;
            const float duration = 2.6f;
            int totalSamples = Mathf.RoundToInt(sampleRate * duration);
            float[] data = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;

                // Low ominous sub-bass drop + dissonant tritone drone
                float droneEnv = Mathf.Clamp01(t / 0.08f) * Mathf.Exp(-t * 1.15f);
                float subFreq = Mathf.Lerp(62f, 38f, Mathf.Clamp01(t / 1.8f));
                float sub = Mathf.Sin(2f * Mathf.PI * subFreq * t) * 0.55f;
                float tritone = Mathf.Sin(2f * Mathf.PI * 87.31f * t) * 0.18f;

                // Two fading heartbeat thumps at t=0.25s and t=0.58s
                float beat1 = Mathf.Exp(-Mathf.Pow((t - 0.25f) / 0.045f, 2f)) * Mathf.Sin(2f * Mathf.PI * 52f * t) * 0.5f;
                float beat2 = Mathf.Exp(-Mathf.Pow((t - 0.58f) / 0.055f, 2f)) * Mathf.Sin(2f * Mathf.PI * 46f * t) * 0.35f;

                data[i] = Mathf.Clamp((sub + tritone) * droneEnv + beat1 + beat2, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("GameOverHorrorSting", totalSamples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void Retry()
        {
            Time.timeScale = 1f;
            GameSessionStats.ResetForNewRun();

            if (sceneLoader != null)
            {
                sceneLoader.LoadGameScene(gameplaySceneName);
            }
            else
            {
                SceneManager.LoadScene(gameplaySceneName, LoadSceneMode.Single);
            }
        }

        public void ReturnToMainMenu()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SceneManager.LoadScene(mainMenuSceneName, LoadSceneMode.Single);
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void OnDestroy()
        {
            if (crimsonVignetteTexture != null)
            {
                Destroy(crimsonVignetteTexture);
                crimsonVignetteTexture = null;
            }
            if (deathStingClip != null)
            {
                Destroy(deathStingClip);
                deathStingClip = null;
            }
        }
    }
}
