using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;

[DefaultExecutionOrder(25000)]
internal sealed class RecoveryDrawPrize : MonoBehaviour
{
    HaystackDirector farm;
    PhysicsPlayerController host;
    const float BaleShowSeconds = 2f;
    const float BaleFallSeconds = 1.55f;
    const float BaleDropHeight = 8f;
    float baleBottomOffset;
    Vector3 baleCameraOffset;
    float baleStarted;
    int baleGeneration;
    internal bool IsBaleDrop => kind == 5;
    internal bool IsTrain => kind == 2;

    const float ThrowRelease = .14f;
    const float ThrowDuration = .27f;
    float throwStarted = float.NegativeInfinity;
    bool throwPending;


    const float BombPrizeSeconds = 10f;
    const float TrainAimSeconds = 3f;
    Vector3 trainStart;
    int kind;
    float start, launched, next;
    bool committed, hit, finished;
    Transform model, marker;
    Vector3 target, heading, lastTrain;
    const int TrainTrailItemLimit = 52;
    float nextTrailDistance;
    int trailItems;

    void ScatterTrailItems(Vector3 from, Vector3 to, float width)
    {
        Vector3 along = Vector3.ProjectOnPlane(to - from, Vector3.up);
        float distance = along.magnitude;
        if (distance < .001f) return;
        along /= distance;
        Vector3 across = Vector3.Cross(Vector3.up, along);
        // Space by distance, so a slow frame does not leave a gap in the trail.
        float spacing = Mathf.Max(.2f, (farm.DomeRadius + width) * 2f / TrainTrailItemLimit);
        while (nextTrailDistance <= distance && trailItems < TrainTrailItemLimit)
        {
            float lane = ((trailItems * 7) % 11 - 5) * .12f;
            Vector3 spot = from + along * nextTrailDistance + across * (lane * width);
            spot.y = farm.ClearingSurface(spot) + .12f;
            float yaw = Mathf.Atan2(across.x, across.z) * Mathf.Rad2Deg;
            DigOddity.AreaLaunch(spot, yaw + (lane > 0 ? 180f : 0f), Mathf.Min(1.8f, width * .32f));
            trailItems++;
            nextTrailDistance += spacing;
        }
        nextTrailDistance -= distance;
    }
    readonly System.Collections.Generic.Dictionary<int,int> trainFloors = new System.Collections.Generic.Dictionary<int,int>();
    int pending;
    Transform speedLines;
    float trainBase, trainHeight, strawGravity;
    void BuildSpeedLines(){
        var bounds=meshes[2].bounds;
        trainHeight=model.TransformVector(Vector3.up*bounds.size.y).magnitude;
        trainBase=bounds.min.y*model.lossyScale.y;
        // A short, high arc keeps the splash visible within the fast crossing shot.
        strawGravity=2f*trainHeight*2f/(.56f*.56f);
        speedLines=new GameObject("Express speed lines").transform;
        speedLines.SetParent(model,false);
        for(int i=0;i<14;i++){
            float side=(i%2==0?-1f:1f);
            float along=(i/2)*.151f;
            float y=bounds.min.y+bounds.size.y*(.19f+Mathf.Repeat(along*2.7f,.73f));
            Vector3 nose=new Vector3(bounds.center.x+side*bounds.extents.x*(1.06f+.12f*along),y,Mathf.Lerp(bounds.min.z,bounds.max.z,along));
            var line=GiftCastArt.Line(speedLines,i%3==0?new Color(1f,.76f,.33f):new Color(1f,.97f,.84f),bounds.size.y*.027f,2);
            line.useWorldSpace=false;
            line.startWidth=bounds.size.y*.004f;line.endWidth=bounds.size.y*.034f;
            line.SetPosition(0,nose-Vector3.forward*bounds.size.z*(.26f+.24f*along));
            line.SetPosition(1,nose);
        }
        speedLines.gameObject.SetActive(false);
    }
    float orbitYaw, orbitPitch=25f;
    // Prize IDs 1..4 follow the draw table.
    static readonly System.Collections.Generic.Dictionary<string,string[]> PrizeNames = new(){
        {"en",new[]{"Barnstormer","Hayfield Express","Giant Stomp","Unlimited Bombs"}},
        {"zh-Hans",new[]{"飞行投弹","草场特快","巨人踩踏","无限炸弹"}},
        {"zh-Hant",new[]{"空中投彈","草場特快車","巨人踩踏","無限炸彈"}},
        {"ja",new[]{"空中爆撃","干し草特急","巨人のひと踏み","無限爆弾"}},
        {"ko",new[]{"공중 폭격","건초밭 특급열차","거인의 발구르기","무제한 폭탄"}},
        {"fr",new[]{"Raid aérien","Express des foins","Pas de géant","Bombes illimitées"}},
        {"de",new[]{"Luftangriff","Heufeld-Express","Riesenstampfer","Unbegrenzte Bomben"}},
        {"es",new[]{"Bombardeo aéreo","Expreso del heno","Pisotón gigante","Bombas ilimitadas"}},
        {"pt-BR",new[]{"Bombardeio aéreo","Expresso do feno","Pisada do gigante","Bombas ilimitadas"}},
        {"pt-PT",new[]{"Bombardeamento aéreo","Expresso do feno","Pisadela do gigante","Bombas ilimitadas"}},
        {"it",new[]{"Incursione aerea","Espresso del fieno","Pestone del gigante","Bombe illimitate"}},
        {"nl",new[]{"Luchtaanval","Hooiveldexpress","Reuzenstamp","Onbeperkte bommen"}},
        {"ru",new[]{"Авианалёт","Сенной экспресс","Топот великана","Бесконечные бомбы"}},
        {"uk",new[]{"Авіаналіт","Сінний експрес","Тупіт велетня","Нескінченні бомби"}},
        {"pl",new[]{"Nalot","Ekspres przez siano","Tupnięcie olbrzyma","Bomby bez limitu"}},
        {"cs",new[]{"Nálet","Senný expres","Obří dupnutí","Neomezené bomby"}},
        {"sv",new[]{"Flyganfall","Höexpressen","Jättestamp","Obegränsat med bomber"}},
        {"no",new[]{"Flyangrep","Høyekspressen","Kjempetramp","Ubegrenset med bomber"}},
        {"da",new[]{"Luftangreb","Høekspressen","Kæmpetramp","Ubegrænsede bomber"}},
        {"fi",new[]{"Ilmaisku","Heinäpikajuna","Jättiläisen tömähdys","Rajattomat pommit"}},
        {"ro",new[]{"Raid aerian","Expresul fânului","Pasul uriașului","Bombe nelimitate"}},
        {"bg",new[]{"Въздушен удар","Сенен експрес","Гигантски тропот","Неограничени бомби"}},
        {"el",new[]{"Αεροπορική επιδρομή","Εξπρές του σανού","Πάτημα του γίγαντα","Απεριόριστες βόμβες"}},
        {"hu",new[]{"Légitámadás","Szénaexpressz","Óriástaposás","Korlátlan bombák"}},
        {"tr",new[]{"Hava saldırısı","Saman Ekspresi","Devin ayak darbesi","Sınırsız bomba"}},
        {"vi",new[]{"Không kích","Tàu tốc hành đồng cỏ","Cú giẫm của người khổng lồ","Bom vô hạn"}},
        {"th",new[]{"ทิ้งระเบิดทางอากาศ","รถด่วนทุ่งหญ้า","ยักษ์กระทืบ","ระเบิดไม่จำกัด"}},
        {"id",new[]{"Serangan udara","Kereta ekspres jerami","Injakan raksasa","Bom tanpa batas"}},
        {"ms",new[]{"Serangan udara","Ekspres jerami","Pijakan gergasi","Bom tanpa had"}},
        {"ar",new[]{"غارة جوية","قطار القش السريع","دوسة العملاق","قنابل بلا حدود"}},
        {"az",new[]{"Hava hücumu","Otlaq ekspresi","Nəhəngin ayaq zərbəsi","Limitsiz bombalar"}},
        {"my",new[]{"လေကြောင်းတိုက်ခိုက်မှု","မြက်ခြောက်ကွင်း အမြန်ရထား","ဘီလူးကြီး ခြေဆောင့်ချက်","အကန့်အသတ်မဲ့ ဗုံးများ"}},
        {"he",new[]{"תקיפה אווירית","רכבת החציר המהירה","רקיעת הענק","פצצות ללא הגבלה"}},
        {"hr",new[]{"Zračni napad","Ekspres kroz sijeno","Gaženje diva","Neograničene bombe"}}
    };
    public static string Title(int id,bool zh) {
        if(id==5)return GameLocalization.Text("Giant hay bale");
        var code=GameLocalization.CurrentCode;
        if(code=="es-419")code="es";
        if(!PrizeNames.TryGetValue(code ?? "",out var names))names=PrizeNames[zh?"zh-Hans":"en"];
        return names[id>=1 && id<=3?id-1:3];
    }
    public static RecoveryDrawPrize Begin(HaystackDirector farm,PhysicsPlayerController player,int kind){
        if (kind == 3) return null;
        var obj=new GameObject("Farm prize "+kind);
        obj.transform.SetParent(farm.transform,false);
        var prize=obj.AddComponent<RecoveryDrawPrize>();
        prize.farm=farm; prize.host=player; prize.kind=kind; prize.start=Time.time;
        if (prize.IsBaleDrop)
        {
            prize.BeginBaleDrop();
            active = prize;
            return prize;
        }
        prize.marker=prize.Part(obj.transform,PrimitiveType.Cylinder,"Landing marker",Vector3.zero,new Vector3(2,.045f,2),"FFC338");
        prize.marker.gameObject.SetActive(false);
        active=prize;
        return prize;
    }
    void BeginBaleDrop()
    {
        target = farm.GetPrizeBaleLanding();
        Vector3 towardWheel = Vector3.ProjectOnPlane(host.transform.position - target, Vector3.up).normalized;
        if (towardWheel.sqrMagnitude < .01f) towardWheel = Vector3.back;
        baleCameraOffset = ClearBaleView(towardWheel * 9f + Vector3.Cross(Vector3.up, towardWheel) * 8f);
        baleGeneration = farm.GiftPileGeneration;
        baleStarted = Time.time;
        model = new GameObject("Giant prize bale").transform;
        model.SetParent(transform, false);
        var prefab = Resources.Load<GameObject>("machineremakes/CompostBale");
        if (prefab)
        {
            Transform bale = Instantiate(prefab, model, false).transform;
            var renderers = bale.GetComponentsInChildren<Renderer>();
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            bale.localScale *= 4f / Mathf.Max(bounds.size.x, bounds.size.z);

            bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            bale.position += model.position - bounds.center;
            baleBottomOffset = bounds.extents.y;
        }
        else
        {
            baleBottomOffset = 1.43f;
            Box("Pressed straw", Vector3.zero, new Vector3(4f, 2.8f, 3f), "DCB55B");
            Box("Twine", Vector3.left * 1.15f, new Vector3(.09f, 2.86f, 3.06f), "805E32");
            Box("Twine", Vector3.right * 1.15f, new Vector3(.09f, 2.86f, 3.06f), "805E32");
        }
        model.position = target + Vector3.up * (baleBottomOffset + BaleDropHeight);
    }

