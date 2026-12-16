using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SilentWorld.Player
{
    public class PlayerHealth : MonoBehaviour
    {
        [Header("Health Settings")]
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private float currentHealth = 100f;

        [Header("Debug Controls")]
        [Tooltip("When enabled, press [H] to take 15 damage and [J] to heal 15 health in Play Mode.")]
        [SerializeField] private bool enableDebugKeys = true;

        public event Action<float, float> OnHealthChanged;
        public event Action<string> OnPlayerDied;

        private string lastDeathReason = "You perished in the darkness.";

        public float CurrentHealth => currentHealth;
        public float MaxHealth => maxHealth;
        public float HealthNormalized => maxHealth > 0f ? Mathf.Clamp01(currentHealth / maxHealth) : 0f;
        public bool IsDead => currentHealth <= 0f;
        public string LastDeathReason => lastDeathReason;

        private void Awake()
        {
            currentHealth = maxHealth;
        }

        private void Start()
        {
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        private void Update()
        {
            if (enableDebugKeys)
            {
                HandleDebugInput();
            }
        }

        private void HandleDebugInput()
        {
            if (Keyboard.current == null) return;

            // Press H to simulate damage
            if (Keyboard.current.hKey.wasPressedThisFrame)
            {
                TakeDamage(15f);
            }

            // Press J to simulate healing
            if (Keyboard.current.jKey.wasPressedThisFrame)
            {
                Heal(15f);
            }
        }

        /// <summary>
        /// Reduces health by the specified damage amount and optionally records the cause of death.
        /// </summary>
        public void TakeDamage(float amount, string deathReason = null)
        {
            if (amount <= 0f || IsDead) return;

            if (!string.IsNullOrWhiteSpace(deathReason))
            {
                lastDeathReason = deathReason;
            }

            currentHealth = Mathf.Max(0f, currentHealth - amount);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);

            if (IsDead)
            {
                OnDeath();
            }
        }

        /// <summary>
        /// Restores health by the specified heal amount.
        /// </summary>
        public void Heal(float amount)
        {
            if (amount <= 0f || IsDead) return;

            currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        private void OnDeath()
        {
            Debug.Log($"<color=#FF4444>[PlayerHealth] Player health reached zero ({lastDeathReason}).</color>");
            OnPlayerDied?.Invoke(lastDeathReason);
        }
    }
}
