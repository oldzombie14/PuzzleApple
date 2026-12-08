using UnityEngine;

namespace PuzzleApple.V5
{
    // A world-lit door keeps its authored light until a connected lesson takes it over.
    public abstract class IlluminatedChargeDoor : MonoBehaviour
    {
        bool worldSuppliesLight;
        internal bool InSentenceRegion { get; set; }
        public bool LightHeld { get; private set; }
        public float DoorGlow { get; private set; }

        protected void BindDoorLight()
        {
            var source = GetComponent<DoorPowerSource>();
            DoorGlow = source.Brightness;
            LightHeld = worldSuppliesLight = DoorGlow > 0;
            source.Track(() => DoorGlow);
        }

        internal void ReceiveDoorLight(bool lit, bool lessonAcquired)
        {
            if (lit && lessonAcquired) worldSuppliesLight = false;
            LightHeld = worldSuppliesLight || lit;
        }

        protected void AdvanceGlow()
        {
            if (InSentenceRegion)
                DoorGlow = ChargeDoor.FadeGlow(DoorGlow, LightHeld, ObservationTime.DeltaTime);
        }
    }
}
