using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;

internal static class GiftCastArt
{
    sealed class Part { internal Mesh Mesh; internal Material[] Materials; }
    static readonly Dictionary<string,Part> cache = new Dictionary<string,Part>();
    internal static string Folder => Path.Combine(RecoveryArt.PayloadPath,"GiftRevision");
    static Part LoadPart(string key)
    {
        if (!cache.TryGetValue(key,out var part) || !part.Mesh || Array.Exists(part.Materials, material => !material))
        {
            using var reader = new BinaryReader(File.OpenRead(Path.Combine(Folder,key+".mesh")));
            int count = reader.ReadInt32();
            var vertices = new Vector3[count]; var normals = new Vector3[count]; var uv = new Vector2[count];
            var groups = new Dictionary<Color32,List<int>>();
            for(int i=0;i<count;i++)
            {
                vertices[i]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                normals[i]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                uv[i]=new Vector2(reader.ReadSingle(),reader.ReadSingle());
                Color32 color=new Color32(reader.ReadByte(),reader.ReadByte(),reader.ReadByte(),reader.ReadByte());
                if(!groups.TryGetValue(color,out var indices)) groups[color]=indices=new List<int>();
                indices.Add(i);
            }
            var mesh=new Mesh{name=key,vertices=vertices,normals=normals,uv=uv,subMeshCount=groups.Count};
            var materials=new List<Material>();
            string path=Path.Combine(Folder,(key=="Sahur"?"Sahur-straw":key)+".png"); Texture2D texture=null;
            if(File.Exists(path)){texture=new Texture2D(2,2);texture.LoadImage(File.ReadAllBytes(path),true);}
            foreach(var entry in groups)
            {
                mesh.SetTriangles(entry.Value,materials.Count);
                var material=new Material(RecoveryArt.ToonSurfaceShader);
                material.color=entry.Key;
                if(texture){material.mainTexture=texture;if(material.HasProperty("_BaseMap"))material.SetTexture("_BaseMap",texture);}
                else if(material.HasProperty("_EmissionColor")){material.EnableKeyword("_EMISSION");material.SetColor("_EmissionColor",(Color)entry.Key*.16f);} material.SetFloat("_Smoothness",.18f);
                materials.Add(material);
            }
            cache[key]=part=new Part{Mesh=mesh,Materials=materials.ToArray()};
        }
        return part;
    }
    internal static void PrepareSahur()
    {
        var part = LoadPart("Sahur");
        SahurStrike.PreparePoses(part.Mesh);
    }
    internal static Transform Model(string key, Transform parent)
    {
        var part = LoadPart(key);
        var obj=new GameObject(key);
        obj.transform.SetParent(parent,false);
        if (key=="Sahur"){
            SahurStrike.PreparePoses(part.Mesh);
            var body=obj.AddComponent<SkinnedMeshRenderer>();
            body.sharedMesh=part.Mesh;
            body.sharedMaterials=part.Materials;
            body.localBounds=part.Mesh.bounds;
        } else {
            obj.AddComponent<MeshFilter>().sharedMesh=part.Mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterials=part.Materials;
        }
        return obj.transform;
    }
    internal static LineRenderer Line(Transform parent,Color color,float width,int count)
    {
        var root=new GameObject("Gift ribbon");root.transform.SetParent(parent,false);
        var line=root.AddComponent<LineRenderer>();line.useWorldSpace=false;line.positionCount=count;
        line.sharedMaterial=Ink;line.startColor=line.endColor=color;line.widthMultiplier=width;
        return line;
    }
    static Material ink;
    internal static Material Ink => ink ? ink : ink=new Material(Shader.Find("Sprites/Default"));
    internal static FlightRibbonAnchor Rainbow(Transform target, Vector3 launchDirection)
    {
        var holder=new GameObject("Rainbow flight path").AddComponent<FlightRibbonAnchor>();
        holder.Follow(target);
        for(int i=0;i<6;i++){
            var root=new GameObject("Yeet rainbow");root.transform.SetParent(holder.transform,false);
            root.transform.localPosition=Vector3.right*((i-2.5f)*.25f);
            var trail=root.AddComponent<TrailRenderer>();trail.sharedMaterial=Ink;
            trail.startColor=trail.endColor=Color.HSVToRGB(i*.135f,.92f,1);trail.startWidth=.38f;trail.endWidth=.14f;
            trail.time=60f;trail.minVertexDistance=.09f;trail.autodestruct=false;
            trail.AddPosition(root.transform.position - launchDirection * .8f);
            trail.AddPosition(root.transform.position);

        }
        return holder;
    }
}

internal sealed class FlightRibbonAnchor : MonoBehaviour
{
    Transform body;
    PhysicsPlayerController player;
    bool wasAirborne;
    readonly LineRenderer[] streaks = new LineRenderer[8];
    Vector3 previous;
    internal void BeginStreaks(PhysicsPlayerController owner)
    {
        player = owner;
        previous = transform.position;
        for(int i=0;i<streaks.Length;i++){
            var line=GiftCastArt.Line(transform,new Color(.82f,.96f,1f,.95f),.07f,2);
            line.startWidth=.07f;line.endWidth=.008f;
            streaks[i]=line;
        }
    }
    internal void Follow(Transform source){body=source;transform.position=body.position;}
    void LateUpdate(){
        if(body)transform.position=body.position;
        if(!body || !player){Destroy(gameObject);return;}
        if(!player.IsGrounded)wasAirborne=true;
        if(wasAirborne && player.IsGrounded && !player.IsCollapsed){Destroy(gameObject);return;}
        Vector3 delta=transform.position-previous;
        previous=transform.position;
        Vector3 axis=delta.sqrMagnitude>.00001f ? delta.normalized : Vector3.up;
        var right=Vector3.Cross(axis,Vector3.forward);
        if(right.sqrMagnitude<.001f)right=Vector3.Cross(axis,Vector3.right);
        right.Normalize();
        Vector3 up=Vector3.Cross(axis,right);
        for(int i=0;i<streaks.Length;i++){
            float a=i*2.39996f;
            float phase=Mathf.Repeat(Time.time*3f+i*.618f,1f);
            var edge=(right*Mathf.Cos(a)+up*Mathf.Sin(a))*(.56f+.22f*phase)-axis*(.2f+phase*.9f);
            streaks[i].SetPosition(0,edge);
            streaks[i].SetPosition(1,edge-axis*(.65f+Mathf.Min(2f,delta.magnitude/Mathf.Max(.001f,Time.deltaTime)*.065f)));
        }

    }
}

internal sealed class SahurStrike : MonoBehaviour
{
    static SahurStrike latest;
    internal System.Action OnHit;
    int generation;
    internal bool CanHit => owner && pile && pile == HaystackDirector.ActiveLocalDirector &&
        generation == pile.GiftPileGeneration && !pile.IsVictory && !pile.IsPileResetting && !CampaignVanHub.ResettingGiftWorld;
    Transform art; SkinnedMeshRenderer skin; int squash;
    HaystackDirector pile;
    PhysicsPlayerController owner;
    int sceneLayer, foregroundLayer;
    float age;
    Transform targetHead;
    internal Transform SenderAnchor { get; private set; }
    float hitAt;
    SkinnedMeshRenderer poseRenderer;
    static Vector3 restTip, aimDelta, strikeDelta;
    static Mesh giantClubMesh;
    static Vector3 giantStrikeTip;
    static Mesh crownMesh;

    static Mesh GiantClubMesh(Mesh source)
    {
        if (giantClubMesh) return giantClubMesh;
        // The authored Sahur mesh stores the club as the last connected component.
        const int clubStart = 17406;
        const int clubEnd = 18486;
        if (source.vertexCount != clubEnd) return source;
        giantClubMesh = Instantiate(source);
        giantClubMesh.name = "Sahur oversized club";
        giantClubMesh.ClearBlendShapes();
        var rest = source.vertices;
        var aim = Pose("Sahur-aim",rest.Length);
        var strike = Pose("Sahur-strike",rest.Length);
        var restGrip = Vector3.zero;
        var aimGrip = Vector3.zero;
        var strikeGrip = Vector3.zero;
        int gripCount = 0, tipIndex = clubStart;
        for (int i = clubStart; i < clubEnd; i++)
        {
            if (rest[i].z > rest[tipIndex].z) tipIndex = i;
            if (rest[i].z > -.32f) continue;
            restGrip += rest[i];
            aimGrip += aim[i];
            strikeGrip += strike[i];
            gripCount++;
        }
        restGrip /= gripCount;
        aimGrip /= gripCount;
        strikeGrip /= gripCount;
        const float clubScale = 5f;
        var guard = Quaternion.FromToRotation(rest[tipIndex]-restGrip,new Vector3(-.55f,.83f,-.32f));
        for (int i = clubStart; i < clubEnd; i++)
        {
            rest[i] = restGrip + guard*(rest[i]-restGrip)*clubScale;
            aim[i] = aimGrip + (aim[i]-aimGrip)*clubScale;
            strike[i] = strikeGrip + (strike[i]-strikeGrip)*clubScale;
        }
        giantStrikeTip = strike[tipIndex];
        var bounds = source.bounds;
        for (int i = 0; i < rest.Length; i++)
        {
            bounds.Encapsulate(rest[i]);
            bounds.Encapsulate(aim[i]);
            bounds.Encapsulate(strike[i]);
            aim[i] -= rest[i];
            strike[i] -= rest[i];
        }
        giantClubMesh.vertices = rest;
        giantClubMesh.AddBlendShapeFrame("Aim",100,aim,null,null);
        giantClubMesh.AddBlendShapeFrame("Strike",100,strike,null,null);
        giantClubMesh.bounds = bounds;
        AddSideSwings(giantClubMesh,giantStrikeTip);
        return giantClubMesh;
    }

    static void AddSideSwings(Mesh mesh,Vector3 tip)
    {
        if (mesh.blendShapeCount != 2 || mesh.vertexCount != 18486) return;
        var rest = mesh.vertices;
        var aim = new Vector3[rest.Length];
        var strike = new Vector3[rest.Length];
        mesh.GetBlendShapeFrameVertices(0,0,aim,null,null);
        mesh.GetBlendShapeFrameVertices(1,0,strike,null,null);
        var shoulder = new Vector3(-.22f,1.25f,-.28f);
        Vector3 reach = tip-shoulder;
        var bounds = mesh.bounds;
        for (int side = -1; side <= 1; side += 2)
        {
            var turn = Quaternion.AngleAxis(73f*side,reach);
            var sideAim = new Vector3[rest.Length];
            var sideStrike = new Vector3[rest.Length];
            System.Array.Copy(aim,sideAim,aim.Length);
            System.Array.Copy(strike,sideStrike,strike.Length);
            for (int i = 5694; i < 8580; i++) RotatePart(i);
            for (int i = 17406; i < rest.Length; i++) RotatePart(i);
            mesh.AddBlendShapeFrame(side < 0 ? "Left windup" : "Right windup",100,sideAim,null,null);
            mesh.AddBlendShapeFrame(side < 0 ? "Left strike" : "Right strike",100,sideStrike,null,null);

            void RotatePart(int i)
            {
                float blend = i >= 17406 ? 1f : Mathf.SmoothStep(0,1,Mathf.InverseLerp(.02f,.28f,Vector3.Distance(rest[i],shoulder)));
                var aimed = rest[i]+aim[i];
                var swung = rest[i]+strike[i];
                aimed = Vector3.Lerp(aimed,shoulder+turn*(aimed-shoulder),blend);
                swung = Vector3.Lerp(swung,shoulder+turn*(swung-shoulder),blend);
                sideAim[i] = aimed-rest[i];
                sideStrike[i] = swung-rest[i];
                bounds.Encapsulate(aimed);
                bounds.Encapsulate(swung);
            }
        }
        mesh.bounds = bounds;
    }

