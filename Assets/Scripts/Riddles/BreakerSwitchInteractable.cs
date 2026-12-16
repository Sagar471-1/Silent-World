using UnityEngine;

namespace SilentWorld.Riddles
{
    using SilentWorld.Interaction;
    using SilentWorld.Sonar;

    [RequireComponent(typeof(Collider))]
    [RequireComponent(typeof(SonarTarget))]
    public class BreakerSwitchInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private int breakerIndex = 1; // 1=A, 2=B, 3=C
        [SerializeField] private string breakerName = "Breaker A (Living Room)";
        [SerializeField] private BreakerSequenceRiddle manager;

        private AudioSource audioSource;
        private AudioClip clunkClip;

        private void Awake()
        {
            SonarTarget st = GetComponent<SonarTarget>();
            if (st != null) st.SetCategory(SonarCategory.PuzzleObject);

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 1.0f;
            audioSource.maxDistance = 24f;
            clunkClip = GenerateClunkClip();
        }

        public void Configure(int idx, string label, BreakerSequenceRiddle riddle)
        {
            breakerIndex = idx;
            breakerName = label;
            manager = riddle;
        }

        public string GetInteractionPrompt(PlayerInventory inventory) => $"[F] Flip {breakerName}";

        public void Interact(PlayerInteractor interactor)
        {
            if (clunkClip != null && audioSource != null) audioSource.PlayOneShot(clunkClip, 1.0f);
            if (manager == null) manager = FindFirstObjectByType<BreakerSequenceRiddle>();
            manager?.FlipBreaker(breakerIndex, breakerName, transform.position, interactor);
        }

        private AudioClip GenerateClunkClip()
        {
            int sr = 22050;
            float dur = 0.25f;
            int count = Mathf.FloorToInt(sr * dur);
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-18f * t);
                data[i] = Mathf.Sin(2f * Mathf.PI * 160f * t) * env * 0.8f;
            }
            AudioClip clip = AudioClip.Create("BreakerClunk", count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
