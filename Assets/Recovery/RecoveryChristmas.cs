using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

internal static class RecoveryChristmas
{
    const string FarmScene = "NeedleInAHaystack";
    static Mesh ornaments;

    static Material[] palette;
    internal static Material[] OrnamentMaterials => Palette;

    internal static bool Applies(GameObject obj) => obj.scene.name == FarmScene;

    static Material[] Palette => palette != null && System.Array.TrueForAll(palette, material => material && material.shader && material.shader.isSupported) ? palette : CreatePalette();

    static Material[] CreatePalette() => palette = new[]
    {
        RecoveryMarketFixtures.Finish("65432D"),
        RecoveryMarketFixtures.Finish(RecoveryWinterPalette.Enabled ? "17564B" : "235B43"),
        RecoveryMarketFixtures.Finish(RecoveryWinterPalette.Enabled ? "428253" : "347953"),
        RecoveryMarketFixtures.Finish("E5F3FA"),
        RecoveryMarketFixtures.Finish(RecoveryWinterPalette.Enabled ? "BE303E" : "CE3838"),
        Glow("FFC86B"),
        Glow("79C9DC"),
        RecoveryMarketFixtures.Finish("63788A"),
        RecoveryMarketFixtures.Finish("B78234"),
        RecoveryMarketFixtures.Finish("8C743A")
    };

    static Material Glow(string hex)
    {
        var material = new Material(RecoveryMarketFixtures.Finish(hex));
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", material.color * .8f);
        return material;
    }

    sealed class Model
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<int>[] faces = new List<int>[Palette.Length];

        internal void Triangle(int color, Vector3 a, Vector3 b, Vector3 c)
        {
            var indices = faces[color] ??= new List<int>();
            int start = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            indices.Add(start);
            indices.Add(start + 1);
            indices.Add(start + 2);
        }

        internal void Gem(int color, Vector3 center, Vector3 size)
        {
            var top = center + Vector3.up * size.y;
            var bottom = center - Vector3.up * size.y;
            for (int i = 0; i < 4; i++)
            {
                var a = center + Ring(i, 4, size.x, size.z);
                var b = center + Ring(i + 1, 4, size.x, size.z);
                Triangle(color, top, b, a);
                Triangle(color, bottom, a, b);
            }
        }

        internal void Box(int color, Vector3 center, Vector3 size, float yaw = 0f)
        {
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            for (int axis = 0; axis < 3; axis++)
            {
                var normal = Vector3.zero;
                var horizontal = Vector3.zero;
                var vertical = Vector3.zero;
                normal[axis] = size[axis] * .5f;
                horizontal[(axis + 1) % 3] = size[(axis + 1) % 3] * .5f;
                vertical[(axis + 2) % 3] = size[(axis + 2) % 3] * .5f;
                foreach (int side in new[] { -1, 1 })
                {
                    var face = center + rotation * (normal * side);
                    var u = rotation * (horizontal * side);
                    var v = rotation * vertical;
                    Triangle(color, face - u - v, face + u - v, face + u + v);
                    Triangle(color, face - u - v, face + u + v, face - u + v);
                }
            }
        }

        internal void Snowball(Vector3 center, float radius)
        {
            for (int i = 0; i < 8; i++)
            {
                const float waist = .82f;
                var a = center + radius * (Ring(i, 8, waist, waist) + Vector3.down * .55f);
                var b = center + radius * (Ring(i + 1, 8, waist, waist) + Vector3.down * .55f);
                var c = center + radius * (Ring(i + 1, 8, waist, waist) + Vector3.up * .55f);
                var d = center + radius * (Ring(i, 8, waist, waist) + Vector3.up * .55f);
                Triangle(3, a, c, b);
                Triangle(3, a, d, c);
                Triangle(3, center + Vector3.up * radius, c, d);
                Triangle(3, center - Vector3.up * radius, a, b);
            }
        }

        internal void Append(Model source, Vector3 position, Quaternion rotation, float scale)
        {
            int start = vertices.Count;
            foreach (var vertex in source.vertices)
                vertices.Add(position + rotation * (vertex * scale));
            for (int slot = 0; slot < faces.Length; slot++)
            {
                if (source.faces[slot] == null) continue;
                var indices = faces[slot] ??= new List<int>();
                foreach (int index in source.faces[slot]) indices.Add(start + index);
            }
        }

