using UnityEngine;

namespace SilentWorld.AI
{
    using SilentWorld.Audio;
    using SilentWorld.Player;
    using SilentWorld.Sonar;

    /// <summary>
    /// The Shadow: corner-dwelling hazard in the dark Boiler Room / Basement.
    /// Emits a whispered audio warning nearby and damages the player if they linger too close.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    [RequireComponent(typeof(SonarTarget))]
    public class ShadowHazard : MonoBehaviour
    {
        [SerializeField] private MonsterVoiceType voiceType = MonsterVoiceType.DemonShadow;
        [SerializeField] private float warnRadius = 4.5f;
        [SerializeField] private float harmRadius = 1.8f;
        [SerializeField] private float damagePerTick = 20f;
        [SerializeField] private float tickInterval = 1.25f;
        [SerializeField] private AudioClip customAmbientClip;
        [SerializeField] private AudioClip customAttackClip;
        [SerializeField] private float patrolGlowMinInterval = 0.55f;
        [SerializeField] private float patrolGlowMaxInterval = 0.95f;
        [SerializeField] private float alertGlowInterval = 0.28f;

        private Transform playerTransform;
        private PlayerHealth playerHealth;
        private SimpleFirstPersonController playerController;
        private SonarTarget cachedSonarTarget;
        private AudioSource whisperSource;
        private AudioClip attackClip;
        private Animator animator;
        private float tickTimer = 0f;
        private float glowPulseTimer = 0f;
        private float sonarAlertTimer = 0f;
        private float whisperCooldown = 0f;

        private static readonly int AnimIsAggroHash = Animator.StringToHash("IsAggro");
        private static readonly int AnimAttackHash = Animator.StringToHash("Attack");

        private void Awake()
        {
            animator = GetComponentInChildren<Animator>(true);
            if (animator != null)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            cachedSonarTarget = GetComponent<SonarTarget>();
            if (cachedSonarTarget != null) cachedSonarTarget.SetCategory(SonarCategory.Monster);

            whisperSource = GetComponent<AudioSource>();
            if (whisperSource == null) whisperSource = gameObject.AddComponent<AudioSource>();
            whisperSource.spatialBlend = 1.0f;
            whisperSource.loop = false;
            whisperSource.playOnAwake = false;
            whisperSource.maxDistance = warnRadius * 1.8f;
            whisperSource.volume = 0.55f;
            RefreshVoice();
        }

        public void ConfigureVoice(MonsterVoiceType voice, AudioClip ambientOverride = null, AudioClip attackOverride = null)
        {
            voiceType = voice;
            customAmbientClip = ambientOverride;
            customAttackClip = attackOverride;
            RefreshVoice();
        }

        private void RefreshVoice()
        {
            AudioClip realShadowAtk = Resources.Load<AudioClip>("Audio/Horror/Shadow_Attack_01");
            AudioClip ghostlyWhisper = Resources.Load<AudioClip>("Audio/Horror/Spatial_Whisper_Laugh_02");
            attackClip = customAttackClip != null ? customAttackClip : (realShadowAtk != null ? realShadowAtk : MonsterVoiceBank.CreateAttackClip(voiceType));
            if (whisperSource != null)
            {
                whisperSource.clip = customAmbientClip != null ? customAmbientClip : (ghostlyWhisper != null ? ghostlyWhisper : MonsterVoiceBank.CreateAmbientClip(voiceType));
                whisperSource.Stop();
            }
        }

        private static readonly Vector3[] BoilerRandomCorners = new Vector3[]
        {
            new Vector3(14.5f, -3.8f, 17.5f),
            new Vector3(5.6f, -3.8f, 25.8f),
            new Vector3(5.6f, -3.8f, 18.8f)
        };

        private void Start()
        {
            GameObject playerGo = GameObject.Find("Player");
            if (playerGo != null)
            {
                playerTransform = playerGo.transform;
                playerHealth = playerGo.GetComponent<PlayerHealth>();
                playerController = playerGo.GetComponent<SimpleFirstPersonController>();
            }

            // Randomize basement shadow corner each playthrough
            if (transform.position.y < -1.5f)
            {
                transform.position = BoilerRandomCorners[Random.Range(0, BoilerRandomCorners.Length)];
            }
        }

