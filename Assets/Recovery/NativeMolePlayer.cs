using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;

// Player presentation uses the source Mole skeleton. The existing character controller
// continues to own movement, collisions, and network replication.
[DefaultExecutionOrder(320)]
public sealed class NativeMolePlayer : MonoBehaviour
{
    sealed class Track
    {
        public int bone,kind;
        public float[] times;
        public Vector4[] values;
        public Vector4 Sample(float time)
        {
            int last=times.Length-1;
            if(time<=times[0])return values[0];
            if(time>=times[last])return values[last];
            int i=Array.BinarySearch(times,time);
            if(i>=0)return values[i];
            i=~i;
            float t=Mathf.InverseLerp(times[i-1],times[i],time);
            if(kind!=1)return Vector4.LerpUnclamped(values[i-1],values[i],t);
            Quaternion q=Quaternion.SlerpUnclamped(Rotation(values[i-1]),Rotation(values[i]),t);
            return new Vector4(q.x,q.y,q.z,q.w);
        }
    }
    sealed class Motion { public float duration; public Track[] tracks; }
    static Quaternion Rotation(Vector4 v)=>new Quaternion(v.x,v.y,v.z,v.w);
    static Vector3 Vec(BinaryReader r)=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
    static string Label(BinaryReader r)=>Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
    static string[] names;
    static int[] parents;
    static Vector3[] rest;
    static Mesh body;
    static Material[] materials;
    static Dictionary<string,Motion> motions;
    static void ReadRig()
    {
        if(body)return;
        using var r=new BinaryReader(File.OpenRead(Path.Combine(Application.streamingAssetsPath,"mole-player.rig")));
        if(r.ReadInt32()!=1)throw new InvalidDataException("Unsupported mole rig");
        int n=r.ReadInt32();
        names=new string[n];parents=new int[n];rest=new Vector3[n];
        var world=new Vector3[n];var bind=new Matrix4x4[n];
        for(int i=0;i<n;i++){
            names[i]=Label(r); parents[i]=r.ReadInt32();rest[i]=Vec(r);
            world[i]=rest[i]+(parents[i]<0?Vector3.zero:world[parents[i]]);
            bind[i]=Matrix4x4.Translate(-world[i]);
        }
        int count=r.ReadInt32();var verts=new Vector3[count];var normals=new Vector3[count];var weights=new BoneWeight[count];
        for(int i=0;i<count;i++){
            verts[i]=Vec(r); normals[i]=Vec(r);
            weights[i]=new BoneWeight{boneIndex0=r.ReadByte(),boneIndex1=r.ReadByte(),boneIndex2=r.ReadByte(),boneIndex3=r.ReadByte(),
                weight0=r.ReadSingle(),weight1=r.ReadSingle(),weight2=r.ReadSingle(),weight3=r.ReadSingle()};
        }
        var mesh=new Mesh{name="Original replacement streamer Grabby Mole",vertices=verts,normals=normals,boneWeights=weights,bindposes=bind};
        int groups=r.ReadInt32();mesh.subMeshCount=groups;materials=new Material[groups];
        Shader shader=RecoveryArt.ToonSurfaceShader;
        for(int i=0;i<groups;i++){
            var color=new Color(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle()).gamma;
            materials[i]=new Material(shader){color=color};materials[i].SetFloat("_Smoothness",.15f);
            var triangles=new int[r.ReadInt32()];for(int j=0;j<triangles.Length;j++)triangles[j]=r.ReadInt32();mesh.SetTriangles(triangles,i);
        }
        int shapes=r.ReadInt32();for(int i=0;i<shapes;i++){
            string name=Label(r);var delta=new Vector3[count];for(int j=0;j<count;j++)delta[j]=Vec(r);
            mesh.AddBlendShapeFrame(name,100,delta,null,null);
        }
        int head=Array.IndexOf(names,"Head"),nose=Array.IndexOf(names,"Nose");
        var crown=new Vector3[count];var retract=new Vector3[count];var squash=new Vector3[count];
        for(int i=0;i<count;i++)if(weights[i].boneIndex0==head || weights[i].boneIndex0==nose){
            crown[i]=verts[i]-world[head];retract[i]=-crown[i];squash[i]=Vector3.Scale(crown[i],new Vector3(.36f,-.64f,.36f));
        }
        mesh.AddBlendShapeFrame("Gift head volume",100,crown,null,null);
        mesh.AddBlendShapeFrame("Gift head retract",100,retract,null,null);
        mesh.AddBlendShapeFrame("Gift head squash",100,squash,null,null);
        var muscle=new Vector3[count];
        for(int i=0;i<count;i++){
            Vector3 p=verts[i];
            string joint=names[weights[i].boneIndex0];
            if(joint=="Body"){
                float chest=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.22f,.52f,p.y));
                muscle[i]=new Vector3(p.x*(.12f+chest*.66f),chest*.035f,p.z*(.10f+chest*.35f));
            }
            else if(joint.StartsWith("Arm_")){
                var shoulder=world[weights[i].boneIndex0];
                var wrist=world[Array.IndexOf(names,joint.Replace("Arm_","Hand_"))];
                Vector3 axis=wrist-shoulder;
                float along=Mathf.Clamp01(Vector3.Dot(p-shoulder,axis)/axis.sqrMagnitude);
                Vector3 radial=p-Vector3.Lerp(shoulder,wrist,along);
                float bicep=Mathf.Sin(along*Mathf.PI);
                muscle[i]=radial*(.65f+1.6f*bicep);
            }
            else if(joint.StartsWith("Hand_"))
                muscle[i]=(p-world[weights[i].boneIndex0])*.44f;
        }
        mesh.AddBlendShapeFrame("Rapid Sweep muscle",100,muscle,null,null);
        var comboMuscle = System.Array.ConvertAll(muscle, delta => delta * 1.48f);
        mesh.AddBlendShapeFrame("Rapid Sweep muscle",160,comboMuscle,null,null);
        motions=new Dictionary<string,Motion>();
        int clips=r.ReadInt32();for(int c=0;c<clips;c++){
            string name=Label(r);var motion=new Motion{tracks=new Track[r.ReadInt32()]};motions.Add(name,motion);
            for(int j=0;j<motion.tracks.Length;j++){
                var track=new Track{bone=r.ReadInt32(),kind=r.ReadInt32()};int keys=r.ReadInt32();
                track.times=new float[keys];track.values=new Vector4[keys];
                for(int k=0;k<keys;k++){track.times[k]=r.ReadSingle();track.values[k]=new Vector4(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle());}
                motion.duration=Mathf.Max(motion.duration,track.times[keys-1]);motion.tracks[j]=track;
            }
        }
        mesh.RecalculateBounds();body=mesh;
    }
    Transform[] bones;
    int[] mirror;
    PhysicsPlayerController player;
    SkinnedMeshRenderer skin;
    Transform anchor;
#if UNITY_EDITOR
    Transform[] elbows, originalSkinBones; Mesh gunMesh;
    void PrepareElbows(){
        if(!gunMesh){
            originalSkinBones=skin.bones;
            gunMesh=Instantiate(body);gunMesh.name="Mole shooting skin";
            elbows=new Transform[2];var bind=gunMesh.bindposes;var weights=gunMesh.boneWeights;var verts=gunMesh.vertices;int count=bind.Length;
            Array.Resize(ref bind,count+2);
            for(int i=0;i<2;i++){
                int arm=i==0?leftArm:rightArm, paw=i==0?leftPaw:rightPaw;
                Vector3 half=rest[paw]*.5f;
                var e=elbows[i]=new GameObject("Mole elbow "+i).transform;e.SetParent(bones[arm],false);e.localPosition=half;
                bind[count+i]=Matrix4x4.Translate(-half)*bind[arm];
                for(int k=0;k<weights.Length;k++){
                    var w=weights[k];
                    if(w.boneIndex0!=arm || w.weight1>.0001f)continue;
                    float along=Vector3.Dot(bind[arm].MultiplyPoint3x4(verts[k]),rest[paw])/rest[paw].sqrMagnitude;
                    float lower=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.36f,.64f,along));
                    if(lower<=0)continue;w.boneIndex1=count+i;w.weight1=w.weight0*lower;w.weight0-=w.weight1;weights[k]=w;
                }
            }
            gunMesh.bindposes=bind;gunMesh.boneWeights=weights;
        }
        if(skin.sharedMesh!=gunMesh){var mapped=new Transform[originalSkinBones.Length+2];originalSkinBones.CopyTo(mapped,0);elbows.CopyTo(mapped,originalSkinBones.Length);skin.bones=mapped;skin.sharedMesh=gunMesh;}
    }
    void SolveGunArm(int i,int arm,int paw,Vector3 goal,Vector3 pole){
        var a=bones[arm];var e=elbows[i];var h=bones[paw];var start=a.position;var v=goal-start;float d=v.magnitude;
        if(d<.001f)return;
        var axis=v/d;var bend=Vector3.ProjectOnPlane(pole,axis).normalized;
        float seg=Mathf.Max(a.TransformVector(rest[paw]).magnitude*.56f,d*.515f);
        var elbow=start+v*.5f+bend*Mathf.Sqrt(Mathf.Max(0,seg*seg-d*d*.25f));
        a.rotation=Quaternion.FromToRotation(a.TransformVector(rest[paw]),elbow-start)*a.rotation;
        e.position=elbow;e.rotation=Quaternion.FromToRotation(a.TransformVector(rest[paw]),goal-elbow)*a.rotation;
        h.position=goal;
    }
    Pose[] beforeGun; bool gunPoseApplied;
    void RestoreGunPose(){
        if(!gunPoseApplied)return;
        for(int i=0;i<bones.Length;i++)bones[i].SetLocalPositionAndRotation(beforeGun[i].position,beforeGun[i].rotation);
        if(skin && skin.sharedMesh==gunMesh){skin.sharedMesh=body;skin.bones=originalSkinBones;}
        gunPoseApplied=false;
    }
    internal Transform TrialPaw => bones != null ? bones[rightPaw] : null;
