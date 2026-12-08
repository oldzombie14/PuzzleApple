using System.Collections.Generic;
using PuzzleApple.V5.Cognition;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PuzzleApple.V5
{
    [DefaultExecutionOrder(-50)]
    public sealed class WordLibrary : MonoBehaviour
    {
        public CognitionBoard board;
        [System.Serializable] public struct VocabularyImage { public string wordId; public Texture2D image; }
        [UnityEngine.Serialization.FormerlySerializedAs("memoryPresets")]
        public VocabularyImage[] vocabularyImages=new VocabularyImage[0];
        public enum MoveOrigin { Stars, Spheres }
        [Tooltip("Shown when the verb was first learned from the corridor stars or any non-sphere source.")]
        public SnapshotSequence moveMemory;
        [Tooltip("Shown when the verb was first learned from the move tutorial room's spheres.")]
        public SnapshotSequence sphereMoveMemory;
        public MoveOrigin MoveSource {get;private set;}
        [Tooltip("Optional history drawer on each vocabulary snapshot. Clear to disable it.")]
        [SerializeField] SnapshotHistory snapshotHistoryPrefab;
        Material memoryPrint;
        Material movePrint,sphereMovePrint;
        SnapshotSequence MoveClip=>MoveSource==MoveOrigin.Spheres&&sphereMoveMemory&&sphereMoveMemory.atlas?sphereMoveMemory:moveMemory;
        Material MovePrint=>MoveClip==sphereMoveMemory&&sphereMoveMemory?sphereMovePrint:movePrint;
        WorldEntry worldEntry;
        OpeningDragLesson openingLesson;
        float playbackStart;
        [Header("Prefab references — edit appearance on the UI components")]
        [SerializeField] ScrollRect scroll;
        [SerializeField] RectTransform column,details,sidebarDivider;
        [SerializeField] Image entryPrefab;
        [SerializeField] RawImage snapshot;
        [SerializeField] AspectRatioFitter snapshotAspect;
        [SerializeField] GameObject snapshotFrame, gapBeforeNote;
        [SerializeField] InputField note;
        [SerializeField] Button saveNote,closeMemory;
        PeriodGlyph saveRipple;
        ColorBlock saveButtonColors;
        float savePromptStart=float.PositiveInfinity;
        float saveColorReturnAt=float.PositiveInfinity;
        [SerializeField] RectTransform tooltip;
        [SerializeField] Text tooltipText;
        [SerializeField] LayoutElement tooltipTextLayout;
        [SerializeField] Vector2 tooltipOffset=new Vector2(0,12);
        public bool IsOpen { get; private set; }
        public ScrollRect Scroll => scroll;
        public RawImage SnapshotImage => snapshot;
        public string Selected => selected;
        public InputField NoteField => note;
        public string SavedNote(string id) => savedNotes.TryGetValue(id,out var value)?value:"";
        readonly Dictionary<string,string> savedNotes=new Dictionary<string,string> { ["world"]="game" };
        string selected;
        int draggedGroup=-1;
        readonly Dictionary<string,string> drafts=new Dictionary<string,string>();
        readonly Dictionary<string,Texture2D> photos=new Dictionary<string,Texture2D>();
        readonly List<Texture2D> capturedPhotos=new List<Texture2D>();
        readonly Dictionary<string,Button> entries=new Dictionary<string,Button>();
        readonly List<RaycastResult> hoverHits=new List<RaycastResult>();
        void Start()
        {
            memoryPrint=snapshot.material;
            worldEntry=FindFirstObjectByType<WorldEntry>();
            worldEntry.LightUnderstandingGained+=ShowLightCapacity;
            movePrint=CreateMovePrint(moveMemory);
            sphereMovePrint=CreateMovePrint(sphereMoveMemory);
            InitializeNoteControls();
            if(snapshotHistoryPrefab)
                Instantiate(snapshotHistoryPrefab, note.transform.parent).Bind(this);
            board.State.Changed+=Refresh;
            board.Panel.OpenChanged.AddListener(OnPanel);
            Refresh(CognitionChange.Add);Show(false);
        }
        void InitializeNoteControls()
        {
            saveButtonColors=saveNote.colors;
            note.lineType=InputField.LineType.SingleLine;
            note.caretBlinkRate=.85f;
            note.caretWidth=2;
            note.onValueChanged.AddListener(EditNote);
            note.onSubmit.AddListener(SubmitNote);
            var ring=new GameObject("Save reminder ripple",typeof(RectTransform),typeof(PeriodGlyph));
            ring.transform.SetParent(saveNote.transform,false);
            ring.transform.SetAsFirstSibling();
            saveRipple=ring.GetComponent<PeriodGlyph>();
            saveRipple.ring=true;
            saveRipple.raycastTarget=false;
            saveRipple.diameter=((RectTransform)saveNote.transform).rect.width;
            saveRipple.rectTransform.sizeDelta=Vector2.one*saveRipple.diameter;
            ring.SetActive(false);
            saveNote.onClick.AddListener(SaveNote);
            closeMemory.onClick.AddListener(CloseMemory);
        }
        Material CreateMovePrint(SnapshotSequence clip)
        {
            if(!clip||!clip.unlitAtlas)return null;
            var print=new Material(memoryPrint);
            print.SetTexture("_UnlitAtlas",clip.unlitAtlas);
            print.EnableKeyword("MOVE_SNAPSHOT");
            return print;
        }
        // Called just before an observation grants the verb; the first acquisition decides the memory.
        public void NoteMoveSource(MoveOrigin origin)
        {
            if(board.State.Knows("move"))return;
            MoveSource=origin;
        }
        void EditNote(string value){if(selected!=null)drafts[selected]=value;UpdateSaveButton();}
        void SubmitNote(string value){if(IsOpen&&!board.Panel.InputBlocked)saveNote.OnSubmit(null);}
        void CloseMemory()=>Show(false);
        void OnPanel(bool open){if(!open){CancelLibraryDrag();Show(false);}}
        public void Show(bool value)
        {
            tooltip.gameObject.SetActive(false);
            IsOpen=value;details.gameObject.SetActive(value);
            board.Surface.gameObject.SetActive(!value);
            if(value)
            {
                note.Select();
                note.ActivateInputField();
                if(selected=="world")StartCoroutine(PlaceWorldCaret());
            }
        }
        System.Collections.IEnumerator PlaceWorldCaret()
        {
            // InputField selects all text when it processes activation in LateUpdate.
            yield return null;
            if(IsOpen&&selected=="world"&&note.isFocused)note.MoveTextEnd(false);
        }
        void Refresh(CognitionChange change)
        {
            foreach(var id in new List<string>(entries.Keys))
                if(!board.State.Knows(id))
                { entries[id].gameObject.SetActive(false); Destroy(entries[id].gameObject); entries.Remove(id); }
            if(selected!=null&&!board.State.Knows(selected)){selected=null;Show(false);}
            foreach(var word in board.Catalog.Words)
            {
                if(!board.State.Knows(word.Id)||entries.ContainsKey(word.Id))continue;
                var tile=Instantiate(entryPrefab,column);tile.name="Vocabulary "+word.Id;
                var button=tile.GetComponent<Button>();button.onClick.AddListener(()=>Select(word.Id));
                tile.transform.Find("Library symbol").GetComponent<Image>().sprite=word.Symbol;
                tile.GetComponent<LibraryDrag>().Initialize(this,word);
                tile.GetComponent<WordNoteTarget>().WordId=word.Id;
                entries.Add(word.Id,button);
                if(word.Id=="light" && worldEntry.LightUnderstood)ShowLightCapacity();
            }
        }
        internal void TeachFirstDrag()
        {
            openingLesson = gameObject.AddComponent<OpeningDragLesson>();
            openingLesson.Initialize(this, worldEntry,
                (RectTransform)entries["positive"].transform.Find("Library symbol"),
                (RectTransform)entries["world"].transform.Find("Library symbol"));
        }
        void ShowLightCapacity()
        {
            if(entries.TryGetValue("light",out var tile) && !tile.GetComponent<LightCapacityDots>())
            {
                var dots=tile.gameObject.AddComponent<LightCapacityDots>();
                var drawer=tile.gameObject.AddComponent<LightShapeDrawer>();
                drawer.Bind(this,worldEntry.playground,board.Panel.BackgroundColor,sidebarDivider.GetComponent<Image>().color);
                if(worldEntry.journey.Ascent&&!worldEntry.journey.Ascent.Completed)dots.AwaitArrival();
            }
        }
        public void IntroduceLight()
        {
            if(!entries.TryGetValue("light",out var tile))return;
            RevealLightTile();
            tile.GetComponent<LightCapacityDots>().Introduce(this,worldEntry.playground);
        }
        internal void RevealLightTile()
        {
            var tile=entries["light"];
            Show(false);
            Canvas.ForceUpdateCanvases();
            scroll.StopMovement();
            // Reveal the source even if the player left the vocabulary list scrolled.
            var viewport=scroll.viewport;
            var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(viewport,tile.transform);
            float travel=scroll.content.rect.height-viewport.rect.height;
            if(travel>0){
                float distance=bounds.min.y<viewport.rect.yMin?bounds.min.y-viewport.rect.yMin:
                    Mathf.Max(0,bounds.max.y-viewport.rect.yMax);
                scroll.verticalNormalizedPosition=Mathf.Clamp01(scroll.verticalNormalizedPosition+distance/travel);
            }
        }
        public void ForgetMemories(IEnumerable<string> ids)
        {
            CancelLibraryDrag();
            foreach(var id in ids)
            {
                if(photos.TryGetValue(id,out var photo)&&photo&&capturedPhotos.Remove(photo))Destroy(photo);
                photos.Remove(id);savedNotes.Remove(id);drafts.Remove(id);
                if(id=="move")MoveSource=MoveOrigin.Stars;
            }
        }
        public void Remember(string id)
        {
            if(photos.ContainsKey(id))return;
            Texture2D photo=null;
            if(HasPhoto(id))foreach(var preset in vocabularyImages)if(preset.wordId==id){photo=preset.image;break;}
            photos[id]=photo;if(selected==id)UpdatePhoto();
        }
        static bool HasPhoto(string id)=>id!="move"&&id!="positive"&&id!="negative";
        public void Remember(string id,RenderTexture frame)
        {
            if(photos.ContainsKey(id))return;
            if(!HasPhoto(id)||!frame){Remember(id);return;}
            const float aspect=2f/3;
            float sourceAspect=(float)frame.width/frame.height;
            var scale=new Vector2(Mathf.Min(1,aspect/sourceAspect),Mathf.Min(1,sourceAspect/aspect));
            int height=Mathf.Clamp(Mathf.RoundToInt(frame.height*scale.y),2,768);
            var previous=RenderTexture.active;
            var print=RenderTexture.GetTemporary(Mathf.Max(1,Mathf.RoundToInt(height*aspect)),height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            try
            {
                Graphics.Blit(frame,print,scale,(Vector2.one-scale)*.5f);
                RenderTexture.active=print;
                var photo=new Texture2D(print.width,print.height,TextureFormat.RGB24,false){name="Learning "+id};
                photo.ReadPixels(new Rect(0,0,print.width,print.height),0,0);photo.Apply(false,true);
                capturedPhotos.Add(photo);photos[id]=photo;if(selected==id)UpdatePhoto();
            }
            finally{RenderTexture.active=previous;RenderTexture.ReleaseTemporary(print);}
        }
        public void Select(string id)
        {
            if(!board.State.Knows(id))return;
            if(id!="light")Remember(id);
            selected=id;playbackStart=Time.unscaledTime;UpdatePhoto();
            note.SetTextWithoutNotify(drafts.TryGetValue(id,out var draft)?draft:SavedNote(id));
            UpdateSaveButton();Show(true);
        }
        void UpdatePhoto()
        {
            snapshotAspect.aspectMode=selected=="world"||selected=="mirror"
                ?AspectRatioFitter.AspectMode.FitInParent:AspectRatioFitter.AspectMode.EnvelopeParent;
            snapshot.uvRect=new Rect(0,0,1,1);
            snapshot.texture=photos.TryGetValue(selected,out var photo)?photo:null;
            var clip=MoveClip;
            if(selected=="move"&&clip&&clip.atlas)
            {
                snapshot.texture=clip.atlas;
                snapshot.uvRect=clip.Frame(Time.unscaledTime-playbackStart);
            }
            snapshot.material=selected=="move"?MovePrint:selected=="light"?null:memoryPrint;
            snapshot.enabled=snapshot.texture;
            snapshotFrame.SetActive(snapshot.enabled);
            gapBeforeNote.SetActive(snapshot.enabled);
            float exposure=selected=="door"?.76f:1f;
            if(selected=="floor"||selected=="move")
            {
                float lighting=SnapshotLighting();
                if(selected=="floor")
                {
                    float glow=worldEntry&&worldEntry.sentenceRuntime?worldEntry.sentenceRuntime.FloorIllumination:0;
                    exposure=Mathf.Lerp(.012f,1,Mathf.Max(lighting,glow));
                }
                else if(MovePrint)MovePrint.SetFloat("_SnapshotLighting",clip==sphereMoveMemory?SphereLighting():StarLighting());
            }
            snapshot.color=new Color(exposure,exposure,exposure,1f);
            if(snapshot.texture)snapshotAspect.aspectRatio=selected=="move"&&clip?clip.aspect:(float)snapshot.texture.width/snapshot.texture.height;
        }
        float SnapshotLighting()
        {
            if(!worldEntry)return 1;
            var playground=worldEntry.playground;
            if(playground&&playground.InLesson)return playground.Lesson.StarBrightness;
            if(playground&&playground.InChapter)return playground.CurrentRoom.Brightness;
            if(playground&&playground.IsOutside)return playground.World.stateSource.Brightness;
            var journey=worldEntry.journey;
            if(journey&&journey.InCorridor)return journey.CorridorBrightness;
            if(journey&&journey.InDarkRoom)return journey.DarkRoom.SphereBrightness;
            if(journey&&journey.InTutorial)return journey.Tutorial.SphereBrightness;
            return journey&&journey.BeyondChamber?journey.Brightness:worldEntry.chamberLight.Brightness;
        }
        // Each move memory follows its own subject, not the room the viewer stands in:
        // the far room starts dark, which used to show the star memory dimmed in the corridor.
        float StarLighting()
        {
            var stars=worldEntry&&worldEntry.journey?worldEntry.journey.LessonStars:null;
            return stars?stars.Brightness:1;
        }
        float SphereLighting()
        {
            var tutorial=worldEntry&&worldEntry.journey?worldEntry.journey.Tutorial:null;
            return tutorial?tutorial.SphereBrightness:1;
        }
        void UpdateSaveButton(bool justSaved=false)
        {
            var colors=saveButtonColors;
            if(justSaved)
                colors.normalColor=colors.highlightedColor=colors.selectedColor=colors.pressedColor;
            saveNote.colors=colors;
            bool changed=selected!=null && note.text.Trim()!=SavedNote(selected);
            savePromptStart=changed?Time.unscaledTime+.65f:float.PositiveInfinity;
            saveColorReturnAt=justSaved?Time.unscaledTime+colors.fadeDuration+.5f:float.PositiveInfinity;
            saveRipple.gameObject.SetActive(false);
        }
        void AnimateSaveButton()
        {
            float now=Time.unscaledTime;
            if(now>=saveColorReturnAt)
            {
                saveNote.colors=saveButtonColors;
                saveColorReturnAt=float.PositiveInfinity;
            }
            if(now<savePromptStart)return;
            if(!saveRipple.gameObject.activeSelf)saveRipple.gameObject.SetActive(true);
            var style=board.punctuation;
            float elapsed=Mathf.Repeat(now-savePromptStart,style.rippleSeconds*1.6f);
            float phase=Mathf.Clamp01(elapsed/style.rippleSeconds);
            saveRipple.rectTransform.localScale=Vector3.one*Mathf.Lerp(1.8f,.8f,phase);
            float appear=Mathf.SmoothStep(0,1,phase/.14f);
            float disappear=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.22f,.9f,phase));
            saveRipple.canvasRenderer.SetAlpha(style.rippleOpacity*appear*(1f-disappear));
        }
        public void SaveNote()
        {
            if(selected==null)return;
            string value=note.text.Trim();
            bool modified=value!=SavedNote(selected);
            if(value.Length==0)savedNotes.Remove(selected);else savedNotes[selected]=value;
            drafts.Remove(selected);note.SetTextWithoutNotify(value);
            UpdateSaveButton(justSaved:modified);
        }
        void LateUpdate()
        {
            UpdateTooltip();
            if(!IsOpen)return;
            AnimateSaveButton();
            if(selected=="move"||selected=="floor")UpdatePhoto();
        }
        void UpdateTooltip()
        {
            tooltip.gameObject.SetActive(false);
            if(!board.Panel.IsOpen||board.IsDragging||Mouse.current==null||!EventSystem.current)return;
            var mouse=Mouse.current;
            if(mouse.leftButton.isPressed||mouse.rightButton.isPressed)return;
            var pointer=new PointerEventData(EventSystem.current){position=mouse.position.ReadValue()};
            hoverHits.Clear();EventSystem.current.RaycastAll(pointer,hoverHits);
            if(hoverHits.Count==0)return;
            var target=hoverHits[0].gameObject.GetComponentInParent<WordNoteTarget>();
            if(!target)return;
            string value=SavedNote(target.WordId);if(string.IsNullOrWhiteSpace(value))return;
            tooltipText.text=value;
            // Native layout sizes the bubble; only constrain long notes at the screen edge.
            var root=board.Panel.ContentRoot;
            var layout=tooltip.GetComponent<HorizontalLayoutGroup>();
            float limit=root.rect.width-layout.padding.horizontal-16;
            tooltipTextLayout.preferredWidth=tooltipText.preferredWidth>limit?limit:-1;
            tooltip.gameObject.SetActive(true);LayoutRebuilder.ForceRebuildLayoutImmediate(tooltip);
            float width=tooltip.rect.width,height=tooltip.rect.height;
            var anchor=(RectTransform)target.transform;
            var bounds=anchor.rect;
            float gap=tooltipOffset.y;
            bool isTile=target.TryGetComponent<LibraryDrag>(out _);
            if(isTile)gap=-6f;
            else if(target.TryGetComponent<CenteredSymbolImage>(out var symbol))
                bounds=SymbolUI.InkRect(symbol);
            var top=root.InverseTransformPoint(anchor.TransformPoint(new Vector3(bounds.center.x,bounds.yMax)));
            float x=Mathf.Clamp(top.x-width*.5f+tooltipOffset.x,root.rect.xMin+8,root.rect.xMax-width-8);
            float y=top.y+gap+height;
            if(isTile&&y>root.rect.yMax-8)
                y=root.InverseTransformPoint(anchor.TransformPoint(new Vector3(bounds.center.x,bounds.yMin))).y-gap;
            y=Mathf.Clamp(y,root.rect.yMin+height+8,root.rect.yMax-8);
            tooltip.localPosition=new Vector3(x,y,0);tooltip.SetAsLastSibling();
        }
        public void BeginLibraryDrag(WordDefinition word,Vector2 screen)
        {
            if(board.Panel.InputBlocked)return;
            CancelLibraryDrag();Show(false);var group=board.State.Spawn(word);if(group==null)return;
            draggedGroup=group.Id;board.BeginDrag(group.Id,group.Words[0].Id,false,screen,true);
        }
        public void EndLibraryDrag(Vector2 screen)
        {
            if(draggedGroup<0)return;
            if(RectTransformUtility.RectangleContainsScreenPoint(board.Surface,screen))board.EndDrag(screen);
            else
            {
                var entry=FindFirstObjectByType<WorldEntry>();var group=board.State.Find(draggedGroup);
                if(entry&&entry.playground&&group?.Independent==true)entry.playground.TryWorldDrop(board,group.Words[0].Meaning,screen);
                if(openingLesson && board.IsDragging)openingLesson.MissedDrop();
                CancelLibraryDrag();
            }
            draggedGroup=-1;
        }
        void CancelLibraryDrag()
        {
            if(draggedGroup<0)return;
            board.CancelDrag();
            board.State.ReturnToLibrary(draggedGroup,0,true);
            draggedGroup=-1;
        }
        void OnDestroy()
        {
            if(worldEntry)worldEntry.LightUnderstandingGained-=ShowLightCapacity;
            if(movePrint)Destroy(movePrint);
            if(sphereMovePrint)Destroy(sphereMovePrint);
            foreach(var photo in capturedPhotos)if(photo)Destroy(photo);
            if(board&&board.State!=null)board.State.Changed-=Refresh;
            if(board&&board.Panel)board.Panel.OpenChanged.RemoveListener(OnPanel);
            if(note)note.onValueChanged.RemoveListener(EditNote);
            if(note)note.onSubmit.RemoveListener(SubmitNote);
            if(saveNote)saveNote.onClick.RemoveListener(SaveNote);
            if(closeMemory)closeMemory.onClick.RemoveListener(CloseMemory);
        }
    }
}
