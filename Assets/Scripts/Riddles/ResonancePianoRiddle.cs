using System.Collections.Generic;
using UnityEngine;

namespace SilentWorld.Riddles
{
    using SilentWorld.Audio;
    using SilentWorld.Interaction;

    /// <summary>
    /// Riddle 2: Resonance Piano (Music Room).
    /// 3 wall plaques emit distinct spatial hum pitches when hit by sonar or approached.
    /// Pressing the 3 piano keys with [F] in ascending pitch order (Low -> Mid -> High) unlocks East Crest
    /// while emitting a loud SoundEmitter alert to The Stalker.
    /// </summary>
    public class ResonancePianoRiddle : MonoBehaviour
    {
        [SerializeField] private PickupItem eastCrestReward;
        [SerializeField] private float keyNoiseRadius = 26f;

        private readonly List<int> pressedOrder = new List<int>();
        private bool solved = false;

        public void Configure(PickupItem reward)
        {
            eastCrestReward = reward;
            if (eastCrestReward != null) eastCrestReward.gameObject.SetActive(false);
        }

        public void PressKey(int pitchRank, float freqHz, Vector3 pos, PlayerInteractor interactor)
        {
            if (solved)
            {
                interactor?.ShowFeedback("The Resonance Piano is already unlocked.");
                return;
            }

            SoundEmitter.Emit(pos, keyNoiseRadius, 1.0f, SoundCategory.PianoKey, gameObject);

            int expectedRank = pressedOrder.Count + 1;
            if (pitchRank == expectedRank)
            {
                pressedOrder.Add(pitchRank);
                if (pressedOrder.Count >= 3)
                {
                    solved = true;
                    if (eastCrestReward != null) eastCrestReward.gameObject.SetActive(true);
                    AudioRiddleManager.Instance?.MarkResonancePianoSolved();
                    interactor?.ShowFeedback("Harmony complete! East Crest unlocked on the Piano!", 3.5f);
                }
                else
                {
                    interactor?.ShowFeedback($"Resonance Note {pressedOrder.Count}/3 matched!", 2.0f);
                }
            }
            else
            {
                pressedOrder.Clear();
                interactor?.ShowFeedback("Discordant note! Play ascending Low -> Mid -> High pitches!", 2.5f);
            }
        }
    }
}
