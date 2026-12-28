using HayTool = NeedleInAHaystack.Gameplay.HayTool;
using System.Collections.Generic;
using UnityEngine;

public sealed class DigOddity : MonoBehaviour
{
    // Longest dimension in world units. Keep small foods readable during flight.
    static readonly (string path, float length)[] Items = {
        ("food/banana", .50f),
        ("food/burger-cheese-double", .46f),
        ("food/donut-sprinkles", .40f),
        ("food/pizza", .72f),
        ("food/watermelon", .78f),
        ("furniture/toilet", 1.08f),
        ("furniture/bathtub", 1.75f),
        ("furniture/televisionVintage", .94f),
        ("furniture/kitchenFridge", 1.90f),
        ("furniture/loungeSofa", 2.10f)
    };
    // Cosmetic rolls must not change gameplay randomness.
    static readonly System.Random Rolls = new System.Random();
    // Warm one copy of each prop. Additional copies are built only when needed.
    static readonly DigOddity[] Pool = new DigOddity[30];
    static int last = -1;
    static long launchSequence;
    long launchOrder;
    internal static System.Collections.IEnumerator WarmUp()
    {
        for (int i = 0; i < Items.Length; i++)
        {
            yield return null;
            if (Pool[i]) continue;
            var request = Resources.LoadAsync<GameObject>("DigOddities/" + Items[i].path);
            yield return request;
            if (!Pool[i] && request.asset is GameObject prefab)
                Pool[i] = Build(i, prefab);
        }
    }
    static double playerIntervalStart = -1;
    static float intervalRoll;
    static int flameRemaining = Rolls.Next(3, 6);
    const float VisibleSeconds = 5f;

    Vector3 origin;
    Vector3 velocity, spin;
    Vector3 acceleration = Vector3.down * Gravity;
    Quaternion startRotation;
    float born, flightSeconds, radius;
    Camera viewer;
    CapsuleCollider playerBody;
    MeshRenderer visual;
    bool avoiding;
    float visibility;
    float halfHeight, nextSupportCheck, supportY;
    bool resting;
    Quaternion upright;
    const float Gravity = 9.81f * 1.15f;

    static float Range(float min, float max) => Mathf.Lerp(min, max, (float)Rolls.NextDouble());

    public static void TryShow(Vector3 point, Camera camera = null, float spraySide = 0f, float heightScale = 1f, HayTool tool = HayTool.Hands)
    {
        if (Application.isBatchMode) return;
        double now = Time.timeAsDouble;
        // Keep elapsed time and the same random roll when switching tools.
        if (playerIntervalStart < 0)
        {
            playerIntervalStart = now;
            intervalRoll = Range(0f, 1f);
        }
        float seconds = tool switch
        {
            HayTool.Shovel => Mathf.Lerp(4f, 10f, intervalRoll),
            HayTool.Blower => Mathf.Lerp(3f, 7f, intervalRoll),
            HayTool.Laser => Mathf.Lerp(2f, 5f, intervalRoll),
            HayTool.BaleLauncher => Mathf.Lerp(1f, 3f, intervalRoll),
            HayTool.GravityHarvester => Mathf.Lerp(.8f, 2f, intervalRoll),
            _ => Mathf.Lerp(5f, 15f, intervalRoll)
        };
        if (now - playerIntervalStart < seconds) return;
        playerIntervalStart = now;
        intervalRoll = Range(0f, 1f);
        ShowBurst(point, camera, spraySide, heightScale, true);
    }

    internal static void OnCloneClear(Vector3 point, Camera camera, ref int remaining)
    {
        if (Application.isBatchMode) return;
        if (remaining <= 0) remaining = Rolls.Next(3, 6);
        if (--remaining > 0) return;
        ShowBurst(point, camera, 0f, 1f, true);
    }

    public static void OnFlameClear(Vector3 point, Camera camera)
    {
        if (Application.isBatchMode || --flameRemaining > 0) return;
        flameRemaining = Rolls.Next(3, 6);
        ShowBurst(point, camera, 0f, 1f, true);
    }

