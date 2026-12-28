using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

internal sealed class EquipmentProgressionPreview : EditorWindow
{
    private const string Root = "Assets/EquipmentProgressionPreview/Models/";
    private static readonly string[] Files = {
        "Pistol", "P90", "Shotgun", "Rifle", "G6_Rotary_Minigun/G6_Rotary_Minigun", "RPG"
    };
    private static readonly string[] Names = { "手枪", "P90", "霰弹枪", "步枪", "加特林", "火箭炮" };
    private static readonly int[] Unlock = { 0, 8, 24, 54, 110, 210 };
    private static readonly int[] Clear = { 2, 4, 7, 9, 16, 25 };
    private static readonly float[] Cycle = { .35f, .23f, .58f, .38f, 1.35f, .85f };

    private PreviewRenderUtility preview;
    private GameObject model;
    private Material minigunMaterial;
    private AnimationClip fire;
    private AnimationClip spinUp;
    private AnimationClip spinDown;
    private Transform rocket;
    private Vector3 restPosition;
    private Vector3 rocketPosition;
    private Vector3 rocketDirection;
    private int equipped;
    private int cleared;
    private double firedAt = -10;
    private float distance;
    private float orbit = 24;
    private string feedback = "";

    [MenuItem("Tools/Needle/装备进度预览")]
    private static void Open() => GetWindow<EquipmentProgressionPreview>("装备进度预览");

    private void OnEnable()
    {
        minSize = new Vector2(720, 490);
        Equip(Mathf.Clamp(SessionState.GetInt("Needle.EquipmentFieldTrial.Selection", equipped), 0, Names.Length - 1));
    }

    public static void VerifyPanelModels()
    {
        var window = GetWindow<EquipmentProgressionPreview>();
        try
        {
            for (int i = 0; i < Names.Length; ++i)
            {
                window.Equip(i);
                if (!window.model || !window.model.GetComponentInChildren<Renderer>(true))
                    throw new InvalidOperationException("Missing preview mesh: " + Names[i]);
                Debug.Log("Verified equipment preview: " + Names[i]);
            }
        }
        finally { window.Close(); }
    }

    private void OnDisable() => ReleasePreview();

    private void ReleasePreview()
    {
        preview?.Cleanup();
        preview = null;
        if (minigunMaterial != null)
            DestroyImmediate(minigunMaterial);
    }

