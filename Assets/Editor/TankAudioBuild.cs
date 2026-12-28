using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
internal static class TankAudioBuild {
 public static void Run(){
 foreach(var name in new[]{"TankFire","TankImpact"}){
 var c=Resources.Load<AudioClip>("audio/"+name);
 if(!c) throw new Exception("Missing "+name);
 var data=new float[c.samples*c.channels];
 if(!c.GetData(data,0) || data.Max(x=>Math.Abs(x))<.02f)throw new Exception("Silent "+name);
 Debug.Log("Verified tank sample "+name+" peak="+data.Max(x=>Math.Abs(x)));
 }
 var path=Path.GetFullPath("../TankAudioPlayer/Find That Needle!.exe");
 Directory.CreateDirectory(Path.GetDirectoryName(path));
 var report=NeedlePreviewBuild.Run(() => BuildPipeline.BuildPlayer(EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),path,BuildTarget.StandaloneWindows64,BuildOptions.None));
 if(report.summary.result!=BuildResult.Succeeded)throw new Exception(report.summary.result.ToString());
 }
}
