using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SilentWorld.UI
{
    using SilentWorld.Player;

    [DisallowMultipleComponent]
    public class PauseMenuController : MonoBehaviour
    {
        public static bool IsPaused { get; private set; } = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticPauseState()
        {
            IsPaused = false;
        }

        [Header("Menu Views")]
        [SerializeField] private GameObject pauseMenuRoot = null;
        [SerializeField] private GameObject mainPauseView = null;
        [SerializeField] private GameObject optionsView = null;
        [SerializeField] private GameObject controlsView = null;
        [SerializeField] private GameObject exitDialogView = null;

        [Header("Main Pause Buttons")]
        [SerializeField] private Button resumeButton = null;
        [SerializeField] private Button optionsButton = null;
        [SerializeField] private Button exitButton = null;

        [Header("Options - Audio & Sensitivity")]
        [SerializeField] private Slider volumeSlider = null;
        [SerializeField] private Text volumePercentageText = null;
        [SerializeField] private Slider mouseSensitivitySlider = null;
        [SerializeField] private Text mouseSensitivityValueText = null;
        [SerializeField] private Slider cameraSensitivitySlider = null;
        [SerializeField] private Text cameraSensitivityValueText = null;

        [Header("Options - Controls & Navigation")]
        [SerializeField] private Button controlsButton = null;
        [SerializeField] private Button controlsBackButton = null;
        [SerializeField] private Button optionsBackButton = null;

        [Header("Options - Target FPS")]
        [SerializeField] private Button fps30Button = null;
        [SerializeField] private Button fps60Button = null;
        [SerializeField] private Button fps90Button = null;
        [SerializeField] private Button fps120Button = null;
        [SerializeField] private Button fpsUnlimitedButton = null;
        [SerializeField] private Text currentFpsLabel = null;

        [Header("Exit Dialog References")]
        [SerializeField] private Text exitDialogMessageText = null;
        [SerializeField] private Button confirmExitButton = null;
        [SerializeField] private Button cancelExitButton = null;

        [Header("Scene & Player References")]
        [SerializeField] private string mainMenuSceneName = "MainMenu";
        [SerializeField] private SimpleFirstPersonController playerController = null;

        private readonly Color buttonSelectedColor = new Color(0f, 0.9f, 1f, 1f);
        private readonly Color buttonNormalColor = new Color(0.2f, 0.25f, 0.3f, 1f);

        private void Awake()
        {
            EnsureEventSystemAndRaycaster();

            if (playerController == null)
            {
                playerController = FindFirstObjectByType<SimpleFirstPersonController>();
            }

            if (resumeButton != null) resumeButton.onClick.AddListener(ResumeGame);
            if (optionsButton != null) optionsButton.onClick.AddListener(OpenOptions);
            if (exitButton != null) exitButton.onClick.AddListener(ExitToMainMenu);

            if (controlsButton != null) controlsButton.onClick.AddListener(OpenControls);
            if (controlsBackButton != null) controlsBackButton.onClick.AddListener(OpenOptions);
            if (optionsBackButton != null) optionsBackButton.onClick.AddListener(BackToMainPause);

            if (confirmExitButton != null) confirmExitButton.onClick.AddListener(ExitToMainMenu);
            if (cancelExitButton != null) cancelExitButton.onClick.AddListener(CancelExit);

            if (volumeSlider != null)
            {
                volumeSlider.minValue = 0f;
                volumeSlider.maxValue = 1f;
                float savedVol = PlayerPrefs.GetFloat("SW_MasterVolume", AudioListener.volume);
                AudioListener.volume = Mathf.Clamp01(savedVol);
                volumeSlider.value = AudioListener.volume;
                volumeSlider.onValueChanged.AddListener(OnVolumeChanged);
                UpdateVolumeLabel(volumeSlider.value);
            }

            if (mouseSensitivitySlider != null)
            {
                mouseSensitivitySlider.minValue = 0.03f;
                mouseSensitivitySlider.maxValue = 0.60f;
                float currentMouse = playerController != null ? playerController.MouseSensitivity : PlayerPrefs.GetFloat("SW_MouseSensitivity", 0.15f);
                mouseSensitivitySlider.value = Mathf.Clamp(currentMouse, 0.03f, 0.60f);
                mouseSensitivitySlider.onValueChanged.AddListener(OnMouseSensitivityChanged);
                UpdateMouseSensitivityLabel(mouseSensitivitySlider.value);
            }

            if (cameraSensitivitySlider != null)
            {
                cameraSensitivitySlider.minValue = 0.4f;
                cameraSensitivitySlider.maxValue = 2.5f;
                float currentCam = playerController != null ? playerController.CameraSensitivity : PlayerPrefs.GetFloat("SW_CameraSensitivity", 1.0f);
                cameraSensitivitySlider.value = Mathf.Clamp(currentCam, 0.4f, 2.5f);
                cameraSensitivitySlider.onValueChanged.AddListener(OnCameraSensitivityChanged);
                UpdateCameraSensitivityLabel(cameraSensitivitySlider.value);
            }

            if (fps30Button != null) fps30Button.onClick.AddListener(() => SetTargetFps(30));
            if (fps60Button != null) fps60Button.onClick.AddListener(() => SetTargetFps(60));
            if (fps90Button != null) fps90Button.onClick.AddListener(() => SetTargetFps(90));
            if (fps120Button != null) fps120Button.onClick.AddListener(() => SetTargetFps(120));
            if (fpsUnlimitedButton != null) fpsUnlimitedButton.onClick.AddListener(() => SetTargetFps(-1));

            SetTargetFps(60);
        }

        private void Start()
        {
            CloseAllMenus();
            IsPaused = false;
            Time.timeScale = 1f;
        }

        private void EnsureEventSystemAndRaycaster()
        {
            EventSystem es = EventSystem.current ?? FindFirstObjectByType<EventSystem>();
            if (es == null)
            {
                GameObject esGo = new GameObject("EventSystem");
                es = esGo.AddComponent<EventSystem>();
                esGo.AddComponent<InputSystemUIInputModule>();
            }
            else if (es.GetComponent<InputSystemUIInputModule>() == null)
            {
                StandaloneInputModule legacy = es.GetComponent<StandaloneInputModule>();
                if (legacy != null) Destroy(legacy);
                es.gameObject.AddComponent<InputSystemUIInputModule>();
            }

            if (pauseMenuRoot != null)
            {
                Canvas parentCanvas = pauseMenuRoot.GetComponentInParent<Canvas>(true);
                if (parentCanvas != null)
                {
                    if (!parentCanvas.gameObject.activeSelf) parentCanvas.gameObject.SetActive(true);
                    if (parentCanvas.sortingOrder < 250) parentCanvas.sortingOrder = 250;
                    if (parentCanvas.GetComponent<GraphicRaycaster>() == null)
                    {
                        parentCanvas.gameObject.AddComponent<GraphicRaycaster>();
                    }
                }
            }
        }

        private void Update()
        {
            HandlePauseInput();
        }

        private void HandlePauseInput()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (SurvivalJournalUIController.IsOpen && SurvivalJournalUIController.Instance != null)
                {
                    SurvivalJournalUIController.Instance.CloseJournal();
                    return;
                }

                if (InventoryMenuController.IsOpen && InventoryMenuController.Instance != null)
                {
                    InventoryMenuController.Instance.CloseInventory();
                    return;
                }

                if (!IsPaused)
                {
                    PauseGame();
                }
                else
                {
                    if (controlsView != null && controlsView.activeSelf)
                    {
                        OpenOptions();
                    }
                    else if (optionsView != null && optionsView.activeSelf)
                    {
                        BackToMainPause();
                    }
                    else if (exitDialogView != null && exitDialogView.activeSelf)
                    {
                        CancelExit();
                    }
                    else
                    {
                        ResumeGame();
                    }
                }
            }
        }

        public void PauseGame()
        {
            IsPaused = true;
            Time.timeScale = 0f;

            if (pauseMenuRoot != null) pauseMenuRoot.SetActive(true);
            if (mainPauseView != null) mainPauseView.SetActive(true);
            if (optionsView != null) optionsView.SetActive(false);
            if (controlsView != null) controlsView.SetActive(false);
            if (exitDialogView != null) exitDialogView.SetActive(false);

            if (playerController != null)
            {
                playerController.SetCursorLock(false);
            }
            else
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        public void ResumeGame()
        {
            IsPaused = false;
            Time.timeScale = 1f;
            CloseAllMenus();

            if (playerController != null)
            {
                playerController.SetCursorLock(true);
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void CloseAllMenus()
        {
            if (pauseMenuRoot != null) pauseMenuRoot.SetActive(false);
            if (mainPauseView != null) mainPauseView.SetActive(false);
            if (optionsView != null) optionsView.SetActive(false);
            if (controlsView != null) controlsView.SetActive(false);
            if (exitDialogView != null) exitDialogView.SetActive(false);
        }

        public void OpenOptions()
        {
            if (mainPauseView != null) mainPauseView.SetActive(false);
            if (optionsView != null) optionsView.SetActive(true);
            if (controlsView != null) controlsView.SetActive(false);
            if (exitDialogView != null) exitDialogView.SetActive(false);
        }

        public void OpenControls()
        {
            if (mainPauseView != null) mainPauseView.SetActive(false);
            if (optionsView != null) optionsView.SetActive(false);
            if (controlsView != null) controlsView.SetActive(true);
            if (exitDialogView != null) exitDialogView.SetActive(false);
        }

        public void BackToMainPause()
        {
            if (optionsView != null) optionsView.SetActive(false);
            if (controlsView != null) controlsView.SetActive(false);
            if (exitDialogView != null) exitDialogView.SetActive(false);
            if (mainPauseView != null) mainPauseView.SetActive(true);
        }

        public void CancelExit()
        {
            if (exitDialogView != null) exitDialogView.SetActive(false);
            if (mainPauseView != null) mainPauseView.SetActive(true);
        }

        public void ExitToMainMenu()
        {
            IsPaused = false;
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            string target = string.IsNullOrEmpty(mainMenuSceneName) ? "MainMenu" : mainMenuSceneName;
            if (Application.CanStreamedLevelBeLoaded(target))
            {
                SceneManager.LoadScene(target, LoadSceneMode.Single);
            }
            else
            {
                Debug.LogWarning($"[PauseMenu] Scene '{target}' is not in Build Settings. Returning to scene index 0.");
                SceneManager.LoadScene(0, LoadSceneMode.Single);
            }
        }

        private void OnVolumeChanged(float volume)
        {
            float clamped = Mathf.Clamp01(volume);
            AudioListener.volume = clamped;
            PlayerPrefs.SetFloat("SW_MasterVolume", clamped);
            UpdateVolumeLabel(clamped);
        }

        private void UpdateVolumeLabel(float volume)
        {
            if (volumePercentageText != null)
            {
                volumePercentageText.text = $"{Mathf.RoundToInt(volume * 100f)}%";
            }
        }

        private void OnMouseSensitivityChanged(float value)
        {
            if (playerController != null)
            {
                playerController.MouseSensitivity = value;
            }
            else
            {
                PlayerPrefs.SetFloat("SW_MouseSensitivity", value);
            }
            UpdateMouseSensitivityLabel(value);
        }

        private void UpdateMouseSensitivityLabel(float value)
        {
            if (mouseSensitivityValueText != null)
            {
                mouseSensitivityValueText.text = $"{Mathf.RoundToInt((value / 0.15f) * 100f)}%";
            }
        }

        private void OnCameraSensitivityChanged(float value)
        {
            if (playerController != null)
            {
                playerController.CameraSensitivity = value;
            }
            else
            {
                PlayerPrefs.SetFloat("SW_CameraSensitivity", value);
            }
            UpdateCameraSensitivityLabel(value);
        }

        private void UpdateCameraSensitivityLabel(float value)
        {
            if (cameraSensitivityValueText != null)
            {
                cameraSensitivityValueText.text = $"{value:F1}x";
            }
        }

        public void SetTargetFps(int fps)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = fps;

            if (currentFpsLabel != null)
            {
                currentFpsLabel.text = fps > 0 ? $"TARGET FPS: {fps}" : "TARGET FPS: UNLIMITED";
            }

            UpdateButtonHighlight(fps30Button, fps == 30);
            UpdateButtonHighlight(fps60Button, fps == 60);
            UpdateButtonHighlight(fps90Button, fps == 90);
            UpdateButtonHighlight(fps120Button, fps == 120);
            UpdateButtonHighlight(fpsUnlimitedButton, fps == -1);
        }

        private void UpdateButtonHighlight(Button button, bool isSelected)
        {
            if (button == null) return;

            ColorBlock colors = button.colors;
            colors.normalColor = isSelected ? buttonSelectedColor : buttonNormalColor;
            colors.selectedColor = isSelected ? buttonSelectedColor : buttonNormalColor;
            button.colors = colors;

            Text btnText = button.GetComponentInChildren<Text>();
            if (btnText != null)
            {
                btnText.color = isSelected ? Color.black : Color.white;
            }
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            IsPaused = false;
        }
    }
}
