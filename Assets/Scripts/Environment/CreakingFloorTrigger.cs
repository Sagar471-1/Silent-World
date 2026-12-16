using UnityEngine;

namespace SilentWorld.Environment
{
    using SilentWorld.Audio;
    using SilentWorld.Player;

    /// <summary>
    /// Upper Gallery creaking floorboard trigger.
    /// Silent if crouching, soft creak if walking, loud SoundEmitter alert if sprinting (Shift).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class CreakingFloorTrigger : MonoBehaviour
    {
        [SerializeField] private float walkCreakRadius = 6f;
        [SerializeField] private float sprintCreakRadius = 24f;
        [SerializeField] private float cooldown = 1.6f;

        private AudioSource audioSource;
        private AudioClip creakClip;
        private float lastTriggerTime = -10f;

        private void Awake()
        {
            Collider col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 1.0f;
            audioSource.maxDistance = 18f;
            audioSource.playOnAwake = false;

            creakClip = GenerateCreakClip();
        }

        private void OnTriggerStay(Collider other)
        {
            if (Time.time - lastTriggerTime < cooldown) return;

            SimpleFirstPersonController player = other.GetComponent<SimpleFirstPersonController>();
            if (player == null) return;

            if (player.IsCrouching) return; // Safe when crouching

            lastTriggerTime = Time.time;

            bool sprinting = player.IsSprinting;
            float radius = sprinting ? sprintCreakRadius : walkCreakRadius;
            float loudness = sprinting ? 1.0f : 0.35f;

            if (creakClip != null && audioSource != null)
            {
                audioSource.pitch = sprinting ? Random.Range(0.95f, 1.1f) : Random.Range(0.75f, 0.85f);
                audioSource.PlayOneShot(creakClip, sprinting ? 0.9f : 0.35f);
            }

            SoundEmitter.Emit(transform.position, radius, loudness, SoundCategory.CreakingFloor, gameObject);
        }

        private AudioClip GenerateCreakClip()
        {
            int sr = 22050;
            float dur = 0.55f;
            int count = Mathf.FloorToInt(sr * dur);
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Sin(Mathf.PI * (t / dur)) * Mathf.Exp(-1.8f * t);
                float freq = 140f + Mathf.Sin(t * 26f) * 45f;
                float stickSlip = Mathf.Sin(2f * Mathf.PI * freq * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * (freq * 2.1f) * t);
                data[i] = Mathf.Clamp(stickSlip * env * 0.65f, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create("WoodCreak", count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
