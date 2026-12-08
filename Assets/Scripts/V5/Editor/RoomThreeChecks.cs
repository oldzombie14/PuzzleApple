using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using PuzzleApple.V5.Cognition;
using Space=PuzzleApple.V5.PassageJourney.LightSpace;

namespace PuzzleApple.V5.Editor
{
    public static class RoomThreeChecks
    {
        public static string Result {get;private set;}
        static void Check(bool ok,string message){if(ok)return;Result="FAIL: "+message;throw new Exception(Result);}
        static IEnumerator Wait(Func<bool> ready,string label,float seconds=40,Func<string> details=null){
            float end=Time.realtimeSinceStartup+seconds;while(!ready()&&Time.realtimeSinceStartup<end)yield return null;
            if(!ready())Check(false,details==null?label:label+" ("+details()+")");
        }
        public static void Run(){Result="Running";var e=UnityEngine.Object.FindFirstObjectByType<WorldEntry>();e.StartCoroutine(Entrance(e));}
        public static void RunLightEligibility(){Result="Running";var e=UnityEngine.Object.FindFirstObjectByType<WorldEntry>();e.StartCoroutine(LightEligibility(e));}
        static IEnumerator SampleCube(DriftingLight lamp,bool moving,string label){
            var body=lamp.GetComponent<Rigidbody>();
            body.position=lamp.journey.Root.TransformPoint(new Vector3(0,5,lamp.journey.RoomStart+6));
            Physics.SyncTransforms();yield return new WaitForSecondsRealtime(.06f);
            var start=body.position;yield return new WaitForSecondsRealtime(.2f);
            Check(moving?Vector3.Distance(start,body.position)>.02f:Vector3.Distance(start,body.position)<.001f,label);
        }
        static IEnumerator LightEligibility(WorldEntry e){
            e.OpenWorld(-1);yield return Wait(()=>e.room.Opened&&!e.Busy,"open ChapterOne");
            var j=e.journey;var b=e.board;var s=b.State;var rt=e.sentenceRuntime;
            Check(j.Lamps.All(l=>Vector3.Dot(l.GetComponent<Rigidbody>().rotation*Vector3.one.normalized,Vector3.down)>.999f),
                "drifting cubes retain their tip-down physics pose after initialization");
            rt.presentation.enabledShots=false;b.Panel.SetOpen(false);e.player.MovementLocked=true;
            // Learn and use move before Room 3 is unlocked, as in the normal route.
            var earlier=VitruvianChecks.Say(b,"light","move");
            yield return ChargeDoorChecks.UnlockLessonPath(e);
            j.SetDoor(true);yield return Wait(()=>j.DoorProgress==1,"unlock tutorial");
            yield return ChargeDoorChecks.UnlockEntrance(e);
            e.player.Teleport(j.Root.TransformPoint(new Vector3(0,.1f,j.RoomStart+3)),j.Root.rotation);yield return null;
            var lamp=j.Lamps[0];Check(j.Brightness==0,"Room 3 stays dark");
            yield return SampleCube(lamp,true,"dark cube keeps its own motion while global light move exists");
            var detached=s.Detach(earlier.Id,earlier.Words.Last().Id);
            yield return SampleCube(lamp,true,"splitting light move does not stop a dark cube");
            Check(!j.FarRoomMotionOutput.ControlsLamps,"dark cubes were not recorded as light-motion targets");
            s.ReturnToLibrary(detached.Id,0,true);s.ReturnToLibrary(earlier.Id,0,true);
            j.SetLights(false,PassageJourney.LightSpace.All);
            yield return Wait(()=>!j.Lights(PassageJourney.LightSpace.All).Any(l=>l.WouldChange(false)),"all reachable lights off");
            var freeLamps=j.CaptureState();
            foreach(var target in new[]{"door","floor","light"}){
                var directed=VitruvianChecks.Say(b,"light","move",target);
                yield return SampleCube(lamp,true,"dark cube ignores light move "+target);
                if(target=="door")Check(j.Lamps.All(l=>!l.Docked && l.GetComponent<DoorPowerSource>().PointsFor(j.EndingDoor.Meter)==0),"waiting for light leaves dark lamps undocked and supplies no power");
                Check(!directed.Spoken && !s.JudgementLocked,"no lit subject leaves a draft");
                var relight=VitruvianChecks.Say(b,"positive","light");
                yield return Wait(()=>s.Find(relight.Id)==null && s.CanPrompt(directed),"relight restores the prompt");
                Check(!directed.Spoken && s.Speak(directed.Id),"explicit retry after relighting");
                yield return Wait(()=>s.Find(directed.Id)==null,"relit directed movement completes: "+target,65);
                var darken=VitruvianChecks.Say(b,"negative","light");
                yield return Wait(()=>s.Find(darken.Id)==null,"darken before next sample");
                Check(j.TryRestoreState(freeLamps),"restore free cubes for an independent dark sample");
            }
            var freeze=VitruvianChecks.Say(b,"negative","move");
            yield return SampleCube(lamp,false,"no move still freezes dark cubes");s.ReturnToLibrary(freeze.Id,0,true);
            yield return SampleCube(lamp,true,"dark cube resumes after no move");
            var move=VitruvianChecks.Say(b,"light","move");
            var on=VitruvianChecks.Say(b,"positive","light");yield return Wait(()=>j.Brightness==1 && s.Find(on.Id)==null,"light the cubes");
            Check(s.CanPrompt(move) && s.Speak(move.Id),"start drift explicitly after relighting");
            yield return SampleCube(lamp,true,"lit cube follows light move");
            detached=s.Detach(move.Id,move.Words.Last().Id);
            yield return SampleCube(lamp,false,"splitting light move pauses a lit cube");
            var off=VitruvianChecks.Say(b,"negative","light");yield return Wait(()=>j.Brightness==0 && s.Find(off.Id)==null,"extinguish controlled cubes");
            yield return SampleCube(lamp,true,"dark cube is no longer held by the removed light move");
            on=VitruvianChecks.Say(b,"positive","light");yield return Wait(()=>j.Brightness==1 && s.Find(on.Id)==null,"relight controlled cubes");
            yield return SampleCube(lamp,false,"relighting preserves the paused light-motion state");
            var heading=lamp.direction;s.JoinAndSpeak(detached.Id,move.Id,false);
            yield return SampleCube(lamp,true,"rejoined light move resumes the lit cube");
            Check(Vector3.Dot(heading,lamp.direction)>.99f,"resume preserves cube direction");
            Result="PASS: dark cubes ignore light motion and splitting, directed dark commands do not park them, no move still freezes, lit split/relight/resume preserves state";
        }
        public static void RunFirstReveal(){Result="Running";var e=UnityEngine.Object.FindFirstObjectByType<WorldEntry>();e.StartCoroutine(FirstReveal(e));}
        static IEnumerator FirstReveal(WorldEntry e){
            e.OpenWorld(-1);yield return Wait(()=>e.room.Opened&&!e.Busy,"open ChapterOne");
            var j=e.journey;var b=e.board;var s=b.State;var p=e.player;var d=j.EndingDoor;
            e.sentenceRuntime.presentation.enabledShots=false;b.Panel.SetOpen(false);p.MovementLocked=true;
            Check(j.Brightness==0 && d.LightHeld && d.DoorGlow==1 && !d.LessonAcquired,"uncollected door starts lit in a dark room");
            yield return ChargeDoorChecks.UnlockLessonPath(e);
            var first=VitruvianChecks.Say(b,"positive","door");
            yield return Wait(()=>s.Find(first.Id)==null && j.DoorProgress==1,"first on door finishes");
            Check(j.EntranceDoor.Progress==0,"first on door must not chain into the newly unlocked entrance");
            var on=VitruvianChecks.Say(b,"positive","light");yield return Wait(()=>s.Find(on.Id)==null,"light unlocked early rooms");
            Check(j.Brightness==0,"room three remains dark behind its entrance lock");
            yield return ChargeDoorChecks.ReachRoomThree(e);
            Check(j.Brightness==0 && d.LightHeld && d.DoorGlow==1 && !d.LessonAcquired,"first reveal has dark lamps and the world-held glowing door");
            yield return new WaitForSecondsRealtime(1);yield return new WaitForEndOfFrame();
            VitruvianChecks.Capture(p,p.view.position,d.Leaf.position,"first-entrance-reveal");
            p.Teleport(j.Root.TransformPoint(new Vector3(0,.1f,j.RoomStart+2)),j.Root.rotation);p.view.LookAt(d.Leaf.position);p.AdoptCurrentView();
            yield return new WaitForSecondsRealtime(1);yield return new WaitForEndOfFrame();
            VitruvianChecks.Capture(p,p.view.position,d.Leaf.position,"first-dark-room");
            p.Teleport(d.transform.TransformPoint(new Vector3(0,.1f,-6)),d.transform.rotation);p.view.LookAt(d.Leaf.position);p.AdoptCurrentView();
            yield return new WaitForSecondsRealtime(1);yield return new WaitForEndOfFrame();
            VitruvianChecks.Capture(p,p.view.position,d.Leaf.position,"first-door-near");
            e.sentenceRuntime.presentation.enabledShots=false;
            p.Teleport(d.RoomLanding,d.transform.rotation);p.view.LookAt(d.Leaf.position);p.AdoptCurrentView();Cursor.lockState=CursorLockMode.Locked;yield return null;
            Check(e.chamberLight.TryCollect() && b.Panel.IsOpen && !e.chamberLight.collectionSymbol.gameObject.activeSelf,"first click grants the active lesson directly");
            yield return Wait(()=>b.Panel.FullyOpen && d.LessonAcquired,"lesson acquired");
            Check(d.LightHeld && d.DoorGlow==1 && j.Brightness==0,"lesson ownership preserves the initial light and dark room");
            b.Panel.SetOpen(false);yield return new WaitForSecondsRealtime(.5f);
            p.Teleport(d.transform.TransformPoint(new Vector3(0,.1f,-6)),d.transform.rotation);p.view.LookAt(d.Leaf.position);p.AdoptCurrentView();
            yield return new WaitForSecondsRealtime(1.5f);yield return new WaitForEndOfFrame();
            VitruvianChecks.Capture(p,p.view.position,d.Leaf.position,"door-after-lesson");
            on=VitruvianChecks.Say(b,"positive","light");yield return Wait(()=>s.Find(on.Id)==null && j.Brightness==1,"new command lights the now-unlocked room");
            yield return new WaitForSecondsRealtime(1);yield return new WaitForEndOfFrame();
            VitruvianChecks.Capture(p,p.view.position,d.Leaf.position,"door-after-on-light");
            Result="PASS: staged opening without chained unlocks, dark initial room with glowing door, seamless first-click lesson, newly issued light command reaches unlocked room";
        }
        public static void RunCrowdedGather(){
            Result="Running";
            var e=UnityEngine.Object.FindFirstObjectByType<WorldEntry>();
            e.StartCoroutine(CrowdedGather(e));
        }