    // Large clears bypass hand counters. Keep their landings close to the cleared area.
    public static void OnBlastClear(Vector3 point)
    {
        if (Application.isBatchMode) return;
        int count = Rolls.Next(5) == 0 ? 2 : 1;
        float angle = Range(0f, 360f);
        for (int i = 0; i < count; i++)
            AreaLaunch(point, angle + i * 180f, Range(1.3f, 2.5f));
    }

    public static void AreaLaunch(Vector3 point, float yaw, float speed)
    {
        if (Application.isBatchMode) return;
        Launch(point, yaw, 1f, Camera.main, 1f, areaSpeed: speed);
    }

    static void ShowBurst(Vector3 point, Camera camera, float spraySide, float heightScale, bool allowPair)
    {
        bool pair = allowPair && Rolls.Next(5) == 0;
        if (!camera) camera = Camera.main;
        float side = spraySide != 0f ? spraySide : (Rolls.Next(2) == 0 ? -1f : 1f);
        if (camera && !pair)
        {
            float x = camera.WorldToViewportPoint(point).x;
            if (x < .38f) side = 1f;
            if (x > .62f) side = -1f;
        }
        float yaw = camera ? camera.transform.eulerAngles.y : 0f;
        bool lowBack = !pair && Rolls.Next(4) == 0;
        bool vertical = !pair && !lowBack && Rolls.Next(3) == 0;
        Launch(point, yaw, side, camera, heightScale, vertical, lowBack);
        if (pair) Launch(point, yaw, -side, camera, heightScale);
    }

    static void Launch(Vector3 point, float yaw, float side, Camera view, float heightScale, bool vertical = false, bool lowBack = false, float areaSpeed = 0f)
    {
        // Prefer the first available set of ten. Allow a repeat only if
        // every other model is airborne, so all thirty slots remain usable.
        int slot = -1, fallback = -1;
        for (int start = 0; start < Pool.Length && slot < 0; start += Items.Length)
        {
            int available = 0;
            for (int i = start; i < Mathf.Min(start + Items.Length, Pool.Length); i++)
            {
                if (Pool[i] && Pool[i].gameObject.activeSelf) continue;
                if (i % Items.Length == last)
                {
                    if (fallback < 0) fallback = i;
                    continue;
                }
                if (Rolls.Next(++available) == 0) slot = i;
            }
        }
        if (slot < 0) slot = fallback;
        if (slot < 0)
        {
            // All slots are active. Sequence numbers distinguish launches in the same frame.
            slot = 0;
            for (int i = 1; i < Pool.Length; i++)
                if (Pool[i].launchOrder < Pool[slot].launchOrder) slot = i;
        }
        int index = slot % Items.Length;
        last = index;
        var fx = Pool[slot];
        if (!fx)
        {
            // An early dig can beat the asynchronous warm-up.
            var prefab = Resources.Load<GameObject>("DigOddities/" + Items[index].path);
            if (!prefab) return;
            Pool[slot] = fx = Build(index, prefab);
            if (!fx) return;
        }
        fx.acceleration = Vector3.down * Gravity;
        fx.origin = point;
        fx.born = Time.time;
        fx.launchOrder = ++launchSequence;
        // Drift back toward the player while preserving lift and lateral spread.
        var heading = Quaternion.Euler(0, yaw, 0);
        float lift = lowBack ? Range(3.4f, 4.2f) : Range(6.8f, 8.2f);
        fx.flightSeconds = 2f * lift / Gravity;
        float backward = lowBack ? Range(3.8f, 4.8f) : vertical ? Range(.35f, .55f) : Range(.65f, 1f);
        fx.velocity = heading * new Vector3((vertical || lowBack) ? 0f : side * Range(3.2f, 4.6f), lift, -backward);
        if (areaSpeed > 0f)
            fx.velocity = heading * new Vector3(0f, lift, areaSpeed);
        fx.spin = new Vector3(Range(-240, 240), Range(-190, 190), -side * Range(300, 520));
        fx.startRotation = Quaternion.Euler(15, yaw + Range(-45, 45), side * 18);
        fx.viewer = view;
        var network = Unity.Netcode.NetworkManager.Singleton;
        var player = network && network.IsClient ? network.LocalClient?.PlayerObject : null;
        fx.playerBody = player ? player.GetComponent<CapsuleCollider>() : null;
        fx.avoiding = false;
        fx.resting = false;
        fx.nextSupportCheck = 0;
        fx.supportY = float.NegativeInfinity;
        fx.upright = Quaternion.Euler(0f, yaw + Range(-45f, 45f), 0f);
        // Keep gravity natural. Double height needs sqrt(2) lift and flight time.
        // Spread the same horizontal travel and spin over the longer arc.
        if (heightScale != 1f)
        {
            float durationScale = Mathf.Sqrt(heightScale);
            fx.flightSeconds *= durationScale;
            fx.velocity.x /= durationScale;
            fx.velocity.z /= durationScale;
            fx.velocity.y *= durationScale;
            fx.spin /= durationScale;
        }
        if (view) fx.SteerClear(side, heading);
        fx.transform.SetPositionAndRotation(fx.origin, fx.startRotation);
        fx.ApplyScale(1f, true);
        fx.gameObject.SetActive(true);
    }

