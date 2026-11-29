using System.Collections;
using System.IO;
using System.Reflection;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class RecoveryMeteorLassoCheck : MonoBehaviour
{
    IEnumerator Start()
    {
        if(Path.GetFileName(RecoveryIsolation.PersistentDataPath)!="MeteorLassoTest"){Application.Quit(2);yield break;}
        float deadline=Time.realtimeSinceStartup+150;
        while((SceneManager.GetActiveScene().name!="Lobby" || !ShaderWarmupGate.IsReady) && Time.realtimeSinceStartup<deadline)yield return null;
        var net=FindFirstObjectByType<GameNetworkSession>();
        if(!net){Application.Quit(3);yield break;}
        using(var socket=new System.Net.Sockets.UdpClient(0))
            typeof(GameNetworkSession).GetField("directPort",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(net,((System.Net.IPEndPoint)socket.Client.LocalEndPoint).Port);
        var panel=GetComponent<RecoveryGiftPanel>();panel.StartCoroutine("StartRun");
        while((!HaystackDirector.ActiveLocalDirector || !RecoveryGiftPanel.HasLocalPlayer() || !Camera.main) && Time.realtimeSinceStartup<deadline)yield return null;
        var view=FindFirstObjectByType<ProductionCanvasView>();
        while(view && view.LoadingCoverAlpha>.001f && Time.realtimeSinceStartup<deadline)yield return null;
        yield return new WaitForSeconds(1);
        var pile=HaystackDirector.ActiveLocalDirector;
        if(!pile || !panel.Trigger(RecoveryMeteorLasso.GiftName)){Application.Quit(4);yield break;}
        while(!RecoveryMeteorLasso.Active && Time.realtimeSinceStartup<deadline)yield return null;
        if(!RecoveryMeteorLasso.Active){Application.Quit(5);yield break;}
        long before=pile.RemainingPileHay;
        var shot=RecoveryMeteorLasso.Active;
        shot.VerifySettlement=true;
        shot.ProfileWithoutSparks=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-meteor-profile-no-sparks")>=0;
        float start=Time.time;
        var marks=new[]{.45f,.95f,1.38f,2.48f,2.69f,3.55f,3.85f,4.25f,4.55f,4.82f,5.05f,6.15f,7.33f,7.60f,7.77f,8.70f,11.90f,12.40f};
        string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../Evidence/MeteorLassoProfile-20261123"));
        if(shot.ProfileWithoutSparks)dir=Path.Combine(dir,"no-sparks");
        Directory.CreateDirectory(dir);
        long beforeCollapse = -1;
        foreach(float mark in marks){
            while(Time.time-start<mark && Time.realtimeSinceStartup<deadline)yield return null;
            if(mark==8.70f)beforeCollapse=pile.RemainingPileHay;
            ScreenCapture.CaptureScreenshot(Path.Combine(dir,"frame-"+Mathf.RoundToInt(mark*100)+".png"));
        }
        while(shot && Time.realtimeSinceStartup<deadline)yield return null;
        float duration=Time.time-start;
        Debug.Log("[MeteorLassoCheck] duration="+duration+" hayBefore="+before+" hayAfter="+pile.RemainingPileHay+" beforeCollapse="+beforeCollapse+" settleDelta="+shot.SettlementHayDelta+" settledColumnSteps="+shot.SettledColumnSteps);
        bool passed = duration>=RecoveryMeteorLasso.Duration-.2f && duration<RecoveryMeteorLasso.Duration+.6f &&
            before>pile.RemainingPileHay && shot.SettlementHayDelta==0 && shot.SettledColumnSteps>0 && shot.ScorchedSurfaceColumns>0 && !shot;
        for(int repeat=2;repeat<=3 && passed;repeat++){
            long remaining = pile.RemainingPileHay;
            if(!panel.Trigger(RecoveryMeteorLasso.GiftName)){passed=false;break;}
            float until = Time.realtimeSinceStartup+55f;
            while(!RecoveryMeteorLasso.Active && Time.realtimeSinceStartup<until)yield return null;
            if(!RecoveryMeteorLasso.Active){passed=false;break;}
            float shotStart = Time.time;
            while(Time.time-shotStart<7.30f && Time.realtimeSinceStartup<until)yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(dir,$"repeat-{repeat}-approach.png"));
            while(RecoveryMeteorLasso.Active && Time.realtimeSinceStartup<until)yield return null;
            long removed = remaining-pile.RemainingPileHay;
            Debug.Log($"[MeteorLassoCheck] repeat={repeat} removed={removed}");
            passed = !RecoveryMeteorLasso.Active && removed>1000;
        }
        if(passed)passed=CheckBuriedNeedleProtection(pile);
        Application.Quit(passed?0:6);
    }

    static bool CheckBuriedNeedleProtection(HaystackDirector pile)
    {
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var type=typeof(HaystackDirector);
        var logical=(Unity.Netcode.NetworkVariable<int>)type.GetField("networkNeedleLogicalIndex",flags).GetValue(pile);
        var cell=(Unity.Netcode.NetworkVariable<int>)type.GetField("networkNeedleCell",flags).GetValue(pile);
        var revealed=(Unity.Netcode.NetworkVariable<bool>)type.GetField("networkNeedleVisuallyRevealed",flags).GetValue(pile);
        var cleared=type.GetMethod("IsNeedleHayCleared",flags);
        var available=type.GetMethod("IsLogicalStrandUnavailable",flags);
        var protect=type.GetMethod("ProtectBuriedNeedleAfterMeteor",flags);
        var renderer=(HayDomeRenderer)type.GetField("domeRenderer",flags).GetValue(pile);
        int Cover(int id)
        {
            int slice=renderer.ResolveLogicalStrandVerticalSlice(id);
            if(slice<0)return -1;
            int mask=pile.GetCellVerticalOccupancy(id%pile.CellCount)>>(slice+1);
            int layers=0;
            while(mask!=0){mask&=mask-1;layers++;}
            return layers;
        }

        // Only this isolated check runs here. Choose an occupied strand with thin overhead cover.
        int candidate=-1;
        for(int row=15;row<120 && candidate<0;row++){
            for(int col=0;col<pile.CellCount;col++){
                int id=row*pile.CellCount+col;
                if(id>=pile.TotalHayPieces || Cover(id)!=2)continue;
                if((bool)cleared.Invoke(pile,new object[]{id,col}) ||
                    (bool)available.Invoke(pile,new object[]{id}))continue;
                candidate=id;
                break;
            }
        }

        if(candidate<0){Debug.LogError("[MeteorLassoCheck] no suitable thin-cover fixture");return false;}
        var phase=(Unity.Netcode.NetworkVariable<HayRunPhase>)type.GetField("networkPhase",flags).GetValue(pile);
        phase.Value=HayRunPhase.Searching;
        logical.Value=candidate;
        cell.Value=candidate%pile.CellCount;
        var affected=new System.Collections.Generic.HashSet<int>{cell.Value};
        revealed.Value=true;
        protect.Invoke(pile,new object[]{affected});
        bool exposedStayed=logical.Value==candidate;
        revealed.Value=false;
        protect.Invoke(pile,new object[]{affected});
        int newCover=Cover(logical.Value);
        int newLayer=renderer.ResolveLogicalStrandVerticalSlice(logical.Value);
        bool passed=exposedStayed && logical.Value!=candidate && newCover>=5 && newLayer==0 && !revealed.Value;
        Debug.Log($"[MeteorLassoCheck] needle protection passed={passed}; cover 2 -> {newCover}; exposedStayed={exposedStayed}; destinationLayer={newLayer}");
        return passed;
    }
}