#endif
    internal Transform Skeleton => anchor;
    internal Vector3 HipCenter => (bones[leftLeg].position + bones[rightLeg].position) * .5f;
    Vector3 previous;
    string state;
    float clock,runUntil;
    Vector2 strideDirection=Vector2.up, strideTarget=Vector2.up;
    Vector2 strideVelocity;
    Pose[] lastWalkPose, fadeFrom;
    string lastWalkState;
    float fadeAge;
    const float WalkFadeSeconds=.22f;
    internal Transform BeeShakePivot { get; private set; }
    internal float BeeHeadSize=1;
    internal float SamuraiHeadSwell;
    internal float BeeBodyGrowth = 1f;
    internal Transform CreateDetachedBeeHead(Transform parent, out Mesh mesh)
    {
        mesh = null;
        if (!this.skin || !this.skin.sharedMesh || this.bones == null || headIndex < 0) return null;
        var skin = WearingSamurai ? heroSkin : this.skin;
        var bones = WearingSamurai ? heroSkin.bones : this.bones;
        Transform headBone = WearingSamurai && heroHead ? heroHead : this.bones[headIndex];
        var source = skin.sharedMesh;
        var weights = source.boneWeights;
        var headBones = Array.ConvertAll(bones, bone => bone == headBone || bone.IsChildOf(headBone));
        var trianglesByMaterial = new List<int>[source.subMeshCount];
        var headVertices = new HashSet<int>();
        for (int subMesh = 0; subMesh < source.subMeshCount; subMesh++)
        {
            var triangles = source.GetTriangles(subMesh);
            var kept = trianglesByMaterial[subMesh] = new List<int>();
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                if (!headBones[weights[a].boneIndex0] || !headBones[weights[b].boneIndex0] ||
                    !headBones[weights[c].boneIndex0]) continue;
                kept.Add(a);
                kept.Add(b);
                kept.Add(c);
                headVertices.Add(a);
                headVertices.Add(b);
                headVertices.Add(c);
            }
        }
        if (headVertices.Count == 0) return null;

        mesh = new Mesh { name = "Detached player head" };
        skin.BakeMesh(mesh);
        Vector3[] vertices = mesh.vertices;
        Vector3[] normals = mesh.normals;
        Quaternion inverseHead = Quaternion.Inverse(headBone.rotation);
        Vector3 position = headBone.position;
        var bounds = new Bounds();
        bool firstVertex = true;
        foreach (int index in headVertices)
        {
            var world = WearingSamurai ? skin.transform.position + skin.transform.rotation * vertices[index]
                : skin.transform.TransformPoint(vertices[index]);
            vertices[index] = inverseHead * (world - position);
            normals[index] = inverseHead * skin.transform.TransformDirection(normals[index]);
            if (firstVertex) bounds = new Bounds(vertices[index], Vector3.zero);
            else bounds.Encapsulate(vertices[index]);
            firstVertex = false;
        }
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.subMeshCount = source.subMeshCount;
        for (int subMesh = 0; subMesh < source.subMeshCount; subMesh++)
            mesh.SetTriangles(trianglesByMaterial[subMesh], subMesh, false);
        mesh.bounds = bounds;

        var head = new GameObject("Detached player head");
        head.transform.SetParent(parent);
        head.transform.SetPositionAndRotation(position, headBone.rotation);
        head.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = head.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = skin.sharedMaterials;
        var properties = new MaterialPropertyBlock();
        for (int i = 0; i < renderer.sharedMaterials.Length; i++)
        {
            skin.GetPropertyBlock(properties, i);
            renderer.SetPropertyBlock(properties, i);
        }
        return head.transform;
    }

    int headIndex;
    internal Transform BeeHead => WearingSamurai && heroHead ? heroHead : bones[headIndex];
    Vector3 headRestScale,headRestPosition;
    bool headAdjusted;
    int muscleShape,leftArm,rightArm;
    Vector3 leftBase,rightBase;
    bool shouldersOffset;
    bool riding;
    bool stormAirborne;
    CrewRagdoll stormBody;
    int leftLeg, rightLeg;
    static readonly (string Mole, HumanBodyBones Human)[] yeetBoneMap = {
        ("Body",HumanBodyBones.Chest), ("Head",HumanBodyBones.Head),
        ("Arm_L",HumanBodyBones.LeftUpperArm), ("Hand_L",HumanBodyBones.LeftLowerArm),
        ("Arm_R",HumanBodyBones.RightUpperArm), ("Hand_R",HumanBodyBones.RightLowerArm),
        ("Leg_L",HumanBodyBones.LeftUpperLeg), ("Leg_R",HumanBodyBones.RightUpperLeg)
    };
    readonly (Transform Visual, Transform Driver, Quaternion Offset)[] yeetLimbs =
        new (Transform, Transform, Quaternion)[yeetBoneMap.Length];
    readonly Quaternion[] yeetOriginalPose = new Quaternion[yeetBoneMap.Length];
    bool yeetDescending, yeetPoseApplied;
    float yeetDescentAt;
    Transform blowerPivot;
    Vector3 blowerRollAxis;
    float blowerRollEnds;
    internal void BeginBlowerRoll(Vector3 direction)
    {
        blowerRollAxis = Vector3.Cross(Vector3.up, direction).normalized;
        blowerRollEnds = Time.time + .85f;
    }

    bool impactTumble;

    internal void BeginImpactTumble()
    {
        BindYeetLimbs();
        impactTumble=true;
        SetYeetDescent(true);
    }

    internal void BindYeetLimbs()
    {
        var rig = player.GetComponentInChildren<Animator>(true);
        for (int i=0; i<yeetBoneMap.Length; i++)
        {
            var (name, human) = yeetBoneMap[i];
            var visual = bones[Array.IndexOf(names,name)];
            var driver = rig && rig.isHuman ? rig.GetBoneTransform(human) : null;
            yeetLimbs[i] = (visual,driver,driver ? Quaternion.Inverse(driver.rotation)*visual.rotation : Quaternion.identity);
        }
    }

    internal void SetYeetDescent(bool value)
    {
        yeetDescending=value;
        if(value) yeetDescentAt=Time.time;
        else RestoreYeetPose();
    }

    void RestoreYeetPose()
    {
        if(!yeetPoseApplied)return;
        for(int i=0;i<yeetLimbs.Length;i++)
            if(yeetLimbs[i].Driver)yeetLimbs[i].Visual.localRotation=yeetOriginalPose[i];
        yeetPoseApplied=false;
    }

    void ApplyYeetDescent()
    {
        if(!yeetDescending || !player.IsRagdollActive)return;
        float blend=Mathf.SmoothStep(0f,1f,(Time.time-yeetDescentAt)/.12f);
        for(int i=0;i<yeetLimbs.Length;i++)
        {
            var (visual,driver,offset)=yeetLimbs[i];
            if(!driver)continue;
            yeetOriginalPose[i]=visual.localRotation;
            visual.rotation=Quaternion.Slerp(visual.rotation,driver.rotation*offset,blend);
        }
        yeetPoseApplied=true;
    }
    Transform strikingArm;
    Quaternion restingArm;
    internal static Action<float> TreasuryPresenter(Transform stage)
    {
        if(!File.Exists(Path.Combine(Application.streamingAssetsPath,"mole-player.rig")))return null;
        ReadRig();
        var stand=new GameObject("Treasury mole");
        stand.layer=30;
        stand.transform.SetParent(stage,false);
        stand.transform.localRotation=Quaternion.Euler(0,218,0);
        var actor=stand.AddComponent<NativeMolePlayer>();
        actor.enabled=false;
        actor.anchor=new GameObject("Exhibit skeleton").transform;
        actor.anchor.SetParent(stand.transform,false);
        actor.bones=new Transform[names.Length];
        for(int index=0;index<names.Length;index++){
            var joint=new GameObject(names[index]).transform;
            joint.SetParent(parents[index]<0?actor.anchor:actor.bones[parents[index]],false);
            actor.bones[index]=joint;
        }
        var skin=actor.skin=stand.AddComponent<SkinnedMeshRenderer>();
        skin.sharedMesh=body;skin.sharedMaterials=materials;skin.bones=actor.bones;skin.rootBone=actor.bones[0];skin.updateWhenOffscreen=true;
        actor.Apply("Idle",0);
        var sample=new Mesh();skin.BakeMesh(sample);
        float scale=1.05f/Mathf.Max(.01f,sample.bounds.size.y);
        stand.transform.localScale=Vector3.one*scale;
        stand.transform.localPosition=new Vector3(.58f,-1.01f-scale*sample.bounds.min.y,4.1f);
        Destroy(sample);
        var arm=actor.bones[Array.IndexOf(names,"Arm_R")];
        var head=actor.bones[Array.IndexOf(names,"Head")];
        return elapsed=>{
            actor.Apply("Idle",Mathf.Repeat(elapsed,Mathf.Max(.01f,motions["Idle"].duration)));
            float gesture=Mathf.SmoothStep(0,1,elapsed/.7f)*(1-Mathf.SmoothStep(0,1,(elapsed-2.5f)/.8f));
            arm.localRotation*=Quaternion.Euler(-25*gesture,0,15*gesture);
            head.localRotation*=Quaternion.Euler(8*gesture,10*gesture,0);
        };
    }
    internal static bool Install(SkinnedMeshRenderer target,PhysicsPlayerController owner)
    {
        if(!owner)return false;
        ReadRig();
        // Clone and cinematic snapshots still need their own humanoid-compatible baking source.
        var staging=new GameObject("Gift snapshot source");
        staging.transform.SetParent(target.transform,false);
        var proxy=staging.AddComponent<SkinnedMeshRenderer>();proxy.sharedMesh=target.sharedMesh;proxy.bones=target.bones;proxy.rootBone=target.rootBone;
        proxy.enabled=false; proxy.forceRenderingOff=true;
        // The snapshot proxy needs a humanoid avatar. The visible mole uses its own rig.
        if (!GrabbyStreamerSkin.Bind(proxy, owner, 0)) Destroy(staging);
        var actor=target.gameObject.AddComponent<NativeMolePlayer>();
        actor.stormBody=owner.GetComponent<CrewRagdoll>();
        actor.player=owner;actor.skin=target;actor.previous=owner.transform.position;
        actor.anchor=new GameObject("Mole native skeleton").transform;
        actor.BeeShakePivot = new GameObject("Bee sting body pivot").transform;
        actor.blowerPivot = new GameObject("Blower roll pivot").transform;
        actor.blowerPivot.SetParent(owner.transform, false);
        actor.BeeShakePivot.SetParent(actor.blowerPivot, false);
        actor.anchor.SetParent(actor.BeeShakePivot,false);actor.anchor.localScale=Vector3.one*2.15f;
        actor.bones=new Transform[names.Length];
        for(int i=0;i<names.Length;i++){
            var bone=new GameObject(names[i]).transform;
            bone.SetParent(parents[i]<0?actor.anchor:actor.bones[parents[i]],false);bone.localPosition=rest[i];actor.bones[i]=bone;
        }
        actor.mirror=new int[names.Length];
        for(int i=0;i<names.Length;i++){
            string name=names[i];
            string other=name.EndsWith("_L")?name.Substring(0,name.Length-2)+"_R":name.EndsWith("_R")?name.Substring(0,name.Length-2)+"_L":name;
            actor.mirror[i]=Array.IndexOf(names,other);
        }
        target.sharedMesh=body;target.sharedMaterials=materials;target.bones=actor.bones;target.rootBone=actor.bones[0];
        target.localBounds=new Bounds(Vector3.up*.45f,Vector3.one*2.8f);target.updateWhenOffscreen=true;
        actor.muscleShape=body.GetBlendShapeIndex("Rapid Sweep muscle");
        actor.headIndex=Array.IndexOf(names,"Head");
        actor.leftArm=Array.IndexOf(names,"Arm_L");
        actor.rightPaw=Array.IndexOf(names,"Hand_R");
        actor.leftPaw=Array.IndexOf(names,"Hand_L");
        actor.rightArm=Array.IndexOf(names,"Arm_R");
        actor.leftLeg=Array.IndexOf(names,"Leg_L");
        actor.rightLeg=Array.IndexOf(names,"Leg_R");
        actor.Apply("Idle",0);
        Debug.Log("[NativeMole] skeleton="+names.Length+" clips="+motions.Count+" body="+body.vertexCount);
        return true;
    }
    void OnDestroy(){if(cycloneOutfit)Destroy(cycloneOutfit);if(blowerPivot)Destroy(blowerPivot.gameObject);else if(anchor)Destroy(anchor.gameObject);}
    float sweepRestoreAt;
    bool sweepForm;
    bool sweepGold;
    internal static readonly Color SweepGoldFur = new Color(1f, .96f, .81f);
    private const float BeeStingTintSeconds = .12f;
    private static readonly Color BeeStingRed = new Color(1f, .035f, .02f);
    private float beeStingTintEnds;
    private bool beeStingTintApplied;

    internal void FlashBeeSting()
    {
        if (!skin) return;
        beeStingTintEnds = Time.time + BeeStingTintSeconds;
        beeStingTintApplied = true;
        SetSweepFur(sweepForm, sweepGold);
    }

    private MaterialPropertyBlock sweepPalette;
    private void SetSweepFur(bool powered, bool gold = false)
    {
        sweepPalette ??= new MaterialPropertyBlock();
        float stingTint = Mathf.Clamp01((beeStingTintEnds - Time.time) / .055f);
        for (int stripe = 0; stripe < materials.Length; stripe++)
        {
            skin.GetPropertyBlock(sweepPalette, stripe);
            Color color = materials[powered && stripe is 1 or 2 ? 0 : stripe].color;
            if (gold && stripe <= 2) color = SweepGoldFur;
            sweepPalette.SetColor("_BaseColor", Color.Lerp(color, BeeStingRed, stingTint * .89f));
            skin.SetPropertyBlock(sweepPalette, stripe);
        }
    }
    void LateUpdate(){ if(anchor)anchor.localRotation=Quaternion.Euler(0,0,RiftMouth.Current?RiftMouth.Current.Shake:0f);
        if (blowerRollEnds > 0f && blowerPivot)
        {
            float t = Mathf.Clamp01(1f - (blowerRollEnds - Time.time) / .85f);
            var axis = blowerPivot.parent.InverseTransformDirection(blowerRollAxis);
            var rotation = Quaternion.AngleAxis(5f * 360f * t, axis);
            Vector3 center = Vector3.up * .95f;
            blowerPivot.SetLocalPositionAndRotation(center - rotation * center, rotation);
            if (t >= 1f)
            {
                blowerPivot.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                blowerRollEnds = 0f;
            }
        }
        if(!player || !skin)return;
#if UNITY_EDITOR
        RestoreGunPose();
#endif
        if (toolPoseApplied) {
            bones[rightArm].localRotation = rightArmBeforeTool;
            bones[leftArm].localRotation = leftArmBeforeTool;
            toolPoseApplied = false;
        }
        RestoreYeetPose();
        if (!impactTumble && player.TornadoCaptured && player.IsRagdollActive)
            BeginImpactTumble();
        if (impactTumble && !player.IsCollapsed && !player.IsRagdollActive)
        {
            impactTumble=false;
            SetYeetDescent(false);
        }
        Vector3 position=player.transform.position;
        float dt=Time.deltaTime;
        bool pauseMenuOpen = LocalPauseSettingsService.Instance?.IsPauseMenuOpen == true;
        if (dt <= 0f) {
            if (pauseMenuOpen && lastWalkState!=null)
            {
                for(int i=0;i<bones.Length;i++)
                    bones[i].SetLocalPositionAndRotation(lastWalkPose[i].position,lastWalkPose[i].rotation);
            }
            else if (pauseMenuOpen && state != null && motions.ContainsKey(state)) Apply(state, Mathf.Min(clock, motions[state].duration));
            if (pauseMenuOpen && headAdjusted) {
                bones[headIndex].localScale = headRestScale;
                bones[headIndex].localPosition = headRestPosition;
                headAdjusted = false;
            }
            return;
        }
        Vector3 travel=Vector3.ProjectOnPlane(position-previous,Vector3.up);
        previous=position;
        float distance=travel.magnitude;
        if(distance>.23f*dt && distance<2f){
            Vector3 local=player.transform.InverseTransformDirection(travel);
            strideTarget=new Vector2(local.x,local.z).normalized;
            if(lastWalkState!="Run"){strideDirection=strideTarget;strideVelocity=Vector2.zero;}
            runUntil=Time.time+.09f;
        }
        strideDirection=Vector2.SmoothDamp(strideDirection,strideTarget,ref strideVelocity,.14f,Mathf.Infinity,dt);
        float age=0;int side=-1;
        bool dig=player.IsOwner && player.ViewCamera && HayPullFeel.MoleRake(player.ViewCamera,out age,out side);
        var sweep=RecoveryRapidSweep.Powered;
        bool powered=sweep && sweep.gameObject==player.gameObject && sweep.Playing;
        if (powered && sweep.LocksPileFacing)
            anchor.rotation = Quaternion.LookRotation(sweep.PileForward) * anchor.localRotation;
        bool gold = powered && sweep.ComboTier >= 50;
        if (powered && gold != sweepGold) SetSweepFur(true, gold);
        sweepGold = gold;
        if (powered != sweepForm)
        {
            sweepForm = powered;
            if (powered)
            {
                sweepRestoreAt = 0f;
                SetSweepFur(true, gold);
                RapidSweepBurst.EmitCloth((bones[leftArm].position + bones[rightArm].position) * .5f);
            }
            else
            {
                var volume = new Bounds(anchor.position, Vector3.zero);
                foreach (var joint in bones) volume.Encapsulate(joint.position);
                RapidSweepBurst.EmitSmoke(player.transform, volume);
                sweepRestoreAt = Time.time + .12f;
            }
        }
        bool covered = sweepRestoreAt > Time.time;
        if (!covered && sweepRestoreAt > 0f)
        {
            SetSweepFur(false);
            sweepRestoreAt = 0f;
        }
        float power=0f;
        if(powered){
            float elapsed=sweep.StrokeTime;
            const float stroke=.20f;
            int turn=Mathf.FloorToInt(elapsed/stroke);
            age=Mathf.Repeat(elapsed,stroke);
            side=turn%2==0?-1:1;
            dig=true;
            power=Mathf.SmoothStep(0,1,Mathf.Min(elapsed/.11f,(sweep.ActiveDuration-elapsed)/.13f));
        }
        anchor.localScale = Vector3.one * (2.15f * (1f + (powered ? Mathf.SmoothStep(0,1,sweep.StrokeTime/.12f) : covered ? 1f : 0f)));
        if(shouldersOffset){
            bones[leftArm].localPosition=leftBase;
            bones[rightArm].localPosition=rightBase;
        }
        var rover=RecoveryViewerGiftActor.DrivenRover;
        Transform seat=rover ? rover.SeatFor(player) : null;
        bool wasRiding=riding;
        if(riding && !seat)
            anchor.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
        riding=seat;
        var pile = HaystackDirector.ActiveLocalDirector;
        var tool = player.IsOwner && pile && pile.IsSpawned ? pile.GetEquippedTool(player.OwnerClientId) : HayTool.Hands;
        bool workshopTool = pile && pile.UsesProgressionModel(player,tool);
        string next=riding?"Idle":player.IsCollapsed?"Death":player.IsRagdollActive?"Hit":dig && !workshopTool?"Steal":Time.time<runUntil?"Run":"Idle";
        if(next!=state){clock=0;state=next;}
        var motion=motions[state];
        clock+=dt;
        float time=state=="Death" || state=="Hit"?Mathf.Min(clock,motion.duration):Mathf.Repeat(clock,motion.duration);
        if (state == "Steal")
        {
            float sampleTime = powered
                ? age * (motion.duration / .20f)
                : HandDigTiming.Evaluate(Mathf.Clamp01(age / HayPullFeel.MoleRakeDuration)) * (HayPullFeel.MoleRakeDuration * 2.85f);
            time = Mathf.Min(motion.duration, sampleTime);
        }
        if(strikingArm){strikingArm.localRotation=restingArm;strikingArm=null;}
        if(headAdjusted){bones[headIndex].localScale=headRestScale;bones[headIndex].localPosition=headRestPosition;}
        if(riding || wasRiding){bones[leftLeg].localRotation=Quaternion.identity;bones[rightLeg].localRotation=Quaternion.identity;}
        Apply(state,time,state=="Steal" && side>0);
        if(state=="Run")DirectStride(time/motion.duration);
        string poseState = state == "Steal" && tool == HayTool.Hands && !powered
            ? (side < 0 ? "Left rake" : "Right rake") : state;
        BlendWalkPose(dt, poseState);
        var legion=player.GetComponent<RecoveryStreamerClones>();
        float show=legion ? legion.ShowAge : -1f;
        if(show>=0 && show<1.2f){
            float seal=Mathf.Sin(Mathf.PI*show/1.2f);
            PointArm(leftArm,leftPaw,anchor.forward+anchor.up*seal+anchor.right*seal*.65f);
            PointArm(rightArm,rightPaw,anchor.forward+anchor.up*seal-anchor.right*seal*.65f);
            anchor.localScale=Vector3.Scale(anchor.localScale,new Vector3(1+.17f*seal,1-.22f*seal,1+.17f*seal));
        }
        if(show>11.6f){
            float swell=Mathf.SmoothStep(0,1,(show-11.6f)/.68f)*(1-Mathf.SmoothStep(0,1,(show-12.48f)/.36f));
            float pulse=swell*(1+.06f*Mathf.Sin(show*65));
            anchor.localScale=Vector3.Scale(anchor.localScale,new Vector3(1+pulse,1-.12f*pulse,1+pulse));
        }
        if(seat){
            // Align the native leg joints after sampling the breathing animation.
            anchor.rotation=seat.rotation;
            Vector3 cushion=seat.TransformPoint(NeedleInAHaystack.Gameplay.BenchPolicy.HipJointLocal(1));
            Vector3 hips=(bones[leftLeg].position+bones[rightLeg].position)*.5f;
            anchor.position+=cushion-hips;
            Quaternion seatedLeg=Quaternion.AngleAxis(-70f,Vector3.right);
            bones[leftLeg].localRotation=seatedLeg;
            bones[rightLeg].localRotation=seatedLeg;
        }
        if(player.IsRagdollActive && (player.TornadoCaptured || impactTumble || stormAirborne) && stormBody && stormBody.HipsBody)
        {
            stormAirborne=true;
            if (TornadoGiftFilm.Spinning(player)) anchor.rotation=Quaternion.Euler(28f,Time.time*570f,Time.time*330f);
            Vector3 hips=(bones[leftLeg].position+bones[rightLeg].position)*.5f;
            anchor.position+=stormBody.HipsBody.position-hips;
        }
        else if(stormAirborne)
        {
            stormAirborne=false;
            anchor.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
        }
        headAdjusted=!pauseMenuOpen && BeeHeadSize!=1;
        if(headAdjusted){
            headRestScale=bones[headIndex].localScale;headRestPosition=bones[headIndex].localPosition;
            bones[headIndex].localScale=headRestScale*Mathf.Max(.0001f,BeeHeadSize);
            bones[headIndex].localPosition=headRestPosition-Vector3.up*(.055f*(1-BeeHeadSize));
        }
        skin.SetBlendShapeWeight(muscleShape, (powered && sweep.ComboTier >= 10 ? 160f : 100f) * power);
        if (powered && sweep.ComboTier >= 10)
            anchor.localScale *= Mathf.Lerp(1f, sweep.ComboTier >= 50 ? 3f : 2f, power);
        anchor.localScale = Vector3.Scale(anchor.localScale, new Vector3(Mathf.Lerp(.35f, 1f, BeeBodyGrowth), BeeBodyGrowth, Mathf.Lerp(.35f, 1f, BeeBodyGrowth)));
        shouldersOffset=power>0;
        if(shouldersOffset){
            leftBase=bones[leftArm].localPosition;rightBase=bones[rightArm].localPosition;
            Vector3 shift=new Vector3(.145f,.032f,0)*power;
            bones[leftArm].localPosition=leftBase+new Vector3(-shift.x,shift.y,0);
            bones[rightArm].localPosition=rightBase+shift;
        }
        if(!player.IsCollapsed && !player.IsRagdollActive){
            float left=RecoveryHayCourier.StrikePose(player,HandSide.Left);
            float right=RecoveryHayCourier.StrikePose(player,HandSide.Right);
            if(left+right>0){
                bool useLeft=left>right;
                strikingArm=bones[useLeft?leftArm:rightArm];
                restingArm=strikingArm.localRotation;
                Transform paw=bones[Array.IndexOf(names,useLeft?"Hand_L":"Hand_R")];
                Vector3 swing=player.transform.TransformDirection(new Vector3(useLeft?.28f:-.28f,.20f,1f));
                var strike=Quaternion.FromToRotation(paw.position-strikingArm.position,swing)*strikingArm.rotation;
                strikingArm.rotation=Quaternion.Slerp(strikingArm.rotation,strike,Mathf.Max(left,right));
            }
        }
        ApplyYeetDescent();
        ShowHeldTool(pile,tool,workshopTool,powered);
        ApplyBombThrowPose();
        if (powered && !hidingMole && !sweepArms)
            sweepArms = SweepArmDisplay.Create(anchor, bones, body, materials, muscleShape, leftArm, rightArm, leftPaw, rightPaw);
        if (heldModel && heldModel.gameObject.activeSelf == powered)
            heldModel.gameObject.SetActive(!powered);
        if (sweepArms) sweepArms.Show(powered && !hidingMole, powered ? sweep.StrokeTime : 0f, heldModel, tool, player.transform, pile, gold);
        UpdateSweepLightning(powered && (tool == HayTool.Hands || (workshopTool && tool == HayTool.BaleLauncher)), powered ? sweep.StrokeTime : 0f);
        if (beeStingTintApplied)
        {
            SetSweepFur(sweepForm, sweepGold);
            beeStingTintApplied = Time.time < beeStingTintEnds;
        }
    }

    // Applied after the normal animation sample, on the local launcher's visual rig only.
    internal void SlingImpactPose(int kind,float t,float side){
        if(!anchor||bones==null)return;
        float w=Mathf.Clamp01(t*10+.35f)*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,1,t)));
        float kick=Mathf.Sin(t*Mathf.PI*2);
        float la,ra,ll,rl,tilt;
        switch(kind){
            case 0: la=ra=-115;ll=rl=48;tilt=10;break; // dive head first
            case 1: la=-120;ra=55;ll=80;rl=-35;tilt=42;break; // shoulder catches
            case 2: la=ra=-85;ll=rl=-110;tilt=-22;break; // folded seat bounce
            case 3: la=56;ra=-100;ll=-85;rl=65;tilt=-42;break; // sideways cartwheel
            case 4: la=-100;ra=-80;ll=55+30*kick;rl=55-30*kick;tilt=12;break; // belly flop
            default: la=ra=45;ll=rl=-105;tilt=27;break; // tucked knees
        }
        void Pose(int i,float x,float z){if(i>=0&&i<bones.Length&&bones[i])bones[i].localRotation=Quaternion.Slerp(bones[i].localRotation,Quaternion.Euler(x,0,z),w);}
        Pose(leftArm,side>0?la:ra,-32-16*kick);Pose(rightArm,side>0?ra:la,32+16*kick);
        Pose(leftLeg,side>0?ll:rl,-14);Pose(rightLeg,side>0?rl:ll,14);
        Pose(headIndex,-tilt*.45f,side*tilt);anchor.localRotation=Quaternion.Euler(0,0,tilt*side*w);
    }

    SweepArmDisplay sweepArms;
    readonly ParticleSystem[] sweepBolts = new ParticleSystem[2];
    int lastBoltStroke = -1;
    void UpdateSweepLightning(bool active, float elapsed)
    {
        if (!active)
        {
            if (lastBoltStroke >= 0)
                foreach (var bolt in sweepBolts)
                    if (bolt) bolt.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            lastBoltStroke = -1;
            return;
        }
        const float strokeDuration = .20f;
        int stroke = Mathf.FloorToInt(elapsed / strokeDuration);
        if (stroke == lastBoltStroke || elapsed - stroke * strokeDuration < .055f) return;
        lastBoltStroke = stroke;
        int hand = stroke % 2;
        var boltSystem = sweepBolts[hand];
        if (!boltSystem)
        {
            var prefab = RecoveryQuickEffects.LoadEffect("vfx_lightning_01");
            if (!prefab) return;
            var instance = Instantiate(prefab, transform);
            foreach (var particles in instance.GetComponentsInChildren<ParticleSystem>(true))
            {
                particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                var settings = particles.main;
                settings.loop = false;
            }
            boltSystem = sweepBolts[hand] = instance.GetComponent<ParticleSystem>();
        }
        boltSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        float height = skin.bounds.size.y * 2f;
        var paw = bones[hand == 0 ? leftPaw : rightPaw];
        boltSystem.transform.position = paw.position + Vector3.up * height;
        boltSystem.transform.rotation = Quaternion.LookRotation(Vector3.down, transform.forward);
        var main = boltSystem.main;
        // The supplier bolt travels along local Z until the particle expires.
        main.startSpeed = height / main.startLifetime.constant;
        main.scalingMode = ParticleSystemScalingMode.Local;
        boltSystem.transform.localScale = Vector3.one;
        boltSystem.Play(true);
    }
    readonly Dictionary<HayTool,Transform> heldModels = new Dictionary<HayTool,Transform>();
    // Horizontal axis is stroke time; vertical axis is the original pose phase.
    static readonly AnimationCurve HandDigTiming = new AnimationCurve(
        new Keyframe(0f, 0f, 1.3f, 1.3f),
        new Keyframe(.30f, .47f, 1.6f, 1.6f),
        new Keyframe(.46f, .63f, .4f, .4f),
        new Keyframe(1f, 1f, .6f, .6f));

    static readonly AnimationCurve BucketDigTiming = new AnimationCurve(
        new Keyframe(0f, 0f, 1.35f, 1.35f),
        new Keyframe(.20f, .28f, .55f, .55f),
        new Keyframe(.32f, .33f, .45f, .45f),
        new Keyframe(.65f, .72f, 1f, 1f),
        new Keyframe(1f, 1f, .6f, .6f));

    static readonly AnimationCurve ShovelDigTiming = new AnimationCurve(
        new Keyframe(0f, 0f, 1.4f, 1.4f),
        new Keyframe(.18f, .27f, .45f, .45f),
        new Keyframe(.31f, .31f, .45f, .45f),
        new Keyframe(.60f, .67f, 1.25f, 1.25f),
        new Keyframe(1f, 1f, .55f, .55f));

    int shovelHit;
    Transform loadedHay;
    Mesh strawMesh;
    Material strawMaterial;
    bool shovelReleased;
    bool carryingStroke;

    Transform MakeHayTuft()
    {
        if (!strawMesh) {
            var points = new List<Vector3>();
            var indices = new List<int>();
            var random = new System.Random(431);
            float Range(float min,float max) => Mathf.Lerp(min,max,(float)random.NextDouble());
            for (int i=0;i<44;i++) {
                Vector3 center = new Vector3(Range(-.13f,.13f),Range(-.05f,.06f),Range(0,.085f));
                Vector3 stem = new Vector3(Range(.06f,.16f),Range(-.12f,.12f),Range(-.045f,.045f));
                Vector3 width = Vector3.Cross(stem,Vector3.forward).normalized*Range(.005f,.012f);
                int n=points.Count;
                points.Add(center-stem); points.Add(center+width); points.Add(center+stem); points.Add(center-width);
                points.Add(center+Vector3.forward*.012f);
                for(int k=0;k<4;k++) {
                    indices.Add(n+k);indices.Add(n+(k+1)%4);indices.Add(n+4);
                    indices.Add(n+4);indices.Add(n+(k+1)%4);indices.Add(n+k);
                }
            }
            strawMesh=new Mesh{name="Shovelful of straw"};
            strawMesh.SetVertices(points);strawMesh.SetTriangles(indices,0);strawMesh.RecalculateNormals();strawMesh.RecalculateBounds();
            strawMaterial=new Material(Shader.Find("Sprites/Default")){color=new Color(1f,.83f,.34f)};
        }
        var tuft=new GameObject("Shovelful").transform;
        tuft.gameObject.AddComponent<MeshFilter>().sharedMesh=strawMesh;
        tuft.gameObject.AddComponent<MeshRenderer>().sharedMaterial=strawMaterial;
        return tuft;
    }
    internal Transform RightGrip => bones[rightPaw];
    Transform heldModel;
    LineRenderer laserBeam;
    SpriteRenderer blowerGust, blowerImpact;
    Transform blowerOutlet;

    void ShowBlowerWind(Transform visible, HaystackDirector pile)
    {
        bool running = pile.BlowerClient == player.OwnerClientId && Time.time < pile.BlowerUntil;
        if (!running)
        {
            if (blowerGust) blowerGust.enabled = false;
            if (blowerImpact) blowerImpact.enabled = false;
            return;
        }

        if (!blowerGust)
        {
            SpriteRenderer MakeLayer(string name)
            {
                var layer = new GameObject(name).AddComponent<SpriteRenderer>();
                layer.transform.SetParent(visible, false);
                layer.sharedMaterial = GiftCastArt.Ink;
                return layer;
            }

            blowerOutlet = visible.Find("Workshop model/Outlet");
            blowerGust = MakeLayer("Blower nozzle airflow");
            blowerImpact = MakeLayer("Blower hay impact wave");
        }

        float age = Time.time - pile.BlowerStarted;
        var origin = blowerOutlet.TransformPoint(Vector3.up * .69f);
        var along = pile.BlowerEnd - origin;
        float scale = visible.lossyScale.x;
        blowerGust.enabled = along.sqrMagnitude > .001f;
        if (blowerGust.enabled)
        {
            var eye = player.ViewCamera ? player.ViewCamera.transform.position - origin : Vector3.up;
            var normal = Vector3.ProjectOnPlane(eye, along);
            if (normal.sqrMagnitude < .001f) normal = Vector3.ProjectOnPlane(Vector3.up, along);
            if (normal.sqrMagnitude < .001f) normal = Vector3.ProjectOnPlane(Vector3.right, along);
            blowerGust.transform.SetPositionAndRotation(origin + along * .5f,
                Quaternion.LookRotation(normal, Vector3.Cross(normal, along)));
            blowerGust.transform.localScale = new Vector3(along.magnitude, Mathf.Min(along.magnitude, 1.7f), 1f) / scale;
            blowerGust.sprite = RecoveryHayBlower.ToolGustFrame(age);
        }

        blowerImpact.enabled = pile.BlowerContact;
        if (blowerImpact.enabled)
        {
            blowerImpact.transform.SetPositionAndRotation(pile.BlowerEnd + Vector3.up * .12f,
                Quaternion.FromToRotation(Vector3.back, Vector3.up));
            blowerImpact.transform.localScale = Vector3.one * (3.4f / scale);
            blowerImpact.sprite = RecoveryHayBlower.ToolImpactFrame(age);
        }
    }
    bool toolPoseApplied;
    Quaternion rightArmBeforeTool, leftArmBeforeTool;
    void PointArm(int arm, int paw, Vector3 direction)
    {
        Vector3 current = bones[paw].position - bones[arm].position;
        if (current.sqrMagnitude > .00001f && direction.sqrMagnitude > .00001f)
            bones[arm].rotation = Quaternion.FromToRotation(current,direction) * bones[arm].rotation;
    }
    void ApplyBombThrowPose()
    {
        if (riding || player.IsCollapsed || player.IsRagdollActive)
            return;

        RecoveryDrawPrize.GetBombThrowPose(player, out float swing, out float weight);
        if (weight <= 0f)
            return;

        Transform arm = bones[rightArm];
        Vector3 direction = Vector3.Slerp(
            anchor.TransformDirection(new Vector3(.7f, .9f, -.55f)),
            anchor.TransformDirection(new Vector3(.32f, .42f, 1f)), swing);
        // Restore the underlying pose next frame, including the last throw.
        if (!toolPoseApplied)
        {
            rightArmBeforeTool = arm.localRotation;
            leftArmBeforeTool = bones[leftArm].localRotation;
            toolPoseApplied = true;
        }
        Quaternion locomotion = arm.rotation;
        PointArm(rightArm, rightPaw, direction);
        arm.rotation = Quaternion.Slerp(locomotion, arm.rotation, weight);
    }

    Animation cycloneHero;
    Material cycloneOutfit;
    Texture2D samuraiRed, samuraiOrange;
    bool katanaGroundTracked, katanaWasGrounded;
    float katanaFallSpeed, katanaJumpPoseUntil;
    string katanaJumpPose;
    string cycloneMotion;
    bool hidingMole, cycloneTinted;
    float courierCutUntil;
    int giftBodyDepth;
    bool hiddenBeforeGift;

    // Two overlapping costumes must both finish before the player returns.
    internal void BeginGiftBody()
    {
        if (giftBodyDepth++ != 0) return;
        bool changed = hidingMole;
        HideCycloneHero();
        hiddenBeforeGift = skin.forceRenderingOff;
        skin.forceRenderingOff = true;
        if (changed) RecoveryGiftSpawnSmoke.TransformSmoke(player.transform);
    }

    internal void EndGiftBody()
    {
        if (giftBodyDepth == 0 || --giftBodyDepth != 0) return;
        if (skin) skin.forceRenderingOff = hiddenBeforeGift;
    }

    internal bool CycloneStage { get; private set; }
    internal bool WearingSamurai => hidingMole && cycloneHero;
    internal SkinnedMeshRenderer GiftSkin => WearingSamurai ? heroSkin : skin;
    SkinnedMeshRenderer heroSkin;
    Transform heroHead, heroLeft;
    Transform heroRight, heroSword, heroTip, moleKatana;
    Renderer[] heroRenderers;
    Vector3 heroHeadScale;
    internal Transform GiftHand => WearingSamurai && heroLeft ? heroLeft : null;

    internal Animation SamuraiDouble(Transform parent)
    {
        if (!CycloneStage || !cycloneOutfit) return null;
        var copy = Instantiate(Resources.Load<GameObject>("CycloneHero/Hero"),parent,false);
        var anim = copy.GetComponent<Animation>();
        anim.cullingType = AnimationCullingType.AlwaysAnimate;
        var bodyPart = copy.GetComponentInChildren<SkinnedMeshRenderer>();
        bodyPart.sharedMaterial = cycloneOutfit;
        bodyPart.updateWhenOffscreen = true;
        return anim;
    }

    string UpdateKatanaJumpPose(bool katana)
    {
        if (!katana || riding || player.IsCollapsed || player.IsRagdollActive)
        {
            katanaGroundTracked = false;
            return null;
        }

        bool grounded = player.IsGrounded;
        Vector3 velocity = player.TryGetComponent<Rigidbody>(out var movementBody) ? movementBody.linearVelocity : Vector3.zero;
        if (!katanaGroundTracked)
        {
            katanaGroundTracked = true;
            katanaWasGrounded = grounded;
            katanaJumpPose = null;
            katanaFallSpeed = 0f;
        }
        if (grounded != katanaWasGrounded)
        {
            katanaJumpPose = grounded ? (katanaFallSpeed >= 8f ? "KatanaHardLand" : "KatanaLand") :
                velocity.y > .5f ? (Vector3.ProjectOnPlane(velocity, Vector3.up).sqrMagnitude >= 4.84f
                    ? "KatanaRunJump" : "KatanaJump") : null;
            var transition = katanaJumpPose == null ? null : cycloneHero.GetClip(katanaJumpPose);
            katanaJumpPoseUntil = Time.time + (transition ? transition.length : 0f);
            katanaFallSpeed = 0f;
            katanaWasGrounded = grounded;
        }
        if (!grounded) katanaFallSpeed = Mathf.Max(katanaFallSpeed, -velocity.y);
        return Time.time < katanaJumpPoseUntil ? katanaJumpPose : null;
    }

    bool ShowCycloneHero(HaystackDirector pile,bool powered,bool katana)
    {
        if (!cycloneHero)
        {
            var prefab = Resources.Load<GameObject>("CycloneHero/Hero");
            samuraiRed = Resources.Load<Texture2D>("CycloneHero/Red");
            samuraiOrange = Resources.Load<Texture2D>("CycloneHero/Orange");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!prefab || !samuraiRed || !shader) return false;
            cycloneHero = Instantiate(prefab,anchor,false).GetComponent<Animation>();
            cycloneHero.transform.localScale = Vector3.one / 2.15f;
            cycloneHero.transform.localRotation = Quaternion.identity;
            cycloneHero.playAutomatically = false;
            cycloneHero.cullingType = AnimationCullingType.AlwaysAnimate;
            cycloneOutfit = new Material(shader);
            foreach (var part in cycloneHero.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                part.gameObject.layer = skin.gameObject.layer;
                part.sharedMaterial = cycloneOutfit;
                part.updateWhenOffscreen = true;
            }
            heroSkin = cycloneHero.GetComponentInChildren<SkinnedMeshRenderer>();
            foreach (var joint in cycloneHero.GetComponentsInChildren<Transform>())
            {
                if (joint.name == "DEF-head") heroHead = joint;
                if (joint.name == "DEF-hand.L") heroLeft = joint;
                if (joint.name == "DEF-hand.R") heroRight = joint;
                if (joint.name == "sword") heroSword = joint;
                if (joint.name == "sword_end") heroTip = joint;
            }
            if (heroHead) heroHeadScale = heroHead.localScale;
            cycloneHero["Run"].speed = 2f;
            cycloneHero["Cut"].speed = 1.45f;
        }
        var outfitTexture = katana && samuraiOrange ? samuraiOrange : samuraiRed;
        if (cycloneOutfit.mainTexture != outfitTexture) cycloneOutfit.mainTexture = outfitTexture;
        if (!cycloneHero.gameObject.activeSelf) cycloneHero.gameObject.SetActive(true);
        if (RecoveryHayCourier.StrikePose(player,HandSide.Left)>0f ||
            RecoveryHayCourier.StrikePose(player,HandSide.Right)>0f)
            courierCutUntil = Time.time + .22f;
        bool striking = Time.time < courierCutUntil;
        if (heroHead) heroHead.localScale = heroHeadScale * (1f + SamuraiHeadSwell * 1.4f) * Mathf.Max(.0001f,BeeHeadSize);
        cycloneHero["Cut"].speed = powered ? (sweepGold ? 4.5f : 3.4f) : striking ? 2.3f : 1.45f;
        Color outfit = powered && sweepGold ? new Color(1.65f,1.15f,.42f) : Color.white;
        cycloneOutfit.SetColor("_BaseColor",outfit);
        if (beeStingTintApplied || cycloneTinted)
        {
            cycloneTinted = Time.time < beeStingTintEnds;
            cycloneOutfit.SetColor("_BaseColor",Color.Lerp(outfit,BeeStingRed,
                Mathf.Clamp01((beeStingTintEnds-Time.time)/.055f)));
        }
        float katanaPhase = katana ? pile.KatanaComboPhase : -1f;
        string katanaAttack = katanaPhase >= 0f ? pile.KatanaAttackMotion : null;
        string katanaJump = UpdateKatanaJumpPose(katana);
        string motion = riding || player.IsCollapsed ? "Idle" : player.IsRagdollActive ? "Air" :
            katanaAttack != null ? katanaAttack :
            katanaJump != null ? katanaJump :
            !katana && (powered || striking || (player.IsOwner && pile && !pile.CyclonePrizeActive && pile.CycloneWorking)) ? "Cut" :
            !player.IsGrounded ? "Air" : Time.time < runUntil ? "Run" : "Idle";
        if (motion != cycloneMotion)
        {
            if (cycloneMotion == null) cycloneHero.Play(motion);
            else cycloneHero.CrossFade(motion,.1f);
            cycloneMotion = motion;
        }
        if (katanaAttack != null && motion == katanaAttack)
        {
            var cut = cycloneHero[motion];
            cut.speed = 0f;
            cut.normalizedTime = katanaPhase;
            cycloneHero.Sample();
        }
        skin.forceRenderingOff = hidingMole = true;
        if (heroRenderers == null) heroRenderers = cycloneHero.GetComponentsInChildren<Renderer>(true);
        foreach (var part in heroRenderers) if (part) part.forceRenderingOff = false;
        return true;
    }

    void PoseMoleKatana()
    {
        if (!heroRight || !bones[rightPaw]) return;
        if (!toolPoseApplied)
        {
            rightArmBeforeTool = bones[rightArm].localRotation;
            leftArmBeforeTool = bones[leftArm].localRotation;
            toolPoseApplied = true;
        }
        Vector3 outward = (bones[rightArm].position - bones[leftArm].position).normalized;
        if (heroRight.parent && heroRight.parent.parent)
        {
            Vector3 reach = heroRight.position - heroRight.parent.parent.position;
            PointArm(rightArm, rightPaw, KatanaOutside(reach, outward, .52f));
        }
        if (heroLeft && heroLeft.parent && heroLeft.parent.parent)
            PointArm(leftArm, leftPaw, heroLeft.position - heroLeft.parent.parent.position);
        if (!moleKatana)
        {
            moleKatana = new GameObject("Mole Katana").transform;
            moleKatana.SetParent(player.transform, false);
            moleKatana.localScale=Vector3.one*2f;
            AddKatanaPart("Grip", 0f, new Vector3(.06f,.32f,.06f), new Color(.18f,.09f,.25f));
            AddKatanaPart("Guard", .16f, new Vector3(.23f,.045f,.16f), new Color(1f,.64f,.12f));
            AddKatanaPart("Blade", .76f, new Vector3(.09f,1.16f,.04f), new Color(.78f,.94f,1f));
        }
        moleKatana.gameObject.SetActive(true);
        Vector3 direction = heroTip && heroSword ? heroTip.position - heroSword.position : heroRight.up;
        direction = KatanaOutside(direction, outward, .08f);
        Vector3 hand = bones[rightPaw].position;
        Vector3 palm = (hand - bones[rightArm].position) * .15f;
        moleKatana.SetPositionAndRotation(hand + palm, Quaternion.FromToRotation(Vector3.up, direction));
    }

    Vector3 KatanaOutside(Vector3 motion, Vector3 outward, float minimum)
    {
        Vector3 n = motion.normalized;
        if (Vector3.Dot(n, outward) >= minimum) return n;
        Vector3 tangent = Vector3.ProjectOnPlane(n, outward);
        if (tangent.sqrMagnitude < .0001f)
            tangent = Vector3.ProjectOnPlane(player.transform.forward, outward);
        return tangent.normalized * Mathf.Sqrt(1f - minimum * minimum) + outward * minimum;
    }

    void AddKatanaPart(string label, float offset, Vector3 size, Color tint)
    {
        var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = label;
        part.GetComponent<Collider>().enabled = false;
        part.transform.SetParent(moleKatana, false);
        part.transform.localPosition = Vector3.up * offset;
        part.transform.localScale = size;
        var colors = new MaterialPropertyBlock();
        colors.SetColor("_Color", tint);
        colors.SetColor("_BaseColor", tint);
        part.GetComponent<Renderer>().SetPropertyBlock(colors);
    }

    void HideCycloneHero()
    {
        if (moleKatana) moleKatana.gameObject.SetActive(false);
        if (hidingMole && skin) skin.forceRenderingOff = false;
        hidingMole = false;
        cycloneMotion = null;
        if (cycloneHero && cycloneHero.gameObject.activeSelf) cycloneHero.gameObject.SetActive(false);
    }

    void OnDisable() { CycloneStage = false; HideCycloneHero(); }

    void ShowHeldTool(HaystackDirector pile, HayTool tool, bool workshopTool, bool powered)
    {
        Transform visible = null;
        if (hidingMole && skin) skin.forceRenderingOff = false;
#if UNITY_EDITOR
        if (KayKnightTrial.Visible(player)){
            HideCycloneHero();skin.forceRenderingOff=true;
            foreach(var item in heldModels.Values) if(item)item.gameObject.SetActive(false);
            return;
        }
        if (EquipmentFieldTrial.Armed(player))
        {
            HideCycloneHero();
            foreach (var item in heldModels.Values) if (item) item.gameObject.SetActive(false);
            rightArmBeforeTool = bones[rightArm].localRotation;
            leftArmBeforeTool = bones[leftArm].localRotation;
            toolPoseApplied = true;
            var aim = player.ViewCamera.transform.rotation;
            beforeGun ??= new Pose[bones.Length];
            for(int i=0;i<bones.Length;i++) beforeGun[i]=new Pose(bones[i].localPosition,bones[i].localRotation);
            gunPoseApplied=true;
            bool sampled = EquipmentFieldTrial.KayPose(out var r, out var l);
            if(sampled)EquipmentFieldTrial.DriveBody(anchor,bones,rest,state=="Run");
            PrepareElbows();
            bones[1].position-=aim*Vector3.forward*EquipmentFieldTrial.Recoil*.65f;
            EquipmentFieldTrial.PlaceAtShoulder(bones[rightArm].position,bones[leftArm].position,aim);
            SolveGunArm(1,rightArm,rightPaw,EquipmentFieldTrial.GripPoint,aim*(Vector3.right+Vector3.down+(sampled?r*.25f:Vector3.zero)));
            SolveGunArm(0,leftArm,leftPaw,EquipmentFieldTrial.SupportPoint,aim*(Vector3.left+Vector3.down+(sampled?l*.25f:Vector3.zero)));
            if(sampled)EquipmentFieldTrial.DriveWrists(anchor,bones);
            EquipmentFieldTrial.LeftError=Vector3.Distance(bones[leftPaw].position,EquipmentFieldTrial.SupportPoint);
            return;
        }
#endif
        bool canShow = workshopTool && !RecoveryDrawPrize.HoldingBomb(player) && !riding && !player.IsCollapsed && !player.IsRagdollActive &&
            !RecoveryMeteorLasso.SuppressesSceneRendering && !RecoveryStrawAscension.HideHud &&
            !RecoveryHayVacuum.CameraTarget && skin.enabled && !skin.forceRenderingOff;
        bool wasSamurai = hidingMole;
        bool katana = workshopTool && tool == HayTool.Katana && !(pile && pile.GiftPausedKatana);
        bool cyclone = katana || (workshopTool && tool == HayTool.BaleLauncher) ||
            (player.IsOwner && pile && pile.CyclonePrizeActive);
        // Camera-only gifts can hide tools without changing the player body.
        CycloneStage = cyclone;
        bool specialPose = giftBodyDepth > 0;
        bool samurai = cyclone && !specialPose && skin.enabled && !skin.forceRenderingOff && ShowCycloneHero(pile,powered,katana);
        if (!samurai) { katanaGroundTracked = false; HideCycloneHero(); }
        // Hero.fbx contains the original sword and its animated hand attachment.
        if (moleKatana) moleKatana.gameObject.SetActive(false);
        if (wasSamurai != hidingMole) RecoveryGiftSpawnSmoke.TransformSmoke(player.transform);
        if (canShow && !cyclone)
        {
            if (!heldModels.TryGetValue(tool,out visible))
            {
                visible = new GameObject("Held workshop " + tool).transform;
                visible.SetParent(player.transform,false);
                RecoveryFarmTools.Apply(visible,tool);
                visible.Find("Workshop model").localPosition = Vector3.zero;
                visible.localScale = Vector3.one * (tool == HayTool.Shovel ? 3.15f : 1.05f);
                heldModels.Add(tool,visible);
            }
            float phase = pile.ToolStrokePhase;
            float shovelPhase = tool == HayTool.Shovel ? ShovelDigTiming.Evaluate(phase) : phase;
            float kick = Mathf.Sin(Mathf.PI * Mathf.Clamp01(phase / .45f));
            Quaternion baseRotation = player.transform.rotation;
            Vector3 grip, support, armDirection;
            switch(tool){
                case HayTool.Bucket:
                    // Lower the rim into the pile, scoop forward, then lift the bail.
                    float bucketPhase = BucketDigTiming.Evaluate(phase);
                    float reach = Mathf.Sin(Mathf.PI * Mathf.Clamp01(bucketPhase / .58f));
                    float lift = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(.32f, 1f, bucketPhase));
                    grip = Vector3.up * .88f;
                    support = new Vector3(-.32f,.54f,0);
                    armDirection = new Vector3(-.17f,-.48f-.72f*reach+.94f*lift,.86f+.28f*reach);
                    visible.rotation = baseRotation * Quaternion.Euler(12f+64f*reach-24f*lift,0,9f*lift);
                    break;
                case HayTool.Shovel:
                    if (shovelHit != pile.ShovelHitSequence) {
                        shovelHit=pile.ShovelHitSequence;
                        carryingStroke=true;
                        shovelReleased=false;
                    }
                    float t = shovelPhase;
                    float plant = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .27f, t));
                    float pry = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.28f, .58f, t));
                    float toss = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.48f, .78f, t));
                    float active = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.79f, 1f, t));
                    grip = Vector3.up * 1.16f;
                    support = grip - Vector3.up * (.49f / 3f);
                    armDirection = new Vector3(-.35f + .72f*toss*active,
                        -.18f + (-.65f*plant + 1.23f*pry)*active,
                        .82f + (.65f*plant - .94f*pry)*active);
                    visible.rotation = baseRotation * Quaternion.Euler(
                        -80f + (23f*plant - 83f*pry)*active,
                        (-8f*plant + 74f*toss)*active, 65f*toss*active);
                    break;
                case HayTool.Blower:
                    grip = new Vector3(0,-.20f,-.09f);
                    support = new Vector3(-.12f,-.08f,.16f);
                    armDirection = Quaternion.Inverse(baseRotation)*player.ServerViewRotation*new Vector3(-.32f,-.14f,1f);
                    visible.rotation = player.ServerViewRotation;
                    break;
                default: // Laser: steady two-handed aim with a short recoil at discharge.
                    grip = new Vector3(0,-.20f,-.09f);
                    support = new Vector3(-.10f,-.08f,.12f);
                    armDirection = new Vector3(-.45f,.04f+.16f*kick,1f-.36f*kick);
                    visible.rotation = player.ServerViewRotation;
                    break;
            }
            rightArmBeforeTool = bones[rightArm].localRotation;
            leftArmBeforeTool = bones[leftArm].localRotation;
            toolPoseApplied = true;
            if (tool == HayTool.Shovel || tool == HayTool.Bucket) {
                Vector3 aim = player.ServerViewRotation * Vector3.forward;
                float pitch = -Mathf.Asin(Mathf.Clamp(aim.y,-1f,1f))*Mathf.Rad2Deg;
                var localPitch = Quaternion.AngleAxis(pitch,Vector3.right);
                armDirection = localPitch * armDirection;
                visible.rotation = Quaternion.AngleAxis(pitch,player.transform.right) * visible.rotation;
            }
            PointArm(rightArm,rightPaw,baseRotation * armDirection);
            if (tool == HayTool.Shovel && carryingStroke && shovelPhase < .55f) {
                Vector3 toHay=pile.ShovelContact-bones[rightPaw].position;
                float plantWeight=Mathf.SmoothStep(0,1,shovelPhase/.22f)*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.28f,.55f,shovelPhase)));
                if(toHay.sqrMagnitude>.01f)
                    visible.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(-visible.up,toHay),plantWeight)*visible.rotation;
            }
            visible.position = bones[rightPaw].position - visible.TransformVector(grip);
            if (tool == HayTool.BaleLauncher)
            {
                visible.localScale = Vector3.one * .68f;
                var forward = Vector3.ProjectOnPlane(player.ServerViewRotation * Vector3.forward, Vector3.up).normalized;
                if (forward.sqrMagnitude < .01f) forward = player.transform.forward;
                visible.rotation = Quaternion.LookRotation(forward);
                visible.position = player.ServerEyePosition + forward * .85f - Vector3.up * .76f;
                PointArm(rightArm,rightPaw,visible.TransformPoint(new Vector3(.23f,.3f,-.16f))-bones[rightArm].position);
                support = new Vector3(-.23f,.3f,-.16f);
            }
            PointArm(leftArm,leftPaw,visible.TransformPoint(support)-bones[leftArm].position);
            if(tool==HayTool.Shovel && carryingStroke){
                if(!loadedHay) {
                    loadedHay=MakeHayTuft();
                    loadedHay.SetParent(visible,false);
                    loadedHay.localPosition=new Vector3(0,.19f,-.012f);
                }
                loadedHay.gameObject.SetActive(shovelPhase>=.22f && !shovelReleased);
                if(shovelPhase>=.67f && !shovelReleased){
                    shovelReleased=true;
                    loadedHay.gameObject.SetActive(false);
                    var flying=Instantiate(loadedHay.gameObject,loadedHay.position,loadedHay.rotation);
                    flying.transform.localScale=loadedHay.lossyScale;
                    flying.SetActive(true);
                    var body=flying.AddComponent<Rigidbody>();
                    body.linearVelocity=player.transform.right*6.3f+Vector3.up*3.5f;
                    body.angularVelocity=player.transform.forward*8f;
                    Destroy(flying,.65f);
                }
                if(phase>=1f)carryingStroke=false;
            }
            if(tool==HayTool.Blower) ShowBlowerWind(visible, pile);
            if(tool==HayTool.Laser){
                if(!laserBeam){laserBeam=GiftCastArt.Line(visible,new Color(.08f,.90f,1f),.14f,2);laserBeam.useWorldSpace=true;}
                laserBeam.enabled=Time.time<pile.LaserUntil;
                if(laserBeam.enabled){laserBeam.SetPosition(0,visible.TransformPoint(Vector3.forward*.575f));laserBeam.SetPosition(1,pile.LaserEnd);}
            }
        }
        if (!visible || tool != HayTool.Shovel) {
            shovelHit=pile ? pile.ShovelHitSequence : 0;
            carryingStroke=false;
            if(loadedHay && loadedHay.gameObject.activeSelf)loadedHay.gameObject.SetActive(false);
        }
        if (pile && player.IsOwner && (tool==HayTool.BaleLauncher || tool==HayTool.GravityHarvester))
            pile.MatchHarvestView(visible);
        if (heldModel != visible) {
            if (heldModel) heldModel.gameObject.SetActive(false);
            heldModel = visible;
            if (heldModel) heldModel.gameObject.SetActive(true);
        }
    }
    // Run keys both legs around local X. Redirect the sampled swing without
    // rotating the player or restarting the gait when movement changes.
    void DirectStride(float cycle)
    {
        float side=strideDirection.x, forward=strideDirection.y;
        float blend=Mathf.Clamp01(1f-forward);
        if(blend<.0001f)return;
        Transform torso=bones[leftLeg].parent;
        torso.localRotation=Quaternion.Euler(-22f*blend,0f,-8f*side)*torso.localRotation;
        float lift=Mathf.Sin(cycle*2f*Mathf.PI)*.035f*blend;
        DirectLeg(bones[leftLeg],forward,side,-lift);
        DirectLeg(bones[rightLeg],forward,side,lift);
    }

    static void DirectLeg(Transform leg,float forward,float side,float lift)
    {
        float swing=Mathf.DeltaAngle(0f,leg.localEulerAngles.x);
        // Limit sideways swing to keep the short legs apart.
        leg.localRotation=Quaternion.Euler(swing*forward,0f,-swing*side*.42f);
        leg.localPosition+=Vector3.up*Mathf.Max(0f,lift);
    }

    // Cache before tools and gifts modify the skeleton. Interrupted fades start
    // from the last blended pose, even if the player taps movement repeatedly.
    float poseFadeSeconds = WalkFadeSeconds;
    void BlendWalkPose(float dt, string poseState)
    {
        bool raking = poseState == "Left rake" || poseState == "Right rake";
        if(riding || (!raking && state!="Idle" && state!="Run")){
            lastWalkState=null;
            return;
        }
        if(lastWalkPose==null){
            lastWalkPose=new Pose[bones.Length];
            fadeFrom=new Pose[bones.Length];
        }
        if(lastWalkState==null)fadeAge=WalkFadeSeconds;
        else if(lastWalkState!=poseState){
            poseFadeSeconds = raking ? .07f : (lastWalkState == "Left rake" || lastWalkState == "Right rake") ? .11f : WalkFadeSeconds;
            Array.Copy(lastWalkPose,fadeFrom,bones.Length);
            fadeAge=0f;
        }
        lastWalkState=poseState;
        float weight=Mathf.SmoothStep(0f,1f,fadeAge/poseFadeSeconds);
        for(int i=0;i<bones.Length;i++){
            Transform joint=bones[i];
            Pose pose=new Pose(joint.localPosition,joint.localRotation);
            if(weight<1f){
                pose.position=Vector3.Lerp(fadeFrom[i].position,pose.position,weight);
                pose.rotation=Quaternion.Slerp(fadeFrom[i].rotation,pose.rotation,weight);
                joint.SetLocalPositionAndRotation(pose.position,pose.rotation);
            }
            lastWalkPose[i]=pose;
        }
        fadeAge=Mathf.Min(poseFadeSeconds,fadeAge+dt);
    }

    int rightPaw,leftPaw;
    void Apply(string clip,float time,bool mirrored=false){
        // Clips only key translations on Root and Body. Restore the model's joint spacing
        // before adding animated and gift poses, including on the first rendered frame.
        for (int i = 0; i < bones.Length; i++)
            bones[i].localPosition = rest[i];
        foreach(var track in motions[clip].tracks){
            Vector4 v=track.Sample(time);
            if(track.kind==3){skin.SetBlendShapeWeight(0,v.x*100);skin.SetBlendShapeWeight(1,v.y*100);continue;}
            var bone=bones[mirrored?mirror[track.bone]:track.bone];
            if(mirrored){
                if(track.kind==1){v.y=-v.y;v.z=-v.z;}
                else if(track.kind==0)v.x=-v.x;
            }
            if(track.kind==1)bone.localRotation=Rotation(v);
            else if(track.kind==2)bone.localScale=(Vector3)v;
            else bone.localPosition=(Vector3)v;
        }
    }
}

