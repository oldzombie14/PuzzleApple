using UnityEngine;

namespace PuzzleApple.V5
{
    public sealed class HandledDoor : MonoBehaviour
    {
        const float LeafDepth = .06f;
        const float PinRadius = .06f;
        const float DoorClearance = .04f;
        const float PinOffsetFromCut = .03f;
        const float Fit = .002f;
        const float InkWidth = 1.2f;

        public Transform Pivot { get; private set; }
        public Transform Leaf { get; private set; }
        public Renderer Pin { get; private set; }

        public static HandledDoor Build(Transform parent, Vector3 openingBase, float width, float height,
            float wallDepth, Material finish)
        {
            var door = new GameObject("Handled door").AddComponent<HandledDoor>();
            door.transform.SetParent(parent, false);
            // The pin centre lies in the opening. Only its wall-side arc is buried in the jamb.
            float axisFromCentre = PinOffsetFromCut - width * .5f;
            door.transform.localPosition = openingBase + Vector3.right * axisFromCentre;
            door.Pivot = new GameObject("Door hinge").transform;
            door.Pivot.SetParent(door.transform, false);

            Vector3 midHeight = Vector3.up * (height * .5f);
            // Seat the two corners of the leaf's hinge edge just inside the pin.
            float halfDepth = LeafDepth * .5f;
            float leafStart = Mathf.Sqrt(PinRadius * PinRadius - halfDepth * halfDepth) - Fit;
            float leafWidth = width - PinOffsetFromCut - DoorClearance - leafStart;
            Vector3 openingCentre = Vector3.left * axisFromCentre;
            Vector3 sample = door.transform.TransformPoint(openingCentre + midHeight + Vector3.forward * wallDepth);
            var paint = new MaterialPropertyBlock();
            paint.SetVector("_NicheFillAnchor", new Vector4(sample.x, sample.y, sample.z, 1));
            paint.SetFloat("_EdgeWidth", InkWidth);
            paint.SetFloat("_DoorLining", 1);
            foreach (int side in new[] {-1, 1})
                door.LineOpening(openingCentre + midHeight + Vector3.right * (side * (width - Fit) * .5f),
                    new Vector2(wallDepth, height), Quaternion.Euler(0, side * 90, 0), finish, paint);
            door.LineOpening(openingCentre + Vector3.up * (height - Fit * .5f), new Vector2(width, wallDepth),
                Quaternion.Euler(-90, 0, 0), finish, paint);
            paint.SetFloat("_DoorLining", 0);

            paint.SetFloat("_IsDoorLeaf", 1);
            paint.SetFloat("_TwoSidedDoor", 1);
            var leaf = Part(PrimitiveType.Cube, "White hinged door", door.Pivot,
                midHeight + Vector3.right * (leafStart + leafWidth * .5f),
                new Vector3(leafWidth, height - 2 * DoorClearance, LeafDepth), finish, paint);
            door.Leaf = leaf.transform;

            Vector3 jambNormal = door.transform.right;
            var seat = new Vector4(jambNormal.x, jambNormal.y, jambNormal.z, PinOffsetFromCut);
            paint.SetVector("_HingeWallCut", seat);
            door.Pin = Part(PrimitiveType.Cylinder, "Fixed hinge pin", door.transform, midHeight,
                new Vector3(2 * PinRadius, height * .39f, 2 * PinRadius), finish, paint);

            leaf.GetPropertyBlock(paint);
            paint.SetFloat("_RoundOutline", 1);
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 position = door.Leaf.localPosition + new Vector3(
                    leafWidth * .5f - .32f, -height * .07f, side * (LeafDepth * .5f + .10f));
                var knob = Part(PrimitiveType.Sphere, side < 0 ? "Round handle" : "Room-side round handle",
                    door.Pivot, position, Vector3.one * .26f, finish, paint);
                if (side > 0) knob.transform.localRotation = Quaternion.Euler(0, 180, 0);
            }
            return door;
        }

        void LineOpening(Vector3 position, Vector2 size, Quaternion rotation, Material finish, MaterialPropertyBlock paint)
        {
            // Only the inward face is visible. A box would put its end caps coplanar with the wall.
            var lining = Part(PrimitiveType.Quad, "Door lining", transform, position,
                new Vector3(size.x, size.y, 1), finish, paint);
            lining.transform.localRotation = rotation;
            lining.GetComponent<Collider>().enabled = false;
            lining.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static Renderer Part(PrimitiveType shape, string name, Transform parent, Vector3 position,
            Vector3 scale, Material material, MaterialPropertyBlock paint)
        {
            var part = GameObject.CreatePrimitive(shape);
            part.name = name;
            part.layer = 29;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            var surface = part.GetComponent<Renderer>();
            surface.sharedMaterial = material;
            surface.SetPropertyBlock(paint);
            return surface;
        }
    }
}