    // Plan against the lowest point of the fall so the camera stays steady during descent.
    Vector3 ClearBaleView(Vector3 preferred)
    {
        preferred.y = 0f;
        Vector3 best = Vector3.up * 17f;
        float bestCost = 24f;
        for (int i = 0; i < 12; i++)
        {
            int turn = (i + 1) / 2;
            Vector3 run = Quaternion.AngleAxis((i % 2 == 0 ? -30f : 30f) * turn, Vector3.up) * preferred;
            Vector3 side = Vector3.Cross(Vector3.up, run.normalized);
            float rise = 8f;
            for (int step = 24; step >= 1 && rise < bestCost; step--)
            {
                float t = step / 24f;
                Vector3 center = target + run * t;
                // Cover the visible width of the bale as the sight lines converge at the lens.
                Vector3 edge = side * (1.8f * (1f - t));
                float top = Mathf.Max(farm.ClearingSurface(center), Mathf.Max(
                    farm.ClearingSurface(center - edge), farm.ClearingSurface(center + edge)));
                float obstruction = top - target.y;
                if (obstruction > .05f)
                    rise = Mathf.Max(rise, (obstruction + .35f) / t);
                if (step == 24) rise = Mathf.Max(rise, obstruction + 2f);
            }
            float cost = rise + turn * .6f;
            if (cost >= bestCost) continue;
            best = run + Vector3.up * rise;
            bestCost = cost;
            if (rise <= 8f) break;
        }
        return best;
    }