    void AddCrown()
    {
        if (!crownMesh)
        {
            const int segments = 24;
            var vertices = new Vector3[segments * 3];
            var colors = new Color[vertices.Length];
            var indices = new List<int>(segments * 24);
            for (int i = 0; i < segments; i++)
            {
                float angle = i * 2f * Mathf.PI / segments;
                var radial = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                bool point = i % 4 == 0;
                int start = i * 3;
                vertices[start] = radial * .195f;
                vertices[start+1] = radial * .202f + Vector3.up * .062f;
                vertices[start+2] = radial * (point ? .237f : .202f) + Vector3.up * (point ? .255f : .101f);
                colors[start] = new Color(.58f,.23f,.025f);
                colors[start+1] = new Color(1f,.66f,.075f);
                colors[start+2] = point ? new Color(1f,.95f,.53f) : new Color(.91f,.42f,.042f);
                for (int row = 0; row < 2; row++)
                {
                    int a = start + row, b = (start + 3 + row) % vertices.Length;
                    indices.AddRange(new[] {a,b,b+1,a,b+1,a+1,b+1,b,a,a+1,b+1,a});
                }
            }
            crownMesh = new Mesh {name="Sahur king crown",vertices=vertices,colors=colors,triangles=indices.ToArray()};
            crownMesh.RecalculateBounds();
        }
        var crown = new GameObject("Golden crown");
        crown.layer = art.gameObject.layer;
        crown.transform.SetParent(art,false);
        crown.transform.localPosition = new Vector3(.0125f,1.78f,-.24f);
        crown.transform.localRotation = Quaternion.Euler(0,16f,-8f);
        crown.transform.localScale = new Vector3(1.10f,1.30f,1.10f);
        crown.AddComponent<MeshFilter>().sharedMesh = crownMesh;
        crown.AddComponent<MeshRenderer>().sharedMaterial = GiftCastArt.Ink;
        crownArt = crown.transform;
    }
    internal static void PreparePoses(Mesh mesh)
    {
        if (mesh.blendShapeCount>=2) return;
        var rest=mesh.vertices;
        var aim=Pose("Sahur-aim",rest.Length);
        var strike=Pose("Sahur-strike",rest.Length);
        var bounds=mesh.bounds;
        int tip=0;
        float maxTravel=-1;
        for(int i=0;i<rest.Length;i++){
            float travel=(strike[i]-aim[i]).sqrMagnitude;
            if(travel>maxTravel){tip=i;maxTravel=travel;}
            bounds.Encapsulate(aim[i]);
            bounds.Encapsulate(strike[i]);
            aim[i]-=rest[i];
            strike[i]-=rest[i];
        }
        mesh.AddBlendShapeFrame("Aim",100,aim,null,null);
        mesh.AddBlendShapeFrame("Strike",100,strike,null,null);
        mesh.bounds=bounds;
        restTip=rest[tip]; aimDelta=aim[tip]; strikeDelta=strike[tip];
    }
    static Vector3[] Pose(string key,int count){
        using var input=new BinaryReader(File.OpenRead(Path.Combine(GiftCastArt.Folder,key+".pose")));
        var result=new Vector3[count];for(int i=0;i<count;i++)result[i]=new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
        return result;
    }
    const int KingLanes = 7, KingCenter = 3;
    const float DrumLead = .32f;
    // Transients measured from the supplied recording. The last beat is the finisher.
    static readonly float[] DrumBeats = {
        .07f,.175f,.345f,.49f,.635f,.79f,.945f,1.115f,1.26f,1.41f,1.565f,1.715f,1.87f,2.03f,2.19f,2.34f,
        2.495f,2.645f,2.8f,2.945f,3.1f,3.265f,3.415f,3.59f,3.72f,3.87f,4.04f,4.185f,4.345f,4.5f,4.66f
    };
    static readonly int[] DrumActors = {
        0,1,2,3,4,5,6,5,4,3,2,1,0,2,4,6,1,3,5,0,6,4,2,
        3,1,5,0,6,2,4
    };
    static readonly int[][] KingNoteIndices = BuildKingNoteIndices();
    static readonly float[] KingAngles = { -64f,-43f,-22f,0f,22f,43f,64f };
    static readonly float[] HeavyAngles = { 27f,-52f,-16f,57f };
    static readonly float[] HeavyHitTimes = { .34f,.66f,.98f,1.67f };

    static int[][] BuildKingNoteIndices()
    {
        var indices = new int[KingLanes][];
        for (int actor = 0; actor < indices.Length; actor++)
        {
            var events = new List<int>();
            for (int i = 0; i < DrumActors.Length; i++)
                if (DrumActors[i] == actor) events.Add(i);
            indices[actor] = events.ToArray();
        }
        return indices;
    }

    int KingNoteCount => KingNoteIndices[lane].Length;
    float KingFinalHit => DrumLead + DrumBeats[DrumBeats.Length-1];
    double drumStart = double.NaN;
    bool UseAudioClock => !(RecoveryIsolation.ReviewRun && Time.captureDeltaTime > 0f);
    float DrumAge
    {
        get
        {
            var leader = leaderStrike ? leaderStrike : this;
            return leader.UseAudioClock && !double.IsNaN(leader.drumStart)
                ? (float)(AudioSettings.dspTime-leader.drumStart)+DrumLead : leader.age;
        }
    }
    int tier, hits, lane;
    SahurStrike leaderStrike;
    Vector3 launchOrigin;
    float launchAt, maxFlightDistance, maxFlightHeight;
    float side;
    Transform crownArt;
    SahurKingCharge charge;
    bool chargeStarted;
    internal const uint PlayerForegroundBit = 1u << 31;
    static readonly Dictionary<SkinnedMeshRenderer,uint> OriginalPlayerRenderingLayers =
        new Dictionary<SkinnedMeshRenderer,uint>();
    static readonly List<SahurStrike> ComboLeaders = new List<SahurStrike>();
    readonly List<SahurStrike> groundTeam = new List<SahurStrike>();

    internal static bool TryGetForegroundPlayer(PhysicsPlayerController player,out SkinnedMeshRenderer body)
    {
        foreach (var combo in ComboLeaders)
        {
            if (combo && combo.enabled && combo.owner == player && combo.CanHit && combo.skin)
            {
                body = combo.skin;
                return true;
            }
        }
        body = null;
        return false;
    }
    float kingSquash;
    internal float Duration => tier == 100 ? 6.62f : tier == 50 ? 2.87f : tier == 10 ? 2.02f : 1.08f;

