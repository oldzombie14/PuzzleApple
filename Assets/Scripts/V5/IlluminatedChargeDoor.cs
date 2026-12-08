using UnityEngine;

namespace PuzzleApple.V5
{
    // ChapterOne doors start world-lit. Only a connected door can transfer or change that supply.
    public abstract class IlluminatedChargeDoor : MonoBehaviour
    {
        bool sentenceOwnsLight;
        internal bool InSentenceRegion { get; set; }
        public bool LightHeld { get; private set; } = true;
        public float DoorGlow { get; private set; } = 1;

        internal void ReceiveDoorLight(bool lit)
        {
            sentenceOwnsLight |= lit;
            LightHeld = !sentenceOwnsLight || lit;
        }

        protected void AdvanceGlow()
        {
            if (InSentenceRegion)
                DoorGlow = ChargeDoor.FadeGlow(DoorGlow, LightHeld, ObservationTime.DeltaTime);
        }
    }
}