    // Build once per model during staggered warm-up. All pool copies share the result.
    static readonly Mesh[] Meshes = new Mesh[Items.Length];
    static readonly Material[] Surfaces = new Material[2];

    static DigOddity Build(int index, GameObject prefab)
    {
        bool food = Items[index].path.StartsWith("food/", System.StringComparison.Ordinal);
        int kit = food ? 0 : 1;
        if (!Surfaces[kit])
        {
            var shader = Resources.Load<Shader>("DigOddityToon");
            if (!shader) return null;
            var surface = new Material(shader) { hideFlags = HideFlags.DontSave };
            if (food) surface.SetTexture("_BaseMap", Resources.Load<Texture2D>("DigOddities/food/Textures/colormap"));
            Surfaces[kit] = surface;
        }
        if (!Meshes[index])
        {
            var source = Instantiate(prefab);
            try { Meshes[index] = Combine(source, food); }
            finally { source.SetActive(false); Destroy(source); }
        }
        var mesh = Meshes[index];
        var root = new GameObject("Dig surprise");
        root.SetActive(false);
        var fx = root.AddComponent<DigOddity>();
        var model = new GameObject("Combined");
        model.transform.SetParent(root.transform, false);
        model.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = model.AddComponent<MeshRenderer>();
        fx.visual = renderer;
        renderer.sharedMaterial = Surfaces[kit];
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        var bounds = mesh.bounds;
        float size = Items[index].length * (food ? 2f : 2f / 3f);
        float scale = size / Mathf.Max(.001f, bounds.size.x, bounds.size.y, bounds.size.z);
        model.transform.localPosition = -bounds.center * scale;
        model.transform.localScale = Vector3.one * scale;
        fx.radius = bounds.extents.magnitude * scale;
        fx.halfHeight = bounds.extents.y * scale;
        return fx;
    }

    static Mesh Combine(GameObject source, bool food)
    {
        var positions = new List<Vector3>();
        var normals = new List<Vector3>();
        var uv = new List<Vector2>();
        var colors = new List<Color>();
        var triangles = new List<int>();
        var remap = new Dictionary<int, int>();
        foreach (var part in source.GetComponentsInChildren<MeshRenderer>())
        {
            if (!part.enabled) continue;
            var mesh = part.GetComponent<MeshFilter>().sharedMesh;
            var vertices = mesh.vertices;
            var directions = mesh.normals;
            var coords = mesh.uv;
            var slots = part.sharedMaterials;
            var matrix = part.transform.localToWorldMatrix;
            var normalMatrix = matrix.inverse.transpose;
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                var mat = sub < slots.Length ? slots[sub] : null;
                Color tint = !food && mat && (mat.HasProperty("_BaseColor") || mat.HasProperty("_Color"))
                    ? mat.color : Color.white;
                if (QualitySettings.activeColorSpace == ColorSpace.Linear) tint = tint.linear;
                // Split shared vertices at material boundaries to keep furniture colors sharp.
                remap.Clear();
                var indices = mesh.GetTriangles(sub);
                if (matrix.determinant < 0f) System.Array.Reverse(indices);
                foreach (int i in indices)
                {
                    if (!remap.TryGetValue(i, out int mapped))
                    {
                        mapped = positions.Count;
                        remap.Add(i, mapped);
                        positions.Add(matrix.MultiplyPoint3x4(vertices[i]));
                        normals.Add(normalMatrix.MultiplyVector(directions[i]).normalized);
                        uv.Add(i < coords.Length ? coords[i] : Vector2.zero);
                        colors.Add(tint);
                    }
                    triangles.Add(mapped);
                }
            }
        }
        var result = new Mesh { name = source.name + " combined", hideFlags = HideFlags.DontSave };
        if (positions.Count > 65535) result.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        result.SetVertices(positions);
        result.SetNormals(normals);
        result.SetUVs(0, uv);
        result.SetColors(colors);
        result.SetTriangles(triangles, 0);
        result.UploadMeshData(true);
        return result;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSession()
    {
        playerIntervalStart = -1;
        flameRemaining = Rolls.Next(3, 6);
        last = -1;
        launchSequence = 0;
        System.Array.Clear(Pool, 0, Pool.Length);
        foreach (var mesh in Meshes) if (mesh) Destroy(mesh);
        foreach (var material in Surfaces) if (material) Destroy(material);
        System.Array.Clear(Meshes, 0, Meshes.Length);
        System.Array.Clear(Surfaces, 0, Surfaces.Length);
    }

