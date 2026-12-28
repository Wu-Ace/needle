using UnityEngine;
using UnityEngine.InputSystem;

namespace NeedleInAHaystack.Gameplay
{
    public sealed partial class HaystackDirector
    {
        static readonly Texture2D[] harvestIcons=new Texture2D[3];
        static Texture2D HarvestIcon(int tier)
        {
            int index=tier-5;
            if(harvestIcons[index])return harvestIcons[index];
            string file=System.IO.Path.Combine(Application.streamingAssetsPath,"HarvestTools",index switch { 0 => "cyclone.png", 1 => "gravity.png", _ => "katana.png" });
            var icon=new Texture2D(2,2,TextureFormat.RGBA32,false);
            icon.LoadImage(System.IO.File.ReadAllBytes(file),true);
            return harvestIcons[index]=icon;
        }

        readonly System.Collections.Generic.List<Transform> flyingHarvestShots = new System.Collections.Generic.List<Transform>();
        bool harvestEquipped;
        internal void MatchHarvestView(Transform held)
        {
            if(!held)return;
            bool bale=harvestModel==HayTool.BaleLauncher;
            var model=held.Find("Workshop model");
            if(!model)return;
            if (bale)
            {
                if (Mouse.current != null && Mouse.current.leftButton.isPressed && !waitForRelease)
                {
                    model.Find("Left reel").Rotate(Vector3.right, 720f * Time.deltaTime, Space.Self);
                    model.Find("Right reel").Rotate(Vector3.right, -720f * Time.deltaTime, Space.Self);
                }
                return;
            }
            var load=model.Find(bale?"Twine-bound straw bale":"Harvest singularity");
            var spiral=model.Find("Charge spiral");
            if(!spiral || !load)return;
            float age=Time.time-chargeAt;
            float charge=charging?Mathf.Clamp01(age/(bale?1.15f:.75f)):0;
            load.localScale=Vector3.one*(bale?Mathf.Lerp(.13f,.205f,charge):Mathf.Lerp(.147f,.26f,charge));
            spiral.gameObject.SetActive(charging);
            if(!charging)return;
            var body=held.GetComponentInParent<PhysicsPlayerController>();
            var capsule=body?body.GetComponent<CapsuleCollider>():null;
            float height=capsule?capsule.bounds.size.y:1.8f;
            float radius=Mathf.Max(.5f,height)*.75f*Mathf.Lerp(.45f,1f,charge);
            for(int arm=0;arm<spiral.childCount;arm++){
                var line=spiral.GetChild(arm).GetComponent<LineRenderer>();
                for(int k=0;k<line.positionCount;k++){
                    float t=k/(float)(line.positionCount-1);
                    float angle=arm*2f*Mathf.PI/spiral.childCount+age*(bale?7f:-9f)+t*(bale?3.5f:6f);
                    Vector3 radial=model.right*Mathf.Cos(angle)+model.up*Mathf.Sin(angle);
                    line.SetPosition(k,load.position+radius*t*radial+model.forward*radius*(bale?.55f*t:.14f*Mathf.Sin(angle)));
                }
            }
        }
        HayTool harvestModel;
        const float MinimumOrbTravel = 6f;
        const int GravityHarvesterCutBudget = 21000;
        float chargeAt, nextHarvestCut;
        bool charging, waitForRelease;

        static Transform HarvestPart(Transform parent, string name, PrimitiveType shape, Vector3 position, Vector3 size, string color)
        {
            var part = GameObject.CreatePrimitive(shape);
            part.name = name;
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            part.GetComponent<Renderer>().sharedMaterial = RecoveryMarketFixtures.Finish(color);
            return part.transform;
        }

