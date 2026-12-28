using System;
using System.Collections.Generic;
using UnityEngine;

// Menu-only scenery edit. Keep the existing text controls, camera and hay simulation.
public static class RecoveryMenuBackdrop
{
    static readonly HashSet<int> hidden = new HashSet<int>();
    static readonly HashSet<string> retired = new HashSet<string>(StringComparer.Ordinal)
    {
        "Main Menu Barn (Move Me)", "Barn and Silos Model",
        "Menu Pig Flyby", "Menu Pig Visual", "Pig_3", "PigModel",
        "Menu Supply Plane Flyby", "Menu Supply Plane",
        "Menu Crew Van", "Menu Radio Table (Editable)",
        "Radio Visual", "Radio Model", "camp_radio"
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (scene.name == NeedleInAHaystack.MenuCameraDrift.MenuSceneName)
        {
            if (!RecoveryArt.Ready) PrepareTerrainScenery(scene);
            Refresh();
        }
    }

    internal static void PrepareTerrainScenery(UnityEngine.SceneManagement.Scene scene)
    {
        if (!SystemInfo.supportsInstancing) return;
        foreach (var terrain in Terrain.activeTerrains)
        {
            if (terrain.gameObject.scene != scene || !terrain.terrainData) continue;
            var data = terrain.terrainData;
            var prototypes = data.treePrototypes;
            var prefabs = Array.ConvertAll(prototypes, prototype => prototype.prefab);
            var placements = new List<NeedleInAHaystack.ProceduralNaturePlacement>();
            foreach (var tree in data.treeInstances)
            {
                int index = tree.prototypeIndex;
                if (index < 0 || index >= prefabs.Length || !prefabs[index] ||
                    tree.widthScale <= 0f || tree.heightScale <= 0f) continue;
                var position = terrain.transform.TransformPoint(Vector3.Scale(tree.position, data.size));
                var rotation = terrain.transform.rotation * Quaternion.AngleAxis(tree.rotation * Mathf.Rad2Deg, Vector3.up);
                var scale = new Vector3(tree.widthScale, tree.heightScale, tree.widthScale);
                placements.Add(new NeedleInAHaystack.ProceduralNaturePlacement(index, position, rotation, scale));
            }
            if (placements.Count == 0) continue;

            var renderer = terrain.GetComponent<NeedleInAHaystack.ProceduralNatureRenderer>();
            if (!renderer) renderer = terrain.gameObject.AddComponent<NeedleInAHaystack.ProceduralNatureRenderer>();
            var overhead = UnityEngine.Object.FindFirstObjectByType<RecoveryMenuOverhead>();
            if (overhead && overhead.gameObject.scene == scene)
                renderer.MenuVisibilityCamera = overhead.GetComponent<Camera>();
            renderer.ConfigureMaximumDrawDistance(terrain.treeDistance);
            renderer.ConfigureRuntimePlacementsPreservingPalette(prefabs, placements, null, grass: false);
            terrain.drawTreesAndFoliage = false;
            Debug.Log($"[MenuBackdrop] Submitted {placements.Count} scenery placements from {terrain.name}");
        }
    }

    public static void Refresh()
    {
        if (!UnityEngine.SceneManagement.SceneManager.GetSceneByName("Lobby").isLoaded) return;
        foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.gameObject.scene.name != "Lobby" || !retired.Contains(t.name)) continue;
            if (hidden.Add(t.GetInstanceID())) Debug.Log("[MenuBackdrop] Retired lobby prop: " + t.name);
            if (t.gameObject.activeSelf) t.gameObject.SetActive(false);
        }
        foreach (var camera in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
        {
            if (camera.gameObject.scene.name != "Lobby" || camera.name != "Lobby Camera") continue;
            if (!camera.TryGetComponent<RecoveryMenuOverhead>(out var overhead))
                overhead = camera.gameObject.AddComponent<RecoveryMenuOverhead>();
            overhead.BindSceneryCamera(camera);
        }
    }
}

[DefaultExecutionOrder(12050)]
public sealed class RecoveryMenuOverhead : MonoBehaviour
{
    bool framed;
    bool sceneryBound;

    internal void BindSceneryCamera(Camera camera)
    {
        if (sceneryBound) return;
        foreach (var renderer in FindObjectsByType<NeedleInAHaystack.ProceduralNatureRenderer>(FindObjectsSortMode.None))
            if (renderer.gameObject.scene == gameObject.scene)
                renderer.MenuVisibilityCamera = camera;
        sceneryBound = true;
    }
    Vector3 position;
    Quaternion rotation;
    void LateUpdate()
    {
        if (!framed)
        {
            var hay = GameObject.Find("Main Menu Haystack (Move Me)");
            if (!hay || hay.scene != gameObject.scene) return;
            var camera = GetComponent<Camera>();
            var center = hay.transform.position;
            // Preserve the authored distance scale, but look down from 58 degrees.
            float distance = Mathf.Max(12f, Vector3.Distance(transform.position, center));
            var heading = Vector3.ProjectOnPlane(center - transform.position, Vector3.up).normalized;
            if (heading.sqrMagnitude < .1f) heading = Vector3.forward;
            rotation = Quaternion.LookRotation(heading * Mathf.Cos(58f * Mathf.Deg2Rad) - Vector3.up * Mathf.Sin(58f * Mathf.Deg2Rad));
            float halfWidth = distance * Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad) * camera.aspect;
            var aim = center + rotation * Vector3.right * halfWidth * .38f;
            position = aim - rotation * Vector3.forward * distance;
            transform.SetPositionAndRotation(position, rotation);
            var fill = new GameObject("Lobby daylight").AddComponent<Light>();
            fill.transform.SetParent(transform, false);
            fill.type = LightType.Directional;
            fill.color = new Color(1f, .91f, .81f);
            fill.intensity = .14f;
            fill.shadows = LightShadows.None;
            framed = true;
            Debug.Log("[MenuBackdrop] Overhead camera pitch=58 distance=" + distance);
        }
        transform.SetPositionAndRotation(position, rotation);
    }
}
