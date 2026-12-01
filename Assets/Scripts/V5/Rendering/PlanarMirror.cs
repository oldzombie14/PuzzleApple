using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PuzzleApple.V5.Dependencies
{
    [DefaultExecutionOrder(1000), RequireComponent(typeof(Renderer))]
    public sealed class PlanarMirror : MonoBehaviour
    {
        [SerializeField] Camera sourceCamera;
        public Camera SourceCamera { get => sourceCamera; set => sourceCamera = value; }
        [SerializeField, Range(256, 2048)] int resolution = 1024;
        [SerializeField, Range(1, 3)] int maxReflectionDepth = 2;
        [SerializeField] Vector3 localSurfacePoint = new Vector3(0, 0, .5f);
        [SerializeField] Vector3 localSurfaceNormal = Vector3.forward;
        static readonly List<PlanarMirror> active = new List<PlanarMirror>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetMirrors() => active.Clear();

        Renderer surface;
        MaterialPropertyBlock binding;
        bool focusOnGlass;
        readonly List<Pass> passes = new List<Pass>();
        readonly Plane[] frustum = new Plane[6];
        sealed class Pass
        {
            public Camera camera;
            public RenderTexture texture;
            public Rect viewport;
            public readonly List<SavedSurface> saved = new List<SavedSurface>();
            public readonly UniversalRenderPipeline.SingleCameraRequest request = new UniversalRenderPipeline.SingleCameraRequest();
        }
        struct SavedSurface
        {
            public Renderer renderer;
            public MaterialPropertyBlock properties;
        }
        public void SetSurface(Camera camera,Vector3 point,Vector3 normal)
        {
            sourceCamera=camera;
            localSurfacePoint=point;
            localSurfaceNormal=normal;
            focusOnGlass=true;
        }
        void OnEnable()
        {
            surface = GetComponent<Renderer>();
            if (!sourceCamera) sourceCamera = Camera.main;
            if (binding == null) binding = new MaterialPropertyBlock();
            active.Add(this);
        }
        void LateUpdate()
        {
            if (sourceCamera && sourceCamera.isActiveAndEnabled) RenderForCamera(sourceCamera);
        }
        public void RenderForCamera(Camera camera)
        {
            if (!camera || !isActiveAndEnabled) return;
            var texture = RenderView(camera, camera.projectionMatrix, 0, Mathf.Clamp(maxReflectionDepth, 1, 3));
            if (texture!=null) Bind(texture);
        }
        bool VisibleFrom(Camera camera)
        {
            if (!surface) surface = GetComponent<Renderer>();
            if (!surface.enabled || !surface.gameObject.activeInHierarchy) return false;
            var point = transform.TransformPoint(localSurfacePoint);
            var normal = transform.TransformDirection(localSurfaceNormal).normalized;
            if (Vector3.Dot(normal, camera.transform.position - point) <= .01f) return false;
            GeometryUtility.CalculateFrustumPlanes(camera, frustum);
            return GeometryUtility.TestPlanesAABB(frustum, surface.bounds);
        }
        Pass RenderView(Camera source, Matrix4x4 baseProjection, int depth, int limit)
        {
            if (!VisibleFrom(source)) return null;
            var viewport=focusOnGlass?GlassViewport(source):new Rect(0,0,1,1);
            if(viewport.width<=0 || viewport.height<=0)return null;
            var pass = EnsurePass(source, depth,viewport);
            if(focusOnGlass){
                // Fit the allocated crop to the source pixel grid. With an odd sample density,
                // the centre of a display pixel lands on the centre of a reflection texel.
                int density=depth==0?3:1;
                Vector2 pixels=new Vector2(source.pixelWidth,source.pixelHeight);
                var span=new Vector2(Mathf.Max(viewport.width*pixels.x,pass.texture.width/(float)density),
                    Mathf.Max(viewport.height*pixels.y,pass.texture.height/(float)density));
                var origin=Vector2.Scale(viewport.center,pixels)-span*.5f;
                viewport=new Rect(Mathf.Floor(origin.x)/pixels.x,Mathf.Floor(origin.y)/pixels.y,
                    span.x/pixels.x,span.y/pixels.y);
            }
            pass.viewport=viewport;
            var camera = pass.camera;
            camera.CopyFrom(source);
            camera.enabled = false;
            camera.targetTexture = pass.texture;
            camera.rect=new Rect(0,0,1,1);
            camera.cameraType = CameraType.Reflection;
            camera.useOcclusionCulling = false;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = true;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.Off;
            var point = transform.TransformPoint(localSurfacePoint);
            var normal = transform.TransformDirection(localSurfaceNormal).normalized;
            var reflection = ReflectionMatrix(point, normal);
            camera.transform.SetPositionAndRotation(reflection.MultiplyPoint(source.transform.position),
                Quaternion.LookRotation(reflection.MultiplyVector(source.transform.forward), reflection.MultiplyVector(source.transform.up)));
            camera.worldToCameraMatrix = source.worldToCameraMatrix * reflection;
            // Start from the root projection, never accumulate another mirror's oblique near plane.
            camera.projectionMatrix = baseProjection;
            var clipPoint = camera.worldToCameraMatrix.MultiplyPoint(point + normal * .01f);
            var clipNormal = camera.worldToCameraMatrix.MultiplyVector(normal).normalized;
            var plane=new Vector4(clipNormal.x,clipNormal.y,clipNormal.z,-Vector3.Dot(clipPoint,clipNormal));
            var corner=baseProjection.inverse*new Vector4(Mathf.Sign(plane.x),Mathf.Sign(plane.y),1,1);
            var clipped=baseProjection;
            clipped.SetRow(2,plane*(2/Vector4.Dot(plane,corner))-baseProjection.GetRow(3));
            var crop=Matrix4x4.identity;
            crop.m00=1/viewport.width;crop.m11=1/viewport.height;
            crop.m03=(1-2*viewport.center.x)/viewport.width;
            crop.m13=(1-2*viewport.center.y)/viewport.height;
            camera.projectionMatrix=crop*clipped;
            camera.ResetCullingMatrix();

            int savedCount = 0;
            bool oldCulling = GL.invertCulling;
            bool wasHidden = surface.forceRenderingOff;
            try
            {
                foreach (var other in active)
                {
                    if (!other || other == this || !other.isActiveAndEnabled) continue;
                    if (!other.surface) other.surface = other.GetComponent<Renderer>();
                    if (savedCount == pass.saved.Count)
                        pass.saved.Add(new SavedSurface { properties = new MaterialPropertyBlock() });
                    var snapshot = pass.saved[savedCount];
                    snapshot.renderer = other.surface;
                    other.surface.GetPropertyBlock(snapshot.properties);
                    pass.saved[savedCount++] = snapshot;
                    // At the depth limit, neutral glass replaces stale or recursively sampled textures.
                    var nested = depth + 1 < limit ? other.RenderView(camera, crop*baseProjection, depth + 1, limit) : null;
                    other.Bind(nested);
                }
                surface.forceRenderingOff = true;
                // The handedness alternates on every bounce, including even-depth reflections.
                GL.invertCulling = camera.worldToCameraMatrix.determinant > 0;
                pass.request.destination = pass.texture;
                RenderPipeline.SubmitRenderRequest(camera, pass.request);
            }
            finally
            {
                GL.invertCulling = oldCulling;
                surface.forceRenderingOff = wasHidden;
                for (int i = 0; i < savedCount; i++)
                {
                    var snapshot = pass.saved[i];
                    if (snapshot.renderer) snapshot.renderer.SetPropertyBlock(snapshot.properties);
                    snapshot.renderer = null;
                    pass.saved[i] = snapshot;
                }
            }
            return pass;
        }
        Rect GlassViewport(Camera source)
        {
            var b=surface.localBounds;
            Vector2 low=Vector2.one,high=Vector2.zero;
            for(int i=0;i<8;i++){
                var corner=new Vector3((i&1)==0?b.min.x:b.max.x,(i&2)==0?b.min.y:b.max.y,(i&4)==0?b.min.z:b.max.z);
                var p=source.WorldToViewportPoint(transform.TransformPoint(corner));
                if(p.z<=source.nearClipPlane)return new Rect(0,0,1,1);
                low=Vector2.Min(low,p);high=Vector2.Max(high,p);
            }
            var pad=new Vector2(2f/Mathf.Max(1,source.pixelWidth),2f/Mathf.Max(1,source.pixelHeight));
            return Rect.MinMaxRect(Mathf.Clamp01(low.x-pad.x),Mathf.Clamp01(low.y-pad.y),
                Mathf.Clamp01(high.x+pad.x),Mathf.Clamp01(high.y+pad.y));
        }
        void Bind(Pass pass)
        {
            if (!surface) surface = GetComponent<Renderer>();
            if (binding == null) binding = new MaterialPropertyBlock();
            surface.GetPropertyBlock(binding);
            var rect=pass!=null?pass.viewport:new Rect(0,0,1,1);
            binding.SetVector("_ReflectionRect",new Vector4(rect.x,rect.y,rect.width,rect.height));
            binding.SetTexture("_ReflectionTex",pass!=null?(Texture)pass.texture:Texture2D.blackTexture);
            binding.SetFloat("_ReflectionReady",pass!=null?1:0);
            surface.SetPropertyBlock(binding);
        }
        public static Matrix4x4 ReflectionMatrix(Vector3 point, Vector3 normal)
        {
            normal.Normalize();float d = -Vector3.Dot(normal, point);
            var matrix = Matrix4x4.identity;
            for (int row = 0; row < 3; row++)
            {
                for (int col = 0; col < 3; col++) matrix[row, col] -= 2 * normal[row] * normal[col];
                matrix[row, 3] = -2 * d * normal[row];
            }
            return matrix;
        }
        Pass EnsurePass(Camera source, int depth,Rect viewport)
        {
            while (passes.Count <= depth) passes.Add(new Pass());
            var pass = passes[depth];
            if (!pass.camera)
            {
                var go = new GameObject("Mirror reflection camera " + depth) { hideFlags = HideFlags.HideAndDontSave };
                pass.camera = go.AddComponent<Camera>();pass.camera.enabled = false;
                go.AddComponent<UniversalAdditionalCameraData>();
            }
            int width = Mathf.Max(128, Mathf.Min(resolution, Mathf.Max(256, source.pixelWidth)) >> depth);
            int height = Mathf.Max(128, Mathf.RoundToInt(width / source.aspect));
            if(focusOnGlass){
                // Spend samples on the actual glass. Retain storage across small camera motions.
                int density=depth==0?3:1;
                int Bucket(float pixels)=>Mathf.Clamp(Mathf.CeilToInt(pixels/64)*64*density,64*density,3072);
                width=Bucket(source.pixelWidth*viewport.width);
                height=Bucket(source.pixelHeight*viewport.height);
                if(pass.texture && width>pass.texture.width/2 && height>pass.texture.height/2){
                    width=Mathf.Max(width,pass.texture.width);
                    height=Mathf.Max(height,pass.texture.height);
                }
            }
            if (!pass.texture || pass.texture.width != width || pass.texture.height != height)
            {
                if (pass.texture) { pass.texture.Release(); Dispose(pass.texture); }
                pass.texture = new RenderTexture(width, height, 24, RenderTextureFormat.DefaultHDR)
                {
                    name = "Planar reflection depth " + depth, hideFlags = HideFlags.HideAndDontSave,
                    filterMode = focusOnGlass ? FilterMode.Point : FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp, antiAliasing = focusOnGlass ? 1 : 2
                };
                pass.texture.Create();
            }
            return pass;
        }
        static void Dispose(Object value)
        {
            if (Application.isPlaying) Destroy(value); else DestroyImmediate(value);
        }
        public void ReleaseResources()
        {
            if (surface) Bind(null);
            foreach (var pass in passes)
            {
                if (pass.camera) Dispose(pass.camera.gameObject);
                if (pass.texture) { pass.texture.Release(); Dispose(pass.texture); }
            }
            passes.Clear();
        }
        void OnDisable()
        {
            active.Remove(this);
            ReleaseResources();
        }
    }
}
