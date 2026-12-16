using UnityEngine;
using UnityEngine.AI;

namespace SilentWorld.AI
{
    using SilentWorld.Audio;
    using SilentWorld.Interaction;
    using SilentWorld.Player;
    using SilentWorld.Sonar;

    /// <summary>
    /// The Stalker: blind/sound-driven hunter using NavMeshAgent across Ground Floor & Basement loops.
    /// States: Idle -> Patrol -> Investigate -> Chase -> Attack -> Search -> Return.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    [RequireComponent(typeof(SonarTarget))]
    public class StalkerAI : MonoBehaviour
    {
        public enum State { Idle, Patrol, Investigate, Chase, Attack, Search, Return }

        [Header("Patrol Waypoints")]
        [SerializeField] private Transform[] patrolPoints;
        [SerializeField] private float idleWaitTime = 1.5f;

        [Header("Movement Speeds")]
        [SerializeField] private float patrolSpeed = 2.4f;
        [SerializeField] private float investigateSpeed = 3.5f;
        [SerializeField] private float chaseSpeed = 4.9f;

        [Header("Monster Identity & Voice")]
        [SerializeField] private MonsterVoiceType voiceType = MonsterVoiceType.StalkerBeast;
        [SerializeField] private bool isFloatingGhost = false;
        [SerializeField] private float floatBaseOffset = 0.42f;
        [SerializeField] private float floatAmplitude = 0.14f;
        [SerializeField] private AudioClip customAmbientClip;
        [SerializeField] private AudioClip customAttackClip;

        [Header("Detection & Combat")]
        [SerializeField] private float hearingSensitivity = 1.0f;
        [SerializeField] private float closeSenseRadius = 4.6f;
        [SerializeField] private float proximitySenseRadius = 2.0f;
        [SerializeField] private float chaseSightRange = 10.5f;
        [SerializeField] private float visionHalfAngleDeg = 70f;
        [SerializeField] private float attackRange = 1.85f;
        [SerializeField] private float attackDamage = 35f;
        [SerializeField] private float attackCooldown = 1.8f;
        [SerializeField] private float investigateTimeout = 6.0f;
        [SerializeField] private float searchDuration = 4.0f;
        [SerializeField] private LayerMask obstructionMask = ~0;

        [Header("Threat Red Glow & Hiding Memory")]
        [SerializeField] private float patrolGlowMinInterval = 0.55f;
        [SerializeField] private float patrolGlowMaxInterval = 0.95f;
        [SerializeField] private float alertGlowInterval = 0.28f;
        [SerializeField] private float sonarAlertGlowDuration = 7.0f;
        [SerializeField] private float hidePatrolReturnCooldown = 10.0f;
        [SerializeField] private float previousHideCheckRange = 16.0f;
        [SerializeField] private bool randomizeSpawnAndPatrol = true;

        private NavMeshAgent agent;
        private Animator animator;
        private SonarTarget cachedSonarTarget;
        private Transform visualTransform;
        private Vector3 visualBaseLocalPos;
        private Transform playerTransform;
        private PlayerHealth playerHealth;
        private SimpleFirstPersonController playerController;
        private AudioSource audioSource;

        private static readonly int AnimSpeedHash = Animator.StringToHash("Speed");
        private static readonly int AnimIsChasingHash = Animator.StringToHash("IsChasing");
        private static readonly int AnimAttackHash = Animator.StringToHash("Attack");

        private State currentState = State.Patrol;
        private int patrolIndex = 0;
        private Vector3 investigateTarget;
        private float stateTimer = 0f;
        private float lastAttackTime = -10f;
        private float growlTimer = 0f;
        private float lastScareTime = -10f;
        private float glowPulseTimer = 0f;
        private float sonarAlertTimer = 0f;
        private float playerHiddenTimer = 0f;
        private bool checkedPreviousHidingSpot = false;
        private bool ignoreHiddenPlayerUntilExit = false;
        private AudioClip growlClip;
        private AudioClip attackClip;
        private AudioClip scareClip;

