using System.Collections.Generic;
using System.Runtime.InteropServices;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class RecoverySettledHayRain : MonoBehaviour
{
    const int TileSize = 96;
    const int PageSize = 256;

    [StructLayout(LayoutKind.Sequential)]
    struct Strand
    {
        public Vector4 RootLength, DirectionWidth, Color;
        public uint Cell, Index;
        public float Height, Ordinal;
        public Vector3 Root => new Vector3(RootLength.x, RootLength.y, RootLength.z);
        public Vector3 Direction => new Vector3(DirectionWidth.x, DirectionWidth.y, DirectionWidth.z);
    }

    sealed class Page
    {
        public readonly List<Strand> Strands = new List<Strand>(32);
        public readonly List<Matrix4x4> Clusters = new List<Matrix4x4>();
        public ComputeBuffer Poses;
        public RenderParams Draw;
        public int Uploaded;
        public int Dead;
        public Bounds Bounds;
        public bool HasBounds;
    }

    readonly Dictionary<Vector2Int, List<Page>> tiles = new Dictionary<Vector2Int, List<Page>>();
    readonly System.Random random = new System.Random();
    ComputeBuffer remaining, occupied, hidden, scorch;
    HaystackDirector pile;
    HayHeightfield heap;
    internal int Count { get; private set; }
    internal Vector3 GroundSample { get; private set; }

    public static RecoverySettledHayRain Get(HaystackDirector director)
    {
        if (!director || !director.CanDepositHayRain || director.PhysicsHay == null || !RecoveryShaderMigration.ProceduralStrawMaterial) return null;
        var bed = director.GetComponent<RecoverySettledHayRain>();
        if (!bed) bed = director.gameObject.AddComponent<RecoverySettledHayRain>();
        bed.pile = director;
        if (!ReferenceEquals(bed.heap, director.PhysicsHay)) bed.ReleasePages();
        bed.heap = director.PhysicsHay;
        return bed;
    }

    static Vector2Int Key(Vector3 position) => new Vector2Int(
        Mathf.FloorToInt(position.x / TileSize), Mathf.FloorToInt(position.z / TileSize));

    Mesh litter;
    Material litterInk;
    void PrepareLitter()
    {
        // A low fan of overlapping, uneven straw blades reads as a patch at field distance.
        var rng=new System.Random(2726);
        var vertices=new List<Vector3>();var triangles=new List<int>();
        for(int i=0;i<14;i++){
            float a=(float)rng.NextDouble()*Mathf.PI*2;
            var centre=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*Mathf.Sqrt((float)rng.NextDouble())*1.10f;
            float yaw=(float)rng.NextDouble()*2.2f-1.1f;
            var axis=new Vector3(Mathf.Cos(yaw),0,Mathf.Sin(yaw));
            var half=axis*(.40f+.55f*(float)rng.NextDouble());
            var width=Vector3.Cross(axis,Vector3.up)*(.055f+.095f*(float)rng.NextDouble());
            int k=vertices.Count;
            vertices.Add(centre-half);vertices.Add(centre-width+Vector3.up*.037f);
            vertices.Add(centre+half);vertices.Add(centre+width);
            triangles.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
        }
        litter=new Mesh{name="Scattered golden straw"};litter.SetVertices(vertices);litter.SetTriangles(triangles,0);
        litterInk=new Material(Shader.Find("Universal Render Pipeline/Unlit")??Shader.Find("Unlit/Color"));
        litterInk.color=new Color(.84f,.59f,.22f);litterInk.enableInstancing=true;
        if(litterInk.HasProperty("_Cull"))litterInk.SetFloat("_Cull",0);
    }

    public void Land(Vector3 point, float angle, Color color, Vector3 normal=default)
    {
        if (pile.IsPileResetting || !ReferenceEquals(heap, pile.PhysicsHay)) return;
        // The physical heap supplies its own surface strands as it grows and is excavated.
        if (heap.HayDepth(point) > .03f) return;
        var key = Key(point);
        if (!tiles.TryGetValue(key, out var pages)) tiles.Add(key, pages = new List<Page>());
        if (pages.Count == 0 || pages[pages.Count - 1].Strands.Count == PageSize) pages.Add(new Page());
        var page = pages[pages.Count - 1];
        var look = pile.PhysicsStrawLook;
        angle *= Mathf.Deg2Rad;
        var direction = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
        float length = Mathf.Lerp(look.Parameters.x, look.Parameters.y, Mathf.Repeat(angle, 1f));
        length=Mathf.Max(.48f,length*1.45f);
        point.y += .045f;
        if (GroundSample == default && Vector3.Distance(point, pile.DomeCenterWorld) > pile.DomeRadius + 4f)
            GroundSample = point;
        var root = point - direction * (length * .5f);
        if (QualitySettings.activeColorSpace == ColorSpace.Linear) color = color.linear;
        page.Strands.Add(new Strand
        {
            RootLength = new Vector4(root.x, root.y, root.z, length),
            DirectionWidth = new Vector4(direction.x, direction.y, direction.z, Mathf.Max(.035f, look.Parameters.z*1.5f)),
            Color = color,
            Index = (uint)page.Strands.Count
        });
        float distance=Vector2.Distance(new Vector2(point.x,point.z),new Vector2(pile.DomeCenterWorld.x,pile.DomeCenterWorld.z));
        float size=Mathf.Lerp(1.05f,3.6f,Mathf.InverseLerp(28f,120f,distance))*(.78f+.44f*Mathf.Repeat(angle,1));
        var alignment=Quaternion.FromToRotation(Vector3.up,normal.sqrMagnitude>.5f?normal:Vector3.up);
        page.Clusters.Add(Matrix4x4.TRS(point,alignment*Quaternion.Euler(0,angle*Mathf.Rad2Deg,0),Vector3.one*size));
        // Enclose both the strand and the complete rotated litter fan, including blade width.
        var extent = Vector3.one * (length + size * 3f + 1f);
        var bounds = new Bounds(point, extent * 2f);
        if (!page.HasBounds) { page.Bounds = bounds; page.HasBounds = true; }
        else page.Bounds.Encapsulate(bounds);
        if (page.Poses != null) page.Draw.worldBounds = page.Bounds;
        Count++;
    }

    internal bool TryGrab(PhysicsPlayerController player, HandSide hand, Ray ray, float range)
    {
        if (!pile.CanDepositHayRain || !ReferenceEquals(heap, pile.PhysicsHay)) return false;
        var holder = player.GetComponent<HandheldItemController>();
        if (!holder || holder.GetHeldItem(hand) != null) return false;
        if (Physics.Raycast(ray, out var hit, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            range = Mathf.Min(range, hit.distance + .03f);

        Page best = null;
        int index = -1;
        float bestDistance = .075f * .075f;
        var min = Key(Vector3.Min(ray.origin, ray.GetPoint(range)) - Vector3.one * .2f);
        var max = Key(Vector3.Max(ray.origin, ray.GetPoint(range)) + Vector3.one * .2f);
        for (int x = min.x; x <= max.x; x++)
            for (int z = min.y; z <= max.y; z++)
            {
                if (!tiles.TryGetValue(new Vector2Int(x, z), out var pages)) continue;
                foreach (var page in pages)
                    for (int i = 0; i < page.Strands.Count; i++)
                    {
                        var strand = page.Strands[i];
                        if (strand.RootLength.w <= 0f) continue;
                        var midpoint = strand.Root + strand.Direction * (strand.RootLength.w * .5f);
                        float distance = Vector3.Dot(midpoint - ray.origin, ray.direction);
                        if (distance < 0f || distance > range) continue;
                        var projected = ray.GetPoint(distance);
                        float along = Mathf.Clamp(Vector3.Dot(projected - strand.Root, strand.Direction), 0f, strand.RootLength.w);
                        float error = (strand.Root + strand.Direction * along - projected).sqrMagnitude;
                        if (error >= bestDistance) continue;
                        best = page;
                        index = i;
                        bestDistance = error;
                    }
            }
        if (best == null) return false;
        var selected = best.Strands[index];
        var pickup = pile.SpawnHayRainStrandServer(selected.Root + selected.Direction * (selected.RootLength.w * .5f),
            random, fallFromSky: false);
        if (!pickup) return false;
        if (!pickup.TryPickupDirectlyFromDomeServer(holder, hand, out _))
        {
            // The newly activated straw remains available as an ordinary world pickup.
            pickup.WakeForToolServer(Vector3.zero, Vector3.zero);
        }
        selected.RootLength.w = 0f;
        best.Strands[index] = selected;
        best.Clusters[index]=Matrix4x4.Scale(Vector3.zero);
        best.Dead++;
        if (index < best.Uploaded) best.Poses.SetData(best.Strands, index, index, 1);
        Count--;
        return true;
    }

    void LateUpdate()
    {
        if (!pile) return;
        if (pile.IsPileResetting || !ReferenceEquals(heap, pile.PhysicsHay))
        {
            ReleasePages();
            heap = pile.PhysicsHay;
            return;
        }
        if (Count == 0) { ReleasePages(); return; }
        if (!litter) PrepareLitter();
        if (remaining == null)
        {
            remaining = Buffer(new[] { 1f });
            occupied = Buffer(new uint[] { 65535 });
            hidden = Buffer(new uint[PageSize / 32]);
            scorch = Buffer(new uint[1]);
        }

        int compactBudget = 2;
        foreach (var pages in tiles.Values)
            for (int p = pages.Count - 1; p >= 0; p--)
            {
                var page = pages[p];
                if (page.Dead == page.Strands.Count) {
                    page.Poses?.Release(); pages.RemoveAt(p); continue;
                }
                if (page.Dead >= PageSize / 4 && compactBudget > 0) {
                    Compact(page); compactBudget--;
                }
                if (page.Poses == null || page.Poses.count < page.Strands.Count)
                {
                    page.Poses?.Release();
                    Initialize(page);
                    page.Uploaded = 0;
                }
                if (page.Uploaded < page.Strands.Count)
                {
                    page.Poses.SetData(page.Strands, page.Uploaded, page.Uploaded, page.Strands.Count - page.Uploaded);
                    page.Uploaded = page.Strands.Count;
                }
                Graphics.RenderPrimitives(page.Draw, MeshTopology.Triangles, 6, page.Uploaded);
                var draw=new RenderParams(litterInk){worldBounds=page.Draw.worldBounds,shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false};
                Graphics.RenderMeshInstanced(draw,litter,0,page.Clusters);
            }
    }

    static void Compact(Page page)
    {
        int write = 0;
        for (int read = 0; read < page.Strands.Count; read++) {
            var strand = page.Strands[read];
            if (strand.RootLength.w <= 0f) continue;
            // Preserve the original shader identity as well as position/color.
            page.Strands[write] = strand;
            page.Clusters[write] = page.Clusters[read];
            write++;
        }
        page.Strands.RemoveRange(write, page.Strands.Count - write);
        page.Clusters.RemoveRange(write, page.Clusters.Count - write);
        page.Dead = 0;
        page.Uploaded = 0;
        // The existing bounds remain conservative after removing entries.
    }

    void Initialize(Page page)
    {
        page.Poses = new ComputeBuffer(Mathf.NextPowerOfTwo(Mathf.Max(32, page.Strands.Count)), 64);
        var properties = new MaterialPropertyBlock();
        properties.SetBuffer("_OriginalStraws", page.Poses);
        properties.SetBuffer("_HayCellRemaining", remaining);
        properties.SetBuffer("_HayCellVerticalOccupancy", occupied);
        properties.SetBuffer("_HayHiddenStrands", hidden);
        properties.SetBuffer("_HayScorchedSlices", scorch);
        var key = Key(page.Strands[0].Root);
        page.Draw = new RenderParams(RecoveryShaderMigration.ProceduralStrawMaterial)
        {
            worldBounds = page.Bounds,
            matProps = properties,
            shadowCastingMode = ShadowCastingMode.Off
        };
    }

    static ComputeBuffer Buffer<T>(T[] values) where T : struct
    {
        var buffer = new ComputeBuffer(values.Length, 4);
        buffer.SetData(values);
        return buffer;
    }

    void ReleasePages()
    {
        foreach (var pages in tiles.Values)
            foreach (var page in pages) page.Poses?.Release();
        tiles.Clear();
        Count = 0;
        GroundSample = default;
    }

    void OnDestroy()
    {
        ReleasePages();
        Destroy(litter);Destroy(litterInk);
        remaining?.Release();
        occupied?.Release();
        hidden?.Release();
        scorch?.Release();
    }
}
