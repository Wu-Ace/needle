using System.Collections;
using System.IO;
using System.Reflection;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

public sealed class RecoveryControlSignsCheck : MonoBehaviour
{
    IEnumerator Start()
    {
        string output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../../Evidence/ControlSigns-20261119"));
        Directory.CreateDirectory(output);
        string report=Path.Combine(output,"runtime.txt");
        File.WriteAllText(report,"Save="+RecoveryIsolation.PersistentDataPath+"\n");
        float deadline=Time.realtimeSinceStartup+240;
        while((UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Lobby"||!ShaderWarmupGate.IsReady)&&Time.realtimeSinceStartup<deadline)yield return null;
        var network=FindFirstObjectByType<GameNetworkSession>();
        using(var socket=new System.Net.Sockets.UdpClient(0))
            typeof(GameNetworkSession).GetField("directPort",BindingFlags.Instance|BindingFlags.NonPublic)?.SetValue(network,((System.Net.IPEndPoint)socket.Client.LocalEndPoint).Port);
        FindFirstObjectByType<RecoveryGiftPanel>().StartCoroutine("StartRun");
        while(!HaystackDirector.ActiveLocalDirector&&Time.realtimeSinceStartup<deadline)yield return null;
        yield return new WaitForSecondsRealtime(25);
        var tiles=Terrain.activeTerrains;
        int samples=0;float maxGap=0;
        foreach(var a in tiles)
        {
            var c=a.GetComponent<TerrainCollider>();
            File.AppendAllText(report,"Terrain="+a.name+" position="+a.transform.position+" size="+a.terrainData.size+" colliderMatches="+(c&&c.terrainData==a.terrainData)+"\n");
            foreach(var b in tiles)
            {
                if(a==b)continue;
                var p=a.transform.position;var q=b.transform.position;var s=a.terrainData.size;var bs=b.terrainData.size;
                bool right=Mathf.Abs(p.x+s.x-q.x)<.01f, top=Mathf.Abs(p.z+s.z-q.z)<.01f;
                if(!right&&!top)continue;
                float lo=right?Mathf.Max(p.z,q.z):Mathf.Max(p.x,q.x);
                float hi=right?Mathf.Min(p.z+s.z,q.z+bs.z):Mathf.Min(p.x+s.x,q.x+bs.x);
                if(hi<=lo)continue;
                for(int i=0;i<=100;i++)
                {
                    float along=Mathf.Lerp(lo,hi,i/100f);
                    var v=right?new Vector3(q.x,0,along):new Vector3(along,0,q.z);
                    maxGap=Mathf.Max(maxGap,Mathf.Abs(a.SampleHeight(v)+p.y-b.SampleHeight(v)-q.y));samples++;
                }
            }
        }
        File.AppendAllText(report,"SeamSamples="+samples+" MaxGapMeters="+maxGap+"\n");
        foreach(var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if(t.GetComponent<NeedleInAHaystack.Gameplay.LooseHayClearControl>() == null)continue;
            File.AppendAllText(report,"Van="+t.position+"\n");
            var cam=new GameObject("Terrain inspection camera").AddComponent<Camera>();
            cam.CopyFrom(Camera.main);cam.depth=100;
            cam.transform.position=t.position+t.forward * 7f + Vector3.up * 3f;cam.transform.LookAt(t.position+Vector3.up);
            yield return new WaitForEndOfFrame();
                        foreach(var sign in FindObjectsByType<RecoveryControlSign>(FindObjectsSortMode.None)) {
                var label=sign.GetComponentInChildren<TMPro.TextMeshPro>();
                if(label) {label.transform.rotation=cam.transform.rotation; label.ForceMeshUpdate();}
            }
            var rt=new RenderTexture(1600,900,24);cam.targetTexture=rt;cam.Render();
            RenderTexture.active=rt;var tex=new Texture2D(1600,900,TextureFormat.RGB24,false);
            tex.ReadPixels(new Rect(0,0,1600,900),0,0);tex.Apply();File.WriteAllBytes(Path.Combine(output,"signs.png"),tex.EncodeToPNG());
            cam.targetTexture=null;RenderTexture.active=null;Destroy(tex);Destroy(rt);
            yield return new WaitForSecondsRealtime(2);Destroy(cam.gameObject);
            break;
        }
        File.AppendAllText(report,"Finished=true\n");
        Application.Quit();
    }
}
