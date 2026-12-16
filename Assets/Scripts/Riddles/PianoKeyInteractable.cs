using UnityEngine;

namespace SilentWorld.Riddles
{
    using SilentWorld.Interaction;
    using SilentWorld.Sonar;

    [RequireComponent(typeof(Collider))]
    [RequireComponent(typeof(SonarTarget))]
    public class PianoKeyInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private string keyLabel = "Low Pitch Key";
        [SerializeField] private int pitchRank = 1;
        [SerializeField] private float toneFrequency = 220f;
        [SerializeField] private ResonancePianoRiddle parentRiddle;

        private AudioSource audioSource;
        private AudioClip noteClip;

        private void Awake()
        {
            SonarTarget st = GetComponent<SonarTarget>();
            if (st != null) st.SetCategory(SonarCategory.PuzzleObject);

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 1.0f;
            audioSource.maxDistance = 24f;
            audioSource.playOnAwake = false;
            noteClip = GenerateNoteClip(toneFrequency);
        }

        public void Configure(string label, int rank, float freq, ResonancePianoRiddle riddle)
        {
            keyLabel = label;
            pitchRank = rank;
            toneFrequency = freq;
            parentRiddle = riddle;
            noteClip = GenerateNoteClip(toneFrequency);
        }

        public string GetInteractionPrompt(PlayerInventory inventory) => $"[F] Strike Piano {keyLabel}";

        public void Interact(PlayerInteractor interactor)
        {
            if (noteClip != null && audioSource != null) audioSource.PlayOneShot(noteClip, 0.95f);
            if (parentRiddle == null) parentRiddle = FindFirstObjectByType<ResonancePianoRiddle>();
            parentRiddle?.PressKey(pitchRank, toneFrequency, transform.position, interactor);
        }

        private AudioClip GenerateNoteClip(float freq)
        {
            int sr = 22050;
            float dur = 0.85f;
            int count = Mathf.FloorToInt(sr * dur);
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-3.5f * t);
                data[i] = (Mathf.Sin(2f * Mathf.PI * freq * t) + 0.35f * Mathf.Sin(4f * Mathf.PI * freq * t)) * env * 0.65f;
            }
            AudioClip clip = AudioClip.Create($"PianoNote_{freq}", count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