        public State CurrentState => currentState;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            animator = GetComponentInChildren<Animator>(true);
            if (animator != null)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            Transform vis = transform.Find("ModelVisual");
            if (vis != null)
            {
                visualTransform = vis;
                visualBaseLocalPos = vis.localPosition;
            }
            cachedSonarTarget = GetComponent<SonarTarget>();
            if (cachedSonarTarget != null) cachedSonarTarget.SetCategory(SonarCategory.Monster);

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 1.0f;
            audioSource.maxDistance = 24f;
            audioSource.playOnAwake = false;
            RefreshVoiceClips();
        }

        public void ConfigureMonster(MonsterVoiceType voice, bool floatingGhost, float patrolSpd, float chaseSpd, float senseRad, AudioClip ambientOverride = null, AudioClip attackOverride = null)
        {
            voiceType = voice;
            isFloatingGhost = floatingGhost;
            patrolSpeed = patrolSpd;
            chaseSpeed = chaseSpd;
            closeSenseRadius = senseRad;
            customAmbientClip = ambientOverride;
            customAttackClip = attackOverride;
            RefreshVoiceClips();
        }

        private void RefreshVoiceClips()
        {
            AudioClip realGrowl = Resources.Load<AudioClip>("Audio/Horror/Monster_Growl_01");
            AudioClip realAttack = Resources.Load<AudioClip>("Audio/Horror/Monster_Roar_Attack");
            growlClip = customAmbientClip != null ? customAmbientClip : (realGrowl != null ? realGrowl : MonsterVoiceBank.CreateAmbientClip(voiceType));
            attackClip = customAttackClip != null ? customAttackClip : (realAttack != null ? realAttack : MonsterVoiceBank.CreateAttackClip(voiceType));
            scareClip = MonsterVoiceBank.CreateScareClip(voiceType);
        }

        private void Start()
        {
            GameObject playerGo = GameObject.Find("Player");
            if (playerGo != null)
            {
                playerTransform = playerGo.transform;
                playerHealth = playerGo.GetComponent<PlayerHealth>();
                playerController = playerGo.GetComponent<SimpleFirstPersonController>();
            }

            if (randomizeSpawnAndPatrol && patrolPoints != null && patrolPoints.Length > 1 && agent != null)
            {
                int startIdx = PickRandomWaypointIndex(-1, minDistFromPlayer: 8f);
                patrolIndex = startIdx;
                if (patrolPoints[startIdx] != null && agent.isOnNavMesh)
                {
                    agent.Warp(patrolPoints[startIdx].position);
                }
                patrolIndex = PickRandomWaypointIndex(startIdx, minDistFromPlayer: 0f);
            }

            EnterState(State.Patrol);
        }

        private int PickRandomWaypointIndex(int excludeIndex, float minDistFromPlayer)
        {
            if (patrolPoints == null || patrolPoints.Length == 0) return 0;
            if (patrolPoints.Length == 1) return 0;

            for (int attempt = 0; attempt < 12; attempt++)
            {
                int idx = Random.Range(0, patrolPoints.Length);
                if (idx == excludeIndex) continue;
                if (minDistFromPlayer > 0f && playerTransform != null && patrolPoints[idx] != null)
                {
                    if (Vector3.Distance(patrolPoints[idx].position, playerTransform.position) < minDistFromPlayer)
                        continue;
                }
                return idx;
            }
            return (excludeIndex + 1) % patrolPoints.Length;
        }

        private void OnEnable()
        {
            SoundEmitter.OnSoundEmitted += HandleSoundHeard;
        }

        private void OnDisable()
        {
            SoundEmitter.OnSoundEmitted -= HandleSoundHeard;
        }

        public void SetPatrolPoints(Transform[] points)
        {
            patrolPoints = points;
            patrolIndex = 0;
            if (agent != null && agent.isOnNavMesh && points != null && points.Length > 0)
            {
                agent.SetDestination(points[0].position);
            }
        }

