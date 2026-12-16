using UnityEngine;

namespace SilentWorld.Environment
{
    using SilentWorld.Audio;
    using SilentWorld.Player;

    /// <summary>
    /// Kitchen noise-trap prop (cans/pots) that clatters loudly if the player bumps into it while not crouching.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class NoiseProp : MonoBehaviour
    {
        [SerializeField] private float noiseRadius = 20f;
        [SerializeField] private float cooldown = 2.0f;

        private AudioSource audioSource;
        private AudioClip clatterClip;
        private float lastTime = -10f;

        private void Awake()
        {
            Collider col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 1.0f;
            audioSource.maxDistance = 20f;
            audioSource.playOnAwake = false;
            clatterClip = GenerateClatterClip();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (Time.time - lastTime < cooldown) return;
            SimpleFirstPersonController player = other.GetComponent<SimpleFirstPersonController>();
            if (player == null || player.IsCrouching) return;

            lastTime = Time.time;
            if (clatterClip != null && audioSource != null)
            {
                audioSource.PlayOneShot(clatterClip, 0.85f);
            }
            SoundEmitter.Emit(transform.position, noiseRadius, 0.9f, SoundCategory.PropNoise, gameObject);
        }

        private AudioClip GenerateClatterClip()
        {
            int sr = 22050;
            float dur = 0.45f;
            int count = Mathf.FloorToInt(sr * dur);
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-9f * t);
                float ring = Mathf.Sin(2f * Mathf.PI * 880f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 1340f * t) * 0.4f;
                data[i] = ring * env * 0.7f;
            }
            AudioClip clip = AudioClip.Create("MetalClatter", count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
