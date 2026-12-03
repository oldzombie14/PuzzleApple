using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PuzzleApple.V5.Cognition
{
    public sealed class CognitionDragHandle : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler, IInitializePotentialDragHandler, ICanvasRaycastFilter
    {
        CognitionBoard board;
        int groupId;
        bool wholeSentence, pressed, began;
        Vector2 pointer;
        public int WordId { get; private set; }
        public void Initialize(CognitionBoard owner, int group, int word, bool isSentenceHandle)
        { board = owner; groupId = group; WordId = word; wholeSentence = isSentenceHandle; }
        public bool IsRaycastLocationValid(Vector2 screen,Camera eventCamera)
        {
            if(!board || wholeSentence || board.Selection.Contains(WordId))return true;
            var image=GetComponent<Image>();
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(image.rectTransform,screen,eventCamera,out var point)
                && SymbolUI.InkRect(image).Contains(point);
        }
        public void OnInitializePotentialDrag(PointerEventData e) { e.useDragThreshold = true; }
        public void OnPointerDown(PointerEventData e)
        {
            if(board.Panel.InputBlocked)return;
            if(e.button==PointerEventData.InputButton.Right)
            {
                pressed=began=false;
                if (board.Selection.RemoveSelectedAt(e)) return;
                board.RemoveToken(groupId,WordId,wholeSentence);
                e.Use();return;
            }
            if (e.button != PointerEventData.InputButton.Left || wholeSentence) return;
            board.Selection.PressWord(WordId);
            pressed = true; began = false; pointer = e.position;
        }
        public void OnBeginDrag(PointerEventData e)
        { if (pressed) Begin(); }
        void Begin()
        {
            if (board.Selection.Contains(WordId)) board.BeginSelectionDrag(pointer);
            else board.BeginDrag(groupId, WordId, false, pointer);
            began = board.IsDragging;
        }
        public void OnDrag(PointerEventData e) { pointer = e.position; if (began) board.MoveDrag(pointer); }
        public void OnPointerUp(PointerEventData e) { Finish(e); }
        public void OnEndDrag(PointerEventData e) { Finish(e); }
        void Finish(PointerEventData e)
        { if (began) board.EndDrag(e.position); pressed = began = false; }
    }
}
