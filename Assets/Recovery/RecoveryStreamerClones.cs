using System.Collections;
using System.Collections.Generic;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

internal sealed class RecoveryStreamerClones : MonoBehaviour
{
    internal const string GiftName = "StreamerClones";
    internal const float Duration = 13f;
    internal const int SquadSize = 16;
    private const int DiversStart=5, TowerStart=9, RelayStart=12;
    private const float StrokeCycle = .30f;
    private const float ContactPhase = .56f;

    private sealed class Clone
    {
        internal Transform Body;
        internal Vector3 Start;
        internal Vector3 Station;
        internal Vector3 Inward;
        internal Vector3 Target;
        internal int Lane, Index;
        internal int ClearsUntilOddity;
        internal bool Settled;
        internal Vector3 LabelPosition;
        internal int LabelFrame=-1;
        internal MeshFilter PoseFilter, HeroPose;
        internal SkinnedMeshRenderer Skin;
        internal int PoseIndex = -1;
        internal Transform Torso, Head, Bundle;
        internal readonly Transform[] ArmNodes=new Transform[2], LegNodes=new Transform[2];
        internal Quaternion StationRotation;
        internal Vector3 RecallOrigin, Size;
        internal bool Turning, Merged;
        internal int Role => Index < DiversStart ? 0 : Index < TowerStart ? 1 : Index < RelayStart ? 2 : 3;
        internal float StartDelay;
        internal float RunTime;
        internal float StrideRate;
        internal float StridePhase;
        internal float SweepPeriod;
        internal float SweepOffset;
        internal float RouteBend;
        internal readonly Vector3[] LastContact = new Vector3[2];
        internal readonly int[] LastStroke = { -1, -1 };
        internal readonly TrailRenderer[] Trails = new TrailRenderer[2];
        internal int LastFootstep = -1;
        internal float NextSpray, NextDig;
        internal long Earned;
        internal RecoveryViewerGifts.Sender Sender;
    }

    private sealed class Squad
    {
        internal readonly List<Clone> Members = new List<Clone>(SquadSize);
        internal float Started;
    }

    private readonly List<Squad> squads = new List<Squad>();
    internal Transform WorkerRoot { get; private set; }
    private readonly Stack<Transform> pool = new Stack<Transform>();
    private readonly HashSet<int> occupied = new HashSet<int>();
    private HaystackDirector pile;
    private sealed class Arm { public Vector3 pivot, elbow, palm; }
    private readonly Arm[] arms = new Arm[2];
    private readonly Vector3[] legPivots = new Vector3[2];
    private readonly Vector3[] kneePivots = new Vector3[2];
    private const int AvatarCount = 8;
    private readonly Mesh[] rosterMeshes = new Mesh[AvatarCount];
    private readonly Material[][] rosterMaterials = new Material[AvatarCount][];
    internal bool RosterReady { get; private set; }
    internal bool PreparingRoster { get; private set; }
    private float rigScale;
    private Vector3 rigOrigin;
    private Mesh avatarMesh;

    private Material markerMaterial;
    private Material trailMaterial;
    private Camera viewer;
    private ParticleSystem footDust;
    private Material dustMaterial;
    private Texture2D dustTexture;
    internal int FootDustCount => footDust ? footDust.particleCount : 0;
    private ParticleSystem strawSpray;
    private Mesh strawBlade;
    internal int FlyingStrawCount => strawSpray ? strawSpray.particleCount : 0;
    internal int HandContacts { get; private set; }
    internal long TotalPaid { get; private set; }
    private Vector3 torsoPivot;
    private Vector3 headPivot;
    private Vector3 front;
    private Vector3 workCenter;
    private float workRadius;
    private Bounds workFrame;
    internal int ActiveCount => squads.Count * SquadSize;
    private int sequence;

    // Each slot is a work site. Tower members share a slot vertically, relay members extend outward.
    private static readonly int[] workSlots = {
        0,8,15,26,35,   // Perimeter workers
        3,12,22,32,     // Divers
        18,18,18,       // Shoulder tower
        29,29,29,29     // Relay
    };

    internal Transform Spawn(PhysicsPlayerController player, HaystackDirector director, RecoveryViewerGifts.Sender sender=null)
    {
        if (!director.IsServer || director.IsVictory || director.IsPileResetting || director.RescueActive ||
            !director.TryGetNearestHayPileServer(player.transform.position, out Vector3 center, out float radius))
            return null;

        var avatar = player.GetComponentInChildren<NativeMolePlayer>(true);
        useHero = avatar && avatar.WearingSamurai;
        if (useHero && !heroSource)
        {
            heroSource = avatar.SamuraiDouble(null);
            heroSource.name = "Shared samurai pose source";
            heroSource.Stop();
            heroSource.enabled = false;
            heroRenderer = heroSource.GetComponentInChildren<SkinnedMeshRenderer>();
            heroRenderer.enabled = false;
            for (int i=0;i<2;i++) { heroFrames[i]=new Mesh(); heroFrames[i].MarkDynamic(); }
        }
        if (pile != director || squads.Count == 0)
        {
            ClearSquads();
            pile = director;
            workCenter = center;
            workRadius = radius;
            front = Vector3.ProjectOnPlane(player.transform.position - center, Vector3.up).normalized;
            if (front.sqrMagnitude < .5f) front = Vector3.forward;
        }

        if (!RosterReady) return null;
        viewer = player.ViewCamera;
        center = workCenter;
        radius = workRadius;

        var squad = new Squad();
        var color = Color.HSVToRGB(Mathf.Repeat(sequence++ * .618034f, 1f), .72f, 1f);
        var variation = new System.Random(sequence);
        float Between(float min, float max) => Mathf.Lerp(min, max, (float)variation.NextDouble());
        int sectors = Mathf.Max(12, Mathf.FloorToInt(2 * Mathf.PI * radius / .8f));
        for (int lane = 0; squad.Members.Count < SquadSize && lane < sectors * 40; lane++)
        {
            if (occupied.Contains(lane)) continue;
            int index=squad.Members.Count;
            int workSite=workSlots[index];
            float angle=Mathf.Lerp(-68f,68f,workSite/35f);
            Vector3 direction=Quaternion.Euler(0,angle,0)*front;
            Vector3 edge=center+direction*radius;
            var heap=pile.PhysicsHay;
            for(int n=0;n<20 && heap!=null && heap.HayDepth(edge)<.55f;n++)edge-=direction*.32f;
            float inset=index<DiversStart ? .25f+(index%3)*.55f : index<TowerStart ? .85f : index<RelayStart ? .6f : .15f;
            Vector3 target=edge-direction*inset;
            if(heap!=null)target.y=heap.SurfaceHeight(target)-.08f;
            float stand=index<DiversStart?.26f:index<TowerStart?0f:index<RelayStart?.9f:.25f+((index-RelayStart)%4)*1.05f;
            Vector3 station=target+direction*stand;
            if(TerrainSandService.TryGetTerrainHeight(station,out float floor))station.y=floor;
            if(heap!=null)station.y=Mathf.Max(station.y,heap.SurfaceHeight(station));
            if(index>=TowerStart && index<RelayStart)station.y+=(index-TowerStart)%3*1.02f;
            var member = new Clone
            {
                Sender = sender,
                Body = Rent(color, (squad.Members.Count * 5 + sequence) % AvatarCount),
                Station = station,
                Target = target,
                Start = player.transform.position,
                Inward = -direction,
                Lane = lane, Index = index,
                StartDelay = .65f + ((index*7%SquadSize)/3)*.24f+((index*7%SquadSize)%3)*.03f,
                RunTime = Between(1.28f, 1.88f),
                StrideRate = Between(20f, 29f),
                StridePhase = Between(0f, 2f * Mathf.PI),
                SweepPeriod = StrokeCycle * Between(.82f, 1.27f),
                SweepOffset = Between(0f, 1f),
                RouteBend = Between(-.65f, .65f)
            };
            var workerSkin=member.Body.GetChild(0).GetComponent<SkinnedMeshRenderer>();
            member.Skin=workerSkin;
            if (useHero && heroSource)
            {
                var node = new GameObject("Samurai clone");
                node.transform.SetParent(member.Body,false);
                node.transform.localRotation = Quaternion.Inverse(heroSource.transform.rotation)*heroRenderer.transform.rotation;
                node.transform.localPosition = heroSource.transform.InverseTransformPoint(heroRenderer.transform.position);
                member.HeroPose = node.AddComponent<MeshFilter>();
                node.AddComponent<MeshRenderer>().sharedMaterial = heroRenderer.sharedMaterial;
                workerSkin.forceRenderingOff = true;
            }
            var cached=member.Body.Find("Shared work pose");
            if(!cached){
                cached=new GameObject("Shared work pose").transform;
                cached.SetParent(member.Body,false);
                cached.gameObject.AddComponent<MeshFilter>();
                var render=cached.gameObject.AddComponent<MeshRenderer>();
                render.sharedMaterial=workerMaterial;
                render.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                cached.gameObject.SetActive(false);
            }
            member.PoseFilter=cached.GetComponent<MeshFilter>();
            cached.GetComponent<MeshRenderer>().forceRenderingOff = member.HeroPose != null;
            // Rent sets a per-slot outfit tint. The worker atlas already contains every outfit color.
            for(int slot=0;slot<workerSkin.sharedMaterials.Length;slot++) workerSkin.SetPropertyBlock(null,slot);
            workerSkin.SetPropertyBlock(null);
            workerSkin.sharedMesh=workerMesh;workerSkin.sharedMaterials=workerMaterials;
            float girth = Between(.94f, 1.06f);
            member.Size = member.Body.localScale = Vector3.one * girth;
            member.Body.GetChild(3).gameObject.SetActive(false);
            member.Body.position = member.Start;
            member.Body.gameObject.SetActive(false);
            for (int hand = 0; hand < arms.Length; hand++)
                member.Trails[hand] = member.Body.GetChild(1 + hand).GetComponentInChildren<TrailRenderer>();
            member.Torso=member.Body.GetChild(0);
            member.Head=member.Torso.GetChild(0);
            member.Bundle=member.Body.GetChild(3);
            for(int hand=0;hand<2;hand++){
                member.ArmNodes[hand]=member.Body.GetChild(1+hand);
                member.LegNodes[hand]=member.Body.GetChild(4+hand);
            }
            member.StationRotation=Quaternion.LookRotation(member.Inward)*Quaternion.Euler(3f,0,0);
            occupied.Add(lane);
            squad.Members.Add(member);
        }

        if (squad.Members.Count != SquadSize)
        {
            Return(squad);
            return null;
        }

        workFrame = new Bounds(squad.Members[RelayStart].Station,Vector3.one);
        foreach (var worker in squad.Members)
            workFrame.Encapsulate(worker.Station + Vector3.up*.65f);
        squad.Started = Time.realtimeSinceStartup;
        if(sender!=null)sender.CloneSquad=this;
        if(sender!=null)sender.Models=squad.Members.ConvertAll(member=>member.Body);
        squads.Add(squad);
        enabled = true;
        Debug.Log($"[StreamerClones] Spawned {SquadSize}, active={squads.Count * SquadSize}");
        return squad.Members[0].Body;
    }

