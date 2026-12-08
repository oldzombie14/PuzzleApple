using System;
using System.Collections;
using System.Linq;
using PuzzleApple.V5.Cognition;
using UnityEngine;
using Space = PuzzleApple.V5.PassageJourney.LightSpace;

namespace PuzzleApple.V5.Editor
{
    public static class SentenceCameraChecks
    {
        public static string Result { get; private set; }
        static void Check(bool ok, string label) { if (ok) return; Result = "FAIL: " + label; throw new InvalidOperationException(Result); }
        static IEnumerator Wait(Func<bool> done, string label)
        {
            float end = Time.realtimeSinceStartup + 35;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
            Check(done(), label);
        }
        public static void Run()
        {
            Result = "Running";
            var e = UnityEngine.Object.FindFirstObjectByType<WorldEntry>(); e.StartCoroutine(Exercise(e));
        }
        static CognitionState.Group Probe(WorldEntry e, string words)
        {
            var state = new CognitionState(e.board.Catalog);
            state.TryAcquireSentence("camera.probe", words, out var group);
            return group;
        }
        static void Point(Vector3? actual, Vector3 expected, string label) => Check(actual.HasValue && Vector3.Distance(actual.Value, expected) < .001f, label);

        static Vector3? Resolve(WorldEntry entry, CognitionState.Group group, Space local, Space scope)
        {
            var targets = entry.sentenceRuntime.PresentationTargets(group, local, scope);
            return SentenceCameraDirector.Resolve(entry.sentenceRuntime.presentation.settings, group.Rule, targets).point;
        }

        static IEnumerator MatchTargets(WorldEntry entry)
        {
            var settings = entry.sentenceRuntime.presentation.settings;
            var group = Probe(entry, "positive light");
            var targets = new SentenceTargets(Space.SphereRoom);
            targets.Include(SentenceSubject.Lamps);
            var ball = new GameObject("Camera target probe");
            targets.Include(SentenceSubject.TutorialSphere, ball);
            Point(SentenceCameraDirector.Resolve(settings, group.Rule, targets).point, ball.transform.position, "named key and group coexist");
            Check(!SentenceCameraDirector.Resolve(settings, Probe(entry, "light move door").Rule, targets).point.HasValue, "same targets, different sentence");
            ball.SetActive(false);
            Check(!SentenceCameraDirector.Resolve(settings, group.Rule, targets).point.HasValue, "disabled target is skipped");
            UnityEngine.Object.Destroy(ball);
            yield return null;
            Check(!SentenceCameraDirector.Resolve(settings, group.Rule, targets).point.HasValue, "destroyed target is skipped");
            Check(!Resolve(entry, group, Space.Chamber, Space.FarRoom).HasValue, "effect cannot focus outside its pool");
        }

        static IEnumerator DarkRoomFocus(WorldEntry e)
        {
            var j=e.journey;
            var room=j.DarkRoom;
            var p=e.player;
            var show=e.sentenceRuntime.presentation;
            p.Teleport(j.Root.TransformPoint(new Vector3(0,.1f,j.pathLength+4)),j.Root.rotation);
            yield return Wait(()=>j.PlayerSpace==Space.DarkRoom,"enter dark room");
            room.SetOn(false);
            yield return Wait(()=>!room.AnyLit,"central lamp extinguished");
            Check(!Resolve(e,Probe(e,"light light"),Space.DarkRoom,Space.DarkRoom).HasValue,"dark lamp cannot gain emission");
            var target=room.Sphere.position;
            var command=VitruvianChecks.Say(e.board,"positive","light");
            yield return Wait(()=>show.Playing,"speak on light in dark room");
            Point(show.FocusTarget(command),target,"local central lamp selected");
            yield return Wait(()=>show.CanInterrupt,"camera turns to central lamp");
            Check(Vector3.Angle(p.view.forward,target-p.view.position)<.1f,"centre dark-room sphere during shot");
            yield return Wait(()=>!show.Playing && e.board.State.Find(command.Id)==null,"dark-room light settles");
            foreach(var words in new[]{"negative light","light light","light move","light move door","light move floor"})
                Point(Resolve(e,Probe(e,words),Space.DarkRoom,Space.DarkRoom),target,"central lamp changes under "+words);
            foreach(var words in new[]{"positive light","light move light","light floor","negative door"})
                Check(!Resolve(e,Probe(e,words),Space.DarkRoom,Space.DarkRoom).HasValue,"unchanged central lamp under "+words);
        }

