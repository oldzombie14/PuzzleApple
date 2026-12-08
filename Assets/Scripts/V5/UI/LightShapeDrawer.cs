using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PuzzleApple.V5
{
    public sealed class LightShapeDrawer : MonoBehaviour
    {
        const float DrawerWidth = 46, RowHeight = 40, EndPadding = 8, EdgeWidth = 2, SymbolGap = 20;
        WordLibrary library;
        PlaygroundPassage passage;
        RectTransform tile, symbol, canvas, clip, strip;
        CanvasGroup visibility;
        Image ghost;
        Color ink;
        float progress;
        bool wordLesson, lessonHoldsOpen;
        readonly RectTransform[] rows=new RectTransform[3];
        WorldDropRegion layoutRegion;
        public bool Dragging => ghost;
        internal RectTransform SquareIcon { get; private set; }
        public bool FullyOpen => clip.gameObject.activeInHierarchy && progress>=1;
        public void Bind(WordLibrary owner, PlaygroundPassage scene, Color panelColor, Color dividerColor)
        {
            library=owner;passage=scene;tile=(RectTransform)transform;
            ink=dividerColor;
            symbol=(RectTransform)tile.Find("Library symbol");
            canvas=(RectTransform)symbol.GetComponentInParent<Canvas>().rootCanvas.transform;
            clip=Rect("Light shape drawer",canvas);
            // Leave a pixel outside the moving edges so the mask preserves their coverage.
            clip.gameObject.AddComponent<RectMask2D>().padding=new Vector4(0,-1,-1,-1);
            visibility=clip.gameObject.AddComponent<CanvasGroup>();
            strip=Rect("Shapes",clip);
            strip.anchorMin=strip.anchorMax=new Vector2(0,.5f);
            var background=strip.gameObject.AddComponent<Image>();
            background.color=panelColor;
            var shapes=new[]{InstanceShape.Sphere,InstanceShape.Cube,InstanceShape.Octahedron};
            strip.sizeDelta=new Vector2(DrawerWidth,shapes.Length*RowHeight+2*EndPadding);
            for(int i=0;i<shapes.Length;i++){
                var cell=Rect(shapes[i].ToString(),strip);
                rows[(int)shapes[i]]=cell;
                cell.anchorMin=cell.anchorMax=Vector2.up;
                cell.anchoredPosition=Vector2.down*(EndPadding+(i+.5f)*RowHeight);
                cell.sizeDelta=new Vector2(DrawerWidth,RowHeight);
                cell.gameObject.AddComponent<Image>().color=Color.clear;
                var square=Rect("Hover square",cell);
                square.pivot=Vector2.one*.5f;square.sizeDelta=Vector2.one*36;
                var highlight=square.gameObject.AddComponent<Image>();
                highlight.color=ink;highlight.raycastTarget=false;highlight.enabled=false;
                var icon=Rect("Outline",cell);
                if(shapes[i]==InstanceShape.Cube)SquareIcon=icon;
                // At 128px the diamond occupies 59x101 pixels, the other outlines about 76x76.
                icon.pivot=Vector2.one*.5f;
                icon.sizeDelta=shapes[i]==InstanceShape.Octahedron?new Vector2(36,28):Vector2.one*35;
                var graphic=icon.gameObject.AddComponent<Image>();
                graphic.color=ink;
                graphic.sprite=Resources.Load<Sprite>("V5/ShapeIcons/"+shapes[i]);graphic.raycastTarget=false;
                cell.gameObject.AddComponent<LightShapeDrag>().Bind(this,shapes[i],graphic,highlight,panelColor);
            }
            AddEdge("Top edge",Vector2.up,Vector2.one,Vector2.down,Vector2.zero);
            AddEdge("Right edge",Vector2.right,Vector2.one,Vector2.left,Vector2.zero);
            AddEdge("Bottom edge",Vector2.zero,Vector2.right,Vector2.zero,Vector2.up);
            clip.gameObject.SetActive(false);
        }
        void AddEdge(string label,Vector2 anchorMin,Vector2 anchorMax,Vector2 offsetMin,Vector2 offsetMax)
        {
            var edge=Rect(label,strip);
            edge.anchorMin=anchorMin;edge.anchorMax=anchorMax;
            edge.offsetMin=offsetMin*EdgeWidth;edge.offsetMax=offsetMax*EdgeWidth;
            var line=edge.gameObject.AddComponent<Image>();
            line.color=ink;line.raycastTarget=false;
        }
        static RectTransform Rect(string label,RectTransform parent)
        {
            var rect=(RectTransform)new GameObject(label,typeof(RectTransform)).transform;
            rect.SetParent(parent,false);rect.pivot=new Vector2(0,.5f);return rect;
        }
        internal void TeachWord(){wordLesson=true;lessonHoldsOpen=false;}
        internal void TeachShapes(){wordLesson=false;lessonHoldsOpen=true;}
        internal void EndLesson(){wordLesson=false;lessonHoldsOpen=false;}
        bool Available=>passage && passage.CanUseLightDrawer &&
            library.board.Panel.IsOpen && !library.board.Panel.InputBlocked && !library.IsOpen;
        void LateUpdate()
        {
            if(!clip)return;
            var mouse=Mouse.current;
            if(!Available || mouse==null){Hide();return;}
            var region=passage.DropRegion;
            if(layoutRegion!=region){
                CancelDrag();
                layoutRegion=region;
                int row=0;
                for(int i=0;i<rows.Length;i++){
                    bool allowed=System.Array.IndexOf(region.shapes,(InstanceShape)i)>=0;
                    rows[i].gameObject.SetActive(allowed);
                    if(allowed)rows[i].anchoredPosition=Vector2.down*(EndPadding+(row++ +.5f)*RowHeight);
                }
                strip.sizeDelta=new Vector2(DrawerWidth,row*RowHeight+2*EndPadding);
            }
            if(Dragging && (mouse.rightButton.wasPressedThisFrame || Keyboard.current!=null && Keyboard.current.escapeKey.wasPressedThisFrame))
                CancelDrag();
            var centre=symbol.TransformPoint(symbol.rect.center);
            bool visible=RectTransformUtility.RectangleContainsScreenPoint(library.Scroll.viewport,RectTransformUtility.WorldToScreenPoint(null,centre));
            var pointer=mouse.position.ReadValue();
            var attach=canvas.InverseTransformPoint(symbol.TransformPoint(new Vector3(symbol.rect.xMax,symbol.rect.center.y)));
            attach.x+=SymbolGap;
            float halfHeight=strip.rect.height*.5f;
            attach.y=Mathf.Clamp(attach.y,canvas.rect.yMin+halfHeight,canvas.rect.yMax-halfHeight);
            clip.position=canvas.TransformPoint(attach);
            var hoverRect=clip.rect;
            hoverRect.xMin-=SymbolGap;
            bool over=visible && (RectTransformUtility.RectangleContainsScreenPoint(tile,pointer) || progress>0 &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(clip,pointer,null,out var localPointer) && hoverRect.Contains(localPointer));
            if(over || library.board.IsDragging || Dragging)lessonHoldsOpen=false;
            bool open=visible && !(wordLesson && passage.IsOutside) && !library.board.IsDragging && !Dragging && (over || (lessonHoldsOpen && passage.IsOutside));
            progress=Mathf.MoveTowards(progress,open?1:0,Time.unscaledDeltaTime/.19f);
            float width=strip.rect.width*Mathf.SmoothStep(0,1,progress);
            clip.sizeDelta=new Vector2(width,strip.rect.height);
            strip.anchoredPosition=new Vector2(width-strip.rect.width,0);
            visibility.blocksRaycasts=width>0 && !Dragging;
            clip.gameObject.SetActive(width>0 || Dragging);
        }
        public void BeginShape(Image source,Vector2 screen)
        {
            if(!Available || (wordLesson && passage.IsOutside) || library.board.IsDragging || Dragging)return;
            lessonHoldsOpen=false;
            ghost=Rect("Dragging light shape",canvas).gameObject.AddComponent<Image>();
            ghost.rectTransform.pivot=Vector2.one*.5f;ghost.rectTransform.sizeDelta=source.rectTransform.rect.size*1.1f;
            ghost.sprite=source.sprite;ghost.color=ink;ghost.raycastTarget=false;
            MoveShape(screen);
        }
        public void MoveShape(Vector2 screen)
        {
            if(!ghost)return;
            RectTransformUtility.ScreenPointToWorldPointInRectangle(canvas,screen,null,out var point);
            ghost.rectTransform.position=point;
        }
        public void EndShape(InstanceShape shape,Vector2 screen)
        {
            if(!Dragging)return;
            CancelDrag();
            if(Available)passage.TryDropShape(shape,screen);
        }
        void CancelDrag(){if(ghost)Destroy(ghost.gameObject);ghost=null;}
        void Hide(){CancelDrag();progress=0;if(clip)clip.gameObject.SetActive(false);}
        void OnDisable()=>Hide();
        void OnDestroy(){if(clip)Destroy(clip.gameObject);}
    }

    internal sealed class LightShapeDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerEnterHandler, IPointerExitHandler
    {
        LightShapeDrawer drawer;
        InstanceShape shape;
        Image icon, highlight;
        Color darkInk;
        public void Bind(LightShapeDrawer owner,InstanceShape value,Image image,Image square,Color panelColor)
        {
            drawer=owner;shape=value;icon=image;highlight=square;darkInk=panelColor;
        }
        void SetHovered(bool over)
        {
            highlight.enabled=over;
            icon.color=over?darkInk:highlight.color;
        }
        public void OnPointerEnter(PointerEventData e)=>SetHovered(true);
        public void OnPointerExit(PointerEventData e)=>SetHovered(false);
        void OnDisable(){if(highlight && icon)SetHovered(false);}
        public void OnBeginDrag(PointerEventData e)
        {
            if(e.button!=PointerEventData.InputButton.Left)return;
            SetHovered(false);drawer.BeginShape(icon,e.position);
        }
        public void OnDrag(PointerEventData e){if(e.button==PointerEventData.InputButton.Left)drawer.MoveShape(e.position);}
        public void OnEndDrag(PointerEventData e){if(e.button==PointerEventData.InputButton.Left)drawer.EndShape(shape,e.position);}
    }
}
