using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace PuzzleApple.V5.Editor
{
    public static class ChapterChecks
    {
        public static string Result {get;private set;}
        static void Check(bool passed,string label)
        {
            if(passed)return;
            Result="FAIL: "+label;
            throw new InvalidOperationException(Result);
        }
        static IEnumerator Until(Func<bool> done,string label)
        {
            float end=Time.realtimeSinceStartup+45;
            while(!done()&&Time.realtimeSinceStartup<end)yield return null;
            Check(done(),label);
        }
        public static void Run(bool mirrorFirst=false)
        {
            var e=UnityEngine.Object.FindFirstObjectByType<WorldEntry>();
            Check(Application.isPlaying&&e&&!e.room.Opened,"fresh Chapter I Play");
            Result="Running";
            e.StartCoroutine(Route(e,mirrorFirst));
        }
        public static void RunBuildRoute()
        {
            Result = "Running";
            var entry = UnityEngine.Object.FindFirstObjectByType<WorldEntry>();
            entry.StartCoroutine(BuildRoute(entry));
        }
        public static void RunLightStates()
        {
            Result = "Running";
            var entry = UnityEngine.Object.FindFirstObjectByType<WorldEntry>();
            entry.StartCoroutine(BuildRoute(entry, true));
        }
        public static void RunGardenMirrors()
        {
            Result = "Running";
            var entry = UnityEngine.Object.FindFirstObjectByType<WorldEntry>();
            entry.StartCoroutine(GardenMirrors(entry));
        }
        static IEnumerator GardenMirrors(WorldEntry entry)
        {
            var pass = entry.playground;
            if (!pass.InChapter) yield return VitruvianChecks.Gallery(entry);
            var gallery = pass.Chapter;
            var garden = pass.Garden;
            var field = garden.GetComponent<GardenField>();
            var painting = gallery.framedPainting;
            var tree = garden.floor.transform.parent.GetComponentInChildren<Animation>();
            var wall = garden.floor.transform.parent.Find("Back wall");
            var board = entry.board;
            var player = entry.player;
            var state = board.State;
            Check(gallery.mirrors.seams.Length == 0 && gallery.roomFill.GetComponent<OuterRoomEdges>().markLongitudinalCentre,
                "only the longitudinal axis crosses the gallery");
            Check(wall.gameObject.activeInHierarchy && garden.bulb.intensity == 0 && field.GrowthTime == 0,
                "enclosed garden starts dark with a dormant seed");
            Check(painting.canvas.sharedMaterial.shader.name == "Universal Render Pipeline/Lit", "paint receives gallery light");
            var mirror = VitruvianChecks.Say(board,"mirror","light");
            yield return Until(() => garden.transform.Find("Reflection of painted sun"),"painted sun appears");
            var sun = garden.transform.Find("Reflection of painted sun").GetComponent<LampBody>();
            float first = sun.glow.intensity;
            yield return Until(() => sun.glow.intensity > first,"sun brightness increases from "+first);
            yield return Until(() => field.GrowthTime > 0,"sun germinates the seed");
            var frame = gallery.gardenThreshold;
            var nearSun = frame.Find("Painted sun at garden frame");
            var uv = painting.artCamera.WorldToViewportPoint(painting.sun.transform.position);
            var canvasPoint = painting.canvas.transform.TransformPoint(new Vector3(uv.x-.5f,uv.y-.5f,0));
            var plane = gallery.roomFill.transform.TransformPoint(gallery.roomFill.interior.center);
            Check(Vector3.Distance(nearSun.position,plane+Vector3.Reflect(canvasPoint-plane,frame.forward))<.003f,
                "equal distance to axis, equal height and lateral position");
            yield return new WaitForSecondsRealtime(.8f);
            float lit = sun.glow.intensity;
            state.ReturnToLibrary(mirror.Id,0,true);
            yield return Until(() => sun.glow.intensity < lit && sun.glow.intensity > 0,"removal fades the actual light");
            yield return Until(() => !sun.gameObject.activeSelf,"sun fades all the way out");
            float held = field.GrowthTime;
            yield return new WaitForSecondsRealtime(.2f);
            Check(field.GrowthTime == held,"seed holds its growth without light");
            mirror = VitruvianChecks.Say(board,"mirror","light");
            yield return Until(() => field.GrowthTime > held,"restored sunlight resumes the seed");
            var eye = player.view.GetComponent<Camera>();
            var lookFrom = painting.canvas.bounds.center - frame.forward*2.8f;
            lookFrom.y = gallery.floor.bounds.max.y+.04f;
            player.Teleport(lookFrom,Quaternion.LookRotation(frame.forward));
            player.view.LookAt(painting.canvas.bounds.center);
            player.AdoptCurrentView();
            yield return new WaitForEndOfFrame();
            float litPicture = SampleCamera(eye);
            var off = VitruvianChecks.Say(board,"negative","light");
            yield return Until(() => !painting.sun.Lit && state.Find(off.Id)==null,"gallery off command completes");
            Check(gallery.gameObject.scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Light>())
                .All(l=>!l.enabled || l.intensity==0),"all gallery lights including the showcase go dark");
            yield return new WaitForEndOfFrame();
            float darkPicture = SampleCamera(eye);
            Check(darkPicture < litPicture*.65f,"painted canvas darkens in the rendered view: "+litPicture+" -> "+darkPicture);
            var fixture = gallery.paintingFixture.GetComponent<ChapterPaintingLight>();
            var block = new MaterialPropertyBlock();
            fixture.liner.GetPropertyBlock(block,fixture.linerMaterialIndex);
            Check(block.GetColor("_EmissionColor").maxColorComponent==0,"the painted lamp liner extinguishes");
            var on = VitruvianChecks.Say(board,"positive","light");
            yield return Until(() => state.Find(on.Id)==null && painting.sun.Lit,"gallery relights");
            var outside = frame.position + frame.forward*2;
            outside.y = gallery.floor.bounds.max.y + .04f;
            var inside = tree.transform.position + Vector3.up*.2f + frame.forward*2;
            player.Teleport(inside,Quaternion.LookRotation(-frame.forward));
            yield return Until(() => pass.CurrentRoom==garden && !sun.gameObject.activeSelf,"membrane removes gallery mirror");
            Check(!wall.gameObject.activeSelf && pass.DropRegion.allowInstantiation && !nearSun.gameObject.activeSelf,
                "open field accepts placed lamps with no reflected sun");
            var lampField = pass.DropField;
            int capacity = Playground.PlayerInstance.Remaining;
            board.Panel.SetOpen(true);
            yield return Until(() => board.Panel.FullyOpen && !board.Panel.InputBlocked,"garden placement UI ready");
            var point = new Vector2(Screen.width*.82f, Screen.height*.5f);
            Check(pass.TryDropShape(InstanceShape.Cube,point),"garden drawer places a cube");
            yield return Until(() => lampField.PlayerCount==1,"the cube appears in the garden lamp field");
            board.Panel.SetOpen(false);
            var cube = lampField.ActiveLamps.First();
            var sphere = lampField.Spawn(inside + Vector3.up*1.6f,0,InstanceShape.Sphere,pass.DropRegion);
            var diamond = lampField.Spawn(inside + Vector3.up*2 + frame.right,0,InstanceShape.Octahedron,pass.DropRegion);
            Check(sphere && diamond && Playground.PlayerInstance.Remaining==capacity-3,"placed shapes use existing instance capacity");
            player.Teleport(outside,Quaternion.LookRotation(-frame.forward));
            yield return Until(() => pass.CurrentRoom==gallery && wall.gameObject.activeSelf,"return shows the walled room");
            var images = painting.sun.transform.parent.GetComponentsInChildren<SpriteRenderer>(true)
                .Where(s=>s.name.StartsWith("Painted ")).ToArray();
            yield return Until(() => images.Length==3 && images.All(s=>s.gameObject.activeInHierarchy && s.enabled && s.color.a>.95f),
                "three painted images appear on return to gallery");
            Check(images.Select(s=>s.sprite).Distinct().Count()==3 && images.Select(s=>s.transform.position).Distinct().Count()==3,
                "round, square and diamond images occupy distinct projected positions");
            var pose = images.First(s=>s.sprite==painting.squareSun).transform.position;
            var moving = VitruvianChecks.Say(board,"light","move");
            yield return Until(() => Vector3.Distance(images.First(s=>s.sprite==painting.squareSun).transform.position,pose)>.005f,
                "painted position follows the moving instance");
            state.ReturnToLibrary(moving.Id,0,true);
            player.Teleport(inside,Quaternion.identity);
            yield return Until(() => images.All(s=>!s.gameObject.activeSelf),"interior has no reverse mirrors");
            cube.GetComponent<Playground.PlayerInstance>().Recover(0);
            yield return Until(() => Playground.PlayerInstance.Remaining==capacity-2,"single recovery releases its slot");
            var recovery = entry.GetComponentInChildren<InstanceRecovery>();
            if (!recovery) recovery = UnityEngine.Object.FindFirstObjectByType<InstanceRecovery>();
            recovery.Advance(null,true,true,false,1.1f);
            yield return Until(() => Playground.PlayerInstance.Remaining==capacity && lampField.PlayerCount==0,"group recovery releases the other shapes");
            Result="PASS: gallery darkness, longitudinal mirror, both fades, growth pause and resume, membrane, three painted shapes, motion and recovery";
        }
        static float SampleCamera(Camera camera)
        {
            var previous = camera.targetTexture;
            var target = RenderTexture.GetTemporary(256,192,24);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                return SentenceRuntimeChecks.FrameLuminance(camera);
            }
            finally
            {
                camera.targetTexture = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }
        static IEnumerator BuildRoute(WorldEntry entry, bool checkStates = false)
        {
            var passage = entry.playground;
            var start = entry.gameObject.scene;
            Check(start.buildIndex == 0 && start.path == "Assets/Scenes/V5/ChapterI.unity", "Chapter I is the build entry");
            entry.OpenWorld(-1);
            yield return Until(() => entry.room.Opened && !entry.Busy, "open Chapter I");
            yield return WhiteAscentChecks.Leave(entry);
            var playground = passage.World;
            var worldMotion = playground.world.MotionOutput.StateSource<Playground.WorldSentenceEffects.MotionState>();
            var groundState = checkStates ? Copy(worldMotion.CaptureState()) : default;
            if (checkStates)
            {
                var world = passage.World;
                var emission = world.stateSource.GetComponents<SentenceEntity>().SelectMany(entity => entity.Outputs)
                    .Single(output => ReferenceEquals(output.Source, world));
                var dimmer = emission.StateSource<Playground.PlaygroundWorld.LightState>();
                var original = dimmer.CaptureState();
                emission.Command(false);
                yield return Until(() => world.stateSource.Brightness < .8f && world.stateSource.Brightness > 0, "playground dimmer in flight");
                emission.Hold();
                var night = JsonUtility.FromJson<Playground.PlaygroundWorld.LightState>(JsonUtility.ToJson(dimmer.CaptureState()));
                Check(dimmer.TryRestoreState(original) && dimmer.TryRestoreState(night), "restore sky and lamps");
                yield return null;
                Check(world.stateSource.Brightness == night.lamps.brightness && world.environment.NightBlend == night.nightBlend,
                    "held playground dimmer preserves both levels");
                emission.Command(true);
                yield return Until(() => !emission.Settling(true), "playground lighting resumes");
                var door = world.door.GetComponents<SentenceEntity>().SelectMany(entity => entity.Outputs)
                    .Single(output => ReferenceEquals(output.Source, world));
                var frame = door.StateSource<EmissionState>();
                var saved = frame.CaptureState();
                door.Hold();
                Check(frame.TryRestoreState(new EmissionState(.35f)) && door.Value == .35f && frame.TryRestoreState(saved),
                    "threshold frame restores independently from playground lamps");
            }
            yield return Cross(entry, passage.World.chapterFrame);
            yield return ChapterLessonChecks.Traverse(entry);
            yield return Until(() => passage.InChapter && !passage.Transitioning, "cross into Chapter II");
            foreach (var room in new[] { passage.Chapter, passage.Garden, passage.Vitruvian })
            {
                Check(room && room.gameObject.scene.isLoaded && room.gameObject.scene.buildIndex > 0 &&
                    room.gameObject.scene.path.StartsWith("Assets/Scenes/V5/"), "V5 additive chapter room loaded");
                var missingScripts = room.gameObject.scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true)).Any(script => !script);
                Check(!missingScripts, "all room scripts resolved in " + room.gameObject.scene.name);
            }
            if (checkStates)
            {
                var away = entry.player.transform.position;
                var underground = Copy(groundState);
                underground.groundY -= .35f;
                underground.clouds.travel += Vector3.forward * 7;
                underground.stars = Quaternion.Euler(0, 17, 0);
                Check(worldMotion.TryRestoreState(underground) && entry.player.transform.position == away &&
                    Mathf.Abs(playground.ground.transform.position.y - underground.groundY) < .001f &&
                    worldMotion.CaptureState().clouds.travel == underground.clouds.travel &&
                    Quaternion.Angle(worldMotion.CaptureState().stars, underground.stars) < .01f,
                    "inactive playground ground, cloud and star pose restore without carrying the chapter player");
                Check(worldMotion.TryRestoreState(groundState), "playground height restored before return");
                foreach (var room in new[] { passage.Chapter, passage.Garden, passage.Vitruvian })
                {
                    var position = room.MotionOutput.StateSource<ChapterRoom.MotionState>();
                    Playground.LightMotion created = null;
                    if (room.puzzle)
                    {
                        var lamp = room.puzzle.field.Spawn(room.puzzle.ball.transform.position + Vector3.right * 2,
                            0, InstanceShape.Sphere, room.GetComponent<WorldDropRegion>());
                        created = lamp.GetComponent<Playground.LightMotion>();
                    }
                    var rest = Copy(position.CaptureState());
                    var sample = Copy(rest);
                    if (room.lamp) sample.lamp.position += Vector3.up * .35f;
                    for (int i = 0; i < sample.paintingPhases.Length; i++) sample.paintingPhases[i] += .42f;
                    if (room.puzzle)
                    {
                        sample.orbit.angle = Mathf.Repeat(rest.orbit.angle + 47, 360);
                        int index = Array.FindIndex(sample.orbit.created.lamps, l => l.id == created.SpawnId);
                        Check(index >= 0, "chapter output includes the generated lamp");
                        sample.orbit.created.lamps[index].motion.pose.position += Vector3.up;
                    }
                    var previousCreated = created ? created.CaptureMotion().pose.position : default;
                    var previousBall = room.puzzle ? room.puzzle.ball.transform.position : default;
                    Check(position.TryRestoreState(sample) &&
                        (!room.lamp || room.lamp.position == sample.lamp.position) &&
                        (!room.puzzle || room.puzzle.ball.transform.position != previousBall &&
                            created.CaptureMotion().pose.position == previousCreated + Vector3.up) &&
                        position.CaptureState().paintingPhases.SequenceEqual(sample.paintingPhases) &&
                        position.TryRestoreState(rest), "chapter motion round trip in " + room.name);
                    room.HoldLight();
                    var original = room.CaptureState();
                    var levels = JsonUtility.FromJson<ChapterRoom.LightState>(JsonUtility.ToJson(original));
                    levels.room.brightness = .45f;
                    for (int i = 0; i < levels.fixtures.Length; i++) levels.fixtures[i].brightness = (i+1f)/(levels.fixtures.Length+1);
                    Check(room.TryRestoreState(levels), "restore chapter fixtures " + room.name);
                    yield return null;
                    Check(JsonUtility.ToJson(room.CaptureState()) == JsonUtility.ToJson(levels) && room.TryRestoreState(original),
                        "each held chapter fixture retains its brightness");
                }
                var puzzle = passage.Vitruvian.puzzle;
                puzzle.Hold();
                var originalPuzzle = puzzle.CaptureState();
                var mixed = new VitruvianPuzzle.LightState { source = new EmissionState(.27f), ball = new EmissionState(.83f) };
                Check(puzzle.TryRestoreState(mixed) && puzzle.source.Brightness == .27f && puzzle.ball.Brightness == .83f,
                    "Vitruvian source and ball keep independent brightness");
                mixed.ball.brightness = 2;
                mixed.source.brightness = 0;
                Check(!puzzle.TryRestoreState(mixed) && puzzle.source.Brightness == .27f && puzzle.TryRestoreState(originalPuzzle),
                    "bad ball snapshot does not partially restore the source");
            }
            yield return WalkToMirror(entry, passage.Chapter);
            yield return Until(() => passage.InLesson && !passage.Transitioning, "return to teaching chamber");
            Result = checkStates ? "PASS: playground light, frame and sky, cross-region ground restore, chapter lamps, orbit and created lamp" : "PASS: Chapter I, Playground, Chapter II lesson, gallery, side rooms and return crossing";
        }
        static T Copy<T>(T state) where T : struct => JsonUtility.FromJson<T>(JsonUtility.ToJson(state));
        internal static IEnumerator Cross(WorldEntry e,Transform frame)
        {
            e.player.Teleport(frame.TransformPoint(new Vector3(0,.24f,-.65f)),frame.rotation);
            yield return null;
            yield return null;
            e.player.GetComponent<CharacterController>().Move(frame.forward*1.3f);
            yield return null;
        }
        internal static IEnumerator FoldGalleryForCheck(WorldEntry entry)
        {
            var box=entry.playground.Chapter.box;
            box.CloseInPlace(entry.player.transform.position);
            yield return Until(()=>box.Progress==0,"prepare closed-box interaction");
        }
        static IEnumerator Route(WorldEntry e,bool mirrorFirst)
        {
            var passage=e.playground;
            var state=e.board.State;
            e.OpenWorld(-1);
            yield return Until(()=>e.room.Opened&&!e.Busy,"initial open");
            e.board.Panel.SetOpen(false);
            var j=e.journey;
            yield return WhiteAscentChecks.Leave(e);
            yield return Cross(e,passage.World.door.transform);
            yield return Until(()=>!passage.IsOutside&&!passage.Transitioning,"original door returns indoors");
            var musicVoices=passage.World.Audio.GetComponents<AudioSource>();
            var voice=musicVoices.Single(a=>a.clip==passage.World.music.clip);
            Check(voice.isPlaying && voice.volume<passage.World.music.volume,"return music fades across scene switch");
            yield return Until(()=>!voice.isPlaying && musicVoices.Any(a=>a.clip==e.chapterOneMusic.clip && a.isPlaying),"crossfade back to Chapter I");
            Check(j.enabled&&!passage.InChapter,"indoor restored");
            yield return WhiteAscentChecks.Revisit(e);
            yield return Until(()=>passage.IsOutside&&!passage.Transitioning,"second fall");
            var frame=passage.World.chapterFrame;
            yield return Cross(e,frame);
            yield return Until(()=>passage.IsOutside && passage.Transitioning && e.blackBackground.color.a>.06f && e.blackBackground.color.a<.98f,"playground picture fades before the switch");
            voice=musicVoices.Single(a=>a.clip==passage.World.music.clip);
            Check(voice.isPlaying && voice.volume<passage.World.music.volume,"playground music is fading at the frame");
            yield return Until(()=>passage.InLesson && passage.Transitioning && e.blackBackground.color.a>.02f && e.blackBackground.color.a<.94f,"the teaching chamber fades in after loading");
            yield return ChapterLessonChecks.Traverse(e);
            yield return Until(()=>passage.InChapter&&!passage.Transitioning,"picture frame arrival");
            var chapter=passage.Chapter;
            Check(chapter.box.Opened&&state.Knows("mirror"),"arrives in the open gallery with the mirror vocabulary");
            var rim=chapter.mirrors.originals[0].Find("Frame left").GetComponent<Renderer>().sharedMaterial;
            yield return FoldGalleryForCheck(e);
            Check(rim.GetColor("_BaseColor").r>.95f && rim.GetColor("_EmissionColor").r>.5f,"the arrival rim is visible inside the dark box");
            state.TryAcquireWord("chapter.drop.light",e.board.Catalog.Word("light"));
            yield return CheckDropRegion(e);
            bool playgroundLight=passage.World.stateSource.TargetOn;
            state.TryAcquireSentence("chapter.check.off","negative light");
            yield return Until(()=>chapter.bulb.intensity<.001f&&!state.Groups.Any(g=>g.RuleId=="light.off"),"off retires");
            Check(RenderSettings.ambientLight==UnityEngine.Object.FindFirstObjectByType<RoomLighting>(FindObjectsInactive.Include).closedAmbient,"Chapter I closed ambient");
            var ink=new MaterialPropertyBlock();
            foreach(var side in chapter.box.GetComponent<FoldingInterior>().surfaces)
            {
                side.renderer.GetPropertyBlock(ink);
                Check(ink.GetVector("_ContactSeams").sqrMagnitude>3.9f && ink.GetFloat("_ClosedWeight")>.99f,"four visible closed creases on "+side.renderer.name);
            }
            Check(passage.World.stateSource.TargetOn==playgroundLight,"light command stops at portal");
            if(mirrorFirst)
            {
                yield return CollectMirror(e,chapter);
                Check(chapter.box.Progress==0,"collecting mirror leaves box closed");
                yield return WalkToMirror(e,chapter);
                yield return Until(()=>passage.InLesson && !passage.Transitioning,"gallery mirror returns to chamber");
                yield return ChapterLessonChecks.WalkThroughLessonMirror(e);
                yield return Until(()=>passage.InChapter&&!passage.Transitioning,"return to gallery");
                yield return FoldGalleryForCheck(e);
            }
            state.TryAcquireSentence("chapter.check.move","light move");
            Check(!chapter.lamp&&!chapter.emitter,"chapter has no cube lamp");
            state.TryAcquireSentence("chapter.check.open","positive world");
            yield return Until(()=>chapter.box.Progress>.1f,"chapter opening");
            Check(chapter.box.movingColliders.All(c=>c.enabled),"live folding collision");
            yield return Until(()=>chapter.box.Opened&&!e.Busy,"unfold without mirror");
            var shell=chapter.roomFill.GetComponent<OuterRoomEdges>();
            var ground=chapter.floor.GetComponent<Renderer>();
            Check(shell&&shell.surfaces.Contains(ground),"gallery floor belongs to outlined room");
            ground.GetPropertyBlock(ink);
            var min=ink.GetVector("_InkRoomMin");
            var max=ink.GetVector("_InkRoomMax");
            Check(max.x>min.x&&max.y>min.y&&max.z>min.z,"gallery has a complete inner boundary");
            foreach(var surface in shell.surfaces)
            {
                surface.GetPropertyBlock(ink);
                Check(ink.GetFloat("_UseInkRoomBounds")==1 && ink.GetVector("_InkRoomMin")==min &&
                    ink.GetVector("_InkRoomMax")==max && surface.sharedMaterial.shader==ground.sharedMaterial.shader,
                    "shared gallery ink on "+surface.name);
            }
            yield return WalkToMirror(e,chapter);
            yield return Until(()=>passage.InLesson && !passage.Transitioning,"gallery mirror returns to chamber");
            yield return ChapterLessonChecks.WalkThroughLessonMirror(e);
            yield return Until(()=>passage.InChapter&&!passage.Transitioning,"revisit chapter");
            Check(chapter.box.Opened&&chapter.bulb.intensity<.001f,"revisit preserves chapter");
            if(!mirrorFirst)yield return CollectMirror(e,chapter);
            Check(state.Knows("move"),"mirror travel retains vocabulary");
            yield return new WaitForFixedUpdate();
            state.TryAcquireSentence("chapter.check.on","positive light");
            yield return Until(()=>chapter.bulb.intensity>0,"light can switch back on");
            e.player.Teleport(chapter.arrival.position,chapter.arrival.rotation);
            yield return null;
            Check(rim.GetColor("_BaseColor").r<.1f,"the fully open gallery mirror has a black rim");
            e.RequestExit();
            yield return Until(()=>chapter.box.Progress<.64f && chapter.box.Progress>.28f,"the entrance folds back around the mirror");
            var middle=rim.GetColor("_BaseColor").r;
            Check(middle>.2f && middle<.9f,"the frame brightens continuously during closing");
            yield return Until(()=>e.DialogReady,"world exit confirmation");
            Check(chapter.box.Progress==0 && rim.GetColor("_BaseColor").r>.95f,"closed mirror is white again");
            e.CancelExit();e.OpenWorld(-1);
            yield return Until(()=>e.room.Opened&&!e.Busy,"portable box reopens");
            Check(chapter.box.Opened&&state.Knows("mirror"),"chapter retained after cancelling exit");
            var portablePanels=e.room.GetComponent<FoldingInterior>();
            foreach(var surface in portablePanels.surfaces)
            {
                surface.renderer.GetPropertyBlock(ink);
                Check(ink.GetFloat("_PanelOpacity")==0,"portable panels stay sunk after returning to the gallery");
            }
            yield return CheckGarden(e);
            Result="PASS";
        }
        static IEnumerator CheckGarden(WorldEntry e)
        {
            var passage=e.playground;
            var chapter=passage.Chapter;
            var garden=passage.Garden;
            var gate=chapter.gardenThreshold;
            var p=e.player;
            var state=e.board.State;
            yield return Until(()=>!state.Groups.Any(g=>g.RuleId=="light.on"),"previous light command retired");
            var lens=chapter.paintingLens.bounds.center;
            p.Teleport(lens+Vector3.down*13+Vector3.back*4,Quaternion.identity);
            p.view.LookAt(lens);p.AdoptCurrentView();Cursor.lockState=CursorLockMode.Locked;
            yield return null;
            Check(e.chamberLight.TryCollect()&&e.chamberLight.KnownFeedbackWord=="light","painting lamp light interaction");
            var galleryFill=chapter.roomFill;
            Check(galleryFill.style==e.journey.LightStyle,"shared Chapter I and gallery lighting style");
            float litFill=galleryFill.Fill;
            state.TryAcquireSentence("garden.gallery.off","negative light");
            yield return Until(()=>chapter.paintingSpot.intensity==0,"painting spotlight fades out");
            yield return Until(()=>galleryFill.Fill<litFill && RenderSettings.ambientLight==galleryFill.FillColor,"gallery bounce follows its real lights");
            Check(!e.chamberLight.LookingAtLight()&&garden.bulb.intensity==0,"unlit painting lamp and initially dark garden");
            p.Teleport(new Vector3(gate.position.x,.1f,gate.position.z+4.2f),Quaternion.LookRotation(-gate.forward));
            var walk=typeof(FirstPersonController).GetMethod("AdvanceMovement",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            for(int i=0;i<165;i++)walk.Invoke(p,new object[]{Vector2.up,true,1f/120,false});
            Check(passage.CurrentRoom==chapter,"gallery steps stop below the frame");
            for(int i=0;i<185;i++)walk.Invoke(p,new object[]{Vector2.up,true,1f/120,i==0});
            Check(passage.CurrentRoom==garden,"jump over the frame into the garden");
            Check(passage.DropRegion.allowInstantiation && passage.DropField,"garden accepts placed light instances");
            Check(!garden.lamp && !garden.emitter,"the garden has no fixed floating cube target");
            state.TryAcquireSentence("garden.fixtures.on","positive light");
            yield return Until(()=>garden.bulb.intensity>0 && !state.JudgementLocked,"garden light switches on and command retires");
            state.TryAcquireSentence("garden.fixtures.off","negative light");
            yield return Until(()=>garden.bulb.intensity==0 && !state.JudgementLocked,"garden light switches off and command retires");
            Check(chapter.paintingSpot.intensity==0,"garden command stays in garden");
            for(int i=0;i<330;i++)walk.Invoke(p,new object[]{Vector2.down,true,1f/120,i==175});
            Check(passage.CurrentRoom==chapter,"walk back into gallery");
            yield return Until(()=>!state.Groups.Any(g=>g.RuleId=="light.on"),"garden command retired");
            state.TryAcquireSentence("garden.gallery.on","positive light");
            yield return Until(()=>chapter.paintingSpot.intensity>0,"painting light switches on");
        }
        static IEnumerator CheckDropRegion(WorldEntry e)
        {
            var pass=e.playground;var region=pass.DropRegion;var panel=e.board.Panel;
            Check(region && region.allowInstantiation,"chapter room has drawer placement");
            yield return Until(()=>!e.Busy && !e.chamberLight.Collecting && !e.sentenceRuntime.presentation.Playing,
                "finish presentation before dragging in "+region.gameObject.scene.name);
            panel.SetOpen(true);
            yield return Until(()=>panel.FullyOpen,"drop panel finished opening");
            Vector2 point=new Vector2(.84f*Screen.width,.53f*Screen.height);
            Check(!panel.InputBlocked,"panel input available in "+region.gameObject.scene.name);
            Check(!RectTransformUtility.RectangleContainsScreenPoint(panel.ContentRoot,point),"drop point lies in the world");
            Check(e.board.State.Knows("light"),"light is available for placement");
            try{
                region.allowInstantiation=false;
                Check(!pass.TryDropShape(InstanceShape.Sphere,point),"disabled region ignores shape drops");
                region.allowInstantiation=true;
                Check(pass.TryDropShape(InstanceShape.Sphere,point),"chapter drawer creates a sphere");
                var lamp=pass.DropField.ActiveLamps.Select(l=>l.GetComponent<Playground.PlayerInstance>()).First(l=>l && l.Region==region);
                lamp.Recover(0);
            }finally{region.allowInstantiation=true;panel.SetOpen(false);}
        }
        internal static IEnumerator WalkToMirror(WorldEntry e,ChapterRoom chapter)
        {
            var towardMirror=Vector3.right;
            var approach=chapter.mirror.bounds.center-towardMirror*1.4f;
            approach.y=chapter.floor.bounds.max.y+.08f;
            e.player.Teleport(approach,Quaternion.LookRotation(towardMirror));
            yield return null;yield return null;
            e.player.GetComponent<CharacterController>().Move(towardMirror*1.4f);
            yield return null;
        }
        static IEnumerator CollectMirror(WorldEntry e,ChapterRoom chapter)
        {
            e.player.Teleport(chapter.mirror.bounds.center+Vector3.left*2-Vector3.up,Quaternion.LookRotation(Vector3.right));
            e.player.view.LookAt(chapter.mirror.bounds.center);e.player.AdoptCurrentView();
            Cursor.lockState=CursorLockMode.Locked;
            yield return null;
            Check(e.chamberLight.TryCollect(),"mirror raycast in dark");
            yield return Until(()=>e.board.State.Knows("mirror"),"mirror enters library");
        }
    }
}
