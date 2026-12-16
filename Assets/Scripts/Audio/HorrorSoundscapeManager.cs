using UnityEngine;

namespace SilentWorld.Audio
{
    using SilentWorld.AI;
    using SilentWorld.Interaction;
    using SilentWorld.Player;

    /// <summary>
    /// Movie-grade horror soundscape director for Silent World:
    /// - 3-layer adaptive ambience (Mansion Dark Drone, Basement Boiler Industrial Loop, Chase Terror Layer)
    /// - Random 3D spatialized horror noises around the player (creaks, whispers, distant thuds, gate groans, basement drips)
    /// - Cinematic horror stingers (Alert BRAAAM, Jumpscare Screech, Damage Slash, Item Pickup, Scared Breathing)
    /// Loads mastered OGG clips from Resources/Audio/Horror/ with zero Inspector wiring fragility.
    /// </summary>
    [DisallowMultipleComponent]
    public class HorrorSoundscapeManager : MonoBehaviour
    {
        public static HorrorSoundscapeManager Instance { get; private set; }

        [Header("Mode")]
        [SerializeField] private bool mainMenuMode = false;

        [Header("Volumes")]
        [SerializeField, Range(0f, 1f)] private float mansionAmbienceVolume = 0.38f;
        [SerializeField, Range(0f, 1f)] private float basementAmbienceVolume = 0.34f;
        [SerializeField, Range(0f, 1f)] private float chaseLayerMaxVolume = 0.62f;
        [SerializeField, Range(0f, 1f)] private float spatialScareVolume = 0.62f;
        [SerializeField, Range(0f, 1f)] private float stingerVolume = 0.78f;

        [Header("Spatial Horror Timing")]
        [SerializeField] private float minScareInterval = 9f;
        [SerializeField] private float maxScareInterval = 18f;

        private AudioSource mansionAmbSource;
        private AudioSource basementAmbSource;
        private AudioSource chaseAmbSource;
        private AudioSource stingerSource;
        private AudioSource spatialSource;

        private AudioClip[] alertStingers;
        private AudioClip[] scareStingers;
        private AudioClip[] spatialNoises;
        private AudioClip[] scaredBreaths;
        private AudioClip tensionHitClip;
        private AudioClip damageHitClip;
        private AudioClip itemPickupClip;
        private AudioClip basementDripClip;

        private Transform playerTransform;
        private StalkerAI[] cachedStalkers;
        private float spatialTimer = 7f;
        private float lastAlertStingerTime = -20f;
        private float lastJumpscareTime = -20f;
        private float lastBreathTime = -20f;
        private float stingerDuckAmount = 0f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            InitializeAudioSources();
            LoadHorrorClips();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            if (mainMenuMode)
            {
                AudioClip menuClip = Resources.Load<AudioClip>("Audio/Horror/Ambience_Menu_Dark");
                if (menuClip != null && mansionAmbSource != null)
                {
                    mansionAmbSource.clip = menuClip;
                    mansionAmbSource.volume = 0.34f;
                    mansionAmbSource.Play();
                }
                return;
            }

            GameObject playerGo = GameObject.Find("Player");
            if (playerGo != null) playerTransform = playerGo.transform;
            cachedStalkers = FindObjectsByType<StalkerAI>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            StartAmbienceLayer(mansionAmbSource, "Audio/Horror/Ambience_Mansion_Main", mansionAmbienceVolume);
            StartAmbienceLayer(basementAmbSource, "Audio/Horror/Ambience_Basement_Boiler", 0f);
            StartAmbienceLayer(chaseAmbSource, "Audio/Horror/Ambience_Chase_Dread", 0f);

            spatialTimer = Random.Range(6f, 12f);
        }

        private void InitializeAudioSources()
        {
            mansionAmbSource = CreateChildSource("Ambience_Mansion", loop: true, spatial: false);
            basementAmbSource = CreateChildSource("Ambience_Basement", loop: true, spatial: false);
            chaseAmbSource = CreateChildSource("Ambience_Chase", loop: true, spatial: false);
            stingerSource = CreateChildSource("Horror_Stingers", loop: false, spatial: false);
            spatialSource = CreateChildSource("Horror_Spatial3D", loop: false, spatial: true);
            spatialSource.minDistance = 2.5f;
            spatialSource.maxDistance = 26f;
            spatialSource.rolloffMode = AudioRolloffMode.Logarithmic;
        }