        static IEnumerator CrowdedGather(WorldEntry e){
            yield return Wait(()=>e.Entered,"enter Chapter I");
            e.OpenWorld(-1);yield return Wait(()=>e.room.Opened&&!e.Busy,"open ChapterOne");
            yield return ChargeDoorChecks.UnlockLessonPath(e);
            var j=e.journey;
            j.SetDoor(true);yield return Wait(()=>j.DoorProgress==1,"connect tutorial room");
            j.SetDoor(false);yield return Wait(()=>j.DoorProgress<=.7f,"partly close the white door");j.WhiteDoor.Hold();
            j.Stars.SetOn(false);yield return Wait(()=>!j.Stars.Settling(false),"isolate tutorial lights");
            e.board.Panel.SetOpen(false);
            e.sentenceRuntime.presentation.enabledShots=false;
            j.SetLights(true,Space.SphereRoom);yield return Wait(()=>j.Tutorial.SphereBrightness==1,"light tutorial room");

            // Local offsets from the white doorway in a Chapter I run that timed out with only SphereRoom pending.
            var offsets=new[]{
                new Vector3(-0.4198571f, 2.3301756f, 4.4272861f),
                new Vector3(0.8799707f, 1.1822770f, 1.1479168f),
                new Vector3(-0.7646734f, 0.7014748f, 1.7187748f),
                new Vector3(-0.5999470f, 1.4231985f, 0.9875507f),
                new Vector3(0.0570030f, 0.5003150f, 2.0876751f),
                new Vector3(0.1617737f, 0.6470161f, 0.9212971f),
                new Vector3(-0.9081346f, 0.5322835f, 0.6224155f),
                new Vector3(1.0595796f, 0.4135857f, 0.5379925f),
                new Vector3(-1.8931544f, 0.7094813f, 1.2204494f),
                new Vector3(-0.0614929f, 1.5819073f, 1.8327045f),
                new Vector3(0.6454774f, 0.9160789f, 1.8009510f),
            };
            var source=(ISentenceOutputState<MoveTutorialRoom.MotionState>)j.Tutorial;
            var crowded=source.CaptureState();
            Check(crowded.lamps.Length==offsets.Length,"Chapter I tutorial lamp layout");
            for(int i=0;i<offsets.Length;i++){
                crowded.lamps[i].position=Vector3.forward*j.TutorialStart+offsets[i];
                crowded.lamps[i].parked=true;
            }
            Check(j.Tutorial.TryRestoreState(crowded),"restore crowded door approach");
            Physics.SyncTransforms();
            var board=e.board;var gather=VitruvianChecks.Say(board,"light","move","door");
            Check(gather.ExecutionLocked,"crowded gather starts");
            yield return Wait(()=>board.State.Find(gather.Id)==null,"blocked spheres stop holding the judgement",10);
            Check(!board.State.JudgementLocked,"release judgement after the remaining spheres are obstructed");

            // Free one approach and verify the next command can still move a sphere.
            crowded=source.CaptureState();
            int last=crowded.lamps.Length-1;
            var start=crowded.lamps[last].position+new Vector3(3,2,3);
            crowded.lamps[last].position=start;
            Check(j.Tutorial.TryRestoreState(crowded),"restore free approach");
            Physics.SyncTransforms();
            var retry=VitruvianChecks.Say(board,"light","move","door");
            Check(retry.ExecutionLocked,"a fresh period starts gathering again");
            yield return Wait(()=>Vector3.Distance(start,source.CaptureState().lamps[last].position)>.5f,"unobstructed lamp advances on retry");
            yield return Wait(()=>board.State.Find(retry.Id)==null,"retry finishes",15);
            Result="PASS: crowded tutorial lamps release judgement, a fresh command advances a free lamp and retires";
        }

