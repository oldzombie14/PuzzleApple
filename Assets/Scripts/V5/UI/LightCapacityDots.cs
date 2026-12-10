using System.Collections;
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
        DragPrompt guide;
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
            passage.OutdoorSurfaceLit+=OnSurfaceLit;
            passage.OutdoorShapePlaced+=OnShapePlaced;
            StartCoroutine(Lesson());
        }
        void OnSurfaceLit(){if(step==LessonStep.Word)step=LessonStep.Shape;}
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
                for(float t=0;t<1.25f;t+=Time.unscaledDeltaTime*DragPrompt.Tempo){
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
                for(float t=0;t<.45f;t+=Time.unscaledDeltaTime*DragPrompt.Tempo){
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
        bool GuideEndpoint(LessonStep expected,RectTransform canvas,out Vector3 end)
        {
            bool shape=expected==LessonStep.Shape;
            for(int row=0;row<(shape?1:3);row++){
                for(int column=0;column<2;column++){
                    var screen=new Vector2(Screen.width*(column==0?.5f:.76f),Screen.height*(shape?2f/3:.34f-row*.13f));
                    if(!RectTransformUtility.RectangleContainsScreenPoint(library.board.Panel.ContentRoot,screen) &&
                        (shape || passage.LightTargetAt(screen)) && RectTransformUtility.ScreenPointToWorldPointInRectangle(canvas,screen,null,out end))return true;
                }
            }
            end=default;return false;
        }
        IEnumerator GuideDrag(LessonStep expected,RectTransform source,RectTransform canvas)
        {
            if(step!=expected)yield break;
            var board=library.board;
            guide=DragPrompt.Create("Light drag prompt",canvas,board.punctuation.diameter,.4f/DragPrompt.Tempo);
            float nextSample=0;
            bool hasEndpoint=false;
            Vector3 end=default;
            while(step==expected){
                var start=source.TransformPoint(source.rect.center);
                bool ready=OutdoorsReady && board.Panel.FullyOpen && !library.IsOpen && !board.IsDragging && !drawer.Dragging &&
                    (expected==LessonStep.Shape?drawer.FullyOpen:RectTransformUtility.RectangleContainsScreenPoint(
                        library.Scroll.viewport,RectTransformUtility.WorldToScreenPoint(null,start)));
                if(ready && Time.unscaledTime>=nextSample){
                    hasEndpoint=GuideEndpoint(expected,canvas,out end);
                    nextSample=Time.unscaledTime+.2f;
                }
                if(ready && hasEndpoint){
                    guide.Show(start,end);
                }else{
                    guide.Hide();
                    if(!ready)nextSample=0;
                }
                yield return null;
            }
            guide.Hide();
            Destroy(guide.gameObject);guide=null;
        }
        void FinishLesson()
        {
            if(passage){
                passage.OutdoorSurfaceLit-=OnSurfaceLit;
                passage.OutdoorShapePlaced-=OnShapePlaced;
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
