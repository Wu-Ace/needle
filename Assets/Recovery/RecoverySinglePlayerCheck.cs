using System;
using System.IO;
using System.Collections;
using System.Reflection;
using UnityEngine;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
public sealed class RecoverySinglePlayerCheck : MonoBehaviour
{
    IEnumerator Start()
    {
        string output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../../Evidence/SinglePlayerCleanup-20261119"));
        Directory.CreateDirectory(output);
        yield return new WaitForSecondsRealtime(15);
        var panel=GetComponent<RecoveryGiftPanel>();
        yield return (IEnumerator)typeof(RecoveryGiftPanel).GetMethod("StartRun",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(panel,null);
        yield return new WaitForSecondsRealtime(35);
        var voices=FindObjectsByType<ProximityVoiceChat>(FindObjectsInactive.Include,FindObjectsSortMode.None);
        int activeVoice=0,activeMic=0;
        foreach(var v in voices)if(v.enabled)activeVoice++;
        foreach(var b in Resources.FindObjectsOfTypeAll<Behaviour>())if(b.gameObject.scene.IsValid() && b.isActiveAndEnabled && (b.GetType().Namespace??"").StartsWith("MetaVoiceChat"))activeMic++;
        int lockers=FindObjectsByType<VanWardrobeLocker>(FindObjectsInactive.Include,FindObjectsSortMode.None).Length;
        bool player=FindFirstObjectByType<PhysicsPlayerController>()!=null;
        bool pass=player&&HaystackDirector.ActiveLocalDirector!=null&&lockers==0&&activeVoice==0&&activeMic==0&&!VanWardrobeLocker.OpenLocal(null)&&ProximityVoiceChat.AvailableMicrophones.Length==0;
        File.WriteAllText(Path.Combine(output,"runtime.txt"),(pass?"PASS":"FAIL")+" player="+player+" lockerRoots="+lockers+" voiceComponents="+voices.Length+" enabledVoice="+activeVoice+" activeMetaVoice="+activeMic+"\nSave="+RecoveryIsolation.PersistentDataPath);
        ScreenCapture.CaptureScreenshot(Path.Combine(output,"gameplay.png"));
        yield return new WaitForSecondsRealtime(2);
        Application.Quit(pass?0:1);
    }
}
