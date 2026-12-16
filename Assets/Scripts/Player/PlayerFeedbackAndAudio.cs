using UnityEngine;

namespace SilentWorld.Player
{
    using SilentWorld.AI;
    using SilentWorld.Audio;
    using SilentWorld.Sonar;

    /// <summary>
    /// Game-feel & adaptive horror audio layer for the Player:
    /// - Trauma-based camera shake (decayed with unscaledDeltaTime, summed sines, accessibility strength 0..1).
    /// - Surface-aware footsteps with pitch/volume variation.
    /// - Adaptive heartbeat & tense breathing when health is low or monsters are nearby.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerFeedbackAndAudio : MonoBehaviour
    {
        [Header("Camera Shake (Trauma^2)")]
        [SerializeField, Range(0f, 1f)] private float shakeStrength = 0.85f;
        [SerializeField] private float traumaDecay = 1.6f;
        [SerializeField] private Vector3 maxShakeOffset = new Vector3(0.06f, 0.05f, 0.02f);
        [SerializeField] private float maxShakeRollDeg = 2.4f;

        [Header("Footstep & Breathing Audio")]
        [SerializeField, Range(0f, 1f)] private float footstepVolume = 0.42f;
        [SerializeField] private float monsterDangerRadius = 9.5f;

        private AudioSource sfxSource;
        private PlayerHealth healthSystem;
        private SonarController sonarController;
        private StalkerAI[] cachedMonsters;
        private float lastHealth = 100f;

        private float trauma = 0f;
        private float shakeClock = 0f;
        private float heartbeatTimer = 0f;
        private float breathTimer = 0f;
        private float monsterScanTimer = 0f;
        private float nearestMonsterDist = 999f;

        private void Awake()
        {
            healthSystem = GetComponent<PlayerHealth>();
            sonarController = GetComponent<SonarController>();

            GameObject audioChild = new GameObject("PlayerSFX_Source");
            audioChild.transform.SetParent(transform, false);
            sfxSource = audioChild.AddComponent<AudioSource>();
            sfxSource.spatialBlend = 0f;
            sfxSource.playOnAwake = false;
            sfxSource.volume = 1f;
        }

        private void Start()
        {
            if (healthSystem != null) lastHealth = healthSystem.CurrentHealth;
            cachedMonsters = FindObjectsByType<StalkerAI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        }

        private void OnEnable()
        {
            if (healthSystem != null) healthSystem.OnHealthChanged += HandleHealthChanged;
            if (sonarController != null) sonarController.OnPulseEmitted += HandleSonarEmitted;
        }

        private void OnDisable()
        {
            if (healthSystem != null) healthSystem.OnHealthChanged -= HandleHealthChanged;
            if (sonarController != null) sonarController.OnPulseEmitted -= HandleSonarEmitted;
        }

        private void Update()
        {
            float realDt = Time.unscaledDeltaTime;
            if (trauma > 0f)
            {
                trauma = Mathf.Max(0f, trauma - traumaDecay * realDt);
                shakeClock += realDt * 28f;
            }

            if (Time.timeScale <= 0f) return;

            UpdateTensionAudio(Time.deltaTime);
        }

        public void AddTrauma(float amount)
        {
            trauma = Mathf.Clamp01(trauma + Mathf.Max(0f, amount));
        }

        public void GetCameraShakeOffset(out Vector3 posOffset, out Quaternion rotOffset)
        {
            if (trauma <= 0.001f || shakeStrength <= 0.001f)
            {
                posOffset = Vector3.zero;
                rotOffset = Quaternion.identity;
                return;
            }

            float shake = trauma * trauma * shakeStrength;
            posOffset = new Vector3(
                maxShakeOffset.x * shake * Mathf.Sin(shakeClock * 1.7f),
                maxShakeOffset.y * shake * Mathf.Sin(shakeClock * 2.3f),
                maxShakeOffset.z * shake * Mathf.Sin(shakeClock * 1.3f));

            float roll = maxShakeRollDeg * shake * Mathf.Sin(shakeClock * 1.1f);
            float pitch = maxShakeRollDeg * 0.5f * shake * Mathf.Sin(shakeClock * 1.9f);
            rotOffset = Quaternion.Euler(pitch, 0f, roll);
        }

        public void PlayFootstep(bool isSprinting, bool isCrouching)
        {
            // Normal walking is silent; only Shift sprinting produces audible footsteps
            if (!isSprinting || isCrouching || sfxSource == null) return;
            FootstepSurface surface = ProceduralHorrorAudio.DetectSurface(transform.position);
            AudioClip clip = ProceduralHorrorAudio.GetFootstepClip(surface);
            if (clip == null) return;

            float volScale = isSprinting ? 1.15f : 0.72f;
            sfxSource.pitch = Random.Range(0.92f, 1.09f) * (isSprinting ? 1.06f : 1.0f);
            sfxSource.PlayOneShot(clip, footstepVolume * volScale);
        }

        public void PlayLandImpact(float fallSpeed)
        {
            if (sfxSource == null) return;
            FootstepSurface surface = ProceduralHorrorAudio.DetectSurface(transform.position);
            AudioClip clip = ProceduralHorrorAudio.GetFootstepClip(surface);
            if (clip != null)
            {
                sfxSource.pitch = Random.Range(0.82f, 0.94f);
                sfxSource.PlayOneShot(clip, footstepVolume * 1.25f);
            }

            float landTrauma = Mathf.Clamp01(Mathf.InverseLerp(4f, 14f, Mathf.Abs(fallSpeed))) * 0.24f;
            if (landTrauma > 0.04f) AddTrauma(landTrauma);
        }

        private void HandleHealthChanged(float current, float max)
        {
            if (current < lastHealth - 0.1f)
            {
                AddTrauma(0.55f);
                if (HorrorSoundscapeManager.Instance != null)
                {
                    HorrorSoundscapeManager.Instance.PlayDamageImpact();
                }
            }
            lastHealth = current;
        }

        private void HandleSonarEmitted()
        {
            AddTrauma(0.14f);
        }

        private void UpdateTensionAudio(float dt)
        {
            if (sfxSource == null) return;

            monsterScanTimer -= dt;
            if (monsterScanTimer <= 0f)
            {
                monsterScanTimer = 0.25f;
                nearestMonsterDist = 999f;
                if (cachedMonsters != null)
                {
                    Vector3 p = transform.position;
                    for (int i = 0; i < cachedMonsters.Length; i++)
                    {
                        StalkerAI m = cachedMonsters[i];
                        if (m == null || !m.gameObject.activeInHierarchy) continue;
                        float d = Vector3.Distance(p, m.transform.position);
                        if (d < nearestMonsterDist) nearestMonsterDist = d;
                    }
                }
            }

            float healthFactor = healthSystem != null ? Mathf.Clamp01(1f - (healthSystem.HealthNormalized / 0.55f)) : 0f;
            float proximityFactor = Mathf.Clamp01(1f - (nearestMonsterDist / Mathf.Max(1f, monsterDangerRadius)));
            float tension = Mathf.Max(healthFactor, proximityFactor);

            if (tension <= 0.08f) return;

            heartbeatTimer -= dt;
            if (heartbeatTimer <= 0f)
            {
                heartbeatTimer = Mathf.Lerp(1.35f, 0.52f, tension);
                AudioClip hb = ProceduralHorrorAudio.GetHeartbeatClip();
                if (hb != null)
                {
                    sfxSource.pitch = Mathf.Lerp(0.95f, 1.15f, tension);
                    sfxSource.PlayOneShot(hb, Mathf.Lerp(0.12f, 0.55f, tension));
                }
            }

            breathTimer -= dt;
            if (breathTimer <= 0f && tension > 0.30f)
            {
                breathTimer = Mathf.Lerp(3.2f, 1.8f, tension);
                if (HorrorSoundscapeManager.Instance != null)
                {
                    HorrorSoundscapeManager.Instance.PlayScaredBreath(Mathf.Lerp(0.18f, 0.55f, tension));
                }
                else
                {
                    AudioClip br = ProceduralHorrorAudio.GetBreathClip();
                    if (br != null)
                    {
                        sfxSource.pitch = Random.Range(0.95f, 1.08f);
                        sfxSource.PlayOneShot(br, Mathf.Lerp(0.08f, 0.32f, tension));
                    }
                }
            }
        }
    }
}
