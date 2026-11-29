using System;
using System.Collections;
using System.Reflection;
using UnityEngine;

// Helpers walk with a ground-level root, unlike the player's capsule-centred root.
public static class RecoveryWorkerGrounding
{
    public static void Refresh(object mod)
    {
        if(mod==null)return;
        var type=mod.GetType();
        var helper=type.GetMethod("SpawnHelper",BindingFlags.Instance|BindingFlags.NonPublic)?.ReturnType;
        if(helper==null)return;
        foreach(var field in type.GetFields(BindingFlags.Instance|BindingFlags.NonPublic))
        {
            if(!field.FieldType.IsGenericType || field.FieldType.GetGenericArguments().Length!=1 || field.FieldType.GetGenericArguments()[0]!=helper)continue;
            if(!(field.GetValue(mod) is IEnumerable entries))continue;
            foreach(var entry in entries)
            foreach(var member in helper.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic))
            {
                if(member.FieldType!=typeof(GameObject))continue;
                var root=member.GetValue(entry) as GameObject;
                if(!root || root.GetComponent<RecoveryWorkerFeet>())continue;
                var animator=root.GetComponentInChildren<Animator>(true);
                if(!animator || !animator.isHuman)continue;
                root.AddComponent<RecoveryWorkerFeet>().Align(animator);
                var sender=RecoveryGiftPanel.OriginalSender;
                if(RecoveryGiftPanel.OriginalGift=="Helpers" && sender!=null && sender.Model==null)
                {
                    sender.Model=root.transform;
                    var progress=Array.Find(helper.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic),
                        f=>f.FieldType==typeof(long) && f.Name=="a");
                    if(progress!=null)sender.JobProgress=()=>(long)progress.GetValue(entry);
                }
            }
        }
    }
}

public sealed class RecoveryWorkerFeet : MonoBehaviour
{
    public float Correction {get;private set;}
    public void Align(Animator animator)
    {
        float bottom=float.PositiveInfinity;
        var baked=new Mesh();
        foreach(var skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if(!skin.enabled || skin.forceRenderingOff || !skin.sharedMesh)continue;
            skin.BakeMesh(baked);
            foreach(var vertex in baked.vertices)bottom=Mathf.Min(bottom,skin.transform.TransformPoint(vertex).y);
        }
        Destroy(baked);
        if(!float.IsFinite(bottom))return;
        Correction=transform.position.y-bottom+.015f;
        // Move presentation together (body, vacuum, name), leaving path/work coordinates intact.
        foreach(Transform child in transform)child.position+=Vector3.up*Correction;
        Debug.Log("[WorkerGrounding] "+name+" root="+transform.position+" soleBefore="+bottom+" correction="+Correction);
    }
}
