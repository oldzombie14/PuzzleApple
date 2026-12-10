using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PuzzleApple.V5
{
    // Runs before player and EventSystem updates so Tab takes ownership immediately.
    [DefaultExecutionOrder(-300)]
    public sealed class GameplayPanel : MonoBehaviour
    {
        [SerializeField] FirstPersonController player;
        [SerializeField] RectTransform panel;
        [SerializeField] RectTransform contentRoot;
        [SerializeField] CanvasGroup interaction;
        [SerializeField] Button worldInputBlocker;
        [SerializeField, Min(0)] float slideDuration = 0.25f;
        [SerializeField, Min(0)] float stopDuration = 0.2f;
        [SerializeField, Range(0, 20)] float lookAngle = 2.5f;
        [SerializeField, Range(0, 2)] float idlePitchAngle = 0.35f;
        [SerializeField] UnityEvent<bool> openChanged = new UnityEvent<bool>();
        WordLibrary library;
        float progress;
        Vector2 openPosition;
        [SerializeField] SentenceHistory history;
        bool reopenHistory;

        public bool IsOpen { get; private set; }
        public bool FullyOpen => IsOpen && progress >= 1;
        public bool InputBlocked { get; set; } = true;
        public RectTransform ContentRoot => contentRoot;
        internal Color BackgroundColor => panel.GetComponent<Image>().color;
        public bool IsWorldBackdrop(GameObject hit)=>worldInputBlocker&&hit==worldInputBlocker.gameObject;
        public UnityEvent<bool> OpenChanged => openChanged;

        void Awake()
        {
            if (!player) player = FindFirstObjectByType<FirstPersonController>();
            library = GetComponent<WordLibrary>();
            openPosition=panel.anchoredPosition;
            if (worldInputBlocker)
            {
                worldInputBlocker.onClick.AddListener(DismissFromWorld);
            }
            ApplyVisuals();
        }

        void DismissFromWorld()
        {
            if (!IsOpen || InputBlocked) return;
            if (library && library.IsOpen) library.Show(false);
            else SetOpen(false);
        }

        public void Toggle()
        {
            if (IsOpen && history) reopenHistory = history.IsOpen;
            SetOpen(!IsOpen);
        }

        public void SetOpen(bool open)
        {
            if (IsOpen == open) return;
            IsOpen = open;
            if (history) history.SetOpen(open && reopenHistory);
            if (open) reopenHistory = false;
            if (player) player.SetPanelOpen(open, stopDuration, lookAngle, idlePitchAngle);
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            ApplyVisuals();
            openChanged.Invoke(open);
        }

        internal void ShowUnavailablePlacement(Vector2 screen)
        {
            var canvas = (RectTransform)ContentRoot.GetComponentInParent<Canvas>().rootCanvas.transform;
            var marker = (RectTransform)new GameObject("Unavailable placement", typeof(RectTransform)).transform;
            marker.SetParent(canvas, false);
            marker.sizeDelta = Vector2.one * 32;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, screen, null, out var point);
            marker.anchoredPosition = point;
            var ring = marker.gameObject.AddComponent<ShapeOutline>();
            ring.shape = InstanceShape.Sphere;
            ring.raycastTarget = false;
            StartCoroutine(PlacementRipple(marker, ring));
        }

        System.Collections.IEnumerator PlacementRipple(RectTransform marker, ShapeOutline ring)
        {
            for (float t = 0; t < .35f; t += Time.unscaledDeltaTime)
            {
                marker.localScale = Vector3.one * (.7f + 2 * t);
                ring.color = new Color(.6f, .6f, .6f, 1 - t / .35f);
                yield return null;
            }
            Destroy(marker.gameObject);
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (!InputBlocked && keyboard != null)
            {
                if (keyboard.tabKey.wasPressedThisFrame) Toggle();
                else if (IsOpen && library && library.IsOpen && keyboard.escapeKey.wasPressedThisFrame)
                    library.Show(false);
            }
            if (IsOpen || !history || !history.IsVisible)
                progress = Mathf.MoveTowards(progress, IsOpen ? 1 : 0,
                slideDuration > 0 ? Time.unscaledDeltaTime / slideDuration : 1);
            ApplyVisuals();
        }

        void ApplyVisuals()
        {
            if (!panel) return;
            float eased = Mathf.SmoothStep(0, 1, progress);
            panel.anchoredPosition = openPosition+Vector2.left*panel.rect.width*(1-eased);
            if (interaction)
            {
                interaction.interactable = IsOpen;
                interaction.blocksRaycasts = IsOpen && !InputBlocked;
                interaction.alpha = progress > 0 ? 1 : 0;
            }
            if (worldInputBlocker) worldInputBlocker.gameObject.SetActive(IsOpen);
        }

        void OnDestroy(){if(worldInputBlocker)worldInputBlocker.onClick.RemoveListener(DismissFromWorld);}
        void OnDisable()
        {
            if(!Application.isPlaying)return;
            if (IsOpen) SetOpen(false);
            progress = 0;
            ApplyVisuals();
        }
    }
}