    void UpdateBaleDrop()
    {
        if (baleGeneration != farm.GiftPileGeneration)
        {
            finished = true;
            Destroy(gameObject);
            return;
        }

        float age = Time.time - baleStarted;
        if (!hit)
        {
            float progress = Mathf.Clamp01(age / BaleFallSeconds);
            target.y = farm.ClearingSurface(target);
            model.position = target + Vector3.up * (baleBottomOffset + BaleDropHeight * (1f - progress * progress));
            if (progress >= 1f)
            {
                hit = true;
                farm.LandPrizeBale(target);
                target.y = farm.ClearingSurface(target);
                if (Vector3.ProjectOnPlane(baleCameraOffset, Vector3.up).sqrMagnitude > .01f)
                    baleCameraOffset = ClearBaleView(baleCameraOffset);
                model.gameObject.SetActive(false);
            }
        }

        if (age >= BaleShowSeconds)
        {
            finished = true;
            Destroy(gameObject);
        }
    }

    Transform Part(Transform root,PrimitiveType type,string name,Vector3 pos,Vector3 size,string color){
        var obj=GameObject.CreatePrimitive(type);
        obj.name=name; obj.GetComponent<Collider>().enabled=false;
        obj.transform.SetParent(root,false);obj.transform.localPosition=pos;obj.transform.localScale=size;
        obj.GetComponent<Renderer>().sharedMaterial=RecoveryMarketFixtures.Finish(color);
        return obj.transform;
    }
    Transform Box(string name,Vector3 p,Vector3 size,string color){
        return Part(model,PrimitiveType.Cube,name,p,size,color);
    }
    Vector3 Center=>farm.DomeCenterWorld;
    Vector3 Surface(Vector3 p){p.y=farm.ClearingSurface(p);return p;}
    const float ThrowGravity = 18f;
    Vector3 ThrowVelocity(Vector3 origin){
        Vector3 forward = Vector3.ProjectOnPlane(host.ServerViewRotation * Vector3.forward, Vector3.up);
        if (forward.sqrMagnitude < .001f) forward = host.transform.forward;
        float rise = 2f * Mathf.Max(0f, host.ServerEyePosition.y + .5f - origin.y);
        return forward.normalized * 15f + Vector3.up * Mathf.Sqrt(2f * ThrowGravity * rise);
    }

