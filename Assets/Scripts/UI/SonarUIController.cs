using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace SilentWorld.UI
{
    using SilentWorld.Interaction;
    using SilentWorld.Player;
    using SilentWorld.Sonar;

    public class SonarUIController : MonoBehaviour
    {
        [Header("System References")]
        [SerializeField] private SonarEnergySystem energySystem;
        [SerializeField] private SonarController sonarController;
        [SerializeField] private PlayerStamina staminaSystem;
        [SerializeField] private PlayerHealth healthSystem;
        [SerializeField] private PlayerInteractor playerInteractor;

        [Header("1. Sonar Bar (Top)")]
        [SerializeField] private Image sonarFillImage;
        [SerializeField] private Text sonarLabelText;
        [SerializeField] private Text sonarStatusText;
        [SerializeField] private Image sonarIconImage;
        [SerializeField] private Image sonarOutlineImage;
        [SerializeField] private Material sonarMaterial;
        [SerializeField] private Color sonarReadyColor = new Color(0f, 0.9f, 1f, 1f);
        [SerializeField] private Color sonarRechargeColor = new Color(0.6f, 0.72f, 0.85f, 0.75f);

        [Header("2. Stamina Bar (Middle)")]
        [SerializeField] private Image staminaFillImage;
        [SerializeField] private Text staminaLabelText;
        [SerializeField] private Text staminaValueText;
        [SerializeField] private Image staminaIconImage;
        [SerializeField] private Image staminaOutlineImage;
        [SerializeField] private Material staminaMaterial;
        [SerializeField] private Color staminaColor = new Color(1.0f, 0.65f, 0.15f, 1f);

        [Header("3. Health Bar (Bottom)")]
        [SerializeField] private Image healthFillImage;
        [SerializeField] private Text healthLabelText;
        [SerializeField] private Text healthValueText;
        [SerializeField] private Image healthIconImage;
        [SerializeField] private Image healthOutlineImage;
        [SerializeField] private Material healthMaterial;
        [SerializeField] private Color healthColor = Color.white;

        [Header("Interaction & Damage Feedback")]
        [SerializeField] private Text hintText;
        [SerializeField] private Text interactionPromptText;
        [SerializeField] private Image damageFlashImage;
        [SerializeField] private RectTransform pulseFeedbackRect;
        [SerializeField] private CanvasGroup pulseFeedbackCanvasGroup;
        [SerializeField] private Image crosshairImage;

        private Material sonarMaterialInstance;
        private Material staminaMaterialInstance;
        private Material healthMaterialInstance;

        private static readonly int FillPropId = Shader.PropertyToID("_Fill");
        private static readonly int ProgressPropId = Shader.PropertyToID("_Progress");

        private Coroutine pulseFeedbackRoutine;
        private Coroutine damageFlashRoutine;
        private float lastKnownHealth = 100f;
        private Texture2D legacyEdgeVignetteTex;
        private Sprite legacyEdgeVignetteSprite;

        private void Awake()
        {
            if (energySystem == null) energySystem = FindFirstObjectByType<SonarEnergySystem>();
            if (sonarController == null) sonarController = FindFirstObjectByType<SonarController>();
            if (staminaSystem == null) staminaSystem = FindFirstObjectByType<PlayerStamina>();
            if (healthSystem == null) healthSystem = FindFirstObjectByType<PlayerHealth>();
            if (playerInteractor == null) playerInteractor = FindFirstObjectByType<PlayerInteractor>();

            if (pulseFeedbackCanvasGroup != null)
            {
                pulseFeedbackCanvasGroup.alpha = 0f;
            }

            if (damageFlashImage != null)
            {
                ApplyEdgeOnlyVignetteSprite(damageFlashImage);
                damageFlashImage.color = new Color(1f, 1f, 1f, 0f);
            }

            if (playerInteractor != null && interactionPromptText != null)
            {
                playerInteractor.SetPromptText(interactionPromptText);
            }

            InitMaterialInstances();
        }

        private void InitMaterialInstances()
        {
            if (sonarFillImage != null)
            {
                Material sourceMat = sonarMaterial != null ? sonarMaterial : sonarFillImage.material;
                if (sourceMat != null)
                {
                    sonarMaterialInstance = new Material(sourceMat) { name = "Mat_HUD_Sonar (Instance)" };
                    sonarFillImage.material = sonarMaterialInstance;
                }
            }

            if (staminaFillImage != null)
            {
                Material sourceMat = staminaMaterial != null ? staminaMaterial : staminaFillImage.material;
                if (sourceMat != null)
                {
                    staminaMaterialInstance = new Material(sourceMat) { name = "Mat_HUD_Stamina (Instance)" };
                    staminaFillImage.material = staminaMaterialInstance;
                }
            }

            if (healthFillImage != null)
            {
                Material sourceMat = healthMaterial != null ? healthMaterial : healthFillImage.material;
                if (sourceMat != null)
                {
                    healthMaterialInstance = new Material(sourceMat) { name = "Mat_HUD_Health (Instance)" };
                    healthFillImage.material = healthMaterialInstance;
                }
            }
        }

        private void Start()
        {
            if (healthSystem != null) lastKnownHealth = healthSystem.CurrentHealth;
            ApplyInitialColors();
            UpdateHUDDirect();
            UpdateSonarStatus();
        }

        private void ApplyInitialColors()
        {
            if (sonarIconImage != null) sonarIconImage.color = sonarReadyColor;
            if (sonarOutlineImage != null) sonarOutlineImage.color = new Color(0f, 0.9f, 1f, 0.85f);

            if (staminaIconImage != null) staminaIconImage.color = staminaColor;
            if (staminaOutlineImage != null) staminaOutlineImage.color = new Color(1.0f, 0.65f, 0.15f, 0.85f);

            if (healthIconImage != null) healthIconImage.color = healthColor;
            if (healthOutlineImage != null) healthOutlineImage.color = new Color(1f, 1f, 1f, 0.85f);
        }

        private void OnEnable()
        {
            if (energySystem != null) energySystem.OnEnergyChanged += HandleEnergyChanged;
            if (sonarController != null) sonarController.OnPulseEmitted += HandlePulseEmitted;
            if (staminaSystem != null) staminaSystem.OnStaminaChanged += HandleStaminaChanged;
            if (healthSystem != null) healthSystem.OnHealthChanged += HandleHealthChanged;
        }

        private void OnDisable()
        {
            if (energySystem != null) energySystem.OnEnergyChanged -= HandleEnergyChanged;
            if (sonarController != null) sonarController.OnPulseEmitted -= HandlePulseEmitted;
            if (staminaSystem != null) staminaSystem.OnStaminaChanged -= HandleStaminaChanged;
            if (healthSystem != null) healthSystem.OnHealthChanged -= HandleHealthChanged;
        }

        private void Update()
        {
            UpdateHUDDirect();
            UpdateSonarStatus();
        }

        private void UpdateHUDDirect()
        {
            float sonarFill = energySystem != null ? energySystem.EnergyNormalized : 1f;
            if (sonarMaterialInstance != null)
            {
                sonarMaterialInstance.SetFloat(FillPropId, sonarFill);
                sonarMaterialInstance.SetFloat(ProgressPropId, sonarFill);
            }
            if (sonarFillImage != null) sonarFillImage.fillAmount = sonarFill;

            float staminaFill = staminaSystem != null ? staminaSystem.StaminaNormalized : 1f;
            if (staminaMaterialInstance != null)
            {
                staminaMaterialInstance.SetFloat(FillPropId, staminaFill);
                staminaMaterialInstance.SetFloat(ProgressPropId, staminaFill);
            }
            if (staminaFillImage != null) staminaFillImage.fillAmount = staminaFill;
            if (staminaValueText != null && staminaSystem != null)
            {
                staminaValueText.text = $"{Mathf.CeilToInt(staminaSystem.CurrentStamina)}";
            }

            float healthFill = healthSystem != null ? healthSystem.HealthNormalized : 1f;
            if (healthMaterialInstance != null)
            {
                healthMaterialInstance.SetFloat(FillPropId, healthFill);
                healthMaterialInstance.SetFloat(ProgressPropId, healthFill);
            }
            if (healthFillImage != null) healthFillImage.fillAmount = healthFill;
            if (healthValueText != null && healthSystem != null)
            {
                healthValueText.text = $"{Mathf.CeilToInt(healthSystem.CurrentHealth)}";
            }
        }

        private void HandleEnergyChanged(float current, float max)
        {
            float fill = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            if (sonarMaterialInstance != null)
            {
                sonarMaterialInstance.SetFloat(FillPropId, fill);
                sonarMaterialInstance.SetFloat(ProgressPropId, fill);
            }
            if (sonarFillImage != null) sonarFillImage.fillAmount = fill;
            UpdateSonarStatus();
        }

        private void HandleStaminaChanged(float current, float max)
        {
            float fill = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            if (staminaMaterialInstance != null)
            {
                staminaMaterialInstance.SetFloat(FillPropId, fill);
                staminaMaterialInstance.SetFloat(ProgressPropId, fill);
            }
            if (staminaFillImage != null) staminaFillImage.fillAmount = fill;
            if (staminaValueText != null) staminaValueText.text = $"{Mathf.CeilToInt(current)}";
        }

        private void HandleHealthChanged(float current, float max)
        {
            float fill = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            if (healthMaterialInstance != null)
            {
                healthMaterialInstance.SetFloat(FillPropId, fill);
                healthMaterialInstance.SetFloat(ProgressPropId, fill);
            }
            if (healthFillImage != null) healthFillImage.fillAmount = fill;
            if (healthValueText != null) healthValueText.text = $"{Mathf.CeilToInt(current)}";

            if (current < lastKnownHealth && damageFlashImage != null)
            {
                if (damageFlashRoutine != null) StopCoroutine(damageFlashRoutine);
                damageFlashRoutine = StartCoroutine(DamageFlashRoutine(0.6f));
            }
            lastKnownHealth = current;
        }

        private IEnumerator DamageFlashRoutine(float duration)
        {
            float elapsed = 0f;
            Color c = damageFlashImage.color;
            c.a = 0.55f;
            damageFlashImage.color = c;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                c.a = Mathf.Lerp(0.55f, 0f, elapsed / duration);
                damageFlashImage.color = c;
                yield return null;
            }

            c.a = 0f;
            damageFlashImage.color = c;
            damageFlashRoutine = null;
        }

        private void HandlePulseEmitted()
        {
            float fill = energySystem != null ? energySystem.EnergyNormalized : 0f;
            if (sonarMaterialInstance != null)
            {
                sonarMaterialInstance.SetFloat(FillPropId, fill);
                sonarMaterialInstance.SetFloat(ProgressPropId, fill);
            }
            if (sonarFillImage != null) sonarFillImage.fillAmount = fill;

            if (pulseFeedbackRect != null && pulseFeedbackCanvasGroup != null)
            {
                if (pulseFeedbackRoutine != null) StopCoroutine(pulseFeedbackRoutine);
                pulseFeedbackRoutine = StartCoroutine(PulseFeedbackAnimation());
            }

            UpdateSonarStatus();
        }

        private IEnumerator PulseFeedbackAnimation()
        {
            float duration = 0.45f;
            float elapsed = 0f;
            Vector3 startScale = Vector3.one * 0.8f;
            Vector3 endScale = Vector3.one * 1.5f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                pulseFeedbackRect.localScale = Vector3.Lerp(startScale, endScale, Mathf.SmoothStep(0f, 1f, t));
                pulseFeedbackCanvasGroup.alpha = Mathf.Lerp(0.9f, 0f, t);
                yield return null;
            }

            pulseFeedbackCanvasGroup.alpha = 0f;
            pulseFeedbackRoutine = null;
        }

        private void UpdateSonarStatus()
        {
            if (energySystem == null) return;
            bool canPulse = energySystem.CanPulseNow;
            int charges = energySystem.PulseCost > 0f ? Mathf.FloorToInt((energySystem.CurrentEnergy + 0.01f) / energySystem.PulseCost) : (canPulse ? 1 : 0);

            if (sonarStatusText != null)
            {
                sonarStatusText.text = canPulse ? $"SONAR READY ({charges}x)" : "SONAR RECHARGING";
                sonarStatusText.color = canPulse ? sonarReadyColor : sonarRechargeColor;
            }

            if (hintText != null)
            {
                if (canPulse)
                {
                    hintText.text = energySystem.IsFullyRecharged
                        ? "PRESS [E] TO EMIT SONAR"
                        : "SONAR CHARGE AVAILABLE — PRESS [E]";
                    hintText.color = sonarReadyColor;
                }
                else
                {
                    int pct = Mathf.FloorToInt(energySystem.EnergyNormalized * 100f);
                    hintText.text = $"RECHARGING SONAR... ({pct}%)";
                    hintText.color = sonarRechargeColor;
                }
            }
        }

        private void ApplyEdgeOnlyVignetteSprite(Image img)
        {
            if (img == null) return;
            if (legacyEdgeVignetteTex == null)
            {
                const int size = 128;
                legacyEdgeVignetteTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "LegacyDamageEdgeVignette_Runtime",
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
                        float edgeDist = Mathf.Max(Mathf.Max(dx, dy), Mathf.Sqrt(dx * dx + dy * dy) * 0.78f);
                        float t = Mathf.Clamp01((edgeDist - 0.68f) / 0.32f);
                        float smooth = t * t * (3f - 2f * t);
                        float alpha = Mathf.Pow(smooth, 1.35f) * 0.90f;
                        pixels[y * size + x] = new Color32(235, 28, 42, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f));
                    }
                }
                legacyEdgeVignetteTex.SetPixels32(pixels);
                legacyEdgeVignetteTex.Apply(false, true);
                legacyEdgeVignetteSprite = Sprite.Create(legacyEdgeVignetteTex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            }
            img.sprite = legacyEdgeVignetteSprite;
            img.type = Image.Type.Simple;
        }

        private void OnDestroy()
        {
            if (sonarMaterialInstance != null) Destroy(sonarMaterialInstance);
            if (staminaMaterialInstance != null) Destroy(staminaMaterialInstance);
            if (healthMaterialInstance != null) Destroy(healthMaterialInstance);
            if (legacyEdgeVignetteSprite != null) Destroy(legacyEdgeVignetteSprite);
            if (legacyEdgeVignetteTex != null) Destroy(legacyEdgeVignetteTex);
        }
    }
}
