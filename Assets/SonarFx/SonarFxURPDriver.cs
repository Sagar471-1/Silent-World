// Daredevil-inspired Persistent Acoustic Reconstruction & Concentric Sonar Pulse Driver.
using System.Collections;
using UnityEngine;

namespace SilentWorld.Sonar
{
    /// <summary>
    /// Drives both the continuous close-range passive edge vision (visible even while recharging)
    /// and the long-lasting [E] Sonar wave + lingering architectural edge echo.
    /// </summary>
    [DisallowMultipleComponent]
    public class SonarFxURPDriver : MonoBehaviour
    {
        public static bool IsEffectActive { get; private set; }

        [Header("Daredevil Edge & Sonar Colors")]
        [SerializeField] private Color baseColor = Color.black;
        [SerializeField] private Color waveColor = new Color(0.12f, 0.78f, 1.0f, 1.0f);
        [SerializeField] private Color passiveEdgeColor = new Color(0.08f, 0.42f, 0.78f, 1.0f);

        [Header("Wave Parameters")]
        [SerializeField] private float waveAmplitude = 2.4f;
        [SerializeField] private float waveExponent = 20.0f;
        [SerializeField] private float waveInterval = 11.0f;
        [SerializeField] private float waveSpeed = 11.0f;

        [Header("Extended Echo Hold (Visible Until Recharge)")]
        [SerializeField] private float activeWaveBurstDuration = 2.6f;
        [SerializeField] private float echoHoldDuration = 2.4f;
        [SerializeField] private float endFadeDuration = 2.2f;

        [Header("Passive Close-Range Edge Vision")]
        [Tooltip("Always shows faint object & wall edges within this radius even at 0% Sonar.")]
        [SerializeField] private float passiveEdgeRadius = 4.8f;
        [SerializeField] [Range(0f, 1f)] private float passiveEdgeStrength = 0.52f;

        private static readonly int BaseColorID = Shader.PropertyToID("_SonarBaseColor");
        private static readonly int WaveColorID = Shader.PropertyToID("_SonarWaveColor");
        private static readonly int PassiveColorID = Shader.PropertyToID("_SonarPassiveColor");
        private static readonly int WaveParamsID = Shader.PropertyToID("_SonarWaveParams");
        private static readonly int WaveVectorID = Shader.PropertyToID("_SonarWaveVector");
        private static readonly int PulseStateID = Shader.PropertyToID("_SonarPulseState");
        private static readonly int EchoStateID = Shader.PropertyToID("_SonarEchoState");
        private static readonly int PlayerPosID = Shader.PropertyToID("_SonarPlayerPos");

        private Coroutine pulseRoutine;
        private Vector3 pulseOrigin;
        private float currentRadius;
        private float maxRadius;
        private float pulseFadeAlpha;
        private float echoHoldAlpha;
        private float elapsed;
        private SonarEnergySystem energySystem;

        private void Awake()
        {
            energySystem = GetComponent<SonarEnergySystem>();
            IsEffectActive = true;
            PushGlobals(waveSpeed);
        }

        private void OnEnable()
        {
            IsEffectActive = true;
            PushGlobals(waveSpeed);
        }

        private void OnDisable()
        {
            IsEffectActive = false;
            pulseFadeAlpha = 0f;
            echoHoldAlpha = 0f;
            Shader.SetGlobalVector(PulseStateID, Vector4.zero);
            Shader.SetGlobalVector(EchoStateID, Vector4.zero);
        }

        private void Update()
        {
            IsEffectActive = true;
            PushGlobals(waveSpeed);
        }

        public void TriggerPulse(Vector3 origin, float radius, float speed)
        {
            if (pulseRoutine != null)
            {
                StopCoroutine(pulseRoutine);
            }

            pulseOrigin = origin;
            maxRadius = Mathf.Max(1f, radius);
            float effectiveSpeed = speed > 0f ? speed : waveSpeed;
            pulseRoutine = StartCoroutine(PulseLifecycleRoutine(effectiveSpeed));
        }

        private IEnumerator PulseLifecycleRoutine(float speed)
        {
            IsEffectActive = true;
            currentRadius = 0.1f;
            pulseFadeAlpha = 1.0f;
            echoHoldAlpha = 1.0f;
            elapsed = 0f;

            float safeSpeed = Mathf.Max(1f, speed);
            float burstDuration = Mathf.Max(activeWaveBurstDuration, maxRadius / safeSpeed);

            // 1. Expanding Sonar Wavefront sweeping out across rooms
            while (elapsed < burstDuration)
            {
                elapsed += Time.deltaTime;
                currentRadius = Mathf.Min(maxRadius, elapsed * safeSpeed);
                pulseFadeAlpha = 1.0f;
                echoHoldAlpha = 0.85f;
                PushGlobals(safeSpeed);
                yield return null;
            }

            // 2. Hold crisp Daredevil architectural edges lit across the scanned space while Sonar recharges
            float holdElapsed = 0f;
            float safeHold = Mathf.Max(0.1f, echoHoldDuration);
            while (holdElapsed < safeHold)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                holdElapsed += dt;
                pulseFadeAlpha = Mathf.Lerp(1.0f, 0.55f, holdElapsed / safeHold);
                echoHoldAlpha = Mathf.Lerp(0.85f, 0.72f, holdElapsed / safeHold);
                PushGlobals(safeSpeed);
                yield return null;
            }

            // 3. Smooth gradual fade back to close-range passive edges
            float fadeElapsed = 0f;
            float safeFade = Mathf.Max(0.1f, endFadeDuration);
            while (fadeElapsed < safeFade)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                fadeElapsed += dt;
                float t = fadeElapsed / safeFade;
                pulseFadeAlpha = Mathf.SmoothStep(0.55f, 0f, t);
                echoHoldAlpha = Mathf.SmoothStep(0.72f, 0f, t);
                PushGlobals(safeSpeed);
                yield return null;
            }

            pulseFadeAlpha = 0f;
            echoHoldAlpha = 0f;
            currentRadius = 0f;
            elapsed = 0f;
            PushGlobals(safeSpeed);
            pulseRoutine = null;
        }

        private void PushGlobals(float activeSpeed)
        {
            float rechargeRatio = energySystem != null ? energySystem.EnergyNormalized : 1f;
            // Slightly expand passive edge vision when recharging so player always sees nearby doorways & furniture
            float effectivePassiveStrength = Mathf.Lerp(passiveEdgeStrength + 0.12f, passiveEdgeStrength, rechargeRatio);

            Shader.SetGlobalColor(BaseColorID, baseColor);
            Shader.SetGlobalColor(WaveColorID, waveColor);
            Shader.SetGlobalColor(PassiveColorID, passiveEdgeColor);
            Shader.SetGlobalVector(WaveParamsID, new Vector4(waveAmplitude, waveExponent, waveInterval, activeSpeed));
            Shader.SetGlobalVector(WaveVectorID, new Vector4(pulseOrigin.x, pulseOrigin.y, pulseOrigin.z, 1f));
            Shader.SetGlobalVector(PulseStateID, new Vector4(currentRadius, maxRadius, pulseFadeAlpha, elapsed));
            Shader.SetGlobalVector(EchoStateID, new Vector4(echoHoldAlpha, rechargeRatio, passiveEdgeRadius, effectivePassiveStrength));
            Shader.SetGlobalVector(PlayerPosID, new Vector4(transform.position.x, transform.position.y + 1.2f, transform.position.z, Time.time));
        }
    }
}
