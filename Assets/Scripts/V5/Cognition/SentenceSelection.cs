using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PuzzleApple.V5.Cognition
{
    public sealed class SentenceSelection : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        CognitionBoard board;
        RectTransform frame;
        Vector2 start;
        bool boxing, moveSelection;
        internal readonly HashSet<int> WordIds = new HashSet<int>();
        public int Count => WordIds.Count;
        public bool Contains(int wordId) => WordIds.Contains(wordId);

        internal static SentenceSelection Create(CognitionBoard board)
        {
            var surface = board.Surface;
            var background = surface.gameObject.AddComponent<Image>();
            background.color = Color.clear;
            var selection = surface.gameObject.AddComponent<SentenceSelection>();
            selection.board = board;
            var fill = new GameObject("Sentence selection", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            fill.raycastTarget = false;
            fill.color = new Color(1, 1, 1, .008f);
            selection.frame = fill.rectTransform;
            selection.frame.SetParent(surface, false);
            selection.frame.SetAsFirstSibling();
            selection.frame.anchorMin = selection.frame.anchorMax = selection.frame.pivot = new Vector2(0, 1);
            Edge(selection.frame,Vector2.zero,Vector2.up);
            Edge(selection.frame,Vector2.right,Vector2.one);
            Edge(selection.frame,Vector2.zero,Vector2.right);
            Edge(selection.frame,Vector2.up,Vector2.one);
            selection.Clear();
            return selection;
        }

        static void Edge(RectTransform frame,Vector2 start,Vector2 end)
        {
            var line=new GameObject("Border",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            line.raycastTarget=false;
            line.color=new Color(1,1,1,.5f);
            var rect=line.rectTransform;
            rect.SetParent(frame,false);
            rect.anchorMin=start;
            rect.anchorMax=end;
            rect.anchoredPosition=Vector2.zero;
            rect.sizeDelta=start.x==end.x?Vector2.right:Vector2.up;
        }

        internal void Clear()
        {
            WordIds.Clear();
            boxing = moveSelection = false;
            frame.gameObject.SetActive(false);
        }

        internal void PressWord(int wordId)
        {
            if (!Contains(wordId)) Clear();
        }

        internal bool RemoveSelectedAt(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Right || board.Panel.InputBlocked ||
                Count == 0 || !frame.gameObject.activeSelf ||
                !RectTransformUtility.RectangleContainsScreenPoint(frame,e.position,e.pressEventCamera)) return false;
            if (!board.TryRemovePeriodAt(e)) board.RemoveSelectedWords();
            e.Use();
            return true;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (board.Panel.InputBlocked) return;
            if (RemoveSelectedAt(e)) return;
            if (e.button == PointerEventData.InputButton.Left) PressBackground(e.position);
        }

        internal void PressBackground(Vector2 screen)
        {
            start = board.ScreenToBoard(screen);
            moveSelection = Count > 0 && SelectionBounds().Contains(start);
            if (!moveSelection) Clear();
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || board.Panel.InputBlocked) return;
            if (moveSelection) board.BeginSelectionDrag(e.pressPosition);
            else boxing = true;
        }

        public void OnDrag(PointerEventData e)
        {
            if (moveSelection) board.MoveDrag(e.position);
            else if (boxing) Draw(Box(e.position));
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (moveSelection) board.EndDrag(e.position);
            else if (boxing && !board.Panel.InputBlocked)
            {
                Rect box = Box(e.position);
                foreach (var group in board.State.Groups)
                {
                    var root = board.GroupRect(group.Id);
                    for (int i = 0; i < group.Words.Count; i++)
                    {
                        Vector2 center = ToBoard(root, board.WordInkBounds(group.Id, i).center);
                        if (center.x >= box.xMin && center.x <= box.xMax && center.y >= box.yMin && center.y <= box.yMax)
                            WordIds.Add(group.Words[i].Id);
                    }
                }
            }
            boxing = moveSelection = false;
            Refresh();
        }

        Vector2 ToBoard(RectTransform root, Vector2 point)
        {
            var local = board.Surface.InverseTransformPoint(root.TransformPoint(point));
            return new Vector2(local.x, -local.y);
        }

        Rect Box(Vector2 screen)
        {
            Vector2 end = board.ScreenToBoard(screen);
            return Rect.MinMaxRect(Mathf.Min(start.x,end.x), Mathf.Min(start.y,end.y),
                Mathf.Max(start.x,end.x), Mathf.Max(start.y,end.y));
        }

        void LateUpdate()
        {
            if (!board.Panel.IsOpen || board.Panel.InputBlocked)
            {
                if (board.DraggingSelection) board.CancelDrag();
                Clear();
            }
            else if (!boxing) Refresh();
        }

        void Refresh()
        {
            if (Count > 0 && !board.IsDragging)
                Draw(SelectionBounds());
            else frame.gameObject.SetActive(false);
        }

        Rect SelectionBounds()
        {
            var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            foreach (var group in board.State.Groups)
            {
                var root = board.GroupRect(group.Id);
                float left = float.PositiveInfinity, right = float.NegativeInfinity;
                int picked = 0;
                for (int i = 0; i < group.Words.Count; i++)
                {
                    if (!Contains(group.Words[i].Id)) continue;
                    var ink = board.WordInkBounds(group.Id, i);
                    left = Mathf.Min(left, ink.xMin);
                    right = Mathf.Max(right, ink.xMax);
                    picked++;
                }
                if (picked == 0) continue;
                var content = picked == group.Words.Count ? board.GroupContentBounds(group.Id)
                    : Rect.MinMaxRect(left, root.rect.yMin, right, root.rect.yMax);
                min = Vector2.Min(min, ToBoard(root, new Vector2(content.xMin, content.yMax)));
                max = Vector2.Max(max, ToBoard(root, new Vector2(content.xMax, content.yMin)));
            }
            return CognitionBoard.RippleBounds(Rect.MinMaxRect(min.x, min.y, max.x, max.y), CognitionBoard.HeldRippleExpansion);
        }

        void Draw(Rect rect)
        {
            frame.gameObject.SetActive(true);
            CognitionUI.Place(frame,rect.x,rect.y,rect.width,rect.height);
        }
    }
}
