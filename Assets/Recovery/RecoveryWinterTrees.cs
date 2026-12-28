using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

public static class RecoveryWinterTrees
{
    static readonly Dictionary<(Mesh, int), Mesh> meshes = new Dictionary<(Mesh, int), Mesh>();
    static readonly Dictionary<Material, Material> materialsBySource = new Dictionary<Material, Material>();
    static readonly Dictionary<Texture, Texture2D> atlases = new Dictionary<Texture, Texture2D>();

    static readonly Dictionary<Material, Material> natureMaterials = new Dictionary<Material, Material>();

    internal static Material NatureMaterial(Material source)
    {
        if (!source || !source.shader) return source;
        string shaderName = source.shader.name;
        bool leaves = shaderName == "BK/VegetationLeaves";
        bool trunk = shaderName == "BK/VegetationTrunk";
        if (!leaves && !trunk && shaderName != "Workspace/Supplier Nature Surface") return source;
        if (natureMaterials.TryGetValue(source, out var cached) && cached) return cached;
        var shader = RecoveryArt.ToonSurfaceShader;
        if (!shader || !shader.isSupported) shader = RecoveryShaderMigration.SurfaceShader;
        if (!shader) return source;

        var material = new Material(shader) { name = source.name + " (nature surface)", enableInstancing = true };
        string map = leaves ? "_Diffuse" : trunk ? "_MainTex" : "_BaseMap";
        var color = source.GetColor(leaves ? "_MainColor" : trunk ? "_Color" : "_BaseColor");
        if (trunk) color *= new Color(.68f, .52f, .39f);
        color.a = 1f;
        material.SetColor("_BaseColor", color);
        material.SetTexture("_BaseMap", source.GetTexture(map));
        material.SetTextureScale("_BaseMap", source.GetTextureScale(map));
        material.SetTextureOffset("_BaseMap", source.GetTextureOffset(map));
        if (material.HasProperty("_Cull")) material.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
        if (leaves)
        {
            var normal = source.GetTexture("_Normal");
            if (normal && material.HasProperty("_BumpMap") && material.HasProperty("_BumpScale"))
            {
                material.SetTexture("_BumpMap", normal);
                material.SetFloat("_BumpScale", source.GetFloat("_NormalPower"));
                material.EnableKeyword("_NORMALMAP");
            }
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.16f);
            if (material.HasProperty("_AlphaClip")) material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", source.GetFloat("_AlphaCutoff"));
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        }
        natureMaterials[source] = material;
        return material;
    }

    public static int VariantAt(Vector3 position)
    {
        // Mix local exposure with a smaller tree-to-tree variation.
        float exposure = Mathf.PerlinNoise(position.x * .041f + 37f, position.z * .041f + 19f);
        float local = Mathf.PerlinNoise(position.x * .43f + 12f, position.z * .43f + 53f);
        return Mathf.Clamp(Mathf.FloorToInt((exposure * .55f + local * .45f) * 8f) - 1, 0, 5);
    }

    public static bool TryCover(Mesh source, int variant, ref Material[] materials, out Mesh winterMesh)
    {
        winterMesh = source;
        if (!source || !source.isReadable || materials.Length != source.subMeshCount ||
            (source.name.IndexOf("Pine", StringComparison.OrdinalIgnoreCase) < 0 &&
             source.name.IndexOf("Fir", StringComparison.OrdinalIgnoreCase) < 0))
            return false;

        var key = (source, variant);
        if (!meshes.TryGetValue(key, out winterMesh) || (!ReferenceEquals(winterMesh, null) && !winterMesh))
        {
            winterMesh = MakeWinterMesh(source, variant);
            meshes[key] = winterMesh;
        }
        if (!winterMesh) return false;

        int slots = source.subMeshCount;
        var winterMaterials = new Material[slots * 2];
        Array.Copy(materials, winterMaterials, slots);
        for (int i = 0; i < slots; i++)
            winterMaterials[slots + i] = MaterialForSnow(materials[i]);
        materials = winterMaterials;
        return true;
    }

    static Material MaterialForSnow(Material source)
    {
        if (!source || !source.shader || !source.shader.isSupported ||
            source.shader.name == "BK/VegetationTrunk") return source;
        if (materialsBySource.TryGetValue(source, out var cached) && cached) return cached;

        var winter = new Material(source) { name = source.name + " (Winter canopy snow)" };
        // Use the foliage shader and all of its cutout settings. The recolored atlas
        // retains the source alpha channel, including the gaps on leaf cards.
        string map = source.HasProperty("_Diffuse") ? "_Diffuse" :
            source.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
        var sourceAtlas = source.HasProperty(map) ? source.GetTexture(map) : source.mainTexture;
        // On integrated graphics use the source cutout and tint. Avoid a render target,
        // synchronous GPU readback and another RGBA texture for every canopy mip.
        if (sourceAtlas && !NeedleInAHaystack.LiveStartupPolicy.LowMemory)
        {
            if (!atlases.TryGetValue(sourceAtlas, out var snowAtlas) || !snowAtlas)
            {
                snowAtlas = RecolorAtlas(sourceAtlas);
                atlases[sourceAtlas] = snowAtlas;
            }
            if (winter.HasProperty(map)) winter.SetTexture(map, snowAtlas);
            else winter.mainTexture = snowAtlas;
        }
        else
        {
            if (winter.HasProperty("_BaseColor")) winter.SetColor("_BaseColor", new Color(.86f, .92f, .96f));
            else if (winter.HasProperty("_Color")) winter.SetColor("_Color", new Color(.86f, .92f, .96f));
        }
        if (winter.HasProperty("_MainColor")) winter.SetColor("_MainColor", RecoveryWinterPalette.RicherMaterials ? new Color(.72f, 1f, .87f) : new Color(.94f, .98f, 1f));
        if (winter.HasProperty("_GradientColor")) winter.SetColor("_GradientColor", RecoveryWinterPalette.RicherMaterials ? new Color(.49f, .88f, .72f) : new Color(.78f, .87f, .94f));
        // Dim the winter canopy while preserving the cutout alpha.
        foreach (string property in new[] { "_MainColor", "_GradientColor", "_BaseColor", "_Color" })
        {
            if (!winter.HasProperty(property)) continue;
            Color tint = winter.GetColor(property);
            winter.SetColor(property, new Color(tint.r * .7f, tint.g * .7f, tint.b * .7f, tint.a));
        }
        if (winter.HasProperty("_ColorVariationPower")) winter.SetFloat("_ColorVariationPower", 0f);
        materialsBySource[source] = winter;
        Debug.Log($"[WinterTrees] {source.name}: preserve {source.shader.name} and mask atlas {sourceAtlas?.name}");
        return winter;
    }

    static Texture2D RecolorAtlas(Texture source)
    {
        var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, true)
        {
            name = source.name + " (snow, original alpha)",
            wrapMode = source.wrapMode,
            filterMode = source.filterMode,
            anisoLevel = source.anisoLevel
        };
        // Sample the imported atlas at each mip so snow retains its cutout coverage at distance.
        var previous = RenderTexture.active;
        for (int mip = 0; mip < copy.mipmapCount; mip++)
        {
            int width = Mathf.Max(1, source.width >> mip);
            int height = Mathf.Max(1, source.height >> mip);
            var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var sample = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                sample.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                var pixels = sample.GetPixels32();
                for (int i = 0; i < pixels.Length; i++)
                {
                    var pixel = pixels[i];
                    int light = (pixel.r * 54 + pixel.g * 183 + pixel.b * 19) / 256;
                    byte shade = (byte)(143 + light * 106 / 255);
                    pixels[i] = new Color32(shade, (byte)(shade + 3), (byte)(shade + 6), pixel.a);
                }
                copy.SetPixels32(pixels, mip);
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(sample);
            }
        }
        copy.Apply(false, true);
        return copy;
    }

    static Mesh MakeWinterMesh(Mesh source, int variant)
    {
        var vertices = source.vertices;
        var bounds = source.bounds;
        float treeHeight = Mathf.Max(.001f, bounds.size.y);
        float threshold = Mathf.Lerp(.72f, .29f, variant / 5f);
        float patchSeed = 7.37f + variant * 13.71f;
        int slots = source.subMeshCount;
        var surfaces = new List<int>[slots * 2];
        int snowCount = 0;
        for (int slot = 0; slot < slots; slot++)
        {
            if (source.GetTopology(slot) != MeshTopology.Triangles) return null;
            var indices = source.GetTriangles(slot);
            var original = surfaces[slot] = new List<int>(indices.Length);
            var snow = surfaces[slots + slot] = new List<int>();
            for (int i = 0; i < indices.Length; i += 3)
            {
                int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                var normal = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]).normalized;
                float height = (vertices[a].y + vertices[b].y + vertices[c].y) / 3f;
                var center = (vertices[a] + vertices[b] + vertices[c]) / 3f - bounds.center;
                float h = (height - bounds.min.y) / treeHeight;
                // Neighboring polygons get similar values, so whole branch patches
                // differ across variants while all retain the same leaf cutouts.
                float patch = Mathf.PerlinNoise(patchSeed + center.x * 11f / treeHeight + h * 4f,
                    patchSeed * .61f + center.z * 11f / treeHeight - h * 8f);
                float coverage = .23f * h + .24f * normal.y + .53f * patch;
                var surface = h > .24f && normal.y > .16f && coverage > threshold ? snow : original;
                surface.Add(a);
                surface.Add(b);
                surface.Add(c);
            }
            snowCount += snow.Count;
        }
        if (snowCount == 0) return null;

        var mesh = new Mesh
        {
            indexFormat = source.indexFormat,
            vertices = vertices,
            normals = source.normals,
            tangents = source.tangents,
            uv = source.uv,
            colors32 = source.colors32,
            bounds = bounds
        };
        mesh.name = source.name + " (snow on canopy)";
        mesh.subMeshCount = surfaces.Length;
        for (int i = 0; i < surfaces.Length; i++)
            mesh.SetTriangles(surfaces[i], i, false);
        mesh.RecalculateBounds();
        return mesh;
    }
}
