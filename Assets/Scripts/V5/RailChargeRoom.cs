using System.Collections.Generic;
using UnityEngine;

namespace PuzzleApple.V5
{
    public sealed class RailChargeRoom : BracketLamp
    {
        public const float Depth = 13, TrackDepth = 7;
        PassageJourney journey;
        readonly HashSet<Collider> floors=new HashSet<Collider>();
        internal Material Surface => journey.roomMaterial;
        public bool IsFloor(Collider hit) => floors.Contains(hit);
        public Vector3 SafeLanding => journey.Root.TransformPoint(new Vector3(journey.PathWidth * .5f + 1.15f, .08f, journey.GarageStart + 3));

        internal void Bind(PassageJourney owner,ChapterOneLayout layout)
        {
            journey=owner;
            foreach(var floor in layout.garageFloors)floors.Add(floor);
            BindLamp(owner,layout.garageLamp,PassageJourney.LightSpace.RailRoom,false);
        }
    }
}
