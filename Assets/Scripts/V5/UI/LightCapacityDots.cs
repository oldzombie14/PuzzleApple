using System.Collections;
using PuzzleApple.V5.Cognition;
using PuzzleApple.V5.Playground;
using UnityEngine;
using UnityEngine.UI;

namespace PuzzleApple.V5
{
    public sealed class LightCapacityDots : MonoBehaviour
    {
        LightDotsGraphic counter;
        Image symbol,traveller;
        RawImage halo;
        Texture2D haloTexture;
        RectTransform guide;
        enum LessonStep { None, Word, Shape }
        LessonStep step;
        WordLibrary library;
        PlaygroundPassage passage;
        LightShapeDrawer drawer;
        void Awake()
        {
            var dots = new GameObject("Remaining light instances", typeof(RectTransform), typeof(CanvasRenderer), typeof(LightDotsGraphic));
            var rect = (RectTransform)dots.transform;
            symbol=transform.Find("Library symbol").GetComponent<Image>();
            rect.SetParent(symbol.transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1);
            rect.pivot = new Vector2(.5f, 0);
            rect.anchoredPosition = Vector2.up * 5;
            rect.sizeDelta = new Vector2(34, 5);
            counter=dots.GetComponent<LightDotsGraphic>();
            counter.raycastTarget=false;
        }
        public void AwaitArrival(){
            counter.canvasRenderer.SetAlpha(0);
        }
        public void Introduce(WordLibrary owner,PlaygroundPassage outdoors)
        {
            if(passage)return;
            library=owner;passage=outdoors;
            drawer=GetComponent<LightShapeDrawer>();
            drawer.TeachWord();
            step=LessonStep.Word;
            passage.OutdoorGroundLit+=OnGroundLit;
            passage.OutdoorShapePlacedOnGround+=OnShapePlaced;
            StartCoroutine(Lesson());
        }
        void OnGroundLit(){if(step==LessonStep.Word)step=LessonStep.Shape;}
        void OnShapePlaced(){if(step==LessonStep.Shape)step=LessonStep.None;}
        bool OutdoorsReady => passage.IsOutside && !passage.Transitioning && !passage.entry.Busy &&
            !passage.entry.ConfirmingExit && !library.board.Panel.InputBlocked;
        IEnumerator Lesson()
        {
            var panel=library.board.Panel;
            var canvas=(RectTransform)symbol.canvas.rootCanvas.transform;
            yield return RevealCapacity(canvas);
            yield return GuideDrag(LessonStep.Word,symbol.rectTransform,canvas);

            // Let the drop finish before closing the panel (closing also cancels active drags).
            if(OutdoorsReady){
                panel.SetOpen(false);
                float reopenAt=Time.unscaledTime+IlluminationEffects.FadeSeconds;
                while(OutdoorsReady && !panel.IsOpen && Time.unscaledTime<reopenAt)yield return null;
                if(OutdoorsReady)panel.SetOpen(true);
            }
            while(!OutdoorsReady || !panel.FullyOpen)yield return null;
            library.RevealLightTile();
            drawer.TeachShapes();
            yield return GuideDrag(LessonStep.Shape,drawer.SquareIcon,canvas);
            FinishLesson();
        }
        const float IntroductionTempo = .62f;
        IEnumerator RevealCapacity(RectTransform canvas)
        {
            var board=library.board;
            var panel=board.Panel;
            try{
                while(panel.IsOpen&&!panel.FullyOpen)yield return null;
                if(!panel.IsOpen)yield break;
                traveller=new GameObject("Light transfer",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
                traveller.transform.SetParent(canvas,false);
                traveller.sprite=symbol.sprite;
                traveller.preserveAspect=true;
                traveller.raycastTarget=false;
                var rect=traveller.rectTransform;
                rect.sizeDelta=symbol.rectTransform.rect.size;
                halo=new GameObject("Light halo",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
                halo.transform.SetParent(rect,false);
                halo.rectTransform.sizeDelta=rect.sizeDelta*1.9f;
                halo.raycastTarget=false;
                haloTexture=new Texture2D(32,32,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
                for(int y=0;y<32;y++)for(int x=0;x<32;x++){
                    float radius=new Vector2((x-15.5f)/15.5f,(y-15.5f)/15.5f).sqrMagnitude;
                    haloTexture.SetPixel(x,y,new Color(1,1,1,Mathf.Exp(-5*radius)*Mathf.Clamp01(1-radius)));
                }
                haloTexture.Apply(false,true);
                halo.texture=haloTexture;
                for(float t=0;t<1.25f;t+=Time.unscaledDeltaTime*IntroductionTempo){
                    if(!panel.IsOpen||board.IsDragging||step!=LessonStep.Word)yield break;
                    float fly=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.2f,1f,t));
                    rect.position=Vector3.Lerp(canvas.TransformPoint(canvas.rect.center),symbol.rectTransform.TransformPoint(symbol.rectTransform.rect.center),fly);
                    rect.localScale=Vector3.one*Mathf.Lerp(2.5f,1,fly);
                    float alpha=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.95f,1.25f,t));
                    traveller.canvasRenderer.SetAlpha(alpha);
                    halo.canvasRenderer.SetAlpha(alpha*.65f);
                    yield return null;
                }
                traveller.gameObject.SetActive(false);
                for(float t=0;t<.45f;t+=Time.unscaledDeltaTime*IntroductionTempo){
                    if(!panel.IsOpen||board.IsDragging||step!=LessonStep.Word)yield break;
                    counter.canvasRenderer.SetAlpha(Mathf.SmoothStep(0,1,t/.45f));
                    yield return null;
                }
            }finally{
                counter.canvasRenderer.SetAlpha(1);
                if(traveller)Destroy(traveller.gameObject);
                if(haloTexture)Destroy(haloTexture);
            }
        }
        bool GroundEndpoint(RectTransform canvas,out Vector3 end)
        {
            // Prefer the lower centre; try lower or farther right if UI or scenery covers it.
            for(int row=0;row<3;row++){
                for(int column=0;column<2;column++){
                    var screen=new Vector2(Screen.width*(column==0?.5f:.76f),Screen.height*(.34f-row*.13f));
                    if(!RectTransformUtility.RectangleContainsScreenPoint(library.board.Panel.ContentRoot,screen) &&
                        passage.HitsGround(screen) && RectTransformUtility.ScreenPointToWorldPointInRectangle(canvas,screen,null,out end))return true;
                }
            }
            end=default;return false;
        }
        IEnumerator GuideDrag(LessonStep expected,RectTransform source,RectTransform canvas)
        {
            if(step!=expected)yield break;
            var board=library.board;
            guide=new GameObject("Light drag prompt",typeof(RectTransform)).GetComponent<RectTransform>();
            guide.SetParent(canvas,false);
            guide.sizeDelta=canvas.rect.size*2;
            var trail=guide.gameObject.AddComponent<LightDragTrail>();
            trail.raycastTarget=false;
            var dot=new GameObject("Pointer",typeof(RectTransform),typeof(PeriodGlyph)).GetComponent<PeriodGlyph>();
            dot.transform.SetParent(guide,false);
            dot.diameter=board.punctuation.diameter;
            dot.raycastTarget=false;
            float elapsed=0,nextSample=0;
            bool hasGround=false;
            Vector3 end=default;
            while(step==expected){
                var start=source.TransformPoint(source.rect.center);
                bool ready=OutdoorsReady && board.Panel.FullyOpen && !library.IsOpen && !board.IsDragging && !drawer.Dragging &&
                    (expected==LessonStep.Shape?drawer.FullyOpen:RectTransformUtility.RectangleContainsScreenPoint(
                        library.Scroll.viewport,RectTransformUtility.WorldToScreenPoint(null,start)));
                if(ready && Time.unscaledTime>=nextSample){
                    hasGround=GroundEndpoint(canvas,out end);
                    nextSample=Time.unscaledTime+.2f;
                }
                guide.gameObject.SetActive(ready && hasGround);
                if(guide.gameObject.activeSelf){
                    float phase=Mathf.Repeat(elapsed,2.2f)-.4f;
                    float fade=Mathf.Clamp01(1-(phase-.9f)/.3f);
                    Vector2 travel=canvas.InverseTransformVector(end-start);
                    guide.position=start+canvas.TransformVector(trail.Draw(travel,phase/.9f,dot.diameter*.5f));
                    float opacity=phase<0 ? 0 : .35f*fade;
                    dot.canvasRenderer.SetAlpha(opacity);
                    trail.canvasRenderer.SetAlpha(opacity);
                    elapsed+=Time.unscaledDeltaTime*IntroductionTempo;
                }else{
                    elapsed=0;
                    if(!ready)nextSample=0;
                }
                yield return null;
            }
            guide.gameObject.SetActive(false);
            Destroy(guide.gameObject);guide=null;
        }
        void FinishLesson()
        {
            if(passage){
                passage.OutdoorGroundLit-=OnGroundLit;
                passage.OutdoorShapePlacedOnGround-=OnShapePlaced;
            }
            if(drawer)drawer.EndLesson();
        }
        void OnDestroy()
        {
            FinishLesson();
            if(traveller)Destroy(traveller.gameObject);
            if(guide)Destroy(guide.gameObject);
            if(haloTexture)Destroy(haloTexture);
        }
    }

    // One tapered, feathered ribbon follows the same arc as the solid pointer.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class LightDragTrail : MaskableGraphic
    {
        const int Segments=32;
        Vector2 travel,head;
        float phase,radius;
        Vector2 Point(float time)
        {
            float u=Mathf.SmoothStep(0,1,time);
            return travel*u+Vector2.up*(18*Mathf.Sin(Mathf.PI*u));
        }
        public Vector2 Draw(Vector2 delta,float time,float headRadius)
        {
            travel=delta;phase=time;radius=headRadius;
            head=Point(time);
            SetVerticesDirty();
            return head;
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float start=Mathf.Clamp01(phase-.22f),end=Mathf.Clamp01(phase);
            if(end<=start)return;
            for(int i=0;i<=Segments;i++){
                float t=Mathf.Lerp(start,end,i/(float)Segments);
                float strength=Mathf.SmoothStep(0,1,1-(phase-t)/.22f)*Mathf.SmoothStep(0,1,(t-start)/.035f);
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

    internal sealed class LightDotsGraphic : MaskableGraphic
    {
        protected override void OnEnable()
        {
            base.OnEnable();
            PlayerInstance.CountChanged += SetVerticesDirty;
        }
        protected override void OnDisable()
        {
            PlayerInstance.CountChanged -= SetVerticesDirty;
            base.OnDisable();
        }
        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            var rect = rectTransform.rect;
            for (int i = 0; i < PlayerInstance.Limit; i++)
            {
                var center = new Vector2(rect.xMin + (i + .5f) * rect.width / PlayerInstance.Limit, rect.center.y);
                Color32 tint = new Color(1, 1, 1, i < PlayerInstance.Remaining ? .95f : .23f);
                int first = vertices.currentVertCount;
                vertices.AddVert(center, tint, Vector2.zero);
                for (int j = 0; j < 12; j++)
                {
                    float angle = j * Mathf.PI / 6;
                    vertices.AddVert(center + 2f * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), tint, Vector2.zero);
                }
                for (int j = 0; j < 12; j++) vertices.AddTriangle(first, first + 1 + j, first + 1 + (j + 1) % 12);
            }
        }
    }
}
