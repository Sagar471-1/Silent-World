using UnityEngine;
using UnityEngine.UIElements;

namespace SilentWorld.UI
{
    using DesignSystem.Runtime.Controls;
    using DesignSystem.Runtime.Theme.Applier;
    using DesignSystem.Runtime.Theme.Data;
    using SilentWorld.Core;
    using SilentWorld.Interaction;
    using SilentWorld.Player;
    using SilentWorld.Sonar;

    /// <summary>
    /// Modern dark horror HUD and screen VFX controller built on Unity UI Toolkit + DesignSystem.
    /// Drives the Sonar progress ring/bar + charge pips, Stamina bar, Health bar with damage trail,
    /// hiding indicator, damage/sonar vignettes, expanding crosshair ripple, key/crest chips, and toasts.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public class DesignSystemHUDController : MonoBehaviour
    {
        [Header("UI Toolkit Theme & Stylesheets")]
        [SerializeField] private StyleSheet designSystemStyleSheet;
        [SerializeField] private StyleSheet hudStyleSheet;
        [SerializeField] private ThemeData darkThemeAsset;

        [Header("System References")]
        [SerializeField] private SonarEnergySystem energySystem;
        [SerializeField] private SonarController sonarController;
        [SerializeField] private PlayerStamina staminaSystem;
        [SerializeField] private PlayerHealth healthSystem;
        [SerializeField] private PlayerInteractor playerInteractor;
        [SerializeField] private PlayerInventory playerInventory;

        private UIDocument uiDoc;
        private VisualElement rootEl;

        // VFX overlays
        private VisualElement damageVignette;
        private VisualElement sonarVignette;
        private VisualElement hidingVignette;
        private VisualElement sonarRipple;
        private VisualElement crosshair;
        private VisualElement promptPill;
        private Label promptLabel;
        private VisualElement hidingBanner;

        // Objective chips
        private VisualElement keyChip;
        private Label keyLabel;
        private VisualElement crestChip;
        private Label crestLabel;

        // Sonar gauge + meter
        private DsProgressRing sonarRing;
        private Label sonarChargesBadge;
        private VisualElement sonarPip1;
        private VisualElement sonarPip2;
        private Label sonarStatusLabel;
        private VisualElement sonarFill;
        private Label sonarBarLabel;

        // Stamina meter
        private VisualElement staminaFill;
        private Label staminaValueLabel;
        private Label staminaBarLabel;

        // Health meter + damage trail
        private VisualElement healthFill;
        private VisualElement healthTrail;
        private Label healthValueLabel;
        private Label healthBarLabel;

        private float damageFlashAlpha = 0f;
        private float sonarFlashAlpha = 0f;
        private float rippleTimer = -1f;
        private float lastHealth = 100f;
        private float healthTrailPct = 100f;
        private Texture2D damageEdgeVignetteTex;

        private void Awake()
        {
            uiDoc = GetComponent<UIDocument>();

            if (energySystem == null) energySystem = FindFirstObjectByType<SonarEnergySystem>();
            if (sonarController == null) sonarController = FindFirstObjectByType<SonarController>();
            if (staminaSystem == null) staminaSystem = FindFirstObjectByType<PlayerStamina>();
            if (healthSystem == null) healthSystem = FindFirstObjectByType<PlayerHealth>();
            if (playerInteractor == null) playerInteractor = FindFirstObjectByType<PlayerInteractor>();
            if (playerInventory == null) playerInventory = FindFirstObjectByType<PlayerInventory>();
        }

        private void OnEnable()
        {
            BindVisualTree();

            if (sonarController != null) sonarController.OnPulseEmitted += HandleSonarPulseEmitted;
            if (healthSystem != null)
            {
                lastHealth = healthSystem.CurrentHealth;
                healthTrailPct = healthSystem.HealthNormalized * 100f;
                healthSystem.OnHealthChanged += HandleHealthChanged;
            }
            if (playerInteractor != null) playerInteractor.OnFeedbackShown += HandleFeedbackToast;
            if (playerInventory != null) playerInventory.OnItemAdded += HandleInventoryAdded;
        }

        private void OnDisable()
        {
            if (sonarController != null) sonarController.OnPulseEmitted -= HandleSonarPulseEmitted;
            if (healthSystem != null) healthSystem.OnHealthChanged -= HandleHealthChanged;
            if (playerInteractor != null) playerInteractor.OnFeedbackShown -= HandleFeedbackToast;
            if (playerInventory != null) playerInventory.OnItemAdded -= HandleInventoryAdded;
        }

        private void BindVisualTree()
        {
            if (uiDoc == null) return;
            VisualElement docRoot = uiDoc.rootVisualElement;
            if (docRoot == null) return;

            StyleSheet dsSheet = designSystemStyleSheet != null
                ? designSystemStyleSheet
                : Resources.Load<StyleSheet>("UI/Styles/DesignSystem/DesignSystem");
            if (dsSheet != null && !docRoot.styleSheets.Contains(dsSheet))
            {
                docRoot.styleSheets.Add(dsSheet);
            }

            if (hudStyleSheet != null && !docRoot.styleSheets.Contains(hudStyleSheet))
            {
                docRoot.styleSheets.Add(hudStyleSheet);
            }

            ThemeData theme = darkThemeAsset != null
                ? darkThemeAsset
                : Resources.Load<ThemeData>("UI/Themes/Dark");
            if (theme != null)
            {
                ThemeRuntime.Apply(docRoot, theme);
            }

            rootEl = docRoot.Q<VisualElement>("sw-hud-root") ?? docRoot;

            damageVignette = rootEl.Q<VisualElement>("sw-damage-vignette");
            if (damageVignette != null)
            {
                EnsureDamageEdgeVignetteTexture();
                damageVignette.style.backgroundColor = new StyleColor(Color.clear);
                damageVignette.style.borderTopWidth = 0f;
                damageVignette.style.borderBottomWidth = 0f;
                damageVignette.style.borderLeftWidth = 0f;
                damageVignette.style.borderRightWidth = 0f;
                damageVignette.style.backgroundImage = new StyleBackground(damageEdgeVignetteTex);
            }
            sonarVignette = rootEl.Q<VisualElement>("sw-sonar-vignette");
            hidingVignette = rootEl.Q<VisualElement>("sw-hiding-vignette");
            sonarRipple = rootEl.Q<VisualElement>("sw-sonar-ripple");
            crosshair = rootEl.Q<VisualElement>("sw-crosshair");
            promptPill = rootEl.Q<VisualElement>("sw-prompt-pill");
            promptLabel = rootEl.Q<Label>("sw-prompt-text");
            hidingBanner = rootEl.Q<VisualElement>("sw-hiding-banner");

            keyChip = rootEl.Q<VisualElement>("sw-key-chip");
            keyLabel = rootEl.Q<Label>("sw-key-label");
            crestChip = rootEl.Q<VisualElement>("sw-crest-chip");
            crestLabel = rootEl.Q<Label>("sw-crest-label");

            sonarRing = rootEl.Q<DsProgressRing>("sw-sonar-ring");
            sonarChargesBadge = rootEl.Q<Label>("sw-sonar-charges-badge");
            sonarPip1 = rootEl.Q<VisualElement>("sw-pip-1");
            sonarPip2 = rootEl.Q<VisualElement>("sw-pip-2");
            sonarStatusLabel = rootEl.Q<Label>("sw-sonar-status");
            sonarFill = rootEl.Q<VisualElement>("sw-sonar-fill");
            sonarBarLabel = rootEl.Q<Label>("sw-sonar-label");

            staminaFill = rootEl.Q<VisualElement>("sw-stamina-fill");
            staminaValueLabel = rootEl.Q<Label>("sw-stamina-value");
            staminaBarLabel = rootEl.Q<Label>("sw-stamina-label");

            healthFill = rootEl.Q<VisualElement>("sw-health-fill");
            healthTrail = rootEl.Q<VisualElement>("sw-health-trail");
            healthValueLabel = rootEl.Q<Label>("sw-health-value");
            healthBarLabel = rootEl.Q<Label>("sw-health-label");

            RefreshObjectives();
        }

        private void Update()
        {
            if (rootEl == null)
            {
                BindVisualTree();
                if (rootEl == null) return;
            }

            UpdateSonarUI();
            UpdateStaminaUI();
            UpdateHealthUI();
            UpdateInteractionUI();
            UpdateHidingAndVFX();
        }

        private void UpdateSonarUI()
        {
            if (energySystem == null) return;

            float norm = energySystem.EnergyNormalized;
            float pct = norm * 100f;
            bool canPulse = energySystem.CanPulseNow;
            int maxCharges = energySystem.PulseCost > 0f
                ? Mathf.Max(1, Mathf.FloorToInt((energySystem.MaxEnergy + 0.01f) / energySystem.PulseCost))
                : 1;
            int charges = energySystem.PulseCost > 0f
                ? Mathf.FloorToInt((energySystem.CurrentEnergy + 0.01f) / energySystem.PulseCost)
                : (canPulse ? 1 : 0);

            if (sonarRing != null)
            {
                sonarRing.value = norm;
                sonarRing.EnableInClassList("is-recharging", !canPulse);
            }

            if (sonarChargesBadge != null) sonarChargesBadge.text = canPulse ? "READY" : $"{energySystem.RemainingRechargeSeconds:0.0}s";
            if (sonarPip1 != null) sonarPip1.EnableInClassList("is-filled", charges >= 1);
            if (sonarPip2 != null)
            {
                sonarPip2.style.display = maxCharges >= 2 ? DisplayStyle.Flex : DisplayStyle.None;
                sonarPip2.EnableInClassList("is-filled", charges >= 2);
            }

            if (sonarFill != null) sonarFill.style.width = Length.Percent(pct);

            if (sonarStatusLabel != null)
            {
                sonarStatusLabel.text = canPulse ? "READY · [E]" : $"COOLDOWN · {energySystem.RemainingRechargeSeconds:0.0}s";
            }

            if (sonarBarLabel != null)
            {
                sonarBarLabel.text = canPulse
                    ? (maxCharges > 1 ? $"100% · {charges} PULSES" : "100% · SONAR READY")
                    : $"RECHARGING · {Mathf.FloorToInt(pct)}%";
            }
        }

        private void UpdateStaminaUI()
        {
            if (staminaSystem == null) return;

            float norm = staminaSystem.StaminaNormalized;
            float pct = norm * 100f;
            int cur = Mathf.CeilToInt(staminaSystem.CurrentStamina);
            int max = Mathf.CeilToInt(staminaSystem.MaxStamina);

            if (staminaFill != null)
            {
                staminaFill.style.width = Length.Percent(pct);
                staminaFill.EnableInClassList("is-danger", norm < 0.2f);
            }
            if (staminaValueLabel != null) staminaValueLabel.text = $"{Mathf.CeilToInt(pct)}%";
            if (staminaBarLabel != null) staminaBarLabel.text = $"{cur} / {max}";
        }

        private void UpdateHealthUI()
        {
            if (healthSystem == null) return;

            float norm = healthSystem.HealthNormalized;
            float pct = norm * 100f;
            int cur = Mathf.CeilToInt(healthSystem.CurrentHealth);
            int max = Mathf.CeilToInt(healthSystem.MaxHealth);

            if (healthTrailPct > pct)
            {
                healthTrailPct = Mathf.MoveTowards(healthTrailPct, pct, 24f * Time.deltaTime);
            }
            else
            {
                healthTrailPct = pct;
            }

            if (healthTrail != null) healthTrail.style.width = Length.Percent(healthTrailPct);

            if (healthFill != null)
            {
                healthFill.style.width = Length.Percent(pct);
                healthFill.EnableInClassList("is-warning", norm <= 0.55f && norm > 0.25f);
                healthFill.EnableInClassList("is-danger", norm <= 0.25f);
            }

            if (healthValueLabel != null) healthValueLabel.text = $"{cur} / {max}";
            if (healthBarLabel != null) healthBarLabel.text = $"{cur} / {max} HP";
        }

        private void UpdateInteractionUI()
        {
            if (playerInteractor == null) return;

            string msg = playerInteractor.CurrentPromptMessage;
            bool hasMsg = !string.IsNullOrEmpty(msg);

            if (promptPill != null) promptPill.EnableInClassList("is-visible", hasMsg);
            if (promptLabel != null) promptLabel.text = msg ?? string.Empty;
            if (crosshair != null) crosshair.EnableInClassList("is-target", playerInteractor.HasInteractableTarget);
        }

        private void UpdateHidingAndVFX()
        {
            bool isHidden = HidingSpotInteractable.ActiveHidingSpot != null;
            if (hidingBanner != null) hidingBanner.EnableInClassList("is-visible", isHidden);
            if (hidingVignette != null) hidingVignette.style.opacity = isHidden ? 0.85f : 0f;

            // Critical low-health heartbeat throb + hit flash (strictly along screen edges)
            float lowHpBase = 0f;
            if (healthSystem != null && !healthSystem.IsDead && healthSystem.HealthNormalized <= 0.30f)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 5.2f);
                lowHpBase = 0.25f + pulse * 0.60f;
            }

