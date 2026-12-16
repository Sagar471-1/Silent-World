using System.Collections;
using UnityEngine;

namespace SilentWorld.Riddles
{
    using SilentWorld.Audio;
    using SilentWorld.Interaction;
    using SilentWorld.Sonar;

    /// <summary>
    /// Riddle 1: Grandfather Clock (Foyer) -> Combination Safe (Study).
    /// Clock chimes a 3-part rhythm every 30s (configurable, default 2 - 4 - 1).
    /// Also interactable [F] to play chime immediately if testing.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    [RequireComponent(typeof(SonarTarget))]
    public class ClockSafeRiddle : MonoBehaviour, IInteractable
    {
        public enum Role { GrandfatherClock, CombinationSafe, SafeDial }

        [SerializeField] private Role role = Role.GrandfatherClock;
        [SerializeField] private int[] targetCode = new int[] { 2, 4, 1 };
        [SerializeField] private float chimeIntervalSeconds = 30f;

        [Header("Safe Reward (if CombinationSafe)")]
        [SerializeField] private PickupItem westCrestReward;

        private AudioSource audioSource;
        private AudioClip chimeClip;
        private AudioClip clickClip;
        private readonly int[] currentDigits = new int[] { 0, 0, 0 };
        private int activeDialIndex = 0;
        private bool safeOpened = false;
        private float chimeTimer = 3f; // Plays soon after entering Foyer, then every 30s
        private bool isChiming = false;

        public int[] TargetCode => targetCode;

        private void Awake()
        {
            SonarTarget st = GetComponent<SonarTarget>();
            if (st != null) st.SetCategory(SonarCategory.PuzzleObject);

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 1.0f;
            audioSource.maxDistance = 26f;
            audioSource.playOnAwake = false;

            chimeClip = GenerateBellChime(330f, 0.45f);
            clickClip = GenerateBellChime(680f, 0.12f);
        }

        public void ConfigureClock(int[] code, float interval = 30f)
        {
            role = Role.GrandfatherClock;
            targetCode = code;
            chimeIntervalSeconds = interval;
        }

        public void ConfigureSafe(int[] code, PickupItem reward)
        {
            role = Role.CombinationSafe;
            targetCode = code;
            westCrestReward = reward;
            if (westCrestReward != null) westCrestReward.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (role != Role.GrandfatherClock || isChiming) return;

            chimeTimer -= Time.deltaTime;
            if (chimeTimer <= 0f)
            {
                chimeTimer = chimeIntervalSeconds;
                StartCoroutine(PlayChimeCadence());
            }
        }

        public IEnumerator PlayChimeCadence()
        {
            isChiming = true;
            for (int g = 0; g < targetCode.Length; g++)
            {
                int count = targetCode[g];
                for (int c = 0; c < count; c++)
                {
                    if (chimeClip != null && audioSource != null)
                        audioSource.PlayOneShot(chimeClip, 0.9f);
                    yield return new WaitForSeconds(0.45f);
                }
                yield return new WaitForSeconds(0.95f);
            }
            isChiming = false;
        }

        public string GetInteractionPrompt(PlayerInventory inventory)
        {
            if (role == Role.GrandfatherClock)
            {
                return "[F] Listen closely to Grandfather Clock";
            }

            if (safeOpened) return "Combination Safe (Opened)";

            return $"[F] Turn Safe Dial #{activeDialIndex + 1} [{currentDigits[0]}-{currentDigits[1]}-{currentDigits[2]}] (Listen to Foyer Clock chimes)";
        }

        public void Interact(PlayerInteractor interactor)
        {
            if (role == Role.GrandfatherClock)
            {
                if (!isChiming)
                {
                    chimeTimer = chimeIntervalSeconds;
                    StartCoroutine(PlayChimeCadence());
                }
                interactor.ShowFeedback("Listening to the Clock's 3-part chime cadence...", 3.0f);
                return;
            }

            if (safeOpened) return;

            // Advance active dial (1..5), or advance dial slot after matching current digit or cycling
            currentDigits[activeDialIndex] = (currentDigits[activeDialIndex] % 5) + 1;
            if (clickClip != null && audioSource != null) audioSource.PlayOneShot(clickClip, 0.7f);

            // Auto-advance dial when matching this digit OR allow full code entry sequentially
            if (currentDigits[activeDialIndex] == targetCode[activeDialIndex])
            {
                if (activeDialIndex < 2)
                {
                    activeDialIndex++;
                    interactor.ShowFeedback($"Dial {activeDialIndex} locked! Entering Dial {activeDialIndex + 1} [{currentDigits[0]}-{currentDigits[1]}-{currentDigits[2]}]", 2.0f);
                    return;
                }
            }

            if (currentDigits[0] == targetCode[0] && currentDigits[1] == targetCode[1] && currentDigits[2] == targetCode[2])
            {
                UnlockSafe(interactor);
            }
            else
            {
                interactor.ShowFeedback($"Safe Dial {activeDialIndex + 1}: [{currentDigits[0]}-{currentDigits[1]}-{currentDigits[2]}]", 1.5f);
            }
        }

        public void UnlockSafe(PlayerInteractor interactor = null)
        {
            if (safeOpened) return;
            safeOpened = true;

            if (chimeClip != null && audioSource != null) audioSource.PlayOneShot(chimeClip, 1.0f);
            SoundEmitter.Emit(transform.position, 14f, 0.7f, SoundCategory.PropNoise, gameObject);

            if (westCrestReward != null)
            {
                westCrestReward.gameObject.SetActive(true);
            }

            if (AudioRiddleManager.Instance != null)
            {
                AudioRiddleManager.Instance.MarkClockSafeSolved();
            }

            if (interactor != null)
            {
                interactor.ShowFeedback("Combination Safe Unlocked! West Crest revealed inside!", 3.5f);
            }
        }

        private AudioClip GenerateBellChime(float freq, float dur)
        {
            int sr = 22050;
            int count = Mathf.FloorToInt(sr * dur);
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-6.5f * t);
                float tone = Mathf.Sin(2f * Mathf.PI * freq * t) + 0.45f * Mathf.Sin(2f * Mathf.PI * freq * 2.02f * t);
                data[i] = tone * env * 0.55f;
            }
            AudioClip clip = AudioClip.Create("ChimeTone", count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