        static IEnumerator BlockedSlotAndOpen(WorldEntry e){
            var j=e.journey;var board=e.board;var state=board.State;
            var snapshot=j.CaptureState();
            int index=Array.FindIndex(snapshot.lamps,l=>l.targetsEntrance);
            Check(index>=0,"an entrance lamp can be obstructed without removing power from the slab");
            var lamp=snapshot.lamps[index];
            var obstacle=new GameObject("Occupied docking slot",typeof(BoxCollider));
            try{
                obstacle.transform.SetPositionAndRotation(lamp.doorTarget,j.Root.rotation);
                obstacle.transform.localScale=Vector3.one*1.4f;
                lamp.docked=false;lamp.pose.parked=true;
                lamp.pose.position=lamp.doorTarget+j.Root.forward*2.5f;
                snapshot.lamps[index]=lamp;
                Check(j.TryRestoreState(snapshot),"place the last undocked lamp on its approach");
                Physics.SyncTransforms();
                board.Panel.SetOpen(true);
                yield return Wait(()=>board.Panel.FullyOpen,"open period tray");
                var gather=VitruvianChecks.Say(board,"light","move","door");
                var draft=PeriodChecks.Draft(board,"positive","door");
                Check(gather.ExecutionLocked && !state.CanPrompt(draft),"active gathering suppresses the open-door prompt");
                yield return Wait(()=>state.Find(gather.Id)==null,"obstructed approach releases the judgement lock",12);
                var cube=j.Lamps.Single(l=>l.SlotIndex==lamp.slot);
                Check(!cube.Docked && j.EndingDoor.Charged,"the obstructed lamp stays undocked while the slab retains its actual charge");
                yield return Wait(()=>board.Surface.GetComponentsInChildren<PeriodGlyph>().Any(p=>p.group==draft.Id && p.ring),"the existing draft regains its visible period prompt");
                PeriodChecks.Click(board,draft.Id);
                yield return Wait(()=>j.DoorProgress==1 && state.Find(draft.Id)==null,"clicking the original draft opens the white hinge");
                obstacle.SetActive(false);
                Physics.SyncTransforms();
                var stars=((ISentenceOutputState<CorridorStars.FlightState>)j.Stars).CaptureState();
                stars.stars[0].position.z=0;
                Check(j.Stars.TryRestoreState(stars) && j.Stars.NeedsGather,"remote star has a full corridor to travel");
                var retry=VitruvianChecks.Say(board,"light","move","door");
                Check(retry.ExecutionLocked,"a new gather retries the freed slot");
                var fading=board.GroupRect(retry.Id).GetComponent<CanvasGroup>();
                yield return Wait(()=>cube.Docked,"local lamp docks after clearance");
                Check(j.Stars.NeedsGather && state.JudgementLocked,"remote star travelled at normal speed during the local approach");
                double dockedAt=Time.timeAsDouble;
                yield return Wait(()=>state.Find(retry.Id)==null,"remote gathering window finishes");
                double tail=Time.timeAsDouble-dockedAt;
                Check(tail>=.5-Time.deltaTime && tail<.5+3*Time.maximumDeltaTime && !j.Stars.NeedsGather,
                    "remote star reaches its slot in the half-second window, elapsed="+tail);
                Check(!state.JudgementLocked && fading && !fading.blocksRaycasts,"visual fade releases judgement and pointer input");
                yield return Wait(()=>fading && fading.alpha<1 && fading.alpha>0,"completed sentence fades visibly");
            }finally{
                board.Panel.SetOpen(false);
                UnityEngine.Object.Destroy(obstacle);
            }
        }

