using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

public sealed class RecoveryTornadoRespawnCheck : MonoBehaviour
{
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    string report;
    bool passed = true;
    void Check(string name, bool ok) { passed &= ok; File.AppendAllText(report, name + "=" + ok + "\n"); }
    IEnumerator Start()
    {
        report=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../../Evidence/TornadoRespawn-20261119/runtime.txt"));
        File.WriteAllText(report,"Save="+RecoveryIsolation.PersistentDataPath+"\n");
        float deadline=Time.realtimeSinceStartup+180;
        while((UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Lobby"||!ShaderWarmupGate.IsReady)&&Time.realtimeSinceStartup<deadline) yield return null;
        var network=FindFirstObjectByType<GameNetworkSession>();
        using(var socket=new System.Net.Sockets.UdpClient(0))
            typeof(GameNetworkSession).GetField("directPort",Flags).SetValue(network,((System.Net.IPEndPoint)socket.Client.LocalEndPoint).Port);
        var gifts=GetComponent<RecoveryGiftPanel>();
        gifts.StartCoroutine("StartRun");
        while(!HaystackDirector.ActiveLocalDirector&&Time.realtimeSinceStartup<deadline) yield return null;
        yield return new WaitForSecondsRealtime(15);
        var player=FindFirstObjectByType<PhysicsPlayerController>();
        Check("player",player!=null);
        Check("gift",gifts.Trigger("Tornado", "{\"viewer_name\":\"Tornado Test Viewer\",\"event_id\":\"tornado-sender-check\"}"));
        yield return new WaitForSecondsRealtime(2);
        var storm=TornadoAgent.ActiveServerTornado;
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tornado-sender-check") >= 0)
        {
            float until = Time.realtimeSinceStartup + 25f;
            while (!storm && Time.realtimeSinceStartup < until)
            {
                yield return null;
                storm = TornadoAgent.ActiveServerTornado;
            }
            yield return new WaitForSecondsRealtime(2f);
            yield return new WaitForEndOfFrame();
            var image = ScreenCapture.CaptureScreenshotAsTexture();
            if (image)
            {
                string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../Evidence/TornadoSenderVisibility-20261123/sender.png"));
                File.WriteAllBytes(path, image.EncodeToPNG());
                Destroy(image);
            }
            Application.Quit(storm && image ? 0 : 1);
            yield break;
        }
        Check("storm",storm!=null);
        if(!player||!storm){Application.Quit(1);yield break;}
        var vitals=player.GetComponent<PlayerVitals>();
        var ragdoll=player.GetComponent<CrewRagdoll>();
        var captures=(Dictionary<ulong,double>)typeof(TornadoAgent).GetField("crewCaptureStartedAt",Flags).GetValue(storm);
        var immunity=(Dictionary<ulong,double>)typeof(TornadoAgent).GetField("crewReleaseImmunityUntil",Flags).GetValue(storm);
        var apply=typeof(TornadoAgent).GetMethod("ApplyCrewForcesServer",Flags);
        var players=(List<PhysicsPlayerController>)typeof(TornadoAgent).GetField("cachedPlayers",Flags).GetValue(storm);
        if(!players.Contains(player))players.Add(player);
        for(int cycle=0;cycle<3;cycle++)
        {
            vitals.TryTornadoTossServer(6,Vector3.up*10);
            yield return new WaitForFixedUpdate();
            vitals.KillInstantlyServer();
            captures[player.NetworkObjectId]=0;
            ragdoll.SetExternalFieldAcceleration(Vector3.right*100,27,.5f,Vector3.zero,10);
            Check("reset"+cycle,player.ResetToSpawnServer("tornado_regression"));
            Check("field-cleared"+cycle,(float)typeof(CrewRagdoll).GetField("externalFieldExpiresAt",Flags).GetValue(ragdoll)<Time.unscaledTime);
            vitals.ResetServer();
            Vector3 spawn=player.Body.position;
            for(int i=0;i<20;i++)
            {
                apply.Invoke(storm,new object[]{player.Body.position,HaystackDirector.ActiveLocalDirector,storm.NetworkManager.ServerTime.Time,1f});
                yield return new WaitForSecondsRealtime(.1f);
            }
            Check("capture-cleared"+cycle,!captures.ContainsKey(player.NetworkObjectId));
            Check("immunity-retained"+cycle,immunity.ContainsKey(player.NetworkObjectId));
            Check("standing"+cycle,!player.IsCollapsed&&!vitals.IsDowned&&!vitals.IsDead);
            Check("stable-spawn"+cycle,Vector3.Distance(spawn,player.Body.position)<3f);
            yield return new WaitForSecondsRealtime(1);
        }
        // Spawn lies outside the fence: after immunity expires it must not be
        // repeatedly recovered by a storm that has never captured this life.
        Vector3 finalSpawn=player.Body.position;
        yield return new WaitForSecondsRealtime(10);
        var recovery=(Dictionary<ulong,double>)typeof(TornadoAgent).GetField("crewNextBoundaryRecoveryAt",Flags).GetValue(storm);
        Check("no-boundary-reset-after-protection",!recovery.ContainsKey(player.NetworkObjectId));
        Check("stable-after-protection",Vector3.Distance(finalSpawn,player.Body.position)<3f);
        File.AppendAllText(report,passed?"PASS\n":"FAIL\n");
        Application.Quit(passed?0:1);
    }
}
