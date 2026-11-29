using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

// Reuses the physics renderer's exact vertex IDs, buffers and shader. Only its
// colour uniforms differ, so selected blades keep their original geometry.
public sealed class RecoveryHayLetterDraw : MonoBehaviour
{
    sealed class Batch
    {
        public GraphicsBuffer Indices, Chunk;
        public int Count;
        public float Updated = -1;
        public int Revision = -1;
    }
    readonly List<int> indices = new List<int>();
    readonly bool[] scorchedCells = new bool[1024];
    readonly List<RecoveryEngravingMark> chunkNames = new List<RecoveryEngravingMark>();

    bool SelectChunkNames(HayHeightfield heap, int x, int z)
    {
        chunkNames.Clear();
        const float half = 16f * HayHeightfield.CellSize;
        var center = heap.Origin + new Vector3(x*HayHeightfield.CellSize+half,0,z*HayHeightfield.CellSize+half);
        foreach(var mark in RecoveryEngravingMark.Active)
        {
            if (!mark || mark.HasSurfaceInk || !mark.Mask || mark.Scorched || mark.Progress <= 0 || mark.Height <= 0) continue;
            Vector3 delta=center-mark.Center;
            float lateral=Vector3.Dot(delta,mark.Right), depth=Vector3.Dot(delta,mark.Front);
            float across=half*(Mathf.Abs(mark.Right.x)+Mathf.Abs(mark.Right.z));
            float along=half*(Mathf.Abs(mark.Front.x)+Mathf.Abs(mark.Front.z));
            if(lateral+across < -mark.Width*.85f || lateral-across > mark.Width*(mark.Progress-.5f)+mark.Width*.35f ||
               depth+along<0 || depth-along>mark.Radius) continue;
            chunkNames.Add(mark);
        }
        return chunkNames.Count>0;
    }

