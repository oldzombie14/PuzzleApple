using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PuzzleApple.V5.Cognition
{
    [DefaultExecutionOrder(-100)]
    public sealed class CognitionBoard : MonoBehaviour
    {
        [SerializeField] GameplayPanel panel;
        [SerializeField] CognitionCatalog catalog;
        [SerializeField] Font chalkFont;
        [Header("UI templates")]
        [SerializeField] CenteredSymbolImage wordPrefab;
        [SerializeField] RectTransform groupPrefab;
        [SerializeField] CognitionChalkStroke strokePrefab;
        [SerializeField, Min(10)] float snapDistance = 38;
        [SerializeField, Min(12)] float wordGap = 18;
        [SerializeField, Range(0, 20)] float wordFloatAmplitude = 8;
        [Header("Experimental punctuation")]
        public bool requirePeriod;
        public PeriodStyle punctuation=new PeriodStyle();
        PeriodTray periods;
        public bool PreviewMirrorCopy {get;private set;}
        public bool PreviewMirrorMove {get;private set;}
        public CognitionState State { get; private set; }
        public event System.Action DragPlaced;
        public CognitionCatalog Catalog => catalog;
        public GameplayPanel Panel => panel;
        public Font ChalkFont => chalkFont;
        [SerializeField] RectTransform surface;
        public RectTransform Surface => surface;
        internal SentenceSelection Selection { get; private set; }
        internal bool DraggingSelection => selectionDrags.Count > 0;
        public bool IsDragging => drag != null || DraggingSelection || periods && periods.Dragging;
        internal string DraggedWorldWord => drag?.WorldWord;
        public RectTransform GroupRect(int id) => views.TryGetValue(id, out var view) ? view.Root : null;
        internal float PeriodVisibility(int id)=>views.TryGetValue(id,out var v)?Mathf.Clamp01(v.Fade.alpha/(v.Conflicted?ConflictAlpha:1)):0;
        internal void DelayRetryPrompt(int id,float seconds){if(periods)periods.DelayPrompt(id,seconds);}
        internal void SetResponseOpacity(int id,float opacity)
        {
            if(!views.TryGetValue(id,out var view))return;
            // Keep the spoken period, selection and removal fades independent of word tone.
            float wordAlpha=view.Conflicted?1:opacity;
            foreach(var word in view.Words)word.canvasRenderer.SetAlpha(wordAlpha);
        }
        public void PauseSentence(int id){if(State.Find(id)?.ExecutionLocked==true)return;CancelDrag();State.Unsay(id);}
        public void SetSentenceOpacity(int id,float opacity)
        {
            if (!views.TryGetValue(id,out var view)) return;
            view.Fade.alpha = opacity * (view.Conflicted ? ConflictAlpha : 1);
            view.Fade.blocksRaycasts = opacity >= 1;
        }
        public Rect GroupContentBounds(int id, bool fitToInkHeight = false)
        {
            if (!views.TryGetValue(id, out var view)) return default;
            var rect = view.Root.rect;
            var bounds=new Rect(rect.xMin+view.InkStart,rect.yMin,view.InkEnd-view.InkStart,rect.height);
            if (fitToInkHeight)
            {
                bounds.yMin = view.InkBottom;
                bounds.yMax = view.InkTop;
            }
            if(State.RequirePeriod && !view.Group.Independent){
                var point=view.Root.InverseTransformPoint(PeriodEnd(id));
                float radius=punctuation.diameter*.5f*view.FontScale;
                bounds.xMax=point.x+radius;
                bounds.yMin=Mathf.Min(bounds.yMin,point.y-radius);
                bounds.yMax=Mathf.Max(bounds.yMax,point.y+radius);
            }
            return bounds;
        }
        internal const float HeldRippleExpansion = .55f;
        internal Rect WordInkBounds(int id, int index) => views[id].Ink[index];
        public static Rect RippleBounds(Rect bounds, float expansion = 0)
        {
            var padding = Vector2.Lerp(new Vector2(4, 2), new Vector2(45, 35), expansion);
            return Rect.MinMaxRect(bounds.xMin-padding.x, bounds.yMin-padding.y,
                bounds.xMax+padding.x, bounds.yMax+padding.y);
        }
        public void RemoveToken(int groupId,int wordId,bool whole=false)
        {
            if (State.Find(groupId)?.ExecutionLocked == true) return;
            CancelDrag();
            if (views.TryGetValue(groupId, out var view))
                foreach (var word in view.Words)
                    if (whole || view.Group.Independent || word.GetComponent<CognitionDragHandle>().WordId == wordId)
                        BeginRemovalEffect(word, view.Fade.alpha);
            State.ReturnToLibrary(groupId,wordId,whole);
        }
        internal void RemoveSelectedWords()
        {
            CancelDrag();
            foreach (var view in views.Values)
            {
                if (view.Group.ExecutionLocked) continue;
                for (int i = 0; i < view.Words.Count; i++)
                    if (Selection.Contains(view.Group.Words[i].Id))
                        BeginRemovalEffect(view.Words[i], view.Fade.alpha);
            }
            State.EditSelectedWords(Selection.WordIds, remove: true);
        }
        internal bool TryRemovePeriodAt(PointerEventData e) => periods && periods.TryRemoveAtInk(e);
        sealed class RemovedWord
        {
            public MaskableGraphic Image;
            public Material Material;
            public Vector3 Position;
            public float Started;
        }
        readonly List<RemovedWord> removedWords = new List<RemovedWord>();
        Shader removalShader;
        internal const float RemovalDuration = .6f;
        static readonly int DissolveProgress = Shader.PropertyToID("_Progress");
        internal void BeginRemovalEffect(MaskableGraphic source, float opacity)
        {
            if (!removalShader) removalShader = Resources.Load<Shader>("V5SymbolDissolve");
            if (!removalShader) return;
            // Erode one intact glyph using broad, soft regions rather than moving cutouts.
            MaskableGraphic image;
            Vector2 inkSize;
            if(source is PeriodGlyph period){
                var dot=new GameObject("Dissolving period",typeof(RectTransform),typeof(PeriodGlyph)).GetComponent<PeriodGlyph>();
                dot.diameter=period.diameter;dot.ring=period.ring;
                image=dot;inkSize=Vector2.one*period.diameter;
            }else{
                var symbol=(Image)source;
                var copy=new GameObject("Dissolving word",typeof(RectTransform),typeof(CenteredSymbolImage)).GetComponent<CenteredSymbolImage>();
                copy.sprite=symbol.sprite;copy.preserveAspect=symbol.preserveAspect;
                image=copy;inkSize=SymbolUI.InkRect(symbol).size;
            }
            var rect = image.rectTransform;
            var original = source.rectTransform;
            rect.SetParent(original, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = original.rect.size;
            rect.anchoredPosition = Vector2.zero;
            rect.SetParent(Surface, true);
            image.raycastTarget = false;
            var color = source.color;
            color.a *= opacity;
            image.color = color;
            var material = new Material(removalShader);
            material.SetVector("_InkSize", new Vector4(Mathf.Max(1, inkSize.x), Mathf.Max(1, inkSize.y), 0, 0));
            material.SetFloat("_Seed", Mathf.Repeat(source.GetInstanceID() * .618034f, 97));
            image.material = material;
            removedWords.Add(new RemovedWord { Image = image, Material = material,
                Position = rect.localPosition, Started = Time.unscaledTime });
        }
        void UpdateRemovalEffects()
        {
            for (int i = removedWords.Count - 1; i >= 0; i--)
            {
                var word = removedWords[i];
                float t = Mathf.Clamp01((Time.unscaledTime - word.Started) / RemovalDuration);
                if (!word.Image || t >= 1)
                {
                    DisposeRemovedWord(word);
                    removedWords.RemoveAt(i);
                    continue;
                }
                float progress = t * t * (3 - 2 * t);
                word.Image.rectTransform.localPosition = word.Position + Vector3.up * (2 * progress);
                word.Material.SetFloat(DissolveProgress, progress);
                // A parent Mask may provide a stencil-derived rendering material.
                word.Image.materialForRendering.SetFloat(DissolveProgress, progress);
            }
        }
        void DisposeRemovedWord(RemovedWord word)
        {
            if (word.Image) Destroy(word.Image.gameObject);
            if (word.Material) Destroy(word.Material);
        }
        void ClearRemovalEffects()
        {
            foreach (var word in removedWords) DisposeRemovedWord(word);
            removedWords.Clear();
        }
        void OnDisable() { ClearRemovalEffects(); }
        public void PlaceGroup(int id, Vector2 screen)
        {
            if (!views.TryGetValue(id, out var v)) return;
            centerFirstWord = false;
            v.Position = v.DisplayPosition = Clamp(ScreenToBoard(screen), v.Width, v.Height); Place(v);
        }
        public void PlaceAcquiredSentence(int id)
        {
            if (!views.TryGetValue(id, out var v)) return;
            centerFirstWord = false;
            float top = Mathf.Min(Mathf.Max(8, Surface.rect.height - v.Height - 8),
                Mathf.Max(WordHeight + 16, Surface.rect.height * .12f));
            var centre = new Vector2(Surface.rect.width * .5f - v.TextCenterX,
                Surface.rect.height * .5f - v.TextCenterY);
            v.Position = v.DisplayPosition = FindFree(v, centre, top);
            Place(v);
        }

        sealed class View
        {
            public CognitionState.Group Group;
            public RectTransform Root, Mask;
            public RectTransform NewScratch;
            public float ScratchWidth;
            public CanvasGroup Fade;
            public readonly List<Image> Words = new List<Image>();
            public readonly List<Rect> Ink = new List<Rect>();
            public readonly List<float> Offsets = new List<float>();
            public readonly List<float> Widths = new List<float>();
            public Vector2 Position, DisplayPosition;
            public float Width, Height, AnimationStart;
            public int Scratches;
            public bool Recognized;
            public bool Conflicted, Spoken;
            public string Signature;
            public float FontScale = 1;
            public float TextCenterY;
            public float TextCenterX;
            public float TextStart, TextEnd;
            public float InkStart, InkEnd;
            public float InkBottom, InkTop;
            public bool FloatIndependently = true;
        }
        sealed class Drag
        {
            public string WorldWord;
            public int GroupId, WordId;
            public bool Whole, WasIndependent;
            public SnapRun Run;
            public Vector2 Point, GrabOffset;
            public RectTransform Ghost;
            public Image FadedWord;
            public CanvasGroup FadedGroup;
            public float OriginalAlpha;
            public Color OriginalColor;
        }
        sealed class SnapRun
        {
            public readonly int First;
            public readonly List<CognitionState.Word> Words;
            public readonly float TextStart, TextEnd, InkStart, InkEnd;

            public SnapRun(View source, int first, int count, bool whole)
            {
                First = first;
                Words = source.Group.words.GetRange(first, count);
                int last = first + count - 1;
                float origin = whole ? 0 : source.Offsets[first];
                TextStart = source.Offsets[first] - origin;
                TextEnd = source.Offsets[last] + source.Widths[last] - origin;
                InkStart = source.Ink[first].xMin - origin;
                InkEnd = source.Ink[last].xMax - origin;
            }
        }
        readonly Dictionary<int, View> views = new Dictionary<int, View>();
        Drag drag;
        readonly List<Drag> selectionDrags = new List<Drag>();
        Drag LeadDrag => drag ?? (DraggingSelection ? selectionDrags[0] : null);
        Vector2 selectionStart;
        int snapTargetId = -1;
        bool snapBefore;
        [SerializeField] CognitionSnapDot snapHint;
        float wordSize => wordPrefab.rectTransform.rect.width;
        float WordHeight => wordPrefab.rectTransform.rect.height;
        internal const float ConflictAlpha = .16f;
        public void ClearWorkspace(){CancelDrag();State.ClearWorkspace();}
        Color ChalkColor => wordPrefab.color;
        Vector2 lastSurfaceSize;
        [SerializeField] RectTransform dragLayer;
        bool centerFirstWord;

        void Awake()
        {
            if (!panel) panel = GetComponent<GameplayPanel>();
            if (!chalkFont) chalkFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            State = new CognitionState(catalog,requirePeriod);
        }
        void Start()
        {
            snapHint.gameObject.SetActive(false);
            if(State.RequirePeriod){periods=gameObject.AddComponent<PeriodTray>();periods.Initialize(this,dragLayer,ChalkColor);}
            Selection = SentenceSelection.Create(this);
            State.Changed += Refresh;
            panel.OpenChanged.AddListener(OnPanelChanged);
            lastSurfaceSize = Surface.rect.size;
            Refresh(CognitionChange.Add);
        }
        void OnDestroy()
        {
            ClearRemovalEffects();
            if (State != null) State.Changed -= Refresh;
            if (panel) panel.OpenChanged.RemoveListener(OnPanelChanged);
        }
        void OnPanelChanged(bool open) { if (!open) { Selection?.Clear(); CancelDrag(); ClearRemovalEffects(); } }
        internal float PeriodScale(int id)=>views[id].FontScale;
        internal Vector3 WordCenter(CognitionState.Group group, int index)
        {
            var word = views[group.Id].Words[index];
            return word.rectTransform.TransformPoint(SymbolUI.InkRect(word).center);
        }
        internal void PairCenters(CognitionState.Group anchor, WordDefinition incoming, bool before,
            CognitionState.Group moving, out Vector3 anchorCenter, out Vector3 incomingCenter)
        {
            var v = views[anchor.Id];
            float anchorWidth = SymbolUI.Width(anchor.Words[0].Definition, wordSize);
            float wordWidth = SymbolUI.Width(incoming, wordSize);
            float total = anchorWidth + wordGap + wordWidth;
            if (State.RequirePeriod) total += wordGap + wordSize;
            float scale = Mathf.Min(1, (Surface.rect.width - 8) / total);
            float anchorOffset = before ? (wordWidth + wordGap) * scale : 0;
            var wanted = new Vector2(v.Root.anchoredPosition.x - anchorOffset, -v.Root.anchoredPosition.y);
            var origin = FindFree(total * scale, WordHeight * scale, wanted, 8, v,
                moving != null ? views[moving.Id] : null);
            float y = -origin.y - WordHeight * scale * .5f;
            anchorCenter = Surface.TransformPoint(new Vector2(origin.x + anchorOffset + anchorWidth * scale * .5f, y));
            float incomingOffset = before ? 0 : (anchorWidth + wordGap) * scale;
            incomingCenter = Surface.TransformPoint(new Vector2(origin.x + incomingOffset + wordWidth * scale * .5f, y));
        }
        internal Vector3 FreeWordPoint()
        {
            var size = Surface.rect.size;
            var center = size * .5f;
            var point = NearestFree(center, new Vector2(wordSize, WordHeight) * .5f,
                size - new Vector2(wordSize, WordHeight) * .5f, p =>
                {
                    foreach (var v in views.Values)
                    {
                        var bounds = Bounds(v);
                        bounds.xMin -= snapDistance + wordSize * .5f;
                        bounds.xMax += snapDistance + wordSize * .5f;
                        bounds.yMin -= WordHeight;
                        bounds.yMax += WordHeight;
                        if (bounds.Contains(p)) return false;
                    }
                    return true;
                });
            return Surface.TransformPoint(new Vector2(point.x, -point.y));
        }
        public Vector3 PeriodEnd(int id)
        {
            var v=views[id];
            return v.Root.TransformPoint(new Vector3(v.Root.rect.xMin+v.TextEnd+(wordGap+punctuation.diameter*.5f)*v.FontScale,
                v.InkBottom+punctuation.diameter*.5f*v.FontScale,0));
        }
        bool Dim(CognitionState.Group g)=>g.Conflicted || (State.RequirePeriod && !g.Independent && !g.Spoken);
        bool CanFit(IEnumerable<CognitionState.Word> words)
        {
            var tokens = words.ToArray();
            if (tokens.Length > 12) return false;
            float width = tokens.Sum(w => SymbolUI.Width(w.Definition, wordSize))
                + Mathf.Max(0, tokens.Length - 1) * wordGap;
            return width <= (Surface ? Surface.rect.width : 590) * 1.65f;
        }

        void Refresh(CognitionChange kind)
        {
            if (!Surface) return;
            var previous = views.Values.ToArray();
            if (State.Groups.Count != 1) centerFirstWord = false;
            else if (previous.Length == 0 && State.Groups[0].Independent) centerFirstWord = true;
            var wordPositions = new Dictionary<int, Vector2>();
            foreach (var v in previous)
                for (int i = 0; i < v.Words.Count; i++)
                {
                    // Word IDs are stored on the view, because the model has already committed.
                    var handle = v.Words[i].GetComponent<CognitionDragHandle>();
                    wordPositions[handle.WordId] = new Vector2(v.Root.anchoredPosition.x,
                        -v.Root.anchoredPosition.y) + new Vector2(v.Offsets[i], 0);
                }
            var next = new Dictionary<int, View>();
            foreach (var group in State.Groups)
            {
                views.TryGetValue(group.Id, out var old);
                string signature = string.Join(" ", group.Words.Select(w => w.Id));
                bool changed = old == null || old.Signature != signature || old.Recognized != group.Recognized || old.Conflicted != Dim(group) || old.Spoken!=group.Spoken || State.RequirePeriod && old.Scratches!=group.RejectedAttempts;
                if (!changed) { next[group.Id] = old; continue; }
                Vector2 position = old != null ? old.Position : wordPositions.TryGetValue(group.Words[0].Id, out var p) ? p : NewPosition(next.Count);
                int scratches = State.RequirePeriod ? group.RejectedAttempts : group.Independent || group.Recognized ? 0 : (old != null ? old.Scratches : 0) + 1;
                var view = BuildView(group, position, scratches, signature);
                bool leftByJoin = kind == CognitionChange.Join && (old == null || group.Words.Count < old.Words.Count);
                if ((kind == CognitionChange.Split || kind == CognitionChange.Completed || leftByJoin) &&
                    wordPositions.TryGetValue(group.Words[0].Id, out var firstPosition))
                {
                    // Keep the first remaining glyph in place when its sentence indent disappears.
                    view.FloatIndependently = false;
                    view.Position = view.DisplayPosition = firstPosition - new Vector2(view.Offsets[0], 0);
                    Place(view);
                }
                else if (old != null) view.FloatIndependently = old.FloatIndependently;
                next[group.Id] = view;
            }
            bool Rebuilt(Drag d) => !next.TryGetValue(d.GroupId, out var moving) || views[d.GroupId] != moving;
            if ((drag != null && Rebuilt(drag)) || selectionDrags.Exists(Rebuilt))
                CancelDrag();
            foreach (var old in previous)
                if (!next.TryGetValue(old.Group.Id, out var same) || same != old)
                { old.Root.name = "Retired group"; old.Root.gameObject.SetActive(false); Destroy(old.Root.gameObject); }
            if (Selection.Count > 0) Selection.WordIds.RemoveWhere(id => State.Owning(id) == null);
            views.Clear(); foreach (var pair in next) views.Add(pair.Key, pair.Value);
            if (centerFirstWord)
            {
                var first = views.Values.Single();
                first.Position = first.DisplayPosition = new Vector2(Surface.rect.width * .5f - first.TextCenterX,
                    Surface.rect.height * .5f - first.TextCenterY);
                Place(first);
            }
            foreach (var v in views.Values) v.Position = Clamp(v.Position, v.Width, v.Height);
            if (kind == CognitionChange.Add)
                foreach (var v in views.Values) v.Position = FindFree(v, v.Position);
            if(periods)periods.Refresh();
            if (snapHint) snapHint.transform.SetAsLastSibling();
        }
        View BuildView(CognitionState.Group group, Vector2 position, int scratches, string signature)
        {
            var v = new View { Group = group, Position = position, DisplayPosition = position,
                Scratches = scratches, AnimationStart = Time.unscaledTime,
                Recognized = group.Recognized, Conflicted = Dim(group), Spoken=group.Spoken, Signature = signature };
            v.Root = Instantiate(groupPrefab,Surface);v.Root.name="Group "+group.Id;
            v.Fade = v.Root.GetComponent<CanvasGroup>();
            v.Fade.alpha = v.Conflicted ? ConflictAlpha : 1;
            v.Mask = (RectTransform)v.Root.Find("Chalk reveal");
            float textStart = 0;
            float x = textStart;
            foreach (var word in group.Words)
            {
                var text = Instantiate(wordPrefab,v.Mask);text.name="Word "+word.Id;text.sprite=word.Definition.Symbol;
                if(group.Spoken && group.Recognized)text.color=Color.white;
                float width = SymbolUI.Width(word.Definition, wordSize);
                v.Words.Add(text); v.Offsets.Add(x); v.Widths.Add(width);
                CognitionUI.Place(text.rectTransform, x, 0, width, WordHeight);
                text.GetComponent<CognitionDragHandle>().Initialize(this, group.Id, word.Id, false);
                text.GetComponent<WordNoteTarget>().WordId=word.Definition.Id;
                x += width + wordGap;
            }
            float textEnd = x - wordGap;
            x = textEnd+(State.RequirePeriod && !group.Independent?wordGap+wordSize:0);
            v.FontScale = Mathf.Min(1, (Surface.rect.width - 8) / Mathf.Max(1, x));
            v.Width = x * v.FontScale; v.Height = WordHeight * v.FontScale;
            v.Mask.localScale = Vector3.one * v.FontScale;
            v.Mask.sizeDelta = new Vector2(x, WordHeight);
            v.Root.sizeDelta = new Vector2(v.Width, v.Height);
            // All symbols share the same row center; width comes from sprite aspect, not English spelling.
            float textCenter = WordHeight*.5f;
            v.TextCenterY = textCenter * v.FontScale;
            v.TextStart = textStart * v.FontScale;
            v.TextEnd = textEnd * v.FontScale;
            v.InkStart = (v.Offsets[0] + SymbolUI.InkRect(v.Words[0]).xMin) * v.FontScale;
            v.InkEnd = (v.Offsets[v.Offsets.Count - 1] + SymbolUI.InkRect(v.Words[v.Words.Count - 1]).xMax) * v.FontScale;
            v.TextCenterX = (v.InkStart + v.InkEnd) * .5f;
            foreach (var word in v.Words)
            {
                var ink = SymbolUI.InkRect(word);
                Vector2 min = v.Root.InverseTransformPoint(word.rectTransform.TransformPoint(ink.min));
                Vector2 max = v.Root.InverseTransformPoint(word.rectTransform.TransformPoint(ink.max));
                v.Ink.Add(Rect.MinMaxRect(min.x, min.y, max.x, max.y));
            }
            v.InkBottom = v.Ink.Min(ink => ink.yMin);
            v.InkTop = v.Ink.Max(ink => ink.yMax);
            for (int i = 0; i < v.Offsets.Count; i++) { v.Offsets[i] *= v.FontScale; v.Widths[i] *= v.FontScale; }
            // Preserve additional scratches; each has a slightly different slope and placement.
            for (int i = 0; i < scratches; i++)
            {
                var line = Instantiate(strokePrefab,v.Mask);line.name="Scratch "+i;
                line.Seed = group.Id * 19 + i * 31;
                float offset = i == 0 ? 0 : ((i + 1) / 2 % 3 + 1) * (i % 2 == 0 ? 1 : -1);
                float angle = i == 0 ? 0 : (i % 2 == 0 ? .6f : -.6f);
                float strokeWidth = (State.RequirePeriod && group.Spoken
                    ? textEnd+wordGap+punctuation.diameter : textEnd-6)-textStart;
                float centerCorrection = Mathf.Sin(angle * Mathf.Deg2Rad) * strokeWidth * .5f;
                float strokeHeight=strokePrefab.rectTransform.rect.height;
                CognitionUI.Place(line.rectTransform, textStart + 1, textCenter + offset - strokeHeight*.5f + centerCorrection, strokeWidth, strokeHeight);
                line.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
                if (i == scratches - 1) { v.NewScratch = line.rectTransform; v.ScratchWidth = strokeWidth; }
            }
            Place(v);
            return v;
        }
        Vector2 NewPosition(int count) => new Vector2(18 + (count % 2) * 55, 24 + (count % 7) * 82);
        public void SetPeriodMode(bool enabled)
        {
            requirePeriod=enabled;
            if(State.RequirePeriod==enabled)return;
            CancelDrag();
            if(enabled){periods=gameObject.AddComponent<PeriodTray>();periods.Initialize(this,dragLayer,ChalkColor);}
            else if(periods){periods.Remove();Destroy(periods);periods=null;}
            foreach(var view in views.Values)view.Signature="mode changed";
            State.SetPeriodMode(enabled);
        }
        void Update()
        {
            if(State.RequirePeriod!=requirePeriod)SetPeriodMode(requirePeriod);
            UpdateRemovalEffects();
            if (!Surface) return;
            if ((lastSurfaceSize - Surface.rect.size).sqrMagnitude > 1 && drag == null && !DraggingSelection)
            {
                lastSurfaceSize = Surface.rect.size;
                // Rebuild sizing while preserving model identities and positions.
                foreach (var v in views.Values) v.Signature = "resize";
                Refresh(CognitionChange.Layout);
            }
            foreach (var v in views.Values)
            {
                v.Position = Clamp(v.Position, v.Width, v.Height);
                v.DisplayPosition = Vector2.Lerp(v.DisplayPosition, v.Position, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 13));
                Place(v);
                float elapsed = Time.unscaledTime - v.AnimationStart;
                if (v.NewScratch) v.NewScratch.sizeDelta = new Vector2(v.ScratchWidth * Mathf.Clamp01(elapsed/.24f),4);
                v.Mask.sizeDelta = new Vector2(v.Width / v.FontScale, WordHeight);
            }
            if (LeadDrag is Drag moving && (drag != null || moving.Run != null)) UpdateDragPreview(moving);
        }
        float FloatOffset(View v)
        {
            return v.FloatIndependently && v.Group.Independent && v.Group.Id != snapTargetId && (drag == null || drag.GroupId != v.Group.Id)
                ? Mathf.Sin(Time.unscaledTime * 1.25f + v.Group.Id * 1.73f) * wordFloatAmplitude : 0;
        }
        void Place(View v) => v.Root.anchoredPosition = new Vector2(v.DisplayPosition.x, -v.DisplayPosition.y + FloatOffset(v));
        Vector2 Clamp(Vector2 p, float width, float height) => new Vector2(
            Mathf.Clamp(p.x, 4, Mathf.Max(4, Surface.rect.width - width - 4)),
            Mathf.Clamp(p.y, 8, Mathf.Max(8, Surface.rect.height - height - 8)));
        Rect Bounds(View v, bool displayed = false)
        { var p = displayed ? v.DisplayPosition : v.Position; return new Rect(p, new Vector2(v.Width,v.Height)); }
        Vector2 FindFree(View moving, Vector2 wanted, float minimumY = 8)
            => FindFree(moving.Width, moving.Height, wanted, minimumY, moving, null);

        Vector2 FindFree(float width, float height, Vector2 wanted, float minimumY, View ignore, View other)
        {
            wanted = Clamp(wanted, width, height);
            wanted.y = Mathf.Max(minimumY, wanted.y);
            bool Free(Vector2 p)
            {
                var rect = new Rect(p - new Vector2(9, 10), new Vector2(width + 18, height + 20));
                foreach (var v in views.Values)
                    if (v != ignore && v != other && rect.Overlaps(Bounds(v))) return false;
                return true;
            }
            return NearestFree(wanted, new Vector2(4, minimumY),
                Surface.rect.size - new Vector2(width + 4, height + 8), Free);
        }
        static Vector2 NearestFree(Vector2 wanted, Vector2 min, Vector2 max, System.Func<Vector2, bool> free)
        {
            if (free(wanted)) return wanted;
            // Choose the nearest vacant patch, then animate there to show repulsion.
            Vector2 best = wanted; float distance = float.MaxValue;
            for (float y = min.y; y <= max.y; y += 18)
                for (float x = min.x; x <= max.x; x += 18)
                {
                    var candidate = new Vector2(x,y); float d = (candidate-wanted).sqrMagnitude;
                    if (d < distance && free(candidate)) { distance = d; best = candidate; }
                }
            return best;
        }
        public Vector2 ScreenToBoard(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Surface, screen, null, out var local);
            return new Vector2(local.x, -local.y);
        }
        public void BeginDrag(int groupId, int wordId, bool whole, Vector2 screen,bool fromLibrary=false)
        {
            if (!panel.IsOpen || panel.InputBlocked || IsDragging || !views.TryGetValue(groupId, out var v)) return;
            if (v.Group.ExecutionLocked && !whole) return;
            centerFirstWord = false;
            int index = whole ? 0 : v.Group.Words.ToList().FindIndex(w => w.Id == wordId);
            if (index < 0) return;
            dragLayer.SetAsLastSibling();
            drag = MakeDrag(v, index, whole, ScreenToBoard(screen), fromLibrary);
            drag.Run = new SnapRun(v, index, whole ? v.Group.Words.Count : 1, whole);
            if(!whole || v.Group.Independent)drag.WorldWord=v.Group.Words[index].Meaning;
            drag.WordId = wordId;
            MoveDrag(screen);
        }
        internal void BeginSelectionDrag(Vector2 screen)
        {
            if (!panel.IsOpen || panel.InputBlocked || IsDragging) return;
            centerFirstWord = false;
            selectionStart = ScreenToBoard(screen);
            dragLayer.SetAsLastSibling();
            foreach (var v in views.Values)
            {
                if (v.Group.Words.All(w => Selection.Contains(w.Id)))
                {
                    var part = MakeDrag(v, 0, true, selectionStart);
                    if (periods) periods.AddSelectionPreview(v.Group.Id, part.Ghost);
                    selectionDrags.Add(part);
                }
                else if (!v.Group.ExecutionLocked)
                {
                    for (int i = 0; i < v.Words.Count; i++)
                        if (Selection.Contains(v.Group.Words[i].Id))
                            selectionDrags.Add(MakeDrag(v, i, false, selectionStart));
                }
            }
            if (!DraggingSelection) return;
            var lead = selectionDrags[0];
            var source = views[lead.GroupId];
            int start = source.Group.words.FindIndex(w => w.Id == lead.WordId);
            int count = Selection.Count;
            // Count the entire selection so words in another row (even a locked one) prevent snapping.
            if (!source.Group.ExecutionLocked && start + count <= source.Words.Count &&
                source.Group.Words.Skip(start).Take(count).All(w => Selection.Contains(w.Id)))
                lead.Run = new SnapRun(source, start, count, lead.Whole);
            MoveDrag(screen);
        }
        Drag MakeDrag(View v, int index, bool whole, Vector2 point, bool fromLibrary = false)
        {
            var origin = new Vector2(v.Root.anchoredPosition.x, -v.Root.anchoredPosition.y)
                + new Vector2(whole ? 0 : v.Offsets[index], 0);
            RectTransform ghost;
            if (whole)
            {
                ghost = Instantiate(v.Root, dragLayer);
                ghost.name = "Dragging chalk";
                var fade = ghost.GetComponent<CanvasGroup>(); fade.alpha = v.Conflicted ? ConflictAlpha : 1; fade.blocksRaycasts = false;
                foreach (var handle in ghost.GetComponentsInChildren<CognitionDragHandle>()) Destroy(handle);
                ((RectTransform)ghost.GetChild(0)).sizeDelta = new Vector2(v.Width / v.FontScale,WordHeight);
            }
            else
            {
                var text = Instantiate(wordPrefab,dragLayer);text.name="Dragging chalk";text.sprite=v.Group.Words[index].Definition.Symbol;text.raycastTarget=false;
                Destroy(text.GetComponent<CognitionDragHandle>());Destroy(text.GetComponent<WordNoteTarget>());
                text.color = new Color(ChalkColor.r, ChalkColor.g, ChalkColor.b, v.Conflicted ? ConflictAlpha : 1);
                ghost = text.rectTransform;
                ghost.localScale = Vector3.one * v.FontScale;
                ghost.sizeDelta = new Vector2(v.Widths[index] / v.FontScale, WordHeight);
            }
            var part = new Drag { GroupId = v.Group.Id, WordId = v.Group.Words[index].Id, Whole = whole, WasIndependent = v.Group.Independent,
                Point = point, GrabOffset = fromLibrary ? new Vector2(v.TextCenterX,v.TextCenterY) : point - origin, Ghost = ghost };
            if (whole || v.Group.Independent)
            {
                part.FadedGroup = v.Fade;
                part.OriginalAlpha = v.Fade.alpha;
                v.Fade.alpha = fromLibrary ? 0 : .2f * part.OriginalAlpha;
            }
            else
            {
                part.FadedWord = v.Words[index];
                part.OriginalColor = part.FadedWord.color;
                var dim = part.OriginalColor;
                dim.a *= .2f;
                part.FadedWord.color = dim;
            }
            return part;
        }
        public void MoveDrag(Vector2 screen)
        {
            var moving = LeadDrag;
            if (moving == null) return;
            moving.Point = ScreenToBoard(screen);
            UpdateDragPreview(moving);
        }
        void UpdateDragPreview(Drag moving)
        {
            var pos = moving.Point - moving.GrabOffset;
            var run = moving.Run;
            var target = SnapTarget(moving, out snapBefore);
            var source = views[moving.GroupId];
            float scaleRatio = 1;
            if(target!=null && target.FloatIndependently){
                target.Position=target.DisplayPosition=new Vector2(target.Root.anchoredPosition.x,-target.Root.anchoredPosition.y);
                target.FloatIndependently=false;
            }
            snapTargetId = target != null ? target.Group.Id : -1;
            PreviewMirrorCopy=PreviewMirrorMove=false;
            if(target!=null && target.Group.Independent && run.Words.Count == 1){
                string first = (snapBefore ? run.Words[0] : target.Group.Words[0]).Meaning;
                string last = (snapBefore ? target.Group.Words[0] : run.Words[0]).Meaning;
                PreviewMirrorCopy=first=="mirror" && last=="mirror";
                PreviewMirrorMove=first=="mirror" && last=="move";
            }
            snapHint.gameObject.SetActive(target != null);
            if (target != null)
            {
                float gap = wordGap * target.FontScale;
                scaleRatio = target.FontScale / source.FontScale;
                float targetX = target.Root.anchoredPosition.x;
                float targetY = -target.Root.anchoredPosition.y;
                // Reserve the insertion gap before placing the dragged word. The dot never sits under its glyphs.
                float targetStart = targetX + target.TextStart;
                pos.x = snapBefore ? targetStart - run.TextEnd * scaleRatio - gap
                    : targetX + target.TextEnd + gap - run.TextStart * scaleRatio;
                // Align visible letter centers, not padded text rectangles (I and move differ markedly).
                pos.y = targetY + target.TextCenterY - source.TextCenterY * scaleRatio;
                float dotSize = 6 * target.FontScale;
                float leftInk = snapBefore ? pos.x + run.InkEnd * scaleRatio : targetX + target.InkEnd;
                float rightInk = snapBefore ? targetX + target.InkStart : pos.x + run.InkStart * scaleRatio;
                float dotX = (leftInk + rightInk) * .5f;
                CognitionUI.Place(snapHint.rectTransform, dotX - dotSize * .5f,
                    targetY + target.TextCenterY - dotSize * .5f, dotSize, dotSize);
            }
            void PlaceGhost(Drag part)
            {
                Vector2 origin = pos + (moving.GrabOffset - part.GrabOffset) * scaleRatio;
                part.Ghost.localScale = Vector3.one * (part.Whole ? 1 : views[part.GroupId].FontScale) * scaleRatio;
                part.Ghost.anchoredPosition = new Vector2(origin.x, -origin.y);
            }
            if (DraggingSelection)
                foreach (var part in selectionDrags) PlaceGhost(part);
            else PlaceGhost(moving);
        }
        View SnapTarget(Drag d, out bool prepend)
        {
            prepend = false;
            var source = views[d.GroupId];
            if (d.Run == null || source.Group.ExecutionLocked) return null;
            // Dropping a single word back on its own row still uses the in-row swap.
            if (!DraggingSelection && !d.Whole && !d.WasIndependent && Bounds(source, true).Contains(d.Point)) return null;
            Vector2 origin = d.Point - d.GrabOffset;
            bool useEdges = d.Whole || DraggingSelection;
            float left = useEdges ? origin.x + d.Run.TextStart : d.Point.x;
            float right = useEdges ? origin.x + d.Run.TextEnd : d.Point.x;
            float y = DraggingSelection ? origin.y + source.TextCenterY : d.Point.y;
            View best = null; float nearest = float.MaxValue;
            foreach (var candidate in views.Values)
            {
                if (candidate.Group.Id == d.GroupId || candidate.Group.ExecutionLocked) continue;
                float centerY = candidate.Position.y + candidate.Height * .5f;
                if (Mathf.Abs(y - centerY) > candidate.Height * .65f) continue;
                float before = Mathf.Min(Mathf.Abs(right - candidate.Position.x),
                    Mathf.Abs(right - (candidate.Position.x + candidate.TextStart)));
                float after = Mathf.Min(Mathf.Abs(left - (candidate.Position.x + candidate.TextEnd)),
                    Mathf.Abs(left - (candidate.Position.x + candidate.Width)));
                if (useEdges)
                    after = Mathf.Min(after, Mathf.Abs(origin.x - (candidate.Position.x + candidate.TextEnd)));
                float distance = Mathf.Min(before,after);
                if (distance > snapDistance || distance >= nearest) continue;
                if (!CanFit(candidate.Group.Words.Concat(d.Run.Words))) continue;
                nearest = distance; best = candidate; prepend = before < after;
            }
            return best;
        }
        public void EndDrag(Vector2 screen)
        {
            var d = LeadDrag;
            if (d == null) return;
            var source = views[d.GroupId];
            if (DraggingSelection && (!panel.IsOpen || panel.InputBlocked))
            {
                CancelDrag();
                return;
            }
            if (!DraggingSelection && !d.Whole && source.Group.ExecutionLocked) { CancelDrag(); return; }
            if (!DraggingSelection && (!d.Whole || source.Group.Independent))
            {
                var token = source.Group.Words.FirstOrDefault(w => w.Id == d.WordId);
                if(token != null && !RectTransformUtility.RectangleContainsScreenPoint(panel.ContentRoot,screen))
                {
                    var entry=FindFirstObjectByType<WorldEntry>();
                    if(entry&&entry.playground)entry.playground.TryWorldDrop(this,token.Meaning,screen);
                    CancelDrag();State.ReturnToLibrary(d.GroupId,d.WordId,false);return;
                }
            }
            // The drop is accepted. Queue its sound before the final preview and layout rebuild.
            DragPlaced?.Invoke();
            MoveDrag(screen);
            if (views.TryGetValue(snapTargetId, out var target))
            {
                bool before = snapBefore;
                CancelDrag();
                int firstOldWord = target.Group.Words[0].Id;
                Vector2 oldFirstWordPosition = target.Position + new Vector2(target.Offsets[0],0);
                State.JoinRange(source.Group, d.Run.First, d.Run.Words.Count, target.Group, before);
                var joined = views[target.Group.Id];
                int oldIndex = joined.Group.words.FindIndex(w => w.Id == firstOldWord);
                joined.Position = FindFree(joined, oldFirstWordPosition - new Vector2(joined.Offsets[oldIndex], 0));
                joined.DisplayPosition = joined.Position;
                Place(joined);
                return;
            }
            if (DraggingSelection)
            {
                DropSelection(d.Point - selectionStart);
                return;
            }
            Vector2 position = d.Point - d.GrabOffset;
            CancelDrag();
            if (!d.Whole && !d.WasIndependent)
            {
                // Release inside the original run exchanges positions, without breaking during preview.
                int wordIndex = source.Group.Words.ToList().FindIndex(w => w.Id == d.WordId);
                var draggedBounds = new Rect(position, new Vector2(source.Widths[wordIndex],source.Height));
                if (Bounds(source, true).Overlaps(draggedBounds))
                {
                    int closest = 0; float best = float.MaxValue;
                    for (int i = 0; i < source.Offsets.Count; i++)
                    {
                        float dist = Mathf.Abs(d.Point.x - source.DisplayPosition.x - source.Offsets[i] - source.Widths[i] * .5f);
                        if (dist < best) { best = dist; closest = i; }
                    }
                    State.Swap(d.GroupId, d.WordId, source.Group.Words[closest].Id);
                }
                else
                {
                    var independent = State.Detach(d.GroupId, d.WordId);
                    var view = views[independent.Id];
                    view.DisplayPosition = Clamp(position, view.Width, view.Height);
                    view.Position = FindFree(view, position);
                    Place(view);
                }
            }
            else
            {
                source.DisplayPosition = Clamp(position, source.Width, source.Height);
                source.Position = FindFree(source, position);
                Place(source);
            }
        }
        void DropSelection(Vector2 delta)
        {
            var starts = selectionDrags.ToDictionary(d => d.WordId, d => selectionStart - d.GrabOffset);
            var cuts = new HashSet<int>(selectionDrags.Where(d => !d.Whole).Select(d => d.WordId));
            CancelDrag();
            if (cuts.Count > 0) State.EditSelectedWords(cuts, remove: false);

            // A cut can change the width of a row. Use its final size and one shared
            // translation so the selected rows keep their spacing at edges and around obstacles.
            var moving = new Dictionary<View, Vector2>();
            var min = Vector2.negativeInfinity;
            var max = Vector2.positiveInfinity;
            foreach (var v in views.Values)
            {
                if (!starts.TryGetValue(v.Group.Words[0].Id, out var origin) ||
                    !v.Group.Words.All(w => Selection.Contains(w.Id))) continue;
                moving.Add(v, origin);
                min = Vector2.Max(min, new Vector2(4, 8) - origin);
                max = Vector2.Min(max, Surface.rect.size - new Vector2(v.Width + 4, v.Height + 8) - origin);
            }
            if (moving.Count == 0) return;
            var obstacles = views.Values.Where(v => !moving.ContainsKey(v)).Select(v => Bounds(v)).ToArray();
            bool Free(Vector2 offset)
            {
                foreach (var pair in moving)
                {
                    var rect = new Rect(pair.Value + offset - new Vector2(9, 10),
                        new Vector2(pair.Key.Width + 18, pair.Key.Height + 20));
                    foreach (var obstacle in obstacles)
                        if (rect.Overlaps(obstacle)) return false;
                }
                return true;
            }
            delta = Vector2.Min(Vector2.Max(delta, min), max);
            var target = NearestFree(delta, min, max, Free);
            foreach (var pair in moving)
            {
                var v = pair.Key;
                var origin = pair.Value + Vector2.up * FloatOffset(v);
                v.DisplayPosition = Clamp(origin + delta, v.Width, v.Height);
                v.Position = Clamp(origin + target, v.Width, v.Height);
                Place(v);
            }
        }
        public void CancelDrag()
        {
            if(periods)periods.Cancel();
            PreviewMirrorCopy=PreviewMirrorMove=false;
            foreach (var part in selectionDrags) RestoreDrag(part);
            selectionDrags.Clear();
            if (drag != null) RestoreDrag(drag);
            drag = null;
            snapTargetId = -1;
            if (snapHint) snapHint.gameObject.SetActive(false);
        }
        static void RestoreDrag(Drag part)
        {
            if (part.FadedWord) part.FadedWord.color = part.OriginalColor;
            if (part.FadedGroup) part.FadedGroup.alpha = part.OriginalAlpha;
            part.Ghost.gameObject.SetActive(false);
            Destroy(part.Ghost.gameObject);
        }
    }
}