        private void HandleSoundHeard(SoundEvent sound)
        {
            if (agent == null || !agent.isOnNavMesh) return;
            if (sound.Source == gameObject || sound.Category == SoundCategory.MonsterVocal) return;

            // Blind enemy mechanic: hears Sonar [E] pulses and normal/sprint footsteps (5m walk radius); crouch walk emits nothing
            bool isSonar = sound.Category == SoundCategory.SonarPulse;
            bool isFootstep = sound.Category == SoundCategory.FootstepWalk || sound.Category == SoundCategory.FootstepSprint;
            if (!isSonar && !isFootstep) return;

            float dist = Vector3.Distance(transform.position, sound.Origin);
            float effectiveRadius = isFootstep && sound.Category == SoundCategory.FootstepWalk
                ? Mathf.Min(5.0f, sound.Radius * hearingSensitivity)
                : sound.Radius * hearingSensitivity;

            if (dist <= effectiveRadius)
            {
                investigateTarget = sound.Origin;
                checkedPreviousHidingSpot = false;
                ignoreHiddenPlayerUntilExit = false;

                sonarAlertTimer = sonarAlertGlowDuration;
                glowPulseTimer = alertGlowInterval;
                if (cachedSonarTarget != null) cachedSonarTarget.OnSonarPulseHit(0.16f, 0.12f);

                // Rush toward the player's last heard Sonar / footstep location
                if (HorrorSoundscapeManager.Instance != null)
                {
                    HorrorSoundscapeManager.Instance.PlayAlertStinger();
                }
                EnterState(State.Chase);
            }
        }

        private void Update()
        {
            if (agent == null || !agent.isOnNavMesh || Time.timeScale <= 0f) return;

            UpdateProximityCheck();
            UpdateHidePatrolCooldown();
            UpdateStateMachine();
            UpdateAnimator();
            UpdateGhostFloat();
            UpdateThreatRedGlow();

            growlTimer -= Time.deltaTime;
            if (growlTimer <= 0f)
            {
                // Keep patrol stalking mostly silent & eerie (no constant growl spam); vocalize mainly during chase
                growlTimer = currentState == State.Chase
                    ? Random.Range(5.5f, 8.5f)
                    : Random.Range(16.0f, 25.0f);

                if (growlClip != null && audioSource != null)
                {
                    audioSource.pitch = Random.Range(0.84f, 0.98f);
                    audioSource.PlayOneShot(growlClip, currentState == State.Chase ? 0.52f : 0.22f);
                }

                // Emit acoustic trace so player sees Daredevil dotted sound filament toward monster
                SoundEmitter.Emit(transform.position, currentState == State.Chase ? 20f : 14f, 0.7f, SoundCategory.MonsterVocal, gameObject);
                if (playerTransform != null && Vector3.Distance(transform.position, playerTransform.position) <= 6.5f)
                {
                    if (cachedSonarTarget != null) cachedSonarTarget.OnSonarPulseHit(1.2f, 1.0f);
                }
            }
        }

        private void UpdateGhostFloat()
        {
            if (!isFloatingGhost || visualTransform == null) return;
            float hover = floatBaseOffset + Mathf.Sin(Time.time * 2.5f + GetInstanceID() * 0.1f) * floatAmplitude;
            visualTransform.localPosition = new Vector3(visualBaseLocalPos.x, visualBaseLocalPos.y + hover, visualBaseLocalPos.z);
        }

        public void OnSonarRevealed(float distance)
        {
            if (Time.time - lastScareTime < 4.5f) return;
            lastScareTime = Time.time;
            if (audioSource != null && scareClip != null)
            {
                audioSource.PlayOneShot(scareClip, isFloatingGhost ? 0.95f : 0.65f);
            }
            if (distance <= 8.5f && HorrorSoundscapeManager.Instance != null)
            {
                HorrorSoundscapeManager.Instance.PlayJumpscareStinger();
            }
        }

        private void UpdateHidePatrolCooldown()
        {
            bool isHidden = playerController != null && playerController.IsHidden;
            if (isHidden)
            {
                playerHiddenTimer += Time.deltaTime;
                if (playerHiddenTimer >= hidePatrolReturnCooldown)
                {
                    ignoreHiddenPlayerUntilExit = true;
                    if (currentState != State.Patrol && currentState != State.Idle && currentState != State.Return)
                    {
                        sonarAlertTimer = 0f;
                        EnterState(State.Patrol);
                    }
                }
            }
            else
            {
                playerHiddenTimer = 0f;
                ignoreHiddenPlayerUntilExit = false;
            }
        }

