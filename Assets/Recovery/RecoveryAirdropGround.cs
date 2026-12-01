using System.Collections.Generic;
using System.Runtime.InteropServices;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class RecoveryAirdropGround : MonoBehaviour
{
    internal RecoveryViewerGifts.Sender GiftSender;
    const float Spacing = .5f;
    internal const float HalfWidth = 15f;
    internal const int DropMultiplier = 3;
    const float BaseRidgeHeight = 5f;
    internal const float RidgeHeight = BaseRidgeHeight * DropMultiplier;
    const int StrandsPerSample = 512 * DropMultiplier;
    const int LandingBandsPerFrame = 96;

    [StructLayout(LayoutKind.Sequential)]
    struct Straw
    {
        public Vector4 RootLength, DirectionWidth, Color;
        public uint Cell, Logical;
        public float Height, Ordinal;
    }

    readonly List<(Vector3 source, List<(int cell, int units)> cells, long pieces, float arrival)> pendingLandings = new();
    readonly List<(Vector3 point, float arrival)> pending = new List<(Vector3, float)>();
    Straw[] blades;
    readonly List<(Vector3 surface, float offset)> landingLanes = new List<(Vector3, float)>();
    readonly RaycastHit[] hits = new RaycastHit[32];
    readonly HashSet<int> depositedCells = new HashSet<int>();
    readonly List<(int cell, int units)> columns = new List<(int cell, int units)>();
    readonly List<Vector3> contactPuffs = new();
    int[] spreadUnits;
    readonly List<int> touchedCells = new();
    long batchUnits;
    int batchPieces;
    Vector3 batchFirst, batchLast;
    readonly System.Random reserveRandom = new System.Random();
    HayHeightfield physicalHeap;
    RecoveryAirdropTrail fallingTrail;
    Vector3 flightDirection, flightEntry;
    float flightLength;
    internal const float EndTaper = 14f;
    HaystackDirector director;
    HayDomeRenderer dome;
    ComputeBuffer poses, remaining, occupancy, hidden, scorch;
    MaterialPropertyBlock properties;
    Vector3 previous;
    Bounds bounds;
    bool started;
    int count;
    internal int StrandCount => count;
    internal int DepositedPieces { get; private set; }
    internal Bounds TrailBounds => bounds;
    internal Vector3 FirstEmission { get; private set; }
    internal Vector3 FirstDeposit { get; private set; }
    internal Vector3 LastDeposit { get; private set; }
    internal float CrestHeight { get; private set; }
    internal int LandedBands { get; private set; }
    internal float LargestLandingTimeSpread { get; private set; }
    internal Vector3 RouteCenter => flightEntry + flightDirection * (flightLength * .5f);
    float lastSample;

    void Awake()
    {
        director = GetComponent<HaystackDirector>();

    }

    internal void BindPhysicalRoute(Vector3 entry, Vector3 exit)
    {
        physicalHeap = director.PhysicsHay;
        if (physicalHeap != null) spreadUnits = new int[physicalHeap.CellCount];
        flightEntry = entry;
        Vector3 span = Vector3.ProjectOnPlane(exit - entry, Vector3.up);
        flightLength = span.magnitude;
        flightDirection = span.normalized;
    }

    public void Sample(Vector3 point, RecoveryAirdropTrail trail, bool final = false)
    {
        fallingTrail = trail;
        lastSample = Time.time;
        if (!started)
        {
            if (physicalHeap == null) dome = FindFirstObjectByType<HayDomeRenderer>();
            FirstEmission = previous = point;
            ScheduleDeposit(point, trail);
            started = true;
            return;
        }

        Vector3 horizontal = Vector3.ProjectOnPlane(point - previous, Vector3.up);
        float distance = horizontal.magnitude;
        if (distance < .001f) return;
        Vector3 step = (point - previous) * (Spacing / distance);
        for (int i = 0; i < Mathf.Min(256, Mathf.FloorToInt(distance / Spacing)); i++)
        {
            previous += step;
            ScheduleDeposit(previous, trail);
        }
        if (final && (point - previous).sqrMagnitude > .001f)
            ScheduleDeposit(point, trail);
    }

    void ScheduleDeposit(Vector3 source, RecoveryAirdropTrail trail)
    {
        if (physicalHeap != null)
        {
            SchedulePhysicalLandings(source, trail);
            return;
        }

        // The same launch and arrival drive both the visual stream and the ridge.
        Vector3 across = physicalHeap != null ? Vector3.Cross(Vector3.up, flightDirection) : Vector3.right;
        float lowest = source.y;
        landingLanes.Clear();
        for (float offset = -HalfWidth; offset <= HalfWidth; offset += Spacing)
        {
            if (!TryLanding(source + across * offset, out Vector3 surface, out _)) continue;
            lowest = Mathf.Min(lowest, surface.y);
            landingLanes.Add((surface, offset));
        }
        if (landingLanes.Count == 0) return;
        float travelTime = Mathf.Max(.25f, RecoveryAirdropTrail.FallTime(source.y - lowest));
        foreach (var lane in landingLanes)
        {
            float weight = RidgeProfile(Mathf.Abs(lane.offset) / HalfWidth);
            trail.QueueVisualLane(lane.surface, travelTime, Mathf.RoundToInt(13f * weight));
        }
        trail.EmitStrip(source);
        pending.Add((source, Time.time + travelTime));
    }
    internal bool HasPendingDeposits => pendingLandings.Count != 0 || pending.Count != 0;
    static int landingFrame = -1, remainingBands;
    void LateUpdate()
    {
        float now = Time.time;
        if (landingFrame != Time.frameCount)
        {
            landingFrame = Time.frameCount;
            remainingBands = LandingBandsPerFrame;
        }
        // Compact once per frame. Repeated RemoveAt shifts a large backlog for each band.
        int write = 0;
        for (int read = 0; read < pendingLandings.Count; read++)
        {
            var landing = pendingLandings[read];
            if (remainingBands <= 0 || landing.arrival > now)
            {
                if (write != read) pendingLandings[write] = landing;
                write++;
                continue;
            }
            remainingBands--;
            LandedBands++;
            QueueDeposit(landing.source, landing.cells, (int)landing.pieces);
        }
        pendingLandings.RemoveRange(write, pendingLandings.Count - write);
        write = 0;
        for (int read = 0; read < pending.Count; read++)
        {
            var sample = pending[read];
            if (remainingBands <= 0 || sample.arrival > now)
            {
                if (write != read) pending[write] = sample;
                write++;
                continue;
            }
            remainingBands -= 24;
            Deposit(sample.point);
        }
        pending.RemoveRange(write, pending.Count - write);
        FlushSettlingBatch();
        if (started && pendingLandings.Count == 0 && pending.Count == 0 && Time.time - lastSample > 90f)
        {
            Destroy(this);
            return;
        }

        var material = RecoveryShaderMigration.ProceduralStrawMaterial;
        if (count == 0 || !material || !material.shader.isSupported) return;
        var draw = new RenderParams(material)
        {
            worldBounds = bounds,
            matProps = properties,
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = false
        };
        Graphics.RenderPrimitives(draw, MeshTopology.Triangles, 6, count);
    }

    void Deposit(Vector3 source)
    {
        if (!dome || !RecoveryShaderMigration.ProceduralStrawMaterial) return;
        blades ??= new Straw[16384];
        if (count + StrandsPerSample > blades.Length)
            System.Array.Resize(ref blades, blades.Length * 2);

        int first = count;
        var look = director.PhysicsStrawLook;
        bool physicsPile = director.PhysicsHay != null;
        bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
        // Sample the surface once per column, then pack several layers into the ridge.
        for (int column = 0; column < 64; column++)
        {
            Vector2 scatter = Random.insideUnitCircle;
            Vector3 point = source + new Vector3(scatter.x, 0, scatter.y) * HalfWidth;
            if (!TryLanding(point, out Vector3 surface, out Vector3 normal)) continue;
            float height = RidgeHeight * Mathf.Pow(1f - scatter.sqrMagnitude, 1.4f);
            CrestHeight = Mathf.Max(CrestHeight, height);
            if (count == 0) FirstDeposit = source;
            for (int layer = 0; layer < StrandsPerSample / 64; layer++)
            {
                int logical = Random.Range(0, dome.StrandCount);
                if (!dome.TryGetStrandGeometry(logical, out var geometry)) continue;
                var pose = dome.PoseFromGeometry(in geometry);
                float depth = (layer + Random.value) / (StrandsPerSample / 64);
                Vector3 jitter = Random.insideUnitSphere * .19f;
                Vector3 root = surface + Vector3.ProjectOnPlane(jitter, normal) + normal * (.02f + height * depth);
                Vector3 direction = Random.onUnitSphere;
                if (Vector3.Dot(direction, normal) < 0f) direction = -direction;
                Color color = RecoveryGrass.StrandColor(dome, in geometry);
                if (physicsPile)
                {
                    color = Color.Lerp(look.Dark, Color.Lerp(look.Base, look.Tip, Random.value * .28f),
                        Mathf.Lerp(.52f, .92f, depth));
                    // Match the physical pile exposure in the independent blade pass.
                    color = linear ? color.linear * 1.9f : color * 1.3f;
                }
                blades[count] = new Straw
                {
                    RootLength = new Vector4(root.x, root.y, root.z, pose.Length),
                    DirectionWidth = new Vector4(direction.x, direction.y, direction.z, pose.Width),
                    Color = color,
                    Logical = (uint)count
                };
                if (count == 0) bounds = new Bounds(root, Vector3.one * 4f);
                bounds.Encapsulate(root + Vector3.one * 2f);
                bounds.Encapsulate(root - Vector3.one * 2f);
                count++;
            }
        }

        if (!physicsPile && physicalHeap == null && director.IsServer)
        {
            int deposited = RecoveryYeetCannon.Deposit(director, GiftSender, () => director.RestoreLayeredGiftHay(source, HalfWidth, StrandsPerSample));
            DepositedPieces += deposited;
            if (GiftSender != null) GiftSender.Added += deposited;
        }
        if (count == first) return;
        LastDeposit = source;
        if (poses == null || poses.count != blades.Length)
        {
            InitializeBuffers();
            first = 0;
        }
        poses.SetData(blades, first, first, count - first);
    }

    static float RidgeProfile(float across) => .5f + .5f * Mathf.Cos(Mathf.PI * across);

    void SchedulePhysicalLandings(Vector3 source, RecoveryAirdropTrail trail)
    {
        if (!director.IsServer || !ReferenceEquals(physicalHeap, director.PhysicsHay) ||
            !physicalHeap.TryCellAt(source, out int x, out int z)) return;
        Vector3 cross = Vector3.Cross(Vector3.up, flightDirection);
        var bands = new SortedDictionary<int, List<(int cell, int units)>>();
        int extent = Mathf.CeilToInt((HalfWidth + Spacing) / HayHeightfield.CellSize);
        for (int row = Mathf.Max(0, z - extent); row <= Mathf.Min(physicalHeap.Width - 1, z + extent); row++)
        {
            int firstCol = Mathf.Max(0, x - extent);
            int lastCol = Mathf.Min(physicalHeap.Width - 1, x + extent);
            // Intersect this row with the narrow strip before sampling any cell heights.
            float rowZ = physicalHeap.Origin.z + (row + .5f) * HayHeightfield.CellSize - source.z;
            if (Mathf.Abs(flightDirection.x) > .001f)
            {
                float centerX = source.x - rowZ * flightDirection.z / flightDirection.x;
                float halfSpan = Spacing * .51f / Mathf.Abs(flightDirection.x);
                firstCol = Mathf.Max(firstCol, Mathf.FloorToInt((centerX - halfSpan - physicalHeap.Origin.x) / HayHeightfield.CellSize) - 1);
                lastCol = Mathf.Min(lastCol, Mathf.CeilToInt((centerX + halfSpan - physicalHeap.Origin.x) / HayHeightfield.CellSize) + 1);
            }
            else if (Mathf.Abs(rowZ * flightDirection.z) > Spacing * .51f + (extent + 1) * HayHeightfield.CellSize * Mathf.Abs(flightDirection.x)) continue;
            for (int col = firstCol; col <= lastCol; col++)
            {
                int cell = row * physicalHeap.Width + col;
                if (depositedCells.Contains(cell) || physicalHeap.IsBlocked(cell)) continue;
                Vector3 offset = physicalHeap.CellCenter(col, row) - source;
                offset.y = 0;
                float along = Vector3.Dot(offset, flightDirection);
                if (Mathf.Abs(along) > Spacing * .51f) continue;
                float signedAcross = Vector3.Dot(offset, cross);
                float across = Mathf.Abs(signedAcross) / HalfWidth;
                if (across >= 1f) continue;
                float height = BaseRidgeHeight * RidgeProfile(across);
                float routeDistance = Vector3.Dot(source - flightEntry, flightDirection) + along;
                float endDistance = Mathf.Min(routeDistance, flightLength - routeDistance);
                if (endDistance < 0f) continue;
                float taper = Mathf.SmoothStep(.035f, 1f, endDistance / EndTaper);
                int amount = Mathf.RoundToInt(height * taper / physicalHeap.MetresPerUnit);
                if (amount <= 0) continue;
                int band = Mathf.RoundToInt(signedAcross / Spacing);
                if (!bands.TryGetValue(band, out var cells))
                    bands.Add(band, cells = new List<(int cell, int units)>());
                cells.Add((cell, amount));
            }
        }

        long requestedUnits = 0;
        float earliest = float.PositiveInfinity;
        float latest = 0f;
        foreach (var band in bands)
        {
            long bandUnits = 0;
            float meanHeight = 0f;
            foreach (var column in band.Value)
            {
                bandUnits += column.units;
                Vector3 cell = physicalHeap.CellCenter(column.cell % physicalHeap.Width, column.cell / physicalHeap.Width);
                meanHeight += cell.y + physicalHeap.UnitsAt(column.cell) * physicalHeap.MetresPerUnit;
            }
            Vector3 landing = source + cross * (band.Key * Spacing);
            landing.y = meanHeight / band.Value.Count;
            if (landing.y >= source.y) continue;

            long pieces = (requestedUnits + bandUnits) / 64 - requestedUnits / 64;
            requestedUnits += bandUnits;
            if (pieces <= 0) continue;
            foreach (var column in band.Value) depositedCells.Add(column.cell);
            float travelTime = Mathf.Max(.25f, RecoveryAirdropTrail.FallTime(source.y - landing.y));
            int particles = Mathf.Max(1, Mathf.RoundToInt(12f * RidgeProfile(Mathf.Abs(band.Key * Spacing) / HalfWidth)));
            trail.QueueVisualLane(landing, travelTime, particles);
            pendingLandings.Add((source, band.Value, pieces, Time.time + travelTime));
            earliest = Mathf.Min(earliest, travelTime);
            latest = Mathf.Max(latest, travelTime);
        }
        trail.EmitStrip(source);
        LargestLandingTimeSpread = Mathf.Max(LargestLandingTimeSpread, latest - earliest);
    }
    void QueueDeposit(Vector3 source, List<(int cell, int units)> slice, int pieces)
    {
        const int steps = 24;
        int width = physicalHeap.Width;
        long requested = 0;
        long placed = 0;
        // Spread each arriving strip along the flight axis, so its leading face
        // already has a skirt while the aircraft is still dropping hay.
        for (int k = -steps; k <= steps; k++)
        {
            float distance = k * .25f;
            int dx = Mathf.RoundToInt(flightDirection.x * distance / HayHeightfield.CellSize);
            int dz = Mathf.RoundToInt(flightDirection.z * distance / HayHeightfield.CellSize);
            int index = k + steps;
            foreach (var column in slice)
            {
                int amount = column.units * (index + 1) / (2 * steps + 1)
                    - column.units * index / (2 * steps + 1);
                requested += amount;
                int x = column.cell % width + dx, z = column.cell / width + dz;
                if (amount == 0 || x < 0 || x >= width || z < 0 || z >= width) continue;
                int cell = z * width + x;
                if (physicalHeap.IsBlocked(cell)) continue;
                int previousUnits = spreadUnits[cell];
                if (previousUnits == 0) touchedCells.Add(cell);
                spreadUnits[cell] = previousUnits + amount;
                placed += amount;
            }
        }
        if (placed == 0) return;
        batchUnits += placed;
        pieces = (int)((pieces * placed + requested / 2) / requested);
        if (batchPieces == 0) batchFirst = batchLast = source;
        if (Vector3.Dot(source - batchFirst, flightDirection) < 0f) batchFirst = source;
        if (Vector3.Dot(source - batchLast, flightDirection) > 0f) batchLast = source;
        batchPieces += pieces;
        if (contactPuffs.Count < 12)
        {
            int cell = slice[slice.Count / 2].cell;
            contactPuffs.Add(physicalHeap.CellCenter(cell % physicalHeap.Width, cell / physicalHeap.Width));
        }
    }
    void FlushSettlingBatch()
    {
        if (batchPieces == 0) return;
        foreach (int cell in touchedCells)
        {
            columns.Add((cell, spreadUnits[cell] * DropMultiplier * 2));
            spreadUnits[cell] = 0;
        }
        touchedCells.Clear();
        int pieces = director.IsServer && ReferenceEquals(physicalHeap, director.PhysicsHay)
            ? RecoveryYeetCannon.Deposit(director, GiftSender, () => director.AddAirdropRidgeServer(columns, batchUnits * DropMultiplier * 2, reserveRandom, batchPieces * DropMultiplier * 2))
            : 0;
        if (pieces > 0)
        {
            if (DepositedPieces == 0)
            {
                FirstDeposit = batchFirst;
                LastDeposit = batchLast;
                bounds = new Bounds(batchFirst, Vector3.zero);
            }
            RecoveryGiftSound.Play("airdrop-land", (batchFirst + batchLast) * .5f, volume: .62f);
            DepositedPieces += pieces;
            if (GiftSender != null) GiftSender.Added += pieces;
            if (Vector3.Dot(batchFirst - FirstDeposit, flightDirection) < 0f) FirstDeposit = batchFirst;
            if (Vector3.Dot(batchLast - LastDeposit, flightDirection) > 0f) LastDeposit = batchLast;
            bounds.Encapsulate(batchFirst);
            bounds.Encapsulate(batchLast);
            if (fallingTrail)
            {
                foreach (Vector3 contact in contactPuffs)
                {
                    Vector3 surface = contact;
                    surface.y = physicalHeap.SurfaceHeight(contact);
                    fallingTrail.EmitSettlingHay(surface);
                }
            }
        }
        columns.Clear();
        contactPuffs.Clear();
        batchUnits = 0;
        batchPieces = 0;
    }
    bool TryLanding(Vector3 point, out Vector3 root, out Vector3 normal)
    {
        root = point;
        root.y = float.NegativeInfinity;
        normal = Vector3.up;
        if (TerrainSandService.TryGetTerrainHeight(point, out float groundHeight))
            root.y = groundHeight;
        var heap = director.PhysicsHay;
        if (heap != null && heap.TryCellAt(point, out _, out _))
            root.y = Mathf.Max(root.y, heap.SurfaceHeight(point));

        int hitCount = Physics.RaycastNonAlloc(point, Vector3.down, hits, 150f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hitCount; i++)
        {
            var hit = hits[i];
            if (hit.rigidbody || hit.normal.y < .45f || hit.point.y <= root.y) continue;
            root = hit.point;
            normal = hit.normal;
        }
        return root.y < point.y && !float.IsNegativeInfinity(root.y);
    }

    void InitializeBuffers()
    {
        ReleaseBuffers();
        poses = new ComputeBuffer(blades.Length, 64);
        remaining = new ComputeBuffer(1, 4);
        occupancy = new ComputeBuffer(1, 4);
        hidden = new ComputeBuffer(blades.Length / 32, 4);
        scorch = new ComputeBuffer(1, 4);
        remaining.SetData(new[] { 1f });
        occupancy.SetData(new uint[] { 65535 });
        hidden.SetData(new uint[blades.Length / 32]);
        scorch.SetData(new uint[] { 0 });
        properties = new MaterialPropertyBlock();
        properties.SetBuffer("_OriginalStraws", poses);
        properties.SetBuffer("_HayCellRemaining", remaining);
        properties.SetBuffer("_HayCellVerticalOccupancy", occupancy);
        properties.SetBuffer("_HayHiddenStrands", hidden);
        properties.SetBuffer("_HayScorchedSlices", scorch);
        properties.SetFloat("_HayScorchEnabled", 0);
        properties.SetFloat("_HaySettleEnabled", 0);
    }

    void OnDestroy() => ReleaseBuffers();

    void ReleaseBuffers()
    {
        poses?.Release();
        remaining?.Release();
        occupancy?.Release();
        hidden?.Release();
        scorch?.Release();
    }
}
