using UnityEngine;
using UnityEngine.UI;

namespace PuzzleApple.V5
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class EquilateralTriangle : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            float side = Mathf.Min(rect.width, rect.height * 2 / Mathf.Sqrt(3));
            float halfHeight = side * Mathf.Sqrt(3) / 4;
            var center = rect.center;
            mesh.AddVert(center + new Vector2(-side*.5f, halfHeight), color, Vector2.zero);
            mesh.AddVert(center + new Vector2(side*.5f, halfHeight), color, Vector2.zero);
            mesh.AddVert(center + new Vector2(0, -halfHeight), color, Vector2.zero);
            mesh.AddTriangle(0, 1, 2);
        }
    }
}