internal sealed class SweepArmDisplay : MonoBehaviour
{
    sealed class Arm {
        internal Transform upper, paw;
        internal SkinnedMeshRenderer skin;
        internal Transform equipment;
        internal LineRenderer beam;
        internal HayTool equipped;
        internal Vector3 origin;
        internal int side, row, echo;
    }
    readonly List<Arm> arms = new List<Arm>();
    readonly List<Mesh> meshes = new List<Mesh>();
    readonly List<Material> ownedMaterials = new List<Material>();
    readonly LineRenderer[,] bolts = new LineRenderer[2,5];
    readonly Vector3[] path = new Vector3[8];
    readonly Transform[] hands = new Transform[2];
    readonly Vector3[] palmCenters = new Vector3[2];
    Transform rig;
    static readonly Color Left = new Color(.05f,.85f,1f);
    static readonly Color Right = new Color(1f,.56f,.06f);

    internal static SweepArmDisplay Create(Transform rig, Transform[] bones, Mesh body, Material[] palette,
        int muscle, int leftArm, int rightArm, int leftPaw, int rightPaw)
    {
        var root = new GameObject("Rapid Sweep extra arms and hand strikes");
        root.transform.SetParent(rig,false);
        var display = root.AddComponent<SweepArmDisplay>();
        display.rig=rig;
        var torso=Array.Find(bones,b=>b.name=="Body");
        var delta=new Vector3[body.vertexCount];
        body.GetBlendShapeFrameVertices(muscle,0,delta,null,null);
        var surface=body.vertices;
        for(int i=0;i<surface.Length;i++)surface[i]+=delta[i];
        display.BuildVeins(torso,body,surface,body.bindposes[Array.IndexOf(bones,torso)]);
        for(int side=0;side<2;side++){
            int upper=side==0?leftArm:rightArm, paw=side==0?leftPaw:rightPaw;
            display.hands[side]=bones[paw];
            var mesh=UnityEngine.Object.Instantiate(body);
            mesh.name="Rapid Sweep claw and upper arm";
            display.meshes.Add(mesh);
            var weights=body.boneWeights;
            Vector3 palmCenter=Vector3.zero;
            int palmVertices=0;
            foreach(int vertex in body.GetTriangles(10)){
                if(weights[vertex].boneIndex0!=paw)continue;
                palmCenter+=surface[vertex];palmVertices++;
            }
            if(palmVertices>0)display.palmCenters[side]=body.bindposes[paw].MultiplyPoint3x4(palmCenter/palmVertices);
            for(int group=0;group<mesh.subMeshCount;group++){
                var keep=new List<int>(); var tris=body.GetTriangles(group);
                for(int t=0;t<tris.Length;t+=3){
                    int joint=weights[tris[t]].boneIndex0;
                    if(joint!=upper && joint!=paw)continue;
                    keep.Add(tris[t]);keep.Add(tris[t+1]);keep.Add(tris[t+2]);
                }
                mesh.SetTriangles(keep,group);
            }
            Color hue=side==0?Left:Right;
            for(int echo=0;echo<3;echo++){
                var colors=(Material[])palette.Clone();
                colors[1]=colors[2]=colors[0];
                if(echo>0){
                    var ghost=new Material(GiftCastArt.Ink){color=new Color(hue.r,hue.g,hue.b,echo==1?.26f:.11f)};
                    display.ownedMaterials.Add(ghost);
                    for(int m=0;m<colors.Length;m++)colors[m]=ghost;
                }
                for(int row=0;row<2;row++)
                    display.BuildArm(bones,mesh,colors,muscle,upper,paw,side==0?-1:1,row,echo);
            }
            for(int line=0;line<5;line++){
                var bolt=display.Line(display.transform,line==0 || line>=3?hue:Color.white,line==0?.23f:line==1?.09f:line>=3?.075f:.045f,true);
                bolt.useWorldSpace=true;bolt.sortingOrder=40+line;
                display.bolts[side,line]=bolt;
            }
        }
        return display;
    }