    internal void Begin(PhysicsPlayerController player, int count = 1, SahurStrike leader = null, int laneIndex = 0)
    {
        tier = count;
        lane = tier == 100 && !leader ? KingCenter : laneIndex;
        leaderStrike = leader;
        owner = player;
        pile = HaystackDirector.ActiveLocalDirector;
        generation = pile ? pile.GiftPileGeneration : -1;
        float playerSurface = pile ? pile.GiftHaySurfaceY(player.transform.position) : float.NegativeInfinity;
        bool insideHay = playerSurface > player.transform.position.y + .15f;
        // Inside the pile the follow camera is much closer; keep either entrance in shot.
        float angle = insideHay ? UnityEngine.Random.Range(23f, 36f) : UnityEngine.Random.Range(62f, 108f);
        side = leader ? leader.side : UnityEngine.Random.value < .5f ? -1f : 1f;
        if (tier == 100)
        {
            Camera view = player.ViewCamera;
            side = view && Vector3.Dot(view.transform.right,player.transform.right) < 0 ? -1f : 1f;
        }
        float theta = tier == 10 ? (lane - 1) * (insideHay ? 26f : 51f) * side :
            tier == 50 ? HeavyAngles[lane] * side : tier == 100 ? KingAngles[lane] * side : angle * side;
        if (tier == 100 && insideHay) theta *= .72f;
        Vector3 direction=Quaternion.AngleAxis(theta,Vector3.up)*player.transform.forward;
        Vector3 point=player.transform.position+direction*1.05f;
        if(TerrainSandService.TryGetTerrainHeight(point,out float ground))point.y=ground;
        if (pile && player.TryGetComponent<CapsuleCollider>(out var body))
            point.y = Mathf.Max(point.y, Mathf.Min(body.bounds.min.y, playerSurface));
        transform.SetPositionAndRotation(point,Quaternion.LookRotation(-direction));
        transform.SetParent(player.transform,true);
        art=GiftCastArt.Model("Sahur",transform);
        sceneLayer = art.gameObject.layer;
        foregroundLayer = LayerMask.NameToLayer("OwnerFirstPerson");
        if (!leader) latest=this;
        if (!leader)
        {
            RecoveryGiftSound.StartSahur(point,tier == 100 ? 0f : .85f);
            if (tier == 100 && UseAudioClock)
                drumStart = RecoveryGiftSound.StartSahurDrum(transform,DrumLead);
            if (RecoveryIsolation.ReviewRun)
                Debug.Log($"[SahurComboCue] x{tier} frame={Time.frameCount}");
        }
        poseRenderer=art.GetComponent<SkinnedMeshRenderer>();
        if (tier == 50)
        {
            poseRenderer.sharedMesh = GiantClubMesh(poseRenderer.sharedMesh);
            poseRenderer.localBounds = poseRenderer.sharedMesh.bounds;
        }
        if (tier > 1 && foregroundLayer >= 0)
        {
            art.gameObject.layer = foregroundLayer;
            if (RecoveryIsolation.ReviewRun)
                Debug.Log($"[SahurForeground] x{tier} lane={lane+1} layer={LayerMask.LayerToName(art.gameObject.layer)}");
        }
        if (tier >= 50)
        {
            AddSideSwings(poseRenderer.sharedMesh,restTip+strikeDelta);
            poseRenderer.localBounds = poseRenderer.sharedMesh.bounds;
        }
        if (tier == 100 && !leader)
        {
            AddCrown();
            charge = new SahurKingCharge(art);
        }
        var mole=player.GetComponentInChildren<NativeMolePlayer>();
        if(mole) targetHead=mole.BeeHead;
        SenderAnchor=new GameObject("Sahur sender card anchor").transform;
        SenderAnchor.SetParent(transform,false);
        UpdateSenderAnchor();
        if(targetHead) {
            var crown=targetHead.position+Vector3.up*.24f;
            float reach=2f*(restTip+strikeDelta).magnitude;
            if (tier == 10) reach *= .72f;
            if (tier == 50) reach *= 1.07f;
            if (tier == 100 && leader) reach *= lane%2 == 0 ? .78f : .92f;
            float height=crown.y-point.y;
            float distance=Mathf.Sqrt(Mathf.Max(.1f,reach*reach-height*height));
            transform.position=new Vector3(crown.x,point.y,crown.z)+direction*distance;
        }
        foreach(var candidate in mole ? new[]{mole.GetComponent<SkinnedMeshRenderer>()} : player.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
            if(!candidate.sharedMesh)continue;squash=candidate.sharedMesh.GetBlendShapeIndex("Gift head squash");
            if(squash>=0){skin=candidate;break;}
        }
        if (tier > 1 && !leader)
        {
            ComboLeaders.Add(this);
            if (skin && !OriginalPlayerRenderingLayers.ContainsKey(skin))
            {
                OriginalPlayerRenderingLayers.Add(skin,skin.renderingLayerMask);
                skin.renderingLayerMask |= PlayerForegroundBit;
            }
            int groupSize = tier == 10 ? 3 : tier == 50 ? 4 : KingLanes;
            for (int i = 0; i < groupSize; i++)
            {
                if (i == lane) continue;
                var attacker = new GameObject("Sahur group attacker").AddComponent<SahurStrike>();
                attacker.Begin(player,tier,this,i);
                if (tier == 50) groundTeam.Add(attacker);
            }
        }
    }
    void UpdateSenderAnchor()
    {
        // Crown of the straw character in the authored rest mesh, excluding the club.
        Vector3 anchor = new Vector3(.0125f,1.85f,-.2225f);
        if (tier == 100) anchor.y = 1.38f;
        SenderAnchor.position = art.TransformPoint(anchor) + Vector3.up * .08f;
    }
    void LateUpdate()
    {
        UpdateSenderAnchor();
        if (!pile || !owner || !art || foregroundLayer < 0) return;
        // The foreground pass keeps the animated mesh's own depth and original materials.
        Vector3 feet = art.position;
        float cover = Mathf.Max(pile.GiftHaySurfaceY(feet), pile.GiftHaySurfaceY(owner.transform.position)) - feet.y;
        bool buried = tier > 1 || cover > (art.gameObject.layer == foregroundLayer ? .04f : .15f);
        art.gameObject.layer = buried ? foregroundLayer : sceneLayer;
        if (crownArt) crownArt.gameObject.layer = art.gameObject.layer;
        charge?.SetLayer(art.gameObject.layer);
    }
    bool hit;
    void Update()
    {
        age+=Time.deltaTime;
        if (!CanHit) { Destroy(gameObject); return; }
        if (tier > 1) { UpdateCombo(); return; }
        float motion = age;
        float swing=Mathf.SmoothStep(-24f,46f,Mathf.InverseLerp(.24f,.39f,motion));
        swing=Mathf.Lerp(swing,0,Mathf.InverseLerp(.42f,.78f,age));
        art.localRotation=Quaternion.Euler(swing*.46f,0,0);
        float aimWeight, strikeWeight;
        if (!hit && motion < .30f) {
            aimWeight=Mathf.SmoothStep(0,1,motion/.27f); strikeWeight=0;
        } else if (!hit) {
            strikeWeight=Mathf.SmoothStep(0,1,(motion-.30f)/.045f); aimWeight=1-strikeWeight;
        } else if(age-hitAt < .11f) {
            aimWeight=.78f*(1-Mathf.Pow(1-Mathf.Clamp01((age-hitAt)/.11f),2));
            strikeWeight=1-aimWeight;
        } else {
            float remaining=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.11f,.39f,age-hitAt));
            aimWeight=.78f*remaining; strikeWeight=.22f*remaining;
        }
        poseRenderer.SetBlendShapeWeight(0,100*aimWeight);
        poseRenderer.SetBlendShapeWeight(1,100*strikeWeight);
        Vector3 tip=restTip+aimDelta*aimWeight+strikeDelta*strikeWeight;
        art.localScale=2*Vector3.one*Mathf.Min(Mathf.Clamp01(age/.12f),1-Mathf.InverseLerp(.85f,1.08f,motion));
        if (motion >= 1.08f && art.gameObject.activeSelf) art.gameObject.SetActive(false);
        if(targetHead) {
            Vector3 crown=targetHead.position+Vector3.up*.24f;
            Vector3 aim=transform.InverseTransformDirection(crown-art.position);
            Quaternion impact=Quaternion.FromToRotation((restTip+strikeDelta),aim);
            art.localRotation=Quaternion.Slerp(art.localRotation,impact,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.23f,.345f,motion)));
            if(!hit && motion>=.345f) Debug.Log($"[SahurImpact] contact frame={Time.frameCount} tipDistance={Vector3.Distance(art.TransformPoint(tip),crown):F3}");
        }
        if (!hit && motion >= .345f)
        {
            hit = true;
            hitAt = age;
            if (RecoveryIsolation.ReviewRun)
                Debug.Log($"[SahurImpact] contact frame={Time.frameCount} x1 lane=1 hit=1");
            BeeHeadBurst.Play(art.TransformPoint(tip),.64f,targetHead ? targetHead : transform.parent);
            SahurImpactFeedback.Play(transform.parent,skin);
            if (latest == this) RecoveryGiftSound.SahurImpact(transform.position);
            OnHit?.Invoke();
            OnHit = null;
        }
        if(skin && hit && latest==this)skin.SetBlendShapeWeight(squash,100*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.018f,.115f,age-hitAt))));
        if(age>=Duration)Destroy(gameObject);
    }

    float ContactTime(int index)
    {
        if (tier == 10) return .36f + lane * .079f + index * .31f;
        if (tier == 50) return HeavyHitTimes[lane == 0 ? 3 : lane-1];
        if (index >= KingNoteCount) return KingFinalHit;
        int beat = KingNoteIndices[lane][index];
        return DrumLead + DrumBeats[beat];
    }

    void UpdateCombo()
    {
        int count = tier == 10 ? 5 : tier == 50 ? 1 : KingNoteCount+(lane == KingCenter ? 1 : 0);
        bool charging = tier == 100 && lane == KingCenter && hits == KingNoteCount;
        bool heavyWindup = tier == 50 && lane == 0 && hits == 0;
        float motionAge = tier == 100 ? DrumAge : age;
        float next = hits < count ? ContactTime(hits) : float.PositiveInfinity;
        float aimLength = charging ? 1.04f : heavyWindup ? .53f : tier == 100 ? .24f : .20f;
        float swingLength = tier == 100 && !charging ? .085f : .095f;
        float aim = Mathf.SmoothStep(0,1,Mathf.InverseLerp(next-aimLength,next-swingLength,motionAge));
        if (charging) aim = Mathf.SmoothStep(0,1,Mathf.InverseLerp(next-aimLength,next-aimLength+.25f,motionAge));
        float strike = Mathf.SmoothStep(0,1,Mathf.InverseLerp(next-swingLength,next,motionAge));
        float recoil = hits == 0 ? 0 : 1 - Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,tier == 100 ? .064f : .18f,motionAge-ContactTime(hits-1)));
        strike = Mathf.Max(strike,recoil * .75f);
        int Pose(int index) => tier == 10 ? 0 : ((index+lane)%3)*2;
        int nextPose = charging || heavyWindup ? 0 : Pose(hits);
        int previousPose = hits == 0 || hits == count ? 0 : Pose(hits-1);
        int swingPose = recoil*.75f >= strike && recoil > 0 ? previousPose : nextPose;
        for (int i = 0; i < poseRenderer.sharedMesh.blendShapeCount; i++)
            poseRenderer.SetBlendShapeWeight(i,i == swingPose+1 ? 100*strike : i == nextPose ? 100*aim*(1-strike) : 0f);

        float entry = 1f - Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.23f,age));
        art.localPosition = new Vector3(.28f * side * entry,.28f * entry,-1.1f * entry);
        float size = tier == 10 ? 1.46f : tier == 50 ? 2f : leaderStrike ? 1.55f : 1.78f;
        art.localScale = Vector3.one * size * Mathf.Min(Mathf.Clamp01(age/.12f),
            1-Mathf.InverseLerp(Duration-.30f,Duration,age));
        Vector3 strikeTip = tier == 50 && giantClubMesh ? giantStrikeTip : restTip+strikeDelta;
        Vector3 contact = targetHead ? targetHead.position + Vector3.up*.24f : owner.transform.position + Vector3.up*1.6f;
        Quaternion aimAtPlayer = Quaternion.FromToRotation(strikeTip,transform.InverseTransformDirection(contact-art.position));
        art.localRotation = Quaternion.Slerp(Quaternion.Euler(-13f*aim,0,0),aimAtPlayer,strike);
        if (charge != null && charging && motionAge >= next-aimLength)
        {
            Vector3 raisedTip = art.TransformPoint(restTip + aimDelta*aim*(1-strike) + strikeDelta*strike);
            if (!chargeStarted)
            {
                chargeStarted = true;
                RecoveryGiftSound.Play("sahur-charge",raisedTip,volume:.72f);
                if (RecoveryIsolation.ReviewRun) Debug.Log($"[SahurCharge] frame={Time.frameCount}");
            }
            charge.Draw(raisedTip,owner.ViewCamera,Mathf.InverseLerp(next-aimLength,next,motionAge));
        }
        while (hits < count && motionAge >= ContactTime(hits))
        {
            hits++;
            bool final = tier == 100 && lane == KingCenter && hits == count;
            bool heavy = tier == 50 && lane == 0;
            int strikeIndex = tier != 100 ? 0 : final ? DrumActors.Length : KingNoteIndices[lane][hits-1];
            if (RecoveryIsolation.ReviewRun)
                Debug.Log($"[SahurImpact] contact frame={Time.frameCount} x{tier} lane={lane+1} hit={hits}");
            float intensity = tier == 100 ? Mathf.Lerp(1f,1.85f,strikeIndex/(float)DrumActors.Length) : 1f;
            if (final && owner.TryGetComponent<FarmBroadcastView>(out var broadcast))
                broadcast.PopStungHeadNow(2.4f,foregroundLayer);
            else
                BeeHeadBurst.Play(contact,tier == 50 ? (heavy ? 1.48f : .64f) : .64f * intensity,
                    (tier == 10 || tier == 100 && !final) ? targetHead : null,foregroundLayer);
            if (tier == 100)
            {
                var feedbackOwner = leaderStrike ? leaderStrike : this;
                feedbackOwner.kingSquash = final ? 0f : 100f*intensity;
                feedbackOwner.hitAt = feedbackOwner.age;
                SahurImpactFeedback.Play(owner.transform,skin,power:intensity,kingHit:true,finisher:final);
                if (RecoveryIsolation.ReviewRun)
                    Debug.Log($"[SahurDrumBeat] frame={Time.frameCount} lane={lane+1} beat={strikeIndex} target={DrumBeats[strikeIndex]:F3}");
                if (final) charge.Release(contact,owner.ViewCamera);
            }
            else if (tier == 50)
            {
                var feedbackOwner = leaderStrike ? leaderStrike : this;
                feedbackOwner.kingSquash = heavy ? 145f : 100f;
                feedbackOwner.hitAt = feedbackOwner.age;
                SahurImpactFeedback.Play(owner.transform,skin,fillScreen:heavy,power:heavy ? 1.65f : 1f,kingHit:!heavy);
                if (heavy)
                {
                    SahurComboFlash.Play(contact,owner.ViewCamera,new Color(.86f,.44f,1f),3.1f,foregroundLayer);
                    Vector3 away = Vector3.ProjectOnPlane(owner.transform.position-transform.position,Vector3.up).normalized;
                    launchOrigin = owner.transform.position;
                    launchAt = age;
                    foreach (var teammate in groundTeam)
                        if (teammate) teammate.transform.SetParent(null,true);
                    transform.SetParent(null,true);
                    owner.GetComponentInChildren<NativeMolePlayer>()?.BeginBlowerRoll(away);
                    if (RecoveryIsolation.ReviewRun)
                        Debug.Log($"[SahurFlySpin] groundTeam={groundTeam.Count+1} detached");
                    owner.ServerCommandImpulse(away*4.6f + Vector3.up*9.05f);
                    owner.ServerCommandWindDrift(away*4.3f,.44f);
                }
            }
            else
            {
                var feedbackOwner = leaderStrike ? leaderStrike : this;
                feedbackOwner.kingSquash = 100f;
                feedbackOwner.hitAt = feedbackOwner.age;
                SahurImpactFeedback.Play(owner.transform,skin,kingHit:true);
                if (RecoveryIsolation.ReviewRun)
                    Debug.Log($"[SahurTenFeedback] frame={Time.frameCount} lane={lane+1} hit={hits}");
            }
            RecoveryGiftSound.SahurImpact(transform.position,tier == 100 && !final ? .10f : .7f);
            OnHit?.Invoke();
            OnHit = null;
        }
        if (skin && latest == this)
            skin.SetBlendShapeWeight(squash,kingSquash*(1f-Mathf.SmoothStep(0,1,
                Mathf.InverseLerp(.020f,.108f,age-hitAt))));
        if (launchAt > 0f && RecoveryIsolation.ReviewRun)
        {
            Vector3 travel = owner.transform.position-launchOrigin;
            maxFlightDistance = Mathf.Max(maxFlightDistance,Vector3.ProjectOnPlane(travel,Vector3.up).magnitude);
            maxFlightHeight = Mathf.Max(maxFlightHeight,travel.y);
            if (age >= Duration)
                Debug.Log($"[SahurLaunch] distance={maxFlightDistance:F2} height={maxFlightHeight:F2}");
        }
        if (age >= Duration) Destroy(gameObject);
    }
    void OnDestroy()
    {
        if (ComboLeaders.Remove(this) && !ComboLeaders.Exists(combo => combo && combo.skin == skin) &&
            !ReferenceEquals(skin,null) && OriginalPlayerRenderingLayers.Remove(skin,out uint layers) && skin)
            skin.renderingLayerMask = layers;
        if (skin && latest==this) skin.SetBlendShapeWeight(squash,0);
    }
}

internal sealed class SahurKingCharge
{
    const float ChargeScale = 3f;
    static readonly Color Amber = new Color(1f,.57f,.14f);
    static readonly Color Gold = new Color(1f,.77f,.32f);
    static readonly Color White = new Color(1f,.98f,.82f);
    readonly Transform root;
    readonly LineRenderer[] ribbons = new LineRenderer[2];
    readonly LineRenderer[] motes = new LineRenderer[18];
    readonly LineRenderer[] glint = new LineRenderer[3];
    Vector3 lastTip;
    int layer;

    internal SahurKingCharge(Transform parent)
    {
        root = new GameObject("Sahur king charge").transform;
        root.SetParent(parent,false);
        for (int i = 0; i < ribbons.Length; i++) ribbons[i] = Stroke(root,Amber,21,.12f);
        for (int i = 0; i < motes.Length; i++) motes[i] = Stroke(root,i%3==0 ? White : Gold,3,.05f);
        for (int i = 0; i < glint.Length; i++) glint[i] = Stroke(root,i==0 ? White : Gold,3,.065f);
        root.gameObject.SetActive(false);
    }

    static LineRenderer Stroke(Transform parent, Color color, int points, float width)
    {
        var line = GiftCastArt.Line(parent,color,width,points);
        line.useWorldSpace = true;
        line.widthCurve = new AnimationCurve(new Keyframe(0f,.03f),new Keyframe(.64f,1f),new Keyframe(1f,.10f));
        line.numCapVertices = 2;
        return line;
    }

    internal void SetLayer(int next)
    {
        if (layer == next) return;
        layer = next;
        foreach (Transform child in root) child.gameObject.layer = layer;
    }

