using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using PuzzleApple.V5.Playground;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace PuzzleApple.V5.Editor
{
    public static class WorldDropChecks
    {
        public static string Result {get;private set;}
        static void Check(bool ok,string message){if(ok)return;Result="FAIL: "+message;throw new Exception(Result);}
        public static void Run()=>RunWithTutorialShape(InstanceShape.Sphere);
        public static void RunWithTutorialShape(InstanceShape tutorialShape){
            var e=UnityEngine.Object.FindFirstObjectByType<WorldEntry>();
            Result="Running";e.StartCoroutine(Exercise(e,tutorialShape));
        }
        public static void RunMotionStates()
        {
            var entry = UnityEngine.Object.FindFirstObjectByType<WorldEntry>();
            Result = "Running";
            entry.StartCoroutine(MotionStates(entry));
        }
        static IEnumerator MotionStates(WorldEntry entry)
        {
            entry.OpenWorld(-1);
            yield return ChargeDoorChecks.Wait(() => entry.room.Opened && !entry.Busy, "unfold");
            yield return WhiteAscentChecks.Leave(entry);
            var pass = entry.playground;
            var world = pass.World;
            var field = world.field;
            var output = world.lights.MotionOutput.StateSource<LightSentenceEffects.MotionState>();
            var origin = world.exit.position + Vector3.up * 12;
            var survivor = field.Spawn(origin, 0, InstanceShape.Sphere, pass.DropRegion).GetComponent<LightMotion>();
            var retired = field.Spawn(origin + Vector3.right * 8, 0, InstanceShape.Sphere, pass.DropRegion);
            survivor.Launch(Vector3.right * 2, world.ground);
            var saved = JsonUtility.FromJson<LightSentenceEffects.MotionState>(JsonUtility.ToJson(output.CaptureState()));
            var flight = saved.lamps.Single(l => l.id == survivor.SpawnId).motion;
            entry.player.Teleport(retired.transform.position + Vector3.back * 2, Quaternion.identity);
            yield return null;
            yield return new WaitForEndOfFrame();
            Check(field.ActiveLamps.First() == retired, "distance sort moves the second lamp to the front");
            retired.GetComponent<PlayerInstance>().Recover(0);
            var fresh = field.Spawn(origin + Vector3.forward * 4, 0, InstanceShape.Sphere, pass.DropRegion).GetComponent<LightMotion>();
            var freshPose = fresh.CaptureMotion();
            var bad = JsonUtility.FromJson<LightSentenceEffects.MotionState>(JsonUtility.ToJson(saved));
            bad.lamps[bad.lamps.Length - 1].id = bad.lamps[0].id;
            var before = survivor.CaptureMotion();
            Check(!output.TryRestoreState(bad) && survivor.CaptureMotion().pose.position == before.pose.position, "reject duplicate record before moving any lamp");
            Array.Reverse(saved.lamps);
            Check(output.TryRestoreState(saved) && survivor.Launched && survivor.CaptureMotion().pose.position == flight.pose.position &&
                survivor.GetComponent<Rigidbody>().linearVelocity == flight.velocity, "surviving lamp restores its own flight");
            Check(fresh.CaptureMotion().pose.position == freshPose.pose.position && !fresh.Launched && !field.ActiveLamps.Contains(retired),
                "recovery and replacement survive restoring the older snapshot");
            yield return ChargeDoorChecks.Wait(() => !survivor.Launched, "restored flight lands on its own ground");
            entry.sentenceRuntime.presentation.enabledShots = false;
            var words = entry.board.State;
            var group = VitruvianChecks.Say(entry.board, "light", "move");
            yield return ChargeDoorChecks.Wait(() => fresh.Moving, "replacement receives current motion");
            var moving = JsonUtility.FromJson<LightSentenceEffects.MotionState>(JsonUtility.ToJson(output.CaptureState()));
            var own = moving.lamps.Single(l => l.id == fresh.SpawnId).motion.pose;
            words.Unsay(group.Id);
            yield return ChargeDoorChecks.Wait(() => !fresh.Moving, "removing the period pauses drift");
            Check(output.TryRestoreState(moving) && !fresh.Moving && fresh.Direction == own.direction, "restore pose while period remains removed");
            yield return new WaitForSeconds(.12f);
            Check(fresh.GetComponent<Rigidbody>().position == own.position, "restored lamp holds until sentence is spoken");
            words.Speak(group.Id);
            yield return ChargeDoorChecks.Wait(() => fresh.Moving && Vector3.Dot(fresh.GetComponent<Rigidbody>().position - own.position, own.direction) > .01f,
                "lamp resumes along its saved heading");
            Result = "PASS: actual distance reordering, recovery, same-shape replacement, atomic rejection, airborne velocity and landing";
        }

        static IEnumerator Exercise(WorldEntry e,InstanceShape tutorialShape){
            var keyboard=InputSystem.AddDevice<Keyboard>();var mouse=InputSystem.AddDevice<Mouse>();
            try{
            e.OpenWorld(-1);yield return ChargeDoorChecks.Wait(()=>e.room.Opened&&!e.Busy,"unfold");
            var s=e.board.State;s.TryAcquireWord("drop.check.light",e.board.Catalog.Word("light"));
            var pass=e.playground;var board=e.board;
            Vector2 point=new Vector2(Screen.width*.79f,Screen.height*.53f);
            board.Panel.SetOpen(true);Check(!pass.TryWorldDrop(board,"light",point),"chapterOne rejects drop");
            yield return WhiteAscentChecks.Leave(e);
            var w=pass.World;var p=e.player;
            e.sentenceRuntime.presentation.enabledShots=false;
            p.Teleport(w.exit.position+Vector3.forward*10,Quaternion.identity);p.MovementLocked=true;
            board.Panel.SetOpen(true);yield return new WaitForSecondsRealtime(.4f);
            var field=w.field;var region=pass.DropRegion;
            var source=field.Spawn(w.exit.position+Vector3.up*4,.2f);
            Check(source && !source.GetComponent<PlayerInstance>(),"authored/transfer lamp has no recovery marker");
            Check(!pass.TryWorldDrop(board,"door",point),"other nouns rejected");
            var drawer=board.Panel.GetComponentInChildren<LightShapeDrawer>(true);
            var tile=(RectTransform)drawer.transform;
            var tilePoint=RectTransformUtility.WorldToScreenPoint(null,tile.TransformPoint(tile.rect.center));
            var canvas=tile.GetComponentInParent<Canvas>().rootCanvas.transform;
            var groundPoint=new Vector2(Screen.width*.72f,Screen.height*.17f);
            var floorSurface=w.ground.GetComponent<Renderer>();
            var originalMaterial=floorSurface.sharedMaterial;
            var properties=new MaterialPropertyBlock();
            Color FloorTint(){
                floorSurface.GetPropertyBlock(properties);
                return properties.HasColor("_BaseColor") ? properties.GetColor("_BaseColor") : floorSurface.sharedMaterial.GetColor("_BaseColor");
            }
            var originalTint=FloorTint();
            var library=board.Panel.GetComponent<WordLibrary>();
            mouse.MakeCurrent();InputSystem.QueueStateEvent(mouse,new MouseState{position=tilePoint});
            yield return new WaitForSecondsRealtime(.3f);
            Check(!GameObject.Find("Light shape drawer"),"hover cannot open the drawer during the word lesson");
            library.BeginLibraryDrag(board.Catalog.Word("light"),tilePoint);
            library.EndLibraryDrag(new Vector2(-1,-1));
            yield return null;
            Check(board.Panel.IsOpen && GameObject.Find("Light drag prompt") && PlayerLightUse.Remaining==4,"missed word drop can be retried");
            library.BeginLibraryDrag(board.Catalog.Word("light"),tilePoint);
            board.MoveDrag(groundPoint);
            mouse.MakeCurrent();InputSystem.QueueStateEvent(mouse,new MouseState{position=groundPoint});
            yield return null;yield return new WaitForEndOfFrame();
            float FloorEmission()=>floorSurface.sharedMaterial.GetColor("_EmissionColor").r;
            Check(FloorTint().grayscale>originalTint.grayscale && floorSurface.sharedMaterial==originalMaterial && FloorEmission()==0 &&
                !w.FloorTarget.EmitsLight && PlayerLightUse.Remaining==4,"hover marks the ground without emitting light or spending energy");
            board.MoveDrag(tilePoint);InputSystem.QueueStateEvent(mouse,new MouseState{position=tilePoint});
            yield return null;yield return new WaitForEndOfFrame();
            Check(FloorTint()==originalTint && FloorEmission()==0,"moving off the target restores its base tint");
            board.MoveDrag(groundPoint);InputSystem.QueueStateEvent(mouse,new MouseState{position=groundPoint});
            yield return null;yield return new WaitForEndOfFrame();
            library.EndLibraryDrag(groundPoint);
            Check(FloorTint()==originalTint && FloorEmission()==0 && w.FloorTarget.Region==region &&
                PlayerLightUse.Remaining==3 && field.PlayerCount==0,"drop clears selection and starts the fade from darkness");
            yield return ChargeDoorChecks.Wait(()=>FloorEmission()>.05f,"floor begins to brighten");
            Check(FloorEmission()<.85f,"floor passes through an intermediate brightness");
            Check(!board.Panel.IsOpen,"panel clears the view for the floor fade");
            yield return ChargeDoorChecks.Wait(()=>board.Panel.FullyOpen && drawer.FullyOpen && GameObject.Find("Light drag prompt"),"panel and drawer reopen for shapes");
            var prompt=(RectTransform)GameObject.Find("Light drag prompt").transform;
            var squareIcon=(RectTransform)canvas.Find("Light shape drawer/Shapes/Cube/Outline");
            yield return ChargeDoorChecks.Wait(()=>Vector3.Distance(prompt.position,squareIcon.TransformPoint(squareIcon.rect.center))<5,"shape guide starts on the square");
            yield return new WaitForSecondsRealtime(2.1f);
            Check(drawer.FullyOpen,"drawer stays open before hover takeover");
            InputSystem.QueueStateEvent(mouse,new MouseState{position=tilePoint});yield return null;yield return null;
            InputSystem.QueueStateEvent(mouse,new MouseState{position=groundPoint});yield return new WaitForSecondsRealtime(.3f);
            Check(!GameObject.Find("Light shape drawer") && !GameObject.Find("Light drag prompt"),"leaving after hover retracts the drawer and its guide");
            Check(!pass.TryWorldDrop(board,"light",groundPoint) && PlayerLightUse.Remaining==3,"same ground cannot spend twice");
            foreach(var shape in region.shapes.OrderByDescending(value=>value==tutorialShape)){
                mouse.MakeCurrent();InputSystem.QueueStateEvent(mouse,new MouseState{position=tilePoint});
                yield return new WaitForSecondsRealtime(.3f);
                int count=field.PlayerCount;
                var choice=canvas.Find("Light shape drawer/Shapes");
                Check(choice && choice.gameObject.activeInHierarchy,"hover opens the drawer");
                var circle=choice.Find("Sphere");var square=choice.Find("Cube");var diamond=choice.Find("Octahedron");
                Check(circle && square && diamond && circle.position.y>square.position.y && square.position.y>diamond.position.y &&
                    Mathf.Abs(circle.position.x-square.position.x)<.1f && Mathf.Abs(diamond.position.x-square.position.x)<.1f,
                    "drawer stacks circle, square and diamond in one column");
                Check(choice.Find("Top edge") && choice.Find("Right edge") && choice.Find("Bottom edge") && !choice.Find("Left edge"),
                    "drawer has three edges and is open toward the word");
                if(shape==InstanceShape.Sphere){
                    var panelColor=board.Panel.ContentRoot.GetComponentInParent<Image>().color;
                    var ink=board.Panel.ContentRoot.Find("Column divider").GetComponent<Image>().color;
                    Check(choice.GetComponent<Image>().color==panelColor &&
                        new[]{"Top edge","Right edge","Bottom edge","Sphere/Outline","Cube/Outline","Octahedron/Outline"}
                            .All(path=>choice.Find(path).GetComponent<Image>().color==ink),"drawer uses panel fill and ink");
                    var symbol=(RectTransform)tile.Find("Library symbol");
                    var symbolRight=symbol.TransformPoint(new Vector2(symbol.rect.xMax,symbol.rect.center.y));
                    var drawerLeft=choice.TransformPoint(new Vector2(((RectTransform)choice).rect.xMin,0));
                    Check(drawerLeft.x>symbolRight.x,"drawer leaves visible space after the symbol");
                    var gapPoint=RectTransformUtility.WorldToScreenPoint(null,(symbolRight+drawerLeft)*.5f);
                    InputSystem.QueueStateEvent(mouse,new MouseState{position=gapPoint});
                    yield return new WaitForSecondsRealtime(.25f);
                    Check(choice.gameObject.activeInHierarchy,"drawer stays open while crossing the gap");
                }
                var handle=(RectTransform)choice.Find(shape.ToString());
                var start=RectTransformUtility.WorldToScreenPoint(null,handle.TransformPoint(handle.rect.center));
                InputSystem.QueueStateEvent(mouse,new MouseState{position=start});yield return null;yield return null;
                var drag=new PointerEventData(EventSystem.current){position=start,button=PointerEventData.InputButton.Left};
                var hits=new System.Collections.Generic.List<RaycastResult>();EventSystem.current.RaycastAll(drag,hits);
                Check(hits.Count>0 && hits[0].gameObject==handle.gameObject,"shape remains reachable after leaving the word");
                var highlight=handle.Find("Hover square").GetComponent<Image>();
                var fill=choice.GetComponent<Image>().color;
                Check(highlight.enabled && highlight.color==choice.Find("Top edge").GetComponent<Image>().color &&
                    Mathf.Approximately(highlight.rectTransform.rect.width,highlight.rectTransform.rect.height) &&
                    handle.Find("Outline").GetComponent<Image>().color==fill &&
                    new[]{circle,square,diamond}.Count(t=>t.Find("Hover square").GetComponent<Image>().enabled)==1,
                    "only the hovered shape is dark on an off-white square");
                InputSystem.QueueStateEvent(mouse,new MouseState{position=start}.WithButton(MouseButton.Left));yield return null;yield return null;
                var release=shape==tutorialShape?new Vector2(Screen.width*.76f,Screen.height*2f/3):point;
                InputSystem.QueueStateEvent(mouse,new MouseState{position=release}.WithButton(MouseButton.Left));
                yield return new WaitForSecondsRealtime(.23f);
                Check(drawer.Dragging && field.PlayerCount==count,"shape drag does not spend on pickup");
                InputSystem.QueueStateEvent(mouse,new MouseState{position=release});yield return null;yield return null;
                Check(!drawer.Dragging && field.PlayerCount==count+1,"shape release spawns exactly once");
                if(shape==tutorialShape)Check(!canvas.Find("Light drag prompt"),shape+" in the upper third completes the shape demonstration");
                Check(!choice.gameObject.activeInHierarchy,"drawer retracts outside its hover range");
                var instance=field.ActiveLamps.Select(l=>l.GetComponent<PlayerInstance>()).First(l=>l && l.Shape==shape);
                var col=instance.GetComponent<Collider>();
                Check(shape==InstanceShape.Sphere?col is SphereCollider:shape==InstanceShape.Cube?col is BoxCollider:col is MeshCollider mc && mc.convex,"matching mesh collider");
                Check(Mathf.Abs(col.bounds.size.y-OpeningLightField.CreatedDiameter)<.005f,"equal world height for "+shape);
                if(shape==InstanceShape.Octahedron)Check(Mathf.Abs(col.bounds.size.x/col.bounds.size.y-1/Mathf.Sqrt(3))<.01f,"diamond retains the corridor star proportions");
                yield return null;
                point.x-=Screen.width*.09f;
            }
            var nativeCount=field.ActiveCount;
            Check(PlayerLightUse.Remaining==0 && !pass.TryDropShape(InstanceShape.Cube,point),"floor and three shapes exhaust the shared dots");
            var recovery=pass.GetComponent<InstanceRecovery>();
            yield return ChargeDoorChecks.Wait(()=>Mathf.Approximately(FloorEmission(),.85f),"applied floor reaches full brightness");
            recovery.Advance(w.FloorTarget,true,true,false,.02f);recovery.Advance(w.FloorTarget,false,false,true,.04f);
            Check(!w.FloorTarget.Region && w.FloorTarget.EmitsLight && Mathf.Approximately(FloorEmission(),.85f) &&
                PlayerLightUse.Remaining==1 && field.PlayerCount==3,"right click refunds one dot before the floor fades out");
            yield return ChargeDoorChecks.Wait(()=>FloorEmission()<.6f,"applied light fades down");
            float midway=FloorEmission();
            Check(midway>0 && w.FloorTarget.Apply(region) && Mathf.Approximately(FloorEmission(),midway),"reapply reverses the fade from its current level");
            yield return ChargeDoorChecks.Wait(()=>FloorEmission()>midway+.02f,"reapplied floor gets brighter again");
            s.TryAcquireSentence("drop.floor","light floor",out var litFloor);
            yield return ChargeDoorChecks.Wait(()=>e.sentenceRuntime.FloorIllumination>=1,"independent floor sentence reaches full brightness");
            w.FloorTarget.Recover(0);
            yield return ChargeDoorChecks.Wait(()=>!w.FloorTarget.EmitsLight,"applied light finishes fading out");
            Check(Mathf.Approximately(FloorEmission(),.85f),"undo preserves the underlying sentence brightness");
            s.ReturnToLibrary(litFloor.Id,0,true);
            yield return ChargeDoorChecks.Wait(()=>FloorEmission()==0,"removing the sentence restores the original ground");
            var pickerUI=pass.Picker;
            bool choseSphere=false;pickerUI.Show(board.Panel,point,region.shapes,shape=>choseSphere=shape==InstanceShape.Sphere);
            keyboard.MakeCurrent();InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Digit1));yield return null;yield return null;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;
            Check(choseSphere,"key 1 selects the circle");
            foreach(var corner in new[]{new Vector2(0,0),new Vector2(Screen.width,0),new Vector2(0,Screen.height),new Vector2(Screen.width,Screen.height)}){
                pickerUI.Show(board.Panel,corner,region.shapes,_=>{});
                yield return new WaitForSecondsRealtime(.20f);
                var corners=new Vector3[4];pickerUI.Bounds.GetWorldCorners(corners);
                Check(corners.All(v=>v.x>=-1 && v.y>=-1 && v.x<=Screen.width+1 && v.y<=Screen.height+1),"picker clamped at "+corner);
                pickerUI.Bounds.parent.GetComponent<Button>().onClick.Invoke();
                Check(!pickerUI.Open,"outside click cancels");
            }
            pickerUI.Show(board.Panel,point,region.shapes,_=>{});
            var cell=pickerUI.Bounds.GetChild(0).GetComponent<Button>();
            var pointer=new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(cell.gameObject,pointer,ExecuteEvents.pointerExitHandler);
            yield return new WaitForSecondsRealtime(.18f);var normal=cell.targetGraphic.canvasRenderer.GetColor();
            ExecuteEvents.Execute(cell.gameObject,pointer,ExecuteEvents.pointerEnterHandler);
            yield return new WaitForSecondsRealtime(.18f);
            Check(cell.targetGraphic.canvasRenderer.GetColor().r>normal.r+.1f,"hover brightens cell");
            keyboard.MakeCurrent();InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Escape));
            yield return null;yield return null;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;
            Check(!pickerUI.Open && board.Panel.IsOpen,"Escape cancels only picker (picker="+pickerUI.Open+", panel="+board.Panel.IsOpen+", keyboard="+keyboard.enabled+")");
            pickerUI.Show(board.Panel,point,region.shapes,_=>{});
            mouse.MakeCurrent();InputSystem.QueueStateEvent(mouse,new MouseState{position=point}.WithButton(MouseButton.Right));
            yield return null;yield return null;
            InputSystem.QueueStateEvent(mouse,new MouseState{position=point});yield return null;
            Check(!pickerUI.Open && field.PlayerCount==3,"right click cancels without recovery");
            Check(field.ActiveCount==nativeCount && board.Panel.IsOpen,"cancel preserves panel and lamps");
            var fourth=field.Spawn(w.exit.position+Vector3.up*4,0,InstanceShape.Cube,region);
            Check(fourth && PlayerInstance.Remaining==0,"fourth player lamp fills the global allowance");
            Check(!pass.TryDropShape(InstanceShape.Cube,point),"drawer refuses fifth placement");
            Check(field.ActiveCount==nativeCount+1,"capacity refuses fifth placement");
            fourth.GetComponent<PlayerInstance>().Recover(0);
            var created=field.ActiveLamps.Where(l=>l.GetComponent<PlayerInstance>()).ToArray();
            s.TryAcquireSentence("drop.move","light move");yield return new WaitForSeconds(.35f);
            Check(created.All(l=>l.GetComponent<LightMotion>().Moving),"all shapes move");
            s.TryAcquireSentence("drop.bright","light light");s.TryAcquireSentence("drop.pause","negative move",out var freeze);
            var held=created.Select(l=>l.transform.position).ToArray();yield return new WaitForSecondsRealtime(.25f);
            Check(created.Select((l,i)=>Vector3.Distance(l.transform.position,held[i])<.03f).All(v=>v),"freeze applies to all shapes");
            s.ReturnToLibrary(freeze.Id,0,true);yield return null;
            board.Panel.SetOpen(false);
            region.allowInstantiation=false;Check(!region.Accepts("light"),"space switch disables placement");region.allowInstantiation=true;
            var eye=p.view;var aimedLight=created[0].GetComponent<Rigidbody>();var originalSpot=aimedLight.position;
            aimedLight.position=eye.position+eye.forward*2;Physics.SyncTransforms();
            Cursor.lockState=CursorLockMode.Locked;
            yield return null;yield return new WaitForEndOfFrame();
            var light=e.chamberLight;
            Check(light.LookingAtLight() && light.reticle.activeSelf && !light.hoverEye.gameObject.activeSelf,"player lamp uses the ordinary reticle");
            light.AdvancePointer(true,true,false,.02f);
            light.AdvancePointer(false,false,true,.04f);
            Check(light.KnownFeedbackWord=="light" && field.PlayerCount==3,"left click identifies the lamp without reclaiming it");
            yield return ChargeDoorChecks.Wait(()=>!light.ShowingKnown,"known word fades");
            var authored=source.GetComponent<Rigidbody>();var authoredSpot=authored.position;
            aimedLight.position=originalSpot;authored.position=eye.position+eye.forward*2;Physics.SyncTransforms();
            yield return null;yield return new WaitForEndOfFrame();
            Check(light.LookingAtLight() && light.hoverEye.gameObject.activeSelf,"authored lamp keeps its vocabulary hint");
            authored.position=authoredSpot;Physics.SyncTransforms();
            var target=created[0].GetComponent<PlayerInstance>();
            s.TryAcquireSentence("drop.off","negative light",out var off);yield return null;yield return null;
            recovery.Advance(target,true,true,false,.04f);
            recovery.Advance(target,false,false,true,.06f);
            Check(target.Recovering && field.PlayerCount==2,"short click recovers only aimed instance");
            yield return ChargeDoorChecks.Wait(()=>s.Find(off.Id)==null,"off light completes through recovery");
            s.TryAcquireSentence("drop.on","positive light",out var on);
            yield return ChargeDoorChecks.Wait(()=>s.Find(on.Id)==null && w.stateSource.IsOn,"remaining shapes relight");
            target=created[1].GetComponent<PlayerInstance>();
            Check(w.FloorTarget.Apply(region),"apply to ground a second time after recovery");
            recovery.Advance(null,true,true,false,.3f);recovery.Advance(target,false,false,true,.1f);
            Check(recovery.Progress==0 && field.PlayerCount==2,"release before completing an empty hold cancels");
            recovery.Advance(target,true,true,false,.45f);
            recovery.Advance(null,false,true,false,.6f);
            Check(recovery.Progress==0 && field.PlayerCount==0 && !w.FloorTarget.Region && PlayerLightUse.Remaining==4,"hold clears both uses and refunds all dots");
            recovery.Advance(null,false,false,true,.02f);
            var last=field.Spawn(eye.position+eye.forward*2,0,InstanceShape.Cube,region).GetComponent<PlayerInstance>();
            recovery.Advance(last,true,true,false,1.1f);
            Check(last.Recovering && field.PlayerCount==0,"uninterrupted hold on a lamp clears it");
            recovery.Advance(last,false,false,true,.02f);
            var emptyAim=field.Spawn(eye.position+eye.forward*3,0,InstanceShape.Sphere,region);
            recovery.Advance(null,true,true,false,1.1f);
            Check(emptyAim.GetComponent<PlayerInstance>().Recovering,"empty hold also clears");
            yield return new WaitForSeconds(.85f);
            Check(field.PlayerCount==0 && field.ActiveCount==1 && source && !target,"staggered recovery retains original");
            recovery.Advance(null,true,true,false,.4f);Check(recovery.Progress==0,"no empty progress");
            Result="PASS: word then "+tutorialShape+" tutorial, hover takeover, scoped drops, all three shapes, energy and recovery";
            }finally{InputSystem.RemoveDevice(keyboard);InputSystem.RemoveDevice(mouse);}
        }
    }
}
