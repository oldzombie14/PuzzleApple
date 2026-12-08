using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PuzzleApple.V5
{
    [DefaultExecutionOrder(-310)]
    public sealed class ChapterDrawer : MonoBehaviour
    {
        const float Height = 60f;
        const float SlideSeconds = .18f;
        WorldEntry entry;
        RectTransform tray;
        CanvasGroup interaction;
        CursorLockMode gameplayCursor;
        float progress;
        bool open;

        void Awake() => entry = GetComponent<WorldEntry>();

        bool Available => entry.Entered && !entry.Busy && !entry.ConfirmingExit && !entry.Exiting &&
            !entry.playground.Transitioning && !entry.board.Panel.InputBlocked && !entry.player.CinematicLocked &&
            !entry.chamberLight.Collecting;

        void Update()
        {
            var keyboard = Keyboard.current;
            if (open && (!Available || keyboard != null && keyboard.tabKey.wasPressedThisFrame))
                SetOpen(false);
            else if (keyboard != null && keyboard.equalsKey.wasPressedThisFrame && Available)
            {
                var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
                var field = selected ? selected.GetComponentInParent<InputField>() : null;
                if ((!field || !field.isFocused) && !entry.board.IsDragging)
                    SetOpen(!open);
            }

            if (!tray || !tray.gameObject.activeSelf) return;
            progress = Mathf.MoveTowards(progress, open ? 1 : 0, Time.unscaledDeltaTime / SlideSeconds);
            tray.anchoredPosition = Vector2.up * (Height * (1 - Mathf.SmoothStep(0, 1, progress)));
            if (!open && progress == 0) tray.gameObject.SetActive(false);
        }

        void SetOpen(bool value)
        {
            open = value;
            if (open)
            {
                if (!tray) Build();
                tray.SetAsLastSibling();
                tray.gameObject.SetActive(true);
                gameplayCursor = entry.board.Panel.IsOpen ? CursorLockMode.Locked : Cursor.lockState;
                entry.player.PointerUIActive = true;
                entry.player.RestoreGameplayCursor();
            }
            else
            {
                entry.player.PointerUIActive = entry.ConfirmingExit;
                if (Available) Cursor.lockState = entry.board.Panel.IsOpen ? CursorLockMode.None : gameplayCursor;
                entry.player.SuppressInteractionThisFrame();
            }
            interaction.interactable = interaction.blocksRaycasts = open;
        }

        void Build()
        {
            var background = new GameObject("Chapter drawer", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            tray = (RectTransform)background.transform;
            tray.SetParent(entry.blackBackground.transform.parent, false);
            tray.anchorMin = tray.anchorMax = tray.pivot = new Vector2(.5f, 1);
            tray.sizeDelta = new Vector2(456, Height);
            tray.anchoredPosition = Vector2.up * Height;
            background.GetComponent<Image>().color = new Color(.075f, .075f, .075f, .96f);
            interaction = background.GetComponent<CanvasGroup>();
            AddChoice("Playground", 0, ChapterStart.Playground);
            AddChoice("Chapter I", 1, ChapterStart.ChapterI);
            AddChoice("Chapter II", 2, ChapterStart.ChapterII);
        }

        void AddChoice(string label, int column, ChapterStart destination)
        {
            var choice = new GameObject(label, typeof(RectTransform), typeof(Text), typeof(Button));
            var rect = (RectTransform)choice.transform;
            rect.SetParent(tray, false);
            rect.anchorMin = new Vector2(column / 3f, 0);
            rect.anchorMax = new Vector2((column + 1) / 3f, 1);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var text = choice.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 23;
            text.alignment = TextAnchor.MiddleCenter;
            text.text = label;
            var button = choice.GetComponent<Button>();
            button.targetGraphic = text;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            colors.normalColor = new Color(.78f, .78f, .78f);
            colors.highlightedColor = Color.white;
            button.colors = colors;
            button.onClick.AddListener(() => {
                if (!open || !Available) return;
                SetOpen(false);
                entry.RestartAtChapter(destination);
            });
        }
    }
}