        public static void RunGlobalDoors(){Result="Running";var e=UnityEngine.Object.FindFirstObjectByType<WorldEntry>();e.StartCoroutine(GlobalDoors(e));}
        static IEnumerator GlobalDoors(WorldEntry e){
            yield return ChargeDoorChecks.OpenEnding(e);
            var j=e.journey;
            try{
                ChargeDoorChecks.ConnectTimingFixture(j,true);
                e.player.Teleport(j.EndingDoor.RoomLanding,j.Root.rotation);
                j.SetDoor(false);
                yield return Wait(()=>j.DoorProgress==0 && j.EndingDoor.Lift==0,"prepare manual hinge and charged sensor");
                yield return BlockedSlotAndOpen(e);
                Result="PASS: blocked docking releases judgement, manual opening targets the white hinge, retry docks the freed lamp";
            }finally{ChargeDoorChecks.ConnectTimingFixture(j,false);}
        }
        public static void RunAppearance(){Result="Running";var e=UnityEngine.Object.FindFirstObjectByType<WorldEntry>();e.StartCoroutine(Appearance(e));}
        static IEnumerator Appearance(WorldEntry e){
            e.OpenWorld(-1);yield return Wait(()=>e.room.Opened&&!e.Busy,"open ChapterOne");
            var j=e.journey;var p=e.player;var door=j.EndingDoor;
            e.sentenceRuntime.presentation.enabledShots=false;e.board.Panel.SetOpen(false);p.MovementLocked=true;
            yield return ChargeDoorChecks.UnlockLessonPath(e);
            j.SetDoor(true);yield return Wait(()=>j.DoorProgress==1,"unlock white door");
            yield return ChargeDoorChecks.UnlockEntrance(e);
            p.Teleport(j.Root.TransformPoint(new Vector3(0,.1f,j.RoomStart+2)),j.Root.rotation);
            p.view.LookAt(door.Leaf.position);p.AdoptCurrentView();yield return new WaitForSecondsRealtime(1.5f);
            var doorInk=new MaterialPropertyBlock();door.Leaf.GetComponent<Renderer>().GetPropertyBlock(doorInk);
            Check(doorInk.GetFloat("_ChargeDoorEmission")>Mathf.GammaToLinearSpace(1.1f) && door.NicheBloomWeight(p.view)<.3f,"initial door emits above bloom threshold while local bloom stays restrained");
            yield return new WaitForEndOfFrame();VitruvianChecks.Capture(p,p.view.position,door.Leaf.position,"door-dark-entry");
            p.Teleport(door.transform.TransformPoint(new Vector3(0,.1f,-6)),door.transform.rotation);
            p.view.LookAt(door.Leaf.position);p.AdoptCurrentView();yield return new WaitForSecondsRealtime(1);
            yield return new WaitForEndOfFrame();VitruvianChecks.Capture(p,p.view.position,door.Leaf.position,"door-dark-near");
            j.SetLights(true,Space.FarRoom);yield return Wait(()=>j.Brightness==1,"room lamps on");
            yield return new WaitForSecondsRealtime(1);yield return new WaitForEndOfFrame();
            VitruvianChecks.Capture(p,p.view.position,door.Leaf.position,"door-lit");
            VitruvianChecks.Say(e.board,"light","light");
            VitruvianChecks.Say(e.board,"light","move","door");
            yield return Wait(()=>door.Charged,"fully charge door for inscription review");
            yield return new WaitForSecondsRealtime(1.7f);yield return new WaitForEndOfFrame();
            VitruvianChecks.Capture(p,p.view.position,door.Leaf.position,"door-charged");
            e.board.State.ClearWorkspace();
            ChargeDoorChecks.CheckTrackGap(door.transform.Find("Charge door face"),door.Leaf,door.railGap);
            yield return Wait(()=>e.playground.Prepared,"playground prepared");e.playground.ArriveFromAscent();
            yield return Wait(()=>e.playground.IsOutside&&!e.playground.Transitioning,"playground arrival");
            var world=e.playground.World;var rotation=world.door.transform.rotation;
            Check(Vector3.Angle(p.view.forward,Vector3.ProjectOnPlane(world.chapterFrame.position-p.transform.position,Vector3.up))>20,"arrival does not centre the next chapter door");
            float low=world.ChapterOneWord.transform.localPosition.y,high=low;
            for(float t=0;t<6.5f;t+=Time.deltaTime){
                float y=world.ChapterOneWord.transform.localPosition.y;low=Mathf.Min(low,y);high=Mathf.Max(high,y);yield return null;
            }
            Check(high-low>.2f && high-low<.25f,"doorway symbol gently floats within a small vertical range");
            world.ChapterOneWord.SetCompleted(true);
            var target=world.ChapterOneWord.GetComponent<Renderer>().bounds.center;
            foreach(float side in new[]{-8f,8f}){
                p.Teleport(world.door.transform.TransformPoint(new Vector3(side,.1f,-8)),world.door.transform.rotation);
                yield return new WaitForSecondsRealtime(.3f);
                Check(Quaternion.Angle(rotation,world.door.transform.rotation)<.01f,"playground door orientation stays fixed as player moves");
            }
            p.Teleport(world.door.transform.TransformPoint(new Vector3(0,.1f,-9)),world.door.transform.rotation);
            p.view.LookAt(target);p.AdoptCurrentView();yield return new WaitForSecondsRealtime(2);
            var tint=new MaterialPropertyBlock();
            var surface=world.ChapterOneWord.GetComponent<Renderer>();
            surface.GetPropertyBlock(tint);
            Check(surface.sharedMaterial==world.stateSource.AppearanceMaterial &&
                tint.GetColor("_EmissionColor")==world.stateSource.LitEmission &&
                Mathf.Approximately(world.ChapterOneWord.GetComponentInChildren<Light>().intensity,PuzzleApple.V5.Playground.OpeningLight.PlaygroundPointIntensity),
                "completed marker matches a lit playground instance");
            yield return new WaitForEndOfFrame();VitruvianChecks.Capture(p,p.view.position,target,"playground-door-symbol");
            Result="PASS: fixed playground orientation, lamp-matched symbol emission, dark/lit charge-door views and separated charge rails";
        }
        static IEnumerator Entrance(WorldEntry e){
            yield return ConnectivityChecks.Exercise(e);
            Result=ConnectivityChecks.Result;
        }
        public static IEnumerator Energy(WorldEntry e){
            Result="Running";e.OpenWorld(-1);yield return Wait(()=>e.room.Opened&&!e.Busy,"open ChapterOne");
            var j=e.journey;var d=j.EndingDoor;var p=e.player;var b=e.board;var s=b.State;var rt=e.sentenceRuntime;
            var settings=DoorChargeSettings.Shared;
            var slabPower=d.GetComponent<DoorPowerSource>();
            float LampPoints(DriftingLight lamp)=>lamp.GetComponent<DoorPowerSource>().PointsFor(d.Meter);
            Check(!j.LightsOn && j.Brightness==0 && slabPower.PointsFor(d.Meter)==.4f && Mathf.Approximately(d.TotalEnergy,.405f),"initial dark room with stable world-supplied door energy");
            rt.presentation.enabledShots=false;b.Panel.SetOpen(false);
            j.SetDoor(true);yield return Wait(()=>j.DoorProgress==1,"white progress");yield return ChargeDoorChecks.UnlockEntrance(e);
            p.Teleport(d.RoomLanding,d.transform.rotation);yield return null;
            s.TryAcquireWord("charge.check.knownDoor",b.Catalog.Word("door"));
            p.view.LookAt(d.Leaf.position);p.AdoptCurrentView();Cursor.lockState=CursorLockMode.Locked;yield return null;
            Check(e.chamberLight.hoverEye.gameObject.activeSelf && e.chamberLight.hoverEye.color.a>.99f,
                "knowing door does not dim the first light door lesson");
            int strong=e.feedback.StrongCount,weak=e.feedback.WeakCount,groups=s.Groups.Count;
            void ClickDoor(){
                e.chamberLight.AdvancePointer(true,true,false,.02f);
                e.chamberLight.AdvancePointer(false,false,true,.02f);
            }
            ClickDoor();
            Check(b.Panel.IsOpen && !e.chamberLight.collectionSymbol.gameObject.activeSelf,"first door click opens the panel directly without a word popup");
            float minimum=1;
            while(e.chamberLight.Collecting || !b.Panel.FullyOpen){minimum=Mathf.Min(minimum,d.DoorGlow);yield return null;}
            yield return null;yield return null;
            var owned=s.Groups.Single(g=>g.RuleId=="light.door");
            Check(owned.Spoken && owned.Effective && s.Groups.Count==groups+1 && d.LessonAcquired,"acquired lesson is spoken with period");
            Check(minimum>.999f && d.DoorGlow==1 && e.feedback.StrongCount==strong+1 && e.feedback.WeakCount==weak,"ownership transfer is seamless and has one feedback");
            b.Panel.SetOpen(false);yield return new WaitForSeconds(.4f);p.view.LookAt(d.Leaf.position);p.AdoptCurrentView();Cursor.lockState=CursorLockMode.Locked;yield return null;
            ClickDoor();
            Check(e.chamberLight.KnownFeedbackWord=="light door" && s.Groups.Count==groups+1,"lit repeat click shows the two words without granting another lesson");
            var prefix=e.chamberLight.hud.GetComponentsInChildren<UnityEngine.UI.Image>().Single(i=>i.name=="Known phrase prefix");
            var noun=prefix.transform.parent.GetComponent<UnityEngine.UI.Image>();
            Check(prefix.sprite==b.Catalog.Word("light").Symbol && noun.sprite==b.Catalog.Word("door").Symbol && prefix.rectTransform.position.x<noun.rectTransform.position.x,"known phrase renders light to the left of door");
            yield return Wait(()=>!e.chamberLight.ShowingKnown,"lit feedback completes");
            s.ReturnToLibrary(owned.Id,0,true);
            yield return Wait(()=>d.DoorGlow>0 && d.DoorGlow<1,"charge door starts dimming");
            ClickDoor();
            Check(e.chamberLight.KnownFeedbackWord=="light door","fading slab still shows the pair");
            yield return Wait(()=>d.DoorGlow==0 && Mathf.Abs(d.TotalEnergy-d.Meter.basePoints)<.0001f,"removing light door fades to immutable base energy");
            ClickDoor();
            Check(e.chamberLight.KnownFeedbackWord=="door" && s.Groups.Count==groups,"dark repeat click shows only door");
            var plain=VitruvianChecks.Say(b,"light","door");yield return null;yield return null;
            float before=d.TotalEnergy,time=Time.time;yield return new WaitForSeconds(.3f);float rate=(d.TotalEnergy-before)/(Time.time-time);
            Check(Mathf.Abs(rate-settings.chargeRate)<.015f,"light door contributes energy at plain rate without a bonus");
            var boost=VitruvianChecks.Say(b,"light","light");yield return null;yield return null;
            before=d.TotalEnergy;time=Time.time;yield return new WaitForSeconds(.3f);float boosted=(d.TotalEnergy-before)/(Time.time-time);
            Check(Mathf.Abs(boosted/settings.chargeRate-settings.lightBoost)<.15f && d.Warmth==0,"light light accelerates without early color");
            yield return Wait(()=>rt.LampBoost(Space.FarRoom)>=2 && d.DoorGlow==1,"full door surface boost");
            yield return new WaitForEndOfFrame();
            var slabInk=new MaterialPropertyBlock();d.Leaf.GetComponent<Renderer>().GetPropertyBlock(slabInk);
            Check(Mathf.Abs(slabInk.GetFloat("_ChargeDoorEmission")-1.25f*d.doorEmission)<.001f,"light light boosts the actual slab emission by 25 percent");
            s.ReturnToLibrary(boost.Id,0,true);yield return Wait(()=>slabPower.PointsFor(d.Meter)==.4f,"door source reaches its cap");
            Check(d.TotalEnergy<.44f && !d.Charged,"glowing door alone cannot fill gate");
            foreach(var lamp in j.Lamps){var body=lamp.GetComponent<Rigidbody>();body.constraints=RigidbodyConstraints.FreezeAll;body.position=d.transform.TransformPoint(new Vector3(0,2,-8));}
            var first=j.Lamps[0].GetComponent<Rigidbody>();first.position=d.transform.TransformPoint(new Vector3(d.width*.5f+.3f,1.5f,-.5f));
            yield return new WaitForSeconds(.3f);Check(j.Lamps.All(lamp=>LampPoints(lamp)==0),"unlit lamps provide no energy");
            j.SetLights(true,Space.FarRoom);yield return Wait(()=>j.Brightness==1 && LampPoints(j.Lamps[0])>.015f && d.PassingHint>.1f,"passing lit lamp contributes with a local hint");
            Check(d.Meter.Supply<1 && !d.Charged,"one passing lamp supplies part of the charge");
            var hint=new MaterialPropertyBlock();bool visibleHint=false;
            foreach(Transform child in d.transform.Find("Charge door face"))if(child.name=="Empty charge groove"){
                var renderer=child.GetComponent<Renderer>();renderer.GetPropertyBlock(hint);
                visibleHint|=renderer.sharedMaterial.HasProperty("_BaseColor") && hint.GetColor("_BaseColor").maxColorComponent>.01f;
            }
            Check(visibleHint,"nearest groove uses a visible native material property");
            before=LampPoints(j.Lamps[0]);first.position=d.transform.TransformPoint(new Vector3(0,2,-8));yield return new WaitForSeconds(.4f);
            Check(LampPoints(j.Lamps[0])<before,"passing energy and hint fade after departure");
            p.Teleport(d.RoomLanding-d.transform.forward*(j.sensorRange+1),d.transform.rotation);
            foreach(var lamp in j.Lamps)
                lamp.GetComponent<Rigidbody>().position=d.transform.TransformPoint(new Vector3(d.width*.5f+.1f,1.5f,0));
            yield return Wait(()=>d.Charged,"enough passing lights can fill the meter without docking");
            Check(j.Lamps.All(l=>!l.Docked),"no dock event is needed to receive the passing supply");
            foreach(var lamp in j.Lamps)
                lamp.GetComponent<Rigidbody>().position=d.transform.TransformPoint(new Vector3(0,2,-8));
            yield return Wait(()=>Mathf.Approximately(d.TotalEnergy,d.Meter.basePoints+slabPower.PointsFor(d.Meter)),"leaving range releases the passing supply");
            float supply=0;
            DriftingLight last=null;
            var sorted=j.Lamps.OrderByDescending(l=>l.ChargePower).ToArray();
            for(int i=0;i<sorted.Length;i++){
                var lamp=sorted[i];var body=lamp.GetComponent<Rigidbody>();
                body.constraints=RigidbodyConstraints.FreezeRotation;
                bool atSlab=supply<j.ChargePowerRequired;
                body.position=atSlab?d.Slot(i,sorted.Length):j.Root.TransformPoint(new Vector3(3,1,j.RoomStart+1));
                if(atSlab){
                    supply+=lamp.ChargePower;
                    if(supply>=j.ChargePowerRequired){last=lamp;continue;}
                }
                lamp.DockAtDoor(atSlab);
            }
            Check(last && sorted.Any(l=>l.Docked&&!l.AtChargeDoor),"a subset of larger lamps can supply the slab");
            float expected=supply-last.ChargePower;
            yield return Wait(()=>Mathf.Abs(sorted.Where(l=>l.Docked).Sum(LampPoints)-expected)<.0001f,"energy follows the size of bright lamps docked at the charge door");
            Check(!d.Charged,"the meter takes time to reach the new supply");
            last.DockAtDoor();
            float deadline=Time.time+15;
            while(!d.Charged && Time.time<deadline){
                float previous=d.TotalEnergy;yield return null;
                Check(d.TotalEnergy-previous<=settings.chargeRate*Time.deltaTime+.0001f,"last lamp docking never jumps the charge animation");
            }
            Check(d.Charged,"sufficient local lamp power smoothly reaches full");
            Check(slabPower.PointsFor(d.Meter)==.4f && d.Meter.Supply>=1f-.00001f && d.Warmth==0,"full white charge has authored capacities");
            boost=VitruvianChecks.Say(b,"light","light");yield return null;yield return null;yield return new WaitForSeconds(.2f);
            Check(d.Warmth>0 && d.Warmth<.5f,"full boost begins a slow color transition");yield return Wait(()=>d.Warmth==1,"warmth settles after full charge");
            var color=d.transform.Find("Charge door face/Charge fill").GetComponent<Renderer>().sharedMaterial.GetColor("_BaseColor");Color.RGBToHSV(color,out var hue,out var saturation,out var value);
            Check(saturation<=.2f && hue>.025f && hue<.09f && value==1,"full color is subtle low-saturation orange red");
            s.ReturnToLibrary(boost.Id,0,true);yield return Wait(()=>d.Warmth==0,"removing boost returns neutral white");
            s.ReturnToLibrary(plain.Id,0,true);
            yield return Wait(()=>!d.Charged,"removing door glow releases the full gate");
            Check(d.TotalEnergy>.95f,"charge starts falling from full without a jump");
            yield return Wait(()=>d.TotalEnergy<=.95f,"charge decreases continuously");
            yield return Wait(()=>Mathf.Approximately(d.TotalEnergy,d.Meter.Supply),"bar settles to the remaining docked supply");
            Check(slabPower.PointsFor(d.Meter)==0 && !d.Charged,"this subset of docked lamps supplies less than a full charge");
            plain=VitruvianChecks.Say(b,"light","door");yield return Wait(()=>d.Charged,"restoring door glow restores full charge");
            var freeze=VitruvianChecks.Say(b,"negative","move");yield return null;yield return null;before=d.TotalEnergy;float glow=d.DoorGlow;
            yield return new WaitForSecondsRealtime(.3f);Check(d.TotalEnergy==before && d.DoorGlow==glow,"global pause freezes energy");
            s.ReturnToLibrary(plain.Id,0,true);yield return Wait(()=>d.DoorGlow==0,"removing a light sentence still fades while motion is frozen");Check(d.TotalEnergy==before,"light editing does not advance frozen energy");
            plain=VitruvianChecks.Say(b,"light","door");yield return Wait(()=>d.DoorGlow==1,"restoring light while motion is frozen");s.ReturnToLibrary(freeze.Id,0,true);
            e.RequestExit();yield return Wait(()=>e.DialogReady,"close world");before=d.TotalEnergy;yield return new WaitForSecondsRealtime(.3f);Check(d.TotalEnergy==before,"closed world retains energy");
            e.CancelExit();e.OpenWorld(-1);yield return Wait(()=>e.room.Opened&&!e.Busy,"reopen world");
            Result="PASS: lesson ownership, dark base, weighted docked power, boost, warm color, passing hint, pause and closure";
        }
    }
}
