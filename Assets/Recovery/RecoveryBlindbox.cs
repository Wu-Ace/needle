using System;
using System.Collections.Generic;
using System.Linq;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class RecoveryBlindbox : MonoBehaviour
{
    const string RotationKey = "Blindbox.ModelRotation";
    const string FirstModel = "67";
    const string FirstModelAssignedKey = RotationKey + ".First67Assigned";
    HaystackDirector director;
    string[] models;
    string roundModel;
    HayHeightfield roundField;
    GameObject display;
    Renderer[] renderers;
    readonly List<UnityEngine.Object> ownedModelObjects = new();
    bool panel;
    Vector2 scroll;
    CursorLockMode previousLock;
    bool previousVisibility;
    int roundSeed;
    Bounds? roundChestExclusion;

    internal void Begin(HaystackDirector owner, int seed)
    {
        director = owner;
        models = Resources.Load<TextAsset>("BlindboxModels/Catalog")?.text
            .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        if (models == null || models.Length == 0) return;
        roundField = owner.PhysicsHay;
        roundSeed = seed;
        roundModel = SelectRoundModel();
        roundChestExclusion = null;
        Show(roundModel);
        if (display && display.name == "Blindbox " + roundModel && TryBounds(out var bounds))
        {
            roundChestExclusion = bounds;
            owner.MoveChestsOutsideBlindbox();
        }
    }

    internal bool TryChestExclusion(out Bounds bounds)
    {
        bounds = roundChestExclusion.GetValueOrDefault();
        return roundChestExclusion.HasValue && director.PhysicsHay == roundField
            && director.LayoutSeed == roundSeed;
    }

    internal bool CompleteRound(out string model, out int collected, out int total)
    {
        model = roundModel;
        collected = total = 0;
        if (models == null || !models.Contains(model) || !director || roundSeed != director.LayoutSeed) return false;
        const string key = "Blindbox.CompletedModels.v1";
        var unlocked = new HashSet<string>(PlayerPrefs.GetString(key).Split('|'), StringComparer.Ordinal);
        unlocked.Remove("");
        if (unlocked.Add(model))
        {
            PlayerPrefs.SetString(key, string.Join("|", unlocked));
            PlayerPrefs.Save();
        }
        var catalog = new HashSet<string>(models, StringComparer.Ordinal);
        total = catalog.Count;
        collected = catalog.Count(unlocked.Contains);
        return true;
    }

    internal string RewardName(string id, bool chinese)
    {
        if (!chinese) return id.Replace("low-poly-", "").Replace("-low-poly", "").Replace('-', ' ');
        return id switch
        {
            "frog"=>"青蛙", "burger"=>"汉堡", "67"=>"67", "astronaut-hyper-casual-low-poly"=>"宇航员",
            "big-sand-castle-low-poly"=>"沙堡", "castle-lowpoly"=>"城堡", "dancing-banana"=>"跳舞香蕉",
            "deal-with-it-doge"=>"墨镜柴犬", "fridge-low-poly"=>"冰箱", "funny-rubber-chicken-lowpoly"=>"尖叫鸡",
            "goose-low-poly"=>"鹅", "low-poly-burger-restaurant"=>"汉堡店", "low-poly-capybara"=>"水豚",
            "low-poly-chicken"=>"小鸡", "low-poly-house"=>"小屋", "low-poly-retro-television"=>"复古电视",
            "low-poly-rocket"=>"火箭", "low-poly-toilet"=>"马桶", "low-poly-tractor"=>"拖拉机",
            "low-poly-traffic-cone"=>"路锥", "low-poly-train"=>"火车", "low-poly-ufo"=>"飞碟",
            "low-poly-windmill"=>"风车", "lowpoly-duck-animated"=>"鸭子", "macdonald"=>"麦当劳",
            "maxwell-the-cat-dingus"=>"麦克斯韦猫",
            "noodle-cat-meme-low-poly"=>"面条猫", "plunger"=>"皮搋子", "cartoon-house"=>"卡通小屋", _=>id
        };
    }

    internal void ShowResultPortrait(UnityEngine.UI.RawImage image)
    {
        if (!display || display.name != "Blindbox " + roundModel) Show(roundModel);
        if (!display || display.name != "Blindbox " + roundModel || !TryBounds(out var bounds)) return;
        var stage = new GameObject("Blindbox portrait studio");
        stage.transform.position = new Vector3(512, 10000, 0);
        float scale = 1f / Mathf.Max(.001f, bounds.extents.magnitude);
        foreach (var source in renderers)
        {
            if (!source || !source.enabled || !source.gameObject.activeInHierarchy) continue;
            Mesh mesh = source is SkinnedMeshRenderer skin ? skin.sharedMesh : source.GetComponent<MeshFilter>()?.sharedMesh;
            if (!mesh) continue;
            var part = new GameObject("Portrait mesh");
            part.layer = 30;
            part.transform.SetParent(stage.transform, false);
            part.transform.localPosition = (source.transform.position - bounds.center) * scale;
            part.transform.localRotation = source.transform.rotation;
            part.transform.localScale = source.transform.lossyScale * scale;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = source.sharedMaterials;
            var block = new MaterialPropertyBlock();
            source.GetPropertyBlock(block);
            renderer.SetPropertyBlock(block);
        }
        var cam = new GameObject("Portrait camera").AddComponent<Camera>();
        cam.transform.SetParent(stage.transform, false);
        cam.transform.localPosition = new Vector3(2,1,-3);
        cam.transform.LookAt(stage.transform);
        cam.orthographic = true;
        cam.orthographicSize = 1.04f;
        cam.farClipPlane = 8;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.clear;
        cam.cullingMask = 1 << 30;
        var light = cam.gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 8;
        light.intensity = 4;
        light.cullingMask = cam.cullingMask;
        var rt = new RenderTexture(192,192,24);
        image.texture = cam.targetTexture = rt;
        image.gameObject.AddComponent<BlindboxPortraitLifetime>().Bind(stage,cam,rt);
    }
    string SelectRoundModel()
    {
        string roundKey = RotationKey + "." + roundSeed;
        string current = PlayerPrefs.GetString(roundKey);
        if (models.Contains(current)) return current;
        var saved = PlayerPrefs.GetString(RotationKey).Split('|');
        string last = saved.Length > 1 ? saved[1] : "";
        var remaining = saved.Skip(2).Where(models.Contains).Distinct().ToList();

        // Preserve saved rounds and put 67 in the first newly assigned round once.
        bool assignFirstModel = !PlayerPrefs.HasKey(FirstModelAssignedKey)
            && models.Contains(FirstModel)
            && Resources.Load<GameObject>("BlindboxModels/67/67");

        if (remaining.Count == 0)
        {
            remaining = models.ToList();
            for (int i = remaining.Count - 1; i > 0; --i)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (remaining[i], remaining[j]) = (remaining[j], remaining[i]);
            }
            if (remaining.Count > 1 && remaining[0] == last)
                (remaining[0], remaining[1]) = (remaining[1], remaining[0]);
        }
        string selected = assignFirstModel ? FirstModel : remaining[0];
        remaining.Remove(selected);
        if (assignFirstModel) PlayerPrefs.SetInt(FirstModelAssignedKey, 1);
        PlayerPrefs.SetString(RotationKey, string.Join("|", new[] { roundSeed.ToString(), selected }.Concat(remaining)));
        PlayerPrefs.SetString(roundKey, selected);
        PlayerPrefs.Save();
        return selected;
    }

    void Show(string model)
    {
        bool house = model == "cartoon-house";
        var field = director.PhysicsHay;
        var center = director.DomeCenterWorld;
        float ground = field.GroundHeight(center);
        var asset = Resources.Load<GameObject>("BlindboxModels/" + model + "/" + model);
        if (!house && !asset) return;
        if (display)
        {
            display.SetActive(false);
            Destroy(display);
            ReleaseOwnedModelObjects();
        }

        display = house ? BuriedCottage.Create(transform,field, center, director.DomeRadius, director.DomeHeight) : Instantiate(asset, transform);
        display.name = "Blindbox " + model;
        foreach (var collider in display.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        foreach (var animator in display.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
        foreach (var animation in display.GetComponentsInChildren<Animation>(true)) animation.enabled = false;
        renderers = display.GetComponentsInChildren<Renderer>();
        if (model == "low-poly-burger-restaurant")
        {
            // The FBX includes a visible collision shell with independent UVs.
            // The decorative exhibit only uses the five palette-mapped meshes.
            foreach (var renderer in renderers)
            {
                var mesh = renderer.GetComponent<MeshFilter>()?.sharedMesh;
                if ((mesh && mesh.name == "Cube.007") ||
                    renderer.sharedMaterials.Any(material => material && material.name == "Collider"))
                {
                    renderer.enabled = false;
                    renderer.gameObject.SetActive(false);
                }
            }
            renderers = display.GetComponentsInChildren<Renderer>();
        }
        string albedoName = model == "plunger" ? "Base" : "Albedo";
        var albedo = house ? null : Resources.Load<Texture2D>("BlindboxModels/" + model + "/" + albedoName);
        if (albedo)
        {
            var properties = new MaterialPropertyBlock();
            foreach (var renderer in renderers)
            {
                renderer.GetPropertyBlock(properties);
                properties.SetTexture("_BaseMap", albedo);
                properties.SetTexture("_MainTex", albedo);
                if (model == "plunger")
                {
                    properties.SetColor("_BaseColor", Color.white);
                    properties.SetColor("_Color", Color.white);
                }
                renderer.SetPropertyBlock(properties);
            }
        }
        if (model is "low-poly-chicken" or "low-poly-tractor" or "67")
            RepairFaceDirections();
        if (model is "castle-lowpoly" or "low-poly-chicken")
            BakeExteriorMeshes(doubleSided: model == "castle-lowpoly");
        if (!TryBounds(out var bounds)) return;
        if (house)
        {
            AddModelColliders();
            return;
        }

        float height = Mathf.Max(0.01f, bounds.size.y);
        float width = Mathf.Max(0.01f, Mathf.Max(bounds.size.x, bounds.size.z));
        float scale = Mathf.Min(director.DomeHeight * 0.78f / height, director.DomeRadius * 0.95f / width);
        if (model == "low-poly-train") scale *= 2f;
        display.transform.localScale *= scale;
        if (!TryBounds(out bounds)) return;

        // Seat every exhibit at the low side of its footprint on uneven ground.
        for (int x = -1; x <= 1; x++)
        for (int z = -1; z <= 1; z++)
            ground = Mathf.Min(ground, field.GroundHeight(
                center + new Vector3(x * bounds.extents.x, 0f, z * bounds.extents.z)));
        var offset = center - bounds.center;
        offset.y = ground - bounds.min.y;
        display.transform.position += offset;
        AddModelColliders(model == "castle-lowpoly");
    }

    void BakeExteriorMeshes(bool doubleSided)
    {
        var bakedRenderers = new List<Renderer>(renderers.Length);
        foreach (var renderer in renderers)
        {
            var source = renderer.GetComponent<MeshFilter>()?.sharedMesh;
            if (!source || !source.isReadable)
            {
                bakedRenderers.Add(renderer);
                continue;
            }

            // Bake the imported transform before correcting the exterior winding.
            // Rendering and collision use the same resulting surface.
            var mesh = Instantiate(source);
            mesh.name = source.name + " outward exterior";
            var toRoot = display.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
            var vertices = mesh.vertices;
            for (int i = 0; i < vertices.Length; i++)
                vertices[i] = toRoot.MultiplyPoint3x4(vertices[i]);
            mesh.vertices = vertices;
            if (doubleSided) RemoveDuplicateCastleTriangles(mesh, vertices);

            Vector3 reference = toRoot.MultiplyPoint3x4(source.bounds.center);
            double volume = 0;
            for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
            {
                var triangles = mesh.GetTriangles(submesh);
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    var a = vertices[triangles[i]] - reference;
                    var b = vertices[triangles[i + 1]] - reference;
                    var c = vertices[triangles[i + 2]] - reference;
                    volume += Vector3.Dot(a, Vector3.Cross(b, c));
                }
            }
            if (volume < 0)
            {
                for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
                {
                    var triangles = mesh.GetTriangles(submesh);
                    for (int i = 0; i < triangles.Length; i += 3)
                        (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
                    mesh.SetTriangles(triangles, submesh, false);
                }
            }

            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            if (mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0))
                mesh.RecalculateTangents();
            ownedModelObjects.Add(mesh);
            var exterior = new GameObject("Blindbox exterior");
            exterior.transform.SetParent(display.transform, false);
            exterior.AddComponent<MeshFilter>().sharedMesh = mesh;
            var surface = exterior.AddComponent<MeshRenderer>();
            var materials = renderer.sharedMaterials;
            if (doubleSided)
            {
                // The original castle has open, single-surface trim. Keep it
                // visible from both sides without adding geometry across openings.
                for (int i = 0; i < materials.Length; i++)
                {
                    var original = materials[i];
                    if (!original || !original.HasProperty("_Cull")) continue;
                    var finish = new Material(original);
                    finish.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
                    finish.doubleSidedGI = true;
                    ownedModelObjects.Add(finish);
                    materials[i] = finish;
                }
            }
            surface.sharedMaterials = materials;
            surface.shadowCastingMode = renderer.shadowCastingMode;
            surface.receiveShadows = renderer.receiveShadows;
            var properties = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(properties);
            surface.SetPropertyBlock(properties);
            renderer.enabled = false;
            bakedRenderers.Add(surface);
        }
        renderers = bakedRenderers.ToArray();
    }

    static void RemoveDuplicateCastleTriangles(Mesh mesh, Vector3[] vertices)
    {
        var positions = new Dictionary<Vector3Int, int>();
        var vertexIds = new int[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            var point = Vector3Int.RoundToInt(vertices[i] * 100000f);
            if (!positions.TryGetValue(point, out int id))
                positions.Add(point, id = positions.Count);
            vertexIds[i] = id;
        }

        for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
        {
            var indices = mesh.GetTriangles(submesh);
            var faces = new HashSet<(int, int, int)>();
            var distinct = new List<int>(indices.Length);
            for (int i = 0; i < indices.Length; i += 3)
            {
                int a = vertexIds[indices[i]];
                int b = vertexIds[indices[i + 1]];
                int c = vertexIds[indices[i + 2]];
                int min = Mathf.Min(a, Mathf.Min(b, c));
                int max = Mathf.Max(a, Mathf.Max(b, c));
                if (!faces.Add((min, a + b + c - min - max, max))) continue;
                distinct.Add(indices[i]);
                distinct.Add(indices[i + 1]);
                distinct.Add(indices[i + 2]);
            }
            if (distinct.Count != indices.Length) mesh.SetTriangles(distinct, submesh, false);
        }
    }

    void RepairFaceDirections()
    {
        var repairs = new Dictionary<Mesh, Mesh>();
        foreach (var renderer in renderers)
        {
            var filter = renderer.GetComponent<MeshFilter>();
            var skin = renderer as SkinnedMeshRenderer;
            var source = filter ? filter.sharedMesh : skin ? skin.sharedMesh : null;
            if (!source || !source.isReadable) continue;
            if (!repairs.TryGetValue(source, out var repaired))
            {
                repaired = RepairMeshFaceDirections(source);
                repairs.Add(source, repaired);
                if (repaired != source) ownedModelObjects.Add(repaired);
            }
            if (filter) filter.sharedMesh = repaired;
            else skin.sharedMesh = repaired;
        }
    }

    static Mesh RepairMeshFaceDirections(Mesh source)
    {
        // Match across UV seams by position while retaining the source vertex data.
        var vertices = source.vertices;
        var welded = new Dictionary<Vector3Int, int>();
        var vertexIds = new int[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            var position = Vector3Int.RoundToInt(vertices[i] * 100000f);
            if (!welded.TryGetValue(position, out int id))
                welded.Add(position, id = welded.Count);
            vertexIds[i] = id;
        }

        var triangles = new List<(int submesh, int offset)>();
        var indices = new int[source.subMeshCount][];
        var edges = new Dictionary<(int, int), List<(int triangle, bool forward)>>();
        void RecordEdge(int a, int b, int triangle)
        {
            if (a == b) return;
            var key = (Mathf.Min(a, b), Mathf.Max(a, b));
            if (!edges.TryGetValue(key, out var uses))
                edges.Add(key, uses = new List<(int, bool)>(2));
            uses.Add((triangle, a < b));
        }

        for (int submesh = 0; submesh < indices.Length; submesh++)
        {
            if (source.GetTopology(submesh) != MeshTopology.Triangles) continue;
            var part = indices[submesh] = source.GetTriangles(submesh);
            for (int offset = 0; offset < part.Length; offset += 3)
            {
                int triangle = triangles.Count;
                triangles.Add((submesh, offset));
                int a = vertexIds[part[offset]];
                int b = vertexIds[part[offset + 1]];
                int c = vertexIds[part[offset + 2]];
                RecordEdge(a, b, triangle);
                RecordEdge(b, c, triangle);
                RecordEdge(c, a, triangle);
            }
        }

        var neighbours = new List<(int triangle, bool flip)>[triangles.Count];
        foreach (var uses in edges.Values)
        {
            // Ambiguous seams and intentional openings provide no winding constraint.
            if (uses.Count != 2 || uses[0].triangle == uses[1].triangle) continue;
            var (a, forwardA) = uses[0];
            var (b, forwardB) = uses[1];
            bool flip = forwardA == forwardB;
            (neighbours[a] ??= new()).Add((b, flip));
            (neighbours[b] ??= new()).Add((a, flip));
        }

        var directions = new sbyte[triangles.Count];
        var component = new List<int>();
        bool changed = false;
        for (int start = 0; start < triangles.Count; start++)
        {
            if (directions[start] != 0 || neighbours[start] == null) continue;
            directions[start] = 1;
            component.Clear();
            component.Add(start);
            int reversed = 0;
            bool inconsistent = false;
            for (int i = 0; i < component.Count; i++)
            {
                int triangle = component[i];
                if (neighbours[triangle] == null) continue;
                foreach (var (next, flip) in neighbours[triangle])
                {
                    sbyte direction = flip ? (sbyte)-directions[triangle] : directions[triangle];
                    if (directions[next] == 0)
                    {
                        directions[next] = direction;
                        if (direction < 0) reversed++;
                        component.Add(next);
                    }
                    else if (directions[next] != direction) inconsistent = true;
                }
            }
            if (inconsistent) continue;

            // Preserve the majority orientation rather than reversing a whole shell.
            sbyte reverseDirection = reversed > component.Count / 2 ? (sbyte)1 : (sbyte)-1;
            foreach (int triangle in component)
            {
                if (directions[triangle] != reverseDirection) continue;
                var (submesh, offset) = triangles[triangle];
                var part = indices[submesh];
                (part[offset + 1], part[offset + 2]) = (part[offset + 2], part[offset + 1]);
                changed = true;
            }
        }
        if (!changed) return source;

        var repaired = Instantiate(source);
        repaired.name = source.name + " corrected faces";
        for (int submesh = 0; submesh < indices.Length; submesh++)
            if (indices[submesh] != null) repaired.SetTriangles(indices[submesh], submesh, false);
        repaired.RecalculateNormals();
        if (repaired.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0))
            repaired.RecalculateTangents();
        return repaired;
    }

    readonly Dictionary<Mesh, Mesh> reverseCollision = new Dictionary<Mesh, Mesh>();

    void AddModelColliders(bool twoSided = false)
    {
        foreach (var renderer in renderers)
        {
            if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;

            // The transparent whisker cards are decorative and sit outside the cat's body.
            var materials = renderer.sharedMaterials;
            if (materials.Length > 0 && materials.All(material => material && material.name == "whiskers"))
                continue;

            var mesh = renderer.GetComponent<MeshFilter>()?.sharedMesh;
            if (renderer is SkinnedMeshRenderer skin && skin.sharedMesh)
            {
                mesh = new Mesh { name = skin.sharedMesh.name + " blindbox collision pose" };
                skin.BakeMesh(mesh);
                ownedModelObjects.Add(mesh);
            }
            if (!mesh || mesh.vertexCount < 3) continue;

            var node = new GameObject("Blindbox mesh collision") { layer = 0 };
            node.transform.SetParent(renderer.transform, false);
            node.AddComponent<MeshCollider>().sharedMesh = mesh;
            if (!twoSided || !mesh.isReadable) continue;

            // Keep opposite faces in separate physics meshes so cooking cannot
            // merge coincident triangles on the thin castle parapets.
            if (!reverseCollision.TryGetValue(mesh, out var reverse))
            {
                var indices = mesh.triangles;
                for (int i = 0; i < indices.Length; i += 3)
                    (indices[i + 1], indices[i + 2]) = (indices[i + 2], indices[i + 1]);
                reverse = new Mesh { name = mesh.name + " reverse collision",
                    indexFormat = mesh.indexFormat, vertices = mesh.vertices, triangles = indices };
                reverseCollision.Add(mesh, reverse);
                ownedModelObjects.Add(reverse);
            }
            node.AddComponent<MeshCollider>().sharedMesh = reverse;
        }
    }

    void ReleaseOwnedModelObjects()
    {
        foreach (var mesh in ownedModelObjects)
            Destroy(mesh);
        reverseCollision.Clear();
        ownedModelObjects.Clear();
    }

    internal Transform Exhibit => display ? display.transform : null;

    // Query only the visible model. Temporary probes never participate in a physics step.
    internal bool PlanSlide(Vector3 start,Vector3 incoming,float reach,out float contact,out float recoil,out Vector3 exit,out Vector3 normal)
    {
        contact=float.PositiveInfinity;recoil=0;exit=incoming;normal=Vector3.up;
        if(!display)return false;
        var probes=new HashSet<Collider>();
        try{
            foreach(var r in renderers){
                if(!r || !r.enabled || !r.gameObject.activeInHierarchy)continue;
                var f=r.GetComponent<MeshFilter>();
                if(!f || !f.sharedMesh)continue;
                var node=new GameObject("Exhibit sweep"){layer=2};
                node.transform.SetParent(r.transform,false);
                var shape=node.AddComponent<MeshCollider>();
                shape.sharedMesh=f.sharedMesh;
                probes.Add(shape);
                if (reverseCollision.TryGetValue(f.sharedMesh, out var reverse))
                {
                    var back = new GameObject("Exhibit reverse sweep") { layer = 2 };
                    back.transform.SetParent(r.transform, false);
                    var other = back.AddComponent<MeshCollider>();
                    other.sharedMesh = reverse;
                    probes.Add(other);
                }
            }
            Physics.SyncTransforms();
            RaycastHit First(Vector3 from,Vector3 dir,float distance){
                RaycastHit nearest=default;
                foreach(var h in Physics.SphereCastAll(from,.84f,dir,distance,1<<2,QueryTriggerInteraction.Ignore))
                    if(probes.Contains(h.collider) && (!nearest.collider || h.distance<nearest.distance))nearest=h;
                return nearest;
            }
            var hit=First(start,incoming,reach);
            if(!hit.collider)return false;
            contact=Mathf.Max(.01f,hit.distance-.14f);
            normal=hit.normal;
            var at=start+incoming*contact;
            var side=Vector3.Cross(Vector3.up,incoming).normalized;
            float best=float.NegativeInfinity;
            // Prefer a grazing departure with forward momentum. Check the whole
            // outgoing leg so a second wing or tower cannot trap the player.
            // In a recessed corner let the compressed body spring a short
            // distance off the wall before taking the clear tangent.
            for(int back=0;back<=8;back++){
            float retreat=Mathf.Min(contact*.45f,back*.45f);
            for(int pitch=0;pitch<=60;pitch+=10)
            for(int yaw=-171;yaw<=171;yaw+=9){
                var flat=Quaternion.AngleAxis(yaw,Vector3.up)*Vector3.ProjectOnPlane(incoming,Vector3.up).normalized;
                var d=flat*Mathf.Cos(pitch*Mathf.Deg2Rad)+Vector3.up*Mathf.Sin(pitch*Mathf.Deg2Rad);
                float outward=Vector3.Dot(normal,d);
                if((back==0 && outward<-.15f) || Vector3.Dot(incoming,d)<-.45f)continue;
                float score=-retreat*.23f+Vector3.Dot(incoming,d)-.65f*Mathf.Abs(outward-.13f)-.23f*d.y-.55f*Mathf.Max(0,-Vector3.Dot(incoming,d))+.015f*Vector3.Dot(side,d);
                if(score<=best || First(at-incoming*retreat,d,reach*3).collider)continue;
                best=score;exit=d;recoil=retreat;
            }
            if(best>.5f)break;
            }
            if(float.IsNegativeInfinity(best))exit=-incoming;
            return true;
        }finally{
            foreach(var c in probes){c.enabled=false;Destroy(c.gameObject);}
        }
    }

    internal bool TryBounds(out Bounds bounds)
    {
        bounds = default;
        if (renderers == null || renderers.Length == 0) return false;
        bounds = renderers[0].bounds;
        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
        return true;
    }

    void OnDestroy()
    {
        ReleaseOwnedModelObjects();
        SetPanel(false);
    }

    void Update()
    {
        if (director && director.IsSpawned && director.PhysicsHay != null &&
            (roundField != director.PhysicsHay || roundSeed != director.LayoutSeed))
            Begin(director,director.LayoutSeed);
        if (models == null || FilmCameraController.IsActive || MarketingStagingController.IsActive)
        {
            SetPanel(false);
            return;
        }
        if (Keyboard.current?.f7Key.wasPressedThisFrame == true) SetPanel(!panel);
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) SetPanel(false);
    }

    void SetPanel(bool open)
    {
        if (panel == open) return;
        panel = open;
        if (open)
        {
            previousLock = Cursor.lockState;
            previousVisibility = Cursor.visible;
        }
        Cursor.lockState = open ? CursorLockMode.None : previousLock;
        Cursor.visible = open || previousVisibility;
    }

    void OnGUI()
    {
        if (!panel) return;
        GUILayout.BeginArea(new Rect(24, 24, 360, Mathf.Min(620, Screen.height - 48)), GUI.skin.box);
        GUILayout.Label("Blindbox model inspection");
        if (GUILayout.Button("Return to round model")) Show(roundModel);
        scroll = GUILayout.BeginScrollView(scroll);
        foreach (var model in models)
            if (GUILayout.Button(model.Replace('-', ' '))) Show(model);
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }
}