    internal void Draw(Vector3 tip, Camera view, float progress)
    {
        root.gameObject.SetActive(progress < .98f);
        Vector3 right = view ? view.transform.right : Vector3.right;
        Vector3 up = view ? view.transform.up : Vector3.up;
        if (progress < .94f) lastTip = tip;
        float pull = ChargeScale*Mathf.Lerp(1.65f,.14f,progress*progress);
        for (int i = 0; i < ribbons.Length; i++)
        {
            var ribbon = ribbons[i];
            ribbon.startColor = new Color(1f,.53f,.15f,.48f);
            ribbon.endColor = Color.Lerp(Gold,White,.48f+progress*.52f);
            ribbon.widthMultiplier = ChargeScale*(.16f + .065f * progress);
            for (int j = 0; j < ribbon.positionCount; j++)
            {
                float u = j/(ribbon.positionCount-1f);
                float turn = (1f-u)*2.75f + i*Mathf.PI + progress*4.9f;
                Vector3 spiral = right*Mathf.Cos(turn) + up*Mathf.Sin(turn);
                ribbon.SetPosition(j,tip + spiral * (pull*(1f-u)) - up*(1f-u)*1.15f*ChargeScale);
            }
        }
        for (int i = 0; i < motes.Length; i++)
        {
            float angle = i*2.399963f + progress*2.1f;
            float flow = Mathf.Repeat(progress*1.90f + i*.163f,1f);
            Vector3 outward = right*Mathf.Cos(angle) + up*Mathf.Sin(angle)*.78f;
            Vector3 edge = tip + outward*(.36f+i%5*.24f)*pull - up*(.45f+i%4*.23f)*ChargeScale;
            Vector3 point = Vector3.Lerp(edge,tip,flow*flow);
            var mote = motes[i];
            mote.widthMultiplier = ChargeScale*(.038f+i%4*.015f) * Mathf.Sin(Mathf.PI*flow);
            mote.SetPosition(0,Vector3.Lerp(point,edge,.17f));
            mote.SetPosition(1,point);
            mote.SetPosition(2,Vector3.Lerp(point,tip,.12f));
        }
        float pin = ChargeScale*(Mathf.Lerp(.52f,.23f,progress) + Mathf.Sin(progress * 29f) * .052f);
        for (int i = 0; i < glint.Length; i++)
        {
            Vector3 axis = i == 0 ? up : i == 1 ? right : (up+right).normalized;
            glint[i].widthMultiplier = ChargeScale*Mathf.Lerp(.12f,.21f,progress);
            glint[i].SetPosition(0,tip-axis*pin);
            glint[i].SetPosition(1,tip);
            glint[i].SetPosition(2,tip+axis*pin);
        }
    }

    internal void Release(Vector3 contact, Camera view)
    {
        root.gameObject.SetActive(false);
        var node = new GameObject("Sahur king finishing slash");
        var trail = node.AddComponent<SahurKingSlash>();
        var rim = Stroke(node.transform,Amber,20,.59f);
        var core = Stroke(node.transform,White,20,.30f);
        rim.gameObject.layer = core.gameObject.layer = layer;
        Vector3 from = lastTip;
        Vector3 to = contact + (contact-from).normalized*.42f;
        Vector3 bend = view ? view.transform.right : Vector3.right;
        bend *= Vector3.Dot(to-from,bend) >= 0 ? 1f : -1f;
        Vector3 control = (from+to)*.5f + bend*.96f + Vector3.up*.66f;
        for (int i = 0; i < rim.positionCount; i++)
        {
            float t = i/(rim.positionCount-1f);
            var point = Vector3.Lerp(Vector3.Lerp(from,control,t),Vector3.Lerp(control,to,t),t);
            rim.SetPosition(i,point);
            core.SetPosition(i,point);
        }
        trail.Begin(rim,core);
    }
}

internal sealed class SahurKingSlash : MonoBehaviour
{
    LineRenderer rim, core;
    float age;
    internal void Begin(LineRenderer outer, LineRenderer inner) { rim = outer; core = inner; }
    void Update()
    {
        age += Time.deltaTime;
        if (age >= .23f) { Destroy(gameObject); return; }
        float fade = 1f-Mathf.SmoothStep(0,1,age/.23f);
        rim.widthMultiplier = .59f*fade;
        core.widthMultiplier = .30f*fade;
        rim.startColor = rim.endColor = new Color(1f,.48f,.11f,fade);
        core.startColor = core.endColor = new Color(1f,.96f,.79f,fade);
    }
}

internal static class SahurDizzySymbols
{
    static Texture2D texture;
    const int Count = 30;
    internal static void Draw(Vector2 contact, float age)
    {
        if (age < 0f || age > 1.58f) return;
        if (!texture)
        {
            string path = Path.Combine(GiftCastArt.Folder,"Sahur-dizzy-symbols.png");
            if (!File.Exists(path)) return;
            texture = new Texture2D(2,2,TextureFormat.RGBA32,false);
            texture.LoadImage(File.ReadAllBytes(path),true);
            texture.wrapMode = TextureWrapMode.Clamp;
        }
        Matrix4x4 matrix = GUI.matrix;
        Color previous = GUI.color;
        var center = new Vector2(Screen.width*.5f,Screen.height*.5f);
        for (int i = 0; i < Count; i++)
        {
            float elapsed = age - (i%5)*.024f;
            if (elapsed < 0) continue;
            float spread = 1f-Mathf.Pow(1f-Mathf.Clamp01(elapsed/.52f),3);
            float spin = i%2==0 ? 1f : -1f;
            float angle = i*2.399963f + spin*elapsed*.64f;
            Vector2 orbit = new Vector2(Mathf.Cos(angle)*Screen.width*.49f,Mathf.Sin(angle)*Screen.height*.50f);
            Vector2 target = center + orbit*(.70f + (i%4)*.105f);
            Vector2 point = Vector2.Lerp(contact,target,spread);
            float fade = 1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.58f+i%3*.09f,1.42f,elapsed));
            float size = Screen.height * (.072f+i%5*.019f) * Mathf.Lerp(.59f,1.39f,spread);
            int glyph = i%6;
            if (elapsed < .65f)
            {
                Vector2 tangent = (point-contact).normalized;
                Vector2 curve = new Vector2(-tangent.y,tangent.x) * spin;
                Vector2 end = point - tangent*size*.23f;
                for (int segment = 1; segment <= 4; segment++)
                {
                    float t = segment/4f;
                    Vector2 tail = point - tangent*size*(.23f + 1.12f*t) + curve*size*t*t*.85f;
                    Vector2 direction = end-tail;
                    GUI.matrix = matrix;
                    GUIUtility.RotateAroundPivot(Mathf.Atan2(direction.y,direction.x)*Mathf.Rad2Deg,tail);
                    GUI.color = new Color(1f,.79f,.39f,fade*.58f*(1f-t*.9f));
                    GUI.DrawTexture(new Rect(tail.x,tail.y,direction.magnitude+1,size*.073f*(1f-t*.75f)),Texture2D.whiteTexture);
                    end = tail;
                }
            }
            DrawGlyph(glyph,point,size,(i*79f+elapsed*212f)*spin,fade);
        }
        GUI.matrix = matrix;
        GUI.color = previous;

        void DrawGlyph(int glyph, Vector2 point, float size, float angle, float fade)
        {
            GUI.matrix = matrix;
            GUIUtility.RotateAroundPivot(angle,point);
            GUI.color = new Color(1,1,1,fade);
            GUI.DrawTextureWithTexCoords(new Rect(point.x-size*.5f,point.y-size*.5f,size,size),
                texture,new Rect((glyph+0.012f)/6f,.012f,.976f/6f,.976f));
        }
    }
}

internal sealed class SahurComboFlash : MonoBehaviour
{
    LineRenderer ring, outerRing;
    LineRenderer[] sparks;
    Vector3[] directions;
    Color tint;
    float age, strength;

    internal static void Play(Vector3 contact, Camera view, Color tint, float strength,int renderLayer = -1)
    {
        var flash = new GameObject("Sahur impact ring").AddComponent<SahurComboFlash>();
        flash.transform.SetPositionAndRotation(contact, view ? view.transform.rotation : Quaternion.identity);
        flash.tint = tint;
        flash.strength = strength;
        flash.ring = GiftCastArt.Line(flash.transform, tint, .045f, 29);
        if (strength > 1.5f) flash.outerRing = GiftCastArt.Line(flash.transform, Color.white, .035f, 29);
        flash.sparks = new LineRenderer[strength > 1.5f ? 20 : 12];
        flash.directions = new Vector3[flash.sparks.Length];
        for (int i = 0; i < flash.sparks.Length; i++)
        {
            float angle = i * Mathf.PI * 2 / flash.sparks.Length + UnityEngine.Random.Range(-.12f,.12f);
            flash.directions[i] = new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);
            flash.sparks[i] = GiftCastArt.Line(flash.transform, i % 3 == 0 ? Color.white : tint, .035f, 2);
        }
        if (renderLayer >= 0)
            foreach (Transform child in flash.transform) child.gameObject.layer = renderLayer;
        flash.Draw(0);
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age >= .29f) { Destroy(gameObject); return; }
        Draw(age / .29f);
    }

    void Draw(float t)
    {
        float radius = strength * Mathf.Lerp(.1f,1.08f,Mathf.Sqrt(t));
        Color color = tint;
        color.a = .9f * (1f - t);
        ring.startColor = ring.endColor = color;
        ring.widthMultiplier = .055f * (1f - t);
        for (int i = 0; i < ring.positionCount; i++)
        {
            float angle = i * Mathf.PI * 2 / (ring.positionCount - 1);
            var direction = new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);
            ring.SetPosition(i,direction * radius);
            if (outerRing) outerRing.SetPosition(i,direction * radius * 1.32f);
        }
        if (outerRing)
        {
            outerRing.startColor = outerRing.endColor = new Color(1f,.8f,.4f,color.a * .9f);
            outerRing.widthMultiplier = .037f * (1f - t);
        }
        for (int i = 0; i < sparks.Length; i++)
        {
            float travel = radius * (.8f + i % 4 * .2f);
            Color spark = i % 3 == 0 ? Color.white : color;
            spark.a = color.a;
            sparks[i].startColor = color;
            sparks[i].endColor = spark;
            sparks[i].widthMultiplier = .047f * (1f-t);
            sparks[i].SetPosition(0,directions[i] * travel * .55f);
            sparks[i].SetPosition(1,directions[i] * (travel + .21f * strength));
        }
    }
}