    LineRenderer Line(Transform parent,Color color,float width,bool overlay)
    {
        var go=new GameObject(overlay?"Hand lightning":"Raised vein");
        go.transform.SetParent(parent,false);
        var line=go.AddComponent<LineRenderer>();
        line.useWorldSpace=false;
        line.sharedMaterial=GiftCastArt.Ink;
        if(overlay){
            var shader=Shader.Find("Hidden/Internal-Colored");
            if(shader){
                var mat=new Material(shader);
                mat.SetInt("_ZTest",(int)UnityEngine.Rendering.CompareFunction.Always);
                mat.SetInt("_ZWrite",0);mat.SetInt("_Cull",0);
                mat.SetInt("_SrcBlend",5);mat.SetInt("_DstBlend",10);
                mat.renderQueue=3100;ownedMaterials.Add(mat);line.sharedMaterial=mat;
            }
        }
        line.startColor=line.endColor=color;line.widthMultiplier=width;
        line.numCornerVertices=1;line.numCapVertices=2;
        return line;
    }

    void BuildArm(Transform[] bones, Mesh mesh, Material[] colors,int muscle,int upper,int paw,int side,int row,int echo)
    {
        var arm=new Arm{side=side,row=row,echo=echo};
        arm.upper=new GameObject("Extra shoulder").transform;
        arm.upper.SetParent(bones[upper].parent,false);
        arm.origin=new Vector3(side*(.32f+row*.065f),bones[upper].localPosition.y+.32f-row*.60f,-.075f);
        arm.paw=new GameObject("Extra paw").transform;
        arm.paw.SetParent(arm.upper,false);arm.paw.localPosition=bones[paw].localPosition;
        var joints=(Transform[])bones.Clone();joints[upper]=arm.upper;joints[paw]=arm.paw;
        var go=new GameObject(echo==0?"Raking arm":"Raking arm afterimage");
        go.transform.SetParent(transform,false);
        var skin=arm.skin=go.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=mesh;skin.sharedMaterials=colors;
        skin.bones=joints;skin.rootBone=arm.upper;skin.updateWhenOffscreen=true;
        skin.SetBlendShapeWeight(muscle,75);
        skin.shadowCastingMode=echo==0?UnityEngine.Rendering.ShadowCastingMode.On:UnityEngine.Rendering.ShadowCastingMode.Off;
        arms.Add(arm);
    }