internal sealed class BlindboxPortraitLifetime : MonoBehaviour
{
    GameObject stage;
    Camera lens;
    RenderTexture target;
    public void Bind(GameObject studio, Camera cam, RenderTexture rt)
    {
        stage = studio; lens = cam; target = rt;
        StartCoroutine(Freeze());
    }
    System.Collections.IEnumerator Freeze()
    {
        yield return new WaitForEndOfFrame();
        if (stage) stage.SetActive(false);
    }
    void OnDestroy()
    {
        if (lens) lens.targetTexture = null;
        if (stage) Destroy(stage);
        if (target) { target.Release(); Destroy(target); }
    }
}

internal sealed class BuriedCottage : MonoBehaviour
{
    HayHeightfield heap;
    readonly System.Collections.Generic.Dictionary<int,int> floor = new();
    readonly System.Collections.Generic.List<UnityEngine.Object> owned = new();
    Transform exterior;
    static BuriedCottage active;
    Material[] paint;
    static readonly string[] colors = { "815139","B84930","A98465","FFE1A2","7AC9DA","FFF2CA","427B79","693E2D" };

    internal static GameObject Create(Transform parent, HayHeightfield field, Vector3 center, float radius, float height)
    {
        var root = new GameObject("Cartoon cottage");
        root.transform.SetParent(parent,false);
        center.y = field.GroundHeight(center);
        root.transform.position = center;
        // Keep a walkable doorway even on smaller piles. Anchor to terrain on reload.
        root.transform.localScale = Vector3.one * Mathf.Clamp(Mathf.Min(radius*.069f,height*.109f),1f,1.55f);
        var room = root.AddComponent<BuriedCottage>();
        room.heap = field;
        room.Build();
        room.Bind();
        return root;
    }

