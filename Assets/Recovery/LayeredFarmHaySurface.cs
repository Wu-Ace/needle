using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

// The draw mesh follows the dome's replicated visual occupancy, including air gaps.
internal sealed class LayeredFarmHaySurface : MonoBehaviour
{
    private const int AnglesPerSector = 8;
    private const int SliceCount = 16;
    private static readonly int BaseColor = Shader.PropertyToID("_HayBaseColor");
    private static readonly int TipColor = Shader.PropertyToID("_HayTipColor");
    private static readonly int DarkColor = Shader.PropertyToID("_HayDarkColor");
    private static readonly int StrawDimensions = Shader.PropertyToID("_PhysHayStraw");

    private HayDomeRenderer dome;
    private Material material;
    private HayDomeLayout layout;
    private Mesh[] surfaces;
    private ushort[] masks;
    private float[] heights;
    private bool[] dirty;
    private int nextSector;
    private uint observedVersion;
    private bool initialized;
    private Vector3[] corners;
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<int> triangles = new List<int>();

    internal static bool TryDraw(HayDomeRenderer dome)
    {
        var farm = HaystackDirector.ActiveLocalDirector;
        if (!farm || !farm.FarmTasksActive || farm.UsesPhysicsPile ||
            farm.gameObject.scene != dome.gameObject.scene || dome.PileMode != SearchPileMode.NeedleInHay ||
            dome.Layout.HasMultiplePiles || dome.CellCount <= 0)
            return false;
        if (!dome.TryGetComponent(out LayeredFarmHaySurface surface))
        {
            surface = dome.gameObject.AddComponent<LayeredFarmHaySurface>();
            surface.dome = dome;
        }
        return surface.Draw(farm.PhysicsStrawLook);
    }

    private bool Draw(PhysicsHayStraws.Look look)
    {
        if (!material)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (!shader || !shader.isSupported) return false;
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }

        var current = dome.Layout;
        if (surfaces == null || current.cellGrid != layout.cellGrid || current.seed != layout.seed ||
            current.distributionVersion != layout.distributionVersion ||
            current.radius != layout.radius || current.height != layout.height)
            Configure(current);
        layout = current;

        if (!initialized || observedVersion != dome.MeshPileStateVersion)
        {
            observedVersion = dome.MeshPileStateVersion;
            int width = layout.cellGrid.x;
            for (int cell = 0; cell < masks.Length; cell++)
            {
                ushort mask = dome.GetCellVerticalOccupancy(cell);
                float height = dome.GetCellRemaining01(cell);
                if (height == heights[cell] && mask == masks[cell]) continue;
                heights[cell] = height;
                masks[cell] = mask;
                int angle = cell % width;
                dirty[angle / AnglesPerSector] = true;
                dirty[((angle + width - 1) % width) / AnglesPerSector] = true;
                dirty[((angle + 1) % width) / AnglesPerSector] = true;
            }
        }

