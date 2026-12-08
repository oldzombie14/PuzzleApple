using System.Collections.Generic;
using UnityEngine;

namespace PuzzleApple.V5
{
    public sealed class RailChargeRoom : BracketLamp
    {
        public const float Depth = 13, TrackDepth = 7;
        PassageJourney journey;
        float bracketPower;
        readonly HashSet<Collider> floors=new HashSet<Collider>();
        internal Material Surface => journey.roomMaterial;
        public bool IsFloor(Collider hit) => floors.Contains(hit);
        public Vector3 SafeLanding => journey.Root.TransformPoint(new Vector3(journey.PathWidth * .5f + 1.15f, .08f, journey.GarageStart + 3));

        internal void Bind(PassageJourney owner,ChapterOneLayout layout)
        {
            journey=owner;
            foreach(var floor in layout.garageFloors){
                floors.Add(floor);
                if (floor.TryGetComponent<DoorPowerSource>(out var power))
                    power.Track(() => owner.entry.sentenceRuntime
                        ? owner.entry.sentenceRuntime.FloorLightLevel(PassageJourney.LightSpace.RailRoom) : 0f);
            }
            BindLamp(owner,layout.garageLamp,PassageJourney.LightSpace.RailRoom,false);
            layout.garageLamp.GetComponent<DoorPowerSource>().Track(() => bracketPower);
        }

        void LateUpdate()
        {
            if (!journey || !journey.enabled) return;
            float available = Mathf.InverseLerp(.12f, 1f, Brightness);
            bracketPower = Mathf.MoveTowards(bracketPower, available, Time.deltaTime / (journey.lightFadeDuration + .55f));
        }
    }
}
