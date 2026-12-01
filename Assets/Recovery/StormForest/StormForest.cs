using System.Collections.Generic;
using UnityEngine;

// A single motion per tree keeps trunks, snow and ornaments attached while flying.
public static class StormForest
{
    sealed class Tree
    {
        public Vector3 root, offset, size;
        public Quaternion turn, rest;
        public float seed, growth, caughtAt = -1f;
        public Transform placed;
        public Matrix4x4 delta;
    }
    static Component owner;
    static readonly List<Tree> trees = new List<Tree>();
    static readonly Dictionary<Matrix4x4,Tree> pieces = new Dictionary<Matrix4x4,Tree>();
    static int frame = -1;
    static float ended;
    static Vector3 center;
    public static bool Active => trees.Count != 0;
    public static bool Growing => Active && ended >= 0;
    public static int Count => trees.Count;

    public static void Begin(Component storm)
    {
        Reset();
        owner = storm;
        center = storm.transform.position;

        ended = -1;
        foreach (var root in storm.gameObject.scene.GetRootGameObjects())
        {
            var belt = root.transform.Find("Natural Boundary");
            if (!belt) continue;
            foreach (Transform t in belt)
            {
                if (!IsTree(t.name)) continue;
                var tree = Add(t.position);
                tree.placed = t;
                tree.rest = t.rotation;
                tree.size = t.localScale;
            }
        }
    }
    public static bool IsTree(string name)
    {
        var n = name.ToLowerInvariant();
        return n.Contains("pine") || n.Contains("fir") || n.Contains("tree") || n.Contains("spruce") || n.Contains("birch") || n.Contains("oak");
    }
    static Tree Add(Vector3 root)
    {
        var t = new Tree { root = root, seed = Mathf.Repeat(root.x*.437f + root.z*.613f, 6.28f), delta = Matrix4x4.identity };
        trees.Add(t);
        return t;
    }
    public static void Register(Matrix4x4 placement, Matrix4x4[] parts)
    {
        if (parts.Length == 0) return;
        var t = Add(placement.GetColumn(3));
        foreach (var part in parts) pieces[placement * part] = t;
    }
    public static Matrix4x4 Pose(Matrix4x4 original)
    {
        return pieces.TryGetValue(original, out var t) ? t.delta * original : original;
    }
    public static void Tick()
    {
        if (!Active || frame == Time.frameCount) return;
        frame = Time.frameCount;
        float now = Time.unscaledTime;
        if (owner) center = owner.transform.position;
        else if (ended < 0) ended = now;
        if (ended >= 0 && now-ended >= 3.6f) { Reset(); return; }
        foreach (var t in trees)
        {
            if (t.caughtAt < 0f)
            {
                const float treePickupRadius = 35f;
                var distance = Vector3.ProjectOnPlane(t.root - center, Vector3.up);
                if (ended >= 0f || distance.sqrMagnitude > treePickupRadius * treePickupRadius)
                    continue;
                t.caughtAt = now;
            }
            if (ended < 0)
            {
                float age = Mathf.Max(0, now-t.caughtAt-.18f*t.seed);
                float lift = Mathf.SmoothStep(0,1,age/1.5f);
                float angle = t.seed + age*1.9f;
                var wind = Vector3.ProjectOnPlane(center-t.root,Vector3.up);
                wind = Vector3.ClampMagnitude(wind,12f);
                t.offset = lift*(wind + new Vector3(Mathf.Sin(angle)*4f,9f+t.seed+Mathf.Sin(angle*.7f)*2f,Mathf.Cos(angle)*4f));
                t.turn = Quaternion.Euler(lift*(28f+Mathf.Sin(angle)*24f), age*83f, lift*Mathf.Cos(angle)*37f);
                t.growth = 1;
            }
            else
            {
                float age = now-ended;
                if (age < .45f) t.growth = 1-Mathf.SmoothStep(0,1,age/.45f);
                else
                {
                    t.turn = Quaternion.identity;
                    t.growth = Mathf.SmoothStep(0,1,(age-.45f-.11f*t.seed)/2.35f);
                    t.offset = Vector3.down*(1-t.growth)*.55f;
                }
            }
            t.delta = Matrix4x4.TRS(t.root+t.offset,t.turn,Vector3.one*t.growth)*Matrix4x4.Translate(-t.root);
            if (t.placed)
            {
                t.placed.SetPositionAndRotation(t.root+t.offset,t.turn*t.rest);
                t.placed.localScale=t.size*t.growth;
            }
        }
    }
    static void Reset()
    {
        foreach (var t in trees) if(t.placed) {
            t.placed.SetPositionAndRotation(t.root,t.rest);
            t.placed.localScale=t.size;
        }
        trees.Clear(); pieces.Clear(); owner=null; frame=-1;
    }
}
