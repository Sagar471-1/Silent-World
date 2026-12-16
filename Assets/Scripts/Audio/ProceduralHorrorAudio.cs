using UnityEngine;

namespace SilentWorld.Audio
{
    public enum FootstepSurface
    {
        Wood,
        StoneTile,
        Stair
    }

    /// <summary>
    /// Synthesizes and caches lightweight procedural horror SFX (surface footsteps, door creaks/slams,
    /// heartbeat, and tense breathing) once at runtime with zero ongoing GC allocations.
    /// </summary>
    public static class ProceduralHorrorAudio
    {
        private const int SampleRate = 22050;

        private static AudioClip woodStepClip;
        private static AudioClip stoneStepClip;
        private static AudioClip stairStepClip;
        private static AudioClip doorCreakClip;
        private static AudioClip doorSlamClip;
        private static AudioClip heartbeatClip;
        private static AudioClip breathClip;

        public static FootstepSurface DetectSurface(Vector3 worldPos)
        {
            // Basement (Boiler Room & Cellar Vault) and Kitchen Pantry are stone/tile
            if (worldPos.y < -1.2f) return FootstepSurface.StoneTile;
            if (worldPos.x > 6.0f && worldPos.z > 18.0f && worldPos.y < 1.0f) return FootstepSurface.StoneTile;

            // Mid-elevation on staircases between floors
            if ((worldPos.y > 0.25f && worldPos.y < 3.35f) || (worldPos.y < -0.25f && worldPos.y > -3.55f))
            {
                return FootstepSurface.Stair;
            }

            return FootstepSurface.Wood;
        }

        public static AudioClip GetFootstepClip(FootstepSurface surface)
        {
            switch (surface)
            {
                case FootstepSurface.StoneTile:
                    if (stoneStepClip == null) stoneStepClip = BuildFootstepClip("SFX_Footstep_Stone", 0.11f, 180f, 920f, 0.55f);
                    return stoneStepClip;
                case FootstepSurface.Stair:
                    if (stairStepClip == null) stairStepClip = BuildFootstepClip("SFX_Footstep_Stair", 0.15f, 115f, 410f, 0.72f);
                    return stairStepClip;
                default:
                    if (woodStepClip == null) woodStepClip = BuildFootstepClip("SFX_Footstep_Wood", 0.13f, 95f, 340f, 0.65f);
                    return woodStepClip;
            }
        }

        public static AudioClip GetDoorCreakClip()
        {
            if (doorCreakClip == null) doorCreakClip = BuildDoorCreakClip();
            return doorCreakClip;
        }

        public static AudioClip GetDoorSlamClip()
        {
            if (doorSlamClip == null) doorSlamClip = BuildDoorSlamClip();
            return doorSlamClip;
        }

        public static AudioClip GetHeartbeatClip()
        {
            if (heartbeatClip == null) heartbeatClip = BuildHeartbeatClip();
            return heartbeatClip;
        }

        public static AudioClip GetBreathClip()
        {
            if (breathClip == null) breathClip = BuildBreathClip();
            return breathClip;
        }

        private static AudioClip BuildFootstepClip(string name, float duration, float bodyFreq, float clickFreq, float woodiness)
        {
            int samples = Mathf.Max(256, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[samples];
            uint seed = (uint)(bodyFreq * 97f + clickFreq * 13f);

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t * (28f + (1f - woodiness) * 18f));
                float clickEnv = Mathf.Exp(-t * 95f);

                // Deterministic LCG noise (zero System.Random allocation)
                seed = seed * 1664525u + 1013904223u;
                float noise = ((seed & 0xFFFFu) / 32768f) - 1f;

                float body = Mathf.Sin(2f * Mathf.PI * (bodyFreq * Mathf.Exp(-t * 6f)) * t) * woodiness;
                float tap = Mathf.Sin(2f * Mathf.PI * clickFreq * t) * 0.25f * clickEnv;
                float grit = noise * 0.35f * clickEnv;

                data[i] = Mathf.Clamp((body + tap + grit) * env * 0.85f, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildDoorCreakClip()
        {
            float duration = 0.58f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            float phase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / duration;
                float env = Mathf.Sin(Mathf.PI * u) * (0.65f + 0.35f * Mathf.Sin(u * 22f));
                float freq = Mathf.Lerp(260f, 520f, u) + Mathf.Sin(t * 38f) * 28f;
                phase += (2f * Mathf.PI * freq) / SampleRate;

                float saw = (2f * ((phase / (2f * Mathf.PI)) % 1f) - 1f) * 0.35f;
                float tone = Mathf.Sin(phase) * 0.55f + Mathf.Sin(phase * 2.02f) * 0.2f;
                data[i] = Mathf.Clamp((tone + saw) * env * 0.38f, -0.9f, 0.9f);
            }

            AudioClip clip = AudioClip.Create("SFX_DoorCreak", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildDoorSlamClip()
        {
            float duration = 0.24f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            uint seed = 48271u;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t * 18f);
                seed = seed * 1664525u + 1013904223u;
                float noise = ((seed & 0xFFFFu) / 32768f) - 1f;

                float thud = Mathf.Sin(2f * Mathf.PI * (78f * Mathf.Exp(-t * 8f)) * t) * 0.85f;
                float latch = noise * 0.45f * Mathf.Exp(-t * 45f);
                data[i] = Mathf.Clamp((thud + latch) * env * 0.85f, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("SFX_DoorSlam", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildHeartbeatClip()
        {
            float duration = 0.48f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float beat1 = Mathf.Exp(-Mathf.Pow((t - 0.07f) / 0.035f, 2f)) * Mathf.Sin(2f * Mathf.PI * 52f * t);
                float beat2 = Mathf.Exp(-Mathf.Pow((t - 0.23f) / 0.04f, 2f)) * Mathf.Sin(2f * Mathf.PI * 44f * t) * 0.72f;
                data[i] = Mathf.Clamp((beat1 + beat2) * 0.85f, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("SFX_Heartbeat", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildBreathClip()
        {
            float duration = 0.75f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            uint seed = 918273u;
            float lp = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / duration;
                float env = Mathf.Sin(Mathf.PI * u) * Mathf.Sin(Mathf.PI * u);

                seed = seed * 1664525u + 1013904223u;
                float noise = ((seed & 0xFFFFu) / 32768f) - 1f;
                // Gentle low-pass filter for airy breath texture
                lp += (noise - lp) * 0.08f;
                data[i] = Mathf.Clamp(lp * env * 1.4f, -0.8f, 0.8f);
            }

            AudioClip clip = AudioClip.Create("SFX_TenseBreath", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
