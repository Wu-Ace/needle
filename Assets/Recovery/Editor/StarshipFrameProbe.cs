using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using NeedleInAHaystack.Gameplay;

[InitializeOnLoad]
static class StarshipFrameProbe
{
    const string Folder = "Temp/RecoveryEditorProbe/";
    static readonly List<float> samples = new List<float>();
    static readonly FrameTiming[] timing = new FrameTiming[1];
    static float gpu, cpu, handoff;
    static bool host, sent, seen, finished; static RecoveryGiftPanel panel;
    static readonly int[] sweepModes={3,2,7,6,6,7,2,3};
    static int frame, firstProfileFrame; static bool previousProfiler;
    static StarshipFrameProbe(){ EditorApplication.update += Tick; }
    [InitializeOnEnterPlayMode]
    static void ResetRun()
    {
        host=sent=seen=finished=false;
        gpu=cpu=handoff=0;
        frame=-1;
        panel=null;
        samples.Clear();
    }
    static void Tick()
    {
        if (finished && EditorApplication.isPlaying) return;
        if (!File.Exists(Folder+"starship.run") || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        int mode = int.Parse(File.ReadAllText(Folder+"starship.run").Trim());
        if (!EditorApplication.isPlayingOrWillChangePlaymode){EditorApplication.isPlaying=true;return;}
        if (!EditorApplication.isPlaying || frame==Time.frameCount) return;
        frame=Time.frameCount;
        if(!panel)panel=UnityEngine.Object.FindFirstObjectByType<RecoveryGiftPanel>();
                if(Time.frameCount%50==0)File.WriteAllText(Folder+"starship.state",$"{mode} scene={UnityEngine.SceneManagement.SceneManager.GetActiveScene().name} panel={panel} host={host} sent={sent} seen={seen} active={RecoveryMeteorLasso.Active}");
        if(!panel)return;
        RecoveryMeteorLasso.ProfileMode=mode>=10?sweepModes[mode-10]:mode;
        if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Lobby"){
            if(!host){panel.StartCoroutine(panel.StartPhysicsTestRun());host=true;}
            return;
        }
        if(!sent){
            if(Time.timeSinceLevelLoad<8 || !(bool)typeof(RecoveryGiftPanel).GetMethod("HasLocalPlayer",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static).Invoke(null,null))return;
            var farm=HaystackDirector.ActiveLocalDirector;
            var renderer=UnityEngine.Object.FindFirstObjectByType<PhysicsHayRenderer>();
            if(!farm || !farm.UsesPhysicsPile || !renderer || !renderer.isActiveAndEnabled){
                File.Delete(Folder+"starship.run");
                Debug.LogError("Starship timing cancelled. The active farm needs a physics hay pile and renderer.");
                return;
            }
            File.WriteAllText(Folder+"starship-pile.txt",$"UsesPhysicsPile={farm.UsesPhysicsPile} renderer={renderer} hay={farm.RemainingPileHay} res={Screen.width}x{Screen.height}");
            previousProfiler=UnityEngine.Profiling.Profiler.enabled;
            UnityEditorInternal.ProfilerDriver.enabled=true;
            sent=panel.Trigger("MeteorLasso");
            return;
        }
        var shot=RecoveryMeteorLasso.Active;
        if(shot && (mode>=10?shot.SweepWindow:shot.LaserVisible)){
            if(!seen){handoff=Time.unscaledDeltaTime*1000; firstProfileFrame=UnityEditorInternal.ProfilerDriver.lastFrameIndex;}
            seen=true;samples.Add(Time.unscaledDeltaTime*1000);
            FrameTimingManager.CaptureFrameTimings();
            if(FrameTimingManager.GetLatestTimings(1,timing)>0){cpu+=(float)timing[0].cpuFrameTime;gpu+=(float)timing[0].gpuFrameTime;}
        }
        if(!seen || shot)return;
                finished=true; samples.Sort();
        var report = new List<string>();
        int last=UnityEditorInternal.ProfilerDriver.lastFrameIndex;
        for(int f=Math.Max(firstProfileFrame-1,UnityEditorInternal.ProfilerDriver.firstFrameIndex);f<=last;f++){
            using(var raw=UnityEditorInternal.ProfilerDriver.GetRawFrameDataView(f,0)){
                if(!raw.valid)continue;
                var heavy=new List<string>();
                for(int i=0;i<raw.sampleCount;i++){
                    float ms=raw.GetSampleTimeMs(i);
                    if(ms>=4 || (ms>.05f && (raw.GetSampleName(i).StartsWith("Dome.") || raw.GetSampleName(i)=="Starship.Cut")))heavy.Add(raw.GetSampleName(i)+"="+ms.ToString("F1"));
                }
                report.Add($"{f-firstProfileFrame} {raw.frameTimeMs:F1} "+string.Join(" ",heavy));
            }
        }
        File.WriteAllLines(Folder+"starship-timeline-"+mode+".txt",report);
        UnityEngine.Profiling.Profiler.enabled=previousProfiler;
        File.AppendAllText(Folder+"starship.csv", $"{mode},{samples.Count},{handoff:F2},{samples[(int)((samples.Count-1)*.95f)]:F2},{samples[samples.Count-1]:F2},{cpu/samples.Count:F2},{gpu/samples.Count:F2}\n");
        if(mode==3 || mode==17)File.Delete(Folder+"starship.run");else File.WriteAllText(Folder+"starship.run",(mode+1).ToString());
        EditorApplication.isPlaying=false;
    }
}
