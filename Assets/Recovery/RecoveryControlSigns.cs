using UnityEngine;
using TMPro;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;

// Local presentation only; interaction components and their commands remain intact.
public sealed class RecoveryControlSigns : MonoBehaviour
{
    float next;
    void Update()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 2f;
        var d = HaystackDirector.ActiveLocalDirector;
        if (!d || !d.IsSpawned) return;
        var red = FindFirstObjectByType<FreePlayResetControl>();
        var yellow = FindFirstObjectByType<LooseHayClearControl>();
        var blue = FindFirstObjectByType<FindsClearControl>();
        if (!red || !yellow || !blue || red.Director != d || yellow.Director != d || blue.Director != d) return;
        if (!PlayerSpawnPoint.TryGetPose(0, d.gameObject.scene, out var spawn)) return;
        var forward = Vector3.ProjectOnPlane(spawn.position - d.DomeCenterWorld, Vector3.up).normalized;
        var right = Vector3.Cross(Vector3.up, forward);
        // Beside the approach, leaving the central shredder and walking route clear.
        var center = d.DomeCenterWorld + forward * (d.DomeRadius * 1.06f + 4f) + right * 8f;
        Place(blue.transform, center - right * 2.4f, forward, "Sell finds", new Color(.2f,.55f,1f));
        Place(yellow.transform, center, forward, "Clear hay", new Color(1f,.8f,.15f));
        Place(red.transform, center + right * 2.4f, forward, "Reset haystack", new Color(1f,.25f,.2f));
    }
    void Place(Transform control, Vector3 point, Vector3 forward, string label, Color color)
    {
        if (control.GetComponent<RecoveryControlSign>()) return;
        foreach (var hit in Physics.RaycastAll(point + Vector3.up * 30f, Vector3.down, 60f, -1, QueryTriggerInteraction.Ignore))
        {
            if (!(hit.collider is TerrainCollider)) continue;
            point.y = hit.point.y;
            break;
        }
                float bottom = float.PositiveInfinity;
        foreach (var renderer in control.GetComponentsInChildren<Renderer>())
            if (renderer.enabled) bottom = Mathf.Min(bottom, renderer.bounds.min.y);
        if (float.IsFinite(bottom)) point.y += control.position.y - bottom;
        control.SetPositionAndRotation(point, Quaternion.LookRotation(forward));
        control.gameObject.AddComponent<RecoveryControlSign>().Build(label, color);
        Debug.Log("[ControlSigns] " + label + " position=" + point);
    }
}
public sealed class RecoveryControlSign : MonoBehaviour
{
    TextMeshPro label;
    string key;
    string currentLocale;
    public void Build(string text, Color color)
    {
        key = text;
        var go = new GameObject("Permanent function sign");
        go.transform.SetParent(transform, false);
                float top = transform.position.y;
        foreach (var renderer in GetComponentsInChildren<Renderer>())
            if (renderer.enabled) top = Mathf.Max(top, renderer.bounds.max.y);
        go.transform.position = new Vector3(transform.position.x, top + (text == "Farm hay sale" ? .95f : .55f), transform.position.z);
        var scale = transform.lossyScale;
        go.transform.localScale = new Vector3(1f/scale.x,1f/scale.y,1f/scale.z);
        label = go.AddComponent<TextMeshPro>();
        label.fontSize = 3.5f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = color;
        label.rectTransform.sizeDelta = text == "Farm hay sale" ? new Vector2(7f, 1.7f) : new Vector2(4.5f, 1.1f);
        label.enableWordWrapping = true;
        label.outlineWidth = .2f;
        label.outlineColor = Color.black;
        Refresh();
    }
    void Refresh()
    {
        if (!label || currentLocale == GameLocalization.CurrentCode) return;
        currentLocale = GameLocalization.CurrentCode;
        label.font = GameUiTypography.MainFont;
        label.text = key == "Farm equipment shop" ? (FarmHudCopy.DrawSign) : key == "Farm hay sale" ? string.Empty : GameLocalization.Text(key);
        GameUiTypography.Apply(label);
    }
    void LateUpdate()
    {
        Refresh();
        var camera = Camera.main;
        if (!label || !camera) return;
        label.transform.rotation = camera.transform.rotation;
        if (key == "Farm hay sale")
        {
            float size = Mathf.Clamp(Vector3.Distance(camera.transform.position, label.transform.position) / 8f, .48f, 1f);
            var parentScale = transform.lossyScale;
            label.transform.localScale = new Vector3(size / parentScale.x, size / parentScale.y, size / parentScale.z);
        }
    }
}
