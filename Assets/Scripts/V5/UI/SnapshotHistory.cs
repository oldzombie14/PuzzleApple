using System.Linq;
using PuzzleApple.V5.Cognition;
using UnityEngine;
using UnityEngine.UI;

namespace PuzzleApple.V5
{
    public sealed class SnapshotHistory : MonoBehaviour
    {
        [SerializeField] LayoutElement slot;
        [SerializeField] RectTransform visuals, reveal, lowerLine;
        [SerializeField] Button expand, collapse;
        [SerializeField] VocabularyScrollRect scroll;
        [SerializeField] CanvasGroup listVisibility, expandVisibility, collapseVisibility;
        [SerializeField, Min(.01f)] float duration = .55f;
        [SerializeField, Min(.01f)] float arrowFade = .18f;

        const float RowHeight = 48, Gap = 22, ButtonHeight = 38, ListPadding = 12;
        WordLibrary library;
        RectTransform stack, page;
        float originalHeightDelta, elapsed;
        bool open;
        string renderedWord;
        int version = -1, count;
        Vector2 pageSize;

        internal void Bind(WordLibrary owner)
        {
            library = owner;
            stack = (RectTransform)transform.parent;
            page = (RectTransform)stack.parent;
            originalHeightDelta = stack.sizeDelta.y;
            expand.onClick.AddListener(Expand);
            collapse.onClick.AddListener(Collapse);
        }

        void Expand() { if (!library.board.Panel.InputBlocked) open = true; }
        void Collapse() { if (!library.board.Panel.InputBlocked) open = false; }

        void LateUpdate()
        {
            if (!library || !library.IsOpen) return;
            var state = library.board.State;
            bool switched = renderedWord != library.Selected;
            bool resized = pageSize != page.rect.size;
            bool refresh = switched || version != state.HistoryVersion || resized;
            if (refresh)
            {
                if (switched) { open = false; elapsed = 0; }
                renderedWord = library.Selected;
                version = state.HistoryVersion;
                pageSize = page.rect.size;
                var entries = state.History.Where(e => e.FirstPlayerSuccess > 0 &&
                    e.Words.Any(w => w.Id == renderedWord)).OrderBy(e => e.FirstPlayerSuccess).ToArray();
                count = entries.Length;
                slot.ignoreLayout = count == 0;
                visuals.gameObject.SetActive(count > 0);
                if (count == 0) { RestoreStack(); open = false; elapsed = 0; return; }
                LayoutRebuilder.ForceRebuildLayoutImmediate(stack);
                for (int i = scroll.content.childCount - 1; i >= 0; i--)
                {
                    var old = scroll.content.GetChild(i).gameObject;
                    old.SetActive(false);
                    Destroy(old);
                }
                scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, count * RowHeight);
                for (int i = 0; i < count; i++) SentenceHistory.AddRow(entries[i], scroll.content, i, RowHeight);
                if (switched) { scroll.StopMovement(); scroll.content.anchoredPosition = Vector2.zero; }
            }
            if (count > 0) AnimateDrawer(Time.unscaledDeltaTime, refresh);
        }

        void AnimateDrawer(float deltaTime, bool refresh)
        {
            float next = Mathf.MoveTowards(elapsed, open ? duration + arrowFade : 0, deltaTime);
            if (!refresh && next == elapsed) return;
            bool movingLine = next < duration || elapsed < duration;
            elapsed = next;
            if (refresh || movingLine) ApplyLayout();
            SetVisibility(expandVisibility, 1 - Mathf.SmoothStep(0, 1, elapsed / arrowFade), !open);
            SetVisibility(collapseVisibility, Mathf.SmoothStep(0, 1, (elapsed - duration) / arrowFade), open);
            SetVisibility(listVisibility, elapsed > 0 ? 1 : 0, open);
        }

        void ApplyLayout()
        {
            float p = Mathf.SmoothStep(0, 1, elapsed / duration);
            float band = Mathf.Min(count, 4) * RowHeight + 2 * ListPadding;
            band = Mathf.Min(band, Mathf.Max(RowHeight + 2 * ListPadding, page.rect.height * .30f));
            float visibleHeight = band * p;
            float height = Gap + ButtonHeight + visibleHeight;
            slot.minHeight = slot.preferredHeight = height;
            // Spend the spare space above and below the centred stack before shrinking its flexible photo.
            float baseHeight = stack.rect.height - stack.sizeDelta.y + originalHeightDelta;
            float room = Mathf.Max(0, page.rect.height - baseHeight - 24);
            stack.sizeDelta = new Vector2(stack.sizeDelta.x, originalHeightDelta + Mathf.Min(height, room));
            LayoutRebuilder.ForceRebuildLayoutImmediate(stack);

            // Keep the viewport and scrollbar at their final size behind the moving clip.
            var list = (RectTransform)scroll.transform;
            list.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, band);
            reveal.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, visibleHeight);
            lowerLine.anchoredPosition = reveal.anchoredPosition + Vector2.down * visibleHeight;
            lowerLine.gameObject.SetActive(visibleHeight > 0);
        }

        static void SetVisibility(CanvasGroup group, float alpha, bool acceptsInput)
        {
            group.alpha = alpha;
            group.blocksRaycasts = group.interactable = acceptsInput && alpha > 0;
        }

        void RestoreStack()
        {
            if (stack) stack.sizeDelta = new Vector2(stack.sizeDelta.x, originalHeightDelta);
        }
        void OnDisable()
        {
            renderedWord = null;
            version = -1;
            open = false;
            elapsed = 0;
            if (slot) slot.ignoreLayout = true;
            if (visuals) visuals.gameObject.SetActive(false);
            RestoreStack();
        }
    }
}