        private AudioSource CreateChildSource(string childName, bool loop, bool spatial)
        {
            GameObject go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.loop = loop;
            src.playOnAwake = false;
            src.spatialBlend = spatial ? 1.0f : 0.0f;
            src.volume = 1f;
            return src;
        }

        private void StartAmbienceLayer(AudioSource src, string resourcePath, float initialVolume)
        {
            if (src == null) return;
            AudioClip clip = Resources.Load<AudioClip>(resourcePath);
            if (clip == null) return;
            src.clip = clip;
            src.volume = initialVolume;
            src.Play();
        }

        private void LoadHorrorClips()
        {
            alertStingers = LoadClipArray(
                "Audio/Horror/Stinger_Alert_Boom_01",
                "Audio/Horror/Stinger_Alert_Boom_02");

            scareStingers = LoadClipArray(
                "Audio/Horror/Stinger_Scare_High_01",
                "Audio/Horror/Stinger_Scare_High_02");

            spatialNoises = LoadClipArray(
                "Audio/Horror/Spatial_Creak_Snap_01",
                "Audio/Horror/Spatial_Creak_Snap_02",
                "Audio/Horror/Spatial_Whisper_Laugh_01",
                "Audio/Horror/Spatial_Whisper_Laugh_02",
                "Audio/Horror/Spatial_Heavy_Gate",
                "Audio/Horror/Stinger_Distant_Thud_01");

            scaredBreaths = LoadClipArray(
                "Audio/Horror/Player_Breath_Scared_01",
                "Audio/Horror/Player_Breath_Scared_02",
                "Audio/Horror/Player_Breath_Scared_03");

            tensionHitClip = Resources.Load<AudioClip>("Audio/Horror/Stinger_Tension_Hit_01");
            damageHitClip = Resources.Load<AudioClip>("Audio/Horror/Player_Damage_Hit_01");
            itemPickupClip = Resources.Load<AudioClip>("Audio/Horror/SFX_Item_Pickup");
            basementDripClip = Resources.Load<AudioClip>("Audio/Horror/Ambience_Basement_Drip");
        }

        private static AudioClip[] LoadClipArray(params string[] paths)
        {
            AudioClip[] loaded = new AudioClip[paths.Length];
            int count = 0;
            for (int i = 0; i < paths.Length; i++)
            {
                AudioClip c = Resources.Load<AudioClip>(paths[i]);
                if (c != null) loaded[count++] = c;
            }
            if (count == paths.Length) return loaded;

            AudioClip[] trimmed = new AudioClip[count];
            for (int i = 0; i < count; i++) trimmed[i] = loaded[i];
            return trimmed;
        }

        private void Update()
        {
            if (mainMenuMode || Time.timeScale <= 0f) return;

            float dt = Time.deltaTime;
            if (stingerDuckAmount > 0f)
            {
                stingerDuckAmount = Mathf.Max(0f, stingerDuckAmount - dt * 0.65f);
            }

            UpdateAdaptiveAmbience(dt);
            UpdateRandomSpatialScares(dt);
        }

        private void UpdateAdaptiveAmbience(float dt)
        {
            bool inBasement = playerTransform != null && playerTransform.position.y < -1.1f;
            bool isHidden = HidingSpotInteractable.ActiveHidingSpot != null;

            float chaseIntensity = 0f;
            if (playerTransform != null && cachedStalkers != null)
            {
                Vector3 p = playerTransform.position;
                for (int i = 0; i < cachedStalkers.Length; i++)
                {
                    StalkerAI s = cachedStalkers[i];
                    if (s == null || !s.gameObject.activeInHierarchy) continue;

                    float dist = Vector3.Distance(p, s.transform.position);
                    float prox = Mathf.Clamp01(1f - (dist / 12f));
                    if (s.CurrentState == StalkerAI.State.Chase || s.CurrentState == StalkerAI.State.Attack)
                    {
                        chaseIntensity = Mathf.Max(chaseIntensity, Mathf.Max(0.75f, prox));
                    }
                    else if (s.CurrentState == StalkerAI.State.Investigate || s.CurrentState == StalkerAI.State.Search)
                    {
                        chaseIntensity = Mathf.Max(chaseIntensity, prox * 0.65f);
                    }
                    else
                    {
                        chaseIntensity = Mathf.Max(chaseIntensity, prox * 0.35f);
                    }
                }
            }

            float duckFactor = 1f - (stingerDuckAmount * 0.45f);
            float hideMuffle = isHidden ? 0.65f : 1.0f;

            float targetMansion = (inBasement ? mansionAmbienceVolume * 0.35f : mansionAmbienceVolume) * duckFactor * hideMuffle;
            float targetBasement = (inBasement ? basementAmbienceVolume : 0f) * duckFactor * hideMuffle;
            float targetChase = chaseIntensity * chaseLayerMaxVolume * duckFactor;

            if (mansionAmbSource != null)
                mansionAmbSource.volume = Mathf.MoveTowards(mansionAmbSource.volume, targetMansion, dt * 0.45f);
            if (basementAmbSource != null)
                basementAmbSource.volume = Mathf.MoveTowards(basementAmbSource.volume, targetBasement, dt * 0.45f);
            if (chaseAmbSource != null)
                chaseAmbSource.volume = Mathf.MoveTowards(chaseAmbSource.volume, targetChase, dt * 0.85f);
        }

