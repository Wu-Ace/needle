using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

internal static class RecoveryWinterNature
{
    private static readonly Regex SourceName = new Regex(@"^(Pine|Fir|Stone)(\d+)_LOD\d+$");
    private static readonly Dictionary<(Mesh, bool, int), Mesh> Fitted = new Dictionary<(Mesh, bool, int), Mesh>();
    private static readonly Dictionary<(bool, int), (Mesh Mesh, Material[] Materials)> Models =
        new Dictionary<(bool, int), (Mesh, Material[])>();
    private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

    internal static bool TryReplace(Mesh source, out Mesh mesh, ref Material[] materials)
    {
        mesh = source;
        var match = SourceName.Match(source.name);
        if (!match.Success) return false;
        bool tree = match.Groups[1].Value != "Stone";
        int index = (int.Parse(match.Groups[2].Value) - 1 + (match.Groups[1].Value == "Fir" ? 2 : 0)) % 5 + 1;
        var model = Load(tree, index);
        if (!model.Mesh) return false;
        var key = (source, tree, index);
        if (!Fitted.TryGetValue(key, out mesh) || !mesh)
        {
            var target = source.bounds;
            var original = model.Mesh.bounds;
            float scale = tree ? target.size.y / Mathf.Max(.001f, original.size.y) :
                Mathf.Max(target.size.x, target.size.z) / Mathf.Max(.001f, Mathf.Max(original.size.x, original.size.z));
            var origin = new Vector3(original.center.x, original.min.y, original.center.z);
            var foot = new Vector3(target.center.x, target.min.y, target.center.z);
            mesh = UnityEngine.Object.Instantiate(model.Mesh);
            mesh.name = "Winter " + source.name;
            var vertices = mesh.vertices;
            for (int i = 0; i < vertices.Length; i++) vertices[i] = (vertices[i] - origin) * scale + foot;
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
            Fitted[key] = mesh;
        }
        materials = model.Materials;
        return true;
    }

    internal static (Mesh Mesh, Material[] Materials) Load(bool tree, int index)
    {
        var key = (tree, index);
        if (Models.TryGetValue(key, out var cached)) return cached;
        var prefab = Resources.Load<GameObject>("WinterNature/" + (tree ? "PineTree_" : "Rock_") + index);
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        var filter = prefab ? prefab.GetComponentInChildren<MeshFilter>() : null;
        if (!filter || !filter.sharedMesh || !shader) return default;
        var materials = filter.GetComponent<MeshRenderer>().sharedMaterials;
        for (int i = 0; i < materials.Length; i++)
        {
            string name = materials[i].name.Replace('_', ' ');
            if (!Materials.TryGetValue(name, out var material))
            {
                bool needles = name.Contains("Needles");
                bool snow = name.StartsWith("Snow", StringComparison.Ordinal);
                if (needles)
                {
                    material = Resources.Load<Material>("WinterNature/" + (snow ? "Snow Needles" : "Pine Needles"));
                    if (!material) return default;
                }
                else
                {
                    material = new Material(shader) { name = name, enableInstancing = true };
                    material.SetFloat("_Smoothness", .08f);
                    material.SetColor("_BaseColor", snow ? new Color(.88f, .94f, 1f) : Color.white);
                    if (!snow)
                        material.SetTexture("_BaseMap", Resources.Load<Texture2D>("WinterNature/" +
                            (name.Contains("Bark") ? "PineTree_Bark" : "Rocks")));
                }
                Materials[name] = material;
            }
            materials[i] = material;
        }
        // The FBX can store its up-axis correction on the imported object.
        // Our renderers draw the mesh directly, so bake that transform into it.
        return Models[key] = (BakeImportedTransform(filter), materials);
    }

    private static Mesh BakeImportedTransform(MeshFilter filter)
    {
        Matrix4x4 transform = filter.transform.localToWorldMatrix;
        if (transform == Matrix4x4.identity) return filter.sharedMesh;

        var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
        mesh.name = filter.sharedMesh.name + " (Unity axes)";
        var vertices = mesh.vertices;
        var normals = mesh.normals;
        var tangents = mesh.tangents;
        Matrix4x4 normalTransform = transform.inverse.transpose;
        bool mirrored = transform.determinant < 0f;
        for (int i = 0; i < vertices.Length; i++) vertices[i] = transform.MultiplyPoint3x4(vertices[i]);
        for (int i = 0; i < normals.Length; i++) normals[i] = normalTransform.MultiplyVector(normals[i]).normalized;
        for (int i = 0; i < tangents.Length; i++)
        {
            Vector4 tangent = tangents[i];
            Vector3 direction = transform.MultiplyVector(tangent).normalized;
            tangents[i] = new Vector4(direction.x, direction.y, direction.z, mirrored ? -tangent.w : tangent.w);
        }
        mesh.vertices = vertices;
        if (normals.Length > 0) mesh.normals = normals;
        if (tangents.Length > 0) mesh.tangents = tangents;
        if (mirrored)
        {
            for (int slot = 0; slot < mesh.subMeshCount; slot++)
            {
                int[] indices = mesh.GetTriangles(slot);
                for (int i = 0; i < indices.Length; i += 3)
                    (indices[i + 1], indices[i + 2]) = (indices[i + 2], indices[i + 1]);
                mesh.SetTriangles(indices, slot, false);
            }
        }
        mesh.RecalculateBounds();
        return mesh;
    }
}