        static readonly System.Collections.Generic.Dictionary<string,(Mesh mesh,Material[] paints)> harvestMeshes=new();
        static void FitHarvestMesh(Transform root,string name)
        {
            if(!harvestMeshes.TryGetValue(name,out var asset)){
                string file=System.IO.Path.Combine(Application.streamingAssetsPath,"HarvestTools",name+".mesh");
                using var input=new System.IO.BinaryReader(System.IO.File.OpenRead(file));
                int count=input.ReadInt32();
                var verts=new System.Collections.Generic.List<Vector3>();
                var tris=new int[count][];
                asset.paints=new Material[count];
                for(int part=0;part<count;part++){
                    string color=System.Text.Encoding.ASCII.GetString(input.ReadBytes(6));
                    asset.paints[part]=RecoveryMarketFixtures.Finish(color);
                    int nv=input.ReadInt32(),ni=input.ReadInt32(),offset=verts.Count;
                    for(int i=0;i<nv;i++)verts.Add(new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle()));
                    tris[part]=new int[ni];
                    for(int i=0;i<ni;i++)tris[part][i]=offset+input.ReadInt32();
                }
                asset.mesh=new Mesh{name=name};
                asset.mesh.SetVertices(verts);asset.mesh.subMeshCount=count;
                for(int i=0;i<count;i++)asset.mesh.SetTriangles(tris[i],i);
                asset.mesh.RecalculateNormals();asset.mesh.RecalculateBounds();
                harvestMeshes[name]=asset;
            }
            root.gameObject.AddComponent<MeshFilter>().sharedMesh=asset.mesh;
            root.gameObject.AddComponent<MeshRenderer>().sharedMaterials=asset.paints;
        }
        static Transform HarvestPayload(Transform parent,bool bale)
        {
            var root=new GameObject(bale?"Twine-bound straw bale":"Harvest singularity").transform;
            root.SetParent(parent,false);
            FitHarvestMesh(root,bale?"bale":"orb");
            return root;
        }
        void ClearHarvestTool()
        {
            foreach(var shot in flyingHarvestShots)
                if(shot)Destroy(shot.gameObject);
            flyingHarvestShots.Clear();
            harvestEquipped=charging=waitForRelease=false;
            cycloneTracking = false;
        }
        internal static Transform BuildHarvestModel(Transform root,bool bale)
        {
            if (bale)
            {
                FitHarvestMesh(root, "cyclone");
                foreach (int sign in new[] { -1, 1 })
                {
                    bool left = sign < 0;
                    var reel = new GameObject(left ? "Left reel" : "Right reel").transform;
                    reel.SetParent(root, false);
                    reel.localPosition = new Vector3(sign * .168f, .093f, .25f);
                    FitHarvestMesh(reel, left ? "cyclone-left" : "cyclone-right");
                }
                var glass = HarvestPart(root, "Transparent cassette", PrimitiveType.Cube,
                    new Vector3(0f, .3f, -.056f), new Vector3(.232f, .218f, .172f), "B2D9D4");
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader)
                {
                    if (!cycloneGlass)
                    {
                        cycloneGlass = new Material(shader) { renderQueue = 3000 };
                        cycloneGlass.SetColor("_BaseColor", new Color(.58f, .82f, .79f, .20f));
                        cycloneGlass.SetFloat("_Surface", 1f);
                        cycloneGlass.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                        cycloneGlass.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                        cycloneGlass.SetFloat("_ZWrite", 0f);
                        cycloneGlass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    }
                    glass.GetComponent<Renderer>().sharedMaterial = cycloneGlass;
                }
                else glass.gameObject.SetActive(false);
                return root;
            }
            FitHarvestMesh(root, "gravity");
            var load=HarvestPayload(root,bale);
            load.localPosition=new Vector3(0,.09f,bale?.117f:.24f);
            load.localScale=Vector3.one*(bale?.13f:.147f);
            var spiral=new GameObject("Charge spiral").transform;
            spiral.SetParent(root,false);
            for(int i=0;i<(bale?6:4);i++){
                var line=new GameObject("Intake ribbon").AddComponent<LineRenderer>();
                line.transform.SetParent(spiral,false);
                line.useWorldSpace=true;
                line.positionCount=28;
                line.startWidth=bale?.055f:.09f;
                line.endWidth=.012f;
                line.sharedMaterial=RecoveryMarketFixtures.Finish(bale?(i%2==0?"FFAE24":"FFF391"):(i%2==0?"CE42FF":"FFACFF"));
            }
            spiral.gameObject.SetActive(false);
            return load;
        }
        static Material cycloneGlass;
        const float CycloneCutInterval = .1f;
        const int CycloneMinimumCutBudget = 600;
        internal bool CycloneWorking => !waitForRelease && (LocalGameSettings.AutoHayClearing || (Mouse.current != null && Mouse.current.leftButton.isPressed));
        bool cycloneTracking;
        float nextCycloneCut;
        Vector3 cyclonePreviousPosition;
        Vector3 cyclonePreviousContact;

        void TickCycloneCollector(PhysicsPlayerController player, bool held)
        {
            if (!held)
            {
                waitForRelease = false;
                cycloneTracking = false;
                return;
            }
            if (waitForRelease || !UsesPhysicsPile) return;

            Vector3 playerPosition = player.transform.position;
            Vector3 forward = Vector3.ProjectOnPlane(player.ServerViewRotation * Vector3.forward, Vector3.up).normalized;
            Vector3 contact = playerPosition + forward * 0.95f;
            float surface = PhysicsHay.SurfaceHeight(contact);
            if (surface < playerPosition.y - 1.5f)
            {
                cycloneTracking = false;
                return;
            }
            contact.y = Mathf.Min(surface, playerPosition.y + .5f);
            Vector3 travel = Vector3.ProjectOnPlane(playerPosition - cyclonePreviousPosition, Vector3.up);
            if (!cycloneTracking || travel.sqrMagnitude > 2.25f ||
                (contact - cyclonePreviousContact).sqrMagnitude > 2.25f)
            {
                cycloneTracking = true;
                cyclonePreviousPosition = playerPosition;
                cyclonePreviousContact = contact;
                nextCycloneCut = Time.time;
            }
            if (Time.time < nextCycloneCut) return;
            nextCycloneCut = Time.time + CycloneCutInterval;

            float forwardTravel = Mathf.Max(0f, Vector3.Dot(
                Vector3.ProjectOnPlane(playerPosition - cyclonePreviousPosition, Vector3.up), forward));
            int budget = 2 * Mathf.Max(CycloneMinimumCutBudget, Mathf.RoundToInt(forwardTravel * 6000f));
            int removed = BlastPhysicsHayServer(cyclonePreviousContact, contact, .75f, budget, loosen: false);
            cyclonePreviousPosition = playerPosition;
            cyclonePreviousContact = contact;
            if (removed <= 0) return;
            RecoveryHayCountHud.RecordPlayerRemoval(this, removed);
            RecordSlingWork(removed); CreditPlayerClearing(removed);
            // Follow the newly exposed surface, staying inside the actual cutter sweep.
            Vector3 launch = contact;
            launch.y = Mathf.Clamp(PhysicsHay.OdditySupport(contact), contact.y - .75f, contact.y);
            DigOddity.TryShow(launch, player.ViewCamera, heightScale: 2f, tool: HayTool.BaleLauncher);
            TrackDigChest(player.OwnerClientId, contact);
            ChestStrawBurst(contact, 8, 1.2f);
        }

        int CutHarvestPath(Vector3 start, Vector3 end, float radius, int budget)
        {
            radius *= PlayerHarvestWidthScale;
            if(UsesPhysicsPile) return BlastPhysicsHayServer(start,end,radius,budget,loosen:false);
            return BurnHarvestPatch(new Ray(end+Vector3.up*3f,Vector3.down),budget,out _,radius,3f);
        }

        int CarveGravityFurrow(Vector3 start, Vector3 surface, bool collapse)
        {
            // Concentrate the cut under the orb so the removal budget lowers the surface locally.
            float radius = collapse ? 2.5f : 1.15f;
            float depth = collapse ? 2.4f : .85f;
            if (!UsesPhysicsPile)
                return BurnHarvestPatch(new Ray(surface + Vector3.up * 3f, Vector3.down),
                    GravityHarvesterCutBudget, out _, radius, depth);

            Vector3 inset = Vector3.down * (radius * .35f);
            int removed = BlastPhysicsHayServer(collapse ? surface : start + inset,
                surface + (collapse ? Vector3.down * depth : inset), radius, GravityHarvesterCutBudget, loosen: false);
            // Moving cuts use the collider's normal dirty-chunk queue.
            if (collapse && removed > 0) physicsHayCollider?.RebuildNear(surface);
            return removed;
        }

        void TickHarvestTool(PhysicsPlayerController player, HayTool tool)
        {
            if(!harvestEquipped || harvestModel!=tool){
                ClearHarvestTool();harvestEquipped=true;harvestModel=tool;
                waitForRelease=Mouse.current!=null && Mouse.current.leftButton.isPressed && !Mouse.current.leftButton.wasPressedThisFrame;
            }
            var mouse=Mouse.current;
            if(mouse==null)return;
            bool bale=tool==HayTool.BaleLauncher;
            if (bale)
            {
                bool autoClear = LocalGameSettings.AutoHayClearing;
                if (autoClear) waitForRelease = false;
                TickCycloneCollector(player, autoClear || mouse.leftButton.isPressed);
                return;
            }
            var aim=new Ray(player.ServerEyePosition,player.ServerViewRotation*Vector3.forward);
            if(!mouse.leftButton.isPressed)waitForRelease=false;
            if(!charging && !waitForRelease && (mouse.leftButton.isPressed || mouse.leftButton.wasPressedThisFrame)){
                waitForRelease=true;
                charging=true;
                chargeAt=Time.time;
                nextHarvestCut=0;
            }
            if(charging){
                float charge=Mathf.Clamp01((Time.time-chargeAt)/1.15f);
                if(bale && Time.time>=nextHarvestCut && TryHarvestContact(aim,player,out var intake)){
                    CutHarvestPath(intake,intake+aim.direction*.65f,1.8f,1200);
                    nextHarvestCut=Time.time+.15f;
                }
                if(!mouse.leftButton.isPressed || (bale ? charge>=1f : Time.time-chargeAt>=.75f)){
                    charging=false;
                    if(!TryHarvestContact(aim,player,out var contact)){
                        contact=player.transform.position+player.transform.forward*1.3f;
                        contact.y=ClearingSurface(contact);
                    }
                    var shotDirection=Vector3.ProjectOnPlane(aim.direction,Vector3.up).normalized;
                    if(shotDirection.sqrMagnitude<.5f)shotDirection=player.transform.forward;
                    var harvestShot=HarvestPayload(transform,bale);
                    harvestShot.localScale=Vector3.one*(bale?Mathf.Lerp(.85f,1.9f,charge):1.5f);
                    harvestShot.rotation=Quaternion.LookRotation(shotDirection);
                    harvestShot.position=contact+Vector3.up*.6f;
                    Transform[] spiralStraws=bale?null:new Transform[18];
                    if(!bale){
                        for(int i=0;i<spiralStraws.Length;i++)
                            spiralStraws[i]=HarvestPart(harvestShot,"Infalling straw",PrimitiveType.Cube,Vector3.zero,new Vector3(.045f,.045f,.37f),"FFCD61");
                    }
                    flyingHarvestShots.Add(harvestShot);
                    StartCoroutine(FlyHarvestShot(player,harvestShot,bale,shotDirection,contact,spiralStraws,!mouse.leftButton.isPressed));
                }
            }
        }

        System.Collections.IEnumerator FlyHarvestShot(PhysicsPlayerController player, Transform harvestShot, bool bale,
            Vector3 shotDirection, Vector3 lastOrbCut, Transform[] spiralStraws, bool orbReleased)
        {
            bool countedBale = false;
            Vector3 orbLaunchPoint=harvestShot.position;
            float shotAge=0f, nextCut=0f;
            float verticalVelocity = 0f;
            float surfaceHeight = lastOrbCut.y;
            while(harvestShot && player && flyingHarvestShots.Contains(harvestShot)){
                bool collapsing=false;
                float step = bale ? Time.deltaTime : Mathf.Min(Time.deltaTime, 1f / 20f);
                if (step <= 0f) { yield return null; continue; }
                shotAge+=step;
                var from=harvestShot.position;
                var to=from+shotDirection*((bale?8f:5f)*step);
                to.y = surfaceHeight;
                surfaceHeight = ClearingSurface(to);
                float targetHeight = surfaceHeight + harvestShot.localScale.x * .42f;
                to.y = bale ? targetHeight : Mathf.SmoothDamp(from.y, targetHeight,
                    ref verticalVelocity, .16f, 6f, step);
                harvestShot.position=to;
                harvestShot.Rotate(bale?Vector3.right:Vector3.up,(bale?330:170)*Time.deltaTime,Space.Self);
                if(!bale){
                    for(int i=0;i<spiralStraws.Length;i++){
                        float phase=Mathf.Repeat(shotAge*1.7f+i*.137f,1);
                        float angle=i*2.4f+phase*3.4f;
                        float radius=Mathf.Lerp(2.6f,.32f,phase);
                        spiralStraws[i].localPosition=new Vector3(Mathf.Cos(angle)*radius,Mathf.Sin(phase*Mathf.PI)*.7f,Mathf.Sin(angle)*radius);
                        spiralStraws[i].localRotation=Quaternion.Euler(12,-angle*Mathf.Rad2Deg,0);
                    }
                }
                if(!bale){
                    orbReleased |= Mouse.current==null || Mouse.current.leftButton.wasReleasedThisFrame || !Mouse.current.leftButton.isPressed;
                    float travel=Vector3.Dot(to-orbLaunchPoint,shotDirection);
                    collapsing=travel>=MinimumOrbTravel && (orbReleased || shotAge>=2.8f);
                }
                if(Time.time>=nextCut || collapsing){
                    var center=to;
                    center.y=surfaceHeight;
                    int removed;
                    if(bale)removed=CutHarvestPath(center-shotDirection*.65f,center+shotDirection*.6f,1.9f*harvestShot.localScale.x,7000);
                    else{
                        removed=CarveGravityFurrow(lastOrbCut,center,false);
                        lastOrbCut=center;
                        if(collapsing)removed+=CarveGravityFurrow(center,center,true);
                    }
                    if (removed > 0)
                    {
                        RecoveryHayCountHud.RecordPlayerRemoval(this, removed);
                        RecordSlingWork(removed); CreditPlayerClearing(removed);
                        if (!bale || !countedBale)
                        {
                            DigOddity.TryShow(center, player.ViewCamera, tool: bale ? HayTool.BaleLauncher : HayTool.GravityHarvester);
                            countedBale = bale;
                        }
                        TrackDigChest(player.OwnerClientId, center);
                    }
                    if (removed > 0)
                    {
                        if (bale) ChestStrawBurst(center, 8, 2f);
                        else GravityStrawBurst(center, 16, 3f);
                    }
                    nextCut=Time.time+.16f;
                }
                if(collapsing || shotAge>1.55f && bale){
                    if(collapsing){
                        GravityStrawBurst(to, 64, 6f);
                        StartCoroutine(CollapseHarvestOrb(harvestShot));
                    } else Destroy(harvestShot.gameObject);
                    flyingHarvestShots.Remove(harvestShot);
                    yield break;
                }
                yield return null;
            }
            flyingHarvestShots.Remove(harvestShot);
            if(harvestShot)Destroy(harvestShot.gameObject);
        }

        System.Collections.IEnumerator CollapseHarvestOrb(Transform orb)
        {
            var size=orb.localScale;
            float started=Time.time;
            while(orb && Time.time-started<.24f){
                orb.localScale=size*(1f-Mathf.SmoothStep(0f,1f,(Time.time-started)/.24f));
                yield return null;
            }
            if(orb) Destroy(orb.gameObject);
        }

        bool TryHarvestContact(Ray aim, PhysicsPlayerController player,out Vector3 contact)
        {
            if(UsesPhysicsPile)return TryRaycastUnobstructedPhysicsHay(aim,32f,player.transform,true,true,out contact,out _);
            if(TryResolveAimedStrand(aim,32f,out var strand,out _,ignoredRoot:player.transform,ignoreLooseHay:true,extendedToolRange:true)){
                contact=strand.Root;return true;
            }
            contact=default;return false;
        }
    }
}