        private void UpdateRandomSpatialScares(float dt)
        {
            if (playerTransform == null || spatialSource == null || spatialNoises == null || spatialNoises.Length == 0) return;

            spatialTimer -= dt;
            if (spatialTimer > 0f) return;

            spatialTimer = Random.Range(minScareInterval, maxScareInterval);

            bool inBasement = playerTransform.position.y < -1.1f;
            AudioClip clip = (inBasement && basementDripClip != null && Random.value < 0.35f)
                ? basementDripClip
                : spatialNoises[Random.Range(0, spatialNoises.Length)];

            if (clip == null) return;

            // Position sound 6–14m away, biased slightly behind/beside the player's ears for movie-style dread
            float angleDeg = Random.Range(75f, 285f);
            Vector3 dir = Quaternion.Euler(0f, angleDeg, 0f) * playerTransform.forward;
            float dist = Random.Range(6.5f, 13.5f);
            Vector3 soundPos = playerTransform.position + dir * dist + Vector3.up * Random.Range(-0.5f, 2.2f);

            spatialSource.transform.position = soundPos;
            spatialSource.pitch = Random.Range(0.86f, 1.08f);
            spatialSource.PlayOneShot(clip, spatialScareVolume * Random.Range(0.75f, 1.0f));
        }

        public void SetMainMenuMode(bool isMainMenu)
        {
            mainMenuMode = isMainMenu;
        }

        public void PlayAlertStinger()
        {
            if (stingerSource == null || alertStingers == null || alertStingers.Length == 0) return;
            if (Time.time - lastAlertStingerTime < 6.0f) return;
            lastAlertStingerTime = Time.time;

            AudioClip clip = alertStingers[Random.Range(0, alertStingers.Length)];
            stingerSource.pitch = Random.Range(0.94f, 1.04f);
            stingerSource.PlayOneShot(clip, stingerVolume * 0.88f);
            stingerDuckAmount = 0.85f;
        }

        public void PlayJumpscareStinger()
        {
            if (stingerSource == null || scareStingers == null || scareStingers.Length == 0) return;
            if (Time.time - lastJumpscareTime < 5.0f) return;
            lastJumpscareTime = Time.time;

            AudioClip clip = scareStingers[Random.Range(0, scareStingers.Length)];
            stingerSource.pitch = Random.Range(0.95f, 1.06f);
            stingerSource.PlayOneShot(clip, stingerVolume);
            stingerDuckAmount = 1.0f;
        }

        public void PlayDamageImpact()
        {
            if (stingerSource == null) return;
            if (damageHitClip != null)
            {
                stingerSource.pitch = Random.Range(0.92f, 1.08f);
                stingerSource.PlayOneShot(damageHitClip, stingerVolume * 0.95f);
            }
            if (tensionHitClip != null)
            {
                stingerSource.PlayOneShot(tensionHitClip, stingerVolume * 0.65f);
            }
            stingerDuckAmount = 0.9f;
        }

        public void PlayItemPickup()
        {
            if (stingerSource == null || itemPickupClip == null) return;
            stingerSource.pitch = 1.0f;
            stingerSource.PlayOneShot(itemPickupClip, 0.58f);
        }

        public void PlayScaredBreath(float volumeScale = 0.65f)
        {
            if (stingerSource == null || scaredBreaths == null || scaredBreaths.Length == 0) return;
            if (Time.time - lastBreathTime < 2.2f) return;
            lastBreathTime = Time.time;

            AudioClip clip = scaredBreaths[Random.Range(0, scaredBreaths.Length)];
            stingerSource.pitch = Random.Range(0.94f, 1.06f);
            stingerSource.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
        }
    }
}
