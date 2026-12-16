using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SilentWorld.UI
{
    using SilentWorld.Core;

    /// <summary>
    /// Drives VictoryScreen.unity: restores time/cursor state, populates run summary stats,
    /// renders a subtle cyan radial vignette, plays a relief audio cue, and handles Play Again / Main Menu / Quit.
    /// </summary>
    [DisallowMultipleComponent]
    public class VictoryScreenController : MonoBehaviour
    {
        [Header("Scene & Loader")]
        [SerializeField] private AsyncSceneLoader sceneLoader = null;
        [SerializeField] private string gameplaySceneName = "main";
        [SerializeField] private string mainMenuSceneName = "MainMenu";

        [Header("UI References")]
        [SerializeField] private RawImage vignetteOverlay = null;
        [SerializeField] private Text timeSurvivedText = null;
        [SerializeField] private Text sonarPulsesText = null;
        [SerializeField] private Text objectivesText = null;

        private Texture2D cyanVignetteTexture;
        private AudioSource audioSource;
        private AudioClip victoryCueClip;

        private void Start()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (sceneLoader == null) sceneLoader = FindFirstObjectByType<AsyncSceneLoader>();

            PopulateStats();
            ApplyCyanVignette();
            PlayVictoryCue();
        }

        private void PopulateStats()
        {
            if (timeSurvivedText != null)
            {
                timeSurvivedText.text = $"TIME SURVIVED   {GameSessionStats.FormatTimeSurvived()}";
            }
            if (sonarPulsesText != null)
            {
                sonarPulsesText.text = $"SONAR PULSES USED   {GameSessionStats.SonarPulsesUsed}";
            }
            if (objectivesText != null)
            {
                string keyStatus = GameSessionStats.HasBedroomKey ? "KEY FOUND" : "BYPASSED";
                objectivesText.text = $"CRESTS UNLOCKED   {Mathf.Max(GameSessionStats.CrestsCollected, 3)} / 3   |   BEDROOM {keyStatus}";
            }
        }

        private void ApplyCyanVignette()
        {
            if (vignetteOverlay == null) return;

            const int size = 128;
            cyanVignetteTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "VictoryCyanVignette_Runtime",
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
                    float edge = Mathf.Clamp01((dist - 0.45f) / 0.85f);
                    float smooth = edge * edge * (3f - 2f * edge);
                    byte a = (byte)Mathf.RoundToInt(smooth * 0.34f * 255f);
                    pixels[y * size + x] = new Color32(56, 189, 248, a);
                }
            }

            cyanVignetteTexture.SetPixels32(pixels);
            cyanVignetteTexture.Apply(false, true);
            vignetteOverlay.texture = cyanVignetteTexture;
            vignetteOverlay.color = Color.white;
        }

        private void PlayVictoryCue()
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 0f;
            audioSource.playOnAwake = false;
            audioSource.volume = 0.52f;

            AudioClip studioClip = Resources.Load<AudioClip>("Audio/Horror/SFX_Victory_Cue");
            if (studioClip != null)
            {
                audioSource.PlayOneShot(studioClip, 0.78f);
                return;
            }

            victoryCueClip = CreateReliefChimeClip();
            if (victoryCueClip != null)
            {
                audioSource.PlayOneShot(victoryCueClip, 0.7f);
            }
        }

        private static AudioClip CreateReliefChimeClip()
        {
            const int sampleRate = 22050;
            const float duration = 2.4f;
            int totalSamples = Mathf.RoundToInt(sampleRate * duration);
            float[] data = new float[totalSamples];

            // Warm Cmaj9 ambient relief chord (C4, G4, D5, E5) with gentle exponential decay
            float[] freqs = { 261.63f, 392.00f, 587.33f, 659.25f };
            float[] amps = { 0.34f, 0.24f, 0.16f, 0.14f };

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;
                float attack = Mathf.Clamp01(t / 0.18f);
                float decay = Mathf.Exp(-t * 1.45f);
                float env = attack * decay;

                float sample = 0f;
                for (int n = 0; n < freqs.Length; n++)
                {
                    sample += Mathf.Sin(2f * Mathf.PI * freqs[n] * t) * amps[n];
                }
                data[i] = Mathf.Clamp(sample * env, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("VictoryReliefCue", totalSamples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void PlayAgain()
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
            if (cyanVignetteTexture != null)
            {
                Destroy(cyanVignetteTexture);
                cyanVignetteTexture = null;
            }
            if (victoryCueClip != null)
            {
                Destroy(victoryCueClip);
                victoryCueClip = null;
            }
        }
    }
}