        material.color = Color.Lerp(dome.DarkColor, dome.BaseColor, .55f);
        var settings = new RenderParams(material)
        {
            layer = gameObject.layer,
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = false,
            lightProbeUsage = LightProbeUsage.Off
        };
        var transform = Matrix4x4.TRS(layout.center, Quaternion.identity, Vector3.one);
        // Keep drawing the previous meshes until their replacements are ready.
        double deadline = Time.realtimeSinceStartupAsDouble + .0015;
        for (int checkedCount = 0; checkedCount < surfaces.Length; checkedCount++)
        {
            int sector = nextSector;
            nextSector = (nextSector + 1) % surfaces.Length;
            if (!dirty[sector]) continue;
            Rebuild(sector);
            if (initialized && Time.realtimeSinceStartupAsDouble >= deadline) break;
        }
        initialized = true;
        for (int sector = 0; sector < surfaces.Length; sector++)
        {

            if (surfaces[sector].vertexCount > 0)
                Graphics.RenderMesh(in settings, surfaces[sector], 0, transform);
        }
        return true;
    }

    private void Configure(HayDomeLayout current)
    {
        ReleaseMeshes();
        layout = current;
        int width = layout.cellGrid.x;
        int rings = layout.cellGrid.y;
        masks = new ushort[width * rings];
        heights = new float[masks.Length];
        corners = new Vector3[width * (rings + 1)];
        for (int ring = 0; ring <= rings; ring++)
        {
            float r = layout.RadiusAtRing(ring / (float)rings);
            float y = layout.height * Mathf.Sqrt(Mathf.Max(0, 1 - r * r));
            for (int angle = 0; angle < width; angle++)
            {
                float radians = angle * (2f * Mathf.PI / width);
                corners[ring * width + angle] = new Vector3(
                    Mathf.Cos(radians) * r * layout.radius, y, Mathf.Sin(radians) * r * layout.radius);
            }
        }
        surfaces = new Mesh[(width + AnglesPerSector - 1) / AnglesPerSector];
        dirty = new bool[surfaces.Length];
        Array.Fill(dirty, true);
        for (int i = 0; i < surfaces.Length; i++)
        {
            surfaces[i] = new Mesh { name = $"Visible layered hay {i}", hideFlags = HideFlags.HideAndDontSave };
            surfaces[i].MarkDynamic();
        }
    }

    private void Rebuild(int sector)
    {
        vertices.Clear();
        triangles.Clear();
        int width = layout.cellGrid.x;
        int rings = layout.cellGrid.y;
        int lastAngle = Mathf.Min(width, (sector + 1) * AnglesPerSector);
        for (int ring = 0; ring < rings; ring++)
        {
            for (int angle = sector * AnglesPerSector; angle < lastAngle; angle++)
            {
                int next = (angle + 1) % width;
                int previous = (angle + width - 1) % width;
                int cell = ring * width + angle;
                if (masks[cell] == 0 || heights[cell] <= 0f) continue;
                int a = cell;
                int b = ring * width + next;
                int c = b + width;
                int d = a + width;
                // An intact column surrounded by intact columns exposes only its top.
                // Most cells in a rebuilt sector are still in this state during a sweep.
                if (Full(cell) && Full(ring * width + previous) && Full(b) &&
                    Full(cell - width) && Full(cell + width))
                {
                    Face(d, c, b, a, 1f);
                    continue;
                }
                for (int slice = 0; slice < SliceCount; slice++)
                {
                    float bottom = slice / (float)SliceCount;
                    float top = SliceTop(cell, slice);
                    if (top <= bottom) continue;
                    if (slice > 0 && SliceTop(cell, slice - 1) < bottom - .0001f)
                        Face(a, b, c, d, bottom);
                    if (slice == SliceCount - 1 || top < (slice + 1f) / SliceCount ||
                        SliceTop(cell, slice + 1) <= top)
                        Face(d, c, b, a, top);

                    Wall(a, d, ring * width + previous);
                    Wall(c, b, ring * width + next);
                    Wall(b, a, cell - width);
                    Wall(d, c, cell + width);

                    void Wall(int from, int to, int neighbor)
                    {
                        float exposedFrom = Mathf.Max(bottom, SliceTop(neighbor, slice));
                        if (top <= exposedFrom) return;
                        Quad(Corner(from, exposedFrom), Corner(to, exposedFrom),
                            Corner(to, top), Corner(from, top));
                    }
                }
            }
        }

        var surface = surfaces[sector];
        surface.Clear();
        surface.indexFormat = vertices.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16;
        surface.SetVertices(vertices);
        surface.SetTriangles(triangles, 0);
        var bounds = surface.bounds;
        bounds.Expand(1f);
        surface.bounds = bounds;
        dirty[sector] = false;
    }

    private bool Full(int cell) =>
        (uint)cell < (uint)masks.Length && masks[cell] == ushort.MaxValue && heights[cell] >= 1f;

    private float SliceTop(int cell, int slice)
    {
        if ((uint)cell >= (uint)masks.Length || (masks[cell] & (1 << slice)) == 0) return 0f;
        return Mathf.Min(heights[cell], (slice + 1f) / SliceCount);
    }

    private Vector3 Corner(int corner, float height)
    {
        var position = corners[corner];
        position.y *= height;
        return position;
    }

    private void Face(int a, int b, int c, int d, float height) =>
        Quad(Corner(a, height), Corner(b, height), Corner(c, height), Corner(d, height));

    private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        Triangle(a, b, c, 0);
        Triangle(a, c, d, 0);
    }

    private void Triangle(Vector3 a, Vector3 b, Vector3 c, int depth)
    {
        float areaSquared = Vector3.Cross(b - a, c - a).sqrMagnitude;
        if (areaSquared <= 1e-8f) return;
        int index = vertices.Count;
        triangles.Add(index);
        triangles.Add(index + 1);
        triangles.Add(index + 2);
        vertices.Add(a);
        vertices.Add(b);
        vertices.Add(c);
    }

    private void OnDestroy()
    {
        ReleaseMeshes();
        if (material) Destroy(material);
    }

    private void ReleaseMeshes()
    {
        if (surfaces == null) return;
        foreach (var surface in surfaces)
            if (surface) Destroy(surface);
    }
}
