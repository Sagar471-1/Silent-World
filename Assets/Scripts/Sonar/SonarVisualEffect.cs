using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SilentWorld.Sonar
{
    [DisallowMultipleComponent]
    public class SonarVisualEffect : MonoBehaviour
    {
        private static Material sharedHologramMaterial;
        private static Material sharedMonsterDotMaterial;
        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
        private static readonly int FadeProgressProp = Shader.PropertyToID("_FadeProgress");

        [Header("Material Reference")]
        [SerializeField] private Material hologramMaterial;
        private bool isMonsterTarget = false;

        private class OverlayInstance
        {
            public GameObject gameObject;
            public Renderer renderer;
            public Transform transform;
        }

        private readonly List<OverlayInstance> overlays = new List<OverlayInstance>();
        private MaterialPropertyBlock propertyBlock;
        private Coroutine activeFadeRoutine;
        private bool isInitialized = false;

        private void Awake()
        {
            EnsureMaterial();
            InitializeOverlays();
        }

        private void EnsureMaterial()
        {
            SonarTarget target = GetComponent<SonarTarget>();
            isMonsterTarget = target != null && target.Category == SonarCategory.Monster;

            if (isMonsterTarget)
            {
                if (sharedMonsterDotMaterial == null)
                {
                    Shader dotShader = Shader.Find("SilentWorld/MonsterSenseDotMatrix")
                                    ?? Shader.Find("SilentWorld/SonarHologram")
                                    ?? Shader.Find("Universal Render Pipeline/Unlit");
                    if (dotShader != null)
                    {
                        sharedMonsterDotMaterial = new Material(dotShader)
                        {
                            name = "M_MonsterSenseDotMatrix_Shared"
                        };
                    }
                }
                hologramMaterial = sharedMonsterDotMaterial;
                return;
            }

            if (hologramMaterial != null) return;

            if (sharedHologramMaterial == null)
            {
                Shader shader = Shader.Find("SilentWorld/SonarHologram");
                if (shader == null)
                {
                    shader = Shader.Find("Universal Render Pipeline/Unlit");
                }

                if (shader != null)
                {
                    sharedHologramMaterial = new Material(shader)
                    {
                        name = "M_SonarHologram_Shared"
                    };
                }
            }

            hologramMaterial = sharedHologramMaterial;
        }

        private void InitializeOverlays()
        {
            if (isInitialized) return;
            isInitialized = true;
            EnsureMaterial();

            if (propertyBlock == null)
            {
                propertyBlock = new MaterialPropertyBlock();
            }

            // Find all MeshFilters on this object and its children (excluding existing overlays)
            MeshFilter[] meshFilters = GetComponentsInChildren<MeshFilter>(true);

            foreach (var mf in meshFilters)
            {
                if (mf == null || mf.sharedMesh == null) continue;
                if (mf.gameObject.name.EndsWith("_SonarHologramOverlay")) continue;

                // Create a lightweight overlay object attached to the target mesh's transform
                GameObject overlayGo = new GameObject(mf.gameObject.name + "_SonarHologramOverlay");
                overlayGo.transform.SetParent(mf.transform, false);
                overlayGo.transform.localPosition = Vector3.zero;
                overlayGo.transform.localRotation = Quaternion.identity;
                overlayGo.transform.localScale = Vector3.one * 1.002f; // Slight expansion to eliminate Z-fighting

                MeshFilter overlayMf = overlayGo.AddComponent<MeshFilter>();
                overlayMf.sharedMesh = mf.sharedMesh;

                MeshRenderer overlayMr = overlayGo.AddComponent<MeshRenderer>();
                overlayMr.sharedMaterial = hologramMaterial;
                overlayMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                overlayMr.receiveShadows = false;
                overlayMr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                overlayMr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                overlayMr.enabled = false; // Disabled by default, 0 draw calls

                overlays.Add(new OverlayInstance
                {
                    gameObject = overlayGo,
                    renderer = overlayMr,
                    transform = overlayGo.transform
                });
            }

            // Also support rigged/animated enemies that use SkinnedMeshRenderer
            SkinnedMeshRenderer[] skinnedRenderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var smr in skinnedRenderers)
            {
                if (smr == null || smr.sharedMesh == null) continue;
                if (smr.gameObject.name.EndsWith("_SonarHologramOverlay")) continue;

                GameObject overlayGo = new GameObject(smr.gameObject.name + "_SonarHologramOverlay");
                overlayGo.transform.SetParent(smr.transform, false);
                overlayGo.transform.localPosition = Vector3.zero;
                overlayGo.transform.localRotation = Quaternion.identity;
                overlayGo.transform.localScale = Vector3.one;

                SkinnedMeshRenderer overlaySmr = overlayGo.AddComponent<SkinnedMeshRenderer>();
                overlaySmr.sharedMesh = smr.sharedMesh;
                overlaySmr.bones = smr.bones;
                overlaySmr.rootBone = smr.rootBone;
                overlaySmr.localBounds = smr.localBounds;
                overlaySmr.updateWhenOffscreen = true;
                overlaySmr.sharedMaterial = hologramMaterial;
                overlaySmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                overlaySmr.receiveShadows = false;
                overlaySmr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                overlaySmr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                overlaySmr.enabled = false;

                overlays.Add(new OverlayInstance
                {
                    gameObject = overlayGo,
                    renderer = overlaySmr,
                    transform = overlayGo.transform
                });
            }
        }

        /// <summary>
        /// Triggers holographic reveal, keeps outlines illuminated for holdDuration, then smoothly fades out.
        /// </summary>
        public void TriggerReveal(Color color, float holdDuration, float fadeDuration = 2.5f)
        {
            if (!isInitialized)
            {
                InitializeOverlays();
            }

            if (overlays.Count == 0) return;

            if (activeFadeRoutine != null)
            {
                StopCoroutine(activeFadeRoutine);
            }

            activeFadeRoutine = StartCoroutine(RevealRoutine(color, holdDuration, fadeDuration));
        }

        private IEnumerator RevealRoutine(Color color, float holdDuration, float fadeDuration)
        {
            // Enable overlays and set full illumination
            SetOverlaysActive(true);
            SetHologramProperties(color, 1.0f);

            // 1. Maintain full visibility for the hold duration (default 12 seconds)
            float holdElapsed = 0f;
            float safeHold = Mathf.Max(0f, holdDuration);

            while (holdElapsed < safeHold)
            {
                holdElapsed += Time.deltaTime;
                yield return null;
            }

            // 2. Smoothly fade out over fadeDuration
            float fadeElapsed = 0f;
            float safeFade = Mathf.Max(0.1f, fadeDuration);

            while (fadeElapsed < safeFade)
            {
                fadeElapsed += Time.deltaTime;
                float progress = 1.0f - (fadeElapsed / safeFade);
                float smoothFade = Mathf.SmoothStep(0f, 1f, progress);
                SetHologramProperties(color, smoothFade);

                yield return null;
            }

            // Deactivate overlays when completely faded out (0 GPU draw calls)
            SetHologramProperties(color, 0f);
            SetOverlaysActive(false);
            activeFadeRoutine = null;
        }

        private void SetHologramProperties(Color color, float fade)
        {
            if (propertyBlock == null) propertyBlock = new MaterialPropertyBlock();

            propertyBlock.SetColor(BaseColorProp, color);
            propertyBlock.SetFloat(FadeProgressProp, fade);

            for (int i = 0; i < overlays.Count; i++)
            {
                if (overlays[i]?.renderer != null)
                {
                    overlays[i].renderer.SetPropertyBlock(propertyBlock);
                }
            }
        }

        private void SetOverlaysActive(bool state)
        {
            for (int i = 0; i < overlays.Count; i++)
            {
                if (overlays[i]?.renderer != null)
                {
                    overlays[i].renderer.enabled = state;
                }
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < overlays.Count; i++)
            {
                if (overlays[i]?.gameObject != null)
                {
                    Destroy(overlays[i].gameObject);
                }
            }
            overlays.Clear();
        }
    }
}
