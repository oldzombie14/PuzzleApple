using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using PuzzleApple.V5.Cognition;
using PuzzleApple.V5.Playground;
using Space = PuzzleApple.V5.PassageJourney.LightSpace;

namespace PuzzleApple.V5.Editor
{
    public static class ChapterLessonChecks
    {
        public static string Result {get;private set;}
        static void Check(bool pass,string label)
        {
            if(!pass){Result="FAIL: "+label;throw new InvalidOperationException(Result);}
        }
        static IEnumerator Until(Func<bool> condition,string label)
        {
            Result=label;
            float deadline=Time.realtimeSinceStartup+45;
            while(!condition() && Time.realtimeSinceStartup<deadline)yield return null;
            Check(condition(),label);
        }
        public static void Run()
        {
            var entry=UnityEngine.Object.FindFirstObjectByType<WorldEntry>();
            entry.StartCoroutine(Route(entry,false));
        }
        public static void RunThroughGallery()
        {
            var entry=UnityEngine.Object.FindFirstObjectByType<WorldEntry>();
            entry.StartCoroutine(Route(entry,true));
        }
        static IEnumerator Route(WorldEntry e,bool continueThroughGallery)
        {
            e.OpenWorld(-1);
            yield return Until(()=>e.room.Opened && !e.Busy && e.playground.Prepared,"prepare playground frame");
            e.board.Panel.SetOpen(false);
            int switches=0;
            bool firstGallery=true;
            string uncovered=null;
            void OnSwitch(Scene from,Scene to)
            {
                bool white=from==e.gameObject.scene || to.name=="ChapterII" && firstGallery;
                if(to.name=="ChapterII")firstGallery=false;
                var curtain=e.blackBackground;
                if(!e.playground.Transitioning || !e.player.CinematicLocked || !e.board.Panel.InputBlocked ||
                    !curtain.isActiveAndEnabled || curtain.color!=(white?Color.white:Color.black))
                    uncovered=from.name+" to "+to.name;
                switches++;
            }
            SceneManager.activeSceneChanged+=OnSwitch;
            try
            {
                yield return WhiteAscentChecks.Leave(e);
                var world=e.playground.World;
                var music=e.MusicPlayer.GetComponents<AudioSource>().Single(a=>a.clip==world.music.clip);
                Check(music.isPlaying && music.loop && music.clip.length>10,"playground song is playing in loop mode");
                music.time=music.clip.length-1.5f;
                yield return Until(()=>music.isPlaying && music.time<3,"playground song wraps past its end");
                float afterWrap=music.time;
                yield return Until(()=>music.time>afterWrap+.4f,"playground song advances after wrapping");
                var region=world.GetComponent<WorldDropRegion>();
                var playgroundLamp=world.field.Spawn(world.exit.position+Vector3.up,0,InstanceShape.Cube,region);
                yield return ChapterChecks.Cross(e,world.chapterFrame);
                yield return Until(()=>e.playground.InLesson && !e.playground.Transitioning,"first entry from playground");
                var firstRoom=e.playground.Lesson;
                var firstMirror=firstRoom.transform.Find("Mirror chamber/Original mirror");
                var mirrorStart=firstMirror.localPosition;
                Check(firstRoom.CollectMirror(),"collect mirror mirror on the first visit");
                var shift=VitruvianChecks.Say(e.board,"mirror","move");
                yield return Until(()=>Vector3.Distance(firstMirror.localPosition,mirrorStart)>.15f,"move the first mirror before leaving");
                e.board.State.ReturnToLibrary(shift.Id,0,true);
                yield return WalkThroughLessonMirror(e);
                yield return Until(()=>e.playground.IsOutside && !e.playground.Transitioning,"first lesson mirror returns to playground");
                yield return ChapterChecks.Cross(e,world.chapterFrame);
                yield return Until(()=>e.playground.InLesson && !e.playground.Transitioning,"re-enter the teaching chamber");
                var freshRoom=e.playground.Lesson;
                Check(!firstRoom && freshRoom.transform.Find("Mirror chamber/Original mirror").localPosition==mirrorStart &&
                    freshRoom.transform.Find("Mirror chamber/Reflected mirror").gameObject.activeSelf &&
                    !e.board.State.HasAcquired(freshRoom.mirrorLesson.acquisitionId) && e.board.State.Knows("mirror"),
                    "the chamber starts fresh with a collectible mirror and retained vocabulary");
                yield return Traverse(e,true,continueThroughGallery);
                var hiddenField=e.playground.Lesson.Field;
                if(new UnityEditor.SerializedObject(e).FindProperty("endExhibitionAtPlatform").boolValue){
                    Check(switches==4 && uncovered==null && e.playground.InLesson && !e.playground.InChapter &&
                        e.player.CinematicLocked && e.board.Panel.InputBlocked &&
                        !e.blackBackground.gameObject.activeSelf && GameObject.Find("Temporary exhibition end"),
                        "landing on the star platform seals the lesson before the gallery");
                    Result="PASS: mirror return, floor emission, frozen reflections, charge and exhibition end on landing";
                    yield break;
                }
                Check(PlayerInstance.Remaining==PlayerInstance.Limit && hiddenField.PlayerCount==0,"gallery arrival reclaims lesson instances");
                yield return ChapterChecks.WalkToMirror(e,e.playground.Chapter);
                yield return Until(()=>e.playground.InLesson && !e.playground.Transitioning,"gallery mirror returns to the teaching chamber");
                yield return WalkThroughLessonMirror(e);
                yield return Until(()=>e.playground.InChapter && !e.playground.Transitioning,"visited chamber mirror returns to gallery");
                Check(PlayerInstance.Remaining==PlayerInstance.Limit && !playgroundLamp && hiddenField.PlayerCount==0,"return with clean capacity and no previous instance");
                Check(switches==7 && uncovered==null,"all seven scene changes are opaque with the correct colour and input locked: "+uncovered);
                Check(!e.player.CinematicLocked && !e.board.Panel.InputBlocked && !e.blackBackground.gameObject.activeSelf,
                    "mirror return restores input and removes the curtain");
            }
            finally{SceneManager.activeSceneChanged-=OnSwitch;}
            Result="PASS: frame, mirror takeover, global budget, charge, slot recovery, failed ride, respawn, ascent and gallery return";
        }
        internal static IEnumerator WalkThroughLessonMirror(WorldEntry e)
        {
            var mirror=e.playground.Lesson.transform.Find("Mirror chamber/Original mirror");
            var inward=-mirror.forward;
            var feet=mirror.position+mirror.forward*1.25f-Vector3.up*e.player.view.localPosition.y;
            e.board.Panel.SetOpen(false);
            e.player.Teleport(feet,Quaternion.LookRotation(inward));
            yield return null;yield return null;
            e.player.GetComponent<CharacterController>().Move(inward*1.4f);
            yield return null;
        }
        public static IEnumerator Traverse(WorldEntry e,bool exerciseFailure=false,bool continueThroughGallery=true)
        {
            if(continueThroughGallery){
                // Gallery authoring checks exercise the rooms beyond the temporary exhibition end.
                var settings=new UnityEditor.SerializedObject(e);
                settings.FindProperty("endExhibitionAtPlatform").boolValue=false;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            var pass=e.playground;
            yield return Until(()=>pass.InLesson && !pass.Transitioning,"enter mirror lesson");
            var lesson=pass.Lesson;var state=e.board.State;var player=e.player;
            if(exerciseFailure){
                yield return Until(()=>pass.Chapter && pass.Garden && pass.Vitruvian,"read the gallery during the lesson");
                Check(!pass.Chapter.gameObject.activeInHierarchy && !pass.Garden.gameObject.activeInHierarchy &&
                    !pass.Vitruvian.gameObject.activeInHierarchy && SceneManager.GetActiveScene()==lesson.gameObject.scene,
                    "prefetched rooms stay dormant while the lesson owns the scene");
            }
            if(!state.HasAcquired(lesson.mirrorLesson.acquisitionId)){
                var mirror=lesson.transform.Find("Mirror chamber/Original mirror");
                player.view.LookAt(mirror.position);player.AdoptCurrentView();
                e.board.Panel.SetOpen(false);Cursor.lockState=CursorLockMode.Locked;
                yield return null;
                Check(e.chamberLight.TryCollect(),"turn back and collect the entry mirror");
                yield return Until(()=>state.Groups.Any(g=>g.Effective && g.RuleId=="mirror.mirror"),"world mirror sentence taken over");
                var group=state.Groups.First(g=>g.RuleId=="mirror.mirror");
                state.ReturnToLibrary(group.Id,0,true);
                var imageMirror=lesson.transform.Find("Mirror chamber/Reflected mirror");
                yield return Until(()=>!imageMirror.gameObject.activeSelf && mirror.gameObject.activeSelf,"the mirror behind the arrival survives disassembly");
                e.board.Panel.SetOpen(false);
            }
            CognitionState.Group Say(params string[] words)=>VitruvianChecks.Say(e.board,words);
            if(exerciseFailure){
                var floorSupply=Say("light","floor");
                yield return Until(()=>lesson.Energy==2 && lesson.Charge>.25f,"floor adds one point to the initial lamp");
                state.ReturnToLibrary(floorSupply.Id,0,true);
                yield return Until(()=>lesson.Energy==1 && !e.sentenceRuntime.presentation.Playing,"removing lit floor removes its point");
                var original=lesson.transform.Find("Mirror chamber/Original mirror");
                var initial=original.localPosition;
                var motion=Say("mirror","move");
                yield return Until(()=>Vector3.Distance(original.localPosition,initial)>.12f,"physical mirror moves along wall");
                state.ReturnToLibrary(motion.Id,0,true);
                yield return null;
                var stopped=original.localPosition;
                yield return new WaitForSeconds(.2f);
                Check(original.localPosition==stopped && stopped.z==initial.z,"mirror holds its wall and pauses after disassembly");
            }
            var mirrorLights=Say("mirror","light");
            yield return Until(()=>lesson.Energy==2,"reflect the original cube");
            if(exerciseFailure){
                var field=lesson.Field;
                var capacity=PlayerInstance.Remaining;
                Check(capacity==PlayerInstance.Limit && pass.World.field.PlayerCount==0,"chapter entry reclaims playground lamps");
                yield return Until(()=>!e.sentenceRuntime.presentation.Playing && !e.board.Panel.InputBlocked,
                    "mirror presentation releases editing");
                state.Unsay(mirrorLights.Id);
                yield return Until(()=>lesson.Energy==1 && lesson.transform.Find("Mirror chamber/Reflected lamps").childCount==0,
                    "remove reflected lamps before dropping a new light");
                var freeze=Say("negative","move");
                yield return Until(()=>e.sentenceRuntime.MotionFrozen,"freeze before creating mirror lamps");
                Check(state.Speak(mirrorLights.Id),"mirror light can be spoken during freeze");
                yield return Until(()=>lesson.Energy==2,"a frozen mirror lamp fades in and supplies the door");
                state.Unsay(mirrorLights.Id);
                yield return Until(()=>lesson.Energy==1 && lesson.transform.Find("Mirror chamber/Reflected lamps").childCount==0,
                    "a frozen mirror lamp also fades out");
                state.Unsay(freeze.Id);
                player.Teleport(lesson.transform.TransformPoint(new Vector3(0,.08f,1.4f)),Quaternion.Euler(0,104,0));
                e.board.Panel.SetOpen(true);
                yield return Until(()=>e.board.Panel.FullyOpen && !e.board.Panel.InputBlocked,"open library for a world drop");
                var screen=new Vector2(.76f*Screen.width,.5f*Screen.height);
                Check(pass.TryDropShape(InstanceShape.Cube,screen),"drop drawer cube into the chamber");
                var created=field.ActiveLamps.FirstOrDefault(l=>l.GetComponent<PlayerInstance>());
                Check(created,"shape choice created a lamp in the box");
                e.board.Panel.SetOpen(false);
                yield return Until(()=>lesson.Energy==2 && created.RevealAmount==1,"the newly dropped original lights before mirroring");
                mirrorLights=Say("mirror","light");
                yield return Until(()=>lesson.Energy==4,"newly placed lamp and image charge the door");
                var images=lesson.transform.Find("Mirror chamber/Reflected lamps");
                var mirroredPosition=lesson.transform.InverseTransformPoint(created.transform.position);
                mirroredPosition.z=-mirroredPosition.z;
                var image=images.GetComponentsInChildren<MeshRenderer>().OrderBy(r=>Vector3.Distance(r.transform.position,
                    lesson.transform.TransformPoint(mirroredPosition))).First();
                yield return Until(()=>created.RevealAmount==1 && image.sharedMaterial==created.surface.sharedMaterial &&
                    image.sharedMaterial.IsKeywordEnabled("_EMISSION") && image.sharedMaterial.GetColor("_EmissionColor").maxColorComponent>1 &&
                    image.GetComponentInChildren<Light>().intensity>0,"created mirror lamp has the original HDR surface and local light");
                var far=field.transform.TransformPoint(new Vector3(-2,1,-1.5f));
                var second=field.Spawn(far,0,InstanceShape.Sphere,lesson.Region);
                var third=field.Spawn(far+Vector3.forward,0,InstanceShape.Octahedron,lesson.Region);
                var fourth=field.Spawn(far+Vector3.back,0,InstanceShape.Cube,lesson.Region);
                Check(second && third && fourth && !field.Spawn(far,0,InstanceShape.Cube,lesson.Region),"all four slots are available inside the new chapter");
                Check(lesson.Energy==4,"out-of-range lamps do not charge");
                var gather=Say("light","move","door");
                yield return Until(()=>state.Find(gather.Id)==null && lesson.Energy>=6,"known directed command gathers remote lamps");
                foreach(var lamp in new[]{created,second,third,fourth})lamp.GetComponent<PlayerInstance>().Recover(0);
                yield return Until(()=>PlayerInstance.Remaining==capacity && lesson.Energy==2,"recovering originals releases slots and images");
                var darken=Say("negative","light");
                yield return Until(()=>state.Find(darken.Id)==null && lesson.Field.stateSource.IsOff,"switch off the chamber lamps behind the closed door");
                Check(lesson.lift.Brightness==1,"the isolated stars keep their own brightness");
                Check(lesson.FloorTarget.Apply(lesson.Region),"apply a light directly to the black box floor");
                yield return Until(()=>lesson.FloorTarget.EmitsLight,"hand-lit floor begins to emit");
                var boost=Say("light","light");
                yield return Until(()=>boost.Effective && e.sentenceRuntime.LampBoost(Space.ChapterLesson)>1.2f,
                    "the hand-lit floor alone accepts the light boost");
                Check(!e.Entities.QueryEntities(Space.Starfield,SentenceCapabilityCatalog.Default.light)
                    .Any(target=>target.Endpoint==lesson.FloorTarget),"floor light stays in its own space");
                lesson.FloorTarget.Recover(0);
                yield return Until(()=>!lesson.FloorTarget.EmitsLight && !boost.Spoken,"boost loses its last light after recovery");
                var relight=Say("positive","light");
                yield return Until(()=>state.Find(relight.Id)==null && lesson.Energy==2,"restore chamber supply");
            }
            // Exercise the far side of the proximity sensor before charging the door.
            player.Teleport(lesson.transform.TransformPoint(new Vector3(-1.2f,.08f,0)),lesson.transform.rotation);
            yield return Until(()=>lesson.Openness==0,"close the door outside its proximity sensor");
            Say("light","door");
            var slab=lesson.transform.Find("Mirror chamber/Charge door/Charge door slab").GetComponent<Renderer>();
            var ink=new MaterialPropertyBlock();
            yield return Until(()=>{
                slab.GetPropertyBlock(ink);
                float glow=ink.GetFloat("_ChargeDoorEmission");
                return glow>0 && glow<e.journey.EndingDoor.doorEmission;
            },"mirror lesson door fades in");
            yield return Until(()=>lesson.Energy==4,"two lamps and the illuminated door supply four points");
            float startCharge=lesson.Charge;
            float startedAt=Time.time;
            yield return Until(()=>lesson.Charge==1,"the black box meter reaches full");
            float expectedSeconds=(1-startCharge)/DoorChargeSettings.Shared.chargeRate;
            Check(Mathf.Abs(Time.time-startedAt-expectedSeconds)<=Time.deltaTime+.002f,"the black box fills at the shared Chapter I rate");
            Check(slab.sharedMaterial==e.journey.roomMaterial && slab.sharedMaterial.GetFloat("_Smoothness")==0,
                "lesson uses the matte white Chapter I charge door finish");
            ChargeDoorChecks.CheckDoorAppearance(e.journey,slab.transform.parent,slab.transform,false,lesson.doorSlabMaterial);
            Check(lesson.Openness==0,"full charge waits for the rider to approach");
            Check(e.journey.SentenceScope()==Space.ChapterLesson,"closed door keeps the starfield outside the chamber scope");
            e.board.Panel.SetOpen(false);
            var deck=lesson.GetComponentsInChildren<BoxCollider>().Where(c=>lesson.lift.IsDeck(c))
                .OrderBy(c=>(c.bounds.center-lesson.Ground.bounds.center).sqrMagnitude).First();
            var dock=deck.bounds.center;
            Check((deck.bounds.size-e.journey.Platform.Deck.bounds.size).sqrMagnitude<.0001f,"boards share dimensions");
            Check(Mathf.Abs(deck.bounds.min.x-lesson.Ground.bounds.max.x-e.journey.platformDockGap)<.003f,"dock gap matches the Chapter I platform");
            player.Teleport(lesson.transform.TransformPoint(new Vector3(lesson.chamberSize*.5f-.45f,.08f,0)),lesson.transform.rotation*Quaternion.Euler(0,90,0));
            yield return Until(()=>lesson.Openness==1,"approaching the charged door raises it without a sentence");
            player.Teleport(lesson.transform.TransformPoint(new Vector3(-1.2f,.08f,0)),lesson.transform.rotation);
            yield return Until(()=>lesson.Openness==0,"stepping beyond the proximity radius closes the charged door");
            player.Teleport(lesson.transform.TransformPoint(new Vector3(lesson.chamberSize*.5f-.22f,.08f,0)),lesson.transform.rotation*Quaternion.Euler(0,90,0));
            yield return Until(()=>lesson.Openness==1 && player.GetComponent<CharacterController>().isGrounded,"ready to jump through open door");
            Check(!GameObject.Find("Temporary exhibition end"),"opening the door leaves the lesson playable");
            var walk=typeof(FirstPersonController).GetMethod("AdvanceMovement",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            for(int i=0;i<120;i++)
                walk.Invoke(player,new object[]{i<68?Vector2.up:Vector2.zero,true,1f/120,i==0});
            yield return Until(()=>player.StandingOn(deck),"board the floor");
            if(new UnityEditor.SerializedObject(e).FindProperty("endExhibitionAtPlatform").boolValue){
                yield return Until(()=>GameObject.Find("Temporary exhibition end"),"show the exhibition page on first landing");
                yield break;
            }
            const Space bothSides=Space.ChapterLesson|Space.Starfield;
            Check(e.journey.PlayerSpace==Space.Starfield && e.journey.SentenceScope()==bothSides &&
                e.sentenceRuntime.SustainsFeedback(mirrorLights),"open door keeps the chamber mirror responding to the rider");
            Check(!slab.forceRenderingOff && !lesson.Ground.GetComponent<Renderer>().forceRenderingOff &&
                !lesson.Field.ActiveLamps.First().surface.forceRenderingOff,"room, slab and lamps still render from the board");
            var star=lesson.GetComponentsInChildren<MeshFilter>().First(s=>s.name=="Rising star" &&
                Vector3.Distance(s.transform.position,player.view.position)<28 && s.transform.position.x>player.view.position.x+2 &&
                s.transform.position.y>player.view.position.y+.5f && s.transform.position.y<lesson.lift.whiteLayerHeight);
            var ray=new Ray(player.view.position,(star.transform.position-player.view.position).normalized);
            Check(lesson.WordAt(ray,40,out _,out _)=="light" && !star.GetComponentInParent<ObservableBehaviour>(),
                "rising star offers light without the move lesson");
            if(exerciseFailure){
                // Keep enough real supply for the sensor to reopen from outside after the mirror images disappear.
                lesson.Field.Spawn(lesson.Field.ActiveLamps.First().transform.position+lesson.transform.right*.3f,.25f);
                var darkBoard=deck.bounds.center;
                var lampDrift=Say("light","move");
                yield return Until(()=>e.sentenceRuntime.SustainsFeedback(lampDrift) &&
                    lesson.Field.ActiveLamps.Any(l=>l.GetComponent<LightMotion>().Moving),"open door lets light move reach the chamber lamps");
                yield return new WaitForSeconds(.35f);
                Check(!e.sentenceRuntime.Emits(SentenceCapabilityCatalog.Default.floor,Space.Starfield) &&
                    Vector3.Distance(deck.bounds.center,darkBoard)<.001f,"unlit board stays docked during light move");
                state.Unsay(lampDrift.Id);
                var floorGlow=Say("light","floor");
                yield return Until(()=>e.sentenceRuntime.Emits(SentenceCapabilityCatalog.Default.floor,Space.Starfield),"the board is lit");
                var driftByLight=Say("light","move");
                yield return Until(()=>e.sentenceRuntime.SustainsFeedback(driftByLight),"light move owns the lit board");
                var blockedRise=Say("floor","mirror","light");
                Check(!blockedRise.Spoken && state.CanPrompt(blockedRise),"a lit board already drifting cannot mirror the ascent");
                state.Unsay(driftByLight.Id);
                Check(state.Speak(blockedRise.Id),"the ascent can be retried after releasing the board");
                yield return Until(()=>e.sentenceRuntime.SustainsFeedback(blockedRise),"the retried ascent owns the board");
                state.Unsay(blockedRise.Id);
                state.Unsay(floorGlow.Id);
                var drift=Say("floor","move");
                yield return Until(()=>pass.Transitioning && pass.InLesson && player.transform.position.y<lesson.lift.whiteLayerHeight,
                    "random ride dissolves below the veil and the fall fades to black");
                yield return Until(()=>!pass.Transitioning && player.transform.position.y>-.1f &&
                    Vector3.Distance(player.transform.position,dock)<1.1f,"recover at replacement board");
                state.ReturnToLibrary(drift.Id,0,true);
                yield return Until(()=>lesson.Openness==1 && e.journey.SentenceScope()==bothSides,"regain the chamber from the replacement board");
                Check(state.CanPrompt(mirrorLights) && state.Speak(mirrorLights.Id),"reconnecting requires another click for the mirror");
                yield return Until(()=>e.sentenceRuntime.SustainsFeedback(mirrorLights),"mirroring restarts after the click");
            }
            if(exerciseFailure)lesson.Field.Spawn(lesson.transform.TransformPoint(new Vector3(-2,1,-1.5f)),0,InstanceShape.Cube,lesson.Region);
            var ascent=Say("floor","mirror","light");
            yield return Until(()=>lesson.Openness>0 && lesson.Openness<1 && player.transform.position.y>1,"door descending during the ride");
            Check(e.journey.SentenceScope()==bothSides,"partly open door still connects the chamber to the board");
            yield return Until(()=>lesson.Openness==0 && !e.sentenceRuntime.HasEffect(CognitionSignal.MirrorLight,Space.ChapterLesson),
                "door shuts and removes the chamber from the spoken mirror sentence");
            yield return Until(()=>state.CanPrompt(mirrorLights),"isolated mirror returns to a draft");
            Check(e.journey.SentenceScope()==Space.Starfield && !e.sentenceRuntime.SustainsFeedback(mirrorLights)
                && e.sentenceRuntime.SustainsFeedback(ascent) && lesson.DoorLit,"the board and boundary door keep responding after the indoor mirror stops");
            yield return Until(()=>lesson.transform.Find("Mirror chamber/Reflected lamps").childCount==0,"disconnected mirror lamps fade out");
            if(exerciseFailure){
                var ridden=lesson.GetComponentsInChildren<BoxCollider>().First(c=>lesson.lift.IsDeck(c) && player.StandingOn(c));
                float height=ridden.bounds.max.y;
                float offset=player.view.position.y-height;
                yield return Until(()=>{
                    Check(player.StandingOn(ridden) && Mathf.Abs(player.view.position.y-ridden.bounds.max.y-offset)<.003f,
                        "rising floor holds the same distance from the rider's camera");
                    return ridden.bounds.max.y>=height+1;
                },"sample one metre of uninterrupted ascent");
            }
            yield return Until(()=>pass.InChapter && !pass.InLesson && !pass.Transitioning,"ride through white into gallery");
            Check(Vector3.Distance(e.player.transform.position,pass.Chapter.arrival.position)<1,"arrive at the original mirror spawn");
            Check(pass.Chapter.box.Opened && pass.Chapter.box.movingColliders.All(c=>!c.enabled),"white fade reveals the open gallery");
            Check(state.Groups.Count==0 && state.Knows("mirror") && pass.Garden.GetComponent<GardenField>().GrowthTime==0,
                "the lift clears all sentences before the gallery can grow its seed");
        }
    }
}