        private void OnEnable()
        {
            SoundEmitter.OnSoundEmitted += HandleSoundHeard;
        }

        private void OnDisable()
        {
            SoundEmitter.OnSoundEmitted -= HandleSoundHeard;
        }

        private void HandleSoundHeard(SoundEvent sound)
        {
            // Blind Shadow: reacts to Sonar [E] pulses and walking/sprinting footsteps within 5m (crouch walking is silent)
            bool isSonar = sound.Category == SoundCategory.SonarPulse;
            bool isFootstep = sound.Category == SoundCategory.FootstepWalk || sound.Category == SoundCategory.FootstepSprint;
            if (!isSonar && !isFootstep) return;

            float maxDist = isFootstep && sound.Category == SoundCategory.FootstepWalk ? Mathf.Min(5.0f, sound.Radius) : sound.Radius;
            if (Vector3.Distance(transform.position, sound.Origin) <= maxDist)
            {
                sonarAlertTimer = 6.0f;
                glowPulseTimer = alertGlowInterval;
                if (cachedSonarTarget != null) cachedSonarTarget.OnSonarPulseHit(0.16f, 0.12f);
            }
        }

        private void Update()
        {
            if (playerTransform == null || playerHealth == null || playerHealth.IsDead || Time.timeScale <= 0f) return;

            bool hidden = playerController != null && playerController.IsHidden;
            float dist = Vector3.Distance(transform.position, playerTransform.position);
            bool inContact = !hidden && dist <= harmRadius && HasLineOfSight();

            if (sonarAlertTimer > 0f) sonarAlertTimer -= Time.deltaTime;
            if (cachedSonarTarget != null)
            {
                bool alerted = inContact || sonarAlertTimer > 0f;
                glowPulseTimer -= Time.deltaTime;
                if (glowPulseTimer <= 0f)
                {
                    if (alerted)
                    {
                        glowPulseTimer = Mathf.Clamp(alertGlowInterval, 0.18f, 0.45f);
                        cachedSonarTarget.OnSonarPulseHit(0.14f, 0.12f);
                    }
                    else
                    {
                        glowPulseTimer = Random.Range(patrolGlowMinInterval, patrolGlowMaxInterval);
                        cachedSonarTarget.OnSonarPulseHit(0.22f, 0.28f);
                    }
                }
            }

            if (whisperCooldown > 0f) whisperCooldown -= Time.deltaTime;
            if (whisperSource != null && dist <= warnRadius && whisperCooldown <= 0f && whisperSource.clip != null)
            {
                whisperCooldown = Random.Range(5.5f, 9.0f);
                whisperSource.pitch = Random.Range(0.88f, 1.05f);
                whisperSource.PlayOneShot(whisperSource.clip, Mathf.Lerp(0.65f, 0.15f, dist / warnRadius));
            }

            if (animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null)
            {
                animator.SetBool(AnimIsAggroHash, inContact || sonarAlertTimer > 0f);
            }

            if (inContact)
            {
                // Rotate subtly toward nearby intruder
                Vector3 dir = playerTransform.position - transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 4f);
                }

                tickTimer -= Time.deltaTime;
                if (tickTimer <= 0f)
                {
                    tickTimer = tickInterval;
                    if (animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null)
                    {
                        animator.SetTrigger(AnimAttackHash);
                    }
                    if (whisperSource != null && attackClip != null)
                    {
                        whisperSource.PlayOneShot(attackClip, 0.85f);
                    }
                    playerHealth.TakeDamage(damagePerTick, "You wandered too close to The Shadow.");
                }
            }
            else
            {
                tickTimer = 0.2f;
            }
        }

        private bool HasLineOfSight()
        {
            Vector3 eye = transform.position + Vector3.up * 1.2f;
            Vector3 target = playerTransform.position + Vector3.up * 0.9f;
            Vector3 dir = target - eye;
            float dist = dir.magnitude;
            if (dist < 0.1f) return true;

            if (Physics.Raycast(eye, dir.normalized, out RaycastHit hit, dist, ~0, QueryTriggerInteraction.Ignore))
            {
                return hit.transform == playerTransform || hit.transform.IsChildOf(playerTransform);
            }
            return true;
        }
    }
}