internal sealed class RiftMouth : MonoBehaviour
{
    internal static RiftMouth Current {get;private set;}
    const float ReturnBlend = .25f;
    float IntroEnd => Mathf.Min(1f,duration);
    internal bool Returning => age >= IntroEnd-ReturnBlend;
    internal float Shot=>Mathf.SmoothStep(0,1,Mathf.Min(age/.15f,(IntroEnd-age)/ReturnBlend));
        float age,duration,radius;
    Transform facing;
    internal bool FramingPortal => Wide > 0f || FilmBlend > 0f;
    internal static bool LocksCameraLook => Current && Current.FramingPortal;
    internal float Wide => Mathf.SmoothStep(0,1,age/.7f)*Mathf.SmoothStep(0,1,(duration+.36f-age)/.55f);
    internal float BelchCloseup => Mathf.SmoothStep(0,1,(age-duration+1.65f)/.5f)*Mathf.SmoothStep(1,0,(age-duration+.12f)/.48f);
    internal Vector3 BelchFocus => Vector3.Lerp(origin,impact,.16f+.62f*Mathf.SmoothStep(0,1,(age-duration+.78f)/.55f));
    const float ShakeDelay=.64f, ShakeLength=.66f;
    internal float Shake => Mathf.Sin((age-duration-ShakeDelay)*61)*18*Mathf.Clamp01((age-duration-ShakeDelay)*12)*Mathf.Clamp01((duration+ShakeDelay+ShakeLength-age)*7);
    Transform tunnel,shards;
    LineRenderer lensEdge;
    Light glow;
    AudioSource voice;
    AudioClip hiccup;
    Mesh funnel, grassMesh;
    ParticleSystem grass;
    LineRenderer wave;
    readonly LineRenderer[] bolts=new LineRenderer[6];
    readonly ParticleSystem.Particle[] tufts=new ParticleSystem.Particle[120];
    Transform player;
    Vector3 previous,impact,origin;
    internal float MoleCloseup => Mathf.SmoothStep(0,1,Mathf.InverseLerp(.43f,.58f,age/duration))*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.79f,.66f,age/duration));
    readonly LineRenderer[] streaks=new LineRenderer[18];
    float shed;
    static RiftMouth standby;
    Transform debrisRoot,waveRoot,clump;
    Material leafMaterial;
    float baseSummit;
    bool movieHandoff;
    internal float FilmBlend => movieHandoff?1-Mathf.SmoothStep(0,1,age/1.45f):0;
    internal float ApertureRadius => radius;
    const int RainStrands=2800, Grid=11;
    struct Raindrop {public Vector3 Source, Drift, Edge;public float Offset, Speed, Length, Threshold;}
    readonly Raindrop[] drops=new Raindrop[RainStrands];
    readonly Vector3[] rainVertices=new Vector3[RainStrands*3];
    readonly float[] surface=new float[Grid*Grid];
    float nextSurface,nextDraw;
    Mesh curtainMesh;
    void DrawRain(NeedleInAHaystack.Gameplay.HaystackDirector pile,float density){
        if(!pile || pile.PhysicsHay==null || Time.time<nextDraw)return;
        nextDraw=Time.time+.024f;
        var center=pile.DomeCenterWorld;
        float span=radius*2;
        if(Time.time>=nextSurface){
            nextSurface=Time.time+.2f;
            for(int z=0;z<Grid;z++)for(int x=0;x<Grid;x++){
                var pos=center+new Vector3(x/(float)(Grid-1)-.5f,0,z/(float)(Grid-1)-.5f)*span;
                surface[z*Grid+x]=pile.PhysicsHay.SurfaceHeight(pos);
            }
        }
        curtain.position=origin;curtain.rotation=Quaternion.identity;curtain.localScale=Vector3.one;
        for(int i=0;i<RainStrands;i++){
            ref var d=ref drops[i];int v=i*3;
            if(d.Threshold>density){rainVertices[v]=rainVertices[v+1]=rainVertices[v+2]=Vector3.zero;continue;}
            float t=Mathf.Repeat(age*d.Speed+d.Offset,1);
            var offset=d.Source+d.Drift*t;
            float gx=Mathf.Clamp((offset.x/span+.5f)*(Grid-1),0,Grid-1.001f);
            float gz=Mathf.Clamp((offset.z/span+.5f)*(Grid-1),0,Grid-1.001f);
            int ix=(int)gx,iz=(int)gz,k=iz*Grid+ix;
            float floor=Mathf.Lerp(Mathf.Lerp(surface[k],surface[k+1],gx-ix),Mathf.Lerp(surface[k+Grid],surface[k+Grid+1],gx-ix),gz-iz);
            float descent=(origin.y-floor)*(.58f*t+.42f*t*t);
            var tip=offset-Vector3.up*descent;
            float length=d.Length*(.64f+.66f*t)*Mathf.Clamp01((1-t)*18)*Mathf.Clamp01(t*22);
            var tail=tip+(Vector3.up-d.Drift*.045f)*length;
            rainVertices[v]=tip;rainVertices[v+1]=tail-d.Edge;rainVertices[v+2]=tail+d.Edge;
        }
        curtainMesh.SetVertices(rainVertices);
    }
    ParticleSystem blowRain;
    readonly System.Random sprayRandom=new System.Random(5902);
    float sprayCredit;
    float SprayRoll() => (float)sprayRandom.NextDouble();
    void BuildBlowRain(Transform host){
        var emitter=Child("Blow straw rain",host);
        blowRain=emitter.gameObject.AddComponent<ParticleSystem>();
        blowRain.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=blowRain.main;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.World;
        main.maxParticles=5400;main.gravityModifier=1;main.startSize=new ParticleSystem.MinMaxCurve(.12f,.29f);
        main.startRotation=new ParticleSystem.MinMaxCurve(0f,Mathf.PI*2);
        var emission=blowRain.emission;emission.enabled=false;
        var shape=blowRain.shape;shape.enabled=false;
        var renderer=blowRain.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode=ParticleSystemRenderMode.Stretch;renderer.lengthScale=1.7f;renderer.velocityScale=.012f;
        renderer.sharedMaterial=streamMaterials[2];renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows=false;
    }
    void SprayDown(NeedleInAHaystack.Gameplay.HaystackDirector pile,float progress,float remaining,float packetsPerSecond=300f){
        if(!pile || pile.PhysicsHay==null || remaining<1.55f)return;
        float strength=Mathf.SmoothStep(0,1,(progress-.28f)/.40f);
        if(strength<=0)return;
        if(!blowRain.isPlaying)blowRain.Play();
        sprayCredit+=Mathf.Min(Time.deltaTime,.06f)*strength*packetsPerSecond;
        int packets=Mathf.FloorToInt(sprayCredit);sprayCredit-=packets;
        for(int j=0;j<packets;j++){
            float a=SprayRoll()*Mathf.PI*2,r=Mathf.Sqrt(SprayRoll());
            var spread=Around(a,radius*r,0);
            var start=origin+spread*.79f;
            var end=pile.DomeCenterWorld+spread*.95f+Vector3.right*(1.2f+SprayRoll());
            end.y=pile.PhysicsHay.SurfaceHeight(end);
            float flight=.66f+.28f*SprayRoll();
            for(int i=0;i<18;i++){
                var offset=Around(SprayRoll()*Mathf.PI*2,radius*.13f*Mathf.Sqrt(SprayRoll()),0);
                var source=start+offset;
                var dest=end+offset+new Vector3(SprayRoll()-.5f,0,SprayRoll()-.5f)*1.7f;
                float life=flight*(.90f+.2f*SprayRoll());
                var velocity=(dest-source)/life-Physics.gravity*(life*.5f);
                HayVisualBudget.Emit(blowRain, new ParticleSystem.EmitParams{position=source,velocity=velocity,startLifetime=Mathf.Min(life,remaining-1.54f)}, 1);
            }
        }
    }
    Material[] streamMaterials;
    Transform curtain;
    Texture2D apertureTexture;
    Material apertureSurface;
    internal Vector3 Lift => Vector3.up*Mathf.Max(0,origin.y-baseSummit);
    Transform filmAnchor;
    internal static void SprayBehindFilm(Transform anchor,NeedleInAHaystack.Gameplay.HaystackDirector pile){
        var mouth=standby;
        if(!mouth || !pile || pile.PhysicsHay==null || (mouth.filmAnchor && mouth.filmAnchor!=anchor))return;
        if(!mouth.filmAnchor){
            mouth.filmAnchor=anchor;
            mouth.blowRain.transform.SetParent(anchor,true);
            var center=pile.DomeCenterWorld;
            mouth.origin=center;
            mouth.origin.y=Mathf.Max(center.y+pile.DomeHeight,pile.PhysicsHay.SurfaceHeight(center))+Mathf.Max(28f,Mathf.Clamp(pile.DomeRadius,7,18)*2.7f);
        }
        // Only a small seed of airborne straw is needed behind the opaque film.
        mouth.SprayDown(pile,1,10,30f);
    }
    internal static void CancelFilmSpray(Transform anchor){
        if(!standby || standby.filmAnchor!=anchor)return;
        standby.blowRain.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        standby.blowRain.transform.SetParent(standby.debrisRoot,false);
        standby.filmAnchor=null;
    }
    void SetOpeningHeight(){movieHandoff=HayRainIntro.Matching;baseSummit=origin.y;clump.gameObject.SetActive(false);}
    internal static void Prepare(NeedleInAHaystack.Gameplay.HaystackDirector pile){
        if(standby || Current || !pile || pile.PhysicsHay==null)return;
        var root=new GameObject("Hay Rain setup");
        var mount=new GameObject("Cosmic hay portal");mount.transform.SetParent(root.transform,false);
        mount.transform.position=pile.DomeCenterWorld+Vector3.up*(pile.DomeHeight+20);
        var mouth=mount.AddComponent<RiftMouth>();
        mouth.Begin(Mathf.Clamp(pile.DomeRadius,7,18)*1.25f,10);
        mouth.transform.localScale=Vector3.one*mouth.radius;
        var camera=Camera.main;
        Vector3 near=camera?Vector3.ProjectOnPlane(camera.transform.position-pile.DomeCenterWorld,Vector3.up).normalized:Vector3.back;
        Vector3 point=mouth.transform.position;
        RecoveryHayWaterfall.WarmGraphics(point+near*mouth.radius*3.4f-Vector3.up*mouth.radius*.95f,point);
        mouth.Park();Destroy(root);
    }
    void Park(){
        sprayCredit=0;if(blowRain)blowRain.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        visualFlights.Clear();
        wave.enabled=false;grass.Clear();transform.SetParent(null,true);transform.localScale=Vector3.one;
        debrisRoot.SetParent(transform,true);waveRoot.SetParent(transform,true);
        standby=this;gameObject.SetActive(false);if(Current==this)Current=null;
    }    internal static void Open(Transform mount,float width,float seconds){
        if(!standby){mount.gameObject.AddComponent<RiftMouth>().Begin(width,seconds);return;}
        var reused=standby;standby=null;reused.transform.SetParent(mount.parent,false);reused.transform.position=mount.position;
        reused.debrisRoot.SetParent(mount.parent,true);reused.waveRoot.SetParent(mount.parent,true);Destroy(mount.gameObject);
        reused.gameObject.SetActive(true);
        if(reused.filmAnchor){
            Debug.Log("[HayRainIntro] live airborne straw at handoff="+reused.blowRain.particleCount);
            reused.blowRain.transform.SetParent(reused.debrisRoot,false);reused.filmAnchor=null;
        }
        reused.Restart(width,seconds);
    }
    void Restart(float width,float seconds){
        Current=this;radius=width;duration=seconds;origin=transform.position;age=0;belched=false;shed=0;
        var view=Camera.main;if(view){var away=Vector3.ProjectOnPlane(origin-view.transform.position,Vector3.up).normalized;facing.rotation=Quaternion.FromToRotation(Vector3.up,(Vector3.up+away*1.2f).normalized);}
        var mole=FindFirstObjectByType<NativeMolePlayer>();player=mole?mole.GetComponentInParent<NeedleInAHaystack.PhysicsPlayerController>()?.transform:null;
        if(player)previous=player.position;
        impact=NeedleInAHaystack.Gameplay.HaystackDirector.ActiveLocalDirector.DomeCenterWorld;
        grass.Clear();wave.enabled=false;SetOpeningHeight();
    }
    bool belched;
    internal float Strength => Mathf.SmoothStep(0,1,(age-.5f)/duration)*Mathf.Clamp01((duration-age)/.6f);
    internal float Impact => Mathf.Clamp01(1-Mathf.Abs(age-(duration-.28f))/.14f);
    static Vector3 Around(float angle,float radial,float height)
        => new Vector3(Mathf.Cos(angle)*radial,height,Mathf.Sin(angle)*radial);
    Transform Child(string name,Transform parent){
        var t=new GameObject(name).transform;t.SetParent(parent,false);return t;
    }
    internal void Begin(float width,float seconds)
    {
        Current=this;radius=width;duration=seconds;origin=transform.position;
        var pile=NeedleInAHaystack.Gameplay.HaystackDirector.ActiveLocalDirector;
        impact=pile.DomeCenterWorld;
        facing=Child("Inclined aperture",transform);var view=Camera.main;if(view){Vector3 away=Vector3.ProjectOnPlane(origin-view.transform.position,Vector3.up).normalized;facing.rotation=Quaternion.FromToRotation(Vector3.up,(Vector3.up+away*1.2f).normalized);} tunnel=Child("Spiral throat",facing);
        var verts=new System.Collections.Generic.List<Vector3>();var colors=new System.Collections.Generic.List<Color>();var indices=new System.Collections.Generic.List<int>();
        const int sides=64,depth=12;
        var apertureUV=new System.Collections.Generic.List<Vector2>();
        for(int k=0;k<=depth;k++)for(int j=0;j<sides;j++){
            float u=k/(float)depth,a=j*2*Mathf.PI/sides+u*1.9f;
            float radial=1.29f*(1-u);
            verts.Add(Around(a,radial,Mathf.Max(0,1-radial)*.43f));
            apertureUV.Add(new Vector2(.5f+.387f*radial*Mathf.Cos(a),.5f+.387f*radial*Mathf.Sin(a)));
            var light=(1-u)*(.45f+.55f*Mathf.Cos(j*2*Mathf.PI/sides*5));
            colors.Add(Color.Lerp(new Color(.009f,.002f,.023f),new Color(.15f,.022f,.29f),Mathf.Clamp01(light+.1f)));
            if(k==depth)continue;
            int v=k*sides+j,n=k*sides+(j+1)%sides;
            indices.AddRange(new[]{v,n,v+sides,n,n+sides,v+sides});
        }
        funnel=new Mesh{name="Faceted spiral throat"};funnel.SetVertices(verts);funnel.SetColors(colors);funnel.SetTriangles(indices,0);funnel.SetUVs(0,apertureUV);
        tunnel.gameObject.AddComponent<MeshFilter>().sharedMesh=funnel;var throatRenderer=tunnel.gameObject.AddComponent<MeshRenderer>();throatRenderer.sharedMaterial=GiftCastArt.Ink;
        string apertureFile=System.IO.Path.Combine(Application.streamingAssetsPath,"HayRain","aperture.png");
        if(System.IO.File.Exists(apertureFile)){
            apertureTexture=new Texture2D(2,2,TextureFormat.RGBA32,false);
            if(apertureTexture.LoadImage(System.IO.File.ReadAllBytes(apertureFile))){
                apertureTexture.wrapMode=TextureWrapMode.Clamp;
                apertureSurface=new Material(GiftCastArt.Ink);apertureSurface.mainTexture=apertureTexture;throatRenderer.sharedMaterial=apertureSurface;
                for(int i=0;i<colors.Count;i++)colors[i]=Color.white;funnel.SetColors(colors);
            }
        }
        for(int k=0;k<3;k++){
            var ring=GiftCastArt.Line(tunnel,k==0?Color.white:new Color(.88f,.42f,1),k==0?.46f:.31f,64);ring.loop=true;
            for(int j=0;j<64;j++){float a=j*Mathf.PI/32;ring.SetPosition(j,Around(a,1+.035f*k+.016f*Mathf.Sin(5*a+k),.016f*Mathf.Cos(4*a+k)));}
        }
        for(int k=0;k<bolts.Length;k++){
            bolts[k]=GiftCastArt.Line(tunnel,new Color(.95f,.78f,1),.23f,8);
            for(int j=0;j<8;j++)bolts[k].SetPosition(j,Around(k+j*.066f,1.04f+.06f*Mathf.Sin(j*11+k),-.028f*j));
        }
                shards=Child("Orbiting fracture splinters",facing);
        for(int i=0;i<16;i++){
            var piece=GiftCastArt.Line(shards,new Color(.92f,.72f,1),.18f,4);
            float angle=i*2.39996f,radial=1.08f+.13f*Mathf.Sin(i*2);
            var a=Around(angle,radial,.07f*Mathf.Sin(i));piece.SetPosition(0,a);
            piece.SetPosition(1,a+Around(angle+.9f,.075f,.044f));piece.SetPosition(2,a+Around(angle,.027f,.01f));piece.SetPosition(3,a);
        }
        lensEdge=GiftCastArt.Line(facing,new Color(.8f,.55f,1,.65f),.22f,48);lensEdge.loop=true;
        glow=Child("Storm bounce",transform).gameObject.AddComponent<Light>();glow.color=new Color(.72f,.38f,1);glow.range=width*3;glow.shadows=LightShadows.None;
        voice=gameObject.AddComponent<AudioSource>();voice.spatialBlend=0;
        float[] samples=new float[12000];float phase=0;
        for(int i=0;i<samples.Length;i++){float t=i/(float)samples.Length;phase+=2*Mathf.PI*(75+116*Mathf.Sin(t*3.8f)+14*Mathf.Sin(t*51))/24000;
            samples[i]=Mathf.Sin(Mathf.PI*t)*(.42f*Mathf.Sin(phase)+.17f*Mathf.Sin(2*phase)+.1f*Mathf.Sin(3*phase));}
        hiccup=AudioClip.Create("Portal hiccup",samples.Length,1,24000,false);hiccup.SetData(samples,0);
        var host=debrisRoot=Child("Attached blades and impact debris",transform.parent);grass=host.gameObject.AddComponent<ParticleSystem>();
        grass.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);var main=grass.main;main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=tufts.Length;main.startRotation3D=true;
        var em=grass.emission;em.enabled=false;var renderer=grass.GetComponent<ParticleSystemRenderer>();renderer.renderMode=ParticleSystemRenderMode.Mesh;
        grassMesh=RecoveryDroneSuction.BuildHandful();renderer.mesh=grassMesh;renderer.sharedMaterial=GiftCastArt.Ink;
                for(int i=0;i<streaks.Length;i++){
            var line=streaks[i]=GiftCastArt.Line(host,new Color(.94f,.98f,1,.76f),.048f,2);
            line.useWorldSpace=true;line.startWidth=.018f;line.endWidth=.078f;line.widthMultiplier=1;line.enabled=false;
        }
                clump=Child("Hiccup grass ball",host);
        leafMaterial=new Material(Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard"));leafMaterial.color=new Color(.86f,.61f,.19f);
        for(int k=0;k<8;k++){
            var knot=GameObject.CreatePrimitive(PrimitiveType.Cube);Destroy(knot.GetComponent<Collider>());
            knot.transform.SetParent(clump,false);knot.transform.localPosition=Around(k*2.4f,.72f,Mathf.Sin(k)*.48f);
            knot.transform.localRotation=Quaternion.Euler(k*51,k*37,k*19);knot.transform.localScale=new Vector3(1.55f,.48f,1.12f);
            knot.GetComponent<Renderer>().sharedMaterial=leafMaterial;
        }
        curtain=Child("Golden straw torrent",host);

        var faces=new System.Collections.Generic.List<int>[4];
        streamMaterials=new Material[faces.Length];
        var shader=Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        for(int band=0;band<faces.Length;band++){
            faces[band]=new System.Collections.Generic.List<int>();
            var ink=streamMaterials[band]=new Material(shader);
            ink.color=Color.Lerp(new Color(.57f,.35f,.085f),new Color(1f,.81f,.37f),band/3f);
            if(ink.HasProperty("_Cull"))ink.SetFloat("_Cull",0);
        }
        var random=new System.Random(541);
        for(int i=0;i<RainStrands;i++){
            float a=(float)random.NextDouble()*Mathf.PI*2;
            float r=Mathf.Sqrt((float)random.NextDouble());
            var across=Around(a,r,0);
            drops[i]=new Raindrop{
                Source=across*(radius*.75f),
                Drift=across*(radius*.15f)+new Vector3(1.6f+(float)random.NextDouble(),0,(float)random.NextDouble()-.5f),
                Edge=Around(a+1.57f,.09f+.10f*(float)random.NextDouble(),0),
                Offset=(float)random.NextDouble(), Speed=.68f+.78f*(float)random.NextDouble(),
                Length=1.15f+2.15f*(float)random.NextDouble(),Threshold=(float)random.NextDouble()
            };
            var band=faces[random.Next(faces.Length)];int v=i*3;band.Add(v);band.Add(v+1);band.Add(v+2);
        }
        curtainMesh=new Mesh{name="Falling straw streaks"};curtainMesh.MarkDynamic();
        curtainMesh.SetVertices(rainVertices);curtainMesh.subMeshCount=faces.Length;
        for(int band=0;band<faces.Length;band++)curtainMesh.SetTriangles(faces[band],band,false);
        curtainMesh.bounds=new Bounds(Vector3.down*radius,new Vector3(radius*4,radius*6,radius*4));
        curtain.gameObject.AddComponent<MeshFilter>().sharedMesh=curtainMesh;var streamRenderer=curtain.gameObject.AddComponent<MeshRenderer>();streamRenderer.sharedMaterials=streamMaterials;
        streamRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;streamRenderer.receiveShadows=false;
        BuildBlowRain(host);SetOpeningHeight();grass.Play();grass.Pause();
        var waveHost=waveRoot=Child("Impact ripple",transform.parent);
        wave=GiftCastArt.Line(waveHost,Color.white,.16f,48);wave.loop=true;wave.enabled=false;
        var mole=FindFirstObjectByType<NativeMolePlayer>();if(mole){var owner=mole.GetComponentInParent<NeedleInAHaystack.PhysicsPlayerController>();if(owner)player=owner.transform;}
        if(player)previous=player.position;
    }
    void Update(){
        age+=Time.deltaTime;
        float final=age-duration,progress=Mathf.Clamp01(age/duration);
        float aperture=Mathf.SmoothStep(.014f,1,(age-.29f)/.66f)*Mathf.Lerp(.72f,1,progress);
        if(movieHandoff && age<1)aperture=Mathf.Lerp(.9f,.75f,age);
        if(final> -1.6f)aperture*=Mathf.Lerp(1,.065f,Mathf.InverseLerp(-1.6f,-1.25f,final));
        if(final>-.85f)aperture=.065f+.58f*Mathf.Sin(Mathf.PI*Mathf.Clamp01((final+.85f)/.57f));
        if(final>-.28f)aperture=.065f*Mathf.Clamp01(-final/.28f);
        transform.localScale=new Vector3(radius*Mathf.Max(aperture,Mathf.Clamp01(1-age/.79f)*.85f),radius*aperture,radius*aperture);
        transform.position=origin+Around(age*37,.15f*Strength,0);
        tunnel.Rotate(0,(18+progress*115)*Time.deltaTime,0);
                shards.Rotate(0,-(29+progress*40)*Time.deltaTime,0);
        for(int i=0;i<48;i++){float a=i*Mathf.PI/24;lensEdge.SetPosition(i,Around(a,1.015f+.043f*Mathf.Sin(a*5+age*8),.06f*Mathf.Sin(a*4-age*6)));}
        for(int k=0;k<bolts.Length;k++)bolts[k].enabled=Mathf.Repeat(age*(1.7f+progress*2)+k*.37f,1)<.06f+.37f*progress;
        glow.intensity=aperture*(1+Strength*2);
        if(!belched && final>=-.85f){belched=true;voice.PlayOneShot(hiccup);}
        var pile=NeedleInAHaystack.Gameplay.HaystackDirector.ActiveLocalDirector;
                if(pile && pile.PhysicsHay!=null){
            var center=pile.DomeCenterWorld;
            var camera=Camera.main;
            var near=camera?Vector3.ProjectOnPlane(camera.transform.position-center,Vector3.up).normalized:Vector3.forward;
            impact=center+near*(pile.DomeRadius*.37f);
            impact.y=pile.PhysicsHay.SurfaceHeight(impact)+.38f;
            origin.y=Mathf.Max(baseSummit,pile.PhysicsHay.SurfaceHeight(center)+Mathf.Max(28,radius*2.16f));
        }
        float rainProgress=movieHandoff?Mathf.Lerp(.68f,1,progress):progress;
        float torrent=(.018f+.982f*Mathf.SmoothStep(0,1,(rainProgress-.13f)/.61f))*Mathf.Clamp01((-final-1.55f)/.28f);
        curtain.gameObject.SetActive(torrent>0);
        if(torrent>0)DrawRain(pile,torrent);
        SprayDown(pile,rainProgress,-final);
        clump.gameObject.SetActive(final>=-.85f && final<-.28f);
                for(int i=0;i<streaks.Length;i++){
            var line=streaks[i];line.enabled=final < -1.55f && progress>.24f && i<progress*streaks.Length*1.5f;
            if(!line.enabled)continue;
            float t=Mathf.Repeat(age*(.72f+i*.019f)+i*.618f,1);
            var end=impact+Around(i*2.4f,radius*.73f*Mathf.Sqrt((i+.5f)/streaks.Length),0);
            if(pile && pile.PhysicsHay!=null)end.y=pile.PhysicsHay.SurfaceHeight(end);
            var tip=Vector3.Lerp(origin+Vector3.ProjectOnPlane(end-impact,Vector3.up)*.83f,end,t*t);
            line.SetPosition(0,tip+Vector3.up*(.7f+2.6f*t));line.SetPosition(1,tip);
        }
        visualFlights.Begin(this);
        visualLane = 0;
        int count=0;
        if(player){
            shed+=Mathf.Min(1,Vector3.Distance(previous,player.position));previous=player.position;
            int amount=Mathf.RoundToInt(60*Mathf.Clamp01((progress-.12f)*1.65f));
            float shake=Mathf.Clamp01((final-ShakeDelay)/ShakeLength);
            for(int i=0;i<amount && shake<1;i++){
                float a=i*2.39996f;
                bool crown=i%5==0;
                float tier=(i%11)/10f;
                var local=crown?Around(a,.22f+.13f*tier,1.92f+.07f*Mathf.Sin(i)):
                    Around(a,.57f+.09f*Mathf.Sin(tier*Mathf.PI),.55f+1.1f*tier);
                if(!crown && local.z>.06f && local.y>1.29f)local.z=-Mathf.Abs(local.z);                local+=Around(a,shake*2.7f,shake*(1-shake)*3.6f-shake*shake*.6f);
                if(i%6==0){float slip=Mathf.Repeat(shed*.6f+i*.14f,1);local.y-=slip*.7f;local.x+=slip*.2f;}
                Add(ref count,player.TransformPoint(local),(crown?.65f:.91f)*(1-Mathf.SmoothStep(0,1,(shake-.68f)/.32f)),a*55+shake*210);
            }
        }
                if(final < -1.55f && age>1){
            // Small white streaks and spray share the same bounded mesh-particle buffer.
            int streams=Mathf.RoundToInt(16*progress);
            for(int i=0;i<streams;i++){
                float t=Mathf.Repeat(age*(.9f+i*.021f)+i*.617f,1);
                var end=impact+Around(i*2.4f,radius*.59f*Mathf.Sqrt((i+1)/16f),0);
                if(pile && pile.PhysicsHay!=null)end.y=pile.PhysicsHay.SurfaceHeight(end);
                var pos=Vector3.Lerp(origin+(end-impact)*.75f,end,t*t);
                if(t>.83f)pos=end+Around(i*2.4f,(t-.83f)*6,Mathf.Sin((t-.83f)*18)*.65f);
                bool visible = Add(ref count,pos,t>.83f?.85f:.35f,i*54);
                if(visible && t<.83f)tufts[count-1].startColor=new Color(.92f,.97f,.87f);
            }
        }
        if(final>=-.85f && final<-.28f){
            float fall=Mathf.InverseLerp(-.85f,-.28f,final);var center=Vector3.Lerp(origin,impact,fall*fall);
            clump.position=center;clump.rotation=Quaternion.Euler(fall*130,fall*250,fall*90);clump.localScale=Vector3.one*Mathf.Max(1.7f,radius*.115f);
            for(int i=0;i<52;i++)Add(ref count,center+Around(i*2.4f,2.6f*Mathf.Sqrt((i+.5f)/52),Mathf.Sin(i)*.85f),4,i*29+fall*160);
        }
        if(final>=-.28f && final<.35f){
            float t=(final+.28f)/.63f;wave.enabled=true;wave.transform.position=impact;wave.widthMultiplier=.38f;
            for(int i=0;i<48;i++){wave.SetPosition(i,Around(i*Mathf.PI/24,t*radius*.64f,.08f));Add(ref count,impact+Around(i*2.4f,t*(3+i%8),4*t*(1-t)*(1+i%3)),2*(1-t),i*63+t*250);}
        }else wave.enabled=false;
        visualFlights.End();
        grass.SetParticles(tufts,count);
        if(final>ShakeDelay+ShakeLength+.12f)Park();
    }
    readonly HayVisualBudget.Flights visualFlights = new();
    int visualLane;
    bool Add(ref int count,Vector3 pos,float size,float spin){
        if (!visualFlights.Show(visualLane++)) return false;
        ref var p=ref tufts[count++];p.position=pos;p.startColor=Color.Lerp(new Color(.76f,.51f,.12f),new Color(1,.85f,.39f),(count%9)/8f);
        p.startSize=size;p.rotation3D=new Vector3(spin*.61f,spin,spin*.83f);p.startLifetime=p.remainingLifetime=1;
        return true;
    }
    void OnDestroy(){if(Current==this)Current=null;Destroy(funnel);Destroy(apertureSurface);Destroy(apertureTexture);Destroy(grassMesh);Destroy(leafMaterial);Destroy(curtainMesh);if(streamMaterials!=null)foreach(var mat in streamMaterials)Destroy(mat);Destroy(hiccup);}
}
internal sealed class StormFlash : MonoBehaviour
{
    LineRenderer bolt;float next,off;
    void Start(){
        StormForest.Begin(this);
        foreach(var renderer in FindObjectsByType<ProceduralNatureRenderer>(FindObjectsSortMode.None))
        {
            if (renderer.gameObject.scene != gameObject.scene || renderer.RepresentsGrass) continue;
            var prefabs = renderer.CurrentPrefabs;
            var placements = renderer.CurrentPlacements;
            if (prefabs == null || placements == null) continue;
            var cache = new Dictionary<(int,int),Matrix4x4[]>();
            foreach(var p in placements)
            {
                if(p.PrefabIndex < 0 || p.PrefabIndex >= prefabs.Count) continue;
                var prefab=prefabs[p.PrefabIndex];
                if(!prefab || !StormForest.IsTree(prefab.name)) continue;
                var key=(p.PrefabIndex, RecoveryWinterTrees.VariantAt(p.Position));
                if(!cache.TryGetValue(key,out var parts))
                {
                    var meshes=new List<ProceduralNatureRenderer.TreePiece>();
                    renderer.CollectTreePieces(prefab,p.Position,meshes);
                    parts=new Matrix4x4[meshes.Count];
                    for(int j=0;j<parts.Length;j++) parts[j]=meshes[j].Relative;
                    cache[key]=parts;
                }
                StormForest.Register(Matrix4x4.TRS(p.Position,p.Rotation,p.Scale),parts);
            }
        }
        bolt=GiftCastArt.Line(transform,new Color(.72f,.86f,1),.16f,9);bolt.enabled=false;}
    void Update(){
        if(Time.time>=next){
            next=Time.time+UnityEngine.Random.Range(2.4f,4.5f);off=Time.time+.13f;
            Vector3 top=new Vector3(UnityEngine.Random.Range(-6f,6f),27,0);
            Vector3 bottom=new Vector3(UnityEngine.Random.Range(-5f,5f),1,3);
            for(int i=0;i<9;i++)bolt.SetPosition(i,Vector3.Lerp(top,bottom,i/8f)+Vector3.right*UnityEngine.Random.Range(-1.6f,1.6f));
        }
        bolt.enabled=Time.time<off;
    }
}