        static IEnumerator SphereFocus(WorldEntry e)
        {
            var room=e.journey.Tutorial;
            var p=e.player;
            var board=e.board;
            var show=e.sentenceRuntime.presentation;
            p.Teleport(e.journey.Root.TransformPoint(new Vector3(0,.1f,e.journey.TutorialStart+3)),e.journey.Root.rotation);
            yield return Wait(()=>e.journey.PlayerSpace==Space.SphereRoom,"enter room with blocked exit");
            var drift=Probe(e,"light move");
            var onlySmall=e.sentenceRuntime.PresentationTargets(drift,Space.SphereRoom,Space.SphereRoom);
            Check(onlySmall.TryGet(SentenceSubject.Lamps,out _) && !onlySmall.TryGet(SentenceSubject.TutorialSphere,out _),
                "initially bright small spheres move without selecting the dark exit sphere");
            foreach (var words in new[] { new[] {"positive","light"}, new[] {"light","move"} })
            {
                board.Panel.SetOpen(true);
                yield return Wait(()=>board.Panel.FullyOpen,"open editor in sphere room");
                Vector3 target=room.Sphere.position;
                Vector3 direction=target-p.view.position;
                p.view.rotation=Quaternion.AngleAxis(120,Vector3.up)*Quaternion.LookRotation(direction);
                p.AdoptCurrentView();
                Check(room.ExitBlocked && !room.ExitClearedOnce,"sphere still guards the exit");
                var command=VitruvianChecks.Say(board,words);
                yield return Wait(()=>show.Playing,"period starts sphere presentation");
                Point(show.FocusTarget(command),target,"changing exit sphere wins focus");
                yield return Wait(()=>show.CanInterrupt,"sphere presentation turns before applying");
                Check(Vector3.Angle(p.view.forward,target-p.view.position)<.1f,"sphere centred from 120 degrees away");
                yield return Wait(()=>!show.Playing,"sphere presentation completes");
                if(words[0]=="positive")
                {
                    yield return Wait(()=>board.State.Find(command.Id)==null,"on light settles");
                    var original=room.CaptureState();
                    var mixed=room.CaptureState();
                    mixed.lamps[1]=new EmissionState(0);
                    mixed.lit[1]=false;
                    Check(room.TryRestoreState(mixed),"set one ordinary lamp dark");
                    var on=Probe(e,"positive light");
                    var hit=e.sentenceRuntime.PresentationTargets(on,Space.SphereRoom,Space.SphereRoom);
                    Check(hit.TryGet(SentenceSubject.Lamps,out _) && !hit.TryGet(SentenceSubject.TutorialSphere,out _),
                        "a change to a small lamp does not select the already bright exit sphere");
                    Check(room.TryRestoreState(original),"restore tutorial lamps");
                }
                else
                {
                    yield return Wait(()=>room.ExitClearedOnce,"moving sphere clears exit");
                    Check(!show.FocusTarget(command).HasValue,"cleared exit releases sphere focus");
                    board.State.Unsay(command.Id);
                }
            }
        }