    // Sweep short segments so low frame rates cannot skip a steep hay face.
    bool TraceThrow(Vector3 origin, Vector3 velocity, float start, float end, out Vector3 point){
        point = origin;
        int steps = Mathf.Max(1, Mathf.CeilToInt((end-start)*60f));
        for(int i=1;i<=steps;i++){
            float t = Mathf.Lerp(start,end,(float)i/steps);
            point = origin + velocity*t - Vector3.up*(.5f*ThrowGravity*t*t);
            float surface = farm.ClearingSurface(point);
            if(point.y <= surface) return true;
        }
        return false;
    }

    static readonly Mesh[] meshes=new Mesh[7];
    static readonly Material[][] paints=new Material[7][];
    internal static void Dress(Transform root,int id){
        if(!meshes[id]){
            var verts=new System.Collections.Generic.List<Vector3>();
            var groups=new System.Collections.Generic.Dictionary<string,System.Collections.Generic.List<int>>();
            using(var r=new System.IO.BinaryReader(System.IO.File.OpenRead(System.IO.Path.Combine(Application.streamingAssetsPath,"DrawPrizes",id==5?"pavilion.mesh":id==6?"wheel.mesh":"prize"+id+".mesh")))){
                int parts=r.ReadInt32();
                for(int p=0;p<parts;p++){
                    string hex=System.Text.Encoding.ASCII.GetString(r.ReadBytes(6));
                    // The wheel keeps its brass rim and hub. Prize odds generate the face at runtime.
                    if(id==6 && hex!="F5B838"){
                        int vertices=r.ReadInt32(), indices=r.ReadInt32();
                        r.BaseStream.Seek(vertices*12L+indices*4L,System.IO.SeekOrigin.Current);
                        continue;
                    }
                    if(!groups.TryGetValue(hex,out var faces)){faces=new System.Collections.Generic.List<int>();groups.Add(hex,faces);}
                    int nv=r.ReadInt32(),ni=r.ReadInt32(),offset=verts.Count;
                    for(int v=0;v<nv;v++)verts.Add(new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle()));
                    for(int n=0;n<ni;n++)faces.Add(offset+r.ReadInt32());
                }
            }
            var mesh=new Mesh();if(verts.Count>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;mesh.SetVertices(verts);mesh.subMeshCount=groups.Count;
            paints[id]=new Material[groups.Count];int slot=0;
            foreach(var g in groups){mesh.SetTriangles(g.Value,slot);paints[id][slot++]=RecoveryMarketFixtures.Finish(g.Key);}
            mesh.RecalculateNormals();mesh.RecalculateBounds();meshes[id]=mesh;
        }
        root.gameObject.AddComponent<MeshFilter>().sharedMesh=meshes[id];
        root.gameObject.AddComponent<MeshRenderer>().sharedMaterials=paints[id];
    }
    Renderer aircraftHull;
    void KeepAircraftAboveHay()
    {
        var heap = farm.PhysicsHay;
        float summit = Center.y + farm.DomeHeight;
        if (heap != null)
        {
            float peak = float.NegativeInfinity;
            for (int i = 0; i < heap.CellCount; i++)
                if (heap.UnitsAt(i) > 0)
                    peak = Mathf.Max(peak, heap.GroundAt(i) + heap.HeightAt(i));
            summit = Mathf.Max(summit, heap.Origin.y + peak);
        }
        float lift = summit + 5f - aircraftHull.bounds.min.y;
        if (lift > 0f) model.position += Vector3.up * lift;
    }
    void Build(){
        model=new GameObject(Title(kind,false)).transform;model.SetParent(transform,false);
        Dress(model,kind);
        if(kind==4){
            var mole=host.GetComponentInChildren<NativeMolePlayer>(true);
            var grip=mole ? mole.RightGrip : null;
            model.SetParent(grip ? grip : host.transform,true);
            var bounds=meshes[4].bounds;
            float scale=.88f/Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z);
            var parentScale=model.parent.lossyScale;
            model.localScale=new Vector3(scale/parentScale.x,scale/parentScale.y,scale/parentScale.z);
            var hand=grip ? grip.position : host.ServerEyePosition+host.transform.right*.4f+host.transform.forward*.55f-Vector3.up*.35f;
            model.position=hand+host.transform.forward*.35f-model.TransformVector(bounds.center);
        }
        if(kind==2){model.localScale=Vector3.one*Mathf.Max(1,(farm.DomeRadius*2.4f)/10.5f);BuildSpeedLines();}
        if(kind==3)model.localScale=Vector3.one*Mathf.Max(1,(farm.DomeRadius*2.2f)/5.6f);
        if(kind==1){
            model.position=Center+Vector3.up*(farm.DomeRadius+9)-Vector3.forward*farm.DomeRadius;
            aircraftHull=model.GetComponent<Renderer>();
            KeepAircraftAboveHay();
        }
    }    void Update(){
        if(!farm || !host || !farm.ClearingFarm || farm.IsVictory || farm.IsPileResetting){Destroy(gameObject);return;}
        if(finished){if(pending==0)Destroy(gameObject);return;}
        if (IsBaleDrop)
        {
            UpdateBaleDrop();
            return;
        }
        float age=Time.time-start;
        if(age<0)return;
        bool input=host.AcceptGameplayInput && !host.IsCollapsed && Mouse.current!=null;
        if(kind==1 && input && Cursor.lockState==CursorLockMode.Locked){
            Vector2 delta=Mouse.current.delta.ReadValue();
            orbitYaw=Mathf.Repeat(orbitYaw+delta.x*.16f,360f);
            orbitPitch=Mathf.Clamp(orbitPitch-delta.y*.16f,-22f,82f);
        }
        if (kind == 4 && (!input || Cursor.lockState != CursorLockMode.Locked))
        {
            start += Time.deltaTime;
            next += Time.deltaTime;
            throwStarted += Time.deltaTime;
            marker.gameObject.SetActive(false);
            return;
        }
        bool firing=input && Mouse.current.leftButton.isPressed;
        if(!model){Build();model.gameObject.SetActive(kind==1 || kind==4);}
        if(kind==1 || kind==4){
            if(age>=BombPrizeSeconds && (kind!=4 || !throwPending && Time.time-throwStarted>=ThrowDuration)){finished=true;marker.gameObject.SetActive(false);model.gameObject.SetActive(false);return;}
            if(kind==1){
                var keys=Keyboard.current;
                float turn=input && keys!=null? (keys.dKey.isPressed?1:0)-(keys.aKey.isPressed?1:0):0;
                model.Rotate(0,turn*100*Time.deltaTime,0);
                model.position+=model.forward*7*Time.deltaTime;
                var offset=Vector3.ProjectOnPlane(model.position-Center,Vector3.up);
                if(offset.magnitude>farm.DomeRadius+8 && Vector3.Dot(offset,model.forward)>0)
                    model.rotation=Quaternion.RotateTowards(model.rotation,Quaternion.LookRotation(-offset),160*Time.deltaTime);
                KeepAircraftAboveHay();
                target=Surface(model.position+model.forward*2);
                marker.gameObject.SetActive(true);marker.position=target+Vector3.up*.15f;
            }
            if (kind == 4)
                model.gameObject.SetActive(throwPending || Time.time - throwStarted >= ThrowDuration);
            if(firing && age<BombPrizeSeconds && Time.time>=next){
                next=Time.time+(kind==1?.65f:.32f);
                if (kind == 1)
                    StartCoroutine(Bomb(model.position, target));
                else if (!throwPending && Time.time - throwStarted >= ThrowDuration)
                {
                    throwStarted = Time.time;

                    throwPending = true;
                }
            }
            return;
        }
        if(kind==2 && !committed){
            Vector3 forward = new Vector3(.94f,0,.34f).normalized;
            trainStart = Center - forward * (farm.DomeRadius * 1.5f + 8f + meshes[2].bounds.extents.magnitude * model.lossyScale.magnitude);
            if(TerrainSandService.TryGetTerrainHeight(trainStart,out float ground))trainStart.y=ground;
            heading = Quaternion.AngleAxis(22f*Mathf.Sin(Mathf.Min(age,TrainAimSeconds)*Mathf.PI),Vector3.up)*forward;
            model.SetPositionAndRotation(trainStart,Quaternion.LookRotation(heading));
            model.gameObject.SetActive(true);
            target=Surface(trainStart+heading*Vector3.Distance(trainStart,Center));
            marker.position=target+Vector3.up*.2f;
            marker.gameObject.SetActive(true);
            if(age<TrainAimSeconds && !(input && Cursor.lockState==CursorLockMode.Locked && Mouse.current.leftButton.wasPressedThisFrame))return;
            committed=true;
            launched=Time.time;
            lastTrain=trainStart+heading*(meshes[2].bounds.max.z*model.lossyScale.z);
            marker.gameObject.SetActive(false);
        }else if(!committed){
            target=Surface(Center+Vector3.back*(farm.DomeRadius*.77f));
            committed=true;launched=Time.time;
            heading=new Vector3(.94f,0,.34f).normalized;
            model.rotation=Quaternion.LookRotation(heading);model.gameObject.SetActive(true);
        }
        float t=Time.time-launched;
        if(kind==2){
            float progress=Mathf.Clamp01(t/2.15f);
            Vector3 p=trainStart+heading*((Vector3.Distance(trainStart,Center)+farm.DomeRadius*1.45f+15f)*progress);
            model.position=p;
            speedLines.gameObject.SetActive(progress>0f && progress<1f);
            var bounds=meshes[2].bounds;
            Vector3 front=p+heading*(bounds.max.z*model.lossyScale.z);
            if(Time.time>=next && (front-lastTrain).sqrMagnitude>.01f){
                float radius=Mathf.Clamp(bounds.extents.x*model.lossyScale.x*1.28f,2.5f,16f);
                int cleared=farm.SkimTrainTrailServer(lastTrain,front,radius,host.OwnerClientId,trainFloors);
                if(cleared>0){
                    removed+=cleared;
                    ScatterTrailItems(lastTrain, front, radius);
                    Scatter(front+Vector3.up*radius,radius,true);
                }
                lastTrain=front;
                next=Time.time+.055f;
            }
            if(t>=2.15f){model.gameObject.SetActive(false);if(t>=4.65f)finished=true;}        }else{
            float y=t<1.6f?Mathf.Lerp(18,0,Mathf.Pow(t/1.6f,3)):Mathf.Clamp01((t-2.2f)/1.4f)*18;
            model.position=target+Vector3.up*y;
            if(!hit && t>=1.6f){hit=true;removed+=farm.RemoveHayCapsuleServer(target-heading*2,target+heading*2,3.6f,host.OwnerClientId);}
            if(t>=3.6f)finished=true;
        }
    }
    ParticleSystem strawBurst, dustBurst;
    ParticleSystem BurstEmitter(bool straw){
        var root=new GameObject(straw?"Flying straw":"Rolling dust");
        root.transform.SetParent(transform,false);
        var ps=root.AddComponent<ParticleSystem>();
        ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=ps.main;main.loop=false;main.simulationSpace=ParticleSystemSimulationSpace.World;
        main.maxParticles=kind==2?(straw?1800:72):160;main.startSize3D=true;main.gravityModifier=straw?1f:0f;
        if(kind==2 && straw) main.gravityModifier=strawGravity/Mathf.Max(.01f,Mathf.Abs(Physics.gravity.y));
        var emission=ps.emission;emission.enabled=false;
        var shape=ps.shape;shape.enabled=false;
        var sample=GameObject.CreatePrimitive(straw?PrimitiveType.Cube:PrimitiveType.Sphere);
        var renderer=ps.GetComponent<ParticleSystemRenderer>();renderer.renderMode=ParticleSystemRenderMode.Mesh;
        renderer.mesh=sample.GetComponent<MeshFilter>().sharedMesh;
        renderer.sharedMaterial=RecoveryMarketFixtures.Finish(straw?"D5AC58":"746964");
        sample.SetActive(false);Destroy(sample);
        var size=ps.sizeOverLifetime;size.enabled=true;
        size.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,.55f),new Keyframe(.22f,1),new Keyframe(1,.02f)));
        ps.Play();return ps;
    }
    void Scatter(Vector3 point,float radius,bool hasHay){
        if(!dustBurst)dustBurst=BurstEmitter(false);
        if(hasHay && !strawBurst)strawBurst=BurstEmitter(true);
        int count=hasHay?(kind==2?112:30):8;
        for(int i=0;i<count;i++){
            bool straw=i>=(kind==2?3:8);
            Vector2 dir=Random.insideUnitCircle.normalized;
            Vector3 outward=new Vector3(dir.x,0,dir.y);
            float width=Random.Range(.28f,.52f)*radius;
            var part=new ParticleSystem.EmitParams{
                position=point+outward*radius*Random.Range(.18f,.55f),
                velocity=outward*radius*Random.Range(1.1f,2.4f)+Vector3.up*(straw?(kind==2?Random.Range(7f,15f):Random.Range(3f,7f)):2f),
                startLifetime=Random.Range(.65f,1.15f),
                startSize3D=straw?new Vector3(.065f,width,.09f):new Vector3(width,width*.85f,width),
                rotation3D=Random.insideUnitSphere*130,
                angularVelocity3D=Random.insideUnitSphere*(straw?340:50)
            };
            if (kind==2 && straw){
                outward=(Vector3.Cross(Vector3.up,heading)*(i%2==0?1f:-1f)-heading*Random.Range(.05f,.45f)).normalized;
                part.position=point+outward*radius*Random.Range(.35f,.95f);
                float thickness=Mathf.Clamp(radius*.055f,.22f,.52f);
                part.startSize3D=new Vector3(thickness,width*1.65f,thickness*1.3f);
                float apex=model.position.y+trainBase+trainHeight*(i%5==0?2f:Random.Range(1.35f,1.98f));
                float vy=Mathf.Sqrt(2f*strawGravity*Mathf.Max(.01f,apex-part.position.y));
                part.velocity=outward*radius*Random.Range(1.1f,2.4f)+Vector3.up*vy;
                part.startLifetime=2f*vy/strawGravity;
            }
            if (straw) HayVisualBudget.Emit(strawBurst, part, 1);
            else dustBurst.Emit(part, 1);
        }
    }
    NativeMolePlayer prizeActor;
    void LateUpdate()
    {
        if (kind == 4 && host && model)
        {
            if (!prizeActor) prizeActor = host.GetComponentInChildren<NativeMolePlayer>(true);
            var hand = prizeActor ? prizeActor.GiftHand : null;
            if (hand)
            {
                GetBombThrowPose(host,out float swing,out float weight);
                Vector3 center = hand.position + host.transform.forward * (.28f + swing * weight * .6f)
                    + Vector3.up * (.12f + weight * .38f);
                model.position = center - model.TransformVector(meshes[4].bounds.center);
            }
        }
        if (!model || !farm || !host || !farm.ClearingFarm || farm.IsVictory || farm.IsPileResetting ||
            !throwPending || Time.time - throwStarted < ThrowRelease)
            return;

        // The mole updates its grip before the projectile takes its launch position.
        throwPending = false;
        Vector3 origin = model.TransformPoint(meshes[4].bounds.center);
        model.gameObject.SetActive(false);
        StartCoroutine(Bomb(origin, origin));
    }

    internal static void GetBombThrowPose(PhysicsPlayerController player, out float swing, out float weight)
    {
        swing = 0f;
        weight = 0f;
        if (!HoldingBomb(player))
            return;

        float age = Time.time - active.throwStarted;
        if (active.throwPending)
            age = Mathf.Min(age, ThrowRelease);
        swing = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.07f, ThrowRelease, age));
        weight = age < ThrowRelease
            ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .07f, age))
            : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ThrowRelease, ThrowDuration, age));
    }

    IEnumerator Bomb(Vector3 from,Vector3 to){
        pending++;
        var ball=new GameObject("Prize bomb").transform;ball.SetParent(transform,false);Dress(ball,4);
        float t=0;
        if(kind==4){
            Vector3 velocity=ThrowVelocity(from);
            ball.position=from;
            while(t<2f){
                yield return null;
                float nextTime=Mathf.Min(2f,t+Time.deltaTime);
                bool hit=TraceThrow(from,velocity,t,nextTime,out to);
                ball.position=to;
                if(hit) break;
                t=nextTime;
            }
        }else{
            while(t<1){ball.position=Vector3.Lerp(from,to,t)+Vector3.up*(4*t*(1-t));yield return null;t+=Time.deltaTime*1.6f;}
        }
        float originalRadius=kind==1?3.2f:2.1f;
        float clearRadius = kind == 4 ? 2f : originalRadius * .5f;
        float effectRadius=originalRadius*3f;
        int cleared=farm.RemoveHaySphereServer(to,clearRadius,host.OwnerClientId);
        if (cleared > 0) DigOddity.OnBlastClear(to);
        removed+=cleared;
        if (kind == 4 && farm.IsServer)
            LivingExplosionDamage.ApplyFarmPrizeServer(farm.gameObject.scene, to, originalRadius);
        Vector3 burst=to+Vector3.up*.25f;
        GameplayEventSfx.PlayWorld(GameplaySfxEvent.Explosion,burst,volumeScale:.42f);
        ExplosionFlashPresentation.PlayAirstrikeAccent(burst,effectRadius*.64f);
        Scatter(burst,effectRadius,cleared>0);
        GameplayVfxRouter.PlayScaled(GameplayVfxEvent.ExplosionSmoke,burst,Vector3.up,1f,effectRadius*.28f);
        if(cleared>0)
            GameplayVfxRouter.PlayScaled(GameplayVfxEvent.ShovelHarvestChaff,burst,Vector3.up,2f,effectRadius*.9f);
        Destroy(ball.gameObject);
        // Keep this prize alive through the smoke and straw from its final impact.
        yield return new WaitForSeconds(1.5f);
        pending--;
    }
    static RecoveryDrawPrize active;
    int removed;
    GUIStyle timerLabel;
    void OnGUI()
    {
        bool trainAim = kind == 2 && !committed;
        if ((!trainAim && kind != 4) || finished || active != this || !host || !host.IsOwner ||
            ProductionCanvasHud.CoveringFarm || Event.current.type != EventType.Repaint) return;
        float duration = trainAim ? TrainAimSeconds : BombPrizeSeconds;
        float remaining = duration - (Time.time - start);
        if (remaining <= 0f) return;

        float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
        var previousMatrix = GUI.matrix;
        var previousColor = GUI.color;
        if (timerLabel == null) timerLabel = new GUIStyle(GUI.skin.label) {fontStyle=FontStyle.Bold};
        timerLabel.font = FarmHudCopy.FontForLocale(GameUiTypography.SourceFont);
        timerLabel.fontSize = 16;
        var code = GameLocalization.CurrentCode;
        bool zh = code.StartsWith("zh");
        var caption = new GUIContent(GameLocalizationSupplement.ForDisplay(trainAim ? (GameLocalization.Text("Left click to launch the train")) : Title(4,zh),code));
        float width = Mathf.Max(224, Mathf.Ceil(timerLabel.CalcSize(caption).x) + 104);
        GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - width * scale) * .5f,
            Screen.height * .75f, 0), Quaternion.identity, new Vector3(scale, scale, 1));
        var accent = remaining <= 3f ? new Color(1f,.43f,.24f) : new Color(1f,.78f,.31f);
        GUI.color = new Color(.14f,.10f,.07f,.94f);
        GUI.DrawTexture(new Rect(0,0,width,46),Texture2D.whiteTexture);
        GUI.color = new Color(.39f,.31f,.24f);
        GUI.DrawTexture(new Rect(0,42,width,4),Texture2D.whiteTexture);
        GUI.color = accent;
        GUI.DrawTexture(new Rect(0,42,width * Mathf.Clamp01(remaining / duration),4),Texture2D.whiteTexture);
        GUI.color = Color.white;
        var badge = trainAim ? RecoveryMarketFixtures.PrizeIcon(2) : RecoveryMarketFixtures.BombBadge;
        if (badge) GUI.DrawTexture(new Rect(5,3,36,36),badge,ScaleMode.ScaleToFit);
        timerLabel.alignment = TextAnchor.MiddleLeft;
        timerLabel.fontSize = 16;
        timerLabel.normal.textColor = new Color(1f,.95f,.83f);
        GUI.Label(new Rect(43,0,width-100,42),caption,timerLabel);
        timerLabel.alignment = TextAnchor.MiddleRight;
        timerLabel.fontSize = 23;
        timerLabel.normal.textColor = accent;
        GUI.Label(new Rect(width-55,0,46,42),Mathf.CeilToInt(remaining) + (zh ? "\u79d2" : "s"),timerLabel);
        GUI.matrix = previousMatrix;
        GUI.color = previousColor;
    }
    internal static bool HoldingBomb(PhysicsPlayerController player) => active && active.host==player && active.kind==4 && !active.finished;
    void OnDestroy(){if(kind==4 && model)Destroy(model.gameObject);if(active==this)active=null;Debug.Log("[DrawPrize] kind="+kind+" cleared="+removed+" finished="+finished);}
    internal static bool Frame(PhysicsPlayerController player,Transform view){
        var prize=active;
        if (!prize || prize.host != player || !prize.model || prize.finished) return false;
        if (prize.IsBaleDrop)
        {
            Vector3 landing = prize.target;
            Vector3 shot = landing + prize.baleCameraOffset;
            shot.y = Mathf.Max(shot.y, prize.Surface(shot).y + 2f);
            Vector3 subject = prize.hit ? landing : Vector3.Lerp(landing + Vector3.up, prize.model.position, .65f);
            Vector3 up = shot.x == landing.x && shot.z == landing.z ? Vector3.forward : Vector3.up;
            view.SetPositionAndRotation(shot, Quaternion.LookRotation(subject - shot, up));
            return true;
        }
        if (!prize.model.gameObject.activeSelf && !(prize.kind == 2 && prize.committed)) return false;
        Vector3 eye,focus;
        if(prize.kind==1){
            var plane=prize.model;
            var orbit=Quaternion.Euler(prize.orbitPitch,plane.eulerAngles.y+prize.orbitYaw,0);
            eye=plane.position+orbit*(Vector3.back*8f);
            focus=plane.position-orbit*Vector3.up*1.25f;
        }else if(prize.kind==2 && !prize.committed){
            Vector3 axis=new Vector3(.94f,0,.34f).normalized;
            focus=Vector3.Lerp(prize.trainStart,prize.Center,.5f);
            eye=prize.trainStart-axis*prize.farm.DomeRadius*.55f+Vector3.up*prize.farm.DomeRadius*.9f;
        }else if(prize.committed){
            Vector3 side=Vector3.Cross(Vector3.up,prize.heading);
            float beat=Time.time-prize.launched;
            Vector3 action=prize.model.position;
            if(prize.kind==2){
                focus=action+Vector3.up*1.3f;
                if(beat<2){eye=focus+prize.heading*9+side*4+Vector3.up*2;}
                else if(beat<6){eye=focus+side*12-prize.heading*3+Vector3.up*4;}
                else{focus=Vector3.Lerp(action,prize.target,.45f);eye=focus+side*15-prize.heading*12+Vector3.up*15;}
            }else{
                focus=Vector3.Lerp(prize.target,action,beat<1.6f?.7f:.15f)+Vector3.up*2;
                eye=beat<1.6f?focus+side*11+prize.heading*5+Vector3.up*2:
                    beat<2.3f?focus+side*8+prize.heading*6+Vector3.up*3:
                    focus+side*13+prize.heading*9+Vector3.up*10;
            }
            float scale=prize.model.localScale.x;
            focus=action+Vector3.up*(prize.kind==2?1.3f:2.4f)*scale;
            Vector3 front=Vector3.back;
            if(prize.kind==2){
                if(beat<.85f)eye=focus+(front*3.8f+prize.heading*5+Vector3.up*.7f)*scale;
                else if(beat<2.15f)eye=focus+(front*9-prize.heading*2+Vector3.up*4)*scale;
                else {
                    float reveal=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(2.15f,2.65f,beat));
                    float alongTrack = Vector3.Dot(prize.Center - prize.trainStart, prize.heading);
                    Vector3 trailMidpoint = prize.trainStart + prize.heading * alongTrack;
                    trailMidpoint = prize.Surface(trailMidpoint);
                    focus=Vector3.Lerp(focus,trailMidpoint,reveal);
                    Vector3 chase=(front*9-prize.heading*2+Vector3.up*4)*scale;
                    float exitOffset = prize.farm.DomeRadius + 4f;
                    float cameraDistance = Mathf.Sqrt(exitOffset * exitOffset + 3.5f * 3.5f);
                    float pitch = 15f * Mathf.Deg2Rad;
                    float cameraRise = cameraDistance * Mathf.Sin(pitch);
                    float cameraRun = cameraDistance * Mathf.Cos(pitch);
                    Vector3 overview = prize.heading * cameraRun + Vector3.up * cameraRise;
                    eye=focus+Vector3.Lerp(chase,overview,reveal);
                }
            }else{
                eye=focus+(beat<1.6f?front*12+Vector3.right*4+Vector3.up*2:
                    beat<2.3f?front*9+Vector3.left*3+Vector3.up*3:
                    front*15+Vector3.right*5+Vector3.up*9)*scale;
            }            eye.y=Mathf.Max(eye.y,prize.Surface(eye).y+1.5f);        }else return false;
        view.SetPositionAndRotation(eye,Quaternion.LookRotation(focus-eye));
        return true;
    }
}
