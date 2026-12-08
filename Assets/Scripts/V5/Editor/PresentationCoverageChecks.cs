using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace PuzzleApple.V5.Editor
{
    public static class PresentationCoverageChecks
    {
        public static string Result { get; private set; }
        static void Check(bool ok,string why){if(ok)return;Result="FAIL: "+why;throw new InvalidOperationException(Result);}
        static IEnumerator Wait(Func<bool> ready,string label){float end=Time.realtimeSinceStartup+30;while(!ready()&&Time.realtimeSinceStartup<end)yield return null;Check(ready(),label);}
        public static void Run(){Result="Running";var e=UnityEngine.Object.FindFirstObjectByType<WorldEntry>();e.StartCoroutine(Exercise(e));}
        static IEnumerator Shot(WorldEntry e,bool interrupt,params string[] words)
        {
            var board=e.board;var show=e.sentenceRuntime.presentation;
            board.Panel.SetOpen(true);yield return Wait(()=>board.Panel.FullyOpen,"open editor");
            e.player.view.rotation=Quaternion.Euler(8,37,2);e.player.AdoptCurrentView();
            int count=show.PlayCount;
            var group=VitruvianChecks.Say(board,words);
            yield return Wait(()=>show.Playing,"start "+group.RuleId);
            // The open editor may sway for the frame before presentation takes the camera lock.
            var rotation=e.player.view.rotation;var position=e.player.view.position;
            bool applied=false;float end=Time.realtimeSinceStartup+20;
            while(show.Playing&&Time.realtimeSinceStartup<end){
                Check(Quaternion.Angle(rotation,e.player.view.rotation)<.01f,"preserve current angle: "+group.RuleId);
                Check(Vector3.Distance(position,e.player.view.position)<.001f,"preserve camera position");
                if(show.CanInterrupt && !applied){
                    Check(e.sentenceRuntime.HasEffect(group.Signal),"effect commits during shot");applied=true;
                    if(interrupt)Check(show.InterruptForEditing(),"Tab interruption accepted");
                }
                yield return null;
            }
            Check(!show.Playing&&applied&&show.PlayCount==count+1,"exactly one complete shot");
            Check(!board.Panel.InputBlocked&&!e.player.CinematicLocked,"restore controls");
            Check(board.Panel.IsOpen==interrupt,"restore editor/gameplay destination");
        }
        static IEnumerator Illuminate(WorldEntry e)
        {
            foreach(var noun in new[]{"world","light","door","floor"}){
                e.board.State.ClearWorkspace();yield return new WaitForSecondsRealtime(1.6f);
                if(noun=="door" && !e.Entities.QueryEntities(e.journey.PlayerSpace,SentenceCapabilityCatalog.Default.door).Any()){
                    e.board.Panel.SetOpen(true);yield return Wait(()=>e.board.Panel.FullyOpen,"open editor");
                    int shots=e.sentenceRuntime.presentation.PlayCount;
                    var glow=VitruvianChecks.Say(e.board,"light","door");
                    if(e.Entities.QueryEntities(e.journey.SentenceScope(),SentenceCapabilityCatalog.Default.door).Any())
                        yield return Wait(()=>e.sentenceRuntime.HasEffect(glow.Signal),"illuminate a door elsewhere in the connected region");
                    else Check(e.board.State.CanPrompt(glow) && !e.sentenceRuntime.HasEffect(glow.Signal),"no connected door leaves the sentence ready for retry");
                    Check(e.board.Panel.IsOpen && e.sentenceRuntime.presentation.PlayCount==shots,"no door in this room keeps Tab open");
                }else yield return Shot(e,noun=="floor","light",noun);
                int count=e.sentenceRuntime.presentation.PlayCount;
                VitruvianChecks.Say(e.board,"light",noun);yield return new WaitForSecondsRealtime(.2f);
                Check(e.sentenceRuntime.presentation.PlayCount==count,"duplicate illumination has no extra shot");
            }
            e.board.State.ClearWorkspace();
        }
        static IEnumerator Exercise(WorldEntry e)
        {
            e.OpenWorld(-1);yield return Wait(()=>e.room.Opened&&!e.Busy,"open ChapterOne");
            e.player.MovementLocked=true;
            yield return Illuminate(e);
            e.sentenceRuntime.presentation.enabledShots=false;
            VitruvianChecks.Say(e.board,"negative","move");yield return null;
            e.sentenceRuntime.presentation.enabledShots=true;
            yield return Shot(e,true,"light","world");
            Check(e.sentenceRuntime.MotionFrozen,"non-motion presentation preserves freeze");
            e.board.State.ClearWorkspace();
            yield return ChargeDoorChecks.UnlockFirstPassage(e);
            var j=e.journey;
            e.player.Teleport(j.Root.TransformPoint(new Vector3(0,.1f,j.pathLength-2)),j.Root.rotation);
            yield return Wait(()=>j.PlayerSpace==PassageJourney.LightSpace.FirstPath,"enter the white-door space");
            yield return Shot(e,true,"light","door");
            e.board.State.ClearWorkspace();e.player.MovementLocked=false;
            yield return Wait(()=>e.playground.Prepared,"playground prepared");
            yield return WhiteAscentChecks.Leave(e);
            e.player.MovementLocked=true;
            e.board.Panel.SetOpen(true);yield return Wait(()=>e.board.Panel.FullyOpen,"open playground editor");
            var playground=e.playground.World;float duration=playground.environment.transitionDuration;
            playground.environment.transitionDuration=20;
            playground.stateSource.SetOn(false);
            yield return Wait(()=>playground.stateSource.Brightness<.8f,"lamps start dimming in daylight");
            Check(playground.environment.NightBlend==0,"daylight holds while lamps are still bright");
            yield return Wait(()=>playground.environment.NightBlend>.04f,"sky starts darkening after the lamps");
            Check(playground.stateSource.Brightness<=.35f,"twilight overlaps the end of the lamp fade");
            yield return Shot(e,false,"positive","light");
            yield return Wait(()=>playground.environment.NightBlend==0,"reverse twilight to full day");
            playground.environment.transitionDuration=duration;
            e.board.State.ClearWorkspace();e.player.MovementLocked=false;
            e.sentenceRuntime.presentation.enabledShots=false;
            e.board.Panel.SetOpen(false);
            yield return ChapterChecks.Cross(e,e.playground.World.chapterFrame);
            yield return ChapterLessonChecks.Traverse(e);
            yield return Wait(()=>e.playground.InChapter && !e.playground.Transitioning,"enter gallery");
            VitruvianChecks.Say(e.board,"positive","world");yield return Wait(()=>e.playground.Chapter.box.Opened&&!e.Busy,"open gallery");
            e.playground.Chapter.SetLight(true);e.player.MovementLocked=true;
            yield return new WaitForSecondsRealtime(1.6f);
            e.sentenceRuntime.presentation.enabledShots=true;
            yield return Illuminate(e);
            yield return Shot(e,true,"negative","light");
            yield return Wait(()=>e.playground.Chapter.Brightness==0 && !e.board.State.JudgementLocked,"chapter lamps extinguish and the command releases its period after interruption");
            yield return Shot(e,false,"positive","light");
            e.player.MovementLocked=false;
            Result="PASS: illumination shots in ChapterOne/Chapter, playground twilight reversal, unchanged view, deferred effects, normal completion, interruption, duplicate suppression and frozen-world illumination";
        }
    }
}
