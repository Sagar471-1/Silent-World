using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SilentWorld.Core
{
    using SilentWorld.AI;
    using SilentWorld.Audio;
    using SilentWorld.Interaction;
    using SilentWorld.Player;
    using SilentWorld.Sonar;
    using SilentWorld.UI;

    [DisallowMultipleComponent]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public const string ItemBedroomKey = "BedroomKey";
        public const string ItemWestCrest = "WestCrest";
        public const string ItemEastCrest = "EastCrest";
        public const string ItemFinalRelic = "FinalEscapeRelic";

        public const string VictorySceneName = "VictoryScreen";
        public const string GameOverSceneName = "GameOverScreen";

        [Header("Player & Progression")]
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private PlayerInventory playerInventory;
        [SerializeField] private PlayerInteractor playerInteractor;
        [SerializeField] private SonarController sonarController;

        [Header("End-Screen Transition")]
        [SerializeField] private float endTransitionFadeSeconds = 1.0f;

        private bool hasEnded = false;

        public bool GameEnded => hasEnded;
        public bool PlayerEscaped { get; private set; } = false;

        private void Awake()
        {
            Instance = this;
            hasEnded = false;
            PlayerEscaped = false;

            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            GameSessionStats.ResetForNewRun();
            ApplyDarkAtmosphere();
        }

        private static void ApplyDarkAtmosphere()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.0004f, 0.0005f, 0.0008f, 1f);
            RenderSettings.ambientIntensity = 0f;
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
            RenderSettings.reflectionIntensity = 0f;
            RenderSettings.fog = true;
            RenderSettings.fogColor = Color.black;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 0.6f;
            RenderSettings.fogEndDistance = 4.5f;

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                mainCam.backgroundColor = Color.black;
            }
        }

        private void Start()
        {
            if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealth>();
            if (playerInventory == null) playerInventory = FindFirstObjectByType<PlayerInventory>();
            if (playerInteractor == null) playerInteractor = FindFirstObjectByType<PlayerInteractor>();
            if (sonarController == null) sonarController = FindFirstObjectByType<SonarController>();

            if (playerHealth != null)
            {
                playerHealth.OnPlayerDied += HandlePlayerDied;
                playerHealth.OnHealthChanged += HandleHealthChanged;
            }
            if (sonarController != null)
            {
                sonarController.OnPulseEmitted += HandleSonarPulseEmitted;
            }

            // Ensure the movie-grade horror soundscape director is active in gameplay
            if (HorrorSoundscapeManager.Instance == null)
            {
                GameObject soundscapeGo = new GameObject("HorrorSoundscapeManager");
                soundscapeGo.AddComponent<HorrorSoundscapeManager>();
            }

            // Ensure the [I] Inventory & Health Potion menu + mansion potion pickups are active
            if (InventoryMenuController.Instance == null)
            {
                GameObject invGo = new GameObject("InventoryMenuController");
                invGo.AddComponent<InventoryMenuController>();
            }

            // Ensure the collectible Survival Journal paper note & open-book UI are active
            if (SurvivalJournalUIController.Instance == null)
            {
                GameObject journalGo = new GameObject("SurvivalJournalUIController");
                journalGo.AddComponent<SurvivalJournalUIController>();
            }
        }

        private void Update()
        {
            if (!hasEnded && Time.timeScale > 0f)
            {
                GameSessionStats.AddSurvivalTime(Time.deltaTime);
            }
        }

        private void OnDestroy()
        {
            if (playerHealth != null)
            {
                playerHealth.OnPlayerDied -= HandlePlayerDied;
                playerHealth.OnHealthChanged -= HandleHealthChanged;
            }
            if (sonarController != null)
            {
                sonarController.OnPulseEmitted -= HandleSonarPulseEmitted;
            }
        }

        private void HandleSonarPulseEmitted()
        {
            if (!hasEnded)
            {
                GameSessionStats.RecordSonarPulse();
            }
        }

        private void HandlePlayerDied(string reason)
        {
            TriggerGameOver(reason);
        }

        private void HandleHealthChanged(float current, float max)
        {
            if (!hasEnded && current <= 0f)
            {
                string reason = playerHealth != null ? playerHealth.LastDeathReason : "You perished in the darkness.";
                TriggerGameOver(reason);
            }
        }

        public bool HasAllFrontDoorLocks()
        {
            if (playerInventory == null) return false;
            return playerInventory.HasItem(ItemWestCrest) &&
                   playerInventory.HasItem(ItemEastCrest) &&
                   playerInventory.HasItem(ItemFinalRelic);
        }

        public int GetUnlockedLockCount()
        {
            if (playerInventory == null) return 0;
            int count = 0;
            if (playerInventory.HasItem(ItemWestCrest)) count++;
            if (playerInventory.HasItem(ItemEastCrest)) count++;
            if (playerInventory.HasItem(ItemFinalRelic)) count++;
            return count;
        }

        public void TriggerEscapeVictory()
        {
            TriggerVictory();
        }

        public void TriggerVictory()
        {
            if (hasEnded) return;
            hasEnded = true;
            PlayerEscaped = true;

            SnapshotSessionStats(null);
            DisableGameplayControlsAndAI();

            if (playerInteractor != null)
            {
                playerInteractor.ShowFeedback("MAIN FRONT DOOR UNLOCKED — ESCAPING...", 2f);
            }
            Debug.Log("<color=#00E676><b>[SILENT WORLD]</b> VICTORY — All 3 Main Front Door Locks opened! Transitioning to VictoryScreen.</color>");
            StartCoroutine(FadeAndLoadEndScene(VictorySceneName, new Color(0.02f, 0.028f, 0.04f, 1f)));
        }

        public void TriggerGameOver(string reason = null)
        {
            if (hasEnded) return;
            hasEnded = true;
            PlayerEscaped = false;

            string finalReason = !string.IsNullOrWhiteSpace(reason)
                ? reason
                : (playerHealth != null ? playerHealth.LastDeathReason : "You perished in the darkness.");

            SnapshotSessionStats(finalReason);
            DisableGameplayControlsAndAI();

            Debug.Log($"<color=#FF1740><b>[SILENT WORLD]</b> GAME OVER — {finalReason} Transitioning to GameOverScreen.</color>");
            StartCoroutine(FadeAndLoadEndScene(GameOverSceneName, new Color(0.02f, 0.012f, 0.016f, 1f)));
        }

        private void SnapshotSessionStats(string deathReason)
        {
            bool hasKey = playerInventory != null && playerInventory.HasItem(ItemBedroomKey);
            GameSessionStats.RecordProgress(GetUnlockedLockCount(), hasKey);
            if (!string.IsNullOrWhiteSpace(deathReason))
            {
                GameSessionStats.SetDeathReason(deathReason);
            }
        }

        private void DisableGameplayControlsAndAI()
        {
            SimpleFirstPersonController fps = FindFirstObjectByType<SimpleFirstPersonController>();
            if (fps != null) fps.enabled = false;

            if (sonarController != null) sonarController.enabled = false;
            if (playerInteractor != null) playerInteractor.enabled = false;

            PauseMenuController pauseMenu = FindFirstObjectByType<PauseMenuController>();
            if (pauseMenu != null) pauseMenu.enabled = false;

            if (InventoryMenuController.Instance != null)
            {
                InventoryMenuController.Instance.CloseInventory();
                InventoryMenuController.Instance.enabled = false;
            }

            if (SurvivalJournalUIController.Instance != null)
            {
                SurvivalJournalUIController.Instance.CloseJournal();
                SurvivalJournalUIController.Instance.enabled = false;
            }

            foreach (StalkerAI stalker in FindObjectsByType<StalkerAI>(FindObjectsSortMode.None))
            {
                if (stalker != null) stalker.enabled = false;
            }

            foreach (ShadowHazard shadow in FindObjectsByType<ShadowHazard>(FindObjectsSortMode.None))
            {
                if (shadow != null) shadow.enabled = false;
            }

            foreach (NavMeshAgent navAgent in FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None))
            {
                if (navAgent != null && navAgent.isActiveAndEnabled && navAgent.isOnNavMesh)
                {
                    navAgent.isStopped = true;
                    navAgent.velocity = Vector3.zero;
                }
            }
        }

        private IEnumerator FadeAndLoadEndScene(string targetScene, Color fadeColor)
        {
            Time.timeScale = 1f;

            // Create a top-most FadeOverlay (reusing SonarHUD_Canvas when active, else a dedicated sortOrder=500 overlay)
            Canvas fadeCanvas = null;
            GameObject hudCanvasGo = GameObject.Find("SonarHUD_Canvas");
            if (hudCanvasGo != null && hudCanvasGo.activeInHierarchy)
            {
                fadeCanvas = hudCanvasGo.GetComponent<Canvas>();
            }

            GameObject overlayParent = fadeCanvas != null ? fadeCanvas.gameObject : null;
            if (overlayParent == null)
            {
                overlayParent = new GameObject("EndTransition_Canvas");
                Canvas c = overlayParent.AddComponent<Canvas>();
                c.renderMode = RenderMode.ScreenSpaceOverlay;
                c.sortingOrder = 500;
                overlayParent.AddComponent<CanvasScaler>();
            }

            GameObject fadeGo = new GameObject("FadeOverlay", typeof(RectTransform));
            fadeGo.transform.SetParent(overlayParent.transform, false);
            fadeGo.transform.SetAsLastSibling();

            RectTransform rt = fadeGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Image fadeImg = fadeGo.AddComponent<Image>();
            fadeImg.raycastTarget = true;
            fadeImg.color = new Color(fadeColor.r, fadeColor.g, fadeColor.b, 0f);

            float duration = Mathf.Clamp(endTransitionFadeSeconds, 0.5f, 2.0f);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = t * t * (3f - 2f * t);
                fadeImg.color = new Color(fadeColor.r, fadeColor.g, fadeColor.b, eased);
                yield return null;
            }

            fadeImg.color = new Color(fadeColor.r, fadeColor.g, fadeColor.b, 1f);

            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (Application.CanStreamedLevelBeLoaded(targetScene))
            {
                SceneManager.LoadScene(targetScene, LoadSceneMode.Single);
            }
            else
            {
                Debug.LogError($"[GameManager] End scene '{targetScene}' is not in Build Settings. Run 'Silent World/Build Victory & Game Over Screens'.");
            }
        }

        public void RestartMainScene()
        {
            Time.timeScale = 1f;
            GameSessionStats.ResetForNewRun();
            Scene current = SceneManager.GetActiveScene();
            SceneManager.LoadScene(current.name, LoadSceneMode.Single);
        }
    }
}
