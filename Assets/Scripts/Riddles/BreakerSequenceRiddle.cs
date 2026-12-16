using System.Collections.Generic;
using UnityEngine;

namespace SilentWorld.Riddles
{
    using SilentWorld.Audio;
    using SilentWorld.Interaction;

    /// <summary>
    /// Riddle 3: 3-Breaker Sequence (Living Room A -> Dining B -> Kitchen C).
    /// Flipping Breakers A -> B -> C in order powers the Basement Gate.
    /// Every flip emits a loud metallic clunk via SoundEmitter to alert The Stalker.
    /// </summary>
    public class BreakerSequenceRiddle : MonoBehaviour
    {
        [SerializeField] private DoorController basementGateDoor;
        [SerializeField] private float breakerNoiseRadius = 25f;

        private readonly List<int> flippedOrder = new List<int>();
        private bool solved = false;

        public void Configure(DoorController basementDoor)
        {
            basementGateDoor = basementDoor;
        }

        public void FlipBreaker(int breakerIndex, string breakerLabel, Vector3 pos, PlayerInteractor interactor)
        {
            SoundEmitter.Emit(pos, breakerNoiseRadius, 1.0f, SoundCategory.BreakerSwitch, gameObject);

            if (solved)
            {
                interactor?.ShowFeedback("Basement Gate is already powered.");
                return;
            }

            int expected = flippedOrder.Count + 1;
            if (breakerIndex == expected)
            {
                flippedOrder.Add(breakerIndex);
                if (flippedOrder.Count >= 3)
                {
                    solved = true;
                    basementGateDoor?.UnlockAndOpen();
                    AudioRiddleManager.Instance?.MarkBreakerSequenceSolved();
                    interactor?.ShowFeedback("Power restored! The Kitchen Basement Gate is now unlocked!", 3.5f);
                }
                else
                {
                    interactor?.ShowFeedback($"Breaker {breakerLabel} engaged ({flippedOrder.Count}/3)!", 2.5f);
                }
            }
            else
            {
                flippedOrder.Clear();
                interactor?.ShowFeedback("Circuit tripped! Flip in sequence: Living (A) -> Dining (B) -> Kitchen (C)!", 3.0f);
            }
        }
    }
}
