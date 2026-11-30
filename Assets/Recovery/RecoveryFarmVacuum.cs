using System.Collections.Generic;
using UnityEngine;

// The six serialized parts share the authored hand, collision and suction anchors.
internal static class RecoveryFarmVacuum
{
    static readonly Dictionary<string, Material> finishes = new Dictionary<string, Material>();
    static readonly HashSet<Mesh> fitted = new HashSet<Mesh>();
    static readonly Dictionary<string, Color32> palette = new Dictionary<string, Color32> {
        {"Object_4",new Color32(91,143,114,255)},  // enamel collector
        {"Object_5",new Color32(235,179,76,255)},  // fastening bands
        {"Object_7",new Color32(165,180,163,255)}, // galvanized nozzle
        {"Object_8",new Color32(48,62,56,255)},   // recessed openings
        {"Object_10",new Color32(160,98,53,255)},  // wood carry grip
        {"Object_11",new Color32(76,84,76,255)}    // feet and ferrule
    };
    internal static void Apply(Transform root)
    {
        var model = root.Find("vacuum");
        if (!model) return;
        foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!palette.TryGetValue(renderer.name,out var tone)) continue;
            if (!finishes.TryGetValue(renderer.name,out var material) || !material) {
                var shader=Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (!shader) continue;
                material=new Material(shader){name="Farm vacuum "+renderer.name,hideFlags=HideFlags.DontSave};
                material.color=tone;
                if(material.HasProperty("_BaseColor"))material.SetColor("_BaseColor",tone);
                if(material.HasProperty("_Smoothness"))material.SetFloat("_Smoothness",.12f);
                finishes[renderer.name]=material;
            }
            renderer.sharedMaterial=material;
            var filter=renderer.GetComponent<MeshFilter>();
            if(filter && filter.sharedMesh && filter.sharedMesh.isReadable && fitted.Add(filter.sharedMesh))
                filter.sharedMesh.RecalculateBounds();
        }
    }
}
