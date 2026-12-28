using System.Collections.Generic;
using System.IO;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed class RecoveryHayBlower : MonoBehaviour
{
    internal RecoveryViewerGifts.Sender GiftSender;
    internal const string GiftName = "HayBlower";
    internal const float SprayDuration = 5f;
    static readonly List<RecoveryHayBlower> active = new();
    bool IsRunning => isActiveAndEnabled && hitsRemaining > 0 && Time.time < expiresAt;

    internal static Transform CameraTarget
    {
        get
        {
            for (int i = active.Count - 1; i >= 0; i--)
                if (active[i] && active[i].IsRunning) return active[i].transform;
            return null;
        }
    }
    static Mesh[] meshes;
    static Material[] materials;
    HaystackDirector pile;
    ParticleSystem spray;
    Material sprayMaterial;
    Vector3 landing;
    float nextBlast;
    float nextDeposit;
    float expiresAt;
    PhysicsPlayerController host;
    bool launchedHost;
    bool insideJet;
    float pushUntil;
    float sprayStartedAt;
    Transform hopperHay;
    static Mesh hopperMesh;

    float lastHit = -1f;
    int hitsRemaining = 1;
    readonly Renderer[] lights = new Renderer[3];

    internal static bool TrySpawn(PhysicsPlayerController player, HaystackDirector director, out Transform anchor)
    {
        anchor = null;
        if (!player || !player.IsOwner || !director || !director.IsServer || director.IsPileResetting || director.IsVictory)
            return false;

        var center = director.DomeCenterWorld;
        var forward = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
        if (!EnsureModel()) return false;
        var machine = new GameObject("Hay Blower").AddComponent<RecoveryHayBlower>();
        SceneManager.MoveGameObjectToScene(machine.gameObject, director.gameObject.scene);
        machine.pile = director;
        machine.launchedHost = active.Exists(other => other && other.IsRunning && other.host == player);
        machine.Build();
        machine.PlaceHovering(player.transform.position, forward);
        machine.nextClearanceCheck = Time.time + .25f;
        machine.landing = center + Vector3.ClampMagnitude(player.transform.position + machine.transform.forward * 5f - center, director.DomeRadius * .90f);
        TryGround(ref machine.landing);
        machine.host = player;
        RecoveryGiftSpawnSmoke.Play(machine.transform, 1f);
        machine.nextBlast = Time.time + RecoveryGiftSpawnSmoke.LeadTime;
        machine.sprayStartedAt = machine.nextBlast;
        machine.expiresAt = machine.sprayStartedAt + SprayDuration;
        active.Add(machine);
        anchor = machine.transform;
        return true;
    }

    static bool EnsureModel()
    {
        if (meshes != null && meshes.Length > 0 && materials != null && materials.Length == meshes.Length &&
            System.Array.TrueForAll(meshes, mesh => mesh != null) &&
            System.Array.TrueForAll(materials, material => material != null)) return true;
        var path = Path.Combine(Application.streamingAssetsPath, "hay-blower.mesh");
        if (!File.Exists(path)) return false;
        (meshes, materials) = ReadModel(path);
        foreach (var material in materials)
        {
            material.SetFloat("_Smoothness", .1f);
            material.SetFloat("_Cull", 0f);
            if (material.color.r > .99f && Mathf.Abs(material.color.g - .34f) < .01f)
                material.color = new Color(.10f,.07f,.04f);
        }
        return true;
    }

    static int prewarmStep;
    // One step per frame from the director's asset prewarm pass, so the first real
    // blower gift does not pay model, texture and particle construction in one frame.
    internal static bool PrewarmStep()
    {
        switch (prewarmStep++)
        {
            case 0: EnsureModel(); return false;
            case 1: gustFrames ??= LoadWindFrames("wind-gust", 8, 6); return false;
            case 2: ringFrames ??= LoadWindFrames("wind-blast-top-down", 6, 5); return false;
            default:
                if (EnsureModel())
                {
                    var warm = new GameObject("Hay Blower prewarm").AddComponent<RecoveryHayBlower>();
                    warm.Build();
                    Destroy(warm.gameObject);
                }
                return true;
        }
    }

    static (Mesh[], Material[]) ReadModel(string path)
    {
        using var input = new BinaryReader(File.OpenRead(path));
        int count = input.ReadInt32();
        if (count < 1 || count > 16) throw new InvalidDataException("Invalid blower mesh batches.");
        var geometry = new Mesh[count];
        var finishes = new Material[count];
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        for (int i = 0; i < count; i++)
        {
            var color = new Color(input.ReadSingle(), input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
            int size = input.ReadInt32();
            if (size < 3 || size > 16000 || size % 3 != 0)
                throw new InvalidDataException($"Invalid blower mesh batch {i}: {size}.");
            var vertices = new Vector3[size];
            var indices = new int[size];
            for (int j = 0; j < size; j++)
            {
                vertices[j] = new Vector3(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
                indices[j] = j;
            }
            geometry[i] = new Mesh { vertices = vertices, triangles = indices };
            geometry[i].RecalculateNormals();
            finishes[i] = new Material(shader);
            finishes[i].SetColor("_BaseColor", RecoveryWinterPalette.Saturate(color,1.35f));
        }
        return (geometry, finishes);
    }

    Bounds hoverBounds;
    float nextClearanceCheck;

    float HoverHeight(Vector3 position,Quaternion rotation)
    {
        Vector3 center=position+rotation*hoverBounds.center;
        Vector3 right=rotation*Vector3.right, forward=rotation*Vector3.forward;
        float halfX=Mathf.Abs(right.x)*hoverBounds.extents.x+Mathf.Abs(forward.x)*hoverBounds.extents.z+.12f;
        float halfZ=Mathf.Abs(right.z)*hoverBounds.extents.x+Mathf.Abs(forward.z)*hoverBounds.extents.z+.12f;
        float floor = HoverFloor(pile, center, halfX, halfZ);
        if (TryBlindboxBounds(out var obstacle) &&
            center.x + halfX >= obstacle.min.x && center.x - halfX <= obstacle.max.x &&
            center.z + halfZ >= obstacle.min.z && center.z - halfZ <= obstacle.max.z)
            floor = Mathf.Max(floor, obstacle.max.y + .25f);
        return floor - hoverBounds.min.y;
    }

    bool TryBlindboxBounds(out Bounds bounds)
    {
        bounds = default;
        return pile && pile.TryGetComponent<RecoveryBlindbox>(out var blindbox)
            && blindbox.TryChestExclusion(out bounds);
    }

    static bool ClipAtBlindbox(Bounds obstacle, Vector3 origin, ref Vector3 endpoint)
    {
        Vector3 delta = endpoint - origin;
        float length = delta.magnitude;
        if (length < .01f) return false;
        Vector3 direction = delta / length;
        if (obstacle.Contains(origin))
        {
            endpoint = origin;
            return true;
        }
        if (!obstacle.IntersectRay(new Ray(origin, direction), out float hit) || hit >= length)
            return false;

        endpoint = origin + direction * Mathf.Max(0f, hit - .12f);
        return true;
    }

    static bool BlowerArcHitsBlindbox(Bounds obstacle, Vector3 origin, Vector3 velocity, float lifetime)
    {
        Vector3 previous = origin;
        for (int step = 1; step <= 8; step++)
        {
            float time = lifetime * step / 8f;
            Vector3 next = origin + velocity * time + Physics.gravity * (1.2f * time * time);
            if (ClipAtBlindbox(obstacle, previous, ref next)) return true;
            previous = next;
        }
        return false;
    }

    internal static float HoverFloor(HaystackDirector pile, Vector3 center, float halfX, float halfZ)
    {
        float top=float.NegativeInfinity;
        for(float x=-halfX;x<=halfX+.2f;x+=.2f)
            for(float z=-halfZ;z<=halfZ+.2f;z+=.2f){
                Vector3 sample=center+new Vector3(x,0,z);
                top=Mathf.Max(top,pile.GiftHaySurfaceY(sample));
            }
        if(TerrainSandService.TryGetTerrainHeight(center,out float ground))top=Mathf.Max(top,ground);
        return top+.85f;
    }

    void PlaceHovering(Vector3 feet, Vector3 facing)
    {
        // Try the original four directions first, then fill the gaps and expand outward.
        for (float radius = 3.8f; ; radius += 3f)
        {
            float lowest = float.PositiveInfinity;
            for (int i = 0; i < 8; i++)
            {
                float angle = (i % 4) * 90f + (i / 4) * 45f;
                Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * facing;
                Quaternion rotation = Quaternion.LookRotation(direction);
                Vector3 spot = feet - direction * radius;
                if (active.Exists(other => other && other.IsRunning && other.pile == pile &&
                    Vector3.ProjectOnPlane(spot - other.transform.position, Vector3.up).sqrMagnitude < 2.7f * 2.7f))
                    continue;

                spot.y = Mathf.Max(feet.y + .85f, HoverHeight(spot, rotation));
                if (spot.y < lowest)
                {
                    lowest = spot.y;
                    transform.SetPositionAndRotation(spot, rotation);
                }
                if (lowest <= feet.y + .86f) return;
            }
            if (lowest < float.PositiveInfinity) return;
        }
    }

    static bool TryGround(ref Vector3 position)
    {
        foreach (var hit in Physics.RaycastAll(position + Vector3.up * 40f, Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (!(hit.collider is TerrainCollider) || hit.normal.y < .8f) continue;
            position.y = hit.point.y;
            return true;
        }
        return false;
    }

    internal Transform BadgeAnchor { get; private set; }
    Transform housing;
    SpriteRenderer gust;
    SpriteRenderer impactWave;
    float impactStarted;
    const float ExpandedHold = .85f;
    const int ExpandedFrame = 12;
    static Sprite[] gustFrames, ringFrames;

    static Sprite[] LoadWindFrames(string name, int columns, int rows)
    {
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        texture.LoadImage(File.ReadAllBytes(Path.Combine(Application.streamingAssetsPath, "BlowerWind", name + ".png")), true);
        texture.wrapMode = TextureWrapMode.Clamp;
        int width = texture.width / columns, height = texture.height / rows;
        var frames = new Sprite[columns * rows];
        for (int i = 0; i < frames.Length; i++)
        {
            var rect = new Rect(i % columns * width, (rows - 1 - i / columns) * height, width, height);
            frames[i] = Sprite.Create(texture, rect, Vector2.one * .5f, width, 0, SpriteMeshType.FullRect);
        }
        return frames;
    }

    SpriteRenderer WindLayer(string name)
    {
        var layer = new GameObject(name).AddComponent<SpriteRenderer>();
        layer.sharedMaterial = GiftCastArt.Ink;
        layer.transform.SetParent(transform, false);
        return layer;
    }

    float ImpactHeight(Vector3 point)
    {
        float y = pile.GiftHaySurfaceY(point);
        if (!float.IsNegativeInfinity(y)) return y;
        var center = pile.DomeCenterWorld;
        var horizontal = Vector3.ProjectOnPlane(point - center, Vector3.up);
        float relativeRadius = horizontal.magnitude / Mathf.Max(.01f, pile.DomeRadius);
        return center.y + pile.DomeHeight * Mathf.Sqrt(Mathf.Clamp01(1f - relativeRadius * relativeRadius));
    }

    const int FeedStrands = 78;
    readonly Vector3[] feedVertices = new Vector3[FeedStrands * 4];
    readonly Vector3[] feedSeeds = new Vector3[FeedStrands];
    readonly Vector2[] feedAngles = new Vector2[FeedStrands];
    Mesh feedMesh;
    float nextFeedFrame;

    void BuildFeedingStraw()
    {
        var layer = new GameObject("Straw hopping into blower intake");
        layer.transform.SetParent(housing, false);
        var random = new System.Random(159);
        var triangles = new int[FeedStrands * 6];
        var normals = new Vector3[feedVertices.Length];
        for (int i = 0; i < FeedStrands; i++)
        {
            feedSeeds[i] = new Vector3((float)random.NextDouble() * 2f - 1f,
                (float)random.NextDouble(), (float)random.NextDouble());
            feedAngles[i] = new Vector2((float)random.NextDouble() * 2f * Mathf.PI,
                ((float)random.NextDouble() - .5f) * 8f);
            int v = i * 4, t = i * 6;
            triangles[t] = v; triangles[t+1] = v+1; triangles[t+2] = v+2;
            triangles[t+3] = v; triangles[t+4] = v+2; triangles[t+5] = v+3;
            for (int j = 0; j < 4; j++) normals[v+j] = Vector3.up;
        }
        feedMesh = new Mesh { name = "Moving hopper straw" };
        feedMesh.MarkDynamic();
        feedMesh.vertices = feedVertices;
        feedMesh.triangles = triangles;
        feedMesh.normals = normals;
        feedMesh.bounds = new Bounds(new Vector3(0,1.85f,-.4f), new Vector3(2,2,2.8f));
        layer.AddComponent<MeshFilter>().sharedMesh = feedMesh;
        layer.AddComponent<MeshRenderer>().sharedMaterial = sprayMaterial;
    }

    void AnimateFeedingStraw(float age)
    {
        for (int i = 0; i < FeedStrands; i++)
        {
            Vector3 seed = feedSeeds[i];
            float t = Mathf.Repeat(age * (.95f + seed.z * .5f) + seed.y, 1f);
            float x = seed.x * .53f * (1f - .82f * t);
            float z = Mathf.Lerp(-.62f + seed.z * .25f, .68f, t);
            float radial = x*x / (.59f*.59f) + z*z / (.82f*.82f);
            float surface = .62f * Mathf.Pow(Mathf.Clamp01(1f-radial), .85f);
            Vector3 point = hopperHay.localPosition + Vector3.Scale(new Vector3(x,surface,z), hopperHay.localScale);
            float hop = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 2f));
            point.y += hop * (.24f + .33f * seed.z) - Mathf.SmoothStep(0f,.48f,Mathf.InverseLerp(.76f,1f,t));
            float yaw = feedAngles[i].x + age * feedAngles[i].y;
            point.x += .10f * hop * Mathf.Cos(yaw);
            var stem = new Vector3(Mathf.Cos(yaw), .8f * Mathf.Sin(yaw + t * 6f), Mathf.Sin(yaw)).normalized;
            stem *= .13f + seed.y * .07f;
            var edge = Vector3.Cross(stem.normalized, new Vector3(0f, .82f, -.57f)).normalized * (.017f + .008f * seed.z);
            int v = i*4;
            feedVertices[v] = point-stem-edge;
            feedVertices[v+1] = point-stem+edge;
            feedVertices[v+2] = point+stem+edge;
            feedVertices[v+3] = point+stem-edge;
        }
        feedMesh.vertices = feedVertices;
    }

    void AnimateWind(float age)
    {
        if (Time.time >= nextFeedFrame)
        {
            AnimateFeedingStraw(age);
            nextFeedFrame = Time.time + 1f / 24f;
        }
        housing.localPosition = new Vector3(.037f * Mathf.Sin(age * 86f), .025f * Mathf.Sin(age * 109f), 0);
        housing.localRotation = Quaternion.Euler(1.3f * Mathf.Sin(age * 73f), 0, 1.8f * Mathf.Sin(age * 91f));
        var origin = spray.transform.position;
        var end = landing;
        end.y = ImpactHeight(end) + .25f;
        if (TryBlindboxBounds(out var obstacle))
        {
            obstacle.Expand(.3f);
            ClipAtBlindbox(obstacle, origin, ref end);
        }
        var along = end - origin;
        gust.enabled = along.sqrMagnitude > .01f;
        if (!gust.enabled) return;
        var towardEye = host && host.ViewCamera ? host.ViewCamera.transform.position - origin : Vector3.up;
        var normal = Vector3.ProjectOnPlane(towardEye, along);
        if (normal.sqrMagnitude < .001f) normal = Vector3.ProjectOnPlane(Vector3.up, along);
        gust.transform.SetPositionAndRotation(origin + along * .5f + Vector3.up * .42f,
            Quaternion.LookRotation(normal, Vector3.Cross(normal, along)));
        gust.transform.localScale = new Vector3(along.magnitude, Mathf.Min(along.magnitude, 5f), 1f);
        gust.sprite = ToolGustFrame(age);
        if (impactWave.enabled)
        {
            float cycle = Mathf.Repeat(Time.time - impactStarted, ringFrames.Length / 30f + ExpandedHold);
            float expansion = ExpandedFrame / 30f;
            float animationTime = cycle - Mathf.Clamp(cycle - expansion, 0f, ExpandedHold);
            impactWave.sprite = ringFrames[Mathf.Min((int)(animationTime * 30f + .001f), ringFrames.Length - 1)];
        }
    }

    internal static Sprite ToolGustFrame(float age)
    {
        gustFrames ??= LoadWindFrames("wind-gust", 8, 6);
        return gustFrames[(int)(age * 30f) % gustFrames.Length];
    }

    internal static Sprite ToolImpactFrame(float age)
    {
        ringFrames ??= LoadWindFrames("wind-blast-top-down", 6, 5);
        return ringFrames[(int)(age * 30f) % ringFrames.Length];
    }

    void Build()
    {
        housing = new GameObject("Vibrating blower housing").transform;
        housing.SetParent(transform, false);
        gustFrames ??= LoadWindFrames("wind-gust", 8, 6);
        ringFrames ??= LoadWindFrames("wind-blast-top-down", 6, 5);
        gust = WindLayer("Nozzle airflow");
        impactWave = WindLayer("Hay impact wave");
        impactWave.enabled = false;
        for (int i = 0; i < meshes.Length; i++)
        {
            if (meshes[i].bounds.min.y > 1.4f) continue;
            var part = new GameObject("Blower finish");
            part.transform.SetParent(housing, false);
            part.AddComponent<MeshFilter>().sharedMesh = meshes[i];
            part.AddComponent<MeshRenderer>().sharedMaterial = materials[i];
        }


        var bounds = new Bounds();
        foreach (var part in housing.GetComponentsInChildren<MeshFilter>())
            bounds.Encapsulate(part.sharedMesh.bounds);
        bounds.Encapsulate(new Vector3(0,1.25f,1.88f));
        hoverBounds=bounds;
        BadgeAnchor = new GameObject("Blower sender nameplate").transform;
        BadgeAnchor.SetParent(transform, false);
        BadgeAnchor.localPosition = new Vector3(bounds.center.x, bounds.max.y + .12f, bounds.center.z);

        var collider = gameObject.AddComponent<BoxCollider>();
        collider.center = new Vector3(0, 1f, -.3f);
        collider.size = new Vector3(1.9f, 1.95f, 1.9f);
        collider.isTrigger = true;

        for (int i = 0; i < lights.Length; i++)
        {
            var lamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lamp.name = "Durability " + (i + 1);
            lamp.transform.SetParent(housing, false);
            lamp.transform.localPosition = new Vector3(-.623f, .78f, -.56f + i * .22f);
            lamp.transform.localScale = new Vector3(.05f, .10f, .13f);
            Destroy(lamp.GetComponent<Collider>());
            lights[i] = lamp.GetComponent<Renderer>();
            lights[i].sharedMaterial = materials[0];
        }
        UpdateLights();

        var nozzle = new GameObject("Straw stream");
        nozzle.transform.SetParent(housing, false);
        nozzle.transform.localPosition = new Vector3(0, 1.25f, 1.88f);
        spray = nozzle.AddComponent<ParticleSystem>();
        spray.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = spray.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSize = new ParticleSystem.MinMaxCurve(.045f, .095f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = 2.4f;
        main.maxParticles = 850;
        var emission = spray.emission;
        emission.enabled = false;
        var shape = spray.shape;
        shape.enabled = false;
        var renderer = nozzle.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 1.7f;
        renderer.velocityScale = .012f;
        sprayMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(.91f, .66f, .26f) };
        sprayMaterial.SetFloat("_Cull", 0f);
        renderer.sharedMaterial = sprayMaterial;
        BuildHopperHay();
        BuildFeedingStraw();
        spray.Play();
    }

    void BuildHopperHay()
    {
        if (!hopperMesh)
        {
            const int strands = 820;
            var random = new System.Random(473);
            var vertices = new Vector3[strands * 4];
            var triangles = new int[strands * 6];
            for (int i = 0; i < strands; i++)
            {
                float angle = (float)random.NextDouble() * 2f * Mathf.PI;
                float radius = Mathf.Sqrt((float)random.NextDouble());
                float height = .62f * Mathf.Pow(1f - radius * radius, .85f);
                float depth = .68f + .32f * (float)random.NextDouble();
                var point = new Vector3(Mathf.Cos(angle) * radius * .59f,
                    height * depth, Mathf.Sin(angle) * radius * .82f);
                angle = (float)random.NextDouble() * 2f * Mathf.PI;
                var direction = new Vector3(Mathf.Cos(angle), (float)random.NextDouble() - .5f, Mathf.Sin(angle));
                var side = new Vector3(-direction.z, .3f, direction.x) * (.017f + .008f * (float)random.NextDouble());
                var stem = direction.normalized * (.13f + .07f * (float)random.NextDouble());
                int v = i * 4, t = i * 6;
                vertices[v] = point-stem-side;
                vertices[v+1] = point-stem+side;
                vertices[v+2] = point+stem+side;
                vertices[v+3] = point+stem-side;
                triangles[t] = v; triangles[t+1] = v+1; triangles[t+2] = v+2;
                triangles[t+3] = v; triangles[t+4] = v+2; triangles[t+5] = v+3;
            }
            hopperMesh = new Mesh { name = "Loose straw in blower hopper", vertices = vertices, triangles = triangles };
            hopperMesh.RecalculateNormals();
        }

        hopperHay = new GameObject("Hopper straw").transform;
        hopperHay.SetParent(housing, false);
        hopperHay.localPosition = new Vector3(0f, 1.54f, -.39f);
        hopperHay.gameObject.AddComponent<MeshFilter>().sharedMesh = hopperMesh;
        hopperHay.gameObject.AddComponent<MeshRenderer>().sharedMaterial = sprayMaterial;
    }

    void UpdateLights()
    {
        for (int i = 0; i < lights.Length; i++)
        {
            var tint = new MaterialPropertyBlock();
            tint.SetColor("_BaseColor", i < hitsRemaining ? new Color(1f, .44f, .055f) : new Color(.12f, .075f, .035f));
            lights[i].SetPropertyBlock(tint);
        }
    }

    private bool playingGiftSound;
    void Update()
    {
        if (!pile || !pile.IsServer || pile.IsPileResetting || pile.IsVictory)
        {
            Destroy(gameObject);
            return;
        }
        if (hitsRemaining == 0) return;
        if (Time.time >= expiresAt)
        {
            StopMachine();
            return;
        }
        if(Time.time>=nextClearanceCheck){
            nextClearanceCheck=Time.time+.25f;
            Vector3 spot=transform.position;
            float safe=HoverHeight(spot,transform.rotation);
            if(safe>spot.y){spot.y=safe;transform.position=spot;}
        }
        float remaining = Mathf.Clamp01((expiresAt - Time.time) / (expiresAt - sprayStartedAt));
        hopperHay.localScale = new Vector3(Mathf.Lerp(.72f, 1f, remaining),
            Mathf.Max(.06f, remaining), Mathf.Lerp(.72f, 1f, remaining));
        hopperHay.localPosition = new Vector3(0f, Mathf.Lerp(1.38f, 1.54f, remaining), -.39f);
        if (Time.time >= sprayStartedAt) AnimateWind(Time.time - sprayStartedAt);
        if (Time.time < nextBlast) return;
        if (host)
        {
            Vector3 offset = host.transform.position + Vector3.up - spray.transform.position;
            float ahead = Vector3.Dot(offset, transform.forward);
            bool inJet = ahead >= -.35f && ahead <= 3.5f &&
                Mathf.Abs(Vector3.Dot(offset, transform.right)) <= 1.1f && Mathf.Abs(offset.y) <= 1.6f;
            if (!launchedHost || (inJet && !insideJet && Time.time >= pushUntil))
            {
                launchedHost = true;
                pushUntil = Time.time + .85f;
                RecoveryYeetCannon.TrackBlower(host, GiftSender);
                host.ServerCommandImpulse(transform.forward * 3f + Vector3.up * 12f);
                Debug.Log("[GiftApplied] Blower "+GiftSender?.Event);
                var mole = host.GetComponentInChildren<NativeMolePlayer>(true);
                if (mole) mole.BeginBlowerRoll(transform.forward);
            }
            insideJet = inJet;
            if (Time.time < pushUntil) host.ServerCommandWindDrift(transform.forward * 11f, .13f);
        }
        if (!playingGiftSound)
        {
            playingGiftSound = true;
            RecoveryGiftSound.Play("blower", transform.position, transform);
        }
        nextBlast = Time.time + .05f;
        var target = landing + transform.right * Random.Range(-1.5f, 1.5f);
        target.y = ImpactHeight(target);
        const float flight = 1.15f;
        var origin = spray.transform.position;
        bool hasBlindbox = TryBlindboxBounds(out var obstacle);
        if (hasBlindbox)
        {
            obstacle.Expand(.24f);
            if (ClipAtBlindbox(obstacle, origin, ref target))
                target.y = ImpactHeight(target);
        }
        int bundles = HayVisualBudget.Reserve(spray, 9);
        for (int i = 0; i < bundles; i++)
        {
            var endpoint = target + Vector3.up * .18f + Random.insideUnitSphere * .70f;
            var velocity = (endpoint - origin) / flight - Physics.gravity * (1.2f * flight);
            Vector3 particleOrigin = origin + Random.insideUnitSphere * .28f;
            if (hasBlindbox && BlowerArcHitsBlindbox(obstacle, particleOrigin, velocity, flight)) continue;
            spray.Emit(new ParticleSystem.EmitParams { position = particleOrigin,
                velocity = velocity, startLifetime = flight }, 1);
        }
        if (Time.time < nextDeposit) return;
        nextDeposit = Time.time + .35f;
        StartCoroutine(Deposit(target, flight, GiftSender));
    }

    System.Collections.IEnumerator Deposit(Vector3 target, float flight, RecoveryViewerGifts.Sender sender)
    {
        yield return new WaitForSeconds(flight);
        if (hitsRemaining > 0 && Time.time < expiresAt && pile && !pile.IsPileResetting && !pile.IsVictory)
        {
            int added = RecoveryYeetCannon.Deposit(pile, sender, () => pile.AddBlowerHayServer(target, 1400));
            if (!impactWave.enabled)
            {
                impactStarted = Time.time;
                float dx = ImpactHeight(target + Vector3.right * .3f) - ImpactHeight(target - Vector3.right * .3f);
                float dz = ImpactHeight(target + Vector3.forward * .3f) - ImpactHeight(target - Vector3.forward * .3f);
                var surfaceNormal = new Vector3(-dx, .6f, -dz).normalized;
                target.y = ImpactHeight(target);
                target += surfaceNormal * .38f;
                impactWave.transform.SetPositionAndRotation(target, Quaternion.FromToRotation(Vector3.back, surfaceNormal) * Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.forward));
                impactWave.transform.localScale = Vector3.one * 18f;
                impactWave.sprite = ringFrames[0];
                impactWave.enabled = true;
            }
            if (sender != null) sender.Added += added;
        }
    }

    internal static bool TryHit(PhysicsPlayerController player)
    {
        if (active.Count == 0 || !player || !player.IsOwner || !player.AcceptGameplayInput || !player.ViewCamera)
            return false;
        var view = player.ViewCamera.transform;
        float distance = 2.8f;
        RecoveryHayBlower target = null;
        Vector3 contact = default;
        foreach (var hit in Physics.RaycastAll(view.position, view.forward, distance, ~0, QueryTriggerInteraction.Collide))
        {
            if (hit.distance >= distance || hit.transform.IsChildOf(player.transform)) continue;
            var machine = hit.collider.GetComponent<RecoveryHayBlower>();
            bool matches = machine && machine.IsRunning && machine.host == player;
            if (!matches && hit.collider.isTrigger) continue;
            distance = hit.distance;
            target = matches ? machine : null;
            contact = hit.point;
        }
        if (!target) return false;
        if (Time.time - target.lastHit < .18f) return true;
        target.lastHit = Time.time;
        target.hitsRemaining--;
        target.UpdateLights();
        GameplayCameraShake.Impulse(contact, 3f, .22f, .13f);
        if (target.hitsRemaining == 0) target.StopMachine();
        return true;
    }

    void StopMachine()
    {
        hitsRemaining = 0;
        UpdateLights();
        spray.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        RecoveryGiftSpawnSmoke.Depart(transform, .7f);
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        active.Remove(this);
        if (feedMesh) Destroy(feedMesh);
        if (sprayMaterial) Destroy(sprayMaterial);
    }
}



