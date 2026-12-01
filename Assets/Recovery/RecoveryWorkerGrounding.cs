using System;
using System.Collections;
using System.Reflection;
using UnityEngine;

// Helpers walk with a ground-level root, unlike the player's capsule-centred root.
public static class RecoveryWorkerGrounding
{
    static Type cachedType;
    static FieldInfo[] collections = Array.Empty<FieldInfo>();
    static FieldInfo[] roots = Array.Empty<FieldInfo>();
    static FieldInfo progress;

    static void CacheFields(Type type)
    {
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        const BindingFlags members = fields | BindingFlags.Public;
        Type helper = type.GetMethod("SpawnHelper", fields)?.ReturnType;
        collections = helper == null ? Array.Empty<FieldInfo>() : Array.FindAll(type.GetFields(fields), field =>
        {
            if (!field.FieldType.IsGenericType) return false;
            Type[] args = field.FieldType.GetGenericArguments();
            return args.Length == 1 && args[0] == helper;
        });
        roots = helper == null ? Array.Empty<FieldInfo>() :
            Array.FindAll(helper.GetFields(members), field => field.FieldType == typeof(GameObject));
        progress = helper == null ? null : Array.Find(helper.GetFields(members),
            field => field.Name == "a" && field.FieldType == typeof(long));
        cachedType = type;
    }

    public static void Refresh(object mod)
    {
        if (mod == null) return;
        if (mod.GetType() != cachedType) CacheFields(mod.GetType());
        foreach (var field in collections)
        {
            if(!(field.GetValue(mod) is IEnumerable entries))continue;
            foreach(var entry in entries)
            foreach(var member in roots)
            {

                var root=member.GetValue(entry) as GameObject;
                if(!root || root.GetComponent<RecoveryWorkerFeet>())continue;
                var animator=root.GetComponentInChildren<Animator>(true);
                if(!animator || !animator.isHuman)continue;
                root.AddComponent<RecoveryWorkerFeet>().Align(animator);
                var sender=RecoveryGiftPanel.OriginalSender;
                if(RecoveryGiftPanel.OriginalGift=="Helpers" && sender!=null && sender.Model==null)
                {
                    sender.Model=root.transform;
                    var progressField = progress;
                    if(progressField!=null)sender.JobProgress=()=>(long)progressField.GetValue(entry);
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