        internal Mesh Bake(string name)
        {
            var mesh = new Mesh { name = name, subMeshCount = faces.Length };
            mesh.SetVertices(vertices);
            for (int i = 0; i < faces.Length; i++)
                mesh.SetTriangles(faces[i] ?? new List<int>(), i, false);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    static Vector3 Ring(int index, int count, float x, float z)
    {
        float angle = index * Mathf.PI * 2f / count;
        return new Vector3(Mathf.Cos(angle) * x, 0f, Mathf.Sin(angle) * z);
    }

    internal static Mesh OrnamentMesh()
    {
        if (ornaments) return ornaments;
        var model = new Model();
        for (int tier = 0; tier < 3; tier++)
        {
            float height = .40f + .17f * tier;
            float reach = .76f - .20f * tier;
            for (int bulb = 0; bulb < 7; bulb++)
            {
                var point = Ring(bulb + tier, 7, reach, reach);
                point.y = height + .033f * Mathf.Sin(bulb * 2.4f + tier);
                model.Gem(4 + (bulb + tier) % 3, point, new Vector3(.092f, .022f, .092f));
            }
        }
        return ornaments = model.Bake("Low-poly Christmas baubles");
    }

    internal static Matrix4x4 OrnamentPlacement(Bounds bounds)
    {
        var origin = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        return Matrix4x4.TRS(origin, Quaternion.identity,
            new Vector3(bounds.extents.x, bounds.size.y, bounds.extents.z));
    }

    internal static void DressPlacedTree(Mesh original, Renderer renderer)
    {
        var root = renderer.GetComponentInParent<LODGroup>();
        var parent = root ? root.transform : renderer.transform;
        if (!root && parent.parent && parent.name.Contains("_LOD"))
            parent = parent.parent;
        if (parent.Find("Low-poly Christmas baubles")) return;
        var anchor = renderer;
        if (root)
        {
            var lods = root.GetLODs();
            if (lods.Length > 0 && lods[0].renderers.Length > 0 && lods[0].renderers[0])
                anchor = lods[0].renderers[0];
        }
        if (!root && parent != renderer.transform)
        {
            int suffix = renderer.name.LastIndexOf("_LOD", System.StringComparison.Ordinal);
            var lod0 = parent.Find(renderer.name.Substring(0, suffix) + "_LOD0");
            if (lod0 && lod0.TryGetComponent<Renderer>(out var primary)) anchor = primary;
        }
        var filter = anchor.GetComponent<MeshFilter>();
        var bounds = filter && filter.sharedMesh ? filter.sharedMesh.bounds : original.bounds;
        var model = AddMesh(parent, "Low-poly Christmas baubles", OrnamentMesh());
        var placement = parent.worldToLocalMatrix * anchor.localToWorldMatrix * OrnamentPlacement(bounds);
        model.localPosition = placement.GetColumn(3);
        model.localRotation = placement.rotation;
        model.localScale = placement.lossyScale;
    }

    internal static void DressShop(Transform shop, float width, float depth, float roof, float rise)
    {
        if (!Applies(shop.gameObject)) return;
        var model = new Model();
        int across = Mathf.CeilToInt(2f * width / .38f);
        int along = Mathf.CeilToInt(2f * depth / .38f);
        for (int i = 0; i <= across; i++)
        {
            float x = Mathf.Lerp(-width, width, (float)i / across);
            foreach (int side in new[] { -1, 1 })
                AddBulb(new Vector3(x, roof + side * rise - .26f, side * (depth + .18f)), i);
        }
        for (int i = 1; i < along; i++)
        {
            float t = (float)i / along;
            foreach (int side in new[] { -1, 1 })
                AddBulb(new Vector3(side * (width + .18f), roof + (2f * t - 1f) * rise - .26f,
                    Mathf.Lerp(-depth, depth, t)), i);
        }

        void AddBulb(Vector3 center, int index)
        {
            center.y -= .09f * Mathf.Abs(Mathf.Sin(index * .63f));
            model.Gem(5, center, new Vector3(.078f, .107f, .078f));
        }

        foreach (int side in new[] { -1, 1 })
        {
            var center = new Vector3(side * (width - .13f), roof - rise - .78f, -depth - .25f);
            for (int i = 0; i < 12; i++)
            {
                var sprig = Quaternion.AngleAxis(i * 30f, Vector3.forward) * Vector3.up * .26f;
                model.Gem(1 + i % 2, center + sprig, new Vector3(.11f, .11f, .075f));
            }
            var bow = center + Vector3.up * .22f + Vector3.back * .07f;
            model.Gem(4, bow + Vector3.left * .11f, new Vector3(.14f, .09f, .06f));
            model.Gem(4, bow + Vector3.right * .11f, new Vector3(.14f, .09f, .06f));
            model.Gem(5, bow + Vector3.back * .05f, Vector3.one * .055f);
        }

        foreach (int side in new[] { -1, 1 })
        {
            float x = side * (width + .62f);
            float z = -depth + .20f;
            float floor = LocalGround(shop, x, z);
            Gift(model, new Vector3(x, floor + .29f, z), new Vector3(.58f, .58f, .59f), 4, 5, 15f * side);
            Gift(model, new Vector3(x + side * .43f, floor + .19f, z + .37f),
                new Vector3(.44f, .38f, .44f), 2, 5, -20f * side);
            Gift(model, new Vector3(x, floor + .74f, z), new Vector3(.36f, .32f, .37f), 6, 3, -10f * side);

            float caneZ = z - .80f;
            float caneFloor = LocalGround(shop, x, caneZ);
            CandyCane(model, new Vector3(x, caneFloor, caneZ), side);
        }

        var mesh = model.Bake("Shop Christmas lights, wreaths and gifts");
        var decorations = AddMesh(shop, mesh.name, mesh);
        if (RecoveryWinterPalette.Enabled)
            decorations.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
        Debug.Log("[Christmas] Equipment shop lights and wreaths ready");
    }

    internal static void ScatterBetweenTrees(Terrain terrain, TreeInstance[] originalTrees)
    {
        if (!Applies(terrain.gameObject) || terrain.name != "Compact Nature Terrain") return;
        Transform boundary = null;
        foreach (var root in terrain.gameObject.scene.GetRootGameObjects())
        {
            boundary = root.transform.Find("Natural Boundary");
            if (boundary) break;
        }
        if (!boundary) return;

        var anchors = new List<Vector3>();
        foreach (Transform tree in boundary)
            if (tree.name.Contains("Pine") || tree.name.Contains("Fir")) anchors.Add(tree.position);
        if (anchors.Count < 2) return;

        var data = terrain.terrainData;
        var obstacles = new List<Vector3>(anchors);
        foreach (var tree in originalTrees)
            obstacles.Add(terrain.transform.TransformPoint(Vector3.Scale(tree.position, data.size)));
        foreach (var tree in data.treeInstances)
            obstacles.Add(terrain.transform.TransformPoint(Vector3.Scale(tree.position, data.size)));

        var model = new Model();
        var placed = new List<Vector3>();
        var random = new System.Random(18251);
        int target = RecoveryWinterPalette.RicherMaterials ? 36 : 24;
        for (int attempt = 0; attempt < 2400 && placed.Count < target; attempt++)
        {
            var anchor = anchors[random.Next(anchors.Count)];
            // Probe the clearing around each boundary tree, including both sides of the tree line.
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float offset = 3.2f + (float)random.NextDouble() * 6f;
            var point = anchor + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * offset;
            var local = terrain.transform.InverseTransformPoint(point);
            float u = local.x / data.size.x, v = local.z / data.size.z;
            if (u <= .02f || u >= .98f || v <= .02f || v >= .98f) continue;
            float road = .28f + .12f * Mathf.Sin(v * 5.2f + .6f);
            if (Mathf.Abs(u - road) < .032f || data.GetSteepness(u, v) > 15f) continue;
            if (obstacles.Exists(tree => HorizontalDistanceSquared(tree, point) < 3.24f) ||
                placed.Exists(group => HorizontalDistanceSquared(group, point) < 25f)) continue;

            point.y = terrain.SampleHeight(point) + terrain.transform.position.y;
            if (Physics.CheckSphere(point + Vector3.up, .85f, ~0, QueryTriggerInteraction.Ignore)) continue;
            placed.Add(point);

            var origin = terrain.transform.InverseTransformPoint(point);
            int woodlandProp = placed.Count <= 3 ? placed.Count % 3 : random.Next(3);
            if (woodlandProp == 1)
                Snowman(model, origin);
            else if (woodlandProp == 2)
            {
                Gift(model, origin + Vector3.up * .31f, new Vector3(.65f, .62f, .61f), 4, 5, random.Next(360));
            }
            else
                CandyCane(model, origin, random.Next(2) == 0 ? -1 : 1);
        }

        var director = NeedleInAHaystack.Gameplay.HaystackDirector.ActiveLocalDirector;
        if (director && NeedleInAHaystack.PlayerSpawnPoint.TryGetPose(0, terrain.gameObject.scene, out var spawn))
        {
            var towardPile = Vector3.ProjectOnPlane(director.DomeCenterWorld - spawn.position, Vector3.up);
            var forward = towardPile.normalized;
            var right = Vector3.Cross(Vector3.up, forward);
            int woodlandCount = placed.Count;
            var clearing = new Model();
            var center = director.DomeCenterWorld;
            var rim = new List<Vector3>(anchors);
            rim.Sort((a, b) => Mathf.Atan2(a.z - center.z, a.x - center.x)
                .CompareTo(Mathf.Atan2(b.z - center.z, b.x - center.x)));

            const int sectors = 12;
            int piecesPerSector = RecoveryWinterPalette.RicherMaterials ? 12 : 8;
            for (int sector = 0; sector < sectors; sector++)
            {
                int accepted = 0;
                for (int attempt = 0; attempt < 230 && accepted < piecesPerSector; attempt++)
                {
                    float angle = (sector + (float)random.NextDouble()) * 2f * Mathf.PI / sectors;
                    var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    float edge = 0f;
                    for (int i = 0; i < rim.Count; i++)
                    {
                        var a = rim[i] - center;
                        var edgeDelta = rim[(i + 1) % rim.Count] - rim[i];
                        float cross = direction.x * edgeDelta.z - direction.z * edgeDelta.x;
                        if (Mathf.Abs(cross) < .001f) continue;
                        float t = (a.x * edgeDelta.z - a.z * edgeDelta.x) / cross;
                        float along = (a.x * direction.z - a.z * direction.x) / cross;
                        if (t > 0f && along >= 0f && along <= 1f) edge = Mathf.Max(edge, t);
                    }
                    float inner = director.DomeRadius + 9f;
                    if (edge < inner + 6f) continue;
                    float radius = Mathf.Lerp(inner, edge - 4f, Mathf.Sqrt((float)random.NextDouble()));
                    var point = center + direction * radius;
                    var relativeToSpawn = point - spawn.position;
                    if (Vector3.Dot(relativeToSpawn, forward) > -3f &&
                        Mathf.Abs(Vector3.Dot(relativeToSpawn, right)) < 4f &&
                        Vector3.Dot(point - center, forward) < 0f) continue;

                    var local = terrain.transform.InverseTransformPoint(point);
                    float u = local.x / data.size.x, v = local.z / data.size.z;
                    if (u <= 0f || u >= 1f || v <= 0f || v >= 1f || data.GetSteepness(u, v) > 15f ||
                        obstacles.Exists(tree => HorizontalDistanceSquared(tree, point) < 5.76f) ||
                        placed.Exists(prop => HorizontalDistanceSquared(prop, point) < 20.25f)) continue;

                    point.y = terrain.SampleHeight(point) + terrain.transform.position.y;
                    if (Physics.CheckSphere(point + Vector3.up * 1.2f, .95f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    placed.Add(point);
                    accepted++;

                    var prop = new Model();
                    int kind = random.Next(RecoveryWinterPalette.RicherMaterials ? 5 : 3);
                    if (kind == 0)
                        Snowman(prop, Vector3.zero);
                    else if (kind == 1)
                        CandyCane(prop, Vector3.zero, random.Next(2) == 0 ? -1 : 1);
                    else if (kind == 3)
                    {
                        prop.Gem(7, new Vector3(0f, .19f, 0f), new Vector3(.55f, .37f, .43f));
                        prop.Gem(3, new Vector3(.03f, .32f, -.02f), new Vector3(.42f, .14f, .33f));
                        prop.Gem(7, new Vector3(.32f, .09f, .13f), new Vector3(.24f, .18f, .21f));
                    }
                    else if (kind == 4)
                    {
                        for (int blade = 0; blade < 5; blade++)
                        {
                            float height = .21f + (float)random.NextDouble() * .26f;
                            float x = (blade - 2) * .075f;
                            prop.Gem(8 + blade % 2, new Vector3(x, height * .42f, Mathf.Abs(x) * .3f),
                                new Vector3(.065f, height, .055f));
                        }
                    }
                    else
                    {
                        float size = .48f + (float)random.NextDouble() * .32f;
                        int wrap = new[] { 2, 4, 6 }[random.Next(3)];
                        Gift(prop, Vector3.up * (size * .5f), new Vector3(size, size, size * .9f), wrap, wrap == 6 ? 3 : 5, 0f);
                    }
                    float scale = .85f + (float)random.NextDouble() * .5f;
                    var rotation = Quaternion.Euler(0f, random.Next(360), 0f);
                    clearing.Append(prop, terrain.transform.InverseTransformPoint(point), rotation, scale);
                }
                Debug.Log($"[Christmas] Clearing sector {sector + 1}: {accepted} individual props");
            }
            int clearingCount = placed.Count - woodlandCount;
            if (clearingCount > 0)
                AddMesh(terrain.transform, "Christmas decorations across the clearing", clearing.Bake("Scattered holiday props"));
            Debug.Log($"[Christmas] Placed {clearingCount} individual props across the open farm clearing");
            placed.RemoveRange(woodlandCount, clearingCount);
        }

        if (placed.Count == 0) return;
        var mesh = model.Bake("Christmas decorations between trees");
        AddMesh(terrain.transform, mesh.name, mesh);
        Debug.Log($"[Christmas] Placed {placed.Count} individual woodland props");
    }

    internal static void DressFarmApproach(Transform placement)
    {
        if (!Applies(placement.gameObject)) return;
        var model = new Model();
        // Coordinates are in the shop-to-hay frame. Leave the central walking lane open.
        void Cluster(float x, float z, float size, bool lantern)
        {
            var origin = new Vector3(x, LocalGround(placement, x, z), z);
            var prop = new Model();
            if (lantern)
            {
                prop.Box(0, Vector3.up * .51f, new Vector3(.15f, 1.02f, .15f));
                prop.Box(7, Vector3.up * 1.06f, new Vector3(.41f,.09f,.41f));
                prop.Box(5, Vector3.up * 1.25f, new Vector3(.27f,.31f,.27f));
                foreach (float dx in new[]{-.14f,.14f})
                    foreach (float dz in new[]{-.14f,.14f})
                        prop.Box(0, new Vector3(dx,1.25f,dz), new Vector3(.04f,.34f,.04f));
                prop.Gem(7, Vector3.up * 1.47f, new Vector3(.33f,.17f,.33f));
            }
            else
            {
                prop.Box(0, Vector3.up * .27f, new Vector3(.19f,.54f,.19f));
                for (int tier = 0; tier < 3; tier++)
                {
                    float width = .67f - tier * .14f;
                    var mid = Vector3.up * (.55f + tier * .37f);
                    prop.Gem(tier % 2 + 1, mid, new Vector3(width,.56f,width));
                    prop.Gem(3, mid + Vector3.up * .24f, new Vector3(width*.65f,.34f,width*.65f));
                }
            }
            Gift(prop,new Vector3(-.43f,.14f,.24f),new Vector3(.38f,.28f,.32f),4,5,-13f);
            model.Append(prop, origin, Quaternion.Euler(0f,x*7f,0f),size);
        }
        Cluster(-6f,-1f,1.3f,false);
        Cluster(30.5f,2f,1.2f,false);
        Cluster(33f,3f,.85f,true);
        Cluster(13f,-6f,.88f,true);
        Cluster(24f,-4.5f,.72f,false);
        Cluster(14.8f,-1.2f,.68f,false);
        Cluster(23.4f,-10f,.80f,true);
        AddMesh(placement,"Snowy farm path decorations",model.Bake("Farm path decorations"));
    }
    static float HorizontalDistanceSquared(Vector3 a, Vector3 b) =>
        new Vector2(a.x - b.x, a.z - b.z).sqrMagnitude;

    internal static Transform LobbyTree(Transform parent)
    {
        var model = new Model();
        model.Box(0, Vector3.up * .34f, new Vector3(.35f, .68f, .35f));
        for (int tier = 0; tier < 3; tier++)
        {
            float y = .46f + .68f * tier;
            float radius = 1.08f - .24f * tier;
            for (int i = 0; i < 8; i++)
            {
                var a = Ring(i, 8, radius, radius) + Vector3.up * y;
                var b = Ring(i + 1, 8, radius, radius) + Vector3.up * y;
                model.Triangle(1 + tier % 2, a, Vector3.up * (y + 1.32f), b);
                model.Gem(4 + (i + tier) % 3, a + Vector3.up * .06f, Vector3.one * .105f);
            }
        }
        model.Gem(5, Vector3.up * 3.25f, new Vector3(.23f, .36f, .23f));
        Gift(model, new Vector3(-.8f, .24f, -.64f), new Vector3(.72f,.48f,.66f),4,5,14);
        Gift(model, new Vector3(.73f, .20f, -.77f), new Vector3(.54f,.4f,.51f),6,4,-12);
        CandyCane(model, new Vector3(1.35f,0,.1f), 1);
        return AddMesh(parent, "Lobby Christmas tree and presents", model.Bake("Decorated lobby spruce"));
    }
    static void Snowman(Model model, Vector3 origin)
    {
        model.Snowball(origin + Vector3.up * .42f, .46f);
        model.Snowball(origin + Vector3.up * 1.02f, .35f);
        model.Snowball(origin + Vector3.up * 1.48f, .27f);
        model.Box(4, origin + Vector3.up * 1.24f, new Vector3(.55f, .12f, .54f), 10f);
        model.Box(4, origin + new Vector3(.19f, 1.06f, -.27f), new Vector3(.15f, .36f, .055f), -12f);
        model.Box(0, origin + Vector3.up * 1.71f, new Vector3(.58f, .075f, .57f), 12f);
        model.Box(0, origin + Vector3.up * 1.87f, new Vector3(.36f, .28f, .36f), 12f);
        foreach (int side in new[] { -1, 1 })
            model.Gem(0, origin + new Vector3(side * .09f, 1.54f, -.235f), Vector3.one * .043f);
        model.Gem(5, origin + new Vector3(0, 1.46f, -.31f), new Vector3(.056f, .054f, .13f));
        model.Gem(0, origin + new Vector3(0, 1.03f, -.34f), Vector3.one * .048f);
        model.Gem(0, origin + new Vector3(0, .87f, -.31f), Vector3.one * .045f);
    }

    static void CandyCane(Model model, Vector3 origin, int side)
    {
        for (int segment = 0; segment < 9; segment++)
            model.Box(segment % 2 == 0 ? 4 : 3,
                origin + Vector3.up * (.095f + .18f * segment), new Vector3(.18f, .18f, .18f));
        for (int segment = 0; segment < 7; segment++)
        {
            float angle = (segment + .5f) * Mathf.PI / 7f;
            var section = new Vector3(side * (.31f - .31f * Mathf.Cos(angle)), 1.60f + .31f * Mathf.Sin(angle), 0);
            model.Gem(segment % 2 == 0 ? 3 : 4, origin + section, Vector3.one * .133f);
        }
    }

    static void Gift(Model model, Vector3 center, Vector3 size, int wrap, int ribbon, float yaw)
    {
        model.Box(wrap, center, size, yaw);
        model.Box(ribbon, center, new Vector3(size.x * .20f, size.y + .012f, size.z + .014f), yaw);
        model.Box(ribbon, center, new Vector3(size.x + .014f, size.y + .014f, size.z * .20f), yaw);
        var top = center + Vector3.up * (size.y * .5f + .032f);
        var bow = Quaternion.Euler(0, yaw, 0) * Vector3.right * (size.x * .17f);
        model.Gem(ribbon, top - bow, new Vector3(size.x * .18f, .072f, size.z * .13f));
        model.Gem(ribbon, top + bow, new Vector3(size.x * .18f, .072f, size.z * .13f));
    }

    static float LocalGround(Transform shop, float x, float z)
    {
        var point = shop.TransformPoint(new Vector3(x, 0, z));
        foreach (var terrain in Terrain.activeTerrains)
        {
            if (terrain.gameObject.scene != shop.gameObject.scene) continue;
            var local = terrain.transform.InverseTransformPoint(point);
            var size = terrain.terrainData.size;
            if (local.x < 0f || local.z < 0f || local.x > size.x || local.z > size.z) continue;
            point.y = terrain.SampleHeight(point) + terrain.transform.position.y;
            return shop.InverseTransformPoint(point).y;
        }
        return 0f;
    }

    static Transform AddMesh(Transform parent, string name, Mesh mesh)
    {
        var obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = obj.AddComponent<MeshRenderer>();
        obj.AddComponent<RecoveryChristmasMaterials>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return obj.transform;
    }
}
