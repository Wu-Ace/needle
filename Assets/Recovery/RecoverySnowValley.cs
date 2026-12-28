using System.Collections.Generic;
using UnityEngine;

internal static class RecoverySnowValley
{
    // The opening is framed from the snowy path east of the pond.
    internal static readonly Vector3 ViewPosition = new Vector3(-25f, 8.5f, 0f);
    private const float ValleyX = -29f;

    private static readonly Vector2 WoodlandCenter = new Vector2(-14f, -27.8f);
    private static readonly (Vector2 Direction, float Start, float End, float Width, float Bend)[] WoodlandOpenings =
    {
        Opening(53f,  44f, 116f, 11f, -6f),
        Opening(109f, 48f, 132f, 21f, 11f),
        Opening(169f, 38f, 110f, 14f, -9f),
        Opening(221f, 45f, 121f, 19f,  8f),
        Opening(279f, 41f, 126f, 13f, -7f),
        Opening(319f, 53f, 129f, 17f, 10f)
    };

    private static (Vector2 Direction, float Start, float End, float Width, float Bend) Opening(
        float angle, float start, float end, float width, float bend)
    {
        float radians = angle * Mathf.Deg2Rad;
        return (new Vector2(Mathf.Sin(radians), Mathf.Cos(radians)), start, end, width, bend);
    }