    private void Update()
    {
        int selected = Mathf.Clamp(SessionState.GetInt("Needle.EquipmentFieldTrial.Selection", equipped), 0, Names.Length - 1);
        if (selected != equipped) { Equip(selected); Repaint(); }
        if (EditorApplication.timeSinceStartup - firedAt < Cycle[equipped] + .1f)
            Repaint();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("装备进度", EditorStyles.largeLabel);
        int next = Array.FindIndex(Unlock, amount => amount > cleared);
        string progress = next < 0 ? "全部装备已解锁" : $"下一件 {Names[next]} · {cleared}/{Unlock[next]}";
        float fraction = next < 0 ? 1 : Mathf.InverseLerp(Unlock[next - 1], Unlock[next], cleared);
        EditorGUI.ProgressBar(GUILayoutUtility.GetRect(1, 23, GUILayout.ExpandWidth(true)), fraction, progress);

        using (new EditorGUILayout.HorizontalScope())
        {
            for (int i = 0; i < Names.Length; i++)
            {
                using (new EditorGUI.DisabledScope(i == equipped))
                {
                    string label = i == equipped ? $"▶ {Names[i]}" : Names[i];

                    if (GUILayout.Button(label, GUILayout.Height(29)))
                    {
                        Equip(i);
                        SessionState.SetInt("Needle.EquipmentFieldTrial.Selection", i);
                    }
                }
            }
        }

        if (!EditorApplication.isPlayingOrWillChangePlaymode && GUILayout.Button("携带当前武器进游戏试玩"))
        {
            SessionState.SetInt("Needle.EquipmentFieldTrial.Selection", equipped);
            EditorApplication.ExecuteMenuItem("Tools/Needle/进游戏试玩装备");
        }
        Rect viewport = GUILayoutUtility.GetRect(100, 260, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        if (Event.current.type == EventType.Repaint)
            DrawPreview(viewport);
        orbit = EditorGUILayout.Slider("旋转查看", orbit, -180, 180);

        float elapsed = (float)(EditorApplication.timeSinceStartup - firedAt);
        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(model == null || elapsed < Cycle[equipped]))
            {
                if (GUILayout.Button("开火", GUILayout.Height(30)))
                {
                    int previous = cleared;
                    cleared += Clear[equipped];
                    firedAt = EditorApplication.timeSinceStartup;
                    string unlocked = string.Join("、", Names.Where((_, i) => Unlock[i] > previous && Unlock[i] <= cleared));
                    feedback = $"清草 +{Clear[equipped]}" + (unlocked.Length == 0 ? "" : $" · 已解锁 {unlocked}");
                }
            }
            if (GUILayout.Button("重新开始", GUILayout.Height(30), GUILayout.Width(100)))
            {
                cleared = 0;
                feedback = "";
                SessionState.SetInt("Needle.EquipmentFieldTrial.Selection", 0);
                Equip(0);
            }
        }
        EditorGUILayout.LabelField($"清草总数 {cleared}   |   {feedback}");
    }

    private void Equip(int index)
    {
        ReleasePreview();
        equipped = index;
        firedAt = -10;
        string path = Root + Files[index] + ".fbx";
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
            .Where(clip => !clip.name.StartsWith("__preview__", StringComparison.Ordinal)).ToArray();
        fire = FindClip(clips, "fire", "shoot", "shot", "recoil");
        spinUp = FindClip(clips, "spinup", "spin_up");
        spinDown = FindClip(clips, "spindown", "spin_down");
        model = null;
        rocket = null;
        if (asset == null)
            return;

        preview = new PreviewRenderUtility();
        preview.camera.fieldOfView = 31;
        preview.camera.backgroundColor = new Color(.10f, .14f, .18f);
        preview.camera.clearFlags = CameraClearFlags.Color;
        preview.ambientColor = new Color(.61f, .64f, .68f);
        preview.lights[0].intensity = 2f;
        preview.lights[0].transform.rotation = Quaternion.Euler(40, 35, 0);
        preview.lights[1].intensity = 1f;
        model = Instantiate(asset);
        preview.AddSingleGO(model);
        if (index == 4)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader != null)
            {
                minigunMaterial = new Material(shader);
                minigunMaterial.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(
                    Root + "G6_Rotary_Minigun/textures/gatling_minigun_baseColor.png");
                var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(
                    Root + "G6_Rotary_Minigun/textures/gatling_minigun_normal.png");
                minigunMaterial.SetTexture("_BumpMap", normal);
                minigunMaterial.EnableKeyword("_NORMALMAP");
                foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
                    renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => minigunMaterial).ToArray();
            }
        }

        Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
        var bounds = new Bounds(model.transform.position, Vector3.zero);
        if (renderers.Length > 0)
        {
            bounds = renderers[0].bounds;
            foreach (Renderer renderer in renderers)
                bounds.Encapsulate(renderer.bounds);
        }
        restPosition = model.transform.position - bounds.center;
        model.transform.position = restPosition;
        distance = Mathf.Max(bounds.extents.magnitude * 4.25f, .1f);

        if (index == 5)
        {
            rocket = model.GetComponentsInChildren<Transform>().FirstOrDefault(part =>
                part != model.transform && (part.name.Contains("missile", StringComparison.OrdinalIgnoreCase) ||
                part.name.Contains("rocket", StringComparison.OrdinalIgnoreCase) ||
                part.name.Equals("RPG_Projetile", StringComparison.OrdinalIgnoreCase) ||
                part.name.Contains("projectile", StringComparison.OrdinalIgnoreCase)));
            if (rocket != null)
            {
                rocketPosition = rocket.localPosition;
                Vector3 outward = rocket.position;
                outward.y = 0;
                Vector3 direction = outward.sqrMagnitude > .000001f ? outward.normalized : model.transform.forward;
                rocketDirection = rocket.parent.InverseTransformVector(direction * bounds.size.magnitude * 1.7f);
            }
        }
    }

    private static AnimationClip FindClip(AnimationClip[] clips, params string[] hints)
    {
        foreach (string hint in hints)
        {
            var clip = clips.FirstOrDefault(candidate => candidate.name.Contains(hint, StringComparison.OrdinalIgnoreCase));
            if (clip != null)
                return clip;
        }
        return null;
    }

    private void DrawPreview(Rect viewport)
    {
        if (model == null || preview == null)
        {
            GUI.Box(viewport, "等待 Unity 导入模型");
            return;
        }

        float elapsed = (float)(EditorApplication.timeSinceStartup - firedAt);
        bool playing = elapsed < Cycle[equipped];
        var clip = fire;
        float clipTime = elapsed;
        if (equipped == 4 && playing)
        {
            if (elapsed < .3f && spinUp != null)
            {
                clip = spinUp;
                clipTime = elapsed / .3f * clip.length;
            }
            else if (elapsed > 1f && spinDown != null)
            {
                clip = spinDown;
                clipTime = (elapsed - 1f) / .35f * clip.length;
            }
            else if (fire != null && fire.length > 0)
                clipTime = Mathf.Repeat(Mathf.Max(0, elapsed - .3f), fire.length);
        }

        if (clip != null)
            clip.SampleAnimation(model, playing ? Mathf.Min(clipTime, clip.length) : 0);
        float kick = playing ? Mathf.Sin(Mathf.Clamp01(elapsed / .15f) * Mathf.PI) : 0;
        model.transform.position = restPosition - model.transform.forward * (distance * .025f * kick);
        if (rocket != null)
        {
            rocket.localPosition = rocketPosition + rocketDirection * Mathf.Clamp01(elapsed / .55f) * (playing ? 1 : 0);
            rocket.gameObject.SetActive(!playing || elapsed < .55f);
        }

        preview.camera.transform.position = Quaternion.Euler(15, orbit + 55, 0) * (Vector3.back * distance);
        preview.camera.transform.LookAt(Vector3.zero);
        preview.camera.nearClipPlane = distance * .01f;
        preview.camera.farClipPlane = distance * 6;
        preview.BeginPreview(viewport, GUIStyle.none);
        preview.Render(true);
        GUI.DrawTexture(viewport, preview.EndPreview(), ScaleMode.StretchToFill, false);
    }

    public static void VerifyImports()
    {
        foreach (string file in Files)
        {
            string path = Root + file + ".fbx";
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null || asset.GetComponentsInChildren<Renderer>().Length == 0)
                throw new InvalidOperationException("Equipment model missing: " + path);
            var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().ToArray();
            Debug.Log("EquipmentPreview " + file + " clips: " + string.Join(", ", clips.Select(clip => clip.name)));
            if (file == "RPG")
                Debug.Log("EquipmentPreview RPG nodes: " + string.Join(", ", asset.GetComponentsInChildren<Transform>().Select(part => part.name)));
        }
    }
}

