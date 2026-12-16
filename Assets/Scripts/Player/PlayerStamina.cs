using System;
using UnityEngine;

namespace SilentWorld.Player
{
    public class PlayerStamina : MonoBehaviour
    {
        [Header("Stamina Settings")]
        [Tooltip("Maximum stamina capacity.")]
        [SerializeField] private float maxStamina = 100f;

        [Tooltip("Stamina consumed per second while sprinting.")]
        [SerializeField] private float sprintDrainRate = 22f;

        [Tooltip("Stamina regenerated per second while not sprinting.")]
        [SerializeField] private float staminaRegenRate = 18f;

        [Tooltip("Delay in seconds before stamina begins regenerating after sprinting stops.")]
        [SerializeField] private float regenDelayAfterSprint = 0.6f;

        [Tooltip("Minimum stamina percentage required to start sprinting again after exhaustion.")]
        [SerializeField] private float recoveryThreshold = 10f;

        private float currentStamina;
        private float regenDelayTimer = 0f;
        private bool isExhausted = false;

        public event Action<float, float> OnStaminaChanged;

        public float CurrentStamina => currentStamina;
        public float MaxStamina => maxStamina;
        public float StaminaNormalized => maxStamina > 0f ? Mathf.Clamp01(currentStamina / maxStamina) : 0f;
        public float SprintDrainRate => sprintDrainRate;
        public bool CanSprint => !isExhausted && currentStamina > 0f;

        private void Awake()
        {
            currentStamina = maxStamina;
        }

        private void Start()
        {
            OnStaminaChanged?.Invoke(currentStamina, maxStamina);
        }

        private void Update()
        {
            UpdateStaminaRegeneration();
        }

        private void UpdateStaminaRegeneration()
        {
            if (regenDelayTimer > 0f)
            {
                regenDelayTimer -= Time.deltaTime;
                return;
            }

            if (currentStamina < maxStamina)
            {
                currentStamina = Mathf.Min(maxStamina, currentStamina + (staminaRegenRate * Time.deltaTime));

                if (isExhausted && currentStamina >= recoveryThreshold)
                {
                    isExhausted = false;
                }

                OnStaminaChanged?.Invoke(currentStamina, maxStamina);
            }
        }

        /// <summary>
        /// Consumes stamina during active sprinting. Returns true if stamina remained.
        /// </summary>
        public bool ConsumeStamina(float amount)
        {
            if (amount <= 0f) return true;

            regenDelayTimer = regenDelayAfterSprint;
            currentStamina = Mathf.Max(0f, currentStamina - amount);

            if (currentStamina <= 0f)
            {
                isExhausted = true;
            }

            OnStaminaChanged?.Invoke(currentStamina, maxStamina);
            return currentStamina > 0f;
        }

        /// <summary>
        /// Instantly restores stamina (utility function).
        /// </summary>
        public void RestoreStamina(float amount)
        {
            currentStamina = Mathf.Min(maxStamina, currentStamina + amount);
            if (currentStamina >= recoveryThreshold) isExhausted = false;
            OnStaminaChanged?.Invoke(currentStamina, maxStamina);
        }
    }
}
