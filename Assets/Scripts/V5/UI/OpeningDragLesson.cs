using PuzzleApple.V5.Cognition;
using UnityEngine;

namespace PuzzleApple.V5
{
    internal sealed class OpeningDragLesson : MonoBehaviour
    {
        enum Step { FirstDrag, PlaceOn, AddGame, AddOn, Join, Swap, DetachOn, DetachGame, Draft }
        const float SettleSeconds = .8f;
        WordLibrary library;
        WorldEntry entry;
        RectTransform onTile, gameTile;
        DragPrompt prompt;
        Step step = Step.FirstDrag;
        float remaining = 30f, settled;
        CognitionState.Group on, game;
        int onIndex, gameIndex;
        Vector3 freePoint;

        internal void Initialize(WordLibrary owner, WorldEntry world, RectTransform onSymbol, RectTransform gameSymbol)
        {
            library = owner;
            entry = world;
            onTile = onSymbol;
            gameTile = gameSymbol;
            owner.board.DragPlaced += OnDrop;
            owner.board.State.Changed += OnBoardChanged;
            world.WorldOpenCommandStarted += Finish;
        }

        void OnDrop()
        {
            if (step == Step.FirstDrag)
            {
                step = Step.PlaceOn;
                remaining = 60f;
                OnBoardChanged(CognitionChange.Add);
            }
            Hide();
        }

        internal void MissedDrop()
        {
            if (step == Step.FirstDrag) remaining = 0;
            Hide();
        }

        void OnBoardChanged(CognitionChange change)
        {
            if (step == Step.FirstDrag) return;
            var board = library.board;
            on = game = null;
            CognitionState.Group reverse = null;
            foreach (var g in board.State.Groups)
            {
                var words = g.Words;
                if (words.Count == 2)
                {
                    if (words[0].Meaning == "positive" && words[1].Meaning == "world")
                    {
                        remaining = 0;
                        step = Step.Draft;
                        Hide();
                        return;
                    }
                    if (words[0].Meaning == "world" && words[1].Meaning == "positive") reverse = g;
                }
                if (g.ExecutionLocked) continue;
                for (int i = 0; i < words.Count; i++)
                {
                    if (words[i].Meaning == "positive" && (on == null || !on.Independent))
                    { on = g; onIndex = i; }
                    if (words[i].Meaning == "world" && (game == null || !game.Independent))
                    { game = g; gameIndex = i; }
                }
            }

            if (reverse != null)
            {
                game = on = reverse;
                gameIndex = 0;
                onIndex = 1;
                step = Step.Swap;
            }
            else if (on != null && !on.Independent) step = Step.DetachOn;
            else if (game != null && !game.Independent) step = Step.DetachGame;
            else if (on == null) step = game == null ? Step.PlaceOn : Step.AddOn;
            else step = game == null ? Step.AddGame : Step.Join;
            Hide();
        }

        void Hide()
        {
            settled = 0;
            if (prompt) prompt.Hide();
        }

        void LateUpdate()
        {
            var board = library.board;
            bool ready = board.Panel.FullyOpen && !board.Panel.InputBlocked && !board.IsDragging &&
                !entry.Busy && !entry.ConfirmingExit && !entry.room.Opened && !entry.Exiting;
            float dt = Time.unscaledDeltaTime;
            if (ready && (step == Step.FirstDrag || !library.IsOpen)) remaining -= dt;
            if (!ready || library.IsOpen || step == Step.Draft)
            {
                Hide();
                return;
            }
            if (step != Step.FirstDrag && step != Step.Swap && remaining > SettleSeconds) return;

            RectTransform tile = null;
            Vector3 start = default, end;
            switch (step)
            {
                case Step.FirstDrag:
                    tile = gameTile;
                    end = board.Surface.TransformPoint(board.Surface.rect.center);
                    break;
                case Step.AddGame:
                case Step.AddOn:
                case Step.Join:
                    bool prepend = step == Step.AddOn;
                    var anchor = prepend ? game : on;
                    var moving = step == Step.Join ? game : null;
                    var incoming = board.Catalog.Word(prepend ? "positive" : "world");
                    board.PairCenters(anchor, incoming, prepend, moving, out var anchorCenter, out end);
                    var current = board.WordCenter(anchor, 0);
                    var shift = board.Surface.InverseTransformVector(anchorCenter - current);
                    // At an edge (or beside a third word), make room for the complete row first.
                    if (Mathf.Abs(shift.x) > 1 || Mathf.Abs(shift.y) > 10)
                    { start = current; end = anchorCenter; }
                    else if (moving != null) start = board.WordCenter(moving, gameIndex);
                    else tile = prepend ? onTile : gameTile;
                    break;
                case Step.Swap:
                    start = board.WordCenter(game, gameIndex);
                    end = board.WordCenter(on, onIndex);
                    break;
                default:
                    if (settled == 0) freePoint = board.FreeWordPoint();
                    end = freePoint;
                    if (step == Step.PlaceOn) tile = onTile;
                    else start = step == Step.DetachOn ? board.WordCenter(on, onIndex) : board.WordCenter(game, gameIndex);
                    break;
            }
            if (tile)
            {
                start = tile.TransformPoint(tile.rect.center);
                if (!RectTransformUtility.RectangleContainsScreenPoint(library.Scroll.viewport,
                    RectTransformUtility.WorldToScreenPoint(null, start))) { Hide(); return; }
            }
            settled += dt;
            if (settled < SettleSeconds || (remaining > 0 && step != Step.Swap)) return;
            if (step == Step.Swap) remaining = 0;
            if (!prompt)
            {
                var canvas = (RectTransform)board.Surface.GetComponentInParent<Canvas>().rootCanvas.transform;
                prompt = DragPrompt.Create("Opening drag prompt", canvas, board.punctuation.diameter);
            }
            prompt.Show(start, end);
        }

        void Finish()
        {
            enabled = false;
            Hide();
            Destroy(this);
        }

        void OnDestroy()
        {
            if (library && library.board)
            {
                library.board.DragPlaced -= OnDrop;
                library.board.State.Changed -= OnBoardChanged;
            }
            if (entry) entry.WorldOpenCommandStarted -= Finish;
            if (prompt) Destroy(prompt.gameObject);
        }
    }
}
