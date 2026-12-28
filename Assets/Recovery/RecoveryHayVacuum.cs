using System.Collections.Generic;
using System.IO;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.Networking;

internal sealed class RecoveryHayVacuum : MonoBehaviour
{
    internal RecoveryViewerGifts.Sender GiftSender;
    internal const string GiftName = "HayVacuum";
    internal const float Duration = 5f;
    private const float Interval = .20f;
    private Transform motor;
    private static Shader airShader;
    private ParticleSystem exhaust, chaff, shimmer, ventStraw;
    private Vector3 ventRest=new Vector3(0,.18f,-.52f);
    private float nextVent;
    private Vector3 ventDelta;
    private struct ClothBinding { public Vector3 a,b,c; public float u,v; }
    private static Vector3 ReadPoint(BinaryReader r)=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
    private readonly LineRenderer[] streaks = new LineRenderer[12];
    private readonly ParticleSystem.Particle[] bits = new ParticleSystem.Particle[440];
    private readonly Dictionary<uint, Vector3> origins = new();
    private readonly List<uint> expired = new();
    private Vector3 surface;
    private float flowUntil, nextSmoke, nextChaff;
    private uint serial;
    private readonly List<Object> assets = new();
    private HaystackDirector pile;
    private float end, next;
    private PhysicsPlayerController host;
    private Transform grip;
    private int generation;
    internal static Transform CameraTarget { get; private set; }
    private ParticleSystem straw;
    const float HeadScale=.90f, BagScale=.66f;
    static readonly Vector3 Nozzle=new Vector3(0,-.51f,.60f)*HeadScale;
    static readonly Vector3 HeadSocket=new Vector3(0,-.44f,-.28f)*HeadScale;
    static readonly Vector3 BagSocket=new Vector3(.38f,-.49f,-.28f);
    private Transform backBone, pack, harness;
    private Vector3 backOffset;
    private Quaternion backBasis;
    private float targetFill, fill, fullHeightScale, sackBottom;
    private readonly List<(Mesh mesh, Vector3[] rest, Vector3[] delta, Vector3[] posed)> sackPanels=new();
    private float sackHeight, lastShape=-1f;
    private const float FullBagHeightRatio=2f;
    private Mesh hoseMesh;
    const int Rings=65, Sides=10;
    private readonly Vector3[] hoseVertices=new Vector3[Rings*Sides];
    internal static RecoveryHayVacuum Spawn(PhysicsPlayerController player, HaystackDirector pile)
    {
        if (!player || !player.ViewCamera || !pile || !pile.IsServer || pile.IsPileResetting || pile.IsVictory) return null;
        string path = Path.Combine(Application.streamingAssetsPath, "vacuum-backpack.mesh");
        var root = new GameObject("Handheld hay vacuum");
        root.transform.SetParent(player.transform,false);
        var machine = root.AddComponent<RecoveryHayVacuum>();
        machine.host = player;
        machine.pile = pile;
        machine.generation = pile.GiftPileGeneration;
        machine.end = Time.time + Duration;
        foreach(var bone in player.GetComponentsInChildren<Transform>(true))
            if(bone.name=="Hand_R" && bone.GetComponentInParent<PhysicsPlayerController>()==player &&
                bone.root==player.transform.root && bone.GetComponentInParent<Camera>()==null){
                for(var parent=bone.parent;parent;parent=parent.parent)
                    if(parent.name=="Mole native skeleton"){machine.grip=bone;
                        foreach(var joint in parent.GetComponentsInChildren<Transform>())if(joint.name=="Body"){machine.backBone=joint;break;}
                        break;}
                if(machine.grip)break;
            }
        if(!machine.backBone)machine.backBone=player.transform;
        machine.backOffset=machine.backBone.InverseTransformPoint(player.transform.TransformPoint(0,.95f,-.43f));
        machine.backBasis=Quaternion.Inverse(machine.backBone.rotation)*player.transform.rotation;
        try { machine.Load(path); }
        catch(System.Exception ex){Debug.LogException(ex);Destroy(root);return null;}
        machine.FollowHand();
        CameraTarget=root.transform;
        return machine;
    }

    private static int prewarmStep;
    private static UnityWebRequest mouthRequest;

