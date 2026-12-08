using UnityEngine;
using UnityEngine.Rendering;

namespace PuzzleApple.V5
{
    // The two openings share one view texture. Only the player's side needs a live view.
    internal sealed class GardenFrameView
    {
        internal const float FieldFar = 140;
        readonly Camera eye, preview;
        readonly Renderer galleryPane, fieldPane;
        readonly Transform galleryFrame;
        readonly BoxCollider fieldDoor;
        readonly Material material;
        Fog galleryFog;
        struct Fog
        {
            public bool enabled;
            public FogMode mode;
            public Color color;
            public float start, end, density;
            public static Fog Current => new Fog {
                enabled = RenderSettings.fog, mode = RenderSettings.fogMode, color = RenderSettings.fogColor,
                start = RenderSettings.fogStartDistance, end = RenderSettings.fogEndDistance, density = RenderSettings.fogDensity
            };
            public void Apply()
            {
                RenderSettings.fog = enabled;
                RenderSettings.fogMode = mode;
                RenderSettings.fogColor = color;
                RenderSettings.fogStartDistance = start;
                RenderSettings.fogEndDistance = end;
                RenderSettings.fogDensity = density;
            }
        }
        readonly Plane[] frustum = new Plane[6];
        RenderTexture texture;

        internal GardenFrameView(Camera eye, Transform gallery, BoxCollider door, Shader shader)
        {
            this.eye = eye;
            galleryFrame = gallery;
            fieldDoor = door;
            material = new Material(shader) { name = "Live garden doorway" };
            material.SetInt("_Cull", (int)CullMode.Front);
            var aperture = Vector3.Scale(door.size, door.transform.lossyScale);
            galleryPane = Pane(gallery, gallery.position, aperture);
            fieldPane = Pane(door.transform, door.bounds.center, aperture);
            var go = new GameObject("View through seed doorway", typeof(Camera));
            go.transform.SetParent(door.transform, false);
            preview = go.GetComponent<Camera>();
            preview.enabled = false;
            preview.useOcclusionCulling = false;
        }

        internal void RememberGalleryFog() => galleryFog = Fog.Current;

        Renderer Pane(Transform parent, Vector3 centre, Vector3 aperture)
        {
            var pane = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pane.name = "View through frame";
            var collider = pane.GetComponent<Collider>();
            collider.enabled = false;
            Object.Destroy(collider);
            pane.transform.position = centre;
            pane.transform.localScale = new Vector3(aperture.x, aperture.y, 1);
            pane.transform.SetParent(parent, true);
            var surface = pane.GetComponent<Renderer>();
            surface.sharedMaterial = material;
            surface.shadowCastingMode = ShadowCastingMode.Off;
            surface.receiveShadows = false;
            surface.enabled = false;
            return surface;
        }

        internal void Draw(bool outdoors)
        {
            var source = outdoors ? fieldPane : galleryPane;
            var target = outdoors ? galleryPane : fieldPane;
            target.enabled = false;
            var axis = galleryFrame.forward;
            var centre = outdoors ? fieldDoor.bounds.center : galleryFrame.position;
            var destination = outdoors ? galleryFrame.position : fieldDoor.bounds.center;
            var from = eye.transform.position - centre;
            float signedDistance = Vector3.Dot(from, axis);
            bool positive = signedDistance >= 0;
            var intoFrame = positive ? -axis : axis;
            // At a distance keep the back face on the actual frame. As the eye crosses,
            // extend it just far enough to survive near clipping without moving the viewpoint.
            var nearCorner = eye.ViewportToWorldPoint(new Vector3(1, 1, eye.nearClipPlane));
            float guardDepth = 1.1f * Vector3.Distance(nearCorner, eye.transform.position);
            float depth = Mathf.Max(.001f, guardDepth - Mathf.Abs(signedDistance));
            var scale = source.transform.localScale;
            scale.z = depth / source.transform.parent.lossyScale.z;
            source.transform.localScale = scale;
            source.transform.SetPositionAndRotation(centre + intoFrame * (depth * .5f),
                Quaternion.LookRotation(intoFrame, Vector3.up));
            GeometryUtility.CalculateFrustumPlanes(eye, frustum);
            source.enabled = (outdoors || positive) && GeometryUtility.TestPlanesAABB(frustum, source.bounds);
            if (!source.enabled) return;
            int width = Mathf.Max(1, eye.pixelWidth), height = Mathf.Max(1, eye.pixelHeight);
            if (!texture || texture.width != width || texture.height != height)
            {
                ReleaseTexture();
                texture = new RenderTexture(width, height, 24, RenderTextureFormat.DefaultHDR) {
                    name = "Chapter II frame view", wrapMode = TextureWrapMode.Clamp
                };
                preview.targetTexture = texture;
                material.SetTexture("_BaseMap", texture);
            }
            var turn = outdoors && positive ? Quaternion.AngleAxis(180, Vector3.up) : Quaternion.identity;
            preview.transform.SetPositionAndRotation(destination + turn * from, turn * eye.transform.rotation);
            preview.nearClipPlane = eye.nearClipPlane;
            preview.farClipPlane = outdoors ? 65 : FieldFar;
            preview.fieldOfView = eye.fieldOfView;
            preview.aspect = eye.aspect;
            preview.cullingMask = eye.cullingMask;
            preview.clearFlags = CameraClearFlags.SolidColor;
            preview.backgroundColor = Color.black;
            preview.ResetProjectionMatrix();
            var view = preview.worldToCameraMatrix;
            var normal = view.MultiplyVector(outdoors ? axis : -axis);
            var point = view.MultiplyPoint(destination);
            float distance = Vector3.Dot(normal, point);
            if (distance > preview.nearClipPlane)
                preview.projectionMatrix = preview.CalculateObliqueMatrix(new Vector4(normal.x, normal.y, normal.z, -distance));

            var previous = Fog.Current;
            try
            {
                if (outdoors) galleryFog.Apply();
                else RenderSettings.fog = false;
                preview.Render();
            }
            finally { previous.Apply(); }
        }

        void ReleaseTexture()
        {
            if (!texture) return;
            if (preview) preview.targetTexture = null;
            texture.Release();
            Object.Destroy(texture);
        }

        internal void Dispose()
        {
            ReleaseTexture();
            if (galleryPane) Object.Destroy(galleryPane.gameObject);
            if (fieldPane) Object.Destroy(fieldPane.gameObject);
            if (preview) Object.Destroy(preview.gameObject);
            if (material) Object.Destroy(material);
        }
    }
}
