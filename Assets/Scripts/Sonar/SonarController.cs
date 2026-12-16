using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SilentWorld.Sonar
{
    using SilentWorld.Audio;
    using SilentWorld.UI;

    [DisallowMultipleComponent]
    public class SonarController : MonoBehaviour
    {
        [Header("Detection Parameters")]
        [Tooltip("Maximum radius in meters reached by the sonar pulse.")]
        [SerializeField] private float maxDetectionRadius = 25f;

        [Tooltip("Close-range radius in meters within which monsters are revealed by sonar (prevents seeing monsters across the whole house).")]
        [SerializeField] private float monsterDetectionRadius = 9.0f;

        [Tooltip("Speed in meters/second at which the sonar wave expands (matches Keijiro SonarFx default 10 m/s).")]
        [SerializeField] private float pulseSpeed = 10f;

        [Tooltip("Duration in seconds to keep revealed key/riddle/door outlines illuminated so they persist while Sonar recharges.")]
        [SerializeField] private float objectRevealDuration = 4.0f;

        [Tooltip("Smooth fade out time in seconds after the hold phase finishes.")]
        [SerializeField] private float objectFadeDuration = 2.5f;

        [Tooltip("Physics layers included in sonar detection.")]
        [SerializeField] private LayerMask detectionLayerMask = ~0;

        [Header("Stealth / AI Sound Radius")]
        [Tooltip("Radius in meters within which The Stalker can hear the sonar pulse.")]
        [SerializeField] private float sonarNoiseRadius = 24f;

        [Header("Origin Reference")]
        [Tooltip("Point from which the pulse originates. If null, camera or transform is used.")]
        [SerializeField] private Transform pulseOrigin;

        [Header("Components")]
        [SerializeField] private SonarEnergySystem energySystem;
        [SerializeField] private SonarAudioEffect audioEffect;
        [SerializeField] private SonarPulseWave pulseWave;
        [SerializeField] private SonarFxURPDriver sonarFxDriver;

        public event Action OnPulseEmitted;
        public event Action<string> OnPulseFailed;

        private readonly Collider[] overlapBuffer = new Collider[128];
        private readonly HashSet<SonarTarget> detectedTargets = new HashSet<SonarTarget>();

        public float MaxDetectionRadius => maxDetectionRadius;
        public float PulseSpeed => pulseSpeed;
        public float ObjectRevealDuration => objectRevealDuration;
        public float ObjectFadeDuration => objectFadeDuration;

        private void Awake()
        {
            if (energySystem == null) energySystem = GetComponent<SonarEnergySystem>();
            if (audioEffect == null) audioEffect = GetComponent<SonarAudioEffect>();
            if (pulseWave == null) pulseWave = GetComponentInChildren<SonarPulseWave>();
            if (sonarFxDriver == null) sonarFxDriver = GetComponent<SonarFxURPDriver>();

            if (sonarFxDriver == null)
            {
                sonarFxDriver = gameObject.AddComponent<SonarFxURPDriver>();
            }

            if (GetComponent<AcousticTracerSystem>() == null)
            {
                gameObject.AddComponent<AcousticTracerSystem>();
            }

            if (pulseOrigin == null)
            {
                pulseOrigin = transform;
            }
        }

        private void Update()
        {
            HandleInput();
        }

        private void HandleInput()
        {
            if (Time.timeScale <= 0f || PauseMenuController.IsPaused) return;

            bool ePressed = false;
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                ePressed = true;
            }

            if (!ePressed && Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame)
            {
                ePressed = true;
            }

            if (ePressed)
            {
                TryEmitPulse();
            }
        }

        /// <summary>
        /// Attempts to emit a sonar pulse if energy and cooldown allow.
        /// Consumes 100% of the energy, resetting it to 0 immediately.
        /// </summary>
        public bool TryEmitPulse()
        {
            if (energySystem != null)
            {
                if (!energySystem.CanEmitPulse(out string reason))
                {
                    OnPulseFailed?.Invoke(reason);
                    return false;
                }

                if (!energySystem.TryConsumePulse())
                {
                    OnPulseFailed?.Invoke("CONSUME_FAILED");
                    return false;
                }
            }

            ExecutePulse();
            return true;
        }

        private void ExecutePulse()
        {
            Vector3 origin = (pulseOrigin != null && pulseOrigin != transform && pulseOrigin.GetComponent<Camera>() == null)
                ? pulseOrigin.position
                : transform.position + (Vector3.up * 1.2f);

            if (audioEffect != null)
            {
                audioEffect.PlayPulseSound();
            }

            // Trigger URP Keijiro SonarFx 3D concentric wave sweep across all surfaces
            if (sonarFxDriver != null)
            {
                sonarFxDriver.TriggerPulse(origin, maxDetectionRadius, pulseSpeed);
            }

            // Alert AI listeners (The Stalker) of exact pulse origin
            SoundEmitter.Emit(origin, sonarNoiseRadius, 1.0f, SoundCategory.SonarPulse, gameObject);

            OnPulseEmitted?.Invoke();

            StartCoroutine(PropagateDetection(origin));
        }

        private IEnumerator PropagateDetection(Vector3 origin)
        {
            int hitCount = Physics.OverlapSphereNonAlloc(origin, maxDetectionRadius, overlapBuffer, detectionLayerMask, QueryTriggerInteraction.Collide);
            detectedTargets.Clear();

            for (int i = 0; i < hitCount; i++)
            {
                Collider hit = overlapBuffer[i];
                if (hit == null) continue;

                SonarTarget target = hit.GetComponent<SonarTarget>();
                if (target == null) target = hit.GetComponentInParent<SonarTarget>();
                if (target == null || target.Category == SonarCategory.NormalEnvironment) continue;

                float distance = Vector3.Distance(origin, target.transform.position);
                if (target.Category == SonarCategory.Monster && distance > monsterDetectionRadius)
                {
                    continue;
                }

                if (detectedTargets.Add(target))
                {
                    float delay = pulseSpeed > 0f ? (distance / pulseSpeed) : 0f;
                    StartCoroutine(ScheduleTargetReveal(target, delay, objectRevealDuration, objectFadeDuration, distance));
                }
            }

            yield return null;
        }

        private IEnumerator ScheduleTargetReveal(SonarTarget target, float delay, float revealDuration, float fadeDuration, float distance)
        {
            if (delay > 0.01f)
            {
                float elapsed = 0f;
                while (elapsed < delay)
                {
                    elapsed += Time.deltaTime;
                    yield return null;
                }
            }

            if (target != null)
            {
                target.OnSonarPulseHit(revealDuration, fadeDuration);
                if (target.Category == SonarCategory.Monster)
                {
                    target.SendMessage("OnSonarRevealed", distance, SendMessageOptions.DontRequireReceiver);
                }
            }
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 origin = pulseOrigin != null ? pulseOrigin.position : transform.position;
            Gizmos.color = new Color(0f, 0.9f, 1f, 0.25f);
            Gizmos.DrawWireSphere(origin, maxDetectionRadius);
        }
    }
}