        static IEnumerator Exercise(WorldEntry e)
        {
            Check(e.board.State.RequirePeriod, "formal period design");
            e.OpenWorld(-1); yield return Wait(() => e.room.Opened && !e.Busy, "open ChapterOne");
            yield return MatchTargets(e);
            var b = e.board; var show = e.sentenceRuntime.presentation; var j = e.journey; var p = e.player;
            p.MovementLocked = true;
            float lampFade = e.chamberLight.fadeDuration;
            var originalSettings = show.settings;
            var noChamber = UnityEngine.Object.Instantiate(originalSettings);
            noChamber.shots = noChamber.shots.Where(match => match.subject != SentenceSubject.ChamberLamp).ToArray();
            try
            {
                e.chamberLight.SetOn(true); yield return Wait(() => e.chamberLight.Brightness == 1, "initial light");
                e.chamberLight.fadeDuration = .1f;
                b.Panel.SetOpen(true); yield return Wait(() => b.Panel.FullyOpen, "open editor");
                var command = PeriodChecks.Draft(b, "negative", "light");
                Check(!show.Playing, "unspoken draft does not play");
                p.view.rotation = Quaternion.Euler(8, p.view.eulerAngles.y + 65, 3); p.AdoptCurrentView();
                b.State.Speak(command.Id); yield return Wait(() => show.Playing, "period starts presentation");
                var start = p.view.rotation; var position = p.view.position;
                Point(show.FocusTarget(command), e.chamberLight.surface.bounds.center, "real changing chamber lamp requests focus");
                yield return Wait(() => show.CanInterrupt, "apply after camera enter");
                var angles = start.eulerAngles; var now = p.view.eulerAngles;
                Check(Vector3.Angle(p.view.forward, e.chamberLight.surface.bounds.center - p.view.position) < .1f, "camera centres the chamber lamp");
                Check(Mathf.Abs(Mathf.DeltaAngle(angles.z, now.z)) < .01f && Vector3.Distance(position, p.view.position) < .001f, "focus preserves roll and position");
                yield return Wait(() => b.State.Find(command.Id) == null, "short command retires during its shot");
                Check(show.Playing && p.CinematicLocked, "command retirement leaves the camera timeline running");
                var bar = (RectTransform)show.transform.Find("V5 sentence letterbox/Bottom");
                yield return Wait(() => bar.anchorMax.y > 0 && bar.anchorMax.y < show.settings.timing.letterbox, "bars slide out after command retirement");
                yield return Wait(() => !show.Playing && e.chamberLight.Brightness == 0, "normal completion");
                e.chamberLight.fadeDuration = lampFade;
                Check(!p.CinematicLocked && !b.Panel.InputBlocked && !b.Panel.IsOpen, "normal completion restores gameplay");

                b.Panel.SetOpen(true); yield return Wait(() => b.Panel.FullyOpen, "reopen editor");
                command = VitruvianChecks.Say(b, "positive", "light");
                yield return Wait(() => show.Playing, "start light-on shot");
                Point(show.FocusTarget(command), e.chamberLight.surface.bounds.center, "candidate exists during feedback");
                show.settings = noChamber; // Resolve the configuration after feedback.
                start = p.view.rotation; position = p.view.position;
                yield return Wait(() => show.CanInterrupt, "no focus still applies sentence");
                Check(Quaternion.Angle(start, p.view.rotation) < .01f && Vector3.Distance(position, p.view.position) < .001f, "missing source keeps view");
                Check(e.sentenceRuntime.HasEffect(CognitionSignal.LightOn), "camera registration does not narrow execution");
                Check(show.InterruptForEditing() && b.Panel.IsOpen && !p.CinematicLocked && !b.Panel.InputBlocked, "interrupt restores editor");
                show.settings = originalSettings;
                yield return Wait(() => e.chamberLight.Brightness == 1, "effect continues after interruption");

                var all = Space.All | Space.Playground | Space.Gallery | Space.Garden | Space.Vitruvian;
                foreach (var words in new[] { "negative door", "light move door", "light world", "light light", "light door", "light floor" })
                    foreach (Space room in new[] { Space.Chamber, Space.FirstPath, Space.SphereRoom, Space.ReturnPath, Space.FarRoom, Space.Ascent, Space.Playground, Space.Gallery })
                        Check(!Resolve(e, Probe(e, words), room, all).HasValue, "current-view policy: " + words + " / " + room);
                var onDoor = Probe(e, "positive door");
                Point(Resolve(e, onDoor, Space.FirstPath, all), j.DarkEntrance.Leaf.position, "white-door hint");
                Check(!Resolve(e,onDoor,Space.ApproachPath,all).HasValue,"sensor lift gives no manual open hint");
                Check(!Resolve(e, onDoor, Space.FarRoom, all).HasValue, "unpowered charge door offers no hint");
                Point(Resolve(e, Probe(e, "floor move"), Space.ReturnPath, all), j.Platform.Deck.bounds.center, "platform hint");
                yield return ChargeDoorChecks.UnlockLessonPath(e);
                b.State.TryAcquireWord("camera.move",b.Catalog.Word("move"));
                yield return DarkRoomFocus(e);
                j.SetDoor(true);
                yield return Wait(()=>j.DoorProgress==1,"unlock platform");
                yield return SphereFocus(e);
                p.Teleport(j.Root.TransformPoint(new Vector3(0,.1f,j.pathLength-3)),j.Root.rotation);
                yield return Wait(()=>j.PlayerSpace==Space.FirstPath,"return to corridor for remote-only movement");
                b.Panel.SetOpen(true);
                yield return Wait(()=>b.Panel.FullyOpen,"visible panel for remote-only movement");
                int strong=e.feedback.StrongCount;
                var remote=VitruvianChecks.Say(b,"floor","move");
                yield return Wait(()=>j.Platform.MotionOutput.HasMotion(SentenceMotion.Floor),"remote platform starts moving");
                var word=b.GroupRect(remote.Id).GetComponentInChildren<CenteredSymbolImage>();
                yield return Wait(()=>Mathf.Abs(word.canvasRenderer.GetAlpha()-.62f)<.01f,"remote words use middle opacity");
                Check(b.Panel.IsOpen && !show.Playing && e.feedback.StrongCount==strong+1 &&
                    e.sentenceRuntime.SustainsFeedback(remote),"remote platform gives stars without a cutscene");
                p.Teleport(j.Platform.Deck.bounds.center+Vector3.up*.4f,j.Root.rotation*Quaternion.Euler(0,65,0));
                yield return Wait(()=>j.PlayerSpace==Space.ReturnPath && word.canvasRenderer.GetAlpha()>.99f,"enter platform space and brighten the running sentence");
                Check(!show.Playing && remote.Spoken,"crossing refreshes feedback without another presentation");
                b.State.Unsay(remote.Id);
                yield return null;
                var swing = VitruvianChecks.Say(b, "door", "move");
                yield return Wait(() => j.WhiteDoorMotionOutput.HasMotion(SentenceMotion.Door), "white door swings from the rail platform");
                var doorWord = b.GroupRect(swing.Id).GetComponentInChildren<CenteredSymbolImage>();
                yield return Wait(() => Mathf.Abs(doorWord.canvasRenderer.GetAlpha() - .62f) < .01f, "white door feedback on the platform uses middle opacity");
                Check(!show.Playing && b.Panel.IsOpen && e.sentenceRuntime.SustainsFeedback(swing),
                    "unlocking the rail corridor does not make the white door local there");
                foreach (var side in new[] { Space.SphereRoom, Space.LessonPath })
                {
                    float offset = side == Space.SphereRoom ? 2 : -2;
                    p.Teleport(j.Root.TransformPoint(new Vector3(0, .1f, j.TutorialStart + offset)), j.Root.rotation);
                    yield return Wait(() => j.PlayerSpace == side && doorWord.canvasRenderer.GetAlpha() > .99f,
                        "white door feedback is local on the " + side + " side");
                }
                b.State.Unsay(swing.Id);
                p.Teleport(j.Platform.Deck.bounds.center + Vector3.up * .4f, j.Root.rotation);
                yield return Wait(() => j.PlayerSpace == Space.ReturnPath, "return to rail platform");
                p.view.rotation=j.Root.rotation*Quaternion.Euler(-5,65,2);
                p.AdoptCurrentView();
                VitruvianChecks.Say(b,"floor","move");
                yield return Wait(()=>show.Playing,"platform presentation starts");
                angles=p.view.eulerAngles;
                yield return Wait(()=>show.CanInterrupt,"platform presentation aims");
                now=p.view.eulerAngles;
                float forward=Quaternion.LookRotation(j.Platform.TravelDirection).eulerAngles.y;
                Check(Mathf.Abs(Mathf.DeltaAngle(forward,now.y))<.1f && Mathf.Abs(Mathf.DeltaAngle(angles.z,now.z))<.01f &&
                    Mathf.Abs(Mathf.DeltaAngle(58,now.x))<.1f,"platform faces its direction of travel and looks toward the feet");
                Result = "PASS: local output filters, named groups, key objects and shot profiles, centred chamber and exit-sphere shots, forward-facing platform, scope-independent execution, current-view fallback, completion and interruption";
            }
            finally { e.chamberLight.fadeDuration = lampFade; show.settings = originalSettings; UnityEngine.Object.Destroy(noChamber); show.Cancel(); p.MovementLocked = false; }
        }
    }
}