    internal static bool PrewarmStep()
    {
        string backpackPath = Path.Combine(Application.streamingAssetsPath, "vacuum-backpack.mesh");
        switch (prewarmStep)
        {
            case 0:
                if (File.Exists(backpackPath)) ReadBackpack(backpackPath);
                prewarmStep++;
                break;
            case 1:
                if (!mouthAtlas)
                {
                    string path = Path.Combine(Application.streamingAssetsPath, "vacuum-mouth.png");
                    if (mouthRequest == null)
                    {
                        if (!File.Exists(path)) { prewarmStep++; break; }
                        mouthRequest = UnityWebRequestTexture.GetTexture(new System.Uri(path).AbsoluteUri);
                        mouthRequest.SendWebRequest();
                        return false;
                    }
                    if (!mouthRequest.isDone) return false;
                    using (var request = mouthRequest)
                    {
                        mouthRequest = null;
                        if (request.result == UnityWebRequest.Result.Success)
                        {
                            var texture = DownloadHandlerTexture.GetContent(request);
                            if (mouthAtlas) Destroy(texture);
                            else
                            {
                                mouthAtlas = texture;
                                mouthAtlas.wrapMode = TextureWrapMode.Clamp;
                            }
                        }
                        else Debug.LogWarning("[HayVacuum] Mouth atlas prewarm failed: " + request.error);
                    }
                }
                prewarmStep++;
                break;
            case 2:
                EnsureAirShader();
                prewarmStep++;
                break;
            case 3:
                RecoveryGiftSound.Clip("vacuum");
                prewarmStep++;
                break;
            default:
                return true;
        }
        return false;
    }

    internal static bool LiftOverHay(PhysicsPlayerController player, HaystackDirector field, ref float nextLift)
    {
        if (!player || !player.Body || !field || !field.IsServer || player.IsCollapsed || player.IsRagdollActive) return false;
        float surface=field.GiftHaySurfaceY(player.transform.position);
        if (float.IsNegativeInfinity(surface)) return false;
        if (Time.time >= nextLift)
        {
            nextLift=Time.time+.10f;
            float offset=surface+2.1f-player.transform.position.y;
            float velocity=Mathf.Clamp(offset*2.5f,-3f,8f);
            float impulse=Mathf.Clamp(velocity-player.Body.linearVelocity.y+.98f,-2f,3f);
            player.ServerCommandImpulse(Vector3.up*impulse);
        }
        return true;
    }

