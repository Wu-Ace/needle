using System.Linq;
using System.Collections.Generic;
using System.IO;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class RecoveryHarvestGift : MonoBehaviour
{
    internal RecoveryViewerGifts.Sender GiftSender;
    public const string GiftName = "HarvestFlamethrower";
    private const float FlameVisualScale = 3f;
    private const int BurnCapacity = 1920000;
    private const float BurnRadius = 3.4f;
    private const float BurnDepth = 9f;
    public const float Duration = 10f;
    readonly List<Object> assets = new List<Object>();
    RecoveryEngravingFlames fireStream;
    HaystackDirector director;
    float emissionCredit;
    PhysicsPlayerController host;
    NativeMolePlayer avatar;
    bool ownsBody;
    readonly List<Renderer> suit = new List<Renderer>();

    void SyncCostume()
    {
        if (!avatar) return;
        bool needsSuit = !avatar.CycloneStage;
        if (needsSuit == ownsBody) return;
        ownsBody = needsSuit;
        if (ownsBody) avatar.BeginGiftBody();
        else avatar.EndGiftBody();
        foreach (var part in suit) if (part) part.enabled = ownsBody;
    }
    readonly List<SkinnedMeshRenderer> hiddenBodies = new List<SkinnedMeshRenderer>();
    LineRenderer jet;
    readonly List<Light> lights = new List<Light>();
    Transform grip;
    Light visorBounce;
    static readonly Vector3 Shoulder = new Vector3(.12f,1.64f,0);
    RecoveryEngravingMark scorch;
    float nextStamp;
    float nextBurn = .35f;
    int removed;
    float started;

    private sealed class ModelPart
    {
        internal byte PartType;
        internal Color Color;
        internal Vector3[] Vertices;
        internal Mesh Mesh;
        internal Material Material;
    }

    private static ModelPart[] modelParts;

    private static ModelPart[] ReadModel(string path)
    {
        if (modelParts != null) return modelParts;
        var groups = new Dictionary<(byte partType, Color color), List<Vector3>>();
        using (var input = new BinaryReader(File.OpenRead(path)))
        {
            int partCount = input.ReadInt32();
            for (int part = 0; part < partCount; part++)
            {
                int count = input.ReadInt32();
                var color = new Color(input.ReadSingle(), input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
                byte partType = input.ReadByte();
                var key = (partType, color);
                if (!groups.TryGetValue(key, out var vertices))
                    groups.Add(key, vertices = new List<Vector3>());
                for (int i = 0; i < count; i++)
                    vertices.Add(new Vector3(input.ReadSingle(), input.ReadSingle(), input.ReadSingle()));
            }
        }
        modelParts = groups.Select(group => new ModelPart
        {
            PartType = group.Key.partType,
            Color = group.Key.color,
            Vertices = group.Value.ToArray()
        }).ToArray();
        return modelParts;
    }

    private static void PrepareModelPart(ModelPart part)
    {
        if (part.PartType == 1 || (part.Mesh && part.Material)) return;

        if (!part.Mesh)
        {
            part.Mesh = new Mesh
            {
                name = "Harvest model mesh",
                vertices = part.Vertices,
                triangles = Enumerable.Range(0, part.Vertices.Length).ToArray()
            };
            part.Mesh.RecalculateNormals();
        }

        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var color = part.Color;
        part.Material = new Material(shader)
        {
            name = "Harvest model material",
            color = RecoveryWinterPalette.Saturate(new Color(color.r * .80f, color.g * .80f, color.b * .80f, color.a), 1.35f)
        };
        if (part.Material.HasProperty("_Smoothness")) part.Material.SetFloat("_Smoothness", .08f);
    }

    internal static bool PrewarmStep()
    {
        if (modelParts == null)
        {
            string path = Path.Combine(Application.streamingAssetsPath, "harvest-preview.mesh");
            if (!File.Exists(path)) return true;
            ReadModel(path);
            return false;
        }

        foreach (var part in modelParts)
        {
            if (part.PartType == 1 || (part.Mesh && part.Material)) continue;
            PrepareModelPart(part);
            return false;
        }

        return true;
    }

    public static GameObject Play(PhysicsPlayerController player, HaystackDirector pile)
    {
        var path = Path.Combine(Application.streamingAssetsPath, "harvest-preview.mesh");
        if (!player || !pile || pile.IsPileResetting || pile.IsVictory || !File.Exists(path)) return null;
        var center = pile.DomeCenterWorld;
        var outward = Vector3.ProjectOnPlane(player.transform.position - center, Vector3.up).normalized;
        if (outward.sqrMagnitude < .1f) outward = Vector3.back;
        outward = Quaternion.Euler(0, 26, 0) * outward;
        float radius = pile.DomeRadius;
        var feet = center + outward * (radius + 4.5f);
        if (pile.UsesPhysicsPile && pile.PhysicsHay != null)
        {
            var field = pile.PhysicsHay;
            // Find clear ground across both feet and the forward edge of the model.
            var side = Vector3.Cross(Vector3.up, outward) * .5f;
            for (int step = 0; step < field.Width; step++)
            {
                var front = feet - outward * 1.9f;
                if (field.HayDepth(feet) < .05f && field.HayDepth(front) < .05f &&
                    field.HayDepth(front + side) < .05f && field.HayDepth(front - side) < .05f) break;
                feet += outward * .25f;
            }
            feet.y = field.GroundHeight(feet);
        }
        foreach (var hit in Physics.RaycastAll(feet + Vector3.up * 40, Vector3.down, 80))
            if (hit.collider is TerrainCollider) { feet.y = hit.point.y; break; }

        var actor = new GameObject("Harvest suited character");
        SceneManager.MoveGameObjectToScene(actor, pile.gameObject.scene);
        var effect = actor.AddComponent<RecoveryHarvestGift>();
        effect.host = player;
        actor.transform.SetParent(player.transform, false);
        actor.transform.localPosition = Vector3.zero;
        actor.transform.localRotation = Quaternion.Euler(0,90f,0);
        effect.avatar = player.GetComponentInChildren<NativeMolePlayer>(true);
        effect.SyncCostume();
        foreach (var skin in player.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (!skin.GetComponent<NativeMolePlayer>() && skin.sharedMesh && skin.sharedMesh.name.StartsWith("Original replacement streamer") && !skin.forceRenderingOff)
            {
                skin.forceRenderingOff = true;
                effect.hiddenBodies.Add(skin);
            }
        effect.grip = new GameObject("Shoulder recoil").transform;
        effect.grip.SetParent(actor.transform, false);
        var groups = ReadModel(path);

        foreach (var group in groups)
        {
            byte partType = group.PartType;
            if (partType == 1) continue;
            PrepareModelPart(group);

            var obj = new GameObject("Harvest model part");
            obj.transform.SetParent(partType == 2 ? effect.grip : actor.transform, false);
            obj.AddComponent<MeshFilter>().sharedMesh = group.Mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            if (partType != 2)
            {
                effect.suit.Add(renderer);
                renderer.enabled = !effect.avatar || effect.ownsBody;
            }
            renderer.sharedMaterial = group.Material;
        }
        effect.director = pile;
        effect.fireStream = actor.AddComponent<RecoveryEngravingFlames>();
        effect.fireStream.Initialize();
        var ribbon = new GameObject("Continuous jet core");
        ribbon.transform.SetParent(effect.grip, false);
        effect.jet = ribbon.AddComponent<LineRenderer>();
        effect.jet.useWorldSpace = false;
        effect.jet.positionCount = 18;
        effect.jet.widthCurve = AnimationCurve.Linear(0,.12f,1,.55f);
        effect.jet.startColor = new Color(1,.80f,.045f);
        effect.jet.endColor = new Color(1,.25f,.025f);
        var coreMaterial = new Material(Shader.Find("Sprites/Default"));
        effect.assets.Add(coreMaterial);
        effect.jet.sharedMaterial = coreMaterial;

        foreach (float distance in new[] { 2.2f, 3.05f })
        {
            var source = new GameObject("Red light from flame");
            source.transform.SetParent(effect.transform, false);
            source.transform.localPosition = new Vector3(-distance, 1.22f, -.32f);
            var light = source.AddComponent<Light>();
            effect.lights.Add(light);
            light.type = LightType.Point;
            light.color = new Color(1f, .052f, .018f);
            light.range = 2.8f;
            light.intensity = 0f;
            light.renderMode = LightRenderMode.ForcePixel;
        }

        var bounce = new GameObject("Warm flame reflection");
        bounce.transform.SetParent(effect.grip, false);
        bounce.transform.localPosition = new Vector3(-.92f,1.73f,-.16f);
        effect.visorBounce = bounce.AddComponent<Light>();
        effect.visorBounce.color = new Color(1,.38f,.09f);
        effect.visorBounce.intensity = 0f;
        effect.visorBounce.range = 1.65f;
        effect.visorBounce.renderMode = LightRenderMode.ForcePixel;
        float surface = pile.GiftHaySurfaceY(player.transform.position);
        if (pile.IsServer && surface > player.transform.position.y - .5f)
            player.ServerCommandImpulse(Vector3.up * Mathf.Clamp(Mathf.Sqrt(2f * 9.81f * (surface - player.transform.position.y + 3f)), 7f, 17f));
        if(player.IsOwner) effect.DimDaylight();
        effect.started = Time.time;
        Debug.Log($"[HarvestGift] Started with {groups.Length} renderers");
        return actor;
    }

    internal static GameObject SpawnEffect(string name, Vector3 position, Quaternion rotation, float scale, float lifetime)
    {
        var prefab = Resources.Load<GameObject>("QuickEffects/vfx_" + name + "_01");
        if (!prefab) return null;
        var instance = Instantiate(prefab, position, rotation);
        instance.transform.localScale *= scale;
        Destroy(instance, lifetime);
        return instance;
    }

    float nextLift;
    void Update()
    {
        SyncCostume();
        float age = Time.time - started;
        if (age >= Duration)
        {
            Debug.Log($"[HarvestGift] Finished removed={removed}, scorchRadius={(scorch ? scorch.Radius : 0)}");
            Destroy(gameObject);
            return;
        }

        if (!host || !director) { Destroy(gameObject); return; }

        float strength = Mathf.Clamp01(age * 4f) * Mathf.Clamp01((Duration-age) * 2f);
        float lightStrength = LightEnvelope(age);
        float pulse = .54f + .09f * (Mathf.PerlinNoise(age * 1.15f, 2f) - .5f);
        if (dimmed) UpdateDaylight();
        float cycle = Mathf.Repeat(age * 2.25f, 1f);
        float kick = cycle < .18f ? Mathf.SmoothStep(0,1,cycle/.18f)
            : 1f - Mathf.SmoothStep(0,1,(cycle-.18f)/.68f);
        var rotation = Quaternion.AngleAxis((1.5f - 7.5f * kick) * strength, Vector3.forward);
        Vector3 aim=host.ViewCamera ? host.ViewCamera.transform.forward : -transform.right;
        if (RecoveryHayVacuum.LiftOverHay(host,director,ref nextLift) && aim.y > -.25f)
            aim=(Vector3.ProjectOnPlane(aim,Vector3.up)*.8f+Vector3.down).normalized;
        rotation=Quaternion.FromToRotation(Vector3.left,transform.InverseTransformDirection(aim))*rotation;
        rotation *= Quaternion.Euler(0, Mathf.Sin(age*46f)*2.2f*strength, Mathf.Sin(age*57f)*2.8f*strength);
        grip.localRotation = rotation;
        grip.localPosition = Shoulder - rotation * Shoulder + Vector3.right * ((.09f * kick + .045f * Mathf.Sin(age*46f)) * strength);
        visorBounce.intensity = (9f + 16f * pulse) * lightStrength;
        jet.widthMultiplier = strength * FlameVisualScale;
        const float reach=26f;
        Vector3 muzzle=grip.TransformPoint(new Vector3(-1.52f,1.34f,-.30f));
        Vector3 direction=-grip.right;
        var heap=director.PhysicsHay;
        // Cast from behind the nozzle so a muzzle crossing the surface still finds its entry point.
        float back=1.75f;
        while(heap!=null && heap.InHay(muzzle-direction*back) && back<18f)back+=1f;
        var ray=new Ray(muzzle-direction*back,direction);
        Vector3 hit=default;
        bool contact;
        if(heap!=null)contact=heap.Raycast(ray,reach+back,out hit);
        else {contact=director.TryGetNearestDomeRayHit(ray,reach+back,out var surface);hit=surface.point;}
        Vector3 normal=-direction;
        if(contact && heap!=null){
            const float span=.24f;
            float dx=heap.SurfaceHeight(hit+Vector3.right*span)-heap.SurfaceHeight(hit-Vector3.right*span);
            float dz=heap.SurfaceHeight(hit+Vector3.forward*span)-heap.SurfaceHeight(hit-Vector3.forward*span);
            normal=new Vector3(-dx,2*span,-dz).normalized;
            if(Vector3.Dot(normal,direction)>0)normal=-direction;
        }
        Vector3 tip=contact ? hit+normal*.23f-direction*.15f : muzzle+direction*reach;
        if(contact && Vector3.Dot(tip-muzzle,direction)<.3f)muzzle=tip-direction*.3f;
        float length=Vector3.Distance(muzzle,tip);
        for(int i=0;i<jet.positionCount;i++){
            float t=i/(float)(jet.positionCount-1);
            var p=Vector3.Lerp(muzzle,tip,t)+grip.forward*(.075f*Mathf.Sin(t*19-age*38)*Mathf.Sin(t*Mathf.PI)*Mathf.Clamp01(length));
            jet.SetPosition(i,grip.InverseTransformPoint(p));
        }
        if(contact && !director.IsPileResetting && !director.IsVictory){
            if(age>=nextBurn && director.IsServer){
                nextBurn=age+.28f;
                int allowance=Mathf.CeilToInt(BurnCapacity*Mathf.Clamp01(age/8f))-removed;
                if(allowance>0){
                    int taken=director.BurnHarvestPatch(ray,allowance,out var clearedAt,BurnRadius,BurnDepth,reach+back);
                    removed+=taken;if(GiftSender!=null)GiftSender.Removed+=taken;
                    if(taken>0) DigOddity.OnFlameClear(clearedAt,host.ViewCamera);
                }
            }
            if(age>=nextStamp){
                nextStamp=age+.065f;
                bool covered=false;
                foreach(var mark in RecoveryEngravingMark.Active){
                    if(mark && mark.Scorched && mark.transform.parent==director.transform &&
                        (mark.Center-hit).sqrMagnitude<1f){covered=true;break;}
                }
                if(!covered){
                    var patch=new GameObject("Flame contact scorch");
                    patch.transform.SetParent(director.transform,false);
                    scorch=patch.AddComponent<RecoveryEngravingMark>();
                    scorch.Center=hit;scorch.Radius=BurnRadius*1.1f;scorch.Scorched=true;
                    Destroy(patch,90f);
                }
            }
        }
        emissionCredit+=Mathf.Min(Time.deltaTime,.08f)*145f*strength;
        while(emissionCredit>=1){
            emissionCredit--;
            float speed=Random.Range(12f,18f);
            float along=Random.value;
            Vector3 pos=Vector3.Lerp(muzzle,tip,along);
            float size=Mathf.Min(.28f+.32f*along,length*.34f)*FlameVisualScale;
            float life=Mathf.Min(.42f,(1-along)*length/speed);
            if(life>.014f)
                fireStream.EmitHarvest(pos,direction*speed,Vector3.one*size,life);
            if(contact){
                                Vector2 offset=Random.insideUnitCircle * Mathf.Min(3.6f,.35f+age*1.8f);
                Vector3 rim=hit+new Vector3(offset.x,0,offset.y);
                if(heap!=null) rim.y=heap.SurfaceHeight(rim);
                if(Random.value<.26f) fireStream.EmitHarvest(rim+Vector3.up*.18f,Vector3.up*Random.Range(.6f,1.5f),new Vector3(.24f,.68f,.24f),.58f);
                if(Random.value<.5f) fireStream.EmitDebris(rim);
                float flare=Random.Range(.32f,.68f)*FlameVisualScale;
                Vector3 side=Vector3.Cross(normal,direction).normalized;
                fireStream.EmitHarvest(hit+normal*(.35f+flare*.6f)-direction*.13f,
                    normal*Random.Range(1.1f,2.7f)+Vector3.up*1.9f+side*Random.Range(-1.8f,1.8f),
                    new Vector3(flare,flare*1.7f,flare),Random.Range(.24f,.46f));
            }
        }
        // The flame can whip each frame. Its reflected light follows a broader, slower footprint.
        float follow = 1f - Mathf.Exp(-Time.deltaTime / .24f);
        if (!lightPlaced) { LightStart = muzzle; LightEnd = tip; lightNormal = normal; lightPlaced = true; }
        LightStart = Vector3.Lerp(LightStart, muzzle, follow);
        LightEnd = Vector3.Lerp(LightEnd, tip, follow);
        lightNormal = Vector3.Lerp(lightNormal, normal, follow);
        lights[0].transform.position = LightStart + aim * .55f + Vector3.up * .35f;
        lights[1].transform.position = LightEnd + lightNormal * 1.35f;

        Firelight = lightStrength * pulse;
        if (!Burning.Contains(this)) Burning.Add(this);
        contactBlend = Mathf.MoveTowards(contactBlend, contact ? 1f : 0f, Time.deltaTime * 4f);
        RimLight = contactBlend * lightStrength * (.2f + .8f*pulse);
        if (contact) {
            if (!hasEntrance) { Entrance = hit; hasEntrance = true; }
            Contact = hit;
        }
        UpdateGlow(LightEnd + lightNormal*.45f, contactBlend * lightStrength, pulse);
        foreach (var light in lights) {
            light.color = Color.Lerp(new Color(1,.32f,.075f), new Color(1,.76f,.31f), pulse);
            light.range = 10.5f;
            light.intensity = (28f + 33f * pulse) * lightStrength;
        }
    }

    internal static readonly List<RecoveryHarvestGift> Burning = new List<RecoveryHarvestGift>();
    internal Vector3 Entrance, Contact, LightStart, LightEnd;
    internal float RimLight, Firelight;
    internal HaystackDirector Pile => director;
    bool hasEntrance;
    SpriteRenderer contactGlow;
    void UpdateGlow(Vector3 point, float strength, float pulse)
    {
        if (!contactGlow) {
            const int size = 64;
            var texture = new Texture2D(size,size,TextureFormat.RGBA32,false);
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size*size];
            for (int y=0;y<size;y++) for (int x=0;x<size;x++) {
                float r = new Vector2((x+.5f)/size-.5f,(y+.5f)/size-.5f).magnitude*2f;
                float fade = Mathf.Pow(Mathf.Clamp01(1f-r*r),3f);
                pixels[y*size+x] = new Color(1,1,1,fade);
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            var sprite = Sprite.Create(texture,new Rect(0,0,size,size),Vector2.one*.5f,size);
            assets.Add(texture);
            assets.Add(sprite);
            var glow = new GameObject("Firelight at hay contact");
            glow.transform.SetParent(transform,false);
            contactGlow=glow.AddComponent<SpriteRenderer>();
            contactGlow.sprite=sprite;
        }
        var cam = Camera.main;
        if (!cam) return;
        contactGlow.transform.position=point;
        contactGlow.transform.rotation=cam.transform.rotation;
        contactGlow.transform.localScale=Vector3.one*(3.6f+2.6f*pulse);
        contactGlow.color=new Color(1,.49f+.23f*pulse,.09f,(.24f+.35f*pulse)*strength);
    }

    static readonly Dictionary<Light,float> daylight = new Dictionary<Light,float>();
    static readonly List<RecoveryHarvestGift> localBurns = new List<RecoveryHarvestGift>();
    float contactBlend;
    Vector3 lightNormal;
    bool lightPlaced;
    static float LightEnvelope(float age) => Mathf.SmoothStep(0f, 1f, age / .85f)
        * Mathf.SmoothStep(0f, 1f, (Duration - age) / 1.15f);
    static void UpdateDaylight()
    {
        float blend = 0f;
        foreach (var burn in localBurns)
            blend = Mathf.Max(blend, LightEnvelope(Time.time - burn.started));
        foreach (var entry in daylight)
            if (entry.Key) entry.Key.intensity = entry.Value * Mathf.Lerp(1f, .32f, blend);
    }
    bool dimmed;
    void DimDaylight()
    {
        dimmed = true;
        localBurns.Add(this);
        if (localBurns.Count != 1) return;
        foreach (var source in FindObjectsByType<Light>(FindObjectsSortMode.None)) {
            if (source.type != LightType.Directional || !source.isActiveAndEnabled) continue;
            daylight[source] = source.intensity;
        }
    }
    Texture2D vignette;
    void OnGUI(){
        using var sahurUi = SahurImpactFeedback.OffsetGui();
        if(Event.current.type!=EventType.Repaint || !host || !host.IsOwner) return;
        if(!vignette){
            const int n=96; vignette=new Texture2D(n,n,TextureFormat.RGBA32,false);
            var pixels=new Color32[n*n];
            for(int y=0;y<n;y++) for(int x=0;x<n;x++){
                float r=new Vector2((x+.5f)/n-.5f,(y+.5f)/n-.5f).magnitude;
                pixels[y*n+x]=new Color32(0,0,0,(byte)(32+183*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.21f,.66f,r))));
            }
            vignette.SetPixels32(pixels);vignette.wrapMode=TextureWrapMode.Clamp;vignette.Apply();
        }
        var previousColor=GUI.color;
        float elapsed=Time.time-started;
        GUI.color=new Color(1,1,1,LightEnvelope(elapsed));
        GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),vignette);
        GUI.color=previousColor;
    }
    void OnDestroy()
    {
        if(dimmed && localBurns.Remove(this) && localBurns.Count == 0) {
            foreach(var entry in daylight) if(entry.Key) entry.Key.intensity=entry.Value;
            daylight.Clear();
        }
        Burning.Remove(this);
        if(vignette) Destroy(vignette);
        if (ownsBody && avatar) avatar.EndGiftBody();
        foreach (var skin in hiddenBodies) if (skin) skin.forceRenderingOff = false;
        foreach (var asset in assets) Destroy(asset);
    }
}