        private void UpdateThreatRedGlow()
        {
            if (cachedSonarTarget == null) return;

            if (sonarAlertTimer > 0f)
            {
                sonarAlertTimer -= Time.deltaTime;
            }

            bool isAlerted = sonarAlertTimer > 0f
                || currentState == State.Investigate
                || currentState == State.Chase
                || currentState == State.Attack
                || currentState == State.Search;

            glowPulseTimer -= Time.deltaTime;
            if (glowPulseTimer <= 0f)
            {
                if (isAlerted)
                {
                    // Faster than 0.5s (<0.5s) when alerted/attacking
                    glowPulseTimer = Mathf.Clamp(alertGlowInterval, 0.18f, 0.45f);
                    cachedSonarTarget.OnSonarPulseHit(0.14f, 0.12f);
                }
                else
                {
                    // Every 0.5s - 1.0s when patrolling / not attacking
                    glowPulseTimer = Random.Range(patrolGlowMinInterval, patrolGlowMaxInterval);
                    cachedSonarTarget.OnSonarPulseHit(0.22f, 0.28f);
                }
            }
        }

        private void UpdateProximityCheck()
        {
            if (playerTransform == null || (playerHealth != null && playerHealth.IsDead)) return;

            bool isHidden = playerController != null && playerController.IsHidden;
            if (isHidden)
            {
                // Enemies are blind and cannot see hidden players
                return;
            }

            // Blind enemy: no sight/FOV detection — only attacks if player physically collides/gets within melee contact range
            float distToPlayer = Vector3.Distance(transform.position, playerTransform.position);
            Vector3 targetEye = playerTransform.position + Vector3.up * 0.9f;

            if (distToPlayer <= attackRange && HasLineOfSightTo(targetEye, false))
            {
                EnterState(State.Attack);
            }
        }

        private void UpdateStateMachine()
        {
            switch (currentState)
            {
                case State.Idle:
                    stateTimer -= Time.deltaTime;
                    if (stateTimer <= 0f) EnterState(State.Patrol);
                    break;

                case State.Patrol:
                    if (patrolPoints == null || patrolPoints.Length == 0) return;
                    if (!agent.pathPending && agent.remainingDistance <= 0.85f)
                    {
                        patrolIndex = randomizeSpawnAndPatrol
                            ? PickRandomWaypointIndex(patrolIndex, minDistFromPlayer: 0f)
                            : (patrolIndex + 1) % patrolPoints.Length;
                        EnterState(State.Idle);
                    }
                    break;

                case State.Investigate:
                    stateTimer -= Time.deltaTime;
                    if ((!agent.pathPending && agent.remainingDistance <= 1.0f) || stateTimer <= 0f)
                    {
                        if (!checkedPreviousHidingSpot && !ignoreHiddenPlayerUntilExit && HidingSpotInteractable.LastUsedHidingSpot != null)
                        {
                            Vector3 hideCheckPos = HidingSpotInteractable.LastUsedHidingSpot.ApproachWorldPosition;
                            if (Vector3.Distance(transform.position, hideCheckPos) <= previousHideCheckRange)
                            {
                                checkedPreviousHidingSpot = true;
                                investigateTarget = hideCheckPos;
                                stateTimer = investigateTimeout;
                                agent.SetDestination(investigateTarget);
                                break;
                            }
                        }
                        EnterState(State.Search);
                    }
                    break;

                case State.Chase:
                    // Blind chase: runs ONLY to the player's last Sonar location (investigateTarget), then checks previous hiding spot
                    if (!agent.pathPending && agent.remainingDistance <= 1.15f)
                    {
                        if (!checkedPreviousHidingSpot && !ignoreHiddenPlayerUntilExit && HidingSpotInteractable.LastUsedHidingSpot != null)
                        {
                            Vector3 hideCheckPos = HidingSpotInteractable.LastUsedHidingSpot.ApproachWorldPosition;
                            if (Vector3.Distance(transform.position, hideCheckPos) <= previousHideCheckRange)
                            {
                                checkedPreviousHidingSpot = true;
                                investigateTarget = hideCheckPos;
                                EnterState(State.Investigate);
                                break;
                            }
                        }
                        EnterState(State.Search);
                    }
                    break;

                case State.Attack:
                    if (playerTransform == null || (playerController != null && playerController.IsHidden))
                    {
                        EnterState(State.Search);
                        break;
                    }
                    float atkDist = Vector3.Distance(transform.position, playerTransform.position);
                    if (atkDist > attackRange * 1.35f)
                    {
                        EnterState(State.Chase);
                        break;
                    }
                    if (Time.time - lastAttackTime >= attackCooldown)
                    {
                        lastAttackTime = Time.time;
                        if (animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null)
                        {
                            animator.SetTrigger(AnimAttackHash);
                        }
                        if (audioSource != null && attackClip != null) audioSource.PlayOneShot(attackClip, 0.9f);
                        if (playerHealth != null && HasLineOfSightTo(playerTransform.position + Vector3.up * 0.9f, false))
                        {
                            playerHealth.TakeDamage(attackDamage, "The Stalker tracked your sound.");
                        }
                    }
                    break;

                case State.Search:
                    stateTimer -= Time.deltaTime;
                    if (stateTimer <= 0f) EnterState(State.Return);
                    break;

                case State.Return:
                    if (!agent.pathPending && agent.remainingDistance <= 1.0f)
                    {
                        EnterState(State.Patrol);
                    }
                    break;
            }
        }

