using System;
using System.Collections;
using PuzzleApple.V5.Cognition;
using UnityEngine;
using Space=PuzzleApple.V5.PassageJourney.LightSpace;

namespace PuzzleApple.V5.Editor
{
    public static class ConnectivityChecks
    {
        public static string Result {get;private set;}
        static void Check(bool value,string label){if(!value){Result="FAIL: "+label;throw new InvalidOperationException(Result);}}
        static IEnumerator Wait(Func<bool> done,string label){float end=Time.realtimeSinceStartup+40;while(!done()&&Time.realtimeSinceStartup<end)yield return null;Check(done(),label);}
        public static void Run(){Result="Running";var e=UnityEngine.Object.FindFirstObjectByType<WorldEntry>();e.StartCoroutine(Exercise(e));}
        internal static IEnumerator Exercise(WorldEntry e)
        {
            e.OpenWorld(-1);
            yield return Wait(()=>e.room.Opened&&!e.Busy,"open ChapterOne");
            var j=e.journey; var p=e.player; var b=e.board;
            var ending=j.EndingDoor;
            float settled=ending.Meter.basePoints+ending.GetComponent<DoorPowerSource>().PointsFor(ending.Meter);
            Check(Mathf.Approximately(ending.TotalEnergy,settled),"the ending door is supplied before first connection");
            b.Panel.SetOpen(false); e.sentenceRuntime.presentation.enabledShots=false;
            Check(j.SentenceScope()==Space.Chamber,"start in chamber only");
            yield return ChargeDoorChecks.UnlockLessonPath(e);
            var white=VitruvianChecks.Say(b,"positive","door");
            yield return Wait(()=>j.DoorProgress==1 && b.State.Find(white.Id)==null,"manual white door opens");
            Check((ProgressLock.Accessible(Space.All)&Space.RailRoom)==0,"rail room remains locked");
            Check(j.GarageDoor.Energy==1 && j.GarageDoor.DoorGlow==1 && j.RailEntranceLamp.Brightness==1 &&
                j.GarageExitDoor.Energy==0 && j.GarageExitDoor.DoorGlow==0 && j.RailRoom.Brightness==0,
                "entrance lamp and door start full, exit starts completely dark");

            var platform=j.Platform;
            p.Teleport(platform.transform.position+Vector3.up*.23f,j.Root.rotation);
            yield return Wait(()=>p.StandingOn(platform.Deck),"board the stationary floor");
            var move=VitruvianChecks.Say(b,"floor","move");
            yield return Wait(()=>j.PlayerSpace==Space.RailRoom && p.StandingOn(platform.Deck),"ride through opening entrance");
            Check(j.GarageDoor.GetComponentInChildren<ProgressLock>().Unlocked && j.GarageDoor.Clearance>=p.GetComponent<CharacterController>().height,"passable lift unlocks rail room");
            var innerBank=j.GarageDoor.transform.TransformPoint(new Vector3(j.PathWidth*.5f+1.1f,.08f,2.1f));
            var farBank=j.Root.TransformPoint(new Vector3(platform.Deck.transform.localScale.x*.5f+1.1f,.08f,j.GarageStart+4.3f));
            p.Teleport(farBank,j.Root.rotation);
            yield return Wait(()=>j.GarageDoor.Progress==0,"entrance closes behind the rider");
            p.Teleport(innerBank,j.Root.rotation);
            yield return Wait(()=>j.GarageDoor.Progress==1,"closed full entrance senses a player on the inner bank");
            p.Teleport(farBank,j.Root.rotation);
            yield return Wait(()=>j.GarageDoor.Progress==0,"walk clear to collect from inside");
            Check(j.SentenceScope()==Space.RailRoom,"closed garage cuts off outer rail");
            // Observe two complete rebounds after the rider steps off, including the contact frame.
            for (int trip = 0; trip < 2; trip++) {
                yield return Wait(()=>Vector3.Dot(platform.TravelDirection,j.Root.forward)<0,"empty board returns toward shut entrance");
                yield return Wait(()=>Vector3.Dot(platform.TravelDirection,j.Root.forward)>0,"empty board rebounds into garage");
                float centre = j.Root.InverseTransformPoint(platform.transform.position).z;
                float gap = centre - j.GarageStart - j.GarageDoor.HalfDepth - platform.transform.localScale.z * .5f;
                Check(gap >= -.001f && gap <= j.platformSpeed * Time.deltaTime + .03f,"board rebounds at slab face");
                Check(j.GarageDoor.Progress==0,"empty board never trips sensor");
            }

            p.view.LookAt(j.GarageExitDoor.Leaf.position); p.AdoptCurrentView(); Cursor.lockState=CursorLockMode.Locked;
            yield return null;
            Check(e.chamberLight.TryCollect() && e.chamberLight.KnownFeedbackWord=="door" && !ending.LessonAcquired,
                "dark exit gives only door before the lesson");
            var slab=j.GarageDoor.Leaf.GetComponent<Collider>();
            Check(j.WordAt(slab,12)=="door" && j.WordAt(slab,12.01f)==null,"door pickup extends to twelve metres");
            p.view.LookAt(j.GarageDoor.Leaf.position); p.AdoptCurrentView();
            yield return null;
            Check(e.chamberLight.TryCollect(),"collect from the inner bank");
            yield return Wait(()=>j.EndingDoor.LessonAcquired && b.Panel.FullyOpen,"shared live light door sentence");
            yield return Wait(()=>Mathf.Approximately(j.GarageExitDoor.Energy,.86f),"the collected sentence lights the exit");
            Check(j.GarageDoor.Energy==1 && j.GarageExitDoor.Progress==0,"door light alone leaves the exit closed");
            b.Panel.SetOpen(false);
            yield return Wait(()=>p.CanInteractWithWorld,"resume aiming after the lesson");
            p.view.LookAt(j.GarageExitDoor.Leaf.position); p.AdoptCurrentView(); Cursor.lockState=CursorLockMode.Locked;
            yield return null;
            Check(e.chamberLight.TryCollect() && e.chamberLight.KnownFeedbackWord=="light door","lit exit shows both words");
            var lesson=System.Linq.Enumerable.First(b.State.Groups,g=>g.Intent?.Is(SentenceAction.Illuminate,SentenceCapabilityCatalog.Default.door)==true);
            b.State.ReturnToLibrary(lesson.Id,0,true);
            yield return Wait(()=>j.GarageDoor.DoorGlow<1 && j.GarageDoor.Energy<1,"disassembly starts fading");
            Check(j.GarageDoor.DoorGlow>0 && j.GarageDoor.Energy>0,"frame and charge pass through intermediate levels");
            yield return Wait(()=>Mathf.Approximately(j.GarageDoor.Energy,.14f) && j.GarageExitDoor.Energy==0,
                "only the entrance keeps power from its own lit cube");

            Check(j.SentenceScope()==Space.RailRoom && j.EntranceDoor.Energy==1 && j.EntranceDoor.DoorGlow==1 &&
                j.EndingDoor.DoorGlow==1,"dismantling in closed Room3 preserves the world-held Room4 lights and full entrance");
            var floorSupply=VitruvianChecks.Say(b,"light","floor");
            yield return Wait(()=>Mathf.Approximately(j.GarageDoor.Energy,.28f) && Mathf.Approximately(j.GarageExitDoor.Energy,.14f),
                "the lit floor adds fourteen percent to each door");
            var lightsOff=VitruvianChecks.Say(b,"negative","light");
            yield return Wait(()=>b.State.Find(lightsOff.Id)==null && Mathf.Approximately(j.GarageDoor.Energy,.14f),
                "off light reaches the indoor entrance cube behind the closed door");
            var floorRouteDoor=VitruvianChecks.Say(b,"light","door");
            yield return Wait(()=>j.GarageDoor.Energy==1 && j.GarageExitDoor.Energy==1,"door and floor fill both meters with both lamps dark");
            Check(j.RailRoom.Brightness==0 && j.RailEntranceLamp.Brightness==0,"floor route leaves both cubes off");
            b.State.ReturnToLibrary(floorRouteDoor.Id,0,true);
            b.State.ReturnToLibrary(floorSupply.Id,0,true);
            yield return Wait(()=>j.GarageDoor.Energy==0 && j.GarageExitDoor.Energy==0,"removing the lit floor discharges the garage");
            foreach(var sensor in new[]{j.GarageDoor,j.GarageExitDoor,j.EntranceDoor})
                ChargeDoorChecks.CheckDoorAppearance(j,sensor.transform,sensor.Leaf,false);
            // Board the returning platform just inside an unpowered entrance.
            yield return Wait(()=>j.Root.InverseTransformPoint(platform.transform.position).z>j.GarageStart+2.1f &&
                Vector3.Dot(platform.TravelDirection,j.Root.forward)<0,"board returning inside");
            p.Teleport(platform.transform.position+Vector3.up*.23f,j.Root.rotation);
            yield return Wait(()=>p.StandingOn(platform.Deck),"return rider grounded");
            yield return Wait(()=>Vector3.Dot(platform.TravelDirection,j.Root.forward)>0,"blocked rider and floor reverse together");
            Check(p.StandingOn(platform.Deck) && j.PlayerSpace==Space.RailRoom && j.GarageDoor.Progress==0,"rider stays aboard inside");
            b.Panel.SetOpen(false);
            p.Teleport(j.Root.TransformPoint(new Vector3(0,-2.5f,j.GarageStart+1)),j.Root.rotation);
            yield return Wait(()=>platform.Respawning,"fall in room trench");
            yield return Wait(()=>!platform.Respawning,"respawn indoors");
            Check(Vector3.Distance(p.transform.position,j.RailRoom.SafeLanding)<.35f,"fixed bank respawn");
            b.Panel.SetOpen(false);
            var doorLight=VitruvianChecks.Say(b,"light","door");
            ChargeDoorChecks.PositionAtDoor(e,j.GarageExitDoor,-1);
            yield return null; yield return null;
            Check(j.GarageExitDoor.Energy<1 && j.GarageExitDoor.Progress==0,"near an incomplete door");
            ChargeDoorChecks.PositionAtDoor(e,j.GarageExitDoor,-4);
            yield return null;
            var on=VitruvianChecks.Say(b,"positive","light");
            yield return Wait(()=>b.State.Find(on.Id)==null && j.GarageExitDoor.Energy==1,"fixed cube fills the exit");
            Check(j.RailEntranceLamp.Brightness==1 && j.RailRoom.Brightness==1 && j.GarageDoor.Energy==1,
                "on light powers both fixtures through the garage scope");
            Check(j.GarageExitDoor.Progress==0 && j.Brightness==0,"charging at a distance leaves both rooms separated");
            ChargeDoorChecks.PositionAtDoor(e,j.GarageExitDoor,-1);
            yield return Wait(()=>j.GarageExitDoor.Progress==1,"player opens charged exit");
            Check((j.SentenceScope()&Space.ApproachPath)!=0 && (j.SentenceScope()&Space.FarRoom)==0,"only walkway joins");
            Check(j.EntranceDoor.Energy==1 && j.EntranceDoor.DoorGlow==1,"Room4 entrance stays full on first connection");
            var road=j.Root.Find("Approach walkway").GetComponent<Collider>();
            Check(Mathf.Approximately(road.transform.localScale.z,j.Root.Find("White path").localScale.z) &&
                j.ApproachStars.gameObject.activeInHierarchy,"matching clear road lengths and star field");
            for(float z=j.GarageExit+.5f;z<j.RoomStart-.15f;z+=.2f)
                Check(Physics.Raycast(j.Root.TransformPoint(new Vector3(0,.5f,z)),-j.Root.up,out var hit,1) && hit.collider==road,"continuous walkable corridor");
            ChargeDoorChecks.PositionAtDoor(e,j.EntranceDoor,-2);
            yield return Wait(()=>j.EntranceDoor.Progress==1,"charged far entrance opens two metres from the threshold");
            Check(Mathf.Approximately(ending.TotalEnergy,settled) && j.Brightness==0,"the newly visible end door holds its existing charge");
            ChargeDoorChecks.PositionAtDoor(e,j.EntranceDoor,4);
            yield return Wait(()=>j.EntranceDoor.Progress==0,"leaving closes far entrance");
            yield return null;
            Check(j.SentenceScope()==Space.FarRoom && j.Brightness==0,"far room remains dark and isolates");
            Check((ProgressLock.Accessible(Space.All)&Space.ApproachPath)!=0,"closing retains previous unlocks");
            foreach(var words in new[]{new[]{"positive","door"},new[]{"negative","door"},new[]{"door","move"}}){
                VitruvianChecks.Say(b,words); yield return null; yield return null;
                Check(j.EntranceDoor.Progress==0 && j.EndingDoor.Lift==0,"manual sentence cannot drive a sensor lift");
            }
            Check(ending.DoorGlow==1 && Mathf.Approximately(ending.TotalEnergy,settled),
                "entering Room4 does not restart charging");
            p.Teleport(farBank,j.Root.rotation);
            yield return Wait(()=>j.SentenceScope()==Space.RailRoom,"return to isolated Room3");
            float charge=ending.TotalEnergy;
            b.State.Unsay(doorLight.Id);
            yield return Wait(()=>j.GarageDoor.DoorGlow==0,"local light door fades after splitting");
            Check(ending.LightHeld && ending.DoorGlow==1 && ending.TotalEnergy==charge,"previously controlled ending door retains its supply outside the pool");
            p.Teleport(ending.RoomLanding,j.Root.rotation);
            yield return Wait(()=>!ending.LightHeld && ending.DoorGlow==0,"reconnected ending door receives current sentence state");
            yield return Wait(()=>Mathf.Approximately(ending.TotalEnergy,ending.Meter.basePoints),"dark room drains to baseline");
            var farFloor=VitruvianChecks.Say(b,"light","floor");
            yield return Wait(()=>Mathf.Approximately(ending.TotalEnergy,ending.Meter.basePoints+.05f),"far floor adds its optional charge");
            Check(!ending.Charged && !ending.LightHeld && j.Brightness==0,"floor alone leaves the final door closed");
            b.State.ReturnToLibrary(farFloor.Id,0,true);
            yield return Wait(()=>Mathf.Approximately(ending.TotalEnergy,ending.Meter.basePoints),"removing the far floor removes its charge");
            Result="PASS: occupied approach, empty rail, onboard reversal, two-sided lesson, power loss, fixed respawn, local lamp, chained unlocks, closed scopes and manual door exclusion";
        }
    }
}