    Transform Group(string label)
    {
        var node = new GameObject(label).transform;
        node.SetParent(transform,false);
        return node;
    }

    void Build()
    {
        exterior = Group("House exterior");
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        paint = colors.Select(hex => {
            ColorUtility.TryParseHtmlString("#"+hex,out var color);
            var mat = new Material(shader) { color=color };
            mat.SetFloat("_Smoothness",.08f);
            mat.SetFloat("_Cull",0);
            owned.Add(mat);
            return mat;
        }).ToArray();
        var bytes = Resources.Load<TextAsset>("BlindboxModels/cartoon-house/Shell");
        using var reader = new System.IO.BinaryReader(new System.IO.MemoryStream(bytes.bytes));
        var vertices = new System.Collections.Generic.List<Vector3>();
        var faces = new int[paint.Length][];
        for (int i=0;i<paint.Length;i++)
        {
            int count=reader.ReadInt32();
            faces[i]=Enumerable.Range(vertices.Count,count).ToArray();
            for(int j=0;j<count;j++)
                vertices.Add(new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle()));
        }
        var mesh = new Mesh { name="Cartoon house with open entrance" };
        owned.Add(mesh);
        mesh.SetVertices(vertices);
        mesh.subMeshCount=faces.Length;
        for(int i=0;i<faces.Length;i++) mesh.SetTriangles(faces[i],i,false);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        exterior.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        exterior.gameObject.AddComponent<MeshRenderer>().sharedMaterials=paint;

