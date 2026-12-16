using System;
using UnityEngine;

namespace SilentWorld.Sonar
{
    public class SonarEnergySystem : MonoBehaviour
    {
        [Header("Energy Configuration")]
        [Tooltip("Maximum sonar energy capacity.")]
        [SerializeField] private float maxEnergy = 100f;

        [Tooltip("Energy consumed per Sonar pulse (100 drains the meter cleanly for a full cooldown cycle).")]
        [SerializeField] private float pulseCost = 100f;

        [Tooltip("Minimum delay in seconds before energy starts or triggers again.")]
        [SerializeField] private float minPulseCooldown = 0.5f;

        [Tooltip("Cooldown & full recharge time in seconds to refill from 0 to 100 (6-8s recommended).")]
        [SerializeField] private float rechargeDuration = 7.0f;

        private float currentEnergy;
        private bool isRecharging = false;
        private float lastPulseTime = -10f;

        public event Action<float, float> OnEnergyChanged;
        public event Action<bool> OnRechargeStateChanged;

        public float CurrentEnergy => currentEnergy;
        public float MaxEnergy => maxEnergy;
        public float PulseCost => pulseCost;
        public float RechargeDuration
        {
            get => rechargeDuration;
            set => rechargeDuration = Mathf.Max(0.1f, value);
        }
        public float EnergyNormalized => maxEnergy > 0f ? Mathf.Clamp01(currentEnergy / maxEnergy) : 0f;
        public float RemainingRechargeSeconds => maxEnergy > 0f && rechargeDuration > 0f
            ? Mathf.Max(0f, (maxEnergy - currentEnergy) / (maxEnergy / rechargeDuration))
            : 0f;
        public bool IsFullyRecharged => currentEnergy >= maxEnergy - 0.001f;
        public bool CanPulseNow => currentEnergy >= pulseCost - 0.01f && Time.time >= lastPulseTime + minPulseCooldown;
        public bool IsRecharging => isRecharging;

        private void Awake()
        {
            currentEnergy = maxEnergy;
            isRecharging = false;
        }

        private void Start()
        {
            OnEnergyChanged?.Invoke(currentEnergy, maxEnergy);
            OnRechargeStateChanged?.Invoke(isRecharging);
        }

        private void Update()
        {
            UpdateEnergyRecharge();
        }

        private void UpdateEnergyRecharge()
        {
            if (!isRecharging && currentEnergy >= maxEnergy) return;

            if (currentEnergy < maxEnergy)
            {
                float rate = rechargeDuration > 0f ? (maxEnergy / rechargeDuration) : maxEnergy;
                currentEnergy = Mathf.Min(maxEnergy, currentEnergy + (rate * Time.deltaTime));

                OnEnergyChanged?.Invoke(currentEnergy, maxEnergy);

                if (currentEnergy >= maxEnergy)
                {
                    currentEnergy = maxEnergy;
                    isRecharging = false;
                    OnRechargeStateChanged?.Invoke(false);
                }
            }
        }

        /// <summary>
        /// Checks whether the player can emit a sonar pulse (requires >= pulseCost energy and brief cooldown).
        /// </summary>
        public bool CanEmitPulse(out string reason)
        {
            if (currentEnergy < pulseCost - 0.01f)
            {
                reason = "RECHARGING";
                return false;
            }

            if (Time.time < lastPulseTime + minPulseCooldown)
            {
                reason = "COOLDOWN";
                return false;
            }

            reason = "READY";
            return true;
        }

        /// <summary>
        /// Consumes pulseCost energy (allowing rapid second pulses from full) and begins continuous recharge.
        /// </summary>
        public bool TryConsumePulse()
        {
            if (!CanEmitPulse(out _)) return false;

            currentEnergy = Mathf.Max(0f, currentEnergy - pulseCost);
            lastPulseTime = Time.time;
            isRecharging = currentEnergy < maxEnergy - 0.001f;

            OnEnergyChanged?.Invoke(currentEnergy, maxEnergy);
            OnRechargeStateChanged?.Invoke(isRecharging);

            return true;
        }

        /// <summary>
        /// Instantly restores energy to maximum (utility/debug function).
        /// </summary>
        public void RestoreFullEnergy()
        {
            currentEnergy = maxEnergy;
            isRecharging = false;
            lastPulseTime = -10f;
            OnEnergyChanged?.Invoke(currentEnergy, maxEnergy);
            OnRechargeStateChanged?.Invoke(false);
        }
    }
}