    void BuildVeins(Transform torso,Mesh source,Vector3[] vertices,Matrix4x4 bind)
    {
        var triangles=source.triangles;
        for(int side=-1;side<=1;side+=2)
            for(int branch=0;branch<(side<0?3:2);branch++){
                var line=Line(torso,new Color(.042f,.079f,.071f),.054f,false);

                line.widthCurve=AnimationCurve.Linear(0,1,1,.27f);
                line.positionCount=6;
                for(int k=0;k<6;k++){
                    float u=k/5f;
                    float angle=side*(branch==0?.38f+u*.63f:branch==1?.63f-u*.34f:.82f+u*.58f);
                    float y=branch==0?.32f+.21f*u:branch==1?.41f+.075f*u:.465f+.05f*u;
                    if(side>0){ y-=.035f+.022f*u; angle+=.19f-.28f*u*u; }
                    angle+=side*.075f*Mathf.Sin(k*1.6f+branch+side);
                    Vector3 dir=new Vector3(Mathf.Sin(angle),0,-Mathf.Cos(angle));
                    Vector3 center=Vector3.up*y;
                    float radius=0;
                    for(int t=0;t<triangles.Length;t+=3){
                        var a=vertices[triangles[t]];var e1=vertices[triangles[t+1]]-a;var e2=vertices[triangles[t+2]]-a;
                        var cross=Vector3.Cross(dir,e2);float det=Vector3.Dot(e1,cross);
                        if(Mathf.Abs(det)<.000001f)continue;
                        var diff=center-a;float v=Vector3.Dot(diff,cross)/det;
                        var q=Vector3.Cross(diff,e1);float w=Vector3.Dot(dir,q)/det;
                        if(v<0 || w<0 || v+w>1)continue;
                        radius=Mathf.Max(radius,Vector3.Dot(e2,q)/det);
                    }
                    line.SetPosition(k,bind.MultiplyPoint3x4(center+dir*(radius+.009f)));
                }

                veinLines.Add(line);
            }
    }
    readonly List<LineRenderer> veinLines=new List<LineRenderer>();

