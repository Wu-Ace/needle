using System.Collections.Generic;
using UnityEngine;
namespace NeedleInAHaystack.IndependentMotion {
 public sealed class MotionTiming { public bool Unscaled=true; public float InitialDelay; }
 public abstract class MotionCue {
  public string Label; public MotionTiming Timing=new MotionTiming(); public float DeclaredDuration=.24f;
  public float DampingX=.8f,DampingY=.8f,DampingZ=.8f,FrequencyX=7f,FrequencyY=7f,FrequencyZ=7f;
  protected Vector3 baseline; protected Quaternion rotation; protected abstract Transform Target {get;}
  protected abstract Vector3 Impulse {get;}
  public void Capture(){if(Target){baseline=Read();rotation=Target.localRotation;}}
  protected abstract Vector3 Read(); protected abstract void Write(Vector3 offset);
  public virtual void Restore(){if(Target)Write(Vector3.zero);}
  static float Response(float time,float velocity,float hz,float damping){float w=2*Mathf.PI*Mathf.Max(.1f,hz);float z=Mathf.Clamp(damping,0.01f,.99f);float wd=w*Mathf.Sqrt(1-z*z);return velocity*Mathf.Exp(-z*w*time)*Mathf.Sin(wd*time)/wd;}
  public bool Sample(float elapsed,float intensity){if(!Target)return false;float t=elapsed-Timing.InitialDelay;if(t<0)return true;if(t>=DeclaredDuration){Restore();return false;}Vector3 v=Impulse*intensity;float end=Mathf.SmoothStep(0,1,Mathf.Clamp01((DeclaredDuration-t)/.06f));Write(new Vector3(Response(t,v.x,FrequencyX,DampingX),Response(t,v.y,FrequencyY,DampingY),Response(t,v.z,FrequencyZ,DampingZ))*end);return true;}
 }
 public sealed class PositionCue:MotionCue { public enum Spaces{Local} public enum Modes{Bump} public Spaces Space;public Modes Mode;public Transform AnimatePositionTarget;public Vector3 BumpPositionMin,BumpPositionMax;protected override Transform Target=>AnimatePositionTarget;protected override Vector3 Impulse=>(BumpPositionMin+BumpPositionMax)*.5f;protected override Vector3 Read()=>Target.localPosition;protected override void Write(Vector3 o){Target.localPosition=baseline+o;} }
 public sealed class RotationCue:MotionCue { public enum Modes{Bump}public Modes Mode;public Space RotationSpace;public Transform AnimateRotationTarget;public Vector3 BumpRotationMin,BumpRotationMax;protected override Transform Target=>AnimateRotationTarget;protected override Vector3 Impulse=>(BumpRotationMin+BumpRotationMax)*.5f;protected override Vector3 Read()=>Target.localEulerAngles;protected override void Write(Vector3 o){Target.localRotation=rotation*Quaternion.Euler(o);} }
 public sealed class ScaleCue:MotionCue { public enum Modes{Bump}public Modes Mode;public Transform AnimateScaleTarget;public Vector3 BumpScaleMin,BumpScaleMax;protected override Transform Target=>AnimateScaleTarget;protected override Vector3 Impulse=>(BumpScaleMin+BumpScaleMax)*.5f;protected override Vector3 Read()=>Target.localScale;protected override void Write(Vector3 o){Target.localScale=baseline+o;} }
 [DefaultExecutionOrder(-100)] public sealed class MotionPlayer:MonoBehaviour {
 public List<MotionCue> FeedbacksList=new List<MotionCue>(); float started,intensity;bool playing;
 public void AddFeedback(MotionCue cue){FeedbacksList.Add(cue);} public void Initialization(bool force=false){foreach(var c in FeedbacksList)c.Capture();}
 public void PlayFeedbacks(){PlayFeedbacks(Vector3.zero,1);} public void PlayFeedbacks(Vector3 origin,float strength){RestoreInitialValues();started=Time.unscaledTime;intensity=strength;playing=true;}
 public void StopFeedbacks(){playing=false;}public void RestoreInitialValues(){foreach(var c in FeedbacksList)c.Restore();}
 void Update(){if(!playing)return;bool active=false;foreach(var c in FeedbacksList)active|=c.Sample(Time.unscaledTime-started,intensity);playing=active;}
 void OnDisable(){StopFeedbacks();RestoreInitialValues();}
 }
}