    internal static void Add(Terrain farm)
    {
        var shader = RecoveryArt.ToonSurfaceShader;
        if (!shader) return;

        // The authored winter farm uses clear air around the distant ridges.
        if (farm.gameObject.scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene())
            RenderSettings.fog = false;

        ShapeWoodland(farm);
        var valley = new GameObject("Snow valley backdrop");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(valley, farm.gameObject.scene);
        var needles = MakeMaterial(shader, "Dark spruce needles", new Color(.045f, .18f, .14f));

        AddDistantMountains(valley.transform);

        var random = new System.Random(607);
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < 36; i++)
            {
                float z = 49f + (i % 9) * 8.5f + (float)random.NextDouble() * 4f;
                float x = ValleyX + side * (18f + (i / 9) * 9f + (z - 49f) * .13f + (float)random.NextDouble() * 5f);
                var foot = new Vector3(x, 0f, z);
                if (!NeedleInAHaystack.TerrainSandService.TryGetTerrainHeight(foot, out float ground)) continue;
                foot.y = ground - .12f;
                float height = 5f + (float)random.NextDouble() * 6f;
                float rotation = (float)random.NextDouble() * Mathf.PI;
                if (PlaceWinterModel(valley.transform, true, i % 5 + 1, foot, rotation * Mathf.Rad2Deg, height))
                    continue;
                for (int tier = 0; tier < 3; tier++)
                {
                    float baseHeight = height * (.12f + tier * .23f);
                    float radius = height * (.21f - tier * .042f);
                    int apex = vertices.Count;
                    vertices.Add(foot + Vector3.up * (baseHeight + height * .43f));
                    for (int segment = 0; segment < 7; segment++)
                    {
                        float angle = rotation + segment * Mathf.PI * 2f / 7f;
                        vertices.Add(foot + new Vector3(Mathf.Cos(angle) * radius, baseHeight, Mathf.Sin(angle) * radius));
                        triangles.Add(apex);
                        triangles.Add(apex + 1 + (segment + 1) % 7);
                        triangles.Add(apex + 1 + segment);
                    }
                }
            }
        }

        var forest = new Mesh { name = "Valley spruce groves" };
        forest.SetVertices(vertices);
        forest.SetTriangles(triangles, 0);
        AddMesh(valley.transform, forest, Vector3.zero, needles);
        AddRockGroups(valley.transform);
    }

    private static void AddRockGroups(Transform parent)
    {
        var shader = Resources.Load<Shader>("SnowValley/SnowValleyRock");
        if (!shader) return;
        var material = new Material(shader) { name = "Kenney valley rocks - snow and slate" };
        var variants = new[]
        {
            Resources.Load<GameObject>("SnowValley/rock_largeA"),
            Resources.Load<GameObject>("SnowValley/rock_smallFlatA"),
            Resources.Load<GameObject>("SnowValley/rock_smallC"),
            Resources.Load<GameObject>("SnowValley/rock_tallC")
        };

        // The lower left ledge, the right-hand grove, and two smaller groups farther up the valley.
        var groups = new[]
        {
            new Vector3(-44f, 0f, 35f),
            new Vector3(-8f, 0f, 47f),
            new Vector3(-51f, 0f, 66f),
            new Vector3(-3f, 0f, 87f)
        };
        var offsets = new[] { Vector3.zero, new Vector3(-2.7f, 0f, 1.4f), new Vector3(2.6f, 0f, -.65f), new Vector3(-1.8f, 0f, 2.5f) };
        var widths = new[] { 4.6f, 2.4f, 1.35f, 2.9f };
        int placed = 0;
        for (int group = 0; group < groups.Length; group++)
        {
            float heading = 29f + group * 79f;
            Quaternion spread = Quaternion.Euler(0f, heading, 0f);
            for (int i = 0; i < variants.Length; i++)
            {
                if (i == 3 && group < 2) continue;
                Vector3 point = groups[group] + spread * offsets[i];
                if (!NeedleInAHaystack.TerrainSandService.TryGetTerrainHeight(point, out float height)) continue;
                point.y = height;
                if (PlaceWinterModel(parent, false, (group + i) % 5 + 1, point - Vector3.up * .10f,
                    heading + i * 48f, widths[i] * (1f + group * .12f)))
                {
                    placed++;
                    continue;
                }
                if (!variants[i]) continue;
                var model = Object.Instantiate(variants[i], point, Quaternion.Euler(0f, heading + i * 48f, 0f), parent);
                model.name = $"Snow valley rock {group + 1}-{i + 1}";
                var renderers = model.GetComponentsInChildren<MeshRenderer>();
                foreach (var renderer in renderers)
                {
                    var materials = renderer.sharedMaterials;
                    for (int index = 0; index < materials.Length; index++) materials[index] = material;
                    renderer.sharedMaterials = materials;
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }

                // Normalize FBX importer units without changing the authored rock proportions.
                if (renderers.Length == 0) continue;
                Bounds bounds = renderers[0].bounds;
                for (int r = 1; r < renderers.Length; r++) bounds.Encapsulate(renderers[r].bounds);
                float span = Mathf.Max(bounds.size.x, bounds.size.z);
                if (span <= .001f) continue;
                float scale = widths[i] * (1f + group * .12f) / span;
                float baseOffset = (bounds.min.y - point.y) * scale;
                model.transform.localScale *= scale;
                model.transform.position += Vector3.up * (-baseOffset - .10f);
                placed++;
            }
        }
        Debug.Log($"[SnowValley] Placed {placed} valley rocks.");
    }
    private static bool PlaceWinterModel(Transform parent, bool tree, int variant, Vector3 foot, float heading, float size)
    {
        var model = RecoveryWinterNature.Load(tree, variant);
        if (!model.Mesh) return false;
        var item = new GameObject(tree ? "Valley winter pine" : "Valley winter rock");
        item.transform.SetParent(parent, false);
        var bounds = model.Mesh.bounds;
        var rotation = Quaternion.Euler(0f, heading, 0f);
        float scale = size / Mathf.Max(.001f, tree ? bounds.size.y : Mathf.Max(bounds.size.x, bounds.size.z));
        var origin = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        item.transform.SetPositionAndRotation(foot - rotation * (origin * scale), rotation);
        item.transform.localScale = Vector3.one * scale;
        item.AddComponent<MeshFilter>().sharedMesh = model.Mesh;
        var renderer = item.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = model.Materials;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return true;
    }

    private static void ShapeWoodland(Terrain farm)
    {
        var movedByOpening = new int[WoodlandOpenings.Length + 1];
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            if (terrain.gameObject.scene != farm.gameObject.scene) continue;
            var data = terrain.terrainData;
            var trees = data.treeInstances;
            bool moved = false;
            for (int i = 0; i < trees.Length; i++)
            {
                Vector3 point = terrain.transform.TransformPoint(Vector3.Scale(trees[i].position, data.size));
                if (!TryMoveToWoodlandEdge(ref point, out int opening)) continue;
                Vector3 local = terrain.transform.InverseTransformPoint(point);
                float x = local.x / data.size.x;
                float z = local.z / data.size.z;
                if (x < 0f || x > 1f || z < 0f || z > 1f) continue;
                trees[i].position.x = x;
                trees[i].position.z = z;
                movedByOpening[opening]++;
                moved = true;
            }
            if (moved)
            {
                data.SetTreeInstances(trees, true);
                terrain.Flush();
            }
        }

        foreach (var root in farm.gameObject.scene.GetRootGameObjects())
        {
            Transform boundary = root.transform.Find("Natural Boundary");
            if (!boundary) continue;
            foreach (Transform tree in boundary)
            {
                if (!tree.name.Contains("Pine") && !tree.name.Contains("Fir")) continue;
                Vector3 point = tree.position;
                if (!TryMoveToWoodlandEdge(ref point, out int opening) ||
                    !NeedleInAHaystack.TerrainSandService.TryGetTerrainHeight(point, out float height)) continue;
                point.y = height;
                tree.position = point;
                movedByOpening[opening]++;
            }
        }

        Debug.Log($"[SnowValley] Trees regrouped by opening (valley first): {string.Join(", ", movedByOpening)}.");

        foreach (var foliage in Object.FindObjectsByType<NeedleInAHaystack.AuthoredTerrainFoliageBridge>(FindObjectsSortMode.None))
            if (foliage.gameObject.scene == farm.gameObject.scene) foliage.RebuildRuntimePresentation();
    }

    private static bool TryMoveToWoodlandEdge(ref Vector3 point, out int opening)
    {
        opening = 0;
        if (TryMoveToValleyEdge(ref point)) return true;

        var position = new Vector2(point.x, point.z);
        Vector2 offset = position - WoodlandCenter;
        for (int index = 0; index < WoodlandOpenings.Length; index++)
        {
            var clearing = WoodlandOpenings[index];
            float distance = Vector2.Dot(offset, clearing.Direction);
            if (distance <= clearing.Start || distance >= clearing.End) continue;

            float progress = Mathf.InverseLerp(clearing.Start, clearing.End, distance);
            float taper = Mathf.Sin(progress * Mathf.PI);
            float halfWidth = clearing.Width * taper;
            var across = new Vector2(-clearing.Direction.y, clearing.Direction.x);
            float bend = clearing.Bend * taper;
            float fromCenter = Vector2.Dot(offset, across) - bend;
            if (Mathf.Abs(fromCenter) >= halfWidth) continue;

            float side = fromCenter < 0f ? -1f : 1f;
            float shift = side * (halfWidth + Mathf.Abs(fromCenter) * .6f + 1.5f) - fromCenter;
            position += across * shift;
            point.x = position.x;
            point.z = position.y;
            opening = index + 1;
            return true;
        }
        return false;
    }

    private static bool TryMoveToValleyEdge(ref Vector3 point)
    {
        if (point.z < 24f || point.z > 155f) return false;
        float center = Mathf.Lerp(ViewPosition.x, ValleyX, point.z / 575f);
        float halfWidth = Mathf.Min(23f, 5f + point.z * .19f);
        float offset = point.x - center;
        if (Mathf.Abs(offset) >= halfWidth) return false;
        float side = offset < 0f ? -1f : 1f;
        point.x = center + side * (halfWidth + Mathf.Abs(offset) * .72f + 2f);
        return true;
    }
    private static Material MakeMaterial(Shader shader, string name, Color color)
    {
        var material = new Material(shader) { name = name, color = color };
        material.SetFloat("_Smoothness", 0.08f);
        return material;
    }

    private static void AddDistantMountains(Transform parent)
    {
        Transform backdrop = null;
        foreach (var root in parent.gameObject.scene.GetRootGameObjects())
        {
            if (root.name != "Distant 3D Mountain Backdrop") continue;
            backdrop = root.transform;
            break;
        }
        if (!backdrop) return;

        // Keep the center open at ground level and layer the original rocky models behind it.
        var peaks = new[]
        {
            (source: "Distant Mountain 06", x: -665f, z: 990f, height: 193f, top: 118f, yaw: -29f),
            (source: "Distant Mountain 04", x: -353f, z: 805f, height: 192f, top: 109f, yaw: 48f),
            (source: "Distant Mountain 05", x: -24f, z: 930f, height: 255f, top: 184f, yaw: -37f),
            (source: "Distant Mountain 03", x: 322f, z: 840f, height: 213f, top: 134f, yaw: 63f),
            (source: "Distant Mountain 02", x: 635f, z: 1080f, height: 200f, top: 125f, yaw: 21f)
        };

        foreach (var peak in peaks)
        {
            var source = backdrop.Find(peak.source);
            if (!source || !source.TryGetComponent<MeshFilter>(out var mesh) || !mesh.sharedMesh ||
                !source.TryGetComponent<MeshRenderer>(out var original) || original.bounds.size.y <= .001f) continue;

            var mountain = new GameObject("Valley ridge - " + peak.source);
            mountain.transform.SetParent(parent, false);
            mountain.transform.rotation = Quaternion.AngleAxis(peak.yaw, Vector3.up) * source.rotation;
            mountain.transform.localScale = source.lossyScale * (peak.height / original.bounds.size.y);
            mountain.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
            var renderer = mountain.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = original.sharedMaterials;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            Bounds bounds = renderer.bounds;
            mountain.transform.position += new Vector3(peak.x - bounds.center.x,
                peak.top - bounds.max.y, peak.z - bounds.center.z);
        }

        // Leave open sky to the east and southwest between the remaining mountain groups.
        foreach (Transform mountain in backdrop)
        {
            bool bordersOpening = mountain.name is
                "Distant Mountain 01" or "Distant Mountain 02" or "Distant Mountain 14" or
                "Distant Mountain 09" or "Distant Mountain 10" or "Distant Mountain 11" or
                "Middle Ridge 01" or "Middle Ridge 09" or "Middle Ridge 11";
            if (bordersOpening && mountain.TryGetComponent<MeshRenderer>(out var renderer))
                renderer.enabled = false;
        }

        ReplaceMountainMeshes(parent, backdrop);
    }

    private static void ReplaceMountainMeshes(Transform valley, Transform backdrop)
    {
        const string folder = "SnowValley/WinterMountains/";
        var palette = Resources.Load<Texture2D>(folder + "T_Mountains_winter_32");
        var shader = RecoveryArt.ToonSurfaceShader;
        if (!palette || !shader) return;

        palette.filterMode = FilterMode.Point;
        var material = MakeMaterial(shader, "CraftPix winter mountain palette", Color.white);
        material.SetTexture("_BaseMap", palette);
        material.SetFloat("_Smoothness", 0f);
        var mountains = new[]
        {
            Resources.Load<GameObject>(folder + "Mountain_winter_001"),
            Resources.Load<GameObject>(folder + "Mountain_winter_003"),
            Resources.Load<GameObject>(folder + "Mountain_winter_005"),
            Resources.Load<GameObject>(folder + "Mountain_winter_007"),
            Resources.Load<GameObject>(folder + "Mountain_winter_009")
        };
        var hills = new[]
        {
            Resources.Load<GameObject>(folder + "Hill_winter_002"),
            Resources.Load<GameObject>(folder + "Hill_winter_004")
        };

        var originals = new List<MeshRenderer>();
        originals.AddRange(backdrop.GetComponentsInChildren<MeshRenderer>());
        originals.AddRange(valley.GetComponentsInChildren<MeshRenderer>());
        int mountainIndex = 0;
        int hillIndex = 0;
        int replaced = 0;
        foreach (var original in originals)
        {
            if (!original.enabled) continue;
            bool hill = original.name.StartsWith("Middle Ridge ");
            if (!hill && !original.name.StartsWith("Distant Mountain ") &&
                !original.name.StartsWith("Valley ridge - ")) continue;

            var model = hill ? hills[hillIndex++ % hills.Length] : mountains[mountainIndex++ % mountains.Length];
            if (!model || !FitWinterModel(valley, original, model, material)) continue;
            replaced++;
        }
        Debug.Log($"[SnowValley] Replaced {replaced}/{mountainIndex + hillIndex} distant mountain models with matching heights and native proportions.");
    }

    private static bool FitWinterModel(Transform parent, MeshRenderer original, GameObject model, Material material)
    {
        Bounds target = original.bounds;
        var fitted = new GameObject(original.name + " (CraftPix)");
        fitted.transform.SetParent(parent, false);
        var instance = Object.Instantiate(model, fitted.transform, false);
        instance.transform.rotation = original.transform.rotation * instance.transform.rotation;
        var renderers = instance.GetComponentsInChildren<MeshRenderer>();
        if (renderers.Length == 0)
        {
            Object.Destroy(fitted);
            return false;
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        Vector3 size = bounds.size;
        if (Mathf.Min(size.x, size.y, size.z) <= .001f)
        {
            Object.Destroy(fitted);
            return false;
        }

        // Match the old height and footing without stretching the imported mesh.
        float scale = target.size.y / size.y;
        fitted.transform.position = target.center - (bounds.center - fitted.transform.position) * scale;
        fitted.transform.localScale = Vector3.one * scale;
        foreach (var renderer in renderers)
        {
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++) materials[i] = material;
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        Bounds actual = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) actual.Encapsulate(renderers[i].bounds);
        if ((actual.center - target.center).sqrMagnitude > .01f ||
            Mathf.Abs(actual.size.y - target.size.y) > .1f)
        {
            Object.Destroy(fitted);
            return false;
        }

        original.enabled = false;
        return true;
    }

    private static void AddMesh(Transform parent, Mesh mesh, Vector3 location, params Material[] materials)
    {
        mesh.RecalculateNormals();
        var prop = new GameObject(mesh.name);
        prop.transform.SetParent(parent, false);
        prop.transform.localPosition = location;
        prop.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = prop.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = materials;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
}