            if (damageFlashAlpha > 0f)
            {
                damageFlashAlpha = Mathf.Max(0f, damageFlashAlpha - Time.deltaTime * 1.4f);
            }
            if (damageVignette != null)
            {
                damageVignette.style.opacity = Mathf.Clamp01(Mathf.Max(damageFlashAlpha, lowHpBase));
            }

            // Sonar perimeter glow fade
            if (sonarFlashAlpha > 0f)
            {
                sonarFlashAlpha = Mathf.Max(0f, sonarFlashAlpha - Time.deltaTime * 1.15f);
            }
            if (sonarVignette != null)
            {
                sonarVignette.style.opacity = sonarFlashAlpha;
            }

            // Center expanding ring animation
            if (rippleTimer >= 0f && sonarRipple != null)
            {
                rippleTimer += Time.deltaTime;
                float t = rippleTimer / 0.55f;
                if (t >= 1f)
                {
                    rippleTimer = -1f;
                    sonarRipple.style.opacity = 0f;
                }
                else
                {
                    float s = Mathf.Lerp(0.45f, 3.6f, Mathf.SmoothStep(0f, 1f, t));
                    sonarRipple.style.scale = new StyleScale(new Scale(new Vector3(s, s, 1f)));
                    sonarRipple.style.opacity = Mathf.Lerp(0.85f, 0f, t);
                }
            }
        }

        private void HandleSonarPulseEmitted()
        {
            sonarFlashAlpha = 0.85f;
            rippleTimer = 0f;
        }

        private void HandleHealthChanged(float current, float max)
        {
            if (current < lastHealth)
            {
                damageFlashAlpha = 0.92f;
                if (rootEl != null && current <= 25f && current > 0f)
                {
                    DsToast.Show(rootEl, "CRITICAL HEALTH — FIND COVER!", "danger", 2600);
                }
            }
            lastHealth = current;
        }

        private void HandleInventoryAdded(string itemId, string displayName)
        {
            RefreshObjectives();
        }

        private void RefreshObjectives()
        {
            if (playerInventory == null) return;

            bool hasKey = playerInventory.HasItem(GameManager.ItemBedroomKey);
            if (keyChip != null) keyChip.EnableInClassList("is-collected", hasKey);
            if (keyLabel != null) keyLabel.text = hasKey ? "KEY: BEDROOM" : "KEY: MISSING";

            int crests = 0;
            if (playerInventory.HasItem(GameManager.ItemWestCrest)) crests++;
            if (playerInventory.HasItem(GameManager.ItemEastCrest)) crests++;
            if (playerInventory.HasItem(GameManager.ItemFinalRelic)) crests++;

            if (crestChip != null) crestChip.EnableInClassList("is-collected", crests >= 3);
            if (crestLabel != null) crestLabel.text = $"CRESTS: {crests} / 3";
        }

        private void HandleFeedbackToast(string message, float duration)
        {
            if (rootEl == null || string.IsNullOrEmpty(message)) return;

            string kind = "info";
            string lower = message.ToLowerInvariant();
            if (lower.Contains("collected") || lower.Contains("unlocked") || lower.Contains("restored") || lower.Contains("escaped") || lower.Contains("unsealed"))
            {
                kind = "success";
            }
            else if (lower.Contains("locked") || lower.Contains("sealed") || lower.Contains("unpowered") || lower.Contains("tripped") || lower.Contains("discordant"))
            {
                kind = "warning";
            }
            else if (lower.Contains("perished"))
            {
                kind = "danger";
            }

            int ms = Mathf.Clamp(Mathf.RoundToInt(duration * 1000f), 1400, 6000);
            DsToast.Show(rootEl, message, kind, ms);
        }

        private void EnsureDamageEdgeVignetteTexture()
        {
            if (damageEdgeVignetteTex != null) return;

            const int size = 128;
            damageEdgeVignetteTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "DamageEdgeVignette_Runtime",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = Mathf.Abs(((y + 0.5f) / size) - 0.5f) * 2f;
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(((x + 0.5f) / size) - 0.5f) * 2f;
                    float boxDist = Mathf.Max(dx, dy);
                    float radialDist = Mathf.Sqrt(dx * dx + dy * dy) * 0.78f;
                    float edgeDist = Mathf.Max(boxDist, radialDist);

                    // Keep the inner ~68% of the screen completely clear; glow only along the screen edges
                    float t = Mathf.Clamp01((edgeDist - 0.68f) / 0.32f);
                    float smooth = t * t * (3f - 2f * t);
                    float alpha = Mathf.Pow(smooth, 1.35f) * 0.90f;

                    byte r = (byte)Mathf.RoundToInt(Mathf.Lerp(210f, 245f, smooth));
                    byte g = (byte)Mathf.RoundToInt(Mathf.Lerp(18f, 36f, smooth));
                    byte b = (byte)Mathf.RoundToInt(Mathf.Lerp(32f, 48f, smooth));
                    byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f);

                    pixels[y * size + x] = new Color32(r, g, b, a);
                }
            }

            damageEdgeVignetteTex.SetPixels32(pixels);
            damageEdgeVignetteTex.Apply(false, true);
        }

        private void OnDestroy()
        {
            if (damageEdgeVignetteTex != null)
            {
                Destroy(damageEdgeVignetteTex);
                damageEdgeVignetteTex = null;
            }
        }
    }
}
