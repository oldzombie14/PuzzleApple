using System;
using System.Collections;
using System.Linq;
using PuzzleApple.V5.Cognition;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace PuzzleApple.V5.Editor
{
    // Run in a fresh Chapter I Play with either punctuation mode, using the real UI input module.
    public static class SentenceSelectionChecks
    {
        public static string Result { get; private set; }
        public static void Run()
        {
            Result="Running";
            var entry=UnityEngine.Object.FindFirstObjectByType<WorldEntry>();
            entry.StartCoroutine(Exercise(entry));
        }

        static void Check(bool ok,string message)
        {
            if(ok)return;
            Result="FAIL: "+message;
            throw new InvalidOperationException(Result);
        }

        static IEnumerator Input(Mouse mouse,Vector2 position,ushort buttons)
        {
            InputSystem.QueueStateEvent(mouse,new MouseState{position=position,buttons=buttons});
            yield return null;
            yield return null;
        }

        static IEnumerator Drag(Mouse mouse,Vector2 start,Vector2 end)
        {
            yield return Input(mouse,start,0);
            yield return Input(mouse,start,1);
            for(int step=1;step<=5;step++)yield return Input(mouse,Vector2.Lerp(start,end,step/5f),1);
            yield return Input(mouse,end,0);
        }

        static Vector2 ScreenPoint(Transform root,Vector2 point)=>
            RectTransformUtility.WorldToScreenPoint(null,root.TransformPoint(point));

        static bool Exactly(SentenceSelection selection, CognitionState.Group group) =>
            selection.Count == group.Words.Count && group.Words.All(w => selection.Contains(w.Id));

        static IEnumerator RightClickPeriod(CognitionBoard board, SentenceSelection selection, Mouse mouse)
        {
            var state = board.State;
            var row = PeriodChecks.Draft(board, "light", "world");
            var other = PeriodChecks.Draft(board, "move", "move");
            var words = row.Words.ToArray();
            Vector2 At(float x, float y) => ScreenPoint(board.Surface, new Vector2(x, -y));
            board.PlaceGroup(row.Id, At(60, 110));
            board.PlaceGroup(other.Id, At(60, 245));
            var dot = board.Surface.GetComponentsInChildren<PeriodGlyph>().Single(p => p.name == "Sentence period" && p.group == row.Id);
            yield return null; // The punctuation follows the row in LateUpdate.
            yield return Input(mouse, dot.transform.position, 2);
            yield return Input(mouse, dot.transform.position, 0);
            Check(!dot.gameObject.activeSelf && row.Words.SequenceEqual(words), "right-click the unselected draft period");
            yield return new WaitForSecondsRealtime(.7f);
            Check(dot.gameObject.activeSelf, "the draft period becomes available again");

            yield return Input(mouse, dot.transform.position, 1);
            yield return Input(mouse, dot.transform.position, 0);
            Check(row.Spoken, "left-click speaks before boxing");
            yield return Drag(mouse, At(35, 84), At(320, 325));
            Check(selection.Count == words.Length + other.Words.Count, "box both rows before clicking the period");
            Vector2 at = dot.transform.position;
            yield return Input(mouse, at, 2);
            yield return Input(mouse, at, 0);
            Check(state.Find(row.Id) == row && row.Words.SequenceEqual(words) && !row.Spoken && !dot.gameObject.activeSelf &&
                state.Find(other.Id) == other && selection.Count == words.Length + other.Words.Count,
                "right-click the visible period pauses only its sentence and preserves the selection");
            yield return Input(mouse, at, 2);
            yield return Input(mouse, at, 0);
            Check(state.Groups.Count == 2 && row.Words.SequenceEqual(words), "a second click on the dissolving period keeps the words");
            yield return new WaitForSecondsRealtime(.7f);
            Check(dot.gameObject.activeSelf, "right-click restores the draft period in the selected row");
            yield return Input(mouse, dot.transform.position, 1);
            yield return Input(mouse, dot.transform.position, 0);
            Check(row.Spoken, "click the returned period to resume");
            yield return Drag(mouse, dot.transform.position, At(60, 205));
            Check(!row.Spoken && row.Words.SequenceEqual(words), "dragging the period out also pauses the intact sentence");
            yield return new WaitForSecondsRealtime(.7f);

            // The transparent part of the period hit area still belongs to the selection's padding.
            var padding = ScreenPoint(dot.transform, Vector2.right * (dot.diameter * .5f + 5));
            yield return Input(mouse, padding, 2);
            yield return Input(mouse, padding, 0);
            Check(state.Groups.Count == 0 && selection.Count == 0, "right-click beside the dot removes the selection");
        }

        static Vector2 Center(CognitionBoard board, CognitionState.Word word)
        {
            var row = board.GroupRect(board.State.Owning(word.Id).Id);
            var handle = row.GetComponentsInChildren<CognitionDragHandle>().Single(h => h.WordId == word.Id);
            var image = handle.GetComponent<UnityEngine.UI.Image>();
            return ScreenPoint(image.rectTransform, SymbolUI.InkRect(image).center);
        }

        static IEnumerator DirectWordTransfer(CognitionBoard board, Mouse mouse)
        {
            var state = board.State;
            var source = PeriodChecks.Draft(board, "door", "light", "floor");
            var target = PeriodChecks.Draft(board, "move", "door");
            var middle = source.Words[1];
            var left = source.Words[0];
            var right = source.Words[2];
            board.PlaceGroup(source.Id, ScreenPoint(board.Surface, new Vector2(40,-100)));
            board.PlaceGroup(target.Id, ScreenPoint(board.Surface, new Vector2(95,-245)));
            yield return null;
            var start = Center(board, middle);
            var head = Center(board, target.Words[0]) - Vector2.right * 25 * board.Surface.lossyScale.x;
            yield return Input(mouse, start, 0);
            yield return Input(mouse, start, 1);
            yield return Input(mouse, head, 1);
            Check(board.IsDragging && state.Owning(middle.Id) == source && target.Words.Count == 2,
                "single-word hover leaves both sentences intact");
            yield return Input(mouse, head, 0);
            Check(target.Words[0] == middle && target.Words.Count == 3 && state.Owning(left.Id).Independent &&
                state.Owning(right.Id).Independent, "direct prepend of an unselected middle word separates its neighbors");

            var on = PeriodChecks.Draft(board, "positive");
            board.PlaceGroup(on.Id, ScreenPoint(board.Surface, new Vector2(70,-400)));
            yield return null;
            var tail = Center(board, on.Words[0]) + Vector2.right * 25 * board.Surface.lossyScale.x;
            yield return Drag(mouse, Center(board, middle), tail);
            Check(on.Words.Count == 2 && on.Words[1] == middle && on.Recognized &&
                (!state.RequirePeriod || !on.Spoken), "direct append to a loose word forms a new sentence");
            state.ClearWorkspace();
        }

        static IEnumerator MixedSelection(CognitionBoard board, SentenceSelection selection, Mouse mouse)
        {
            var state = board.State;
            var original = PeriodChecks.Draft(board, "light", "move", "door");
            var whole = PeriodChecks.Draft(board, "move", "door");
            var loose = state.Spawn(board.Catalog.Word("move"));
            var light = original.Words[0];
            var move = original.Words[1];
            var door = original.Words[2];
            Vector2 At(float x, float y) => ScreenPoint(board.Surface, new Vector2(x, -y));
            board.PlaceGroup(original.Id, At(50, 110));
            board.PlaceGroup(whole.Id, At(50, 220));
            float align = Center(board, move).x - Center(board, whole.Words[0]).x;
            board.PlaceGroup(whole.Id, At(50, 220) + Vector2.right * align);
            board.PlaceGroup(loose.Id, new Vector2(Center(board, move).x, At(0, 335).y));
            yield return null;

            var left = Center(board, move);
            var right = Center(board, door);
            var start = new Vector2(left.x - 2, At(0, 85).y);
            yield return Drag(mouse, start - Vector2.right * 5, new Vector2(left.x - 1, left.y - 5));
            Check(selection.Count == 0, "touching a glyph edge without its center");
            yield return Drag(mouse, start, new Vector2(right.x + 2, At(0, 410).y));
            Check(selection.Count == 5 && !selection.Contains(light.Id) && selection.Contains(move.Id) &&
                selection.Contains(door.Id) && whole.Words.All(w => selection.Contains(w.Id)) &&
                selection.Contains(loose.Words[0].Id), "centers select a partial sentence, a whole draft and a loose word together");
            Check(state.Owning(move.Id) == original && original.Words.Count == 3, "boxing must leave the sentence intact");

            var delta = At(0, 82) - At(0, 0);
            var before = Center(board, whole.Words[0]);
            var dot = (Vector2)board.PeriodEnd(whole.Id);
            yield return Input(mouse, left, 0);
            yield return Input(mouse, left, 1);
            yield return Input(mouse, left + delta, 1);
            Check(board.IsDragging && state.Owning(move.Id) == original, "preview must leave the original intact");
            if (state.RequirePeriod)
            {
                var dots = board.GetComponentsInChildren<PeriodGlyph>().Where(p => p.name == "Dragging period").ToArray();
                Check(dot.x > right.x + 2 && dots.Length == 1 && dots[0].group == whole.Id &&
                    Vector2.Distance(dots[0].transform.position, dot + delta) < 2, "only the complete row carries its period outside the marquee");
            }
            yield return Input(mouse, left + delta, 0);
            var detached = state.Owning(move.Id);
            Check(state.Owning(light.Id).Independent && detached.Words.SequenceEqual(new[]{move,door}) &&
                state.Find(whole.Id) == whole && state.Find(loose.Id) == loose, "drop keeps each original contiguous run");
            if (state.RequirePeriod)
            {
                var periods = board.Surface.GetComponentsInChildren<PeriodGlyph>()
                    .Where(p => p.name == "Sentence period").Select(p => p.group).ToArray();
                Check(periods.Length == 2 && periods.Contains(whole.Id) && periods.Contains(detached.Id) && !detached.Spoken,
                    "the complete row keeps its period and the new draft gets its own");
            }
            Check(Vector2.Distance(Center(board, whole.Words[0]) - before, Center(board, move) - left) < 2,
                "mixed rows move by the same offset");
            var at = Center(board, door);
            yield return Input(mouse, at, 2); yield return Input(mouse, at, 0);
            Check(selection.Count == 0 && state.Groups.Count == 1 && state.Owning(light.Id).Independent,
                "right click removes only the five selected words");
            state.ClearWorkspace();

            original = PeriodChecks.Draft(board, "light", "move", "door");
            board.PlaceGroup(original.Id, At(50, 110));
            var middle = Center(board, original.Words[1]);
            yield return Drag(mouse, new Vector2(middle.x - 2, At(0, 85).y), middle + new Vector2(2, -5));
            Check(selection.Count == 1 && selection.Contains(original.Words[1].Id), "select only the middle word");
            yield return Input(mouse, middle, 2); yield return Input(mouse, middle, 0);
            Check(state.Groups.Count == 2 && state.Groups.All(g => g.Independent) &&
                state.Groups.Select(g => g.Words[0].Meaning).SequenceEqual(new[]{"light","door"}),
                "removing the middle word separates its neighbors");
            state.ClearWorkspace();
        }

        static IEnumerator Exercise(WorldEntry entry)
        {
            var board=entry.board;
            var state=board.State;
            entry.sentenceRuntime.presentation.enabledShots=false;
            board.Panel.SetOpen(true);
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                mouse.MakeCurrent();
                yield return new WaitUntil(()=>board.Panel.FullyOpen);
                state.TryAcquireSentence("selection.first","light move",out var first);
                state.TryAcquireSentence("selection.second","light move floor",out var second);
                yield return new WaitForSecondsRealtime(.4f);
                var selection=board.Surface.GetComponent<SentenceSelection>();
                var root=board.GroupRect(second.Id);
                var ink=board.GroupContentBounds(second.Id);
                var start=ScreenPoint(root,ink.min)-new Vector2(12,6);
                var end=ScreenPoint(root,ink.max)+new Vector2(10,5);
                var word=root.GetComponentsInChildren<CognitionDragHandle>().First(h=>h.WordId>0);
                var rect=(RectTransform)word.transform;
                Vector2 Word()=>ScreenPoint(rect,rect.rect.center);
                var position=root.anchoredPosition;
                long earlier=first.Established,later=second.Established;
                yield return Drag(mouse,start,end);
                Check(Exactly(selection,second),"whole sentence selection");
                Check(!board.GetComponentsInChildren<Transform>(true).Any(t=>t.name=="Sentence handle"||t.name=="Preview sentence bullet"),"legacy sentence bullets removed");
                var frame=(RectTransform)board.Surface.Find("Sentence selection");
                // Compare UI frame edges to the rendered line from a real pulse in its held phase.
                var stage=entry.feedback.transform.Find("Sentence feedback rendering");
                entry.feedback.Play(second.Id,false);
                var line=stage.GetChild(stage.childCount-1).GetComponentInChildren<LineRenderer>();
                var camera=stage.GetComponentInChildren<Camera>();
                yield return new WaitForSecondsRealtime(entry.feedback.duration*1.2f*.43f);
                yield return new WaitForEndOfFrame();
                Vector2 Edge(int vertex)=>camera.WorldToScreenPoint(line.transform.TransformPoint(line.GetPosition(vertex)));
                Vector2 lowError=Edge(0)-ScreenPoint(frame,frame.rect.min);
                Vector2 highError=Edge(2)-ScreenPoint(frame,frame.rect.max);
                string margins=$"ripple vs selection in pixels: left {lowError.x:F2}, right {highError.x:F2}, top {highError.y:F2}, bottom {lowError.y:F2}";
                Check(new[]{lowError.x,lowError.y,highError.x,highError.y}.All(error=>Mathf.Abs(error)<1f),margins);
                string folder=System.IO.Path.GetFullPath("Temp/SentenceSelectionChecks");System.IO.Directory.CreateDirectory(folder);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder,state.RequirePeriod?"period-on.png":"period-off.png"));
                yield return null;yield return null;
                bool effective = first.Effective, spoken = second.Spoken, conflicted = second.Conflicted;
                yield return Drag(mouse,Word(),Word()+Vector2.down*60);
                Check(Vector2.Distance(position,root.anchoredPosition)>10 && state.Groups.Count==2 &&
                    first.Effective==effective && second.Spoken==spoken && second.Conflicted==conflicted && earlier==first.Established && later==second.Established,
                    "layout move must preserve conflict and chronology");
                var blank=ScreenPoint(frame,new Vector2(frame.rect.center.x,frame.rect.yMin))-Vector2.up*30;
                yield return Input(mouse,blank,1);yield return Input(mouse,blank,0);
                Check(selection.Count==0,"blank click clears selection");
                yield return Drag(mouse,Word(),blank);
                Check(state.Groups.Count==3,"unselected word detaches");
                state.ClearWorkspace();
                foreach(var part in new[]{"word","padding"}){
                    var draft=PeriodChecks.Draft(board,"light","move");
                    yield return new WaitForSecondsRealtime(.4f);
                    var row=board.GroupRect(draft.Id);
                    var bounds=board.GroupContentBounds(draft.Id);
                    yield return Drag(mouse,ScreenPoint(row,bounds.min)-new Vector2(12,6),ScreenPoint(row,bounds.max)+new Vector2(10,5));
                    Check(Exactly(selection,draft),"select before right-clicking "+part);
                    var firstWord=(RectTransform)row.GetComponentInChildren<CognitionDragHandle>().transform;
                    Vector2 at=part=="word" ? ScreenPoint(firstWord,firstWord.rect.center)
                        : ScreenPoint(frame,new Vector2(frame.rect.xMin+1,frame.rect.center.y));
                    yield return Input(mouse,at,2);yield return Input(mouse,at,0);
                    Check(selection.Count==0 && state.Groups.Count==0,"right-clicking "+part+" removes the entire selection");
                }
                if (state.RequirePeriod) yield return RightClickPeriod(board, selection, mouse);
                yield return DirectWordTransfer(board, mouse);
                yield return MixedSelection(board, selection, mouse);
                if(state.RequirePeriod){
                    entry.OpenWorld(-1);
                    yield return ChargeDoorChecks.Wait(()=>entry.room.Opened && !entry.Busy,"open ChapterOne");
                    yield return ChargeDoorChecks.UnlockFirstPassage(entry);
                    entry.journey.SetDoor(true);
                    yield return ChargeDoorChecks.Wait(()=>entry.journey.DoorProgress==1,"unlock the platform");
                    board.Panel.SetOpen(true);
                    yield return ChargeDoorChecks.Wait(()=>board.Panel.FullyOpen,"open sentence workspace");
                    var active=PeriodChecks.Draft(board,"light","world");
                    Check(state.Speak(active.Id),"speak the first motion sentence");
                    var conflict=PeriodChecks.Draft(board,"floor","mirror","light");
                    state.Speak(conflict.Id);
                    Check(active.Effective && state.CanPrompt(conflict),"spoken sentence and retryable draft coexist");
                    foreach(var sentence in new[]{active,conflict}){
                        yield return new WaitForSecondsRealtime(.35f);
                        var row=board.GroupRect(sentence.Id);
                        var visible=board.GroupContentBounds(sentence.Id,true);
                        var low=ScreenPoint(row,visible.min)-new Vector2(4,2);
                        var high=ScreenPoint(row,visible.max)+new Vector2(4,2);
                        // Start inside the period's transparent pointer margin, below and to its right.
                        yield return Drag(mouse,new Vector2(high.x,low.y),new Vector2(low.x,high.y));
                        Check(Exactly(selection,sentence) && active.Effective && state.CanPrompt(conflict),"box the visible ink of a spoken sentence or retryable draft");
                    }
                }
                Result="PASS: "+margins+"; word centers, mixed selection, deferred cuts, layout, punctuation and right-click removal";
            }
            finally { InputSystem.RemoveDevice(mouse); }
        }
    }
}