    static bool FindAvatar(PhysicsPlayerController player, out SkinnedMeshRenderer body, out Transform hips, out Transform head, out Transform[] shoulders, out Transform[] elbows, out Transform[] hands, out Transform[] thighs, out Transform[] knees)
    {
        body=null; hips=head=null; shoulders=elbows=hands=thighs=knees=null;
            var animator = System.Array.Find(player.GetComponentsInChildren<Animator>(true), value => value.isHuman);
            if (!animator) return false;
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            shoulders = new[] { animator.GetBoneTransform(HumanBodyBones.LeftUpperArm),
                animator.GetBoneTransform(HumanBodyBones.RightUpperArm) };
            knees = new[] { animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg),
                animator.GetBoneTransform(HumanBodyBones.RightLowerLeg) };
            elbows = new[] { animator.GetBoneTransform(HumanBodyBones.LeftLowerArm),
                animator.GetBoneTransform(HumanBodyBones.RightLowerArm) };
            hands = new[] { animator.GetBoneTransform(HumanBodyBones.LeftHand),
                animator.GetBoneTransform(HumanBodyBones.RightHand) };
            thighs = new[] { animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg),
                animator.GetBoneTransform(HumanBodyBones.RightUpperLeg) };
            if (!hips || !head || !shoulders[0] || !shoulders[1] || !hands[0] || !hands[1]) return false;

            // A full avatar is bound to the head and hips. First-person boots are not.
            
            foreach (var skin in player.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!skin.sharedMesh || skin.transform.IsChildOf(player.ViewCamera.transform)) continue;
                var skinBones = skin.bones;
                if (System.Array.IndexOf(skinBones, hips) < 0 || System.Array.IndexOf(skinBones, head) < 0) continue;
                if (!body || GrabbyStreamerSkin.BodyPriority(skin.sharedMesh) > GrabbyStreamerSkin.BodyPriority(body.sharedMesh)) body = skin;
            }
            return body != null;
    }

    internal Transform TakeCinematicActor(int slot, Transform stage)
    {
        if(!RosterReady || slot<1 || slot>AvatarCount)return null;
        var actor=Rent(Color.white,slot-1);
        actor.SetParent(stage,false);
        actor.GetChild(3).gameObject.SetActive(false);
        return actor;
    }

    // A dedicated instance owns this single actor and its mesh for the duration of the shot.
    internal Transform BuildLassoActor(PhysicsPlayerController player)
    {
        enabled=false;
        if(!FindAvatar(player,out var body,out var hips,out var head,out var shoulders,
            out var elbows,out var hands,out var thighs,out var knees)) return null;
        if(!CaptureAvatar(body,hips,head,shoulders,elbows,hands,thighs,knees)) return null;
        rosterMeshes[0]=avatarMesh;
        rosterMaterials[0]=body.sharedMaterials;
        var actor=Rent(Color.white,0);
        rosterMaterials[0]=null; // Player materials remain owned by the original renderer.
        actor.GetChild(3).gameObject.SetActive(false);
        return actor;
    }
    internal IEnumerator PrepareRoster(PhysicsPlayerController player)
    {
        PreparingRoster = true;
        float started = Time.realtimeSinceStartup;
        try
        {
            if (!FindAvatar(player, out var body, out var hips, out var head, out var shoulders, out var elbows, out var hands, out var thighs, out var knees)) yield break;
            var staging = new GameObject("Clone roster mesh staging");
            staging.SetActive(false);
            var preview = staging.AddComponent<SkinnedMeshRenderer>();
            try
            {
                for (int variant = 0; variant < AvatarCount; variant++)
                {
                    yield return null;
                    if (!player || !body) yield break;
                    preview.sharedMesh = body.sharedMesh;
                    preview.bones = body.bones;
                    if (!RecoveryStreamerAvatar.BindVariant(preview, player, variant)) yield break;
                    Mesh generated = preview.sharedMesh;
                    rosterMaterials[variant] = preview.sharedMaterials;
                    bool captured = CaptureAvatar(preview, hips, head, shoulders, elbows, hands, thighs, knees);
                    Destroy(generated);
                    if (!captured) yield break;
                    rosterMeshes[variant] = avatarMesh;
                }
                BuildWorkerMesh();
                yield return BakeWorkPoses();
                var prewarmed = new List<Transform>(SquadSize);
                for (int i = 0; i < SquadSize; i++)
                {
                    if (i % 5 == 0) yield return null;
                    var clone = Rent(Color.white, i % AvatarCount);
                    clone.gameObject.SetActive(false);
                    prewarmed.Add(clone);
                }
                foreach (var clone in prewarmed) pool.Push(clone);
                RosterReady = true;
                Debug.Log($"[StreamerClones] Roster prepared in {Time.realtimeSinceStartup - started:F2}s across frames");
            }
            finally
            {
                Destroy(staging);
                if (!rosterMeshes[AvatarCount - 1]) ReleaseRoster();
            }
        }
        finally
        {
            PreparingRoster = false;
        }
    }

    // Distant stationed workers share poses sampled from the same articulated mole.
    // Heroes, relay hand-offs, running, and recall continue using their rig.
    private const int PoseSteps = 24;
    private readonly Mesh[,] workPoses = new Mesh[3,PoseSteps];
    private IEnumerator BakeWorkPoses()
    {
        var root=Rent(Color.white,0);
        var skin=root.GetChild(0).GetComponent<SkinnedMeshRenderer>();
        skin.sharedMesh=workerMesh;
        skin.forceRenderingOff=true;
        var sample=new Clone { Body=root, Torso=root.GetChild(0), Inward=Vector3.forward,
            StationRotation=Quaternion.identity, SweepPeriod=1f, Target=new Vector3(0,.58f,.68f) };
        sample.Head=sample.Torso.GetChild(0);
        for(int h=0;h<2;h++){sample.LegNodes[h]=root.GetChild(4+h);sample.ArmNodes[h]=root.GetChild(1+h);}
        var temp=new Mesh();
        var parts=new CombineInstance[1];
        try
        {
            for(int kind=0;kind<3;kind++)
            {
                sample.Index=kind==0?0:kind==1?DiversStart:TowerStart;
                sample.Settled=false;
                for(int step=0;step<PoseSteps;step++)
                {
                    if(step%4==0)yield return null;
                    SetWorkPose(sample,step/(float)PoseSteps,0,true);
                    skin.BakeMesh(temp);
                    parts[0].mesh=temp;
                    parts[0].transform=sample.Torso.localToWorldMatrix;
                    var pose=new Mesh{name="Mole work pose"};
                    pose.CombineMeshes(parts,true,true);
                    workPoses[kind,step]=pose;
                }
            }
        }
        finally { Destroy(temp);Destroy(root.gameObject); }
    }

    private void DrawSharedPose(Clone m,float workAge)
    {
        int kind=m.Role==1?1:m.Role==2 && (m.Index-TowerStart)%3!=2?2:0;
        int step=Mathf.FloorToInt(Mathf.Repeat(workAge/m.SweepPeriod+m.SweepOffset,1)*PoseSteps);
        if(m.PoseIndex<0){
            m.Body.SetPositionAndRotation(m.Station,m.StationRotation);
            m.Skin.enabled=false;m.PoseFilter.gameObject.SetActive(true);
            foreach(var trail in m.Trails)trail.emitting=false;
        }
        if(m.PoseIndex!=step){m.PoseIndex=step;m.PoseFilter.sharedMesh=workPoses[kind,step];}
        if(kind==2)return;
        if(workAge>=m.NextDig){
            Vector3 contact=m.Target;
            if(pile.PhysicsHay is {} heap)contact.y=heap.SurfaceHeight(contact)-.10f;
            Dig(m,workAge,contact);
        }
        if(workAge>=m.NextSpray){
            m.NextSpray=workAge+.38f;
            EmitFlyingStraw(m.Station+Vector3.up*.9f,m.Inward,m.Body.right);
        }
    }
    private static void RestoreRig(Clone m)
    {
        if(m.PoseIndex<0)return;
        m.PoseFilter.gameObject.SetActive(false);m.Skin.enabled=true;m.PoseIndex=-1;
    }

    private Mesh workerMesh;
    private Material workerMaterial;
    private Material[] workerMaterials;
    private Texture2D workerPalette;
    private void BuildWorkerMesh()
    {
        var source=rosterMeshes[0];
        var materials=rosterMaterials[0];
        var positions=source.vertices;
        var normals=source.normals;
        var weights=source.boneWeights;
        var vertices=new List<Vector3>();
        var directions=new List<Vector3>();
        var influences=new List<BoneWeight>();
        var coordinates=new List<Vector2>();
        var triangles=new List<int>();
        workerPalette=new Texture2D(materials.Length,1,TextureFormat.RGBA32,false);
        workerPalette.filterMode=FilterMode.Point;
        workerPalette.wrapMode=TextureWrapMode.Clamp;
        for(int part=0;part<materials.Length;part++)
        {
            workerPalette.SetPixel(part,0,materials[part].color);
            var indices=new Dictionary<int,int>();
            foreach(int v in source.GetTriangles(part))
            {
                if(!indices.TryGetValue(v,out int idx))
                {
                    idx=vertices.Count;indices.Add(v,idx);
                    vertices.Add(positions[v]);directions.Add(normals[v]);influences.Add(weights[v]);
                    coordinates.Add(new Vector2((part+.5f)/materials.Length,.5f));
                }
                triangles.Add(idx);
            }
        }
        workerPalette.Apply(false,true);
        workerMesh=new Mesh{name="Pooled Clones mole"};
        workerMesh.SetVertices(vertices);workerMesh.SetNormals(directions);workerMesh.SetUVs(0,coordinates);
        workerMesh.boneWeights=influences.ToArray();workerMesh.bindposes=source.bindposes;
        workerMesh.SetTriangles(triangles,0);
        workerMaterial=new Material(materials[0]){color=Color.white,mainTexture=workerPalette};
        workerMaterials=new[]{workerMaterial};
    }

    private bool CaptureAvatar(SkinnedMeshRenderer body, Transform hips, Transform head,
        Transform[] shoulders, Transform[] elbows, Transform[] hands, Transform[] thighs, Transform[] knees)
    {
        var mesh = body.sharedMesh;
        var bones = body.bones;
        var bind = mesh.bindposes;
        Vector3 BonePoint(Transform bone) => bind[System.Array.IndexOf(bones, bone)].inverse.MultiplyPoint3x4(Vector3.zero);
        foreach (var bone in new[] { shoulders[0], shoulders[1], hands[0], hands[1], elbows[0], elbows[1], knees[0], knees[1], thighs[0], thighs[1] })
            if (!bone || System.Array.IndexOf(bones, bone) < 0) return false;
        Vector3 up = (BonePoint(head) - BonePoint(hips)).normalized;
        Vector3 right = BonePoint(shoulders[1]) - BonePoint(shoulders[0]);
        Vector3 forward = Vector3.Cross(right, up).normalized;
        int face = System.Array.FindIndex(bones, bone => bone && bone.name == "headfront");
        if (face >= 0 && Vector3.Dot(forward, BonePoint(bones[face]) - BonePoint(head)) < 0f)
            forward = -forward;
        Quaternion orient = Quaternion.Inverse(Quaternion.LookRotation(forward, up));
        var vertices = mesh.vertices;
        var normals = mesh.normals;
        var weights = mesh.boneWeights;
        if (weights.Length != vertices.Length) return false;
        var headPart = new bool[bones.Length];
        for (int bone = 0; bone < bones.Length; bone++)
            headPart[bone] = bones[bone] && bones[bone].IsChildOf(head);
        var bounds = new Bounds(orient * vertices[0], Vector3.zero);
        for (int i = 0; i < vertices.Length; i++) bounds.Encapsulate(orient * vertices[i]);
        if (rigScale <= 0f)
        {
            rigScale = 1.35f / Mathf.Max(.01f, bounds.size.y);
            rigOrigin = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        }
        Vector3 Normalize(Vector3 point) => (orient * point - rigOrigin) * rigScale;
        torsoPivot = Normalize(BonePoint(hips));
        headPivot = Normalize(BonePoint(head));
        for (int i = 0; i < vertices.Length; i++) vertices[i] = Normalize(vertices[i]);
        for (int i = 0; i < normals.Length; i++) normals[i] = orient * normals[i];
        for (int i = 0; i < arms.Length; i++)
        {
            arms[i] = new Arm { pivot = Normalize(BonePoint(shoulders[i])), elbow = Normalize(BonePoint(elbows[i])), palm = Normalize(BonePoint(hands[i])) };
            legPivots[i] = Normalize(BonePoint(thighs[i]));
            kneePivots[i] = Normalize(BonePoint(knees[i]));
        }

        var boneParts = new int[bones.Length];
        for (int i = 0; i < bones.Length; i++)
            for (int arm = 0; arm < arms.Length; arm++)
            {
                if (bones[i] && bones[i].IsChildOf(shoulders[arm])) boneParts[i] = arm + 1;
                if (bones[i] && bones[i].IsChildOf(elbows[arm])) boneParts[i] = arm + 5;
                if (bones[i] && bones[i].IsChildOf(thighs[arm])) boneParts[i] = arm + 3;
                if (bones[i] && bones[i].IsChildOf(knees[arm])) boneParts[i] = arm + 8;
            }
        for (int bone = 0; bone < boneParts.Length; bone++)
            if (headPart[bone]) boneParts[bone] = 7;

        avatarMesh = Instantiate(mesh);
        avatarMesh.name = mesh.name + " clone";
        avatarMesh.vertices = vertices;
        avatarMesh.normals = normals;
        if (mesh.tangents.Length == vertices.Length) avatarMesh.RecalculateTangents();
        var merged = new float[10];
        var partOrder = new int[10];
        System.Comparison<int> byWeight = (left, rightPart) => merged[rightPart].CompareTo(merged[left]);
        for (int i = 0; i < weights.Length; i++)
        {
            System.Array.Clear(merged, 0, merged.Length);
            var weight = weights[i];
            merged[boneParts[weight.boneIndex0]] += weight.weight0;
            merged[boneParts[weight.boneIndex1]] += weight.weight1;
            merged[boneParts[weight.boneIndex2]] += weight.weight2;
            merged[boneParts[weight.boneIndex3]] += weight.weight3;
            for (int part = 0; part < partOrder.Length; part++) partOrder[part] = part;
            System.Array.Sort(partOrder, byWeight);
            weights[i] = new BoneWeight
            {
                boneIndex0 = partOrder[0], weight0 = merged[partOrder[0]],
                boneIndex1 = partOrder[1], weight1 = merged[partOrder[1]],
                boneIndex2 = partOrder[2], weight2 = merged[partOrder[2]],
                boneIndex3 = partOrder[3], weight3 = merged[partOrder[3]]
            };
        }
        avatarMesh.boneWeights = weights;
        avatarMesh.bindposes = new[] { Matrix4x4.identity,
            Matrix4x4.TRS(arms[0].pivot, Quaternion.LookRotation(arms[0].elbow - arms[0].pivot), Vector3.one).inverse,
            Matrix4x4.TRS(arms[1].pivot, Quaternion.LookRotation(arms[1].elbow - arms[1].pivot), Vector3.one).inverse,
            Matrix4x4.Translate(-legPivots[0]), Matrix4x4.Translate(-legPivots[1]),
            Matrix4x4.TRS(arms[0].elbow, Quaternion.LookRotation(arms[0].palm - arms[0].elbow), Vector3.one).inverse,
            Matrix4x4.TRS(arms[1].elbow, Quaternion.LookRotation(arms[1].palm - arms[1].elbow), Vector3.one).inverse, Matrix4x4.Translate(-headPivot),
            Matrix4x4.Translate(-kneePivots[0]), Matrix4x4.Translate(-kneePivots[1]) };
        Debug.Log($"[StreamerClones] Player avatar: {mesh.name}, vertices={mesh.vertexCount}");
        return true;
    }

    private Transform Rent(Color color, int variant)
    {
        Transform root;
        if (pool.Count > 0)
        {
            root = pool.Pop();
        }
        else
        {
            root = new GameObject("Streamer clone").transform;
            if (!WorkerRoot)
            {
                var container=new GameObject("Pooled mole workers");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(container,gameObject.scene);
                WorkerRoot=container.transform;
            }
            root.SetParent(WorkerRoot, false);
            var visual = new GameObject("Player avatar");
            visual.transform.SetParent(root, false);
            var bones = new Transform[10];
            bones[0] = visual.transform;
            for (int arm = 0; arm < arms.Length; arm++)
            {
                var joint = new GameObject("Working arm").transform;
                joint.SetParent(root, false);
                joint.localPosition = arms[arm].pivot;
                joint.localRotation = GuardPose(arm);
                bones[arm + 1] = joint;
                var elbow = new GameObject("Working forearm").transform;
                elbow.SetParent(joint, false);
                elbow.localPosition = Vector3.forward * (arms[arm].elbow - arms[arm].pivot).magnitude;
                bones[5 + arm] = elbow;
                var palm = new GameObject("Palm afterimage");
                palm.transform.SetParent(elbow, false);
                palm.transform.localPosition = Vector3.forward * (arms[arm].palm - arms[arm].elbow).magnitude;
                var trail = palm.AddComponent<TrailRenderer>();
                if (!trailMaterial) trailMaterial = new Material(Shader.Find("Sprites/Default"));
                trail.sharedMaterial = trailMaterial;
                trail.time = .105f;
                trail.minVertexDistance = .012f;
                trail.startWidth = .09f;
                trail.endWidth = .008f;
                trail.startColor = new Color(1f, .91f, .68f, .63f);
                trail.endColor = new Color(1f, .70f, .29f, 0f);
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                trail.emitting = false;
            }
            var renderer = visual.AddComponent<SkinnedMeshRenderer>();


            renderer.rootBone = visual.transform;
            renderer.localBounds = new Bounds(Vector3.up * .65f, new Vector3(2.3f, 2.2f, 2.3f));
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.name = "Squad color";
            if (!markerMaterial)
                markerMaterial = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default"));
            marker.GetComponent<Renderer>().sharedMaterial = markerMaterial;
            marker.GetComponent<Collider>().enabled = false;
            Destroy(marker.GetComponent<Collider>());
            marker.transform.SetParent(root, false);
            marker.transform.localPosition = Vector3.up * 1.44f;
            marker.transform.localScale = Vector3.one * .12f;
            for (int leg = 0; leg < legPivots.Length; leg++)
            {
                var joint = new GameObject("Running leg").transform;
                joint.SetParent(root, false);
                joint.localPosition = legPivots[leg];
                bones[3 + leg] = joint;
                var knee = new GameObject("Running shin").transform;
                knee.SetParent(joint, false);
                knee.localPosition = kneePivots[leg] - legPivots[leg];
                bones[8 + leg] = knee;
            }
            var head = new GameObject("Clone head").transform;
            head.SetParent(visual.transform, false);
            head.localPosition = headPivot;
            bones[7] = head;
            renderer.bones = bones;
            renderer.quality = SkinQuality.Bone4;
        }

        var skin = root.GetChild(0).GetComponent<SkinnedMeshRenderer>();
        skin.sharedMesh = rosterMeshes[variant];
        skin.sharedMaterials = rosterMaterials[variant];
        RecoveryCharacterArt.ApplyBodyPalette(skin);
        var tint = new MaterialPropertyBlock();
        tint.SetColor("_BaseColor", color);
        tint.SetColor("_Color", color);
        root.GetChild(3).GetComponent<Renderer>().SetPropertyBlock(tint);
        for (int hand = 0; hand < arms.Length; hand++) root.GetChild(1 + hand).localRotation = GuardPose(hand);
        for (int leg = 0; leg < legPivots.Length; leg++) root.GetChild(4 + leg).localRotation = Quaternion.identity;
        root.gameObject.SetActive(true);
        return root;
    }

    // Share two sampled poses across the squad instead of running a rig per clone.
    bool useHero;
    Animation heroSource;
    SkinnedMeshRenderer heroRenderer;
    readonly Mesh[] heroFrames = new Mesh[2];
    void LateUpdate()
    {
        if (!heroSource || squads.Count == 0) return;
        for (int i=0;i<2;i++)
        {
            var clip=heroSource[i==0?"Run":"Cut"].clip;
            clip.SampleAnimation(heroSource.gameObject,Mathf.Repeat(Time.time*(i==0?2f:1.6f),clip.length));
            heroRenderer.BakeMesh(heroFrames[i]);
            heroFrames[i].RecalculateBounds();
        }
        foreach (var squad in squads)
            foreach (var member in squad.Members)
                if (member.HeroPose) member.HeroPose.sharedMesh=heroFrames[member.PoseIndex<0?0:1];
    }

    private void Update()
    {
        if (!pile || pile != HaystackDirector.ActiveLocalDirector || pile.IsPileResetting || pile.IsVictory || pile.RescueActive)
        {
            ClearSquads();
            return;
        }

        for (int i = squads.Count - 1; i >= 0; i--)
        {
            var squad = squads[i];
            float age = Time.realtimeSinceStartup - squad.Started;
            if (age < 0) continue;
            if (age >= Duration)
            {
                Return(squad);
                squads.RemoveAt(i);
                Debug.Log($"[StreamerClones] Squad expired, active={squads.Count * SquadSize}");
                continue;
            }

            foreach (var member in squad.Members)
            {
                if (age >= 9.8f)
                {
                    Recall(member, age - 9.8f);
                    continue;
                }
                float movingAge = age - member.StartDelay;
                if (movingAge < 0f) continue;
                if (!member.Body.gameObject.activeSelf)
                {
                    float angle = member.Index * 2.4f;
                    member.Start = transform.position + new Vector3(Mathf.Cos(angle), .22f, Mathf.Sin(angle)) * 1.15f;
                    Puff(member.Start);
                    RecoveryGiftSound.Play("clone-pop",member.Start,null,.46f);
                    member.Body.position = member.Start;
                    member.Body.gameObject.SetActive(true);
                }
                if (movingAge >= member.RunTime+.18f)
                {
                    if(member.Role!=3 && member.Index%4!=0) DrawSharedPose(member,movingAge-member.RunTime);
                    else SetWorkPose(member,movingAge-member.RunTime,age,false);
                    continue;
                }
                float run = Mathf.Clamp01(movingAge / member.RunTime);
                float travel = Mathf.SmoothStep(0f, 1f, run);
                Vector3 route = Vector3.ProjectOnPlane(member.Station - member.Start, Vector3.up);
                Vector3 forward = route.sqrMagnitude > .001f ? route.normalized : member.Inward;
                Vector3 sideways = Vector3.Cross(Vector3.up, forward);
                float bend = Mathf.Sin(travel * Mathf.PI) * member.RouteBend;
                Vector3 position = Vector3.Lerp(member.Start, member.Station, travel) + sideways * bend;
                if (run < 1f && TerrainSandService.TryGetTerrainHeight(position, out float ground))
                    position.y = Mathf.Max(position.y, ground + .04f,
                        (pile.PhysicsHay?.SurfaceHeight(position) ?? ground) + .04f);
                float gait = movingAge * member.StrideRate + member.StridePhase;
                int footstep = Mathf.FloorToInt(gait / Mathf.PI);
                if (run > .08f && run < .94f && member.LastFootstep != footstep)
                {
                    member.LastFootstep = footstep;
                    EmitFootDust(position, forward, sideways * ((footstep & 1) == 0 ? -.13f : .13f));
                }
                float stepBlend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(run * 7f)) *
                    Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - run) * 5f));
                float stride = Mathf.Sin(gait) * stepBlend;
                member.Body.position = position + Vector3.up * (Mathf.Abs(stride) * .07f + Mathf.Sin(Mathf.PI * Mathf.Clamp01(movingAge / .34f)) * .52f);
                float settle = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.83f, 1f, run));
                Vector3 tangent = route + sideways * (Mathf.PI * member.RouteBend * Mathf.Cos(travel * Mathf.PI));
                Quaternion running = Quaternion.LookRotation(tangent.sqrMagnitude > .001f ? tangent : forward);
                member.Body.rotation = Quaternion.Slerp(running, Quaternion.LookRotation(member.Inward), settle) *
                    Quaternion.Euler(Mathf.Lerp(10f, 3f, settle), 0f, stride * 4f);
                float workAge = movingAge - member.RunTime;
                float workBlend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(workAge / .18f));
                float workAngle = (workAge / member.SweepPeriod + member.SweepOffset - ContactPhase) * 2f * Mathf.PI;
                float shoulderDrive = Mathf.Cos(workAngle);
                float bendAtContact = shoulderDrive * shoulderDrive;
                Quaternion torso = Quaternion.Euler(
                    workBlend * (11f + 14f * bendAtContact),
                    workBlend * shoulderDrive * 10f - stride * 11f,
                    workBlend * shoulderDrive * 4f);
                if (workBlend > 0f && member.Role == 1)
                {
                    member.Body.position += Vector3.up * (.65f + .13f * shoulderDrive) * workBlend;
                    member.Body.rotation *= Quaternion.Euler((110f + 10f * shoulderDrive) * workBlend,0,0);
                }
                Transform upper = member.Body.GetChild(0);
                upper.localRotation = torso;
                upper.localPosition = torsoPivot - torso * torsoPivot;
                upper.GetChild(0).localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(torso), .50f);
                for (int hand = 0; hand < arms.Length; hand++)
                {
                    member.Body.GetChild(1 + hand).localPosition = upper.localPosition + torso * arms[hand].pivot;
                    float swing = hand == 0 ? stride : -stride;
                    Transform thigh = member.Body.GetChild(4 + hand);
                    float legPhase = gait + hand * Mathf.PI;
                    float kneeLift = Mathf.Max(0f, Mathf.Sin(legPhase + .7f)) * stepBlend;
                    thigh.localRotation = Quaternion.Euler(-32f * swing - 12f * kneeLift, 0f, 0f);
                    thigh.GetChild(0).localRotation = Quaternion.Euler(62f * kneeLift, 0f, 0f);
                    if (run < 1f)
                        member.Body.GetChild(1 + hand).GetChild(0).localRotation = Quaternion.Euler(-55f, 0f, 0f);
                    if (run >= 1f && member.Role == 1)
                        thigh.localRotation = Quaternion.Euler(38f * Mathf.Sin(workAngle + hand * Mathf.PI),0,0);
                    if (run < 1f)
                        member.Body.GetChild(1 + hand).localRotation =
                            Quaternion.AngleAxis(-38f * swing, Vector3.right) * GuardPose(hand);
                    else if (member.Role == 2 && (member.Index - TowerStart) % 3 != 2)
                        member.Body.GetChild(1+hand).localRotation = Quaternion.LookRotation(new Vector3(hand==0 ? -.3f : .3f,1,.15f));
                    else if (member.Role == 3 && (member.Index - RelayStart) % 4 != 0)
                        PassBundle(member,hand,age);
                    else
                        Sweep(member, hand, workAge);
                    if (run >= 1f && hand == 0 && member.Role == 3) ShowBundle(member,age);
                }
            }
        }

        if (squads.Count == 0) enabled = false;
    }

    private void SetWorkPose(Clone m,float workAge,float age,bool baking)
    {
        float angle=(workAge/m.SweepPeriod+m.SweepOffset-ContactPhase)*2f*Mathf.PI;
        float drive=Mathf.Cos(angle);
        if(!m.Settled)
        {
            m.Settled=true;
            m.Body.SetPositionAndRotation(m.Station,m.StationRotation);
            foreach(var leg in m.LegNodes){
                leg.localRotation=Quaternion.identity;
                leg.GetChild(0).localRotation=Quaternion.identity;
            }
        }
        if(m.Role==1){
            m.Body.SetPositionAndRotation(m.Station+Vector3.up*(.65f+.13f*drive),
                m.StationRotation*Quaternion.Euler(110f+10f*drive,0,0));
            float kick=38f*Mathf.Sin(angle);
            m.LegNodes[0].localRotation=Quaternion.Euler(kick,0,0);
            m.LegNodes[1].localRotation=Quaternion.Euler(-kick,0,0);
        }
        Quaternion torso=Quaternion.Euler(11f+14f*drive*drive,drive*10f,drive*4f);
        Vector3 torsoPosition=torsoPivot-torso*torsoPivot;
        m.Torso.SetLocalPositionAndRotation(torsoPosition,torso);
        m.Head.localRotation=Quaternion.Slerp(Quaternion.identity,Quaternion.Inverse(torso),.5f);
        for(int hand=0;hand<2;hand++){
            m.ArmNodes[hand].localPosition=torsoPosition+torso*arms[hand].pivot;
            if(m.Role==2 && (m.Index-TowerStart)%3!=2)
                m.ArmNodes[hand].localRotation=Quaternion.LookRotation(new Vector3(hand==0?-.3f:.3f,1f,.15f));
            else if(m.Role==3 && (m.Index-RelayStart)%4!=0) PassBundle(m,hand,age);
            else Sweep(m,hand,workAge,baking);
        }
        if(m.Role==3)ShowBundle(m,age);
    }

    internal float ShowAge => squads.Count == 0 ? -1f : Time.realtimeSinceStartup - squads[0].Started;
    private void Puff(Vector3 point)
    {
        EmitFootDust(point, front, Vector3.zero);
        for (int i=0;i<7;i++)
        {
            Vector3 radial = Quaternion.Euler(0,i*51f,0)*Vector3.forward;
            footDust.Emit(new ParticleSystem.EmitParams { position=point+Vector3.up*.65f+radial*.3f,
                velocity=radial*1.8f+Vector3.up*.7f,startSize=1.15f,startLifetime=.38f,startColor=Color.white },1);
        }
    }
    private void Recall(Clone member,float age)
    {
        if(member.Merged)return;
        if(!member.Turning)
        {
            RestoreRig(member);
            member.Turning=true;
            member.RecallOrigin=member.Body.position;
            foreach(var trail in member.Trails)trail.emitting=false;
            member.Body.GetChild(3).gameObject.SetActive(false);
        }
        Vector3 home=transform.position+Vector3.up*.65f;
        Vector3 facing=Vector3.ProjectOnPlane(home-member.RecallOrigin,Vector3.up);
        if(facing.sqrMagnitude>.001f)member.Body.rotation=Quaternion.LookRotation(facing);
        float t=Mathf.Clamp01((age-.42f-member.Index*.59f/(SquadSize-1))/1.45f);
        float travel=Mathf.SmoothStep(0,1,t);
        member.Body.position=Vector3.Lerp(member.RecallOrigin,home,travel)+Vector3.up*Mathf.Sin(t*Mathf.PI)*(.8f+Mathf.Abs(Mathf.Sin(t*28))*.22f);
        member.Body.localScale=member.Size*(1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.67f,1,t)));
        for(int h=0;h<2;h++) member.Body.GetChild(4+h).localRotation=Quaternion.Euler(Mathf.Sin(t*28+h*Mathf.PI)*35,0,0);
        if(t>=1){ member.Merged=true; member.Body.gameObject.SetActive(false); if(member.Index%5==0)Puff(home); if(member.Index==SquadSize-1)RecoveryGiftSound.Play("clone-pop",home,null,.85f); }
    }
    private void PassBundle(Clone m,int hand,float age)
    {
        float phase=Mathf.Repeat(age*1.65f-(m.Index-RelayStart)%4*.25f,1);
        m.Body.GetChild(1+hand).localRotation=Quaternion.LookRotation(new Vector3(hand==0?-.22f:.22f,.4f+Mathf.Sin(phase*Mathf.PI)*.5f,Mathf.Cos(phase*2*Mathf.PI)));
        if(hand==0 && (m.Index-RelayStart)%4==3 && age>=m.NextSpray){m.NextSpray=age+.61f;EmitFlyingStraw(m.Body.position+Vector3.up,m.Inward,m.Body.right);}
    }
    private void ShowBundle(Clone m,float age)
    {
        int station=(m.Index-RelayStart)%4;
        float beat=Mathf.Repeat(age*1.65f,1)*4;
        Transform bundle=m.Body.GetChild(3);
        bundle.gameObject.SetActive((int)beat==station);
        bundle.localScale=new Vector3(.22f,.22f,.58f);
        float t=beat-station;
        bundle.position=m.Body.position+Vector3.up*(.86f+.23f*Mathf.Sin(t*Mathf.PI))-m.Inward*t*1.05f;
        bundle.GetComponent<Renderer>().SetPropertyBlock(strawTint);
    }
    private MaterialPropertyBlock strawTint;
    private Vector3 cameraPosition;
    private Quaternion cameraRotation;
    private bool framed;
    void OnEnable()
    {
        if(strawTint==null){strawTint=new MaterialPropertyBlock();strawTint.SetColor("_BaseColor",new Color(1,.72f,.25f));strawTint.SetColor("_Color",new Color(1,.72f,.25f));}
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering+=Frame;
        UnityEngine.Rendering.RenderPipelineManager.endCameraRendering+=Unframe;
    }
    void OnDisable()
    {
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering-=Frame;
        UnityEngine.Rendering.RenderPipelineManager.endCameraRendering-=Unframe;
        Unframe(default,viewer);
    }
    private Matrix4x4 shotProjection;
    private float shotAge;
    internal bool CloneScreenPoint(int index,RecoveryViewerGifts.Sender sender,out Vector2 uv,out float rowOffset)
    {
        uv=default;rowOffset=0;
        if(squads.Count==0 || index>=squads[0].Members.Count)return false;
        var m=squads[0].Members[index];
        if(m.Sender!=sender || m.Merged || !m.Body.gameObject.activeSelf)return false;
        float age=shotAge;
        float settled=Mathf.SmoothStep(0f,1f,(age-m.StartDelay-m.RunTime)/.25f);
        float working=settled*(1f-Mathf.SmoothStep(0f,1f,(age-9.8f)/.4f));
        float run=Mathf.Clamp01((age-m.StartDelay)/m.RunTime);
        Vector3 fixedHead=m.Station+Vector3.up*(m.Role==1?1.65f:1.45f*m.Size.y);
        Vector3 target=Vector3.Lerp(m.Start+Vector3.up*1.45f,fixedHead,Mathf.SmoothStep(0,1,run));
        if(m.Turning){
            float t=Mathf.Clamp01((age-9.8f-.42f-m.Index*.59f/(SquadSize-1))/1.45f);
            target=Vector3.Lerp(fixedHead,transform.position+Vector3.up*1.45f,Mathf.SmoothStep(0,1,t));
        }
        if(m.LabelFrame!=Time.frameCount){
            m.LabelPosition=m.LabelFrame==Time.frameCount-1
                ?Vector3.Lerp(m.LabelPosition,target,1f-Mathf.Exp(-22f*Time.deltaTime)):target;
            m.LabelFrame=Time.frameCount;
        }
        float tier=m.Role==2 ? (m.Index-TowerStart)*.93f : m.Role==3 ? (m.Index-RelayStart)*.96f : (workSlots[index]%2)*.65f;
        rowOffset=tier*working;
        Vector4 clip=shotProjection*new Vector4(m.LabelPosition.x,m.LabelPosition.y,m.LabelPosition.z,1);
        if(clip.w<=0)return false;
        uv=new Vector2(.5f+.5f*clip.x/clip.w,.5f+.5f*clip.y/clip.w);
        return uv.x>0 && uv.x<1 && uv.y>0 && uv.y<1;
    }
    void Frame(UnityEngine.Rendering.ScriptableRenderContext context,Camera cam)
    {
        if(cam!=viewer||squads.Count==0||framed)return;
        cam.transform.GetPositionAndRotation(out cameraPosition,out cameraRotation);
        framed=true;
        Vector3 host=transform.position;
        Vector3 face=workFrame.center+Vector3.up*.6f;
        float age=shotAge=ShowAge;
        float wide=Mathf.SmoothStep(0,1,(age-.45f)/1.8f)*(1-Mathf.SmoothStep(0,1,(age-10.4f)/2.1f));
        Vector3 focus=Vector3.Lerp(host+Vector3.up, face,wide);
        float extent=Mathf.Max(7f,workFrame.extents.magnitude / Mathf.Max(.6f,Mathf.Tan(cam.fieldOfView*Mathf.Deg2Rad*.5f)*cam.aspect));
        float distance=Mathf.Lerp(4.4f,extent*.98f+1.8f,wide);
        float angle=Mathf.Lerp(-36f,36f,Mathf.SmoothStep(0f,1f,(age-1f)/8.8f));
        Vector3 orbit=Quaternion.AngleAxis(angle,Vector3.up)*front;
        Vector3 pileAxis=workCenter+Vector3.up*(focus.y-workCenter.y);
        Vector3 eye=Vector3.Lerp(focus+(front+Vector3.up*.42f)*distance,
            pileAxis+orbit*(Vector3.ProjectOnPlane(face-pileAxis,Vector3.up).magnitude+distance)+Vector3.up*distance*.43f,wide);
        if(pile && pile.PhysicsHay!=null)eye.y=Mathf.Max(eye.y,pile.PhysicsHay.SurfaceHeight(eye)+1.8f);
        float back=Mathf.SmoothStep(0,1,(age-12.35f)/.65f);
        cam.transform.SetPositionAndRotation(Vector3.Lerp(eye,cameraPosition,back),Quaternion.Slerp(Quaternion.LookRotation(focus-eye),cameraRotation,back));
        shotProjection=cam.nonJitteredProjectionMatrix*cam.worldToCameraMatrix;

    }
    void Unframe(UnityEngine.Rendering.ScriptableRenderContext context,Camera cam)
    {
        if(!framed||cam!=viewer)return;
        if(cam)cam.transform.SetPositionAndRotation(cameraPosition,cameraRotation);
        framed=false;
    }

    private static Quaternion GuardPose(int hand)
    {
        return Quaternion.LookRotation(new Vector3(hand == 0 ? -.14f : .14f, -.72f, 1f));
    }

    private void Sweep(Clone member, int hand, float workAge,bool baking=false)
    {

        float clock = workAge / member.SweepPeriod + hand * .5f + member.SweepOffset;
        int cycle = Mathf.FloorToInt(clock);
        float phase = clock - cycle;
        bool strike = phase >= ContactPhase && member.LastStroke[hand] != cycle;
        if (strike) member.LastStroke[hand] = cycle;

        Transform arm = member.ArmNodes[hand];
        Arm geometry = arms[hand];
        Vector3 rest = geometry.palm - geometry.pivot;
        Vector3 contact = member.Target + member.Body.right * (hand == 0 ? -.09f : .09f);
        if (!strike && member.LastContact[hand] != Vector3.zero) contact=member.LastContact[hand];
        else if (!baking && pile.PhysicsHay is { } heap)
        {
            Vector3 probe = contact;
            float bestError = float.PositiveInfinity;
            for (int sample = 0; sample < 5; sample++)
            {
                Vector3 candidate = probe + member.Inward * (sample * .21f - .15f);
                candidate.y = heap.SurfaceHeight(candidate) - .10f;
                float error = Mathf.Abs(Vector3.Distance(candidate, arm.position) - rest.magnitude);
                if (error >= bestError) continue;
                bestError = error;
                contact = candidate;
            }
        }

        member.LastContact[hand] = contact;
        Vector3 reach = member.Body.InverseTransformPoint(contact) - arm.localPosition;
        Quaternion stroke = Quaternion.FromToRotation(rest, reach) * Quaternion.LookRotation(rest);
        const float swingMultiplier = 3f;
        float side = hand == 0 ? -1f : 1f;
        float pull = Mathf.InverseLerp(ContactPhase, 1f, phase);
        float swing = pull < .52f
            ? Mathf.SmoothStep(0f, 1f, pull / .52f)
            : Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(.52f, 1f, pull));
        if (phase < ContactPhase || strike) swing = 0f;

        // Evaluate the signed arc directly so rotations over 180 degrees keep sweeping outward.
        arm.localRotation = Quaternion.AngleAxis(side * 64f * swingMultiplier * swing, Vector3.up) *
            Quaternion.AngleAxis(-58f * swing, Vector3.right) * stroke;

        if (phase < ContactPhase && !strike)
        {
            float windup = 1f - Mathf.SmoothStep(0f, 1f, phase / ContactPhase);
            arm.localRotation = Quaternion.AngleAxis(side * 44f * swingMultiplier * windup, Vector3.up) *
                Quaternion.AngleAxis(-36f * windup, Vector3.right) * stroke;
        }
        else if (!strike && pull >= .52f)
        {
            float recover = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.52f, 1f, pull));
            float yaw = Mathf.Lerp(64f, 44f, recover) * swingMultiplier;
            arm.localRotation = Quaternion.AngleAxis(side * yaw, Vector3.up) *
                Quaternion.AngleAxis(Mathf.Lerp(-58f, -36f, recover), Vector3.right) * stroke;
        }
        Transform forearm = arm.GetChild(0);
        float upperLength = (geometry.elbow - geometry.pivot).magnitude;
        float lowerLength = (geometry.palm - geometry.elbow).magnitude;
        float bend = Mathf.Lerp(16f, 108f, Mathf.Clamp01(Quaternion.Angle(arm.localRotation, stroke) / 52f));
        float angle = bend * Mathf.Deg2Rad;
        float lead = Mathf.Atan2(lowerLength * Mathf.Sin(angle), upperLength + lowerLength * Mathf.Cos(angle)) * Mathf.Rad2Deg;
        arm.localRotation *= Quaternion.Euler(lead, 0f, 0f);
        forearm.localRotation = Quaternion.Euler(-bend, 0f, 0f);
        Vector3 palm = forearm.TransformPoint(Vector3.forward * lowerLength);
        if(baking)return;
        float distance = viewer ? Vector3.Distance(viewer.transform.position, palm) : 0f;
        var trail = member.Trails[hand];
        trail.emitting = distance < 85f && (member.Index % 3 == 0 || member.Role == 1 && hand == 0);
        trail.widthMultiplier = Mathf.Lerp(1f, 3.3f, Mathf.InverseLerp(8f, 38f, distance));
        if (!strike) return;

        bool sold=workAge>=member.NextDig && Dig(member,workAge,member.Role==0?palm:contact)>0;

        bool besideHay = pile.PhysicsHay is { } surface && surface.HayDepth(contact) > .06f &&
            (palm - contact).sqrMagnitude < .65f * .65f;
        if ((sold || besideHay) && workAge >= member.NextSpray)
        {
            member.NextSpray = workAge + .32f;
            Vector3 origin = palm - member.Inward * .42f + Vector3.up * .16f;
            EmitFlyingStraw(origin, member.Inward, member.Body.right);
        }
    }
    private int Dig(Clone member,float workAge,Vector3 contact)
    {
        member.NextDig=workAge+.42f+.009f*(member.Index%7);
        int removed=pile.SellClonePalmHayServer(contact,out int paid,.58f);
        if(removed>0){
            if(member.Sender!=null)member.Sender.Removed+=removed;
            member.Earned+=paid;TotalPaid+=paid;HandContacts++;
            DigOddity.OnCloneClear(contact, viewer, ref member.ClearsUntilOddity);
        }
        return removed;
    }
    private void EmitFootDust(Vector3 feet, Vector3 inward, Vector3 footOffset)
    {
        if (!footDust)
        {
            var emitter = new GameObject("Clone footstep dust");
            emitter.transform.SetParent(transform, false);
            footDust = emitter.AddComponent<ParticleSystem>();
            footDust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = footDust.main;
            main.playOnAwake = false;
            main.maxParticles = 420;
            main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = footDust.emission;
            emission.enabled = false;
            var shape = footDust.shape;
            shape.enabled = false;

            var fade = footDust.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(.7f, 0f), new GradientAlphaKey(1f, .16f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var size = footDust.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, .55f, 1f, 1f));

            const int resolution = 32;
            dustTexture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
            dustTexture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[resolution * resolution];
            for (int i = 0; i < pixels.Length; i++)
            {
                float x = (i % resolution + .5f) * 2f / resolution - 1f;
                float y = (i / resolution + .5f) * 2f / resolution - 1f;
                float edge = Mathf.Clamp01((1f - Mathf.Sqrt(x * x + y * y))*5f);
                pixels[i] = new Color32(255, 255, 255, (byte)(255f * Mathf.SmoothStep(0f, 1f, edge)));
            }
            dustTexture.SetPixels32(pixels);
            dustTexture.Apply(false, true);
            dustMaterial = new Material(Shader.Find("Sprites/Default"));
            dustMaterial.mainTexture = dustTexture;
            var renderer = emitter.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = dustMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            footDust.Play();
        }

        for (int i = 0; i < 3; i++)
        {
            footDust.Emit(new ParticleSystem.EmitParams
            {
                position = feet - inward * (.20f + i * .07f) + footOffset + Vector3.up * .10f,
                velocity = -inward * (.95f + i * .45f) + footOffset * (i - 1) + Vector3.up * (.30f + i * .13f),
                startColor = new Color(.60f, .45f, .30f, .68f),
                startSize = .55f + i * .15f,
                startLifetime = .48f + i * .09f
            }, 1);
        }
    }

    private void EmitFlyingStraw(Vector3 palm, Vector3 inward, Vector3 side)
    {
        if (!strawSpray)
        {
            var emitter = new GameObject("Clone sweep flying straw");
            emitter.transform.SetParent(transform, false);
            strawSpray = emitter.AddComponent<ParticleSystem>();
            strawSpray.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = strawSpray.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = 1200;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = .94f;
            var emission = strawSpray.emission;
            emission.enabled = false;
            var shape = strawSpray.shape;
            shape.enabled = false;
            var spin = strawSpray.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-8f, 8f);
            strawBlade = new Mesh { name = "Flying straw sliver" };
            strawBlade.vertices = new[] { new Vector3(-.09f, -.5f, 0f), new Vector3(.09f, -.45f, 0f),
                new Vector3(.04f, .48f, 0f), new Vector3(-.06f, .5f, 0f) };
            strawBlade.triangles = new[] { 0, 1, 2, 0, 2, 3, 2, 1, 0, 3, 2, 0 };
            strawBlade.RecalculateNormals();
            var renderer = emitter.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = strawBlade;
            renderer.sharedMaterial = trailMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            strawSpray.Play();
        }

        const int flakesPerBurst = 9;
        for (int index = 0; index < flakesPerBurst; index++)
        {
            float spread = index * 2f / (flakesPerBurst - 1) - 1f;
            var particle = new ParticleSystem.EmitParams
            {
                position = palm - inward * .24f,
                velocity = -inward * Random.Range(2.8f, 6.4f) +
                    Vector3.up * Random.Range(3.0f, 7.2f) + side * (spread * 4.0f),
                startSize = index % 5 == 0 ? Random.Range(.30f, .46f) : Random.Range(.13f, .31f),
                startLifetime = Random.Range(.68f, 1.1f),
                rotation = Random.Range(0f, 360f),
                startColor = Color.Lerp(new Color(1f, .74f, .31f), new Color(1f, .95f, .64f), (index % 4) / 3f)
            };
            HayVisualBudget.Emit(strawSpray, particle, 1);
        }
    }

    private void Return(Squad squad, bool withSmoke = false)
    {
        foreach (var member in squad.Members)
        {
            foreach (var trail in member.Trails)
            {
                trail.emitting = false;
                trail.Clear();
            }
            RestoreRig(member);
            if (member.HeroPose)
            {
                member.HeroPose.gameObject.SetActive(false);
                Destroy(member.HeroPose.gameObject);
                member.Skin.forceRenderingOff=false;
                member.PoseFilter.GetComponent<MeshRenderer>().forceRenderingOff=false;
            }
            if (withSmoke) RecoveryGiftSpawnSmoke.Depart(member.Body, .78f, 6);
            if(member.Sender!=null)member.Sender.Models=null;
            occupied.Remove(member.Lane);
            member.Body.gameObject.SetActive(false);
            pool.Push(member.Body);
        }
    }

    private void ClearSquads()
    {
        foreach (var squad in squads) Return(squad);
        squads.Clear();
        enabled = false;
    }

    private void ReleaseRoster()
    {
        for (int i = 0; i < AvatarCount; i++)
        {
            Destroy(rosterMeshes[i]);
            rosterMeshes[i] = null;
            if (rosterMaterials[i] == null) continue;
            foreach (var material in rosterMaterials[i]) Destroy(material);
            rosterMaterials[i] = null;
        }
        rigScale = 0f;
    }
    private void OnDestroy()
    {
        if (heroSource) Destroy(heroSource.gameObject);
        foreach(var frame in heroFrames) if(frame) Destroy(frame);
        foreach(var pose in workPoses)if(pose)Destroy(pose);
        if(WorkerRoot)Destroy(WorkerRoot.gameObject);
        Destroy(workerMesh);Destroy(workerMaterial);Destroy(workerPalette);
        Destroy(dustMaterial);
        Destroy(dustTexture);
        ReleaseRoster();
        if (markerMaterial) Destroy(markerMaterial);
        if (trailMaterial) Destroy(trailMaterial);
        if (strawBlade) Destroy(strawBlade);
    }
}

