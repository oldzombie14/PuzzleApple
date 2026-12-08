using PuzzleApple.V5.Cognition;
using UnityEngine;
using UnityEngine.UI;

namespace PuzzleApple.V5
{
    // One tapered, feathered ribbon follows the same arc as the solid pointer.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DragPrompt : MaskableGraphic
    {
        internal const float Tempo = .62f;
        const float TravelUnitsPerSecond = 300f;
        const float MinimumTravelSeconds = .3f;
        const float RepeatDelaySeconds = 2.1f;
        const float FadeSeconds = .3f / Tempo;
        const float TrailFraction = .22f;
        const int Segments=32;
        [SerializeField, Min(1)] float diameter = 12f;
        [SerializeField, Min(0)] float initialDelaySeconds;
        [Header("Path in the parent RectTransform's local space")]
        [SerializeField] Vector2 startPosition;
        [SerializeField] Vector2 targetPosition;
        PeriodGlyph dot;
        double departure, arrival;
        float travelSeconds, arcHeight;

        public static DragPrompt Create(string name, RectTransform canvas, float diameter, float initialDelaySeconds = 0)
        {
            var root = new GameObject(name, typeof(RectTransform));
            root.SetActive(false);
            root.transform.SetParent(canvas, false);
            var prompt = root.AddComponent<DragPrompt>();
            prompt.diameter = diameter;
            prompt.initialDelaySeconds = initialDelaySeconds;
            return prompt;
        }

        // Both endpoints are world positions on the canvas plane. Updating them preserves the loop phase.
        public void Show(Vector3 start, Vector3 target)
        {
            var parentRect = (RectTransform)transform.parent;
            startPosition = parentRect.InverseTransformPoint(start);
            targetPosition = parentRect.InverseTransformPoint(target);
            if (!gameObject.activeSelf) gameObject.SetActive(true);
        }

        public void Hide() => gameObject.SetActive(false);

        protected override void OnEnable()
        {
            base.OnEnable();
            if (Application.IsPlaying(gameObject)) StartLoop();
        }

        void StartLoop()
        {
            if (!dot)
            {
                var parentRect = (RectTransform)transform.parent;
                rectTransform.sizeDelta = parentRect.rect.size * 2;
                raycastTarget = false;
                dot = new GameObject("Pointer", typeof(RectTransform), typeof(PeriodGlyph)).GetComponent<PeriodGlyph>();
                dot.transform.SetParent(transform, false);
                dot.diameter = diameter;
                dot.raycastTarget = false;
            }
            departure = Time.unscaledTimeAsDouble + initialDelaySeconds;
            arrival = -1;
            travelSeconds = 0;
            Animate(Time.unscaledTimeAsDouble);
        }

        void LateUpdate()
        {
            if (!dot) return;
            Animate(Time.unscaledTimeAsDouble);
        }

        void Animate(double now)
        {
            travel = targetPosition - startPosition;
            arcHeight = Mathf.Min(18f, travel.magnitude * .18f);
            if (now < departure) { DrawFrame(0, 0); return; }
            if (arrival >= 0)
            {
                float wait = (float)(now - arrival);
                if (wait < RepeatDelaySeconds)
                {
                    float fade = Mathf.Clamp01(wait / FadeSeconds);
                    DrawFrame(1 + TrailFraction * fade, .35f * (1 - fade));
                    return;
                }
                departure = now;
                arrival = -1;
                travelSeconds = 0;
            }
            if (travelSeconds == 0)
            {
                // Measure once at departure. Floating words can move the endpoint during a stroke.
                float length = 0;
                Vector2 previous = Vector2.zero;
                for (int i = 1; i <= 8; i++)
                {
                    var point = Point(i / 8f);
                    length += Vector2.Distance(previous, point);
                    previous = point;
                }
                travelSeconds = Mathf.Max(MinimumTravelSeconds, length / TravelUnitsPerSecond);
            }
            float progress = Mathf.Clamp01((float)(now - departure) / travelSeconds);
            if (progress >= 1) arrival = now;
            DrawFrame(progress, .35f);
        }

        Vector2 travel,head;
        float phase,radius;
        Vector2 Point(float time)
        {
            float u=Mathf.SmoothStep(0,1,time);
            return travel*u+Vector2.up*(arcHeight*Mathf.Sin(Mathf.PI*u));
        }
        void DrawFrame(float progress, float opacity)
        {
            phase = progress;
            radius = dot.diameter * .5f;
            head = Point(phase);
            rectTransform.localPosition = startPosition + head;
            dot.canvasRenderer.SetAlpha(opacity);
            canvasRenderer.SetAlpha(opacity);
            SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float start=Mathf.Clamp01(phase-TrailFraction),end=Mathf.Clamp01(phase);
            if(end<=start)return;
            for(int i=0;i<=Segments;i++){
                float t=Mathf.Lerp(start,end,i/(float)Segments);
                float strength=Mathf.SmoothStep(0,1,1-(phase-t)/TrailFraction)*Mathf.SmoothStep(0,1,(t-start)/.035f);
                Vector2 tangent=(Point(t+.002f)-Point(t-.002f)).normalized;
                Vector2 across=new Vector2(-tangent.y,tangent.x)*radius*Mathf.Sqrt(strength)*1.35f;
                Vector2 center=Point(t)-head;
                for(int k=-3;k<=3;k++){
                    float x=k/3f;
                    float profile=1-x*x;
                    var tint=color;
                    tint.a*=strength*profile*profile*.86f;
                    mesh.AddVert(center+across*x,tint,Vector2.zero);
                }
                if(i==0)continue;
                for(int k=0;k<6;k++){
                    int a=(i-1)*7+k;
                    mesh.AddTriangle(a,a+1,a+7);
                    mesh.AddTriangle(a+1,a+8,a+7);
                }
            }
        }
    }
}
