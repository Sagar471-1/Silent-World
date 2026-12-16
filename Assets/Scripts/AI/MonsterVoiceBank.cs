using UnityEngine;

namespace SilentWorld.AI
{
    public enum MonsterVoiceType
    {
        StalkerBeast,
        OrcBrute,
        GhostWraith,
        DemonShadow,
        BlueImpShadow
    }

    /// <summary>
    /// Synthesizes distinct horror voice profiles (ambient growls/wails, attack snarls, and close-range sonar scares)
    /// so every monster species sounds unmistakably different even without external audio clips.
    /// </summary>
    public static class MonsterVoiceBank
    {
        public static AudioClip CreateAmbientClip(MonsterVoiceType voice)
        {
            switch (voice)
            {
                case MonsterVoiceType.OrcBrute:
                    return BuildClip("Voice_OrcBrute_Ambient", 0.95f, (t, dur, i) =>
                    {
                        float env = Mathf.Sin(Mathf.PI * (t / dur));
                        float f = 68f - 18f * (t / dur) + Mathf.Sin(t * 24f) * 6f;
                        float rasp = PseudoNoise(i) * 0.22f;
                        float tone = Mathf.Sin(2f * Mathf.PI * f * t) + 0.55f * Mathf.Sin(2f * Mathf.PI * f * 1.49f * t);
                        return (tone * 0.45f + rasp) * env * 0.65f;
                    });

                case MonsterVoiceType.GhostWraith:
                    return BuildClip("Voice_GhostWraith_Wail", 1.55f, (t, dur, i) =>
                    {
                        float env = Mathf.Sin(Mathf.PI * (t / dur));
                        float vibrato = Mathf.Sin(2f * Mathf.PI * 5.2f * t) * 28f;
                        float glide = 440f - 130f * (t / dur) + vibrato;
                        float h1 = Mathf.Sin(2f * Mathf.PI * glide * t);
                        float h2 = Mathf.Sin(2f * Mathf.PI * (glide * 1.498f) * t) * 0.45f;
                        float breath = PseudoNoise(i) * 0.14f;
                        return ((h1 + h2) * 0.36f + breath) * env * 0.65f;
                    });

                case MonsterVoiceType.BlueImpShadow:
                    return BuildClip("Voice_BlueImp_Hiss", 1.15f, (t, dur, i) =>
                    {
                        float mod = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 7.5f * t);
                        float screech = Mathf.Sin(2f * Mathf.PI * (290f + 75f * Mathf.Sin(t * 14f)) * t) * 0.28f;
                        float hiss = PseudoNoise(i) * 0.32f * mod;
                        return (screech + hiss) * 0.55f;
                    });

                case MonsterVoiceType.DemonShadow:
                    return BuildClip("Voice_DemonShadow_Whisper", 1.40f, (t, dur, i) =>
                    {
                        float pulse = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 2.2f * t);
                        float sub = Mathf.Sin(2f * Mathf.PI * 92f * t) * 0.30f;
                        float whisper = PseudoNoise(i) * 0.22f * pulse;
                        return (sub + whisper) * 0.5f;
                    });

                default: // StalkerBeast
                    return BuildClip("Voice_StalkerBeast_Growl", 0.80f, (t, dur, i) =>
                    {
                        float env = Mathf.Sin(Mathf.PI * (t / dur));
                        float sub = Mathf.Sin(2f * Mathf.PI * 50f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 77f * t);
                        float snarl = PseudoNoise(i) * 0.12f * Mathf.Abs(Mathf.Sin(t * 35f));
                        return (sub * 0.45f + snarl) * env * 0.6f;
                    });
            }
        }

        public static AudioClip CreateAttackClip(MonsterVoiceType voice)
        {
            switch (voice)
            {
                case MonsterVoiceType.GhostWraith:
                    return CreateScareClip(voice);

                case MonsterVoiceType.OrcBrute:
                    return BuildClip("Voice_OrcBrute_Attack", 0.55f, (t, dur, i) =>
                    {
                        float env = Mathf.Exp(-3.5f * t);
                        float pitch = 135f - 65f * (t / dur);
                        float s = Mathf.Sin(2f * Mathf.PI * pitch * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * pitch * 1.6f * t);
                        return (s * 0.55f + PseudoNoise(i) * 0.28f) * env * 0.85f;
                    });

                case MonsterVoiceType.BlueImpShadow:
                    return BuildClip("Voice_BlueImp_Attack", 0.45f, (t, dur, i) =>
                    {
                        float env = Mathf.Exp(-4.2f * t);
                        float pitch = 520f - 210f * (t / dur);
                        return (Mathf.Sin(2f * Mathf.PI * pitch * t) * 0.5f + PseudoNoise(i) * 0.35f) * env * 0.8f;
                    });

                default:
                    return BuildClip($"Voice_{voice}_Attack", 0.50f, (t, dur, i) =>
                    {
                        float env = Mathf.Exp(-3.8f * t);
                        float pitch = 180f - 95f * (t / dur);
                        return (Mathf.Sin(2f * Mathf.PI * pitch * t) * 0.55f + PseudoNoise(i) * 0.30f) * env * 0.8f;
                    });
            }
        }

        public static AudioClip CreateScareClip(MonsterVoiceType voice)
        {
            if (voice == MonsterVoiceType.GhostWraith)
            {
                return BuildClip("Voice_GhostWraith_ScareShriek", 0.90f, (t, dur, i) =>
                {
                    float env = (t < 0.04f ? t / 0.04f : Mathf.Exp(-2.6f * (t - 0.04f)));
                    float wobble = Mathf.Sin(2f * Mathf.PI * 19f * t) * 85f;
                    float f1 = 760f - 280f * (t / dur) + wobble;
                    float f2 = f1 * 1.414f; // tritone dissonance for horror chill
                    float wail = Mathf.Sin(2f * Mathf.PI * f1 * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * f2 * t) * 0.38f;
                    float breath = PseudoNoise(i) * 0.22f;
                    return Mathf.Clamp((wail + breath) * env * 0.85f, -0.95f, 0.95f);
                });
            }

            return CreateAttackClip(voice);
        }

        private static AudioClip BuildClip(string clipName, float duration, System.Func<float, float, int, float> sampleFn)
        {
            const int sr = 22050;
            int count = Mathf.Max(64, Mathf.FloorToInt(sr * duration));
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sr;
                data[i] = Mathf.Clamp(sampleFn(t, duration, i), -0.95f, 0.95f);
            }
            AudioClip clip = AudioClip.Create(clipName, count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float PseudoNoise(int i)
        {
            float seed = Mathf.Sin(i * 78.233f) * 43758.5453f;
            return (seed - Mathf.Floor(seed)) * 2f - 1f;
        }
    }
}