    bool SelectScorchedCells(HayHeightfield heap, int chunkX, int chunkZ)
    {
        System.Array.Clear(scorchedCells, 0, scorchedCells.Length);
        bool any = false;
        foreach (var mark in RecoveryEngravingMark.Active)
        {
            if (!mark || !mark.Scorched) continue;
            Vector3 extent = Vector3.one * mark.Radius;
            heap.TryCellAt(mark.Center - extent, out int left, out int bottom);
            heap.TryCellAt(mark.Center + extent, out int right, out int top);
            left = Mathf.Max(left, chunkX);
            bottom = Mathf.Max(bottom, chunkZ);
            right = Mathf.Min(right, Mathf.Min(chunkX + 31, heap.Width - 1));
            top = Mathf.Min(top, Mathf.Min(chunkZ + 31, heap.Width - 1));
            for (int z = bottom; z <= top; z++)
            for (int x = left; x <= right; x++)
            {
                int cell = (z - chunkZ) * 32 + x - chunkX;
                if (scorchedCells[cell]) continue;
                Vector3 point = heap.CellCenter(x, z);
                point.y = heap.SurfaceHeight(point);
                if (!mark.Contains(point)) continue;
                scorchedCells[cell] = true;
                any = true;
            }
        }
        return any;
    }
    readonly Dictionary<int, Batch> batches = new Dictionary<int, Batch>();
    readonly Dictionary<Material, Material> materials = new Dictionary<Material, Material>();
    public void Draw(HayHeightfield heap, Camera camera, Material source, MaterialPropertyBlock properties, GraphicsBuffer originalChunks, int slots, List<uint> chunks, Bounds bounds)
    {
        if (RecoveryEngravingMark.Active.Exists(m => m && !m.HasSurfaceInk && !m.Scorched))
            DrawMarks(heap,camera,source,properties,originalChunks,slots,chunks,bounds,false);
        if (RecoveryEngravingMark.Active.Exists(m => m && m.Scorched))
            DrawMarks(heap,camera,source,properties,originalChunks,slots,chunks,bounds,true);

    }
    void DrawMarks(HayHeightfield heap, Camera camera, Material source, MaterialPropertyBlock properties, GraphicsBuffer originalChunks, int slots, List<uint> chunks, Bounds bounds, bool scorch)
    {
        if (RecoveryEngravingMark.Active.Count == 0) return;
        var cache = materials;
        if (!cache.TryGetValue(source, out var material))
        {
            material = new Material(source) { name = "Nickname coloured original grass", renderQueue = source.renderQueue + 1 };
            cache.Add(source, material);
        }
        Color originalBase=properties.GetColor("_HayBaseColor"), originalTip=properties.GetColor("_HayTipColor"), originalDark=properties.GetColor("_HayDarkColor");
        try
        {
        properties.SetColor("_HayBaseColor", scorch ? new Color(.29f,.18f,.11f) : new Color(.10f, .065f, .025f));
        properties.SetColor("_HayTipColor", scorch ? new Color(.48f,.33f,.20f) : new Color(.19f, .13f, .05f));
        properties.SetColor("_HayDarkColor", scorch ? new Color(.16f,.10f,.07f) : new Color(.045f, .025f, .012f));
        foreach (uint chunk in chunks)
        {
            int chunkX = (int)chunk % heap.ChunksPerSide * 32;
            int chunkZ = (int)chunk / heap.ChunksPerSide * 32;
            if (!scorch && !SelectChunkNames(heap,chunkX,chunkZ)) continue;
            int key = (int)chunk * 32 + slots;
            if (scorch) key = ~key;
            if (!batches.TryGetValue(key, out var batch)) { batch = new Batch(); batches.Add(key, batch); }
            if (batch.Revision != RecoveryEngravingMark.Revision || Time.unscaledTime - batch.Updated > (scorch ? .2f : .065f))
            {
                indices.Clear();
                bool populated = !scorch || SelectScorchedCells(heap, chunkX, chunkZ);
                for (int cell = 0; populated && cell < 1024; cell++)
                {
                    int x = chunkX + cell % 32, z = chunkZ + cell / 32;
                    if (scorch && !scorchedCells[cell]) continue;
                    if (!scorch) {
                    Vector3 point = heap.CellCenter(x, z);
                    point.y += heap.HeightAt(x,z);
                    bool selected = false;
                    foreach (var mark in chunkNames)
                        if (mark.Contains(point)) { selected = true; break; }
                    if (!selected) continue;
                    }
                    int count = Mathf.Max(1, slots) * 6;
                    for (int first = 0; first < count; first += 6)
                    {
                        uint seed = (uint)(x * 73856093 ^ z * 19349663 ^ first / 6 * 83492791);
                        // Zero slots draws the continuous pile surface. Only individual blades retain gold.
                        if (scorch && slots > 0 && seed % 5u == 0) continue;
                        for (int v = 0; v < 6; v++) indices.Add(cell * count + first + v);
                    }
                }

                batch.Count = indices.Count;
                if (indices.Count > 0)
                {
                    if (batch.Indices == null || batch.Indices.count < indices.Count)
                    {
                        batch.Indices?.Release();
                        batch.Indices = new GraphicsBuffer(GraphicsBuffer.Target.Index, Mathf.NextPowerOfTwo(indices.Count), sizeof(int));
                    }
                    batch.Indices.SetData(indices);
                    if (batch.Chunk == null) { batch.Chunk = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, sizeof(uint)); batch.Chunk.SetData(new[] { chunk }); }
                }
                batch.Updated = Time.unscaledTime;
                batch.Revision = RecoveryEngravingMark.Revision;
            }
            if (batch.Count == 0) continue;
            properties.SetBuffer("_PhysHayChunks", batch.Chunk);
            var draw = new RenderParams(material) { camera = camera, worldBounds = bounds, matProps = properties, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, layer = gameObject.layer };
            Graphics.RenderPrimitivesIndexed(draw, MeshTopology.Triangles, batch.Indices, batch.Count);
        }
        }
        finally
        {
            properties.SetColor("_HayBaseColor", originalBase);
            properties.SetColor("_HayTipColor", originalTip);
            properties.SetColor("_HayDarkColor", originalDark);
            properties.SetBuffer("_PhysHayChunks", originalChunks);
        }
    }
    void OnDestroy()
    {
        foreach (var batch in batches.Values) { batch.Indices?.Release(); batch.Chunk?.Release(); }
        foreach (var material in materials.Values) if (material) Destroy(material);
    }
}