internal sealed class ToyRoverRide : MonoBehaviour
{
    static AudioClip melody;
    AudioSource music;
    Transform pinwheel, chassis;
    Quaternion rest;
    LineRenderer[] jets = new LineRenderer[2];
    ParticleSystem dust;
    bool boosting;
    internal static Vector2 RoadShake => RecoveryViewerGiftActor.Boosting ?
        new Vector2(Mathf.Sin(Time.time*52),Mathf.Cos(Time.time*43)) * Screen.height*.006f : Vector2.zero;
    void OnGUI(){
        if(boosting && Event.current.type==EventType.Repaint) RecoveryYeetCannon.DrawSpeedLines();
    }
    static Mesh heart;
    ParticleSystem tracks;
    Vector3 previous;
    float sinceMark;
    bool alternate;
    void LateUpdate(){
        Vector3 point=transform.TransformPoint(0,1.05f,-1.12f);
        float distance=Vector3.Distance(point,previous);
        if(!boosting && distance>.0001f && distance<4f){
            const float spacing=.51f;
            for(float at=spacing-sinceMark;at<=distance;at+=spacing){
                Vector3 stamp=Vector3.Lerp(previous,point,at/distance)+transform.right*(alternate?.19f:-.19f);
                var emit=new ParticleSystem.EmitParams{position=stamp,startSize=.55f,startLifetime=2.8f,
                    velocity=Vector3.up*.46f, rotation3D=new Vector3(-90,transform.eulerAngles.y,0),
                    startColor=alternate?new Color(1,.14f,.46f):new Color(1,.44f,.71f)};
                tracks.Emit(emit,1);alternate=!alternate;
            }
            sinceMark=(sinceMark+distance)%spacing;
        }
        previous=point;
    }
    void BuildTracks(){
        if(!heart){
            const int n=40;
            var verts=new Vector3[n+1];var tris=new int[n*6];
            for(int i=0;i<n;i++){
                float t=i*Mathf.PI*2/n, x=Mathf.Sin(t);
                verts[i+1]=new Vector3(16*x*x*x,0,13*Mathf.Cos(t)-5*Mathf.Cos(2*t)-2*Mathf.Cos(3*t)-Mathf.Cos(4*t))/30;
                int j=i*6;tris[j]=tris[j+3]=0;tris[j+1]=tris[j+5]=i+1;tris[j+2]=tris[j+4]=(i+1)%n+1;
            }
            heart=new Mesh{name="Rover heart tread",vertices=verts,triangles=tris};heart.RecalculateBounds();
        }
        var node=new GameObject("Rover heart tracks");node.transform.SetParent(transform,false);
        tracks=node.AddComponent<ParticleSystem>();tracks.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=tracks.main;main.simulationSpace=ParticleSystemSimulationSpace.World;main.startSpeed=0;main.maxParticles=100;main.startRotation3D=true;
        var emission=tracks.emission;emission.enabled=false;
        var shape=tracks.shape;shape.enabled=false;
        var fade=tracks.colorOverLifetime;fade.enabled=true;
        var gradient=new Gradient();
        gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                         new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(1,.67f),new GradientAlphaKey(0,1)});
        fade.color=gradient;
        var renderer=node.GetComponent<ParticleSystemRenderer>();renderer.renderMode=ParticleSystemRenderMode.Mesh;
        renderer.alignment=ParticleSystemRenderSpace.World;renderer.mesh=heart;renderer.sharedMaterial=GiftCastArt.Ink;
        previous=transform.TransformPoint(0,1.05f,-1.12f);
        tracks.Play();
    }
    void Update(){
        bool active=RecoveryViewerGiftActor.Boosting;
        if(active && !boosting) SahurImpactFeedback.TrackSweepHud(gameObject);
        boosting=active;
        music.pitch = Mathf.MoveTowards(music.pitch, active ? 1.5f : 1f, Time.deltaTime * 3f);
        pinwheel.Rotate(Vector3.up,Time.deltaTime*(active?800f:95f),Space.Self);
        float pulse=Mathf.Sin(Time.time*49f);
        if(chassis) chassis.localRotation=active?rest*Quaternion.Euler(pulse*1.6f,0,Mathf.Cos(Time.time*39)*2.7f):rest;
        for(int i=0;i<2;i++){
            var jet=jets[i];jet.enabled=active;
            if(active)jet.SetPosition(1,new Vector3((i==0?-1:1)*.44f,.12f,-2.6f-.45f*pulse));
        }
        var emission=dust.emission;emission.enabled=active;
    }
    void Start()
    {
        if(!melody){
            const int hz=22050, beat=5200;int[] notes={72,72,79,79,81,81,79,0,77,77,76,76,74,74,72,0,79,79,77,77,76,76,74,0,79,79,77,77,76,76,74,0,72,72,79,79,81,81,79,0,77,77,76,76,74,74,72,0};
            var data=new float[beat*notes.Length];
            for(int i=0;i<data.Length;i++){
                int note=notes[i/beat];if(note==0)continue;
                float t=(i%beat)/(float)hz, p=2*Mathf.PI*t*440*Mathf.Pow(2,(note-69)/12f);
                data[i]=(.55f*Mathf.Sin(p)+.20f*Mathf.Sin(p*2)+.10f*Mathf.Sin(p*3))*Mathf.Min(1,t*140)*Mathf.Exp(-t*16);
            }
            melody=AudioClip.Create("Twinkle Twinkle Little Star - toy bells",data.Length,1,hz,false);melody.SetData(data,0);RecoveryAudio.RegisterGenerated(melody);
        }
        music=gameObject.AddComponent<AudioSource>();music.clip=melody;music.volume=.22f;music.loop=true;music.Play();
        BuildTracks();
        var mast=GiftCastArt.Line(transform,new Color(1,.88f,.32f),.045f,2);
        mast.SetPosition(0,new Vector3(.45f,.85f,-.9f));mast.SetPosition(1,new Vector3(.45f,1.50f,-.9f));
        pinwheel=new GameObject("Toy pinwheel").transform;pinwheel.SetParent(transform,false);pinwheel.localPosition=new Vector3(.45f,1.50f,-.9f);
        chassis=transform.Find("Supplier model");if(chassis)rest=chassis.localRotation;
        for(int i=0;i<2;i++){
            int sign=i==0?-1:1;
            var loop=GiftCastArt.Line(pinwheel,new Color(1,.76f,.20f),.084f,24);loop.loop=true;
            for(int k=0;k<24;k++){float a=k*Mathf.PI/12;loop.SetPosition(k,new Vector3(sign*.29f+Mathf.Cos(a)*.29f,.12f+Mathf.Sin(a)*.20f,0));}
            var jet=jets[i]=GiftCastArt.Line(transform,Color.white,.45f,2);
            jet.transform.localPosition=new Vector3(sign*.48f,.65f,-1.04f);
            jet.startColor=new Color(1,.96f,.55f);jet.endColor=new Color(1,.18f,.02f,.35f);
            jet.endWidth=.02f;jet.enabled=false;
        }
        var dirt=new GameObject("Rear wheel grit");dirt.transform.SetParent(transform,false);
        dirt.transform.localPosition=new Vector3(0,.35f,-1.1f);dirt.transform.localRotation=Quaternion.Euler(-155f,0,0);
        dust=dirt.AddComponent<ParticleSystem>();var dm=dust.main;dm.simulationSpace=ParticleSystemSimulationSpace.World;
        dm.startSpeed=new ParticleSystem.MinMaxCurve(2,5);dm.startSize=new ParticleSystem.MinMaxCurve(.08f,.24f);
        dm.startLifetime=.65f;dm.gravityModifier=.8f;dm.startColor=new ParticleSystem.MinMaxGradient(new Color(.42f,.26f,.13f),new Color(.78f,.57f,.31f));
        var de=dust.emission;de.rateOverTime=75;de.enabled=false;
        dirt.GetComponent<ParticleSystemRenderer>().sharedMaterial=GiftCastArt.Ink;
        for(int i=0;i<3;i++){
            var star=GiftCastArt.Line(transform,Color.HSVToRGB(.12f+i*.22f,.8f,1),.035f,10);star.loop=true;
            star.transform.localPosition=new Vector3((i-1)*.42f,.78f,-1f);
            for(int j=0;j<10;j++){float a=j*Mathf.PI/5+Mathf.PI*.5f;star.SetPosition(j,new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*(j%2==0?.23f:.105f));}
        }
    }
}