    // Test the full rotating model, including the descending part of the arc.
    void SteerClear(float side, Quaternion heading)
    {
        Vector3 eye = viewer.transform.position;
        float clearance = radius + viewer.nearClipPlane + .85f;
        for (int i = 1; i <= 24; i++)
        {
            float t = flightSeconds * i / 24f;
            Vector3 offset = origin - eye + velocity * t + acceleration * (.5f * t * t);
            if (offset.sqrMagnitude >= clearance * clearance) continue;
            Vector3 local = Quaternion.Inverse(heading) * velocity;
            local.z = Mathf.Max(local.z, .15f);
            local.x = side * Mathf.Max(2.6f, Mathf.Abs(local.x));
            velocity = heading * local;
            break;
        }
    }

    // Always test the full-size prop. Shrinking it must never clear its own overlap.
    void ApplyScale(float scale, bool launching = false)
    {
        Vector3 center = transform.position;
        float gap = float.PositiveInfinity;
        if (viewer)
            gap = Vector3.Distance(center, viewer.transform.position) - viewer.nearClipPlane - radius - .12f;
        if (playerBody && playerBody.enabled && playerBody.gameObject.activeInHierarchy)
            gap = Mathf.Min(gap, Vector3.Distance(center, playerBody.ClosestPoint(center)) - radius);

        // Separate enter and exit distances prevent toggling as the character walks.
        avoiding = gap < (avoiding ? .28f : .025f);
        float target = avoiding ? 0f : 1f;
        visibility = launching ? target : Mathf.MoveTowards(visibility, target,
            Time.deltaTime / (avoiding ? .09f : .16f));
        float shown = scale * Mathf.SmoothStep(0f, 1f, visibility);
        bool visible = shown > .005f;
        if (visual.enabled != visible) visual.enabled = visible;
        transform.localScale = Vector3.one * Mathf.Max(shown, .001f);
    }

    void LateUpdate()
    {
        float age = Time.time - born;
        if (age >= VisibleSeconds)
        {
            viewer = null;
            playerBody = null;
            gameObject.SetActive(false);
            return;
        }
        float shrink = Mathf.InverseLerp(VisibleSeconds - .25f, VisibleSeconds, age);
        float scale = Mathf.SmoothStep(1f, 0f, shrink);
        var position = transform.position;
        if (!resting)
        {
            // Continue descending below the launch elevation when the pile slopes away.
            position = origin + velocity * age + acceleration * (.5f * age * age);
            transform.rotation = startRotation * Quaternion.Euler(spin * age);
        }
        if (age >= flightSeconds * .5f)
        {
            if (age >= nextSupportCheck)
            {
                var pile = NeedleInAHaystack.Gameplay.HaystackDirector.ActiveLocalDirector;
                if (pile) supportY = pile.OdditySupport(position);
                nextSupportCheck = age + (resting ? .15f : .04f);
            }
            float target = supportY + halfHeight * scale;
            if (resting || position.y <= target)
            {
                resting = true;
                position.y = target;
                transform.rotation = upright;
            }
            else if (position.y - target < 1f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, upright, 1f - (position.y - target));
            }
        }
        transform.position = position;
        ApplyScale(scale);
    }
}
