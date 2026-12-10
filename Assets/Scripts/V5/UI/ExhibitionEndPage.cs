using UnityEngine;
using UnityEngine.UI;

namespace PuzzleApple.V5
{
    internal static class ExhibitionEndPage
    {
        public static void Show(Transform canvas, UnityEngine.Events.UnityAction restart)
        {
            var veil = new GameObject("Temporary exhibition end", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rect = veil.rectTransform;
            rect.SetParent(canvas, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            veil.color = new Color(1, 1, 1, .6f);

            var title = Label(rect, "TBC", 76, 35);
            title.color = new Color(.12f, .12f, .12f);
            title.raycastTarget = false;

            var link = Label(rect, "restart", 25, -62);
            var button = link.gameObject.AddComponent<Button>();
            button.targetGraphic = link;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            colors.normalColor = new Color(.33f, .33f, .33f);
            colors.highlightedColor = new Color(.04f, .04f, .04f);
            colors.pressedColor = colors.highlightedColor;
            button.colors = colors;
            button.onClick.AddListener(restart);
        }

        static Text Label(RectTransform parent, string caption, int size, float y)
        {
            var label = new GameObject(caption, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.rectTransform.SetParent(parent, false);
            label.rectTransform.sizeDelta = new Vector2(size * 4, size * 1.6f);
            label.rectTransform.anchoredPosition = Vector2.up * y;
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.text = caption;
            return label;
        }
    }
}