internal sealed class SahurImpactFeedback : MonoBehaviour
{
    static float lastHit = -10f;
    static Texture2D atlas;
    bool fullScreenStars, kingHit, finisher;
    static Texture2D bonkOverlay, burstOverlay;
    static SahurImpactFeedback current;
    Vector3 projected;
    int projectedFrame=-1;
    internal static void Capture(Camera camera) {
        if(!current || current.view!=camera) return;
        current.projected=camera.WorldToScreenPoint(current.StarAnchor);
        current.projectedFrame=Time.frameCount;
    }
    Vector3 StarAnchor => head ? head.position+Vector3.up*.55f : transform.position+Vector3.up*1.95f;
    internal static Vector2 BroadcastShake => ComputeShake(true);
    static float lastTank=-10f; internal static float TankLens => Mathf.Pow(Mathf.Clamp01(1f-(Time.time-lastTank)/.38f),2f); internal static void TankShake(){var cfg=LocalPauseSettingsService.Instance?.EffectiveSettings;if(cfg!=null && (!cfg.screenShake || cfg.reducedMotion))return;lastTank=Time.time;BlastShake();} static float lastBlast = -10f;
    const float BlastDuration = .52f;
    static bool BlastActive => Time.time-lastBlast < BlastDuration;
    internal static void BlastShake() {
        lastBlast = Time.time;
        foreach(var player in FindObjectsByType<PhysicsPlayerController>(FindObjectsSortMode.None))
            if(player.IsOwner) { TrackSweepHud(player.gameObject); break; }
    }
    float start;
    Camera view;
    Transform head;
    SkinnedMeshRenderer body;
    MaterialPropertyBlock[] beforeTint;
    MaterialPropertyBlock[] flash;
    Color[] baseColors;
    static readonly int BaseColor=Shader.PropertyToID("_BaseColor");
    static readonly int LegacyColor=Shader.PropertyToID("_Color");
    static readonly Color hitRed=new Color(1f,.025f,.015f);
    Volume blur;
    VolumeProfile blurProfile;
    DepthOfField focus;
    UniversalAdditionalCameraData postCamera;
    bool enabledPost;
    void BeginBlur() {
        if(!view || !view.TryGetComponent(out postCamera)) return;
        if(!blur) {
            var holder=new GameObject("Sahur impact defocus");
            holder.transform.SetParent(transform,false);
            blur=holder.AddComponent<Volume>();
            blur.isGlobal=true;
            blur.priority=1000;
            blurProfile=ScriptableObject.CreateInstance<VolumeProfile>();
            blur.sharedProfile=blurProfile;
            focus=blurProfile.Add<DepthOfField>(true);
            focus.mode.Override(DepthOfFieldMode.Gaussian);
            focus.gaussianStart.Override(.05f);
            focus.gaussianEnd.Override(.55f);
            focus.highQualitySampling.Override(true);
        }
        if(!postCamera.renderPostProcessing) { enabledPost=true; postCamera.renderPostProcessing=true; }
        blur.enabled=true;
        focus.gaussianMaxRadius.Override(1.5f);
    }
    void EndBlur() {
        if(blur) blur.enabled=false;
        if(enabledPost && postCamera) postCamera.renderPostProcessing=false;
        enabledPost=false;
    }
    void BeginTint(SkinnedMeshRenderer target) {
        RestoreTint();
        if(!target) return;
        body=target;
        var materials=body.sharedMaterials;
        beforeTint=new MaterialPropertyBlock[materials.Length];
        flash=new MaterialPropertyBlock[materials.Length];
        baseColors=new Color[materials.Length];
        for(int i=0;i<materials.Length;i++) {
            beforeTint[i]=new MaterialPropertyBlock();
            body.GetPropertyBlock(beforeTint[i],i);
            flash[i]=new MaterialPropertyBlock();
            body.GetPropertyBlock(flash[i],i);
            if(flash[i].isEmpty) body.GetPropertyBlock(flash[i]);
            baseColors[i]=flash[i].HasColor(BaseColor)?flash[i].GetColor(BaseColor):materials[i].color;
        }
        ApplyTint(0);
    }
    void ApplyTint(float fade) {
        for(int i=0;i<flash.Length;i++) {
            var color=Color.Lerp(hitRed,baseColors[i],fade);
            flash[i].SetColor(BaseColor,color);
            flash[i].SetColor(LegacyColor,color);
            body.SetPropertyBlock(flash[i],i);
        }
    }
    void RestoreTint() {
        if(beforeTint==null) return;
        if(body) for(int i=0;i<beforeTint.Length;i++)
            body.SetPropertyBlock(beforeTint[i].isEmpty?null:beforeTint[i],i);
        beforeTint=null;
    }
    readonly List<RectTransform> widgets = new List<RectTransform>();
    readonly List<Vector2> offsets = new List<Vector2>();

