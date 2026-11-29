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
            if (camera.gameObject.scene.name == "Lobby" && camera.name == "Lobby Camera" && !camera.GetComponent<RecoveryMenuOverhead>())
                camera.gameObject.AddComponent<RecoveryMenuOverhead>();
    }
}

[DefaultExecutionOrder(20000)]
public sealed class RecoveryMenuOverhead : MonoBehaviour
{
    bool framed;
    Vector3 position;
    Quaternion rotation;
    void LateUpdate()
    {
        if (!framed)
        {
            var hay = GameObject.Find("Main Menu Haystack (Move Me)");
            if (!hay) return;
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
            var ground = new Plane(Vector3.up, center);
            var ray = camera.ViewportPointToRay(new Vector3(.18f, .56f, 0));
            if (ground.Raycast(ray, out float depth))
            {
                var tree = RecoveryChristmas.LobbyTree(transform);
                tree.position = ray.GetPoint(depth);
                tree.rotation = Quaternion.LookRotation(heading);
                tree.localScale = Vector3.one * (distance * Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad) * .28f);
            }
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
