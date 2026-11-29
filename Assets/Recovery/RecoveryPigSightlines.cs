using System.Collections.Generic;
using UnityEngine;

// During a parade, cut away scenery between the follow camera and any participant.
// Renderer-only overrides leave the van, terrain and gameplay colliders operational.
[DefaultExecutionOrder(30000)]
public sealed class RecoveryPigSightlines : MonoBehaviour
{
    readonly List<Renderer> scenery = new List<Renderer>();
    readonly HashSet<Renderer> hidden = new HashSet<Renderer>();
    readonly List<Vector3> targets = new List<Vector3>(13);
    RecoveryViewerGiftActor[] actors;
    public static RecoveryPigSightlines Active {get;private set;}
    NeedleInAHaystack.PhysicsPlayerController player;
    NeedleInAHaystack.CrewRagdoll rag;
    Bounds sightVolume;
    float refresh;
    Vector3 direction;
    const float PullbackDuration = .18f;
    Pose entryView;
    float pullbackStarted;

    void OnEnable()
    {
        Active=this;
        player=GetComponent<NeedleInAHaystack.PhysicsPlayerController>();
        rag=GetComponent<NeedleInAHaystack.CrewRagdoll>();
        refresh=0;
        direction=Vector3.zero;
        pullbackStarted = -1f;
        if (player && player.ViewCamera)
        {
            var view = player.ViewCamera.transform;
            entryView = new Pose(view.position, view.rotation);
        }
    }

    void Collect(Vector3 center)
    {
        actors=FindObjectsByType<RecoveryViewerGiftActor>(FindObjectsSortMode.None);
        scenery.Clear();
        foreach(var renderer in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if(renderer.transform.IsChildOf(transform) || !renderer.enabled ||
               renderer.bounds.SqrDistance(center)>32f*32f ||
               renderer.GetComponentInParent<RecoveryViewerGiftActor>() ||
               renderer is SpriteRenderer && renderer.GetComponentInParent<Canvas>()) continue;
            scenery.Add(renderer);
        }
        refresh=Time.unscaledTime+1f;
    }

    public bool CutsNature(Camera camera,Bounds bounds) =>
        player && (!camera || camera==player.ViewCamera) && sightVolume.Intersects(bounds);

    void LateUpdate()
    {
        if(!player || !player.ViewCamera || !player.CameraPivot || !rag){enabled=false;return;}
        Vector3 hips=rag.IsRagdolling && rag.HipsAnchor ? rag.HipsAnchor.position : player.transform.position+Vector3.up*.75f;
        var director=NeedleInAHaystack.Gameplay.HaystackDirector.ActiveLocalDirector;
        Vector3 outward=director ? Vector3.ProjectOnPlane(hips-director.DomeCenterWorld,Vector3.up).normalized : Vector3.back;
        if(outward.sqrMagnitude<.1f)outward=Vector3.back;
        var camera=player.ViewCamera;
        var pivot=player.CameraPivot;
        if(Time.unscaledTime>=refresh || actors==null) Collect(hips);
        targets.Clear();
        targets.Add(hips);
        bool hasPigs = false;
        foreach(var actor in actors)
            if(actor && actor.Group.Key=="PigParade")
            {
                hasPigs = true;
                Vector3 target = actor.transform.position + Vector3.up * .55f;
                // Pigs below a steep drop should not pull the camera away from the host.
                if ((target - hips).sqrMagnitude <= 12f * 12f) targets.Add(target);
            }

        if(!hasPigs){enabled=false;return;}
        player.SetOwnerBodyRevealedForRagdoll(true);
        Bounds group=new Bounds(hips,Vector3.zero);
        foreach(var target in targets) group.Encapsulate(target);
        if (direction == Vector3.zero)
        {
            var lead = System.Array.Find(actors, actor => actor && actor.Group.Key == "PigParade" && actor.Index == 0);
            // View the leading charge from the side so its body does not hide the host.
            Vector3 side = lead ? Vector3.Cross(Vector3.up, lead.transform.forward).normalized : outward;
            direction = Vector3.Dot(side, outward) < 0f ? -side : side;
        }
        // Look down onto the charge when the host is standing on the heap.
        var heap = director ? director.PhysicsHay : null;
        float heapDepth = heap != null ? heap.HayDepth(hips) : 0f;
        float lift = Mathf.Lerp(.62f, 1.55f, Mathf.InverseLerp(0f, 3f, heapDepth));
        Vector3 back=(direction+Vector3.up*lift).normalized;
        float halfAngle=camera ? camera.fieldOfView*Mathf.Deg2Rad*.5f : .52f;
        float tangent=Mathf.Tan(halfAngle)*Mathf.Min(1f,camera ? camera.aspect : 1f);
        float radius=0f;
        foreach(var target in targets) radius=Mathf.Max(radius,Vector3.Distance(target,group.center));
        float distance=Mathf.Max(8f,(radius+1.4f)*Mathf.Sqrt(1f+1f/(tangent*tangent)));
        Vector3 destination = group.center + back * distance;
        Quaternion facing = Quaternion.LookRotation(-back, Vector3.up);
        if (pullbackStarted < 0f) pullbackStarted = Time.unscaledTime;
        float blend = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - pullbackStarted) / PullbackDuration);
        Vector3 eye = Vector3.Lerp(entryView.position, destination, blend);
        Quaternion rotation = Quaternion.Slerp(entryView.rotation, facing, blend);
        // Move the pivot so the camera itself follows the path, including its local offset.
        Transform view = camera.transform;
        Quaternion delta = rotation * Quaternion.Inverse(view.rotation);
        pivot.SetPositionAndRotation(eye + delta * (pivot.position - view.position), delta * pivot.rotation);
        sightVolume=group;
        sightVolume.Encapsulate(eye);
        sightVolume.Expand(2f);

        foreach(var renderer in scenery)
        {
            if(!renderer || !renderer.enabled) continue;
            Bounds bounds=renderer.bounds;
            bounds.Expand(1.6f);
            bool blocked=false;
            foreach(var target in targets)
            {
                Vector3 segment=target-eye;
                if(bounds.Contains(eye) || bounds.IntersectRay(new Ray(eye,segment.normalized),out float depth) && depth<segment.magnitude)
                { blocked=true;break; }
            }
            if(blocked && !renderer.forceRenderingOff)
            {
                renderer.forceRenderingOff=true;
                hidden.Add(renderer);
            }
        }
    }

    void OnDisable()
    {
        if(Active==this)Active=null;
        if(player && rag)player.SetOwnerBodyRevealedForRagdoll(rag.IsRagdolling);
        foreach(var renderer in hidden) if(renderer) renderer.forceRenderingOff=false;
        hidden.Clear();
        scenery.Clear();
        actors=null;
    }
}
