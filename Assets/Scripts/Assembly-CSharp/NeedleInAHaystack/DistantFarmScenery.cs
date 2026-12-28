using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
    public sealed class DistantFarmScenery : MonoBehaviour
    {
        private readonly Dictionary<Material, Material> materials = new Dictionary<Material, Material>();

        internal static void Add(Terrain mainTerrain)
        {
            var parent = mainTerrain.transform.root;
            var tiles = Terrain.activeTerrains.Where(tile => tile.gameObject.scene == mainTerrain.gameObject.scene
                && tile.name.StartsWith("Terrain Expansion - ", StringComparison.Ordinal)).ToArray();
            if (tiles.Length == 0)
                return;

            // Keep the foreground haze while leaving the outer farms visible.
            RenderSettings.fogEndDistance = Mathf.Max(RenderSettings.fogEndDistance, 350f);

            if (parent.Find("Distant Farm Buildings") != null)
                return;

            var root = new GameObject("Distant Farm Buildings");
            root.transform.SetParent(parent, false);
            root.AddComponent<DistantFarmScenery>().Populate(tiles);
        }

        private void Populate(Terrain[] terrain)
        {
            Group("North Farm", -44, 154, -14, ("BigBarn", 0, 0, 12), ("Silo", 14, 6, 12), ("SmallBarn", -12, 12, 6));
            Group("East Windmill", 169, 37, 66, ("Windmill", 0, 0, 15), ("OpenBarn", 13, -9, 7));
            Group("South Fields", 56, -205, 157, ("BigBarn", 0, 0, 14), ("WaterTower", -16, 9, 14), ("SmallBarn", 14, 7, 7));
            Group("West Farm", -155, -61, -73, ("SmallBarn", 0, 0, 8), ("Silo", -10, 8, 11), ("OpenBarn", 10, 12, 7));
            Group("Northwest Ridge", -147, 172, 30, ("TowerWindmill", 0, 0, 17), ("SmallBarn", 13, 9, 7));

            void Group(string name, float x, float z, float heading, params (string model, float x, float z, float height)[] entries)
            {
                var group = new GameObject(name);
                group.transform.SetParent(transform, false);
                group.transform.position = new Vector3(x, 0, z);
                group.transform.rotation = Quaternion.Euler(0, heading, 0);
                for (int i = 0; i < entries.Length; i++)
                {
                    var entry = entries[i];
                    var model = Resources.Load<GameObject>("DistantFarmBuildings/" + entry.model);
                    if (model == null)
                        continue;
                    var instance = Instantiate(model, group.transform);
                    instance.transform.localRotation = Quaternion.Euler(0, i == 1 ? 19 : i == 2 ? -11 : 0, 0);
                    var target = group.transform.TransformPoint(new Vector3(entry.x, 0, entry.z));
                    instance.transform.position = target;
                    var renderers = instance.GetComponentsInChildren<MeshRenderer>();
                    Bounds Measure()
                    {
                        var bounds = renderers[0].bounds;
                        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                        return bounds;
                    }
                    instance.transform.localScale = Vector3.one * (entry.height / Measure().size.y);
                    var bounds = Measure();
                    instance.transform.position += new Vector3(target.x - bounds.center.x, 0, target.z - bounds.center.z);
                    bounds = Measure();
                    var tile = terrain.FirstOrDefault(t => target.x >= t.transform.position.x &&
                        target.z >= t.transform.position.z && target.x < t.transform.position.x + t.terrainData.size.x &&
                        target.z < t.transform.position.z + t.terrainData.size.z);
                    if (tile == null)
                    {
                        Destroy(instance);
                        continue;
                    }
                    float ground = float.PositiveInfinity;
                    for (int ix = 0; ix <= 4; ix++)
                    for (int iz = 0; iz <= 4; iz++)
                    {
                        var sample = new Vector3(Mathf.Lerp(bounds.min.x, bounds.max.x, ix / 4f), 0,
                            Mathf.Lerp(bounds.min.z, bounds.max.z, iz / 4f));
                        ground = Mathf.Min(ground, tile.SampleHeight(sample) + tile.transform.position.y);
                    }
                    instance.transform.position += Vector3.up * (ground - bounds.min.y - 0.03f);
                    foreach (var renderer in renderers)
                    {
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                        renderer.sharedMaterials = renderer.sharedMaterials.Select(ConvertMaterial).ToArray();
                    }
                }
            }
        }

        private Material ConvertMaterial(Material source)
        {
            if (source == null)
                return source;
            if (materials.TryGetValue(source, out var material))
                return material;

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null || source.shader == shader)
                return source;

            material = new Material(shader) { color = source.color };
            material.SetFloat("_Smoothness", 0.14f);
            materials.Add(source, material);
            return material;
        }

        private void OnDestroy()
        {
            foreach (var material in materials.Values)
                Destroy(material);
        }
    }
}
