using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class RecoveryAirdropTrail : MonoBehaviour
{
    const float FallSpeed = 32f;
    const float FlybyDuration = 6f;
    const float ApproachDuration = 1.25f;
    const float DepartureDuration = 1f;
    const float ParticleLifetime = 1.5f;
    const float FallingBundlesPerSecond = 410f;
    const int LandingParticleLimit = 512;
    // Reserve enough room for the full flyby even when no falling bundles have landed.
    const int MovingParticleLimit = LandingParticleLimit + (int)(FlybyDuration * FallingBundlesPerSecond) + 64;
    internal static float FallTime(float distance) => Mathf.Max(0f, distance) / FallSpeed;

    public static bool Dispatching;
    static Transform arrivalPlane;
    internal static float ArrivalRadius;
    internal static Transform ArrivalTarget => arrivalPlane;
    const string PlaneAssetPath = "NeedleInAHaystack/PlaneFlybyPresentationAssets";
    static NeedleInAHaystack.Gameplay.PlaneFlybyPresentationAssets planeAssets;

    internal static System.Collections.IEnumerator PreparePlane()
    {
        if (planeAssets) yield break;
        var request = Resources.LoadAsync<NeedleInAHaystack.Gameplay.PlaneFlybyPresentationAssets>(PlaneAssetPath);
        yield return request;
        planeAssets = request.asset as NeedleInAHaystack.Gameplay.PlaneFlybyPresentationAssets;
    }

    static NeedleInAHaystack.Gameplay.PlaneFlybyPresentationAssets LoadPlaneAssets()
    {
        if (!planeAssets) planeAssets = Resources.Load<NeedleInAHaystack.Gameplay.PlaneFlybyPresentationAssets>(PlaneAssetPath);
        return planeAssets;
    }
    public static System.Collections.IEnumerator EnsureFlyby(NeedleInAHaystack.Gameplay.HaystackDirector director, RecoveryViewerGifts views=null, RecoveryViewerGifts.Sender sender=null, System.Action unavailable=null, System.Action<Transform> onSpawn=null)
    {
        if (!director)
        {
            unavailable?.Invoke(); Debug.LogWarning("[Airdrop] Rejected: no active haystack.");
            yield break;
        }
        var assets = LoadPlaneAssets();
        if (!assets || !assets.SupplyPlanePrefab)
        {
            unavailable?.Invoke(); Debug.LogWarning("[Airdrop] Rejected: aircraft prefab unavailable.");
            yield break;
        }
        var plane = Instantiate(assets.SupplyPlanePrefab);
        foreach (var collider in plane.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        foreach (var body in plane.GetComponentsInChildren<Rigidbody>(true)) body.isKinematic = true;
        plane.transform.localScale *= 1.7f;
        plane.name = "Airdrop aircraft";
        plane.SetActive(true);
        var heap = director.PhysicsHay;
        var center = FindDropCenter(director.DomeCenterWorld, director.DomeRadius, heap);
        center.y = director.DomeCenterWorld.y + director.DomeHeight + 12f;
        var viewRight = Camera.main ? Camera.main.transform.right : Vector3.right;
        var direction = Vector3.ProjectOnPlane(-viewRight, Vector3.up).normalized;
        if (direction.sqrMagnitude < .001f) direction = Vector3.left;
        float range = Mathf.Max(28, director.DomeRadius * 1.85f);
        float availableX = heap == null ? range : Mathf.Min(center.x - heap.Origin.x, heap.Origin.x + heap.Width * HayHeightfield.CellSize - center.x);
        float availableZ = heap == null ? range : Mathf.Min(center.z - heap.Origin.z, heap.Origin.z + heap.Width * HayHeightfield.CellSize - center.z);
        direction = SelectDryDirection(center, direction, range, availableX, availableZ);
        range = FitRange(direction, range, availableX, availableZ);
        var entry = center - direction * range;
        var exit = center + direction * range;
        var velocity = (exit - entry) / FlybyDuration;
        var approach = entry - velocity * ApproachDuration;
        var departure = exit + velocity * DepartureDuration;
        plane.transform.SetPositionAndRotation(approach, Quaternion.LookRotation(direction));
        arrivalPlane = plane.transform;
        
        Bounds aircraftBounds = new Bounds(approach, Vector3.zero);
        foreach (var renderer in plane.GetComponentsInChildren<MeshRenderer>())
            if (renderer.enabled) aircraftBounds.Encapsulate(renderer.bounds);
        ArrivalRadius = Mathf.Max(1f,aircraftBounds.extents.magnitude);
        float wing = Mathf.Abs(plane.transform.right.x)*aircraftBounds.extents.x + Mathf.Abs(plane.transform.right.z)*aircraftBounds.extents.z;
        float clearance = approach.y - aircraftBounds.min.y + RecoveryAirdropGround.RidgeHeight + 5f;
        float halfSpan = Mathf.Max(aircraftBounds.extents.x, aircraftBounds.extents.z) * 2f;
        var clearanceCells = new System.Collections.Generic.List<int>();
        CollectClearanceCells(heap, approach, departure, halfSpan, clearanceCells);
        float altitude = Mathf.Max(center.y, HighestSurface(heap, clearanceCells) + clearance);

        var trail = new GameObject("Airdrop - falling hay").AddComponent<RecoveryAirdropTrail>();
        if (sender != null) sender.Model = trail.transform;
        trail.ground = director.gameObject.AddComponent<RecoveryAirdropGround>();
        trail.ground.GiftSender = sender;
        if(views && sender != null) views.Present("Airdrop",sender,ApproachDuration+FlybyDuration+DepartureDuration+3,plane.transform);
        trail.ground.BindPhysicalRoute(entry, exit);
        Debug.Log($"[Airdrop] Started: host={director.IsServer}, physical={heap != null}, hay={heap?.TotalPieces ?? director.RemainingPileHay}, route={entry} to {exit}, version={typeof(RecoveryAirdropTrail).Assembly.ManifestModule.ModuleVersionId}");
        onSpawn?.Invoke(plane.transform);
        trail.flybyActive = true;
        RecoveryGiftSound.Play("airdrop-engine", plane.transform.position, plane.transform, .88f);
        trail.CreateEmitter();
        plane.transform.position = new Vector3(approach.x,altitude,approach.z);
        var left = Wind(plane.transform,-wing,velocity.magnitude);
        var right = Wind(plane.transform,wing,velocity.magnitude);
        float start = Time.time;
        float nextClearanceCheck = start + .25f;
        float elapsed = -ApproachDuration;
        float lastFrame = start;
        bool dropping = true;
        while (plane && director)
        {
            float now = Time.time;
            // A stalled frame must not skip the approach or emit the entire route at once.
            elapsed += Mathf.Min(now - lastFrame, .1f);
            lastFrame = now;
            float routeTime = Mathf.Clamp(elapsed, -ApproachDuration, FlybyDuration + DepartureDuration);
            if (Time.time >= nextClearanceCheck)
            {
                if (!ReferenceEquals(heap, director.PhysicsHay))
                {
                    heap = director.PhysicsHay;
                    clearanceCells.Clear();
                    CollectClearanceCells(heap, approach, departure, halfSpan, clearanceCells);
                }
                altitude = Mathf.Max(altitude, HighestSurface(heap, clearanceCells) + clearance - RecoveryAirdropGround.RidgeHeight);
                nextClearanceCheck = Time.time + .25f;
            }
            Vector3 position = entry + velocity * routeTime;
            position.y = altitude;
            plane.transform.position = position;

            if (dropping && elapsed >= 0)
            {
                Vector3 source = entry + velocity * Mathf.Min(elapsed, FlybyDuration);
                source.y = altitude - (approach.y - aircraftBounds.min.y) - .2f;
                if (!trail.startedDrop)
                {
                    Vector3 first = entry;
                    first.y = source.y;
                    trail.ground.Sample(first, trail);
                    trail.startedDrop = true;
                }
                trail.transform.position = source;
                dropping = elapsed < FlybyDuration;
                trail.EmitFallingStream(source, velocity, director, Mathf.Min(Time.deltaTime, .1f));
                trail.ground.Sample(source, trail, final: !dropping);
            }
            if (elapsed >= FlybyDuration + DepartureDuration) break;
            yield return null;
        }
        if (trail) trail.flybyActive = false;
        foreach (var wind in new[]{left,right})
        {
            if (!wind) continue;
            wind.GetComponent<TrailRenderer>().emitting = false;
            wind.transform.SetParent(null,true);
            wind.Stop(false,ParticleSystemStopBehavior.StopEmitting);
            Destroy(wind.gameObject,3.3f);
        }
        if (plane) Destroy(plane);
    }

    static Material windMaterial;
    static ParticleSystem Wind(Transform plane,float span,float speed)
    {
        var emitter = new GameObject("Wingtip airflow");
        emitter.transform.SetPositionAndRotation(plane.position + plane.right*span*.82f, plane.rotation);
        emitter.transform.SetParent(plane,true);
        var ps = emitter.AddComponent<ParticleSystem>();
        ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.3f,3.1f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(.15f,.32f);
        main.startColor = new Color(.88f,.98f,1f,.94f);
        var shape = ps.shape;
        shape.enabled = false;
        var emission = ps.emission;
        emission.rateOverTime = 46;
        var flow = ps.velocityOverLifetime;
        flow.enabled = true;
        flow.x = new ParticleSystem.MinMaxCurve(-.55f,.55f);
        flow.y = new ParticleSystem.MinMaxCurve(-.35f,.65f);
        flow.z = new ParticleSystem.MinMaxCurve(-speed*.85f,-speed*.35f);
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = .42f;
        noise.frequency = .75f;
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
            new[]{new GradientAlphaKey(.15f,0),new GradientAlphaKey(.85f,.1f),new GradientAlphaKey(0,1)});
        fade.color = gradient;
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 7f;
        renderer.velocityScale = .4f;
        if (!windMaterial) windMaterial = new Material(Shader.Find("Sprites/Default"));
        renderer.sharedMaterial = windMaterial;
        var ribbon = emitter.AddComponent<TrailRenderer>();
        ribbon.sharedMaterial = windMaterial;
        ribbon.time = 2.9f;
        ribbon.minVertexDistance = .15f;
        ribbon.startWidth = Mathf.Clamp(Mathf.Abs(span)*.22f,.45f,1.25f);
        ribbon.endWidth = ribbon.startWidth*1.8f;
        var wakeGradient = new Gradient();
        wakeGradient.SetKeys(
            new[]{new GradientColorKey(new Color(.38f,.72f,.91f),0), new GradientColorKey(new Color(.78f,.94f,1f),1)},
            new[]{new GradientAlphaKey(.96f,0),new GradientAlphaKey(.80f,.60f),new GradientAlphaKey(0,1)});
        ribbon.colorGradient = wakeGradient;

        ribbon.shadowCastingMode = ShadowCastingMode.Off;
        ps.Play();
        return ps;
    }

    static Vector3 FindDropCenter(Vector3 center, float radius, HayHeightfield heap)
    {
        if (heap == null) return center;
        float highest = float.NegativeInfinity;
        float closest = float.PositiveInfinity;
        Vector3 peak = center;
        float margin = RecoveryAirdropGround.HalfWidth + HayHeightfield.CellSize;
        for (int z = 0; z < heap.Width; z++)
        for (int x = 0; x < heap.Width; x++)
        {
            int cell = z * heap.Width + x;
            int units = heap.UnitsAt(cell);
            if (units <= 0 || heap.IsBlocked(cell)) continue;
            Vector3 point = heap.CellCenter(x, z);
            Vector3 offset = point - center;
            float distance = offset.x * offset.x + offset.z * offset.z;
            if (distance > radius * radius) continue;
            Vector3 grid = point - heap.Origin;
            float size = heap.Width * HayHeightfield.CellSize;
            if (grid.x < margin || grid.z < margin || grid.x > size - margin || grid.z > size - margin) continue;
            float height = point.y + units * heap.MetresPerUnit;
            if (height < highest || (height == highest && distance >= closest)) continue;
            peak = point;
            highest = height;
            closest = distance;
        }
        return peak;
    }
    static void CollectClearanceCells(HayHeightfield heap, Vector3 start, Vector3 end, float halfSpan, System.Collections.Generic.List<int> cells)
    {
        if (heap == null) return;
        Vector3 direction = (end - start).normalized;
        float length = Vector3.Distance(start, end);
        heap.TryCellAt(Vector3.Min(start, end) - Vector3.one * halfSpan, out int minX, out int minZ);
        heap.TryCellAt(Vector3.Max(start, end) + Vector3.one * halfSpan, out int maxX, out int maxZ);
        // Clearance membership depends only on the horizontal position of a column.
        // Terrain and straw height are sampled later, for columns inside the corridor.
        int width = heap.Width;
        Vector3 origin = heap.Origin;
        int left = Mathf.Max(0, minX), right = Mathf.Min(width - 1, maxX);
        int top = Mathf.Min(width - 1, maxZ);
        float spanSquared = halfSpan * halfSpan;
        for (int z = Mathf.Max(0, minZ); z <= top; z++)
        {
            float dz = origin.z + (z + .5f) * HayHeightfield.CellSize - start.z;
            float alongZ = dz * direction.z;
            int row = z * width;
            for (int x = left; x <= right; x++)
            {
                float dx = origin.x + (x + .5f) * HayHeightfield.CellSize - start.x;
                float along = Mathf.Clamp(dx * direction.x + alongZ, 0f, length);
                float crossX = dx - direction.x * along;
                float crossZ = dz - direction.z * along;
                float crossY = direction.y * along;
                if (crossX * crossX + crossY * crossY + crossZ * crossZ <= spanSquared)
                    cells.Add(row + x);
            }
        }
    }
    static float HighestSurface(HayHeightfield heap, System.Collections.Generic.List<int> cells)
    {
        float highest = float.NegativeInfinity;
        foreach (int cell in cells)
            highest = Mathf.Max(highest, heap.Origin.y + heap.GroundAt(cell) + heap.UnitsAt(cell) * heap.MetresPerUnit);
        return highest;
    }
    static float FitRange(Vector3 direction, float range, float availableX, float availableZ) =>
        Mathf.Min(range, Mathf.Min(
            (availableX - RecoveryAirdropGround.HalfWidth * Mathf.Abs(direction.z)) / Mathf.Max(.001f, Mathf.Abs(direction.x)),
            (availableZ - RecoveryAirdropGround.HalfWidth * Mathf.Abs(direction.x)) / Mathf.Max(.001f, Mathf.Abs(direction.z))));

    static Vector3 SelectDryDirection(Vector3 center, Vector3 preferred, float range, float availableX, float availableZ)
    {
        var ponds = FindObjectsByType<DuckLake>(FindObjectsSortMode.None);
        for (int turn = 0; turn <= 12; turn++)
        {
            float angle = ((turn + 1) / 2) * 15f * (turn % 2 == 1 ? 1 : -1);
            Vector3 candidate = Quaternion.AngleAxis(angle, Vector3.up) * preferred;
            float candidateRange = FitRange(candidate, range, availableX, availableZ);
            bool crossesWater = false;
            foreach (var pond in ponds)
            {
                Vector3 a = pond.transform.InverseTransformPoint(center - candidate * candidateRange);
                Vector3 b = pond.transform.InverseTransformPoint(center + candidate * candidateRange);
                float radiusX = pond.Radii.x * 1.4f + RecoveryAirdropGround.HalfWidth;
                float radiusZ = pond.Radii.y * 1.4f + RecoveryAirdropGround.HalfWidth;
                Vector2 start = new Vector2(a.x / radiusX, a.z / radiusZ);
                Vector2 span = new Vector2(b.x / radiusX, b.z / radiusZ) - start;
                float closest = Mathf.Clamp01(-Vector2.Dot(start, span) / span.sqrMagnitude);
                if ((start + span * closest).sqrMagnitude < 1f)
                {
                    crossesWater = true;
                    break;
                }
            }
            if (!crossesWater) return candidate;
        }
        return preferred;
    }

    Transform aircraft;
    RecoveryAirdropGround ground;
    ParticleSystem grass;
    static Mesh handful;
    static Material gold;
    static ParticleSystem spare;
    float streamCarry = 1f;
    void EmitFallingStream(Vector3 source, Vector3 velocity, HaystackDirector director, float dt)
    {
        streamCarry += dt * FallingBundlesPerSecond;
        int due = Mathf.FloorToInt(streamCarry);
        streamCarry -= due;
        int count = due;
        Vector3 side = Vector3.Cross(Vector3.up, velocity.normalized);
        for (int i = 0; i < count; i++)
        {
            float age = dt * (i + .5f) / count;
            float spread = Random.Range(-1f, 1f);
            Vector3 origin = source - velocity * age + side * (spread * 1.5f);
            Vector3 drift = side * (spread * 3f) - Vector3.up * Random.Range(24f, 32f);
            float surface = director.GiftHaySurfaceY(origin);
            if (float.IsNegativeInfinity(surface) && !NeedleInAHaystack.TerrainSandService.TryGetTerrainHeight(origin, out surface))
                surface = director.DomeCenterWorld.y;
            float remaining = Mathf.Max(.18f, (origin.y - surface) / -drift.y - age);
            grass.Emit(new ParticleSystem.EmitParams {
                position = origin + drift * age, velocity = drift, startLifetime = remaining,
                startSize = Random.Range(1.1f, 1.8f)
            }, 1);
        }
    }
    float fallbackCarry;
    bool draining, flybyActive, startedDrop;

    public static void Attach(Transform aircraft)
    {
        var assets = LoadPlaneAssets();
        if (assets && assets.SupplyPlanePrefab && NeedleInAHaystack.Gameplay.HaystackDirector.ActiveLocalDirector)
        {
            // The native presentation still owns its audio and restore clock.
            foreach (var renderer in aircraft.GetComponentsInChildren<Renderer>(true))
                renderer.enabled = false;
            return;
        }
        var trail = new GameObject("Airdrop - falling hay").AddComponent<RecoveryAirdropTrail>();
        trail.aircraft = aircraft;
    }

    void LateUpdate()
    {
        if (flybyActive) return;
        if (!aircraft)
        {
            if (!draining && grass)
            {
                grass.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                draining = true;
            }
            if ((!ground || !ground.HasPendingDeposits) && (!grass || !grass.IsAlive(false)))
            {
                if (startedDrop && ground)
                    Debug.Log($"[Airdrop] Stream finished: deposited={ground.DepositedPieces}, visible straws={ground.StrandCount}");
                if (grass && !spare)
                {
                    grass.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    grass.gameObject.SetActive(false);
                    grass.transform.SetParent(null, false);
                    spare = grass;
                    grass = null;
                }
                Destroy(gameObject);
            }
            return;
        }
        UpdateEmitter();
    }

    void UpdateEmitter(bool final = false)
    {
        transform.position = aircraft.position + Vector3.down * 2f;
        if (!ground && !grass)
        {
            var director = NeedleInAHaystack.Gameplay.HaystackDirector.ActiveLocalDirector;
            if (director)
                ground = director.gameObject.AddComponent<RecoveryAirdropGround>();
        }
        if (!grass) CreateEmitter();
        if (ground) ground.Sample(transform.position, this, final);
        else
        {
            fallbackCarry += Time.deltaTime * 64f;
            int due = Mathf.FloorToInt(fallbackCarry);
            fallbackCarry -= due;
            if (due > 0) grass.Emit(due);
        }
    }

    readonly System.Collections.Generic.List<(Vector3 landing, float time, int end)> lanes = new(64);
    int requestedBundles;
    float lanePhase = .5f;

    internal void QueueVisualLane(Vector3 landing, float travelTime, int quantity)
    {
        int bundles = Mathf.CeilToInt(quantity / 4f);
        if (bundles <= 0) return;
        requestedBundles += bundles;
        lanes.Add((landing, travelTime, requestedBundles));
    }

    internal void EmitStrip(Vector3 source)
    {
        if (requestedBundles == 0) return;
        int count = ReserveLandingParticles(requestedBundles);
        int laneIndex = 0;
        // Spread the granted samples across the entire weighted strip, even when nearly out of slots.
        for (int i = 0; i < count; i++)
        {
            float sample = (i + lanePhase) * requestedBundles / count;
            while (laneIndex + 1 < lanes.Count && sample >= lanes[laneIndex].end) laneIndex++;
            var lane = lanes[laneIndex];
            Vector3 origin = source + Random.insideUnitSphere * .85f;
            Vector2 scatter = Random.insideUnitCircle * .3f;
            Vector3 destination = lane.landing + new Vector3(scatter.x, 0, scatter.y);
            grass.Emit(new ParticleSystem.EmitParams
            {
                position = origin,
                velocity = (destination - origin) / lane.time,
                startLifetime = lane.time
            }, 1);
        }
        lanePhase = Mathf.Repeat(lanePhase + .618034f, 1f);
        requestedBundles = 0;
        lanes.Clear();
    }

    int ReserveLandingParticles(int requested)
    {
        // Ground-directed accents may use spare room, but cannot crowd out the continuous stream.
        int available = Mathf.Max(0, LandingParticleLimit - grass.particleCount);
        int count = Mathf.Min(requested, available);
        return aircraft || count == 0 ? count : HayVisualBudget.Reserve(grass, count);
    }

    internal void EmitSettlingHay(Vector3 crest)
    {
        int count = ReserveLandingParticles(2);
        for (int i = 0; i < count; i++)
        {
            grass.Emit(new ParticleSystem.EmitParams
            {
                position = crest + Vector3.up * .22f + Random.insideUnitSphere * .2f,
                velocity = Random.insideUnitSphere * .65f + Vector3.up * .7f,
                startLifetime = Random.Range(.12f, .25f),
                startSize = Random.Range(.35f, .65f),
                startColor = new Color(1f, .82f, .34f)
            }, 1);
        }
    }
    void CreateEmitter()
    {
        if (spare)
        {
            grass = spare;
            spare = null;
            grass.transform.SetParent(transform, false);
            grass.gameObject.SetActive(true);
            grass.Play();
            return;
        }
        var child = new GameObject("Airdrop straw emitter");
        child.transform.SetParent(transform, false);
        grass = child.AddComponent<ParticleSystem>();
        grass.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = grass.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.useUnscaledTime = false;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.maxParticles = MovingParticleLimit;
        main.startLifetime = ParticleLifetime;
        main.startSize = new ParticleSystem.MinMaxCurve(.65f, 1.35f);
        main.startSpeed = FallSpeed;
        main.gravityModifier = 0f;
        main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(.66f,.40f,.12f), new Color(1,.80f,.28f));
        var shape = grass.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.rotation = new Vector3(90, 0, 0);
        shape.radius = RecoveryAirdropGround.HalfWidth;
        shape.angle = 0f;
        var emission = grass.emission;
        emission.enabled = false;

        
        if (!handful) handful = RecoveryDroneSuction.BuildScatteredBundle(7);
        if (!gold) gold = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default"));
        var renderer = grass.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = handful;
        renderer.sharedMaterial = gold;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        grass.Play();
    }

}
