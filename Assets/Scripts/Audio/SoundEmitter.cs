using System;
using UnityEngine;

namespace SilentWorld.Audio
{
    public enum SoundCategory
    {
        FootstepWalk,
        FootstepSprint,
        SonarPulse,
        CreakingFloor,
        DoorOpen,
        PianoKey,
        BreakerSwitch,
        PropNoise,
        MonsterVocal
    }

    public readonly struct SoundEvent
    {
        public readonly Vector3 Origin;
        public readonly float Radius;
        public readonly float Loudness;
        public readonly SoundCategory Category;
        public readonly GameObject Source;

        public SoundEvent(Vector3 origin, float radius, float loudness, SoundCategory category, GameObject source)
        {
            Origin = origin;
            Radius = radius;
            Loudness = loudness;
            Category = category;
            Source = source;
        }
    }

    /// <summary>
    /// Central noise event emitter for Silent World.
    /// Allows Sonar pulses, footsteps, creaking floorboards, breakers, piano keys, and doors
    /// to alert nearby AI listeners (e.g. The Stalker) within hearing radius.
    /// </summary>
    public class SoundEmitter : MonoBehaviour
    {
        public static event Action<SoundEvent> OnSoundEmitted;

        [Header("Default Emission Settings")]
        [SerializeField] private float defaultRadius = 15f;
        [SerializeField] private float defaultLoudness = 1.0f;
        [SerializeField] private SoundCategory defaultCategory = SoundCategory.PropNoise;

        public void EmitHere()
        {
            Emit(transform.position, defaultRadius, defaultLoudness, defaultCategory, gameObject);
        }

        public static void Emit(Vector3 origin, float radius, float loudness, SoundCategory category, GameObject source = null)
        {
            if (radius <= 0f || loudness <= 0f) return;
            OnSoundEmitted?.Invoke(new SoundEvent(origin, radius, loudness, category, source));
        }
    }
}
