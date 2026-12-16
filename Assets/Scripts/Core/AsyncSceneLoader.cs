using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SilentWorld.Core
{
    /// <summary>
    /// Asynchronous scene loader with a minimum display duration, progress bar smoothing,
    /// percentage readout, and rotating/static control hints for Silent World.
    /// </summary>
    public class AsyncSceneLoader : MonoBehaviour
    {
        [Header("Loading Screen UI References")]
        [SerializeField] private GameObject loadingScreenCanvas = null;
        [SerializeField] private Slider progressBar = null;
        [SerializeField] private Image progressFillImage = null;
        [SerializeField] private Text progressPercentText = null;
        [SerializeField] private Text statusTitleText = null;
        [SerializeField] private Text controlHintText = null;

        [Header("Loading Behavior")]
        [SerializeField] private string defaultGameScene = "main";
        [SerializeField] private float minimumDisplaySeconds = 1.5f;
        [SerializeField] private float progressSmoothSpeed = 4.5f;
        [SerializeField] private float hintRotateInterval = 3.5f;

        [Header("Control Hints")]
        [SerializeField] private string[] controlHints = new string[]
        {
            "Press [E] to pulse Sonar. Enemies hear Shift sprints and sonar waves. Press [C] to toggle 1st/3rd Person.",
            "Normal walking [WASD] is slow and 100% silent. Press [F] to interact with keys, doors, riddles, and hiding spots.",
            "Hold [Shift] to sprint faster, but watch your stamina and noise — The Stalker hunts by sound."
        };

        private bool isLoading = false;

        private void Awake()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (loadingScreenCanvas != null)
            {
                loadingScreenCanvas.SetActive(false);
            }
        }

        public void LoadDefaultGameScene()
        {
            LoadGameScene(defaultGameScene);
        }

        public void LoadGameScene(string sceneName)
        {
            if (isLoading) return;
            string target = string.IsNullOrEmpty(sceneName) ? defaultGameScene : sceneName;
            StartCoroutine(LoadSceneRoutine(target));
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private IEnumerator LoadSceneRoutine(string sceneName)
        {
            isLoading = true;
            Time.timeScale = 1f;

            if (loadingScreenCanvas != null)
            {
                loadingScreenCanvas.SetActive(true);
            }

            if (statusTitleText != null)
            {
                statusTitleText.text = "Entering the House...";
            }

            int hintIndex = 0;
            float hintTimer = 0f;
            if (controlHintText != null && controlHints != null && controlHints.Length > 0)
            {
                controlHintText.text = controlHints[0];
            }

            UpdateProgressVisuals(0f);

            AsyncOperation loadOp = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            if (loadOp == null)
            {
                Debug.LogError($"[AsyncSceneLoader] Failed to start loading scene '{sceneName}'. Ensure it is added to Build Settings.");
                isLoading = false;
                if (loadingScreenCanvas != null) loadingScreenCanvas.SetActive(false);
                yield break;
            }

            loadOp.allowSceneActivation = false;

            float elapsed = 0f;
            float displayedProgress = 0f;

            while (!loadOp.isDone)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;

                if (controlHintText != null && controlHints != null && controlHints.Length > 1)
                {
                    hintTimer += dt;
                    if (hintTimer >= hintRotateInterval)
                    {
                        hintTimer = 0f;
                        hintIndex = (hintIndex + 1) % controlHints.Length;
                        controlHintText.text = controlHints[hintIndex];
                    }
                }

                // Unity reports load progress in [0..0.9] while allowSceneActivation is false
                float rawNormalized = Mathf.Clamp01(loadOp.progress / 0.9f);
                float timeCap = minimumDisplaySeconds > 0.01f ? Mathf.Clamp01(elapsed / minimumDisplaySeconds) : 1f;
                float targetProgress = Mathf.Min(rawNormalized, timeCap);

                displayedProgress = Mathf.MoveTowards(displayedProgress, targetProgress, dt * progressSmoothSpeed);
                UpdateProgressVisuals(displayedProgress);

                if (loadOp.progress >= 0.9f && elapsed >= minimumDisplaySeconds && displayedProgress >= 0.99f)
                {
                    UpdateProgressVisuals(1f);
                    loadOp.allowSceneActivation = true;
                }

                yield return null;
            }

            isLoading = false;
        }

        private void UpdateProgressVisuals(float normalized)
        {
            float clamped = Mathf.Clamp01(normalized);
            if (progressBar != null)
            {
                progressBar.value = clamped;
            }
            if (progressFillImage != null)
            {
                progressFillImage.fillAmount = clamped;
            }
            if (progressPercentText != null)
            {
                progressPercentText.text = $"{Mathf.RoundToInt(clamped * 100f)}%";
            }
        }
    }
}
