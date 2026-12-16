using System.Collections.Generic;
using UnityEngine;

namespace SilentWorld.Sonar
{
    using SilentWorld.Audio;

    /// <summary>
    /// Renders Daredevil-style dotted directional acoustic filaments from near the player's camera
    /// toward external world sound emitters (monsters, clocks, steam valves, piano, doors, traps),
    /// matching the sensory tracer lines in Reference Image 2.
    /// </summary>
    [DisallowMultipleComponent]
    public class AcousticTracerSystem : MonoBehaviour
    {
        [Header("Tracer Settings")]
        [SerializeField] private int maxSimultaneousRays = 6;
        [SerializeField] private float maxHearDistance = 24f;
        [SerializeField] private float tracerDuration = 2.1f;

        private class TracerSlot
        {
            public LineRenderer line;
            public Vector3 targetPos;
            public Color baseColor;
            public float elapsed;
            public float duration;
            public float seed;
            public bool active;
        }

        private readonly List<TracerSlot> pool = new List<TracerSlot>();
        private static Material sharedDottedMaterial;
        private static Texture2D sharedDottedTex;
        private Camera mainCam;

        private void Awake()
        {
            mainCam = GetComponentInChildren<Camera>();
            EnsureMaterial();
            InitializePool();
        }

        private void OnEnable()
        {
            SoundEmitter.OnSoundEmitted += HandleSoundEmitted;
        }

        private void OnDisable()
        {
            SoundEmitter.OnSoundEmitted -= HandleSoundEmitted;
        }

        private void EnsureMaterial()
        {
            if (sharedDottedTex == null)
            {
                sharedDottedTex = new Texture2D(16, 1, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Point,
                    name = "Tex_AcousticDots"
                };
                for (int x = 0; x < 16; x++)
                {
                    bool lit = x < 4;
                    sharedDottedTex.SetPixel(x, 0, lit ? Color.white : new Color(0f, 0f, 0f, 0f));
                }
                sharedDottedTex.Apply();
            }

            if (sharedDottedMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                             ?? Shader.Find("Universal Render Pipeline/Unlit")
                             ?? Shader.Find("Sprites/Default");
                sharedDottedMaterial = new Material(shader)
                {
                    name = "M_AcousticDottedRay"
                };
                if (sharedDottedMaterial.HasProperty("_BaseMap")) sharedDottedMaterial.SetTexture("_BaseMap", sharedDottedTex);
                if (sharedDottedMaterial.HasProperty("_MainTex")) sharedDottedMaterial.SetTexture("_MainTex", sharedDottedTex);
                if (sharedDottedMaterial.HasProperty("_Surface")) sharedDottedMaterial.SetFloat("_Surface", 1f);
                sharedDottedMaterial.renderQueue = 3200;
            }
        }

        private void InitializePool()
        {
            GameObject container = new GameObject("AcousticTracers_Pool");
            container.transform.SetParent(transform, false);

            for (int i = 0; i < maxSimultaneousRays; i++)
            {
                GameObject go = new GameObject($"AcousticRay_{i}");
                go.transform.SetParent(container.transform, false);

                LineRenderer lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.positionCount = 12;
                lr.startWidth = 0.032f;
                lr.endWidth = 0.016f;
                lr.textureMode = LineTextureMode.Tile;
                lr.material = sharedDottedMaterial;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.enabled = false;

                pool.Add(new TracerSlot
                {
                    line = lr,
                    active = false,
                    seed = i * 1.73f
                });
            }
        }

        private void HandleSoundEmitted(SoundEvent sound)
        {
            if (sound.Category == SoundCategory.SonarPulse) return;
            if (sound.Source == gameObject && sound.Category == SoundCategory.FootstepWalk) return;

            float dist = Vector3.Distance(transform.position, sound.Origin);
            if (dist > Mathf.Min(maxHearDistance, sound.Radius * 1.15f) || dist < 1.25f) return;

            Color rayColor;
            switch (sound.Category)
            {
                case SoundCategory.MonsterVocal:
                    rayColor = new Color(1.0f, 0.16f, 0.48f, 0.95f); // Violet-crimson threat sound filament
                    break;
                case SoundCategory.PianoKey:
                case SoundCategory.BreakerSwitch:
                    rayColor = new Color(0.25f, 1.0f, 0.48f, 0.9f);  // Luminous green riddle thread
                    break;
                case SoundCategory.PropNoise:
                    rayColor = new Color(0.62f, 0.35f, 1.0f, 0.85f); // Purple-violet acoustic filament (clock/valves)
                    break;
                default:
                    rayColor = new Color(0.22f, 0.82f, 1.0f, 0.80f); // Cyan echo filament
                    break;
            }

            SpawnRay(sound.Origin, rayColor, tracerDuration);
        }

        private void SpawnRay(Vector3 target, Color color, float duration)
        {
            TracerSlot chosen = null;
            float oldest = -1f;
            for (int i = 0; i < pool.Count; i++)
            {
                if (!pool[i].active)
                {
                    chosen = pool[i];
                    break;
                }
                if (pool[i].elapsed > oldest)
                {
                    oldest = pool[i].elapsed;
                    chosen = pool[i];
                }
            }

            if (chosen == null) return;
            chosen.targetPos = target + Vector3.up * 0.4f;
            chosen.baseColor = color;
            chosen.elapsed = 0f;
            chosen.duration = duration;
            chosen.active = true;
            chosen.line.enabled = true;
        }

        private void LateUpdate()
        {
            if (mainCam == null) mainCam = Camera.main;
            Vector3 originBase = mainCam != null
                ? mainCam.transform.position - mainCam.transform.up * 0.38f + mainCam.transform.forward * 0.25f
                : transform.position + Vector3.up * 0.9f;

            for (int i = 0; i < pool.Count; i++)
            {
                TracerSlot slot = pool[i];
                if (!slot.active) continue;

                slot.elapsed += Time.deltaTime;
                if (slot.elapsed >= slot.duration)
                {
                    slot.active = false;
                    slot.line.enabled = false;
                    continue;
                }

                float alpha = 1f - Mathf.SmoothStep(0.35f, 1f, slot.elapsed / slot.duration);
                Color startCol = new Color(slot.baseColor.r, slot.baseColor.g, slot.baseColor.b, slot.baseColor.a * alpha * 0.85f);
                Color endCol = new Color(slot.baseColor.r, slot.baseColor.g, slot.baseColor.b, slot.baseColor.a * alpha * 0.35f);
                slot.line.startColor = startCol;
                slot.line.endColor = endCol;

                int count = slot.line.positionCount;
                Vector3 dir = slot.targetPos - originBase;
                Vector3 side = Vector3.Cross(dir.normalized, Vector3.up);
                if (side.sqrMagnitude < 0.01f) side = Vector3.right;

                for (int p = 0; p < count; p++)
                {
                    float t = p / (float)(count - 1);
                    float wave = Mathf.Sin(t * Mathf.PI) * Mathf.Sin(Time.time * 7f + slot.seed + t * 5f) * 0.14f;
                    Vector3 pos = Vector3.Lerp(originBase, slot.targetPos, t) + side * wave;
                    slot.line.SetPosition(p, pos);
                }
            }
        }
    }
}