        private void EnterState(State next)
        {
            currentState = next;
            if (agent == null || !agent.isOnNavMesh) return;

            switch (next)
            {
                case State.Idle:
                    agent.isStopped = true;
                    stateTimer = idleWaitTime;
                    break;

                case State.Patrol:
                    agent.isStopped = false;
                    agent.speed = patrolSpeed;
                    if (patrolPoints != null && patrolPoints.Length > 0)
                    {
                        agent.SetDestination(patrolPoints[patrolIndex % patrolPoints.Length].position);
                    }
                    break;

                case State.Investigate:
                    agent.isStopped = false;
                    agent.speed = investigateSpeed;
                    stateTimer = investigateTimeout;
                    agent.SetDestination(investigateTarget);
                    break;

                case State.Chase:
                    agent.isStopped = false;
                    agent.speed = chaseSpeed;
                    agent.SetDestination(investigateTarget);
                    break;

                case State.Attack:
                    agent.isStopped = true;
                    break;

                case State.Search:
                    agent.isStopped = true;
                    stateTimer = searchDuration;
                    break;

                case State.Return:
                    agent.isStopped = false;
                    agent.speed = patrolSpeed;
                    if (patrolPoints != null && patrolPoints.Length > 0)
                    {
                        agent.SetDestination(patrolPoints[patrolIndex % patrolPoints.Length].position);
                    }
                    break;
            }
        }

        private void UpdateAnimator()
        {
            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>(true);
                if (animator != null)
                {
                    animator.applyRootMotion = false;
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                }
            }
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;

            float speed = agent != null ? agent.velocity.magnitude : 0f;
            animator.SetFloat(AnimSpeedHash, speed, 0.1f, Time.deltaTime);
            animator.SetBool(AnimIsChasingHash, currentState == State.Chase);
        }

        private bool HasLineOfSightTo(Vector3 targetPoint, bool requireFov = true)
        {
            Vector3 eye = transform.position + Vector3.up * 1.3f;
            Vector3 dir = targetPoint - eye;
            float dist = dir.magnitude;
            if (dist < 0.1f) return true;

            if (requireFov)
            {
                Vector3 flatDir = new Vector3(dir.x, 0f, dir.z);
                if (flatDir.sqrMagnitude > 0.001f && Vector3.Angle(transform.forward, flatDir.normalized) > visionHalfAngleDeg)
                {
                    return false;
                }
            }

            // Walls and closed doors block LOS so AI cannot see through doors/walls
            if (Physics.Raycast(eye, dir.normalized, out RaycastHit hit, dist, obstructionMask, QueryTriggerInteraction.Ignore))
            {
                return playerTransform != null && (hit.transform == playerTransform || hit.transform.IsChildOf(playerTransform));
            }
            return true;
        }
    }
}
