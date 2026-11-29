using System.Collections.Generic;
using UnityEngine;

// No locomotion curves are needed for the local first-person body's ragdoll.
// Retain the Animator/Avatar: hand bone lookup and ragdoll setup depend on them.
public static class RecoveryStaticBody
{
 static readonly HashSet<int> processed = new HashSet<int>();
 public static void Refresh()
 {
  foreach(var animator in Object.FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
  {
   var controller = animator.runtimeAnimatorController;
   if(!controller || controller.name != "CrewMember" || !processed.Add(animator.GetInstanceID())) continue;
   var replacement = new AnimatorOverrideController(controller);
   replacement.name = "First-person static body";
   var entries = new List<KeyValuePair<AnimationClip, AnimationClip>>();
   replacement.GetOverrides(entries);
   for(int i=0;i<entries.Count;i++)
   {
    var pose = new AnimationClip { name = "Independent static body pose", frameRate = 30 };
    entries[i] = new KeyValuePair<AnimationClip, AnimationClip>(entries[i].Key, pose);
   }
   replacement.ApplyOverrides(entries);
   animator.runtimeAnimatorController = replacement;
   Debug.Log("[RecoveryStaticBody] Removed CrewMember motion playback; retained skeleton for hands/ragdoll.");
  }
 }
}
