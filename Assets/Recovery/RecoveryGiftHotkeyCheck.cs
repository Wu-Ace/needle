using System;
using System.Collections;
using System.IO;
using System.Reflection;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Opt-in isolated input-to-queue regression; never dispatches destructive gifts.
public sealed class RecoveryGiftHotkeyCheck : MonoBehaviour
{
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    IEnumerator Start()
    {
        string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../../Evidence/GiftHotkeys-20261119"));
        Directory.CreateDirectory(dir);
        string report=Path.Combine(dir,"runtime.txt");
        File.WriteAllText(report,"Save="+RecoveryIsolation.PersistentDataPath+"\n");
        float deadline=Time.realtimeSinceStartup+180;
        while((UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Lobby" || !ShaderWarmupGate.IsReady)&&Time.realtimeSinceStartup<deadline)yield return null;
        var network=FindFirstObjectByType<GameNetworkSession>();
        using(var socket=new System.Net.Sockets.UdpClient(0))typeof(GameNetworkSession).GetField("directPort",Flags).SetValue(network,((System.Net.IPEndPoint)socket.Client.LocalEndPoint).Port);
        var gifts=GetComponent<RecoveryGiftPanel>();gifts.StartCoroutine("StartRun");
        while(!HaystackDirector.ActiveLocalDirector&&Time.realtimeSinceStartup<deadline)yield return null;
        yield return new WaitForSecondsRealtime(5);
        gifts.enabled=false;
        var type=typeof(RecoveryGiftPanel);
        var poll=type.GetMethod("PollGiftHotkeys",Flags);
        var queue=(IEnumerable)type.GetField("giftQueue",Flags).GetValue(gifts);
        var names=(string[])type.GetField("Names",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
        var keyboard=InputSystem.AddDevice<Keyboard>();keyboard.MakeCurrent();
        Cursor.lockState=CursorLockMode.Locked;
        bool passed=true;
        int cameraCount=Camera.allCamerasCount;
        Vector4 lightColour=Shader.GetGlobalVector("_MainLightColor"), lightPosition=Shader.GetGlobalVector("_MainLightPosition");
        var shaders=new System.Collections.Generic.Dictionary<Material,Shader>();
        foreach(var renderer in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            foreach(var material in renderer.sharedMaterials)if(material)shaders[material]=material.shader;
        for(int pad=0;pad<2;pad++)for(int index=0;index<names.Length;index++)
        {
            int slot=index%10;
            Key key=pad==0?(slot==9?Key.Digit0:(Key)((int)Key.Digit1+slot)):(slot==9?Key.Numpad0:(Key)((int)Key.Numpad1+slot));
            var keys=index>=20?new[]{Key.LeftCtrl,key}:index>=10?new[]{Key.LeftShift,key}:new[]{key};
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());InputSystem.Update();
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(keys));InputSystem.Update();
            int before=gifts.QueuedGiftCount;poll.Invoke(gifts,null);
            string last="";foreach(object item in queue)last=(string)item.GetType().GetField("Name").GetValue(item);
            bool ok=gifts.QueuedGiftCount==before+1&&last==names[index];
            InputSystem.Update();poll.Invoke(gifts,null);
            ok &= gifts.QueuedGiftCount==before+1;
            passed &= ok;
            File.AppendAllText(report,(pad==0?"top":"pad")+" "+index+" "+names[index]+"="+ok+"\n");
        }
        int count=gifts.QueuedGiftCount;
        type.GetMethod("SetOpen",Flags).Invoke(gifts,new object[]{true});
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());InputSystem.Update();
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Digit1));InputSystem.Update();poll.Invoke(gifts,null);
        bool panelAllowed=gifts.QueuedGiftCount==count+1;
        var player=Unity.Netcode.NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<PhysicsPlayerController>();
        bool movementRestored=player.AcceptGameplayInput && Cursor.lockState==CursorLockMode.Locked && !(bool)type.GetField("open",Flags).GetValue(gifts);
        count=gifts.QueuedGiftCount;
        type.GetField("editingSender",Flags).SetValue(gifts,true);
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());InputSystem.Update();
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Digit3));InputSystem.Update();poll.Invoke(gifts,null);
        bool typingBlocked=gifts.QueuedGiftCount==count;
        type.GetField("editingSender",Flags).SetValue(gifts,false);
        type.GetField("open",Flags).SetValue(gifts,false);Cursor.lockState=CursorLockMode.None;
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());InputSystem.Update();
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Digit2));InputSystem.Update();poll.Invoke(gifts,null);
        bool menuBlocked=gifts.QueuedGiftCount==count;
        passed &= panelAllowed && typingBlocked && menuBlocked && movementRestored;
        var engraving=HaystackDirector.ActiveLocalDirector.GetComponent<RecoveryHayEngraving>();
        bool engravingQueued=engraving!=null && RecoveryEngravingMark.Active.Count>0;
        bool immediateGlyph=false;
        foreach(var mark in RecoveryEngravingMark.Active)if(mark && mark.Mask && mark.Progress>0)
            foreach(var pixel in mark.Mask.GetPixels32())if(pixel.r>100){immediateGlyph=true;break;}
        bool sceneShadersPreserved=true;
        foreach(var pair in shaders)if(pair.Key && pair.Key.shader!=pair.Value)sceneShadersPreserved=false;
        bool lightingPreserved=Shader.GetGlobalVector("_MainLightColor")==lightColour && Shader.GetGlobalVector("_MainLightPosition")==lightPosition;
        bool camerasPreserved=Camera.allCamerasCount==cameraCount;
        passed &= engravingQueued && immediateGlyph && sceneShadersPreserved && lightingPreserved && camerasPreserved;
        File.AppendAllText(report,"panel-allowed="+panelAllowed+"\nmovement-restored="+movementRestored+"\ntyping-blocked="+typingBlocked+"\nmenu-block="+menuBlocked+"\nengraving-queued="+engravingQueued+"\nimmediate-glyph="+immediateGlyph+"\nscene-shaders-preserved="+sceneShadersPreserved+" materials="+shaders.Count+"\nlighting-preserved="+lightingPreserved+"\ncameras-preserved="+camerasPreserved+"\n"+(passed?"PASS":"FAIL"));
        InputSystem.RemoveDevice(keyboard);
        Application.Quit(passed?0:1);
    }
}

