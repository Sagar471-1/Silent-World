using UnityEngine;

namespace SilentWorld.Sonar
{
    public enum SonarCategory
    {
        NormalEnvironment,  // Deep Acoustic Cyan-Blue (Walls, Floors, Cover)
        ImportantItem,      // Radiant Golden Amber (Keys, Audio Tape)
        PuzzleObject,       // Vivid Daredevil Green (Clock, Safe, Piano, Breakers, Valves)
        Monster,            // Crimson Dot-Matrix Threat (The Stalker, Brute, Ghost, Shadows)
        EscapeClue,         // Electric Violet-Magenta (Vault Pedestal, Relic, Main Exit)
        Door,               // Crisp Ice Cyan (Doors & Door Frames)
        HidingSpot          // Soft Mint-Turquoise (Cupboards & Hiding Tables)
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public class SonarTarget : MonoBehaviour
    {
        [Header("Category Configuration")]
        [Tooltip("Object category determining sonar highlight color.")]
        [SerializeField] private SonarCategory category = SonarCategory.NormalEnvironment;

        [Tooltip("Enable to override the category's standard color.")]
        [SerializeField] private bool useCustomColor = false;

        [ColorUsage(true, true)]
        [SerializeField] private Color customColor = Color.cyan;

        [Header("Reveal Settings")]
        [Tooltip("Custom visibility duration override (seconds) to hold outlines illuminated. Set <= 0 to use controller default.")]
        [SerializeField] private float customHoldDuration = -1f;

        [Tooltip("Custom fade duration override (seconds). Set <= 0 to use controller default.")]
        [SerializeField] private float customFadeDuration = -1f;

        private SonarVisualEffect visualEffect;

        public SonarCategory Category => category;
        public float CustomHoldDuration => customHoldDuration;
        public float CustomFadeDuration => customFadeDuration;
        public bool UseCustomColor => useCustomColor;
        public Color CustomColor => customColor;

        private void Awake()
        {
            visualEffect = GetComponent<SonarVisualEffect>();
            if (visualEffect == null)
            {
                visualEffect = gameObject.AddComponent<SonarVisualEffect>();
            }
        }

        public void SetDetectionColor(Color color)
        {
            useCustomColor = true;
            customColor = color;
        }

        public void SetCategory(SonarCategory cat, bool clearCustomColor = false)
        {
            category = cat;
            if (clearCustomColor)
            {
                useCustomColor = false;
            }
        }

        public Color GetHighlightColor()
        {
            if (useCustomColor)
            {
                return customColor;
            }

            return GetCategoryColor(category);
        }

        public static Color GetCategoryColor(SonarCategory cat)
        {
            switch (cat)
            {
                case SonarCategory.NormalEnvironment:
                    return new Color(0.08f, 0.52f, 0.85f, 0.40f); // Deep Daredevil Steel-Cyan
                case SonarCategory.Door:
                    return new Color(0.22f, 0.86f, 1.0f, 1f);    // Cool Ice Cyan (#38DBFF)
                case SonarCategory.ImportantItem:
                    return new Color(1.0f, 0.62f, 0.05f, 1f);    // Warm Solar Amber-Orange (#FF9E0D) for Keys & Tape
                case SonarCategory.PuzzleObject:
                    return new Color(0.20f, 1.0f, 0.38f, 1f);    // Vivid Daredevil Emerald-Lime Green (#33FF61) for Riddles
                case SonarCategory.Monster:
                    return new Color(1.0f, 0.06f, 0.14f, 1f);    // Crimson Threat Red (#FF0F24)
                case SonarCategory.EscapeClue:
                    return new Color(0.84f, 0.28f, 1.0f, 1f);    // Electric Violet-Magenta (#D647FF) for Crests/Relic/Exit
                case SonarCategory.HidingSpot:
                    return new Color(0.16f, 0.92f, 0.80f, 1f);   // Calm Turquoise-Mint (#29EBCC) for Cupboards & Tables
                default:
                    return new Color(0.12f, 0.72f, 0.92f, 1f);
            }
        }

        public void OnSonarPulseHit(float defaultHoldDuration, float defaultFadeDuration = 2.5f)
        {
            if (visualEffect == null)
            {
                visualEffect = GetComponent<SonarVisualEffect>();
                if (visualEffect == null) visualEffect = gameObject.AddComponent<SonarVisualEffect>();
            }

            float hold = customHoldDuration > 0f ? customHoldDuration : defaultHoldDuration;
            float fade = customFadeDuration > 0f ? customFadeDuration : defaultFadeDuration;
            visualEffect.TriggerReveal(GetHighlightColor(), hold, fade);
        }
    }
}