        foreach(float side in new[]{-1f,1f})
            Trim(exterior,new Vector3(side*1.55f,1.51f,-3.51f),new Vector3(.2f,3.02f,.38f),6);
        Trim(exterior,new Vector3(0,3.04f,-3.51f),new Vector3(3.48f,.26f,.4f),6);
    }

    void Trim(Transform parent,Vector3 position,Vector3 size,int color)
    {
        var piece=GameObject.CreatePrimitive(PrimitiveType.Cube);
        piece.transform.SetParent(parent,false);
        piece.transform.localPosition=position;
        piece.transform.localScale=size;
        piece.GetComponent<Collider>().enabled=false;
        piece.GetComponent<Renderer>().sharedMaterial=paint[color];
    }

    void Bind()
    {
        floor.Clear();
        int depth=heap.UnitsForHeight(3.48f * transform.lossyScale.y);
        Vector3 min=transform.TransformPoint(new Vector3(-3.08f,0,-3.32f));
        Vector3 max=transform.TransformPoint(new Vector3(2.9f,0,6.7f));
        for(int z=0;z<heap.Width;z++)
        {
            float wz=heap.Origin.z+(z+.5f)*HayHeightfield.CellSize;
            if(wz<min.z || wz>max.z) continue;
            for(int x=0;x<heap.Width;x++)
            {
                float wx=heap.Origin.x+(x+.5f)*HayHeightfield.CellSize;
                if (wz < transform.position.z - 1.95f*transform.lossyScale.z && Mathf.Abs(wx-transform.position.x)<1.45f*transform.lossyScale.x) continue;
                if(wx>=min.x && wx<=max.x) floor[z*heap.Width+x]=depth;
            }
        }
        heap.roomFloor=floor;
        heap.roomOccupied=false;
    }

    internal void Observe(Vector3 feet)
    {
        var p=transform.InverseTransformPoint(feet);
        bool low=p.y<3.85f && p.y> -1.5f;
        bool inRoom=low && p.x> -3.18f && p.x<3f && p.z> -3.38f && p.z<6.85f;
        // Standing on the packed hay above the room does not unlock an outdoor blast.
        heap.roomOccupied=inRoom && (heap.roomOccupied || p.y<1.5f);
    }

    // Only shorten the broadcast camera arm. The building and gameplay aim stay intact.
    internal static void FrameInterior(Vector3 feet, ref Vector3 eye, ref Quaternion rotation)
    {
        if (!active) return;
        var tr=active.transform;
        Vector3 p=tr.InverseTransformPoint(feet);
        if(p.x < -3.18f || p.x > 3f || p.z < -3.38f || p.z > 6.85f || p.y < -1.5f || p.y > 3.85f) return;
        Vector3 target=feet+Vector3.up*1.25f;
        Vector3 start=tr.InverseTransformPoint(target);
        Vector3 delta=tr.InverseTransformPoint(eye)-start;
        float limit=1f;
        void Plane(float origin,float travel,float boundary)
        {
            if(Mathf.Abs(travel)>.0001f)
                limit=Mathf.Min(limit,Mathf.Max(0f,(boundary-origin)/travel));
        }
        Plane(start.x,delta.x,delta.x>0?2.96f:-3.15f);
        if(delta.y>0) Plane(start.y,delta.y,3.55f);
        if(delta.z>0) Plane(start.z,delta.z,6.78f);
        else if(delta.z<-.0001f)
        {
            Vector3 crossing=start+delta*((-3.49f-start.z)/delta.z);
            if(Mathf.Abs(crossing.x)>1.31f || crossing.y>2.78f || crossing.y<0)
                Plane(start.z,delta.z,-3.4f);
        }
        if(limit>=1f)return;
        float distance=Vector3.Distance(target,eye);
        if(distance<.01f)return;
        float fraction=Mathf.Max(.01f,limit-.18f/distance);
        eye=Vector3.Lerp(target,eye,fraction);
        rotation=Quaternion.Slerp(rotation,Quaternion.LookRotation(target-eye),1f-fraction);
    }
    void Update()
    {
        var view=FarmBroadcastView.LocalView;
        if(view) Observe(view.transform.position);
        else heap.roomOccupied=false;
    }

    void OnEnable()
    {
        active=this;
        // Restore objects already loaded when the editor refreshes the scripts.
        var shell=transform.Find("House exterior");
        if(shell) shell.gameObject.SetActive(true);
        var oldBase=transform.Find("Interior wall bases");
        if(oldBase) oldBase.gameObject.SetActive(false);
        if(heap!=null) Bind();
    }
    void OnDisable()
    {
        if(active==this) active=null;
        if(heap!=null && heap.roomFloor==floor){heap.roomFloor=null;heap.roomOccupied=false;}
    }
    void OnDestroy(){foreach(var asset in owned) if(asset) Destroy(asset);}
}
