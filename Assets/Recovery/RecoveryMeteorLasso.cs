using System.Collections.Generic;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

[DefaultExecutionOrder(350)]
public sealed class RecoveryMeteorLasso : MonoBehaviour
{
    public const string GiftName = "MeteorLasso";
    public const float IntroDuration = 1.8f;
    const float DescentExtension = .65f;
    const float SequenceEnd = 9.8f+DescentExtension;
    public const float Duration = IntroDuration+SequenceEnd;
    const float SpaceCut = -.65f, SpaceCatch = .66f, DescentCut = 1.01f;
    const float Catch=2.42f+DescentExtension, Release=4.50f+DescentExtension, Entry=5.05f+DescentExtension, Exit=5.67f+DescentExtension;
    internal RecoveryViewerGifts.Sender GiftSender;
    internal Transform Meteor => stone;
    internal bool VerifySettlement { get; set; }
    internal bool ProfileWithoutSparks { get; set; }
    internal long SettlementHayDelta { get; private set; }
    internal int SettledColumnSteps => settledColumns;
    internal int ScorchedSurfaceColumns => scorchedColumns.Count;
    public static RecoveryMeteorLasso Active { get; private set; }
    PhysicsPlayerController owner;
    HaystackDirector pile;
    Camera eye;
    Transform stage,stone,actor;
    Vector3 spaceAnchor;
    const int MeteorSparkCount = 180, ImpactSparkCount = 42;
    readonly List<Vector3> sparkVertices = new List<Vector3>(900);
    readonly List<int>[] sparkFaces = { new List<int>(2200), new List<int>(2200) };
    Mesh sparkMesh;
    Vector3 peak,right,toward,station,exitDir,savedEye;
    Quaternion savedLook;
    float radius, orbit, size, t, savedLens, savedNear;
    int savedMask,cuts,removed;
    bool rendering;
    readonly Vector3[] path=new Vector3[17];
    RecoveryEngravingFlames fire;
    const float CollapseStart=7.12f+DescentExtension, CollapseEnd=9.18f+DescentExtension;
    float bore,fireCredit,releaseHeight;
    float CutRadius => bore*.74f;

    readonly HashSet<int> cutColumns = new HashSet<int>();
    readonly HashSet<int> scorchedColumns = new HashSet<int>();
    int settleSteps;
    readonly List<Vector3> burnContacts = new List<Vector3>();
    int settledColumns;
    readonly Vector3[] sole=new Vector3[2];
    Terrain[] terrainTiles;
    readonly List<Object> owned=new List<Object>();
    readonly System.Random dice=new System.Random(3751);
    LineRenderer rope,loop,wake,ember,outerWake,hotWake;