    private GUIStyle hintStyle;

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || CameraTarget != transform ||
            !host || !host.AcceptGameplayInput || host.IsCollapsed || host.IsRagdollActive ||
            !pile || pile.IsPileResetting || pile.IsVictory || pile.GiftPileGeneration != generation || Time.time >= end)
            return;

        string language = GameLocalization.CurrentCode;
        string message = language switch
        {
            "zh-Hans" => "靠近草堆按“W”就能向上飞",
            "zh-Hant" => "靠近草堆按「W」就能向上飛",
            "ru" => "Подойдите к стогу сена и нажмите W, чтобы взлететь.",
            "es" or "es-419" => "Acércate al montón de heno y pulsa W para volar hacia arriba.",
            "pt-BR" => "Chegue perto da pilha de feno e pressione W para subir voando.",
            "pt-PT" => "Aproxima-te da pilha de feno e prime W para subir a voar.",
            "de" => "Drücke in der Nähe des Heuhaufens W, um nach oben zu fliegen.",
            "ja" => "干し草の山に近づいて W キーを押すと、上に飛べます。",
            "fr" => "Près du tas de foin, appuyez sur W pour vous envoler.",
            "pl" => "Podejdź do stogu siana i naciśnij W, aby wzlecieć.",
            "ko" => "건초 더미 가까이에서 W 키를 누르면 위로 날아올라요.",
            "tr" => "Saman yığınına yaklaş ve yükselmek için W tuşuna bas.",
            "uk" => "Підійдіть до копиці сіна й натисніть W, щоб злетіти.",
            "it" => "Avvicinati al mucchio di fieno e premi W per volare in alto.",
            "th" => "เข้าใกล้กองฟางแล้วกด W เพื่อบินขึ้น",
            "cs" => "Přistup ke kupce sena a stiskni W, abys vzlétl.",
            "hu" => "Menj közel a szénakazalhoz, és nyomd meg a W gombot a felszálláshoz.",
            "nl" => "Ga dicht bij de hooiberg staan en druk op W om omhoog te vliegen.",
            "vi" => "Đến gần đống cỏ khô và nhấn W để bay lên.",
            "da" => "Gå tæt på høstakken, og tryk på W for at flyve op.",
            "no" => "Gå nær høystakken og trykk på W for å fly opp.",
            "sv" => "Gå nära höstacken och tryck på W för att flyga uppåt.",
            "fi" => "Mene heinäkasan lähelle ja paina W, niin lennät ylöspäin.",
            "ro" => "Apropie-te de căpița de fân și apasă W pentru a zbura în sus.",
            "bg" => "Приближи се до купата сено и натисни W, за да полетиш нагоре.",
            "el" => "Πλησίασε τη θημωνιά και πάτησε W για να πετάξεις ψηλά.",
            "id" => "Dekati tumpukan jerami dan tekan W untuk terbang ke atas.",
            "ms" => "Dekati timbunan jerami dan tekan W untuk terbang ke atas.",
            "ar" => "اقترب من كومة القش واضغط على W لتطير إلى الأعلى.",
            "az" => "Ot tayasına yaxınlaş və yuxarı uçmaq üçün W düyməsini bas.",
            "my" => "ကောက်ရိုးပုံအနားသို့ သွားပြီး အပေါ်သို့ ပျံတက်ရန် W ကို နှိပ်ပါ။",
            "he" => "כדי לעוף למעלה, יש להתקרב לערימת החציר וללחוץ על W.",
            "hr" => "Priđi stogu sijena i pritisni W za uzlet.",
            _ => "Press W near the haystack to fly up."
        };
        hintStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = true };
        hintStyle.normal.textColor = Color.white;
        hintStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * .028f), 14, 48);
        var content = new GUIContent(GameLocalizationSupplement.ForDisplay(message, language));
        float width = Mathf.Min(Screen.width * .92f, hintStyle.CalcSize(content).x + hintStyle.fontSize * 2);
        float height = hintStyle.CalcHeight(content, width) + hintStyle.fontSize * .6f;
        float bottom = Screen.height * .81f;
        var rect = new Rect((Screen.width - width) * .5f, bottom - height, width, height);
        GUI.Box(rect, GUIContent.none);
        GUI.Label(rect, content, hintStyle);
    }

    private float nextHover;
    private void FixedUpdate()
    {
        if (!host || !host.Body || !pile || !pile.IsServer || pile.GiftPileGeneration!=generation ||
            pile.IsPileResetting || pile.IsVictory || host.IsCollapsed || host.IsRagdollActive ||
            Time.time>=end || Time.time<nextHover) return;
        nextHover=Time.time+.1f;
        Vector3 feet=host.transform.position;
        Vector3 ahead=Vector3.ProjectOnPlane(host.Body.linearVelocity,Vector3.up)*.15f;
        float floor=RecoveryHayBlower.HoverFloor(pile,feet+Vector3.ClampMagnitude(ahead,1f),.65f,.65f);
        if(float.IsNegativeInfinity(floor))return;
        float velocity=Mathf.Clamp((floor+1.25f-feet.y)*2.5f,-3f,8f);
        host.ServerCommandImpulse(Vector3.up*Mathf.Clamp(velocity-host.Body.linearVelocity.y+.98f,-2f,3f));
    }

    private void FollowHand()
    {
        transform.SetPositionAndRotation(grip ? grip.position : host.transform.TransformPoint(.38f,.92f,.22f),
            host.ViewCamera.transform.rotation);
    }

    private void LateUpdate()
    {
        if(!host || !host.IsSpawned || !host.ViewCamera || !pile || pile!=HaystackDirector.ActiveLocalDirector ||
            pile.GiftPileGeneration!=generation || pile.IsPileResetting || pile.IsVictory || Time.time>=end){
            Destroy(gameObject);return;
        }
        FollowHand();
        AnimateFlow();
        if(Time.time<next || !host.AcceptGameplayInput || host.IsCollapsed)return;
        next=Time.time+Interval;
        var aim=host.ViewCamera.ViewportPointToRay(new Vector3(.5f,.5f));
        int taken=pile.VacuumGiftPatch(aim,host,out var contact);
        if(taken<=0)return;
        if(GiftSender!=null)GiftSender.Removed+=taken;
        RecoveryGiftSound.Play("vacuum-grass", transform.position, volume:.42f);
        targetFill=Mathf.Clamp01(targetFill+taken/61200f);
        surface = contact;
        flowUntil = Time.time + .45f;
        int bundles = HayVisualBudget.Reserve(straw, 48, minimum: 8);
        Vector3 towardMouth = (motor.TransformPoint(Nozzle) - contact).normalized;
        for (int i=0; i<bundles; i++)
        {
            uint id = ++serial;
            origins[id] = contact + towardMouth * .35f + Random.insideUnitSphere * .25f;
            straw.Emit(new ParticleSystem.EmitParams {
                randomSeed=id, position=origins[id], velocity=Vector3.zero,
                startLifetime=Random.Range(.55f,.82f), startSize=Random.Range(.32f,.64f),
                rotation3D=Random.insideUnitSphere*180f,
                startColor=Color.Lerp(new Color(.66f,.40f,.12f),new Color(1f,.8f,.28f),Random.value)
            },1);
        }
    }

    private Vector3 Spiral(Vector3 source, float t, float phase, float radius)
    {
        Vector3 mouth = motor.TransformPoint(Nozzle);
        Vector3 axis = (mouth-source).normalized;
        Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y)>.9f ? Vector3.right : Vector3.up).normalized;
        float angle = phase + t * 10f;
        float width = radius * (1-t) * Mathf.Clamp01(t*12f);
        return Vector3.Lerp(source,mouth,t) + width*(side*Mathf.Cos(angle)+Vector3.Cross(axis,side)*Mathf.Sin(angle));
    }

    private void AnimateFlow()
    {
        float now=Time.time;
        motor.localPosition=new Vector3(.029f*Mathf.Sin(now*93),.035f*Mathf.Sin(now*107),.018f*Mathf.Cos(now*83));
        motor.localRotation=Quaternion.Euler(4f*Mathf.Sin(now*89),3f*Mathf.Cos(now*73),5f*Mathf.Sin(now*101));
        UpdateBackpack(now);
        int count=straw.GetParticles(bits);
        for(int i=0;i<count;i++){
            ref var bit=ref bits[i];
            if(!origins.TryGetValue(bit.randomSeed,out var start))continue;
            float t=1-bit.remainingLifetime/bit.startLifetime;
            bit.position=Spiral(start,t,bit.randomSeed*2.4f,1.5f);
            bit.rotation3D+=Vector3.one*(Time.deltaTime*270);
            bit.startSize=Mathf.Min(bit.startSize,.64f*Mathf.Clamp01((1-t)*5));
        }
        straw.SetParticles(bits,count);
        // Seeds increase monotonically. At most five overlapping harvests are alive.
        if(serial>288){
            expired.Clear();
            foreach(uint id in origins.Keys)if(serial-id>=288)expired.Add(id);
            foreach(uint id in expired)origins.Remove(id);
        }
        for(int i=0;i<streaks.Length;i++){
            var line=streaks[i];
            line.enabled=now<flowUntil;
            if(!line.enabled)continue;
            float head=Mathf.Repeat(now*1.55f+i*.271f,1);
            for(int j=0;j<9;j++)
                line.SetPosition(j,Spiral(surface,Mathf.Clamp01(head-(8-j)*.009f),i*2.4f,1.03f));
        }
        if(now>=nextSmoke){
            nextSmoke=now+.23f;
            exhaust.Emit(new ParticleSystem.EmitParams {position=motor.TransformPoint(new Vector3(.16f,-.34f,.03f)*HeadScale),
                velocity=Vector3.up*.52f-transform.forward*.19f,startLifetime=.68f,startSize=.13f,startColor=new Color(1,1,1,.34f)},1);
        }
        if(now<flowUntil && now>=nextVent){
            nextVent=now+Random.Range(.16f,.23f);
            Vector3 outlet=pack.TransformPoint(ventRest+fill*ventDelta);
            Vector3 backwards=-pack.forward;
            for(int blade=0;blade<2;blade++)HayVisualBudget.Emit(ventStraw, new ParticleSystem.EmitParams {
                position=outlet+backwards*.035f,
                velocity=backwards*Random.Range(1.35f,2.05f)+pack.right*Random.Range(-.48f,.48f)+Vector3.up*Random.Range(.55f,1.05f),
                startSize=Random.Range(.24f,.37f),startLifetime=.83f,rotation3D=Random.insideUnitSphere*160f,
                startColor=new Color(1f,.78f,.26f)},1);
        }
        if(now<flowUntil && now>=nextChaff){
            nextChaff=now+.34f;
            Vector3 mouth=motor.TransformPoint(Nozzle);
            HayVisualBudget.Emit(chaff, new ParticleSystem.EmitParams {position=mouth,velocity=transform.right*Random.Range(-.8f,.8f)+Vector3.up*.75f,
                startLifetime=.45f,startSize=.095f,startColor=new Color(.93f,.73f,.32f)},1);
            for(int j=1;shimmer && j<=4;j++)
                shimmer.Emit(new ParticleSystem.EmitParams {position=Vector3.Lerp(mouth,surface,j*.18f),
                    startSize=.65f+j*.22f,startLifetime=.37f,rotation=now*160+j*84,startColor=new Color(1,1,1,.8f)},1);
        }
    }
    private Transform Mount(string label)
    {
        var node=new GameObject(label).transform;
        node.SetParent(transform,false);
        return node;
    }

    // Leave the wearer-facing panel close to the straps. Loose fabric expands
    // on both flanks and away from the back, tapering below the drawstring.
    private Vector3 FilledOffset(Vector3 vertex)
    {
        float h=Mathf.Clamp01((vertex.y-sackBottom)/sackHeight);
        float belly=Mathf.SmoothStep(0,1,h/.28f)*(1-Mathf.SmoothStep(0,1,(h-.48f)/.42f));
        return new Vector3(vertex.x*(.20f+1.55f*belly),0,
            Mathf.Min(vertex.z,0)*(.32f+3.15f*belly)-.48f*h*h);
    }

    private void InflatePanels(float amount)
    {
        if(Mathf.Abs(amount-lastShape)<.004f && amount!=1f || amount==lastShape)return;
        lastShape=amount;
        foreach(var panel in sackPanels){
            for(int i=0;i<panel.posed.Length;i++)
                panel.posed[i]=panel.rest[i]+amount*panel.delta[i];
            panel.mesh.vertices=panel.posed;
            panel.mesh.RecalculateNormals();
            panel.mesh.RecalculateBounds();
        }
    }
    private void UpdateBackpack(float now)
    {
        if(!backBone)return;
        var basis=backBone.rotation*backBasis;
        var center=backBone.TransformPoint(backOffset);
        harness.SetPositionAndRotation(center,basis);
        fill=Mathf.MoveTowards(fill,targetFill,Time.deltaTime*.65f);
        Vector3 vibration=new Vector3(.018f*Mathf.Sin(now*32),.026f*Mathf.Sin(now*39),.012f*Mathf.Cos(now*27));
        float heightScale=Mathf.Lerp(BagScale,fullHeightScale,fill);
        Vector3 growthOffset=Vector3.up*(-sackBottom*(heightScale-BagScale))+Vector3.back*(fill*.15f);
        pack.SetPositionAndRotation(center+basis*(vibration+growthOffset),
            basis*Quaternion.Euler(2.3f*Mathf.Sin(now*37),0,2.8f*Mathf.Cos(now*31)));
        pack.localScale=new Vector3(BagScale,heightScale,BagScale);
        InflatePanels(fill);

        Vector3 start=transform.InverseTransformPoint(pack.TransformPoint(BagSocket+fill*FilledOffset(BagSocket)));
        Vector3 endPoint=transform.InverseTransformPoint(motor.TransformPoint(HeadSocket));
        Vector3 outward=transform.InverseTransformDirection(basis*Vector3.right);
        Vector3 down=transform.InverseTransformDirection(Vector3.down);
        Vector3 first=start+.34f*outward+.22f*down;
        Vector3 second=endPoint+.22f*outward+.23f*down-Vector3.forward*.22f;
        for(int r=0;r<Rings;r++){
            float t=r/(float)(Rings-1),u=1-t;
            Vector3 centerline=u*u*u*start+3*u*u*t*first+3*u*t*t*second+t*t*t*endPoint;
            Vector3 tangent=(u*u*(first-start)+2*u*t*(second-first)+t*t*(endPoint-second)).normalized;
            Vector3 side=Vector3.Cross(tangent,Mathf.Abs(tangent.y)>.95f?Vector3.right:Vector3.up).normalized;
            Vector3 up=Vector3.Cross(tangent,side);
            float radius=(r%3==1?.053f:.045f);
            for(int j=0;j<Sides;j++){
                float angle=j*(2*Mathf.PI/Sides);
                hoseVertices[r*Sides+j]=centerline+radius*(side*Mathf.Cos(angle)+up*Mathf.Sin(angle));
            }
        }
        hoseMesh.vertices=hoseVertices; hoseMesh.RecalculateNormals(); hoseMesh.RecalculateBounds();
    }

    private void BuildHose(Shader shader)
    {
        var node=Mount("Flexible corrugated hose");
        hoseMesh=new Mesh{name="Moving vacuum hose"};hoseMesh.MarkDynamic();
        var triangles=new int[(Rings-1)*Sides*6];int n=0;
        for(int r=0;r<Rings-1;r++)for(int j=0;j<Sides;j++){
            int a=r*Sides+j,b=r*Sides+(j+1)%Sides;
            triangles[n++]=a;triangles[n++]=b;triangles[n++]=a+Sides;
            triangles[n++]=b;triangles[n++]=b+Sides;triangles[n++]=a+Sides;
        }
        hoseMesh.vertices=hoseVertices;hoseMesh.triangles=triangles;assets.Add(hoseMesh);
        var rubber=new Material(shader){color=new Color(.19f,.20f,.19f)};assets.Add(rubber);
        node.gameObject.AddComponent<MeshFilter>().sharedMesh=hoseMesh;
        node.gameObject.AddComponent<MeshRenderer>().sharedMaterial=rubber;
    }
    private sealed class MeshPart
    {
        internal int Kind;
        internal Color Color;
        internal Vector3[] Vertices;
        internal int[] Indices;
        internal ClothBinding[] Binding;
    }

    private static MeshPart[] backpackParts;
    private static Texture2D mouthAtlas;

    private static MeshPart[] ReadBackpack(string path)
    {
        if (backpackParts != null) return backpackParts;
        using var reader = new BinaryReader(new MemoryStream(File.ReadAllBytes(path), false));
        int groups = reader.ReadInt32();
        var decoded = new MeshPart[groups];
        for (int i = 0; i < groups; i++)
        {
            int kind=reader.ReadInt32();
            var color = new Color(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            var vertices = new Vector3[reader.ReadInt32()];
            var indices = new int[vertices.Length];
            var binding=kind==3?new ClothBinding[vertices.Length]:null;
            for (int j = 0; j < vertices.Length; j++)
            {
                vertices[j] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                if(binding!=null)binding[j]=new ClothBinding{a=ReadPoint(reader),b=ReadPoint(reader),c=ReadPoint(reader),u=reader.ReadSingle(),v=reader.ReadSingle()};
                indices[j] = j;
            }
            decoded[i] = new MeshPart { Kind = kind, Color = color, Vertices = vertices, Indices = indices, Binding = binding };
        }
        return backpackParts = decoded;
    }

    private void Load(string path)
    {

        motor=new GameObject("Vibrating motor").transform;
        motor.SetParent(transform,false);
        harness=Mount("Back-mounted shoulder straps");pack=Mount("Inflating canvas collector");
        harness.localScale=Vector3.one*BagScale;
        var windowBindings=new Dictionary<Mesh,ClothBinding[]>();
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        foreach (var source in ReadBackpack(path))
        {
            int kind = source.Kind;
            var color = source.Color;
            var vertices = source.Vertices;
            var indices = source.Indices;
            var binding = source.Binding;
            var mesh = new Mesh { vertices = vertices, triangles = indices };
            if(binding!=null)windowBindings.Add(mesh,binding);
            mesh.RecalculateNormals();
            var material = new Material(shader) { color = color.gamma };
            material.SetFloat("_Smoothness", .1f);
            material.SetFloat("_Cull", 0f);
            assets.Add(mesh);
            assets.Add(material);
            var part = new GameObject("Vacuum mesh");
            part.transform.SetParent(kind==0?motor:kind==2?harness:pack,false);
            if(kind==0)part.transform.localScale=Vector3.one*HeadScale;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
        }
        float sackTop=float.NegativeInfinity;
        sackBottom=float.PositiveInfinity;
        foreach(var part in pack.GetComponentsInChildren<MeshFilter>()){
            var bounds=part.sharedMesh.bounds;
            sackBottom=Mathf.Min(sackBottom,bounds.min.y);
            sackTop=Mathf.Max(sackTop,bounds.max.y);
        }
        float actorHeight=1.65f;
        var actor=host.GetComponentInChildren<NativeMolePlayer>(true);
        if(actor){
            var skin=actor.GetComponent<SkinnedMeshRenderer>();
            if(skin && skin.sharedMesh){
                var pose=new Mesh();
                skin.BakeMesh(pose);
                float bottom=float.PositiveInfinity,top=float.NegativeInfinity;
                foreach(var vertex in pose.vertices){
                    float y=host.transform.InverseTransformPoint(skin.transform.TransformPoint(vertex)).y;
                    bottom=Mathf.Min(bottom,y);top=Mathf.Max(top,y);
                }
                if(top>bottom)actorHeight=top-bottom;
                Destroy(pose);
            }
        }
        sackHeight=sackTop-sackBottom;
        float closestVent=float.PositiveInfinity;
        var ventCenter=ventRest;
        foreach(var panel in pack.GetComponentsInChildren<MeshFilter>()){
            var mesh=panel.sharedMesh;
            var rest=mesh.vertices;
            var delta=new Vector3[rest.Length];
            windowBindings.TryGetValue(mesh,out var bindings);
            for(int i=0;i<rest.Length;i++){
                if(bindings==null){delta[i]=FilledOffset(rest[i]);continue;}
                var bind=bindings[i];
                delta[i]=FilledOffset(bind.a)*(1-bind.u-bind.v)+FilledOffset(bind.b)*bind.u+FilledOffset(bind.c)*bind.v;
                float score=(rest[i]-ventCenter).sqrMagnitude;
                if(score<closestVent){closestVent=score;ventRest=rest[i];ventDelta=delta[i];}
            }            mesh.MarkDynamic();
            sackPanels.Add((mesh,rest,delta,new Vector3[rest.Length]));
        }
        fullHeightScale=FullBagHeightRatio*actorHeight/(sackTop-sackBottom);
        BuildHose(shader);
        UpdateBackpack(Time.time);
        LoadMouthAnimation();
        var stream = new GameObject("Incoming straw");
        stream.transform.SetParent(transform, false);
        straw = stream.AddComponent<ParticleSystem>();
        var main = straw.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 440;
        main.gravityModifier = 0;
        var emission = straw.emission;
        emission.enabled = false;
        var materialVfx = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default"));
        assets.Add(materialVfx);
        var renderer = stream.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = materialVfx;
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = RecoveryDroneSuction.BuildHandful();
        assets.Add(renderer.mesh);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        straw.Play();
        var transparent=new Material(Shader.Find("Sprites/Default"));
        assets.Add(transparent);
        for(int i=0;i<streaks.Length;i++){
            var obj=new GameObject("Inward air streak");
            obj.transform.SetParent(transform,false);
            var line=streaks[i]=obj.AddComponent<LineRenderer>();
            line.sharedMaterial=transparent;
            line.positionCount=9;
            line.startWidth=.002f; line.endWidth=.033f;
            line.startColor=new Color(.8f,.94f,1,0); line.endColor=new Color(.89f,.97f,1,.78f);
            line.enabled=false;
        }
        var puff=new Texture2D(32,32,TextureFormat.RGBA32,false);

        for(int y=0;y<32;y++)for(int x=0;x<32;x++){
            var uv=new Vector2((x-15.5f)/15.5f,(y-15.5f)/15.5f);
            float fade=Mathf.Pow(Mathf.Clamp01(1-uv.sqrMagnitude),2);
            puff.SetPixel(x,y,new Color(1,1,1,fade));

        }
        puff.Apply(); assets.Add(puff);
        var smokeMat=new Material(transparent){mainTexture=puff}; assets.Add(smokeMat);
        exhaust=Auxiliary("White exhaust",smokeMat);
        var size=exhaust.sizeOverLifetime; size.enabled=true;
        size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.4f,1,1.8f));
        var smokeColor=exhaust.colorOverLifetime; smokeColor.enabled=true;
        var fadeOut=new Gradient();
        fadeOut.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(0,1)});
        smokeColor.color=new ParticleSystem.MinMaxGradient(fadeOut);
        chaff=Auxiliary("Stray chaff",materialVfx);
        var debris=chaff.GetComponent<ParticleSystemRenderer>();
        debris.renderMode=ParticleSystemRenderMode.Mesh;debris.mesh=renderer.mesh;
        ventStraw=Auxiliary("Straw escaping rear mesh",materialVfx);
        var outletRenderer=ventStraw.GetComponent<ParticleSystemRenderer>();
        outletRenderer.renderMode=ParticleSystemRenderMode.Mesh;
        outletRenderer.mesh=renderer.mesh;
        var ventPhysics=ventStraw.main;ventPhysics.gravityModifier=.32f;
        var physics=chaff.main;physics.gravityModifier=.28f;
        EnsureAirShader();
        if(!airShader)return;
        var warp=new Material(airShader);assets.Add(warp);
        shimmer=Auxiliary("Refracted intake air",warp);
    }

    private static void EnsureAirShader()
    {
        if(airShader)return;
        string path=Path.Combine(Application.streamingAssetsPath,"vacuum-air");
        if(!File.Exists(path))return;
        var bundle=AssetBundle.LoadFromFile(path);
        if(bundle){
            airShader=bundle.LoadAsset<Shader>("Assets/VacuumAir.shader");
            bundle.Unload(false);
        }
    }

    private static void EnsureMouthAtlas(string path)
    {
        if(mouthAtlas || !File.Exists(path))return;
        var texture = new Texture2D(2,2,TextureFormat.RGBA32,false);
        if (!texture.LoadImage(File.ReadAllBytes(path),true)) { Destroy(texture); return; }
        texture.wrapMode = TextureWrapMode.Clamp;
        mouthAtlas = texture;
    }

    private void LoadMouthAnimation()
    {
        string path=Path.Combine(Application.streamingAssetsPath,"vacuum-mouth.png");
        EnsureMouthAtlas(path);
        if(!mouthAtlas)return;
        var mat=new Material(Shader.Find("Sprites/Default")){mainTexture=mouthAtlas};
        assets.Add(mat);
        var mouth=new GameObject("Animated vacuum mouth");
        mouth.transform.SetParent(motor,false);
        mouth.transform.localPosition=Nozzle;
        var ps=mouth.AddComponent<ParticleSystem>();
        ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=ps.main;
        main.simulationSpace=ParticleSystemSimulationSpace.Local;
        main.startLifetime=Duration+1;
        main.startSpeed=0;
        main.startSize3D=true;
        main.startSizeX=2.4f*433f/461f;
        main.startSizeY=2.4f;
        main.startSizeZ=1;
        var emission=ps.emission; emission.enabled=false;
        var shape=ps.shape; shape.enabled=false;
        var sheet=ps.textureSheetAnimation;
        sheet.enabled=true;
        sheet.numTilesX=8; sheet.numTilesY=6;
        sheet.timeMode=ParticleSystemAnimationTimeMode.FPS; sheet.fps=30;
        var renderer=mouth.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial=mat;
        renderer.maxParticleSize=1;
        renderer.sortingFudge=1;
        ps.Play();
        ps.Emit(1);
    }
    private ParticleSystem Auxiliary(string label,Material material)
    {
        var obj=new GameObject(label);
        obj.transform.SetParent(transform,false);
        var ps=obj.AddComponent<ParticleSystem>();
        var main=ps.main; main.simulationSpace=ParticleSystemSimulationSpace.World; main.startSpeed=0; main.maxParticles=32;
        var emission=ps.emission;emission.enabled=false;
        obj.GetComponent<ParticleSystemRenderer>().sharedMaterial=material;
        ps.Play();
        return ps;
    }

    private void OnDestroy()
    {
        if(CameraTarget==transform)CameraTarget=null;
        foreach (var asset in assets) Destroy(asset);
    }
}








