using System;
using UnityEngine;

namespace SilentWorld.Riddles
{
    /// <summary>
    /// Tracks progression across all 4 audio & sonar riddles in Silent World
    /// and updates the 3-Lock Main Front Door state.
    /// </summary>
    [DisallowMultipleComponent]
    public class AudioRiddleManager : MonoBehaviour
    {
        public static AudioRiddleManager Instance { get; private set; }

        [Header("Riddle Completion State")]
        [SerializeField] private bool clockSafeSolved = false;
        [SerializeField] private bool resonancePianoSolved = false;
        [SerializeField] private bool breakerSequenceSolved = false;
        [SerializeField] private bool steamValvesSolved = false;

        public event Action OnAnyRiddleProgressChanged;

        public bool ClockSafeSolved => clockSafeSolved;
        public bool ResonancePianoSolved => resonancePianoSolved;
        public bool BreakerSequenceSolved => breakerSequenceSolved;
        public bool SteamValvesSolved => steamValvesSolved;

        public int SolvedCrestCount =>
            (clockSafeSolved ? 1 : 0) +
            (resonancePianoSolved ? 1 : 0) +
            (steamValvesSolved ? 1 : 0);

        private void Awake()
        {
            Instance = this;
        }

        public void MarkClockSafeSolved()
        {
            clockSafeSolved = true;
            OnAnyRiddleProgressChanged?.Invoke();
        }

        public void MarkResonancePianoSolved()
        {
            resonancePianoSolved = true;
            OnAnyRiddleProgressChanged?.Invoke();
        }

        public void MarkBreakerSequenceSolved()
        {
            breakerSequenceSolved = true;
            OnAnyRiddleProgressChanged?.Invoke();
        }

        public void MarkSteamValvesSolved()
        {
            steamValvesSolved = true;
            OnAnyRiddleProgressChanged?.Invoke();
        }
    }
}