    float impactAt = float.PositiveInfinity;
    Vector3 impactCenter;
    Mesh facet;
    AudioSource sound;
    Light rim;
    struct Chip { public Transform shape; public Vector3 start,velocity,size; public float birth,life; public bool smoke; }
    readonly List<Chip> chips=new List<Chip>();
    float Rand(float a,float b)=>Mathf.Lerp(a,b,(float)dice.NextDouble());
    static float Ease(float a,float b,float x)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));

    public void Begin(PhysicsPlayerController player,HaystackDirector director)
    {
        owner=player;pile=director;eye=player.ViewCamera;Active=this;
        stage=new GameObject("Meteor Lasso").transform;
        radius=Mathf.Max(3,pile.DomeRadius);
        Vector3 center=pile.DomeCenterWorld;
        toward=Vector3.ProjectOnPlane(eye.transform.position-center,Vector3.up).normalized;
        if(toward.sqrMagnitude<.5f)toward=Vector3.back;
        right=Vector3.Cross(Vector3.up,-toward);
        peak=center;peak.y=Surface(peak);
        orbit=Mathf.Clamp(radius*.48f,4.7f,9.5f);size=orbit*.18f;
        station=center+toward*(radius+orbit*1.32f+size*1.7f)-right*orbit;
        terrainTiles=Terrain.activeTerrains;
        station.y=Ground(station)+.05f;
        exitDir=-toward;
        float height=Mathf.Max(1,pile.DomeHeight);
        bore=Mathf.Max(.38f,Mathf.Min(radius*.21f,height*.23f));
        releaseHeight = ChooseCutHeight(center);
        Vector3 axisCenter = new Vector3(center.x,releaseHeight,center.z);
        for(int i=0;i<path.Length;i++)
            path[i]=axisCenter+exitDir*(radius*Mathf.Lerp(-1.05f,1.05f,i/(float)(path.Length-1)));
        facet=RockMesh();owned.Add(facet);
        Material lava = Paint(new Color(1,.23f,.024f),true);
        stone = Shape("Meteorite",lava,stage);
        Mesh meteorite = MeteoriteMesh();
        owned.Add(meteorite);
        stone.GetComponent<MeshFilter>().sharedMesh = meteorite;
        stone.GetComponent<MeshRenderer>().sharedMaterials = new[]{
            Paint(new Color(.20f,.18f,.165f)), Paint(new Color(.30f,.264f,.218f)),
            Paint(new Color(.115f,.106f,.10f)), Paint(new Color(.36f,.19f,.105f))
        };
        size=Mathf.Min(size,bore*.54f);stone.localScale=Vector3.one*size;
        var sparkGold = Paint(new Color(1,.70f,.25f),true);
        var sparkOrange = Paint(new Color(1,.27f,.04f),true);
        var sparkBatch = new GameObject("Meteor sparks");
        sparkBatch.transform.SetParent(stage,false);
        sparkMesh = new Mesh{name="Meteor spark batch"};
        sparkMesh.MarkDynamic();
        owned.Add(sparkMesh);
        sparkBatch.AddComponent<MeshFilter>().sharedMesh = sparkMesh;
        var sparkRenderer = sparkBatch.AddComponent<MeshRenderer>();
        sparkRenderer.sharedMaterials = new[]{sparkGold,sparkOrange};
        sparkRenderer.shadowCastingMode = ShadowCastingMode.Off;
        sparkRenderer.receiveShadows = false;
        var hemp=Paint(new Color(1,.69f,.32f),true);
        rope=Line("Lasso lead",hemp,32);loop=Line("Running noose",hemp,38);
        wake=Line("Flame wake",lava,40);ember=Line("Golden wake",Paint(new Color(1,.78f,.24f),true),40);
        outerWake=Line("Outer plasma trail",Paint(new Color(.92f,.24f,.065f),true),40);
        hotWake=Line("White-hot wake",Paint(new Color(1,.91f,.62f),true),40);
        var roster=FindFirstObjectByType<RecoveryStreamerClones>(FindObjectsInactive.Include);
        int slot=CampaignProgressService.Instance?CampaignProgressService.Instance.ActiveStreamerAvatar:0;
        actor=roster?roster.TakeCinematicActor(slot,stage):null;
        if(!actor)actor=stage.gameObject.AddComponent<RecoveryStreamerClones>().BuildLassoActor(player);
        if(actor){
            actor.localScale=Vector3.one*1.38f;actor.position=station;
            var skin=actor.GetChild(0).GetComponent<SkinnedMeshRenderer>();
            var binds=skin.sharedMesh.bindposes;
            for(int i=0;i<2;i++){
                var foot=binds[8+i].inverse.MultiplyPoint3x4(Vector3.zero);
                foot.y=skin.sharedMesh.bounds.min.y;
                sole[i]=binds[8+i].MultiplyPoint3x4(foot);
            }
        }
        BuildSpace();
        BuildChips(exitDir);
        Debug.Log($"[MeteorLasso] center cut Y={releaseHeight:F2} radius={CutRadius:F2}");
        var cloud=Paint(new Color(.046f,.060f,.087f),true);
        for(int i=0;i<22;i++){
            float a=i*2.39996f;
            Vector3 direction=right*Mathf.Cos(a)+toward*Mathf.Sin(a);
            var bank=Shape("Storm cloud bank",cloud,stage);
            bank.position=peak+direction*(radius*Rand(4.8f,7.4f))+Vector3.up*radius*Rand(1.1f,2.65f);
            bank.localScale=new Vector3(Rand(.7f,1.6f),Rand(.065f,.16f),Rand(.6f,1.1f))*radius;
        }
        fire=stage.gameObject.AddComponent<RecoveryEngravingFlames>();fire.Initialize();
        rim=new GameObject("Meteor firelight").AddComponent<Light>();rim.transform.SetParent(stage,false);
        rim.color=new Color(1,.47f,.21f);rim.range=orbit*4;rim.intensity=6;
        sound=stage.gameObject.AddComponent<AudioSource>();var clip=Soundtrack();owned.Add(clip);sound.clip=clip;t=-IntroDuration;sound.Play();PrepareIntroMovie();
        RenderPipelineManager.beginCameraRendering+=BeforeCamera;
        RenderPipelineManager.endCameraRendering+=AfterCamera;
        Frame();
        Debug.Log("[MeteorLasso] storm sequence started; third person actor="+(actor!=null));
    }
    void BuildSpace()
    {
        spaceAnchor = OrbitPoint(Catch)+Vector3.up*2900f;
        var starWhite = Paint(new Color(.78f,.86f,1),true);
        var starBlue = Paint(new Color(.45f,.62f,.94f),true);
        var random = new System.Random(731);
        for(int i=0;i<115;i++){
            float x = ((float)random.NextDouble()-.5f)*260f;
            float y = ((float)random.NextDouble()-.5f)*115f;
            float depth = 55f+(float)random.NextDouble()*120f;
            var star = Shape("Distant star",i%4==0?starBlue:starWhite,stage);
            star.position = spaceAnchor+right*x+Vector3.up*y-toward*depth;
            float scale = Mathf.Lerp(.045f,.25f,(float)random.NextDouble());
            star.localScale = Vector3.one*scale;
        }
    }
    float Surface(Vector3 p)
    {
        if(pile.PhysicsHay!=null)return pile.PhysicsHay.SurfaceHeight(p);
        Vector3 c=pile.DomeCenterWorld;
        return c.y+pile.DomeHeight*Mathf.Sqrt(Mathf.Clamp01(1-Vector3.ProjectOnPlane(p-c,Vector3.up).sqrMagnitude/(radius*radius)));
    }
    float Ground(Vector3 p)
    {
        foreach(var terrain in terrainTiles){
            if(!terrain)continue;
            Vector3 d=p-terrain.transform.position, ext=terrain.terrainData.size;
            if(d.x>=0 && d.z>=0 && d.x<=ext.x && d.z<=ext.z)
                return terrain.SampleHeight(p)+terrain.transform.position.y;
        }
        return pile.DomeCenterWorld.y;
    }
    float ChooseCutHeight(Vector3 center)
    {
        float ground = station.y;
        for(int i=0;i<9;i++)
            ground = Mathf.Max(ground,Ground(center+exitDir*(radius*Mathf.Lerp(-1.05f,1.05f,i/8f))));
        float minimum = ground+Mathf.Max(1.5f,bore*.74f);
        var tops = new List<float>();
        bool physical = pile.UsesPhysicsPile;
        for(int cell=0;cell<pile.CellCount;cell++){
            Vector3 surface = pile.GetCellSurfaceWorld(cell,out _);
            Vector3 offset = surface-center;
            if(Mathf.Abs(Vector3.Dot(offset,right))>CutRadius ||
                Mathf.Abs(Vector3.Dot(offset,exitDir))>radius*.58f)
                continue;

            if(physical){
                float top = Surface(surface);
                if(top>minimum)tops.Add(top);
                continue;
            }

            int occupied = pile.GetCellVerticalOccupancy(cell);
            for(int layer=15;layer>=0;layer--){
                if((occupied&(1<<layer))==0)continue;
                float top = Mathf.Lerp(center.y,surface.y,(layer+.75f)/16);
                if(top>minimum)tops.Add(top);
                break;
            }
        }
        if(tops.Count==0)return minimum;
        tops.Sort();
        // Ignore isolated tall wisps and graze the upper layers of the central strip.
        float upperSurface = tops[Mathf.FloorToInt((tops.Count-1)*.81f)];
        return Mathf.Max(minimum,upperSurface-CutRadius*1.05f);
    }
    void DarkenImpactSurface()
    {
        if(burnContacts.Count==0)return;
        float low=float.PositiveInfinity,high=float.NegativeInfinity;
        foreach(Vector3 point in burnContacts){
            float along=Vector3.Dot(point-path[0],exitDir);
            low=Mathf.Min(low,along);
            high=Mathf.Max(high,along);
        }
        for(int i=0;i<4;i++){
            float along=Mathf.Lerp(low,high,i/3f);
            Vector3 center=Vector3.zero;
            int count=0;
            foreach(Vector3 point in burnContacts){
                if(Mathf.Abs(Vector3.Dot(point-path[0],exitDir)-along)>CutRadius*.64f)continue;
                center+=point;
                count++;
            }
            if(count==0)continue;
            var patch=new GameObject("Meteor contact scorch");
            patch.transform.SetParent(pile.transform,false);
            var mark=patch.AddComponent<RecoveryEngravingMark>();
            mark.Scorched=true;
            mark.Center=center/count;
            mark.Radius=CutRadius*1.12f;
            Destroy(patch,90f);
        }
    }
    void SettleRoof()
    {
        if(t<CollapseStart)return;
        // Apply successive gravity steps so the underside of the roof descends into the bore.
        float elapsed = Mathf.InverseLerp(CollapseStart,CollapseEnd,t);
        int steps = Mathf.FloorToInt(16*elapsed*elapsed);
        while(settleSteps<steps){
            long before = VerifySettlement ? pile.RemainingPileHay : 0;
            settledColumns += pile.SettleMeteorColumnsServer(cutColumns);
            if(VerifySettlement)SettlementHayDelta += System.Math.Abs(pile.RemainingPileHay-before);
            settleSteps++;
            if(settleSteps==16 && pile.UsesPhysicsPile)DarkenImpactSurface();
        }
    }
    Mesh MeteoriteMesh()
    {
        const int rings = 18, sides = 32;
        var vertices = new List<Vector3>();
        var faces = new[] {new List<int>(),new List<int>(),new List<int>(),new List<int>()};
        for(int r=0;r<=rings;r++){
            float latitude = Mathf.PI*r/rings;
            for(int j=0;j<sides;j++){
                float longitude = Mathf.PI*2*(j+.28f*(r%2))/sides;
                Vector3 n = new Vector3(Mathf.Sin(latitude)*Mathf.Cos(longitude),Mathf.Cos(latitude),Mathf.Sin(latitude)*Mathf.Sin(longitude));
                float texture = Mathf.PerlinNoise(n.x*5.2f+n.z*2.1f+11,n.y*5.2f+7);
                float ridge = Mathf.Sin(n.x*4+n.y*2)*Mathf.Cos(n.z*4-n.y);
                float dimple = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.47f,.85f,texture));
                float contour = 1 + ridge*.13f - dimple*.19f + n.z*.08f;
                vertices.Add(Vector3.Scale(n*contour,new Vector3(1.16f,.87f,.94f)));
            }
        }

        void AddFace(int a,int b,int c)
        {
            Vector3 center = (vertices[a]+vertices[b]+vertices[c])/3;
            float grain = Mathf.PerlinNoise(center.x*10+2,center.y*8+center.z*5+12);
            float heat = Mathf.PerlinNoise(center.z*9+4,center.y*11+center.x*2+8);
            int slot = heat>.72f && center.x>.34f ? 3 : grain<.32f ? 2 : grain>.64f ? 1 : 0;
            var group = faces[slot];
            group.Add(a);
            bool outward = Vector3.Dot(Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]),center)>0;
            group.Add(outward?b:c);
            group.Add(outward?c:b);
        }

        for(int r=0;r<rings;r++)for(int j=0;j<sides;j++){
            int a = r*sides+j;
            int b = r*sides+(j+1)%sides;
            if(r>0)AddFace(a,b,a+sides);
            if(r<rings-1)AddFace(b,b+sides,a+sides);
        }
        var mesh = new Mesh{name="Pitted meteorite"};
        mesh.SetVertices(vertices);
        mesh.subMeshCount=faces.Length;
        for(int i=0;i<faces.Length;i++)mesh.SetTriangles(faces[i],i);
        mesh.RecalculateNormals();
        return mesh;
    }
    Mesh RockMesh()
    {
        Vector3[] points=new Vector3[10]; points[0]=new Vector3(.08f,1,0); points[9]=new Vector3(-.11f,-.86f,.03f);
        for(int i=0;i<8;i++){float a=i*Mathf.PI/4;points[i+1]=new Vector3(Mathf.Cos(a)*Rand(.78f,1.12f),Rand(-.28f,.29f),Mathf.Sin(a)*Rand(.85f,1.15f));}
        var verts=new List<Vector3>();
        for(int i=0;i<8;i++){int a=1+i,b=1+(i+1)%8;verts.AddRange(new[]{points[0],points[b],points[a],points[9],points[a],points[b]});}
        var mesh=new Mesh{name="Split basalt facets"}; mesh.SetVertices(verts);
        var ids=new int[verts.Count]; for(int i=0;i<ids.Length;i++)ids[i]=i;
        mesh.SetTriangles(ids,0);mesh.RecalculateNormals();return mesh;
    }
    Material Paint(Color color,bool unlit=false)
    {
        var shader=Shader.Find(unlit?"Universal Render Pipeline/Unlit":"Universal Render Pipeline/Lit")??Shader.Find("Sprites/Default");
        var m=new Material(shader);m.color=RecoveryWinterPalette.Saturate(color,1.32f);owned.Add(m);return m;
    }
    Transform Shape(string label,Material m,Transform parent)
    {
        var obj=new GameObject(label);obj.transform.SetParent(parent,false);
        obj.AddComponent<MeshFilter>().sharedMesh=facet;obj.AddComponent<MeshRenderer>().sharedMaterial=m;
        return obj.transform;
    }
    LineRenderer Line(string label,Material m,int count)
    {
        var obj=new GameObject(label);obj.transform.SetParent(stage,false);
        var line=obj.AddComponent<LineRenderer>();line.sharedMaterial=m;line.positionCount=count;
        line.shadowCastingMode=ShadowCastingMode.Off;line.receiveShadows=false;return line;
    }
    void BuildChips(Vector3 downhill)
    {
        var hay=Paint(new Color(.78f,.52f,.18f)); var chaff=Paint(new Color(.96f,.78f,.39f));
        // Fragments peel away from the same roof that is being lowered by the server.
        for(int i=0;i<80;i++){
            Vector3 p=Vector3.Lerp(path[1],path[path.Length-2],Rand(0,1))+right*bore*Rand(-1.22f,1.22f);
            p.y=Surface(p);
            float start=CollapseStart+Rand(.03f,1.53f);
            var flake=Shape("Falling roof straw",i%3==0?hay:chaff,stage);flake.gameObject.SetActive(false);
            chips.Add(new Chip{shape=flake,start=p,birth=start,life=Rand(.48f,.94f),size=new Vector3(.042f,.009f,.018f)*radius,
                velocity=-right*Vector3.Dot(p-pile.DomeCenterWorld,right)*1.2f});
        }
        var ash=Paint(new Color(.47f,.42f,.36f),true);
        for(int i=0;i<112;i++)
        {
            bool smoke=i%8==0, bulky=i%5==0;
            int section=i<28?0:dice.Next(path.Length);
            float birth=Entry+section*(Exit-Entry)/(path.Length-1)+Rand(0,.12f);
            if(i>100)birth=Rand(Exit+.2f,Exit+1.4f);
            var shape=Shape(smoke?"Smoke":bulky?"Sheared hay":"Chaff",smoke?ash:bulky?hay:chaff,stage);
            var size=smoke?Vector3.one*.028f:bulky?new Vector3(.026f,.012f,.018f):new Vector3(.053f,.006f,.009f);
            shape.gameObject.SetActive(false);
            chips.Add(new Chip{shape=shape,size=size*radius*Rand(.6f,1.2f),birth=birth,life=smoke?1.55f:bulky?1.25f:Rand(.85f,1.9f),smoke=smoke,
                start=path[section]+right*bore*(i%2==0?-1:1)*Rand(.69f,.94f),
                velocity=radius*(downhill*Rand(.13f,.46f)+Vector3.up*(smoke?.16f:Rand(.16f,.42f)))});
        }
    }
    float Angle(float seconds)
    {
        float u=Mathf.InverseLerp(Catch,Release,seconds);
        const float initial = 2.75f*.33f;
        const float terminal = 5f*(Release-Catch);
        const float acceleratingTurns = 3.75f-initial;
        float turns = .25f+initial*u+acceleratingTurns*Mathf.Pow(u,(terminal-initial)/acceleratingTurns);
        return turns*Mathf.PI*2;
    }
    Vector3 OrbitPoint(float seconds)
    {
        float a=Angle(seconds);
        Vector3 point = station+right*(orbit*Mathf.Cos(a))-toward*(orbit*Mathf.Sin(a));
        point.y = releaseHeight+orbit*.23f*(1-Mathf.Cos(a));
        return point;
    }
    Vector3 Flight(float s)
    {
        if(s<DescentCut)
            return spaceAnchor-right*((s-SpaceCatch)*orbit*2.2f);
        if(s<Catch){
            float travel = Mathf.InverseLerp(DescentCut,Catch,s);
            Vector3 distant = spaceAnchor-right*((DescentCut-SpaceCatch)*orbit*2.2f);
            Vector3 capture = OrbitPoint(Catch);
            float remaining = 1-travel;
            float descent = 1-Mathf.Pow(remaining,5f)*(1+5f*travel);
            Vector3 incoming = -right*(orbit*2.2f);
            Vector3 swing = (OrbitPoint(Catch+.002f)-capture)/.002f;
            float interval = Catch-DescentCut;
            // Match the incoming space pass and the first swing at their respective joins.
            return Vector3.Lerp(distant,capture,descent)
                +incoming*(interval*travel*remaining*remaining)
                -swing*(interval*travel*travel*remaining);
        }
        if(s<=Release)return OrbitPoint(s);
        if(s<Entry)
            return Vector3.Lerp(OrbitPoint(Release),path[0],Mathf.InverseLerp(Release,Entry,s));
        float progress = (s-Entry)/(Exit-Entry);
        return Vector3.LerpUnclamped(path[0],path[path.Length-1],progress);
    }
    void PoseActor()
    {
        if(!actor)return;
        float spin=Ease(Catch,Catch+.32f,t)*(1-Ease(Release,Release+.48f,t));
        float wind=Ease(-IntroDuration,-1.41f,t)*(1-Ease(-1.38f,-1.13f,t));
        float cast=Ease(-1.34f,-.92f,t)*(1-Ease(-.84f,SpaceCut,t));
        float catchLoad=Ease(Catch-.05f,Catch+.13f,t)*(1-Ease(Catch+.15f,Catch+.52f,t));
        float release=Ease(Release-.15f,Release+.06f,t)*(1-Ease(Release+.09f,Release+.58f,t));
        Vector3 radial=t<SpaceCut ? toward : Vector3.ProjectOnPlane(Flight(Mathf.Min(t,Release))-station,Vector3.up).normalized;
        float phase=Angle(t),step=Mathf.Sin(phase*2);
        float followThrough = Ease(Release-.035f, Release+.04f, t);
        radial = Vector3.Slerp(radial, exitDir, followThrough);
        float twist=(spin*(17+11*step)+wind*36-cast*18)*(1-followThrough);
        var yaw=Quaternion.LookRotation(radial)*Quaternion.Euler(0,twist,0);
        float dip=wind*.13f+spin*(.12f+.09f*Mathf.Abs(step))+catchLoad*.16f;
        actor.position=station-radial*(.28f*spin+.13f*catchLoad)+yaw*Vector3.right*(step*.12f*spin)-Vector3.up*dip;
        actor.rotation=yaw*Quaternion.Euler(-12*spin+release*19,0,spin*step*8+wind*10);
        float footCorrection=float.NegativeInfinity;
        for(int i=0;i<2;i++){
            float side=i==0?-1:1;
            Transform arm=actor.GetChild(i+1),fore=arm.GetChild(0);
            Vector3 grip=actor.position+Vector3.up*(1.12f+.23f*cast+.12f*spin)
                +radial*(.54f+.21f*cast-.16f*catchLoad)+actor.right*(side*.12f);
            grip+=actor.right*(side*.31f*wind)+Vector3.up*((i==1?.43f:-.13f)*wind+cast*.75f);
            grip+=exitDir*release*(i==1?.42f:.20f)+Vector3.up*release*.21f;
            Vector3 aim=grip-arm.position;float upper=Vector3.Distance(arm.position,fore.position);
            float lower=Vector3.Distance(fore.position,fore.GetChild(0).position);
            float d=Mathf.Clamp(aim.magnitude,Mathf.Abs(upper-lower)+.002f,upper+lower-.001f);
            Vector3 dir=aim.normalized,pole=Vector3.ProjectOnPlane(actor.right*side-Vector3.up*.65f,dir).normalized;
            float along=(upper*upper+d*d-lower*lower)/(2*d);
            Vector3 elbow=arm.position+dir*along+pole*Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
            arm.rotation=Quaternion.LookRotation(elbow-arm.position,actor.up);
            fore.rotation=Quaternion.LookRotation(arm.position+dir*d-elbow,actor.up);
            Transform thigh=actor.GetChild(4+i),shin=thigh.GetChild(0);
            float lift=Mathf.Max(0,side*step)*spin;
            thigh.localRotation=Quaternion.Euler(-14-25*lift-10*catchLoad+side*release*14,-twist*.35f,side*10);
            shin.localRotation=Quaternion.Euler(18+42*lift+19*catchLoad,0,0);
            var shoe=shin.TransformPoint(sole[i]);footCorrection=Mathf.Max(footCorrection,Ground(shoe)-shoe.y);
        }
        actor.position+=Vector3.up*(footCorrection+.018f);
    }
    void UpdateMeteorSparks()
    {
        const float lifetime = .34f;
        for(int i=0;i<MeteorSparkCount;i++){
            float age = Mathf.Repeat(t+i*lifetime/MeteorSparkCount,lifetime);
            float born = t-age;
            bool visible = born>=SpaceCut && born<Exit+.23f;
            if(!visible)continue;
            float a = i*2.39996f + Mathf.Floor((t+i*lifetime/MeteorSparkCount)/lifetime)*1.73f;
            float y = Mathf.Lerp(-.89f,.89f,(i+.5f)/MeteorSparkCount);
            float horizontal = Mathf.Sqrt(1-y*y);
            Vector3 outward = new Vector3(Mathf.Cos(a)*horizontal,y,Mathf.Sin(a)*horizontal);
            Vector3 drift = outward*size*(1.6f+i%4*.62f)+Vector3.up*size*.7f;
            Vector3 position = Flight(born)+outward*size*.89f+drift*age-Vector3.up*(2.5f*age*age);
            float fade = 1-Ease(lifetime*.48f,lifetime,age);
            float scale = size*fade*(1+i%3*.35f);
            AddSpark(position,drift,.019f*scale,.080f*scale,i%3==0);
        }
    }
    void ImpactSpray()
    {
        float age = t-impactAt;
    }
    void AddSpark(Vector3 position, Vector3 velocity, float width, float length, bool gold)
    {
        Vector3 along=velocity.normalized;
        Vector3 side=Vector3.Cross(along,eye.transform.forward).normalized;
        if(side.sqrMagnitude<.5f)side=right;
        int first=sparkVertices.Count;
        sparkVertices.Add(position+along*length);
        sparkVertices.Add(position+side*width);
        sparkVertices.Add(position-along*length*.7f);
        sparkVertices.Add(position-side*width);
        var faces=sparkFaces[gold?0:1];
        faces.Add(first);faces.Add(first+1);faces.Add(first+2);
        faces.Add(first);faces.Add(first+2);faces.Add(first+3);
        faces.Add(first);faces.Add(first+2);faces.Add(first+1);
        faces.Add(first);faces.Add(first+3);faces.Add(first+2);
    }

    void DrawSparks()
    {
        sparkVertices.Clear();
        sparkFaces[0].Clear();
        sparkFaces[1].Clear();
        UpdateMeteorSparks();

        ImpactSpray();
        sparkMesh.Clear();
        sparkMesh.SetVertices(sparkVertices);
        sparkMesh.subMeshCount=2;
        sparkMesh.SetTriangles(sparkFaces[0],0,false);
        sparkMesh.SetTriangles(sparkFaces[1],1,false);
        sparkMesh.RecalculateBounds();
    }
    void Frame()
    {
        Vector3 rock=Flight(t);
        stone.position=rock;stone.rotation=Quaternion.Euler(t*81,t*174,-t*42);
        bool flying=t>=SpaceCut && t<Exit+.32f;
        stone.gameObject.SetActive(flying);wake.enabled=ember.enabled=flying;
        rim.transform.position=flying?rock+Vector3.up*size:path[7]+Vector3.up*2;
        outerWake.enabled=hotWake.enabled=flying;
        float descent=Ease(DescentCut,DescentCut+.18f,t)*(1-Ease(Catch-.35f,Catch,t));
        float spin=Ease(Catch,Catch+.22f,t)*(1-Ease(Release,Release+.12f,t));
        if(flying){
            Vector3 velocity=Flight(t+.01f)-Flight(t-.01f);
            float speed=velocity.magnitude/.02f;
            float maxLength=size*(t>=Release+.22f?2.4f:Mathf.Lerp(8.2f,5.7f,spin));
            float trailAge=Mathf.Min(Mathf.Lerp(.38f,.18f,spin),maxLength/Mathf.Max(1f,speed));
            Vector3 side=Vector3.Cross(velocity.normalized,toward).normalized;
            for(int i=0;i<wake.positionCount;i++){
                float f=i/(float)(wake.positionCount-1);
                Vector3 p=Flight(t-trailAge*f);
                float wave=Mathf.Sin(f*19-t*29)*f*size;
                wake.SetPosition(i,p);
                ember.SetPosition(i,p+toward*size*.09f);
                outerWake.SetPosition(i,p+side*(size*.62f+wave*.60f)*(1+descent*.48f));
                hotWake.SetPosition(i,p-side*(size*.35f+wave*.41f));
            }
        }
        wake.startWidth=size*(1.55f+descent*.42f);
        ember.startWidth=size*.65f;
        hotWake.startWidth=size*(.105f+descent*.12f+spin*.06f);
        outerWake.startWidth=size*(.15f+descent*.18f);
        wake.endWidth=ember.endWidth=hotWake.endWidth=outerWake.endWidth=0;
        rim.intensity=6f+descent*4f+(t>=impactAt ? 14f*(1-Ease(impactAt,impactAt+.31f,t)) : 0f);
        PoseActor();
        if(actor)actor.gameObject.SetActive(t<SpaceCut || (t>=Catch-.58f && t<Release+.22f));
        bool attached=t<Release && (t<SpaceCut || t>=SpaceCatch-.22f);
        rope.enabled=loop.enabled=attached;
        if(attached){
            Vector3 hand=actor?actor.GetChild(2).GetChild(0).GetChild(0).position:station+Vector3.up*1.55f;
            bool groundCast = t<SpaceCut;
            bool orbiting = t>=Catch;
            float lockOn = Ease(SpaceCatch-.22f,SpaceCatch,t);
            Vector3 ringCenter = groundCast
                ? hand+Vector3.up*(.52f+7f*Ease(-1.20f,SpaceCut,t))+toward*Ease(-1.20f,SpaceCut,t)*2
                : rock+right*(1-lockOn)*size*3f;
            if(!groundCast && !orbiting)hand=Vector3.Lerp(rock-Vector3.up*size*8f+right*size*3f,hand,Ease(Catch-.68f,Catch,t));
            float close = Ease(SpaceCatch-.06f,SpaceCatch+.18f,t);
            float ringSize = groundCast ? .56f : size*Mathf.Lerp(1.86f,1.27f,close);
            Vector3 axis = groundCast ? toward : Vector3.Slerp(right,Vector3.ProjectOnPlane(rock-hand,Vector3.up).normalized,.55f);
            Vector3 ringSide=Vector3.Cross(Vector3.up,axis).normalized;
            for(int i=0;i<loop.positionCount;i++){
                float a=2*Mathf.PI*i/(loop.positionCount-1);
                loop.SetPosition(i,ringCenter+ringSize*(ringSide*Mathf.Cos(a)+Vector3.up*Mathf.Sin(a)));
            }
            Vector3 end=loop.GetPosition(0);
            for(int i=0;i<rope.positionCount;i++){
                float f=i/(float)(rope.positionCount-1);
                rope.SetPosition(i,Vector3.Lerp(hand,end,f)-Vector3.up*Mathf.Sin(f*Mathf.PI)*Mathf.Lerp(.65f,.045f,close));
            }
            rope.startWidth=.041f;rope.endWidth=loop.startWidth=loop.endWidth=.052f;
        }
    }
    readonly List<float>[] sampledFrames = {new List<float>(),new List<float>(),new List<float>(),new List<float>()};
    readonly double[,] sampledWork = new double[4,6];
    readonly int[] workFrames = new int[4];
    int previousSamplePhase = -1;

    int SamplePhase()
    {
        if(t<Catch)return 0;
        if(t<Release)return 1;
        if(t<Exit+.15f)return 2;
        return 3;
    }

    void SampleWork(int phase, int section, ref long stamp)
    {
        if(!VerifySettlement)return;
        long now=System.Diagnostics.Stopwatch.GetTimestamp();
        double milliseconds=(now-stamp)*1000.0/System.Diagnostics.Stopwatch.Frequency;
        sampledWork[phase,section]+=milliseconds;
        sampledWork[phase,section+3]=System.Math.Max(sampledWork[phase,section+3],milliseconds);
        stamp=now;
    }

    void ReportPerformance()
    {
        if(!VerifySettlement)return;
        string[] names = {"intro","spin","impact","settle"};
        for(int i=0;i<sampledFrames.Length;i++){
            var frames=sampledFrames[i];
            if(frames.Count==0 || workFrames[i]==0)continue;
            frames.Sort();
            float p95=frames[Mathf.CeilToInt(frames.Count*.95f)-1];
            Debug.Log($"[MeteorPerf] {names[i]} frames={frames.Count} median={frames[frames.Count/2]:F2} p95={p95:F2} max={frames[frames.Count-1]:F2} ms; animation avg/max={sampledWork[i,0]/workFrames[i]:F2}/{sampledWork[i,3]:F2}; carve avg/max={sampledWork[i,1]/workFrames[i]:F2}/{sampledWork[i,4]:F2}; sparks+settle avg/max={sampledWork[i,2]/workFrames[i]:F2}/{sampledWork[i,5]:F2}");
        }
    }

    void Update()
    {
        if(!eye || !pile || pile.IsVictory || pile.IsPileResetting || !owner || !owner.IsSpawned){Destroy(this);return;}
        if(LocalPauseSettingsService.Instance?.IsPauseMenuOpen==true){if(sound.isPlaying)sound.Pause();if(introMovie){if(introMovie.isPlaying)introMovie.Pause();prepareDeadline=Time.realtimeSinceStartup+5f;}return;}
        if(introMovie){
            if(introMovie.isPrepared){
                if(!introMovie.isPlaying)introMovie.Play();
                movieStarted=true;
                BlendMovieSound();
                if(introMovie.frame!=lastMovieFrame){lastMovieFrame=introMovie.frame;prepareDeadline=Time.realtimeSinceStartup+4f;}
            }
            if(Time.realtimeSinceStartup<prepareDeadline)return;
            DiscardMovie();
        }
        sound.UnPause();t+=Time.deltaTime;
        if (showCrater)
        {
            if (t >= SequenceEnd) { Destroy(this); return; }
            fireCredit += Mathf.Min(Time.deltaTime, .1f) * 180f;
            int flames = Mathf.FloorToInt(fireCredit);
            fireCredit -= flames;
            EmitCraterFire(flames);
            return;
        }
        if(t>=SequenceEnd){ReportPerformance();Debug.Log("[MeteorLasso] complete, excavated="+removed+" settledColumnSteps="+settledColumns+" scorchedSurfaceColumns="+ScorchedSurfaceColumns);Destroy(this);return;}
        int phase = VerifySettlement ? SamplePhase() : 0;
        if(VerifySettlement){
            if(previousSamplePhase>=0)sampledFrames[previousSamplePhase].Add(Time.unscaledDeltaTime*1000f);
            previousSamplePhase=phase;
            workFrames[phase]++;
        }
        long stamp=VerifySettlement ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        Frame();
        SampleWork(phase,0,ref stamp);
        while(cuts<path.Length && t>=Entry+Mathf.Max(0,cuts-1)*(Exit-Entry)/(path.Length-1)){
            float width=CutRadius;
            removed+=pile.RemoveHayCapsuleServer(path[Mathf.Max(0,cuts-1)],path[cuts],width,scorch:true,collapseCells:cutColumns,burnContacts:burnContacts,scorchedColumns:scorchedColumns,halfYield:false);
            if(GiftSender!=null)GiftSender.Removed=removed;
            cuts++;
        }
        SampleWork(phase,1,ref stamp);
        if(burnContacts.Count>0 && float.IsPositiveInfinity(impactAt)){
            impactCenter=burnContacts[0];
            impactAt=t;
            RecoveryGiftSound.Play("meteor-hit", impactCenter, volume: .85f);
        }
        if(!ProfileWithoutSparks)DrawSparks();
        SettleRoof();
        SampleWork(phase,2,ref stamp);
        if(burnContacts.Count>0){
            float heat = 1-Ease(CollapseStart,CollapseEnd,t);
            fireCredit += Mathf.Min(Time.deltaTime,.1f)*Mathf.Lerp(135f,280f,cuts/(float)path.Length)*heat;
            while(fireCredit>=1){
                fireCredit--;
                Vector3 origin = burnContacts[dice.Next(burnContacts.Count)];
                float scale = Mathf.Clamp(CutRadius*.21f,.16f,.67f)*Rand(.65f,1.2f);
                Vector3 velocity = Vector3.up*CutRadius*Rand(.22f,.48f);
                fire.EmitHarvest(origin,velocity,new Vector3(.72f,Rand(1.15f,2.0f),.75f)*scale,Rand(.45f,.78f));
            }
        }
        foreach(var c in chips){
            float age=t-c.birth;bool live=age>=0 && age<c.life;
            if(c.shape.gameObject.activeSelf!=live)c.shape.gameObject.SetActive(live);
            if(!live)continue;
            Vector3 p=c.start+c.velocity*age;
            if(!c.smoke){p.y-=radius*.39f*age*age;if(c.birth<CollapseStart)p.y=Mathf.Max(p.y,path[8].y-bore*.78f);}
            c.shape.position=p;c.shape.rotation=Quaternion.Euler(age*89,age*71+c.birth*83,age*126);
            c.shape.localScale=c.size*(c.smoke?(.4f+age):1)*(1-Ease(c.life*.72f,c.life,age));
        }
    }

    CameraClearFlags savedClear;
    Color savedSky,savedFog,savedAmbient;
    bool savedFogOn;
    FogMode savedFogMode;
    float savedDensity,savedSun;
    Light sun;
    void BeforeCamera(ScriptableRenderContext ctx,Camera cam)
    {
        if(cam!=eye || rendering || !stage)return;
        var tr=cam.transform;tr.GetPositionAndRotation(out savedEye,out savedLook);
        savedNear=cam.nearClipPlane;savedLens=cam.fieldOfView;savedMask=cam.cullingMask;
        savedClear=cam.clearFlags;savedSky=cam.backgroundColor;
        savedFogOn=RenderSettings.fog;savedFog=RenderSettings.fogColor;savedFogMode=RenderSettings.fogMode;
        savedDensity=RenderSettings.fogDensity;savedAmbient=RenderSettings.ambientLight;
        sun=RenderSettings.sun;if(sun)savedSun=sun.intensity;
        rendering=true;
        Vector3 pos,aim;float lens,roll=0;
        Vector3 rock=Flight(t);
        bool outerSpace = t>=SpaceCut && t<DescentCut;
        if(showCrater){
            float pull = Ease(SequenceEnd-4.5f, SequenceEnd, t);
            pos = peak + toward*radius*Mathf.Lerp(1.15f,1.55f,pull) + Vector3.up*radius*Mathf.Lerp(1.28f,1.45f,pull);
            aim = peak - Vector3.up*craterRadius*.36f;
            pos = Vector3.Lerp(aim, pos, 2f / 3f);
            lens = Mathf.Lerp(48,54,pull);
        }else if(t<SpaceCut){
            float cast = Ease(-1.2f,SpaceCut,t);
            pos = station-right*4f-exitDir*2.8f+Vector3.up*1.35f;
            aim = station+Vector3.up*(1.65f+cast*2.85f)+toward*cast*1.1f;
            lens = 60+cast*9;
        }else if(outerSpace){
            pos = rock+toward*size*5.1f+right*size*2.2f+Vector3.up*size*.48f;
            aim = rock+right*size*.10f;
            lens = 49;
        }else if(t<Catch+.12f){
            pos = rock+toward*size*4.8f+right*size*2f+Vector3.up*size*1.7f;
            aim = rock-Vector3.up*size*1.1f;
            lens = 65;
            roll = -8*(1-Ease(DescentCut,Catch,t));
        }else if(t<Release+.22f){
            float u = Mathf.InverseLerp(Catch+.12f, Release, t);
            float sweep = Mathf.Lerp(-1.17f,.83f,.28f*u+.72f*u*u);
            Vector3 side = Vector3.Cross(Vector3.up, exitDir);
            pos = station - side*(orbit*.59f*Mathf.Cos(sweep)) + exitDir*(orbit*.59f*Mathf.Sin(sweep)-orbit*.38f);
            pos.y = Ground(pos)+1.32f;
            aim = Vector3.Lerp(station+Vector3.up*1.55f, rock+exitDir*bore*.35f, Mathf.Lerp(.27f,.74f,Ease(Release-.28f,Release+.22f,t)));
            lens = 78-7*u;
            roll = 6*Mathf.Sin(sweep);
        }else if(t<Exit+.20f){
            float align = Ease(Release+.22f,Entry,t);
            float back = Mathf.Min(size*4.2f,bore*2.4f);
            Vector3 side = Vector3.Cross(Vector3.up, exitDir);
            pos = rock-exitDir*back-side*bore*.48f*(1-align)
                +Vector3.up*Mathf.Lerp(size*.65f,bore*.06f,align);
            aim = rock+exitDir*bore*.7f;
            lens = 68+12*align;
            roll = -6*(1-align)+5*Mathf.Sin((t-Entry)*49f)*Mathf.Exp(-19f*Mathf.Abs(t-Entry));
        }else{
            float pull=Ease(6.48f+DescentExtension,CollapseStart,t);
            Vector3 mouth=path[8]-exitDir*(radius*.94f);
            Vector3 close=mouth-exitDir*bore*3.0f+right*bore*.32f+Vector3.up*bore*.55f;
            Vector3 wide=pile.DomeCenterWorld-exitDir*(radius*2.58f)+right*radius*.45f+Vector3.up*radius*.40f;
            pos=Vector3.Lerp(close,wide,pull);
            aim=Vector3.Lerp(mouth+exitDir*bore*1.8f,pile.DomeCenterWorld+Vector3.up*(peak.y-pile.DomeCenterWorld.y)*.45f,pull);
            lens=Mathf.Lerp(48,55,pull);
        }
        pos.y=Mathf.Max(pos.y,Ground(pos)+.20f);
        float returnView=Ease(SequenceEnd-.28f,SequenceEnd,t);
        if (!RecoveryWinterPalette.Enabled)
        {
            cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.Lerp((outerSpace ? new Color(.004f,.006f,.017f) : new Color(.024f,.035f,.071f)),savedSky,returnView);
            RenderSettings.fog=!outerSpace;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogDensity=.013f;
            RenderSettings.fogColor=new Color(.052f,.062f,.097f);RenderSettings.ambientLight=new Color(.17f,.19f,.26f);
            if(sun)sun.intensity=savedSun*.26f;
        }
        cam.nearClipPlane=.05f;cam.fieldOfView=Mathf.Lerp(lens,savedLens,returnView);
        cam.cullingMask&=~LayerMask.GetMask("OwnerFirstPerson","OwnerFirstPersonFeet","OwnerViewmodel");
        tr.SetPositionAndRotation(Vector3.Lerp(pos,savedEye,returnView),Quaternion.Slerp(Quaternion.LookRotation(aim-pos)*Quaternion.Euler(0,0,roll),savedLook,returnView));
    }
    void AfterCamera(ScriptableRenderContext ctx,Camera cam){if(cam==eye)Restore();}
    void Restore()
    {
        if(!rendering)return;
        if(eye){
            eye.transform.SetPositionAndRotation(savedEye,savedLook);eye.nearClipPlane=savedNear;
            eye.fieldOfView=savedLens;eye.cullingMask=savedMask;eye.clearFlags=savedClear;eye.backgroundColor=savedSky;
        }
        RenderSettings.fog=savedFogOn;RenderSettings.fogMode=savedFogMode;RenderSettings.fogColor=savedFog;
        RenderSettings.fogDensity=savedDensity;RenderSettings.ambientLight=savedAmbient;if(sun)sun.intensity=savedSun;
        rendering=false;
    }
    UnityEngine.Video.VideoPlayer introMovie;
    internal static bool CoversHud => Active && Active.introMovie;
    bool movieStarted, blendingSound;
    const float SoundBlendSeconds = .85f;
    void BlendMovieSound()
    {
        double remaining = introMovie.length - introMovie.time;
        if (introMovie.length <= 0 || remaining > SoundBlendSeconds) return;
        float blend = Mathf.SmoothStep(0, 1, 1f - (float)remaining / SoundBlendSeconds);
        if (!blendingSound)
        {
            sound.time = Mathf.Clamp(SequenceEnd - 4.5f + IntroDuration - (float)remaining, 0, sound.clip.length - .01f);
            sound.volume = 0f;
            blendingSound = true;
        }
        sound.UnPause();
        sound.volume = Mathf.Sin(blend * Mathf.PI * .5f);
        introMovie.SetDirectAudioVolume(0, Mathf.Cos(blend * Mathf.PI * .5f));
    }
    long lastMovieFrame=-1;
    float prepareDeadline;
    void PrepareIntroMovie(){
        string file=System.IO.Path.Combine(GiftCastArt.Folder,"Meteor-intro.mp4");
        if(!System.IO.File.Exists(file))return;
        introMovie=stage.gameObject.AddComponent<UnityEngine.Video.VideoPlayer>();
        introMovie.playOnAwake=false;introMovie.renderMode=UnityEngine.Video.VideoRenderMode.APIOnly;
        introMovie.audioOutputMode=UnityEngine.Video.VideoAudioOutputMode.Direct;
        introMovie.url=new System.Uri(file).AbsoluteUri;
        introMovie.loopPointReached+=HandOffMovie;
        introMovie.errorReceived+=(v,message)=>{Debug.LogWarning("[MeteorIntro] "+message);DiscardMovie();};
        prepareDeadline=Time.realtimeSinceStartup+8f;
        sound.Pause(); introMovie.Prepare();
    }
    void DiscardMovie(){
        if(introMovie){introMovie.Stop();Destroy(introMovie);introMovie=null;}
        sound.UnPause();
    }
    void HandOffMovie(UnityEngine.Video.VideoPlayer source){
        DiscardMovie();
        showCrater = true;
        t = SequenceEnd - 4.5f;
        if (!blendingSound) sound.time = t + IntroDuration;
        sound.volume = 1f;
        craterRadius = Mathf.Clamp(radius * .27f, .9f, 12f);
        Vector3 floor = peak - Vector3.up * Mathf.Min(pile.DomeHeight * .57f, craterRadius * 1.8f);
        removed = pile.RemoveHayCapsuleServer(peak + Vector3.up * craterRadius, floor, craterRadius,
            scorch: true, collapseCells: cutColumns, scorchedColumns: scorchedColumns, halfYield: false);
        if(GiftSender != null) GiftSender.Removed = removed;
        RecoveryGiftSound.Play("meteor-hit", peak, volume: .85f);
        EmitCraterFire(160);
        Frame();
    }
    bool showCrater;
    float craterRadius;
    void EmitCraterFire(int count)
    {
        for(int i=0; i<count; i++)
        {
            float angle = Rand(0, Mathf.PI*2);
            Vector3 edge = peak + (right*Mathf.Cos(angle) + toward*Mathf.Sin(angle))*craterRadius*Mathf.Sqrt(Rand(0f,1.12f));
            edge.y = Surface(edge) + craterRadius*.03f;
            float width = craterRadius*Rand(.09f,.19f);
            fire.EmitHarvest(edge,Vector3.up*craterRadius*Rand(.25f,.55f),
                new Vector3(width,width*Rand(2.2f,3.6f),width),Rand(.45f,.9f));
        }
    }
    static Texture2D meteorCut;
    void OnGUI()
    {
        using var sahurUi = SahurImpactFeedback.OffsetGui();
        if(Event.current.type!=EventType.Repaint || LocalPauseSettingsService.Instance?.IsPauseMenuOpen==true)return;
        if(introMovie && movieStarted && introMovie.texture){
            int layer=GUI.depth;GUI.depth=-20;GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),introMovie.texture,ScaleMode.ScaleAndCrop);GUI.depth=layer;return;
        }
        if(t < -.15f && Active==this){
            if(!meteorCut){
                meteorCut=new Texture2D(2,2);
                meteorCut.LoadImage(System.IO.File.ReadAllBytes(System.IO.Path.Combine(GiftCastArt.Folder,"Meteor.png")),true);
            }
            var before=GUI.color;int layer=GUI.depth;
            float p=Mathf.InverseLerp(-IntroDuration,-.15f,t),zoom=.06f*p;
            GUI.depth=-20;GUI.color=new Color(1,1,1,Mathf.Min(Mathf.Clamp01(p*12),Mathf.Clamp01((1-p)*4)));
            GUI.DrawTexture(new Rect(-Screen.width*zoom,-Screen.height*zoom,Screen.width*(1+2*zoom),Screen.height*(1+2*zoom)),meteorCut,ScaleMode.ScaleAndCrop);
            GUI.color=before;GUI.depth=layer;
        }
        if(RecoveryWinterPalette.Enabled)return;
        int depth=GUI.depth;Color tint=GUI.color;
        GUI.depth=1000;
        GUI.color=new Color(.015f,.035f,.084f,.22f*(1-Ease(SequenceEnd-.28f,SequenceEnd,t)));
        GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
        GUI.color=tint;GUI.depth=depth;
    }
    AudioClip Soundtrack()
    {
        const int hz=22050;var data=new float[(int)(Duration*hz)];
        var random=new System.Random(99);float bass=0;
        for(int i=0;i<data.Length;i++){
            float s=i/(float)hz-IntroDuration,n=(float)random.NextDouble()*2-1;bass+=.055f*(n-bass);
            float fly=.38f*(1-Ease(.7f,1.4f,s));
            float whip=Ease(-1.29f,-1.05f,s)*(1-Ease(-.97f,-.66f,s));
            float spin=Ease(Catch,Catch+.18f,s)*(1-Ease(Release,Release+.06f,s));
            float pass=Mathf.Pow(.5f+.5f*Mathf.Cos(Angle(s)),5);
            float track=Ease(Release,Entry,s)*(1-Ease(Entry,Exit+.15f,s));
            float v=bass*(fly+.5f*spin+pass*spin+track)+n*.14f*whip;
            if(s>=SpaceCatch)v+=.32f*Mathf.Sin(2*Mathf.PI*151*(s-SpaceCatch))*Mathf.Exp(-20*(s-SpaceCatch));
            if(s>=Catch)v+=.25f*Mathf.Sin(2*Mathf.PI*217*(s-Catch))*Mathf.Exp(-24*(s-Catch));
            if(s>=Entry)v+=Mathf.Exp(-4.5f*(s-Entry))*(.45f*Mathf.Sin(2*Mathf.PI*52*(s-Entry))+bass);
            if(s>Exit)v+=.055f*n*Mathf.Pow(Mathf.Max(0,Mathf.Sin(s*197)*Mathf.Sin(s*41)),4)*(1-Ease(CollapseStart,SequenceEnd,s));
            data[i]=Mathf.Clamp(v,-.9f,.9f);
        }
        var clip=AudioClip.Create("Meteor storm and sling",data.Length,1,hz,false);clip.SetData(data,0);return clip;
    }
    void OnDisable()
    {
        Restore();RenderPipelineManager.beginCameraRendering-=BeforeCamera;RenderPipelineManager.endCameraRendering-=AfterCamera;
        if(Active==this)Active=null;if(stage)Destroy(stage.gameObject);
        foreach(var res in owned)if(res)Destroy(res);
    }
}
