using UnityEngine;

namespace SilentWorld.Core
{
    /// <summary>
    /// Lightweight static run-session stats holder shared between gameplay (main.unity)
    /// and the dedicated VictoryScreen / GameOverScreen scenes without leaking DontDestroyOnLoad objects.
    /// </summary>
    public static class GameSessionStats
    {
        public static float TimeSurvivedSeconds { get; private set; }
        public static int SonarPulsesUsed { get; private set; }
        public static int CrestsCollected { get; private set; }
        public static bool HasBedroomKey { get; private set; }
        public static string DeathReason { get; private set; } = "You perished in the darkness.";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainReload()
        {
            ResetForNewRun();
        }

        public static void ResetForNewRun()
        {
            TimeSurvivedSeconds = 0f;
            SonarPulsesUsed = 0;
            CrestsCollected = 0;
            HasBedroomKey = false;
            DeathReason = "You perished in the darkness.";
        }

        public static void AddSurvivalTime(float deltaSeconds)
        {
            if (deltaSeconds > 0f)
            {
                TimeSurvivedSeconds += deltaSeconds;
            }
        }

        public static void RecordSonarPulse()
        {
            SonarPulsesUsed++;
        }

        public static void RecordProgress(int crestsCollected, bool hasBedroomKey)
        {
            CrestsCollected = Mathf.Clamp(crestsCollected, 0, 3);
            HasBedroomKey = hasBedroomKey;
        }

        public static void SetDeathReason(string reason)
        {
            if (!string.IsNullOrWhiteSpace(reason))
            {
                DeathReason = reason;
            }
        }

        public static string FormatTimeSurvived()
        {
            int totalSeconds = Mathf.Max(0, Mathf.FloorToInt(TimeSurvivedSeconds));
            int minutes = totalSeconds / 60;
            int seconds = totalSeconds % 60;
            return $"{minutes:00}:{seconds:00}";
        }
    }
}
