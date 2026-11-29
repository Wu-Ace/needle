using System;
using System.IO;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;

public sealed class RecoveryLocalReturnCheck : MonoBehaviour
{
    IEnumerator Start()
    {
        bool winter=Array.IndexOf(Environment.GetCommandLineArgs(),"-winter-preview-test")>=0;
        if(winter && !RecoveryIsolation.PersistentDataPath.EndsWith("WinterCanopyVariation20261122",StringComparison.Ordinal)){Application.Quit(1);yield break;}
        string output=Path.GetFullPath(Path.Combine(Application.dataPath,winter?"../../../../Evidence/WinterCanopyVariation-20261122":"../../../../Evidence/MenuBackdropReturn-20261121"));
        Directory.CreateDirectory(output);
        string report=Path.Combine(output,"runtime.txt");
        File.WriteAllText(report,"Save="+RecoveryIsolation.PersistentDataPath+"\n");
        yield return new WaitForSecondsRealtime(20);
        
        bool pass=true;
        for(int cycle=1;cycle<=(winter?1:2);cycle++)
        {
            yield return (IEnumerator)typeof(RecoveryGiftPanel).GetMethod("StartRun",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(GetComponent<RecoveryGiftPanel>(),null);
            yield return new WaitForSecondsRealtime(35);
            bool entered=SceneManager.GetActiveScene().name=="NeedleInAHaystack" && FindFirstObjectByType<PhysicsPlayerController>()!=null && HaystackDirector.ActiveLocalDirector!=null;
            if(winter && entered)
            {
                var player = FindFirstObjectByType<PhysicsPlayerController>();
                var center = HaystackDirector.ActiveLocalDirector.transform.position;
                var hay = FindFirstObjectByType<HayDomeRenderer>();
                if(hay) center = hay.Layout.center;
                var spot = center + Vector3.back * (hay ? hay.Layout.radius + 17f : 25f);
                foreach(var terrain in Terrain.activeTerrains)
                {
                    var relative = spot - terrain.transform.position;
                    var size = terrain.terrainData.size;
                    if(relative.x < 0 || relative.z < 0 || relative.x > size.x || relative.z > size.z) continue;
                    spot.y = terrain.SampleHeight(spot) + terrain.transform.position.y + .35f;
                    break;
                }
                player.ServerCommandTeleport(spot, 0f);
                yield return new WaitForSecondsRealtime(5);
                ScreenCapture.CaptureScreenshot(Path.Combine(output,"farm-outside.png"));
                yield return new WaitForSecondsRealtime(2);
                var market = GameObject.Find("Tool Market");
                if(market)
                {
                    var towardForest = Vector3.ProjectOnPlane(market.transform.position - center, Vector3.up).normalized;
                    var marketSpot = market.transform.position - towardForest * 3f + Vector3.up * .4f;
                    float yaw = Quaternion.LookRotation(towardForest).eulerAngles.y;
                    player.ServerCommandTeleport(marketSpot, yaw);
                    yield return new WaitForSecondsRealtime(4);
                    ScreenCapture.CaptureScreenshot(Path.Combine(output,"forest-edge.png"));
                    yield return new WaitForSecondsRealtime(2);
                }
            }
            var hud=FindFirstObjectByType<ProductionCanvasHud>();
            typeof(ProductionCanvasHud).GetMethod("LeaveCrew",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(hud,null);
            yield return new WaitForSecondsRealtime(20);
            if(winter)
            {
                float timeout = Time.realtimeSinceStartup + 60f;
                var screenName = typeof(ProductionCanvasHud).GetField("lastScreen", BindingFlags.Instance | BindingFlags.NonPublic);
                while(Time.realtimeSinceStartup < timeout)
                {
                    var current = FindFirstObjectByType<ProductionCanvasHud>();
                    if(current && (string)screenName.GetValue(current) == "main") break;
                    yield return null;
                }
                yield return new WaitForSecondsRealtime(8);
            }
            yield return new WaitForEndOfFrame();
            hud=FindFirstObjectByType<ProductionCanvasHud>();
            var steam=FindFirstObjectByType<SteamLobbySessionAdapter>();
            var network=FindFirstObjectByType<GameNetworkSession>();
            string pending=(string)typeof(ProductionCanvasHud).GetField("pendingConnectionError",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(hud);
            string presented=(string)typeof(ProductionCanvasHud).GetField("lastPresentedConnectionError",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(hud);
            var camera = GameObject.Find("Lobby Camera");
            bool overhead = camera && camera.GetComponent<RecoveryMenuOverhead>() &&
                Mathf.Abs(Mathf.DeltaAngle(camera.transform.eulerAngles.x, 58f)) < 1f;
            bool propsHidden = !GameObject.Find("Menu Crew Van") && !GameObject.Find("Menu Radio Table (Editable)");
            bool ok=overhead && propsHidden && entered && SceneManager.GetActiveScene().name=="Lobby" && !network.IsListening && string.IsNullOrEmpty(network.LastError) && !steam.HasConnectionError && string.IsNullOrEmpty(pending) && string.IsNullOrEmpty(presented);
            pass &= ok;
            File.AppendAllText(report,$"Cycle={cycle} PASS={ok} entered={entered} overhead={overhead} propsHidden={propsHidden} scene={SceneManager.GetActiveScene().name} steam={steam.StatusMessage} error={network.LastError} pending={pending} presented={presented}\n");
            ScreenCapture.CaptureScreenshot(Path.Combine(output,$"return-{cycle}.png"));
            yield return new WaitForSecondsRealtime(2);
        }
        File.AppendAllText(report,pass?"PASS\n":"FAIL\n");
        Application.Quit(pass?0:1);
    }
}