    static Vector2 Shake => ComputeShake(false);
    static Vector2 ComputeShake(bool camera) {
            float age=Time.time-lastBlast;
            float kick=Mathf.Pow(Mathf.Clamp01(1-age/BlastDuration),1.4f)*Screen.height*(Time.time-lastTank<BlastDuration ? (camera ? .075f / 3f : .075f) : .035f);
            return new Vector2(Mathf.Cos(age*61),Mathf.Cos(age*47)*.8f)*kick + ToyRoverRide.RoadShake + RecoveryRapidSweep.ShakeOffset;
        }
    internal static Matrix4x4 Translation {
        get {
            float zoom = RecoveryHayCountHud.HudPulse(out var shift) * .025f;
            var pivot = new Vector2(Screen.width * .5f, Screen.height * .5f);
            return Matrix4x4.TRS(Shake + shift - pivot * zoom, Quaternion.identity, new Vector3(1 + zoom, 1 + zoom, 1));
        }
    }
    internal readonly struct GuiScope : IDisposable {
        readonly Matrix4x4 previous;
        internal GuiScope(Matrix4x4 original) { previous = original; GUI.matrix = Translation * original; }
        public void Dispose() { GUI.matrix = previous; }
    }
    internal static GuiScope OffsetGui() => new GuiScope(GUI.matrix);

    internal static void Play(Transform player, SkinnedMeshRenderer skin, bool fillScreen = false,
        float power = 1f, bool kingHit = false, bool finisher = false) {
        var feedback = player.GetComponent<SahurImpactFeedback>();
        if (!feedback) feedback = player.gameObject.AddComponent<SahurImpactFeedback>();
        current=feedback;
        feedback.start = lastHit = Time.time;
        feedback.fullScreenStars = fillScreen;
        feedback.kingHit = kingHit;
        feedback.finisher = finisher;
        if (feedback.beforeTint == null || feedback.body != skin) feedback.BeginTint(skin);
        else feedback.ApplyTint(0f);
        var controller = player.GetComponent<PhysicsPlayerController>();
        feedback.view = controller.ViewCamera;
        feedback.BeginBlur();
        GameplayCameraShake.Install(controller);
        GameplayCameraShake.Impulse(player.position,12f,.7f*power,kingHit && !finisher ? .11f : fillScreen || finisher ? .32f : .22f);
        var mole=player.GetComponentInChildren<NativeMolePlayer>();
        var rig = player.GetComponentInChildren<Animator>();
        if(mole) feedback.head=mole.BeeHead;
        else if (rig && rig.isHuman) feedback.head = rig.GetBoneTransform(HumanBodyBones.Head);
        LoadStars();
        if (feedback.widgets.Count == 0) feedback.TrackWidgets();
    }
    internal static void TrackSweepHud(GameObject player) {
        var feedback = player.GetComponent<SahurImpactFeedback>();
        if (!feedback) feedback = player.AddComponent<SahurImpactFeedback>();
        feedback.TrackWidgets();
    }
    void TrackWidgets() {
        RestoreWidgets();
        widgets.Clear();
        offsets.Clear();
        foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) {
            if (!canvas.isRootCanvas || canvas.renderMode == RenderMode.WorldSpace) continue;
            foreach (Transform child in canvas.transform) {
                if (!(child is RectTransform rect)) continue;
                widgets.Add(rect);
                offsets.Add(Vector2.zero);
            }
        }
    }
    void RestoreWidgets() {
        for (int i=0;i<widgets.Count;i++) {
            if (widgets[i]) widgets[i].anchoredPosition -= offsets[i];
            offsets[i] = Vector2.zero;
        }
    }
    void LateUpdate() {
        RestoreWidgets();
        float age = Time.time - start;
        if(blur && blur.enabled) {
            float strength=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.035f,.19f,age));
            if(strength<=0) EndBlur();
            else focus.gaussianMaxRadius.value=1.5f*strength;
        }
        if(beforeTint!=null) {
            float fade=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.025f,kingHit && !finisher ? .108f : .9f,age));
            if(fade>=1) RestoreTint();
            else ApplyTint(fade);
        }
        if (BlastActive || Time.time-lastHit < .22f || RecoveryRapidSweep.Powered || RecoveryViewerGiftActor.Boosting) {
            var shift = Shake;
            for(int i=0;i<widgets.Count;i++) {
                var rect = widgets[i];
                if(!rect) continue;
                var canvas = rect.parent.GetComponent<Canvas>();
                if(!canvas) continue;
                offsets[i] = new Vector2(shift.x,-shift.y)/Mathf.Max(.01f,canvas.scaleFactor);
                rect.anchoredPosition += offsets[i];
            }
        } else { widgets.Clear(); offsets.Clear(); }
        if(!BlastActive && age>=2.4f && Time.time-lastHit >= .22f && !RecoveryRapidSweep.Powered && !RecoveryViewerGiftActor.Boosting) Destroy(this);
    }
    void OnDisable() { RestoreWidgets(); RestoreTint(); EndBlur(); }
    void OnDestroy() { if(blur) Destroy(blur.gameObject); if(focus) Destroy(focus); if(blurProfile) Destroy(blurProfile); }
    void OnGUI() {
        if (!atlas || !view || Event.current.type != EventType.Repaint) return;
        Vector3 screen = projectedFrame==Time.frameCount ? projected : view.WorldToScreenPoint(StarAnchor);
        if(screen.z<=0) return;
        float width = 2f * Mathf.Clamp(Screen.height*.16f,50,185);
        float height = width*91/185;
        int frame = Mathf.FloorToInt((Time.time-start)*30)%36;
        GUI.DrawTextureWithTexCoords(new Rect(screen.x-width/2,Screen.height-screen.y-height/2,width,height),
            atlas,new Rect(frame%6/6f,(5-frame/6)/6f,1f/6,1f/6));
        float age = Time.time - start;
        var origin = new Vector2(screen.x,Screen.height-screen.y);
        if (fullScreenStars || finisher) DrawScreenImpact(origin,age,finisher);
        if (fullScreenStars) SahurDizzySymbols.Draw(origin,age);
    }

    static void LoadStars(){
        if (!atlas) {
            string path = Path.Combine(GiftCastArt.Folder,"Sahur-stars.png");
            if (File.Exists(path)) {
                atlas = new Texture2D(2,2);
                atlas.LoadImage(File.ReadAllBytes(path),true);
            }
        }
    }
    static Texture2D LoadImpact(bool ending){
        Texture2D image = ending ? burstOverlay : bonkOverlay;
        if (!image)
        {
            string path = Path.Combine(GiftCastArt.Folder,ending ? "Sahur-screen-burst.png" : "Sahur-screen-bonk.png");
            if (!File.Exists(path)) return null;
            image = new Texture2D(2,2,TextureFormat.RGBA32,false);
            image.LoadImage(File.ReadAllBytes(path),true);
            if (ending) burstOverlay = image;
            else bonkOverlay = image;
        }
        return image;
    }
    internal static void PrepareBuildingHit(){
        LoadStars();
        LoadImpact(false);
    }
    // Share the artwork without starting the gift's HUD shake or blur.
    internal static void DrawBuildingHit(Camera view,Vector3 wall,Vector3 anchor,float elapsed){
        if(!view || elapsed<0 || elapsed>=1.2f || Event.current.type!=EventType.Repaint)return;
        var screen=view.WorldToScreenPoint(anchor);
        if(screen.z<=0)return;
        var origin=new Vector2(screen.x,Screen.height-screen.y);
        var point=view.WorldToScreenPoint(wall);
        if(point.z>0 && elapsed<.25f){
            float size=Screen.height*.135f;
            var box=new Rect(point.x-size*.5f,Screen.height-point.y-size*.5f,size,size);
            var color=GUI.color;GUI.color=new Color(1,1,1,1-Mathf.InverseLerp(.16f,.25f,elapsed));
            if(bonkOverlay)GUI.DrawTexture(box,bonkOverlay,ScaleMode.ScaleToFit);
            SlingArt.Text(box,SlingArt.L(12),size*.19f);GUI.color=color;
        }
        if(!atlas)return;
        float width=Mathf.Clamp(Screen.height*.28f,90,380),height=width*atlas.height/atlas.width;
        int frame=Mathf.Min(35,Mathf.FloorToInt(elapsed*30));
        var old=GUI.color;
        GUI.color=new Color(1,1,1,1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.88f,1.2f,elapsed)));
        GUI.DrawTextureWithTexCoords(new Rect(origin.x-width*.5f,origin.y-height,width,height),
            atlas,new Rect(frame%6/6f,(5-frame/6)/6f,1f/6,1f/6));
        GUI.color=old;
    }

    static void DrawScreenImpact(Vector2 origin,float age,bool ending)
    {
        float lifetime = ending ? .35f : .38f;
        if (age < 0f || age >= lifetime) return;
        var image=LoadImpact(ending);
        if(!image)return;
        float reach = 1-Mathf.Pow(1-Mathf.Clamp01(age/(ending ? .12f : .19f)),3);
        float diagonal = Mathf.Sqrt(Screen.width*Screen.width+Screen.height*Screen.height);
        float span = Mathf.Lerp(Screen.height*.25f,diagonal*(ending ? 1.45f : .86f),reach);
        if (ending) origin = Vector2.Lerp(origin,new Vector2(Screen.width*.5f,Screen.height*.5f),reach*.77f);
        Color previous = GUI.color;
        GUI.color = new Color(1,1,1,1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(ending ? .075f : .10f,lifetime,age)));
        GUI.DrawTexture(new Rect(origin.x-span*.5f,origin.y-span*.5f,span,span),image);
        GUI.color = previous;
    }
}
