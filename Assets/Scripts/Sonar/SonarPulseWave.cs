using System.Collections;
using UnityEngine;

namespace SilentWorld.Sonar
{
    [RequireComponent(typeof(LineRenderer))]
    public class SonarPulseWave : MonoBehaviour
    {
        [Header("Circle Geometry")]
        [SerializeField] private int segments = 64;
        [SerializeField] private float initialWidth = 0.35f;
        [SerializeField] private float endWidth = 0.15f;

        [Header("Visual Colors")]
        [ColorUsage(true, true)]
        [SerializeField] private Color waveColor = new Color(0f, 0.9f, 1f, 1f);

        private LineRenderer lineRenderer;
        private Coroutine activeExpandRoutine;

        private void Awake()
        {
            lineRenderer = GetComponent<LineRenderer>();
            ConfigureLineRenderer();
        }

        private void ConfigureLineRenderer()
        {
            lineRenderer.useWorldSpace = true;
            lineRenderer.loop = true;
            lineRenderer.positionCount = segments;
            lineRenderer.startWidth = initialWidth;
            lineRenderer.endWidth = initialWidth;
            lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lineRenderer.receiveShadows = false;

            if (lineRenderer.sharedMaterial == null)
            {
                Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
                if (unlitShader == null) unlitShader = Shader.Find("Sprites/Default");
                if (unlitShader != null)
                {
                    Material mat = new Material(unlitShader)
                    {
                        name = "M_SonarWave_Instance"
                    };
                    mat.SetFloat("_Surface", 1.0f); // Transparent in URP
                    mat.SetFloat("_Blend", 0.0f);   // Alpha
                    mat.SetColor("_BaseColor", waveColor);
                    lineRenderer.material = mat;
                }
            }

            lineRenderer.enabled = false;
        }

        /// <summary>
        /// Fires an expanding wave animation from origin to maxRadius at pulseSpeed.
        /// </summary>
        public void Emit(Vector3 origin, float maxRadius, float pulseSpeed)
        {
            if (activeExpandRoutine != null)
            {
                StopCoroutine(activeExpandRoutine);
            }

            activeExpandRoutine = StartCoroutine(ExpandRoutine(origin, maxRadius, pulseSpeed));
        }

        private IEnumerator ExpandRoutine(Vector3 origin, float maxRadius, float pulseSpeed)
        {
            lineRenderer.enabled = true;
            float currentRadius = 0.1f;
            float duration = maxRadius / Mathf.Max(1f, pulseSpeed);
            float elapsed = 0f;

            Vector3[] positions = new Vector3[segments];
            float angleStep = (2f * Mathf.PI) / segments;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float progress = elapsed / duration;
                currentRadius = Mathf.Lerp(0.1f, maxRadius, progress);

                // Update vertices in world space
                for (int i = 0; i < segments; i++)
                {
                    float angle = i * angleStep;
                    float x = Mathf.Cos(angle) * currentRadius;
                    float z = Mathf.Sin(angle) * currentRadius;
                    positions[i] = new Vector3(origin.x + x, origin.y, origin.z + z);
                }
                lineRenderer.SetPositions(positions);

                // Adjust line width and alpha fade over distance
                float currentWidth = Mathf.Lerp(initialWidth, endWidth, progress);
                lineRenderer.startWidth = currentWidth;
                lineRenderer.endWidth = currentWidth;

                float alpha = Mathf.SmoothStep(1f, 0f, progress);
                Color currentColor = new Color(waveColor.r, waveColor.g, waveColor.b, waveColor.a * alpha);
                lineRenderer.startColor = currentColor;
                lineRenderer.endColor = currentColor;

                yield return null;
            }

            lineRenderer.enabled = false;
            activeExpandRoutine = null;
        }
    }
}
