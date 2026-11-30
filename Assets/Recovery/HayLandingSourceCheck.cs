#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Reflection;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

internal static class HayLandingProbe
{
    internal static IEnumerator Run(PhysicsPlayerController player, HaystackDirector pile, string output)
    {
        var f = BindingFlags.Instance | BindingFlags.NonPublic;
        var collider = (PhysicsHayCollider)typeof(HaystackDirector).GetField("physicsHayCollider",f).GetValue(pile);
        var heap = pile.PhysicsHay;
        string log = Path.Combine(output,"run.txt");
        void Log(string line) => File.AppendAllText(log,line+"\n");
        var capsule = player.GetComponent<CapsuleCollider>();
        var blast = typeof(HaystackDirector).GetMethod("BlastPhysicsHayServer",f,null,
            new[] {typeof(Vector3),typeof(Vector3),typeof(float),typeof(int),typeof(bool)},null);
        var openingMouse=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
        openingMouse.MakeCurrent();
        for(float limit=Time.realtimeSinceStartup+12;Time.realtimeSinceStartup<limit && !pile.IsFarmOpeningPlaying;){yield return null;}
        for(int i=0;i<6 && pile.IsFarmOpeningPlaying;i++){
            var button=(Rect)typeof(HaystackDirector).GetField("farmOpeningButton",f).GetValue(pile);
            var pos=new Vector2(button.center.x,Screen.height-button.center.y);
            var state=new UnityEngine.InputSystem.LowLevel.MouseState{position=pos};
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(openingMouse,state.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left,true));
            yield return new WaitForSecondsRealtime(.12f);
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(openingMouse,state);
            yield return new WaitForSecondsRealtime(.35f);
        }
        UnityEngine.InputSystem.InputSystem.RemoveDevice(openingMouse);
        Log($"openingDismissed={!pile.IsFarmOpeningPlaying}");
        bool pass = !pile.IsFarmOpeningPlaying;
        foreach (var site in new[] { (160,160), (192,160), (230,178) })
        {
            Vector3 point = heap.CellCenter(site.Item1,site.Item2);
            Vector3 rayTop = new Vector3(point.x, heap.SurfaceHeight(point)+30f, point.z);
            float snow = heap.GroundHeight(point);
            float Highest(out string name)
            {
                float highest = float.NegativeInfinity;
                name = "";
                foreach (var hit in Physics.RaycastAll(rayTop,Vector3.down,65f,-1,QueryTriggerInteraction.Ignore))
                    if (!hit.collider.transform.IsChildOf(player.transform) && hit.point.y > highest)
                    { highest = hit.point.y; name = hit.collider.name; }
                return highest;
            }
            foreach(var hit in Physics.RaycastAll(rayTop,Vector3.down,65f,-1,QueryTriggerInteraction.Ignore)){
                if(!hit.collider.name.StartsWith("Physics Hay Collision")) continue;
                var owner=hit.collider.GetComponentInParent<PhysicsHayCollider>();
                var directors=Resources.FindObjectsOfTypeAll<HaystackDirector>();
                string matches="";
                foreach(var director in directors) if((PhysicsHayCollider)typeof(HaystackDirector).GetField("physicsHayCollider",f).GetValue(director)==owner) matches+=director.name+"@"+director.gameObject.scene.name+" spawned="+director.IsSpawned+";";
                Log($"contact={hit.collider.name} y={hit.point.y:F3} scene={hit.collider.gameObject.scene.name} owner={owner?.GetInstanceID()} active={owner==collider} matchingDirectors={matches} path={hit.collider.transform.parent?.name}");
            }
            float before = Highest(out string oldSupport);
            player.ServerCommandTeleport(new Vector3(point.x,before+.1f,point.z),0f);
            yield return new WaitForSecondsRealtime(2f);
            ScreenCapture.CaptureScreenshot(Path.Combine(output,"before-"+site.Item1+".png")); float standing = capsule.bounds.min.y;
            bool standingOnHay = player.IsGrounded && player.GroundedOn && player.GroundedOn.name.StartsWith("Physics Hay Collision");
            int removed = (int)blast.Invoke(pile,new object[]{rayTop,new Vector3(point.x,snow-.4f,point.z),2.5f,int.MaxValue,false});
            float now = heap.SurfaceHeight(point);
            yield return null;
            float queued = Highest(out string queuedSupport);
            Log($"site={site} removed={removed} surface={now:F3} before={before:F3} support={oldSupport} queued={queued:F3} queuedSupport={queuedSupport} pending={collider.PendingChunks}");
            // Stay still throughout excavation and fall.
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            float fresh = Highest(out string newSupport);
            for(int tick=0;tick<300;tick++){yield return new WaitForFixedUpdate(); if(tick>12 && player.IsGrounded && Mathf.Abs(capsule.bounds.min.y-snow)<.08f)break;}
            ScreenCapture.CaptureScreenshot(Path.Combine(output,"after-"+site.Item1+".png")); float feet = capsule.bounds.min.y;
            bool landed = player.IsGrounded && Mathf.Abs(feet-snow)<.35f;
            bool ok = removed > 0 && standing - snow > 1f && fresh - snow < .15f && landed;
            Log($"site={site} afterPhysics={fresh:F3} support={newSupport} foot={feet:F3} ground={snow:F3} grounded={player.IsGrounded} PASS={ok}");
            Log($"settledOn={player.GroundedOn?.name} foot={capsule.bounds.min} velocity={player.Body.linearVelocity}");
            yield return new WaitForSecondsRealtime(.5f);
            var model=player.GetComponentInChildren<NativeMolePlayer>(true).GetComponent<SkinnedMeshRenderer>();
            var mesh=new Mesh();
            model.BakeMesh(mesh);
            float lowest=float.PositiveInfinity;
            foreach(var vertex in mesh.vertices) lowest=Mathf.Min(lowest,model.transform.TransformPoint(vertex).y);
            Object.Destroy(mesh);
            Log($"stationary={standingOnHay} fall={standing-feet:F3} visualFootAboveGround={lowest-snow:F3}");
            pass &= ok && standingOnHay && standing-feet>1f && Mathf.Abs(lowest-snow)<.18f;
        }
        var start=heap.CellCenter(heap.Width/2,heap.Width/2);
        for(int z=3;z<heap.Width-3;z+=4) for(int x=3;x<heap.Width-3;x+=4){
            var candidate=heap.CellCenter(x,z);
            if(heap.HayDepth(candidate)>heap.HayDepth(start)) start=candidate;
        }
        UnityEditor.EditorWindow.FocusWindowIfItsOpen(System.Type.GetType("UnityEditor.GameView,UnityEditor"));
        start.y=heap.SurfaceHeight(start)+.08f;
        player.ServerCommandTeleport(start,315f);
        yield return new WaitForSeconds(2f);
        player.SetMenuInputMode(false);player.SetTransitionInputMode(false);
        var mouse=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
        var keyboard=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
        mouse.MakeCurrent();keyboard.MakeCurrent();
        var pitch=typeof(PhysicsPlayerController).GetField("ownerTargetPitch",f);
        Cursor.lockState=CursorLockMode.Locked; Log($"tool start point={start} depth={heap.HayDepth(start)} tool={pile.GetEquippedTool(player.OwnerClientId)} input={player.AcceptGameplayInput}"); float original=capsule.bounds.min.y;
        long hay=pile.RemainingPileHay;
        float until=Time.time+6.5f;
        while(Time.time<until){
          pitch.SetValue(player,72f);
          UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.W));
          UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,new UnityEngine.InputSystem.LowLevel.MouseState().WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left, (until-Time.time)%1.3f<.93f));
          yield return null;
        }
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState());
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,new UnityEngine.InputSystem.LowLevel.MouseState());
        yield return new WaitForSeconds(2f);
        float foot=capsule.bounds.min.y;
        float gap=foot-heap.SurfaceHeight(capsule.bounds.center);
        long cleared=hay-pile.RemainingPileHay;
        bool toolPass=cleared>0 && original-foot>.5f && Mathf.Abs(gap)<.35f;
        Log($"Tool input: removed={cleared}, descent={original-foot:F3}, finalGap={gap:F3}, support={player.GroundedOn?.name}, pass={toolPass}");
        pass &=toolPass;
        ScreenCapture.CaptureScreenshot(Path.Combine(output,"tool.png"));
        yield return null;
        UnityEngine.InputSystem.InputSystem.RemoveDevice(mouse);
        UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);
        Log($"PASS={pass}");
        File.WriteAllText(Path.Combine(output,"done"),pass.ToString()); UnityEditor.EditorApplication.isPlaying=false;
    }
}



#endif