    void Equip(Arm arm,Transform template,HayTool tool)
    {
        if (arm.equipment && arm.equipped == tool && template) return;
        if (arm.equipment) {
            arm.equipment.gameObject.SetActive(false);
            Destroy(arm.equipment.gameObject);
            arm.equipment=null;
            arm.beam=null;
        }
        if (!template) return;
        arm.equipment=Instantiate(template.Find("Workshop model"),transform,false);
        arm.equipment.name="Sweep grip "+tool;
        arm.equipped=tool;
        if(tool==HayTool.Laser){
            arm.beam=GiftCastArt.Line(arm.equipment,new Color(.08f,.90f,1f),.065f,2);
            arm.beam.useWorldSpace=true;
        }
    }

    bool goldArms;
    MaterialPropertyBlock armPalette;

    void Awake()
    {
        armPalette = new MaterialPropertyBlock();
    }

    internal void Show(bool active,float elapsed,Transform template,HayTool tool,Transform owner,HaystackDirector pile,bool gold)
    {
        if(gameObject.activeSelf!=active){
            gameObject.SetActive(active);
            foreach(var line in veinLines)line.enabled=active;
        }
        if(!active)return;
        if (goldArms != gold)
        {
            goldArms = gold;
            foreach (var arm in arms)
            {
                if (arm.echo != 0) continue;
                for (int stripe = 0; stripe < 3; stripe++)
                {
                    armPalette.Clear();
                    if (gold) armPalette.SetColor("_BaseColor", NativeMolePlayer.SweepGoldFur);
                    arm.skin.SetPropertyBlock(armPalette, stripe);
                }
            }
        }
        foreach(var arm in arms){
            float phase=2*Mathf.PI*(elapsed/.40f + arm.row*.36f+(arm.side<0?.5f:0)-arm.echo*.095f);
            float reach=Mathf.Sin(phase), lift=Mathf.Cos(phase);
            arm.upper.localPosition=arm.origin+new Vector3(arm.side*(.075f+.045f*lift),.06f*lift,.17f*reach);
            Vector3 aim=new Vector3(arm.side*(.28f+.11f*lift),-.13f+.18f*lift,.20f+.31f*reach);
            arm.upper.localRotation=Quaternion.FromToRotation(arm.paw.localPosition,aim);
            arm.upper.localScale=Vector3.one*(1.16f*Mathf.SmoothStep(.06f,1f,elapsed/.14f));
            arm.paw.localRotation=Quaternion.Euler(15*reach,0,arm.side*15*lift);
            if(arm.echo!=0) continue;
            Equip(arm,template,tool);
            if(!arm.equipment) continue;
            var model=arm.equipment;
            float gripScale=template.lossyScale.x * (tool==HayTool.Shovel ? 1.35f : tool==HayTool.Bucket ? 1.8f : 2.4f);
            float scale=gripScale * template.Find("Workshop model").localScale.x;
            model.localScale=Vector3.one*(scale/transform.lossyScale.x);
            float pitch=tool==HayTool.Shovel ? -75f+24f*lift : tool==HayTool.Bucket ? 18f+32f*lift : -5f*lift;
            model.rotation=owner.rotation*Quaternion.Euler(pitch,arm.side*(40f+10f*reach),arm.side*6f*lift);
            Vector3 grip=tool==HayTool.Shovel ? Vector3.up*1.16f : tool==HayTool.Bucket ? Vector3.up*.88f : new Vector3(0,-.20f,-.09f);
            Vector3 palm=arm.paw.TransformPoint(palmCenters[arm.side<0?0:1]);
            model.position=palm-model.rotation*(grip*gripScale);
            if(arm.beam){
                arm.beam.enabled=pile && Time.time<pile.LaserUntil;
                if(arm.beam.enabled){
                    arm.beam.SetPosition(0,model.position+model.forward*(.575f*gripScale));
                    arm.beam.SetPosition(1,pile.LaserEnd);
                }
            }
        }
        int stroke=Mathf.FloorToInt(elapsed/.20f);
        float beat=Mathf.Repeat(elapsed,.20f);
        for(int side=0;side<2;side++){
            float flash=Mathf.Repeat(beat,.10f);
            bool on=side==stroke%2 && flash<.091f;
            for(int l=0;l<5;l++)bolts[side,l].enabled=on;
            if(!on)continue;
            Vector3 end=hands[side].TransformPoint(palmCenters[side]);
            // Strike the outermost same-side palm so the other arms cannot hide the contact.
            foreach(var arm in arms){
                if(arm.echo!=0 || arm.side!=(side==0?-1:1))continue;
                Vector3 palm=arm.paw.TransformPoint(palmCenters[side]);
                if(Vector3.Dot(palm-end,rig.right)*arm.side>0)end=palm;
            }
            Vector3 lateral=rig.right*(side==0?-1:1);
            for(int j=0;j<path.Length;j++){
                float u=j/(float)(path.Length-1);
                float kink=j==0 || j==path.Length-1?0:Mathf.Sin(j*2.7f+stroke*2+(beat>=.1f?2.2f:0f))*.28f;
                path[j]=end+Vector3.up*(3.3f*u)+lateral*(1.10f*u+kink);
            }
            for(int l=0;l<2;l++){
                bolts[side,l].positionCount=path.Length;bolts[side,l].SetPositions(path);
            }
            for(int fork=0;fork<2;fork++){
                var branch=bolts[side,3+fork];
                Vector3 junction=path[2+fork];
                Vector3 spread=lateral*(fork==0?.72f:-.62f);
                branch.positionCount=4;
                branch.SetPosition(0,junction);
                branch.SetPosition(1,junction+spread*.55f+Vector3.up*.36f);
                branch.SetPosition(2,junction+spread*.38f+Vector3.up*.54f);
                branch.SetPosition(3,junction+spread+Vector3.up*(beat<.1f?.94f:1.24f));
            }
            var ring=bolts[side,2];ring.positionCount=13;
            for(int j=0;j<13;j++){
                float a=j*Mathf.PI/6;
                ring.SetPosition(j,end+(.13f+beat*.58f)*(rig.right*Mathf.Cos(a)+Vector3.up*Mathf.Sin(a)));
            }
        }
    }
    void OnDestroy(){
        foreach(var arm in arms)if(arm.upper)Destroy(arm.upper.gameObject);
        foreach(var line in veinLines)if(line)Destroy(line.gameObject);
        foreach(var mesh in meshes)Destroy(mesh);
        foreach(var material in ownedMaterials)Destroy(material);
    }
}


