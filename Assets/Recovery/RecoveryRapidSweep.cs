using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

internal sealed class RecoveryRapidSweep : MonoBehaviour
{
    internal RecoveryViewerGifts.Sender GiftSender;
    internal const string GiftName = "RapidSweep";
    internal const float Duration = 3f;
    internal int ComboTier { get; private set; }
    internal bool LocksPileFacing => ComboTier == 50 && pile && pile.FarmTasksActive;
    internal Vector3 PileForward
    {
        get
        {
            Vector3 inward = Vector3.ProjectOnPlane(pile.DomeCenterWorld - player.transform.position, Vector3.up);
            return inward.sqrMagnitude > .01f ? inward.normalized : player.transform.forward;
        }
    }
    internal Ray PileAim(Vector3 origin, float lateral = 0f, float pitch = -.20f)
    {
        Vector3 forward = PileForward;
        return new Ray(origin, forward + Vector3.Cross(Vector3.up, forward) * lateral + Vector3.up * pitch);
    }
    internal float ActiveDuration => ComboTier switch { 100 => 12f, 50 => 10f, 10 => 5f, _ => Duration };
    private RapidSweepAura aura;
    private const float Beat = 0.20f;
    private PhysicsPlayerController player;
    private HaystackDirector pile;
    private float started;
    private int lastSprayBeat;
    private HayTool tool;
    private const float GrabPhase = 0.50f;
    private readonly int[] aimedCycles = new int[8];
    private readonly int[] grabbedCycles = new int[8];
    private readonly Vector3[] contactOrigins = new Vector3[8];
    private readonly Vector3[] contacts = new Vector3[8];
    private readonly bool[] hasContact = new bool[8];
    private readonly RecoveryToonHands.SweepModel[] models = new RecoveryToonHands.SweepModel[8];
    private Texture2D smoke;
    private Material trailMaterial;
    private Material ghostMaterial;
    private readonly TrailRenderer[,] trails = new TrailRenderer[8, 3];
    private readonly Ghost[,] ghosts = new Ghost[8, 5];

    private sealed class Ghost
    {
        internal Transform Root;
        internal Mesh Mesh;
        internal MeshRenderer Renderer;
        internal readonly MaterialPropertyBlock Properties = new MaterialPropertyBlock();
    }
    internal static RecoveryRapidSweep Powered { get; private set; }
    internal float StrokeTime => Age;
    internal static Vector2 ShakeOffset
    {
        get
        {
            var sweep = Powered;
            if (!sweep || !sweep.Playing) return Vector2.zero;
            var settings = LocalPauseSettingsService.Instance?.EffectiveSettings;
            if (settings != null && (!settings.screenShake || settings.reducedMotion)) return Vector2.zero;
            float t = sweep.Age;
            float phase = Mathf.Repeat(t, Beat) / Beat;
            float side = Mathf.FloorToInt(t / Beat) % 2 == 0 ? -1f : 1f;
            float pulse = Mathf.Sin(phase * Mathf.PI * 2f) * (1f - phase);
            float fade = Mathf.Clamp01((sweep.ActiveDuration - t) / Beat);
            return new Vector2(side * pulse, -.65f * pulse) * (Screen.height * .014f * fade);
        }
    }
    internal Transform LabelAnchor => Powered == this ? transform : models[0]?.Root;
    private float Age => Time.time - started;
    int pileGeneration;
    internal bool Playing => player && player.ViewCamera && pile &&
        pile == HaystackDirector.ActiveLocalDirector && pile.GiftPileGeneration == pileGeneration && !pile.IsPileResetting &&
        !pile.IsVictory && !player.IsRagdollActive && !player.IsOnRescueRope && Age < ActiveDuration;

    private HayTool SweepTool(HayTool equipped)
    {
        // Advanced harvesters have their own charge/release cycle. Use the gift's
        // hand strokes alongside them without changing the player's equipment.
        if (pile.FarmTasksActive && equipped is not (HayTool.Bucket or HayTool.Shovel or HayTool.Blower or HayTool.Laser))
            return HayTool.Hands;
        return equipped;
    }
    internal void Begin(PhysicsPlayerController owner, HaystackDirector director, int count = 1)
    {
        HideHandEffects();
        player = owner;
        pileGeneration = director.GiftPileGeneration;
        pile = director;
        started = Time.time;
        ComboTier = count >= 100 ? 100 : count >= 50 ? 50 : count >= 10 ? 10 : 0;
        if (aura) Destroy(aura.gameObject);
        if (ComboTier >= 10) aura = RapidSweepAura.Spawn(owner.transform, owner.ViewCamera, ComboTier >= 50);
        lastSprayBeat = -1;
        HayTool equipped = SweepTool(director.GetEquippedTool(owner.OwnerClientId));
        if (equipped != tool)
        {
            for (int i = 0; i < models.Length; i++)
            {
                if (models[i] != null)
                {
                    Destroy(models[i].Root.gameObject);
                    Destroy(models[i].Mesh);
                    models[i] = null;
                }
                for (int line = 0; line < trails.GetLength(1); line++)
                    trails[i, line] = null;
            }
        }
        tool = equipped;
        if (tool is not (HayTool.Hands or HayTool.Shovel or HayTool.Pitchfork or HayTool.Bucket or HayTool.Vacuum or HayTool.Blower or HayTool.Laser))
        {
            enabled = false;
            return;
        }
        System.Array.Fill(aimedCycles, -1);
        System.Array.Fill(grabbedCycles, -1);
        System.Array.Clear(hasContact, 0, hasContact.Length);
        if (pile.FarmTasksActive)
        {
            Powered = this;
            SahurImpactFeedback.TrackSweepHud(owner.gameObject);
        }
        else
        {
            smoke ??= BuildSmoke();
            for (int i = 0; i < models.Length; i++)
                models[i] ??= CreateModel(i);
            PrepareMotionEffects(owner.ViewCamera.transform);
        }
        enabled = true;
    }

    private RecoveryToonHands.SweepModel CreateModel(int hand)
    {
        Transform view = player.ViewCamera.transform;
        int layer = player.gameObject.layer;
        if (tool == HayTool.Hands)
            return RecoveryToonHands.CreateSweepModel(view, layer, hand % 2 == 0);

        if (!pile.TryGetEquippedPresentationForView(player.OwnerClientId, true, out GameObject visual))
            return null;
        var parts = new System.Collections.Generic.List<CombineInstance>();
        var materials = new System.Collections.Generic.List<Material>();
        foreach (MeshFilter filter in visual.GetComponentsInChildren<MeshFilter>())
        {
            Mesh source = filter.sharedMesh;
            var renderer = filter.GetComponent<MeshRenderer>();
            if (!source || !source.isReadable || !renderer || !renderer.enabled || renderer.forceRenderingOff)
                continue;
            string name = filter.name;
            if (name.IndexOf("hay", System.StringComparison.OrdinalIgnoreCase) >= 0 &&
                (name.IndexOf("load", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                 name.IndexOf("cargo", System.StringComparison.OrdinalIgnoreCase) >= 0))
                continue;
            var shared = renderer.sharedMaterials;
            for (int sub = 0; sub < source.subMeshCount && sub < shared.Length; sub++)
            {
                if (!shared[sub])
                    continue;
                parts.Add(new CombineInstance { mesh = source, subMeshIndex = sub,
                    transform = visual.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix });
                materials.Add(shared[sub]);
            }
        }
        if (parts.Count == 0)
            return null;

        var mesh = new Mesh { name = $"Rapid Sweep {tool}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.CombineMeshes(parts.ToArray(), false);
        Vector3 dimensions = mesh.bounds.size;
        Vector3 axis = dimensions.y >= dimensions.x && dimensions.y >= dimensions.z ? Vector3.up :
            dimensions.z >= dimensions.x ? Vector3.forward : Vector3.right;
        Vector3 center = mesh.bounds.center;
        float length = Mathf.Max(dimensions.x, dimensions.y, dimensions.z);
        Vector3[] vertices = mesh.vertices;
        float positiveWidth = 0f, negativeWidth = 0f;
        foreach (Vector3 vertex in vertices)
        {
            Vector3 delta = vertex - center;
            float along = Vector3.Dot(delta, axis);
            float width = (delta - axis * along).sqrMagnitude;
            if (along > length * 0.24f) positiveWidth = Mathf.Max(positiveWidth, width);
            if (along < -length * 0.24f) negativeWidth = Mathf.Max(negativeWidth, width);
        }
        if (negativeWidth > positiveWidth)
            axis = -axis;
        Quaternion align = Quaternion.FromToRotation(axis, Vector3.up);
        float scale = 0.44f / Mathf.Max(0.001f, length);
        for (int v = 0; v < vertices.Length; v++)
            vertices[v] = align * (vertices[v] - center) * scale;
        mesh.vertices = vertices;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        var root = new GameObject($"Rapid Sweep {tool} model") { layer = layer };
        root.transform.SetParent(view, false);
        root.AddComponent<MeshFilter>().sharedMesh = mesh;
        var modelRenderer = root.AddComponent<MeshRenderer>();
        modelRenderer.sharedMaterials = materials.ToArray();
        modelRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        modelRenderer.receiveShadows = false;
        return new RecoveryToonHands.SweepModel { Root = root.transform, Mesh = mesh, Renderer = modelRenderer,
            Fingers = System.Array.Empty<Transform>(), Rest = System.Array.Empty<Quaternion>() };
    }

    private void Update()
    {
        if (!Playing)
        {
            enabled = false;
            return;
        }

        var equipped = SweepTool(pile.GetEquippedTool(player.OwnerClientId));
        if (Powered == this && pile.UsesProgressionModel(player,equipped))
        {
            tool = equipped;
            return;
        }
        if (Powered == this) tool = equipped;
        if (equipped != tool)
        {
            enabled = false;
            return;
        }
        Camera view = player.ViewCamera;
        int stroke = Mathf.FloorToInt(Age / Beat);
        int spraySide = stroke % 2 == 0 ? -1 : 1;
        for (int hand = 0; hand < models.Length; hand++)
        {
            float age = Age - Arrival(hand);
            if (age < 0f)
                continue;
            float elapsedCycles = age / Period(hand);
            int cycle = Mathf.FloorToInt(elapsedCycles);
            float side = hand % 2 == 0 ? -1f : 1f;
            if (aimedCycles[hand] != cycle)
            {
                aimedCycles[hand] = cycle;
                contactOrigins[hand] = LocksPileFacing ? player.ServerEyePosition : view.transform.position;
                var aim = view.ViewportPointToRay(new Vector3(0.5f + side * 2f * (0.038f + hand / 2 * 0.018f),
                    0.77f - hand / 2 * 0.18f));
                var centerAim = view.ViewportPointToRay(new Vector3(0.5f, 0.5f));
                if (LocksPileFacing)
                {
                    aim = PileAim(contactOrigins[hand], side * (.08f + hand / 2 * .045f), .02f - hand / 2 * .14f);
                    centerAim = PileAim(contactOrigins[hand]);
                }
                hasContact[hand] = pile.TryRapidSweepContact(aim, out contacts[hand]) ||
                    pile.TryRapidSweepContact(centerAim, out contacts[hand]);
                if (!hasContact[hand] && pile.FarmTasksActive)
                {
                    Vector3 start = player.transform.position + Vector3.up * 1.2f;
                    contactOrigins[hand] = start;
                    var inward = Vector3.ProjectOnPlane(pile.DomeCenterWorld - start, Vector3.up).normalized;
                    hasContact[hand] = pile.TryRapidSweepContact(new Ray(start,inward + Vector3.down*.35f),out contacts[hand]);
                }
            }
            float phase = elapsedCycles - cycle;
            if (!hasContact[hand] || phase < GrabPhase || grabbedCycles[hand] == cycle)
                continue;

            grabbedCycles[hand] = cycle;
            Vector3 target = contacts[hand];
            Vector3 direction = (target - contactOrigins[hand]).normalized;
            var contactRay = new Ray(contactOrigins[hand], direction);
            int paid = pile.RapidSweepHayServer(player.OwnerClientId, contactRay, (LocksPileFacing ? Vector3.Cross(Vector3.up, PileForward) : view.transform.right) * side, tool, out Vector3 hit, GiftSender);
            if (paid > 0 && lastSprayBeat != stroke)
            {
                HayPullFeel.RapidSpray(player,hit,spraySide,ComboTier);
                lastSprayBeat=stroke;
            }
            if (paid > 0) RecoveryGiftSound.Play("rapid-sweep", hit, volume: .48f);
            if (paid > 0)
                HaySalePopupPool.Show(hit - direction * 0.22f + Vector3.up * 0.15f, paid);
        }
    }

    internal void ApplyPose(bool left, Vector3 idle, out Vector3 position, out float roll)
    {
        position = idle;
        roll = 0f;
        if (!isActiveAndEnabled || !Playing || tool != HayTool.Hands)
            return;

        float side = left ? -1f : 1f;
        float phase = Mathf.Repeat(Age - (left ? 0f : Beat), Beat * 2f);
        float reach = Mathf.SmoothStep(0f, 1f, phase / 0.09f);
        float swipe = Mathf.SmoothStep(0f, 1f, (phase - 0.09f) / 0.11f);
        float returnToIdle = 1f - Mathf.SmoothStep(0f, 1f, (phase - 0.20f) / 0.20f);
        float weight = reach * returnToIdle * Mathf.Clamp01((ActiveDuration - Age) / 0.14f);
        position += 5f * weight * new Vector3(side * Mathf.Lerp(-0.19f, 0.23f, swipe),
            Mathf.Lerp(0.11f, 0.035f, swipe), Mathf.Lerp(0.19f, 0.09f, swipe));
        roll = side * Mathf.Lerp(-44f, 55f, swipe) * weight;
    }

    private static float Arrival(int hand) => hand * 0.065f;

    private void LateUpdate()
    {
        if (!Playing || pile.FarmTasksActive)
            return;
        Camera view = player.ViewCamera;
        for (int i = 0; i < models.Length; i++)
        {
            var model = models[i];
            if (model == null)
            {
                model = models[i] = CreateModel(i);
                if (model != null) PrepareMotionEffects(view.transform);
            }
            if (model == null)
                continue;
            float age = Age - Arrival(i);
            bool visible = age >= 0f && (hasContact[i] || pile.FarmTasksActive) && Age < ActiveDuration - 0.07f;
            model.Root.gameObject.SetActive(visible && !pile.FarmTasksActive);
            if (!visible)
            {
                ClearMotion(i);
                continue;
            }
            UpdateMotion(i, model, view, age);
            PoseModel(i, model, view, age);
        }
    }

    private void PoseModel(int i, RecoveryToonHands.SweepModel model, Camera view, float age)
    {
        float phase = Phase(i, age);
        Vector2 point = HandPoint(view, i, phase);
        float depth = Mathf.Max(view.nearClipPlane + 0.21f, 0.39f);
        model.Root.position = view.ViewportToWorldPoint(new Vector3(point.x, 1f - point.y, depth));
        if (pile.FarmTasksActive)
        {
            model.Root.SetParent(player.transform,true);
            float side = i % 2 == 0 ? -1f : 1f;
            float reach = Mathf.Sin(phase*Mathf.PI);
            Vector3 shoulder = player.transform.position + Vector3.up * (1.12f + .27f*(i/2))
                + player.transform.right * side * (1.04f + .17f*(i/2));
            Vector3 stroke = hasContact[i] ? Vector3.ClampMagnitude(contacts[i]-shoulder,3.5f) : player.transform.forward*2.5f;
            model.Root.position = shoulder + stroke * reach + player.transform.right * side * Mathf.Sin(phase*2f*Mathf.PI)*.64f
                + Vector3.up * (.45f*Mathf.Sin(phase*Mathf.PI*2f));
        }
        Vector3 target = hasContact[i] ? contacts[i] - model.Root.position : view.transform.forward;
        if (target.sqrMagnitude < .0001f) target = view.transform.forward;
        float cant = Mathf.Sin(phase * Mathf.PI * 2f) * (10f + i * 3f);
        Vector3 palm = Vector3.ProjectOnPlane(-view.transform.forward, target);
        if (palm.sqrMagnitude < 0.001f)
            palm = Vector3.ProjectOnPlane(view.transform.up, target);
        model.Root.rotation = Quaternion.LookRotation(palm, target) * Quaternion.AngleAxis(cant, Vector3.up);
        if (tool != HayTool.Hands)
        {
            float scoop = Mathf.Sin(phase * Mathf.PI * 2f);
            model.Root.rotation *= Quaternion.Euler(22f * scoop, 0f, (i % 2 == 0 ? -1f : 1f) * 19f * scoop);
        }
        float scale = Mathf.SmoothStep(0.2f, 1f, age / 0.12f) *
            Mathf.SmoothStep(0.08f, 1f, (ActiveDuration - Age) / 0.27f);
        var extent = model.Mesh.bounds.size;
        float unitLength = Mathf.Max(.02f,extent.x,extent.y,extent.z);
        model.Root.localScale = Vector3.one * (scale * (1.65f + .08f*(i/2)) / unitLength);
        float pulse = Mathf.Clamp01(1f - Mathf.Abs(phase - GrabPhase) / 0.24f);
        for (int joint = 0; joint < model.Fingers.Length; joint++)
        {
            string name = model.Fingers[joint].name;
            int finger = name.Length == 3 ? name[1] - '1' : -1;
            float grip = Grip(i, finger, pulse);
            model.Fingers[joint].localRotation = model.Rest[joint] *
                Quaternion.AngleAxis((i % 2 == 0 ? -1f : 1f) * grip * (finger == 0 ? 25f : 54f), Vector3.right);
        }
    }

    private static float Grip(int hand, int finger, float pulse)
    {
        if (finger < 0) return 0f;
        switch (hand)
        {
            case 0: return pulse;
            case 1: return finger < 2 ? pulse : 0.86f;
            case 2: return 0.12f + 0.22f * pulse;
            case 3: return 0.85f + 0.15f * pulse;
            case 4: return Mathf.Clamp01(pulse * 1.6f - finger * 0.12f);
            case 5: return finger == 1 ? 0.04f : 0.88f;
            case 6: return finger < 2 ? 0.18f : pulse * 0.66f;
            default: return 0.25f + 0.75f * pulse * pulse;
        }
    }

    private static float Period(int hand) => (0.49f + hand * 0.046f) * 0.5f;

    private static float Phase(int hand, float age) => Mathf.Repeat(age / Period(hand), 1f);

    private static Vector2 Entry(int hand)
    {
        bool left = hand % 2 == 0;
        int row = hand / 2;
        if (row == 0)
            return new Vector2(left ? 0.25f : 0.75f, 0.18f);
        if (row == 3)
            return new Vector2(left ? 0.25f : 0.75f, 0.83f);
        return new Vector2(left ? -0.03f : 1.03f, 0.20f + row * 0.195f);
    }

    private Vector2 HandPoint(Camera view, int hand, float phase)
    {
        Vector2 entry = Entry(hand);
        Vector3 projected = view.WorldToViewportPoint(contacts[hand]);
        if (!hasContact[hand] || projected.z <= view.nearClipPlane)
            return entry;
        var contact = new Vector2(projected.x, 1f - projected.y);
        Vector2 wrist = Vector2.Lerp(contact, entry, 0.17f);
        float reach = Mathf.Sin(phase * Mathf.PI);
        int row = hand / 2;
        bool verticalEntry = row == 0 || row == 3;
        float extension = verticalEntry ? 1.12f : 2f;
        Vector2 point = wrist + (entry - wrist) * (extension * (1f - reach));
        point.y += Mathf.Sin(phase * Mathf.PI * 2f) * (verticalEntry ? 0.07f : 2f * (0.026f + hand * 0.009f));
        return point;
    }

    private Texture2D speedSlash;
    private void DrawSpeedLines()
    {
        if (!speedSlash)
        {
            speedSlash = new Texture2D(96,16,TextureFormat.RGBA32,false);
            speedSlash.wrapMode = TextureWrapMode.Clamp;
            for(int x=0;x<96;x++)
                for(int y=0;y<16;y++)
                    speedSlash.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01((x+1)*.08f-Mathf.Abs(y-7.5f))));
            speedSlash.Apply(false,true);
        }
        var matrix=GUI.matrix;
        var tint=GUI.color;
        var center=new Vector2(Screen.width,Screen.height)*.5f;
        int lineCount = ComboTier switch { >= 50 => 160, 10 => 120, _ => 72 };
        float lengthScale = ComboTier switch { >= 50 => 1.85f, 10 => 1.52f, _ => 1f };
        float angularSpacing = 360f / lineCount;
        for(int i=0;i<lineCount;i++)
        {
            float angle=(i+.29f*Mathf.Sin(i*13.7f))*angularSpacing;
            var ray=new Vector2(Mathf.Cos(angle*Mathf.Deg2Rad),Mathf.Sin(angle*Mathf.Deg2Rad));
            float edge=1f/Mathf.Max(Mathf.Abs(ray.x)/center.x,Mathf.Abs(ray.y)/center.y);
            float wave=.5f+.5f*Mathf.Sin(Age*(12+i%6)+i*7.91f);
            float length=edge*(.09f+.22f*wave)*lengthScale;
            float width=Screen.height*(.004f+.006f*wave);
            GUI.matrix=matrix;
            GUIUtility.RotateAroundPivot(angle,center);
            GUI.color=i%4==0?new Color(.16f,.10f,.08f,.48f):new Color(1,1,1,.75f);
            GUI.DrawTexture(new Rect(center.x+edge-length,center.y-width*.5f,length+2,width),speedSlash);
        }
        GUI.matrix=matrix;
        GUI.color=tint;
    }

    private void OnGUI()
    {
        using var sahurUi = SahurImpactFeedback.OffsetGui();
        if (Event.current.type != EventType.Repaint || !Playing)
            return;
        DrawSpeedLines();
        if (pile.FarmTasksActive) return;
        Matrix4x4 matrix = GUI.matrix;
        Color color = GUI.color;
        Vector2 screen = new Vector2(Screen.width, Screen.height);
        for (int i = 0; i < models.Length; i++)
        {
            float age = Age - Arrival(i);
            if (age < 0f)
                continue;
            float phase = Phase(i, age);
            Vector2 point = Vector2.Scale(HandPoint(player.ViewCamera, i, phase), screen);
            if (age >= 0.46f)
                continue;
            float progress = age / 0.46f;
            Vector2 birth = Vector2.Scale(Vector2.Lerp(Entry(i), HandPoint(player.ViewCamera, i, 0.25f), 0.55f), screen);
            for (int puff = 0; puff < 6; puff++)
            {
                float angle = puff * Mathf.PI / 3f + i * 0.71f;
                Vector2 drift = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float size = Screen.height * (0.09f + progress * 0.13f);
                Vector2 center = Vector2.Lerp(birth, point, 0.22f) + drift * size * (0.18f + progress * 0.48f);
                GUI.color = new Color(1f, 1f, 1f, 0.89f * (1f - progress) * Mathf.Clamp01(age / 0.04f));
                GUI.DrawTexture(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), smoke);
            }
        }
        GUI.matrix = matrix;
        GUI.color = color;
    }

    private static Texture2D BuildSmoke()
    {
        const int resolution = 96;
        var texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false)
        {
            name = "Rapid Sweep soft white smoke",
            wrapMode = TextureWrapMode.Clamp
        };
        var colors = new Color32[resolution * resolution];
        for (int y = 0; y < resolution; y++)
        for (int x = 0; x < resolution; x++)
        {
            Vector2 uv = new Vector2(x, y) / (resolution - 1);
            float radial = ((uv - Vector2.one * 0.5f) * 2f).magnitude;
            float noise = Mathf.PerlinNoise(uv.x * 6f + 1.3f, uv.y * 6f + 7.2f);
            float alpha = 1f - Mathf.SmoothStep(0f, 1f, radial * (1.16f + 0.34f * noise));
            colors[y * resolution + x] = new Color(1f, 1f, 1f, alpha);
        }
        texture.SetPixels32(colors);
        texture.Apply(false, true);
        return texture;
    }

    private void PrepareMotionEffects(Transform view)
    {
        if (!trailMaterial)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader)
                trailMaterial = new Material(shader) { name = "Rapid Sweep native trails" };
        }
        if (!ghostMaterial && trailMaterial)
            ghostMaterial = new Material(trailMaterial) { name = "Rapid Sweep transparent hand" };

        int stroke = Mathf.FloorToInt(Age / Beat);
        int spraySide = stroke % 2 == 0 ? -1 : 1;
        for (int hand = 0; hand < models.Length; hand++)
        {
            ClearMotion(hand);
            var model = models[hand];
            if (model == null)
                continue;

            for (int line = 0; trailMaterial && line < trails.GetLength(1); line++)
            {
                if (trails[hand, line])
                    continue;
                var node = new GameObject("Rapid Sweep Trail Renderer") { layer = model.Root.gameObject.layer };
                node.transform.SetParent(model.Root, false);
                node.transform.localPosition = new Vector3((line - 1) * 0.085f, 0.11f, 0f);
                var trail = node.AddComponent<TrailRenderer>();
                trail.sharedMaterial = trailMaterial;
                trail.time = 0.052f;
                trail.minVertexDistance = 0.008f;
                trail.numCapVertices = 3;
                trail.startWidth = line == 1 ? 0.012f : 0.006f;
                trail.endWidth = 0f;
                trail.startColor = new Color(1f, 0.83f, 0.30f, 0.94f);
                trail.endColor = new Color(1f, 0.58f, 0.20f, 0f);
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                trail.emitting = false;
                trails[hand, line] = trail;
            }

            for (int slot = 0; !pile.FarmTasksActive && ghostMaterial && slot < ghosts.GetLength(1); slot++)
            {
                if (ghosts[hand, slot] != null)
                    continue;
                var node = new GameObject("Rapid Sweep 3D afterimage") { layer = model.Root.gameObject.layer };
                node.transform.SetParent(view, false);
                var mesh = new Mesh { name = "Rapid Sweep baked hand pose" };
                mesh.MarkDynamic();
                node.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = node.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = ghostMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.enabled = false;
                ghosts[hand, slot] = new Ghost { Root = node.transform, Mesh = mesh, Renderer = renderer };
            }
        }
    }

    private void UpdateMotion(int hand, RecoveryToonHands.SweepModel model, Camera view, float age)
    {
        for (int line = 0; line < trails.GetLength(1); line++)
        {
            var trail = trails[hand, line];
            if (trail)
                trail.emitting = true;
        }
        var skin = model.Renderer as SkinnedMeshRenderer;
        for (int slot = 0; slot < ghosts.GetLength(1); slot++)
        {
            var ghost = ghosts[hand, slot];
            if (ghost == null)
                continue;
            float historicalAge = age - 0.021f * (slot + 1);
            ghost.Renderer.enabled = historicalAge >= 0f;
            if (!ghost.Renderer.enabled)
                continue;

            PoseModel(hand, model, view, historicalAge);
            var filter = ghost.Root.GetComponent<MeshFilter>();
            if (skin)
                skin.BakeMesh(ghost.Mesh, false);
            Mesh mesh = skin ? ghost.Mesh : model.Mesh;
            if (filter.sharedMesh != mesh)
            {
                filter.sharedMesh = mesh;
                var materials = new Material[mesh.subMeshCount];
                System.Array.Fill(materials, ghostMaterial);
                ghost.Renderer.sharedMaterials = materials;
            }
            ghost.Root.SetParent(model.Root.parent, false);
            ghost.Root.localPosition = model.Root.localPosition + Vector3.forward * 0.012f;
            ghost.Root.localRotation = model.Root.localRotation;
            ghost.Root.localScale = model.Root.localScale;
            ghost.Properties.SetColor("_Color", new Color(1f, 0.76f, 0.27f, Mathf.Lerp(0.17f, 0.035f, slot / (float)(ghosts.GetLength(1) - 1))));
            ghost.Renderer.SetPropertyBlock(ghost.Properties);
        }
    }

    private void ClearMotion(int hand)
    {
        for (int slot = 0; slot < ghosts.GetLength(1); slot++)
        {
            var ghost = ghosts[hand, slot];
            if (ghost == null)
                continue;
            ghost.Renderer.enabled = false;
        }
        for (int line = 0; line < trails.GetLength(1); line++)
        {
            var trail = trails[hand, line];
            if (!trail)
                continue;
            trail.emitting = false;
            trail.Clear();
        }
    }

    private void OnDisable(){
        if (Powered == this) Powered = null;
        if (aura) Destroy(aura.gameObject);
        HideHandEffects();
    }

    private void HideHandEffects()
    {
        int stroke = Mathf.FloorToInt(Age / Beat);
        int spraySide = stroke % 2 == 0 ? -1 : 1;
        for (int hand = 0; hand < models.Length; hand++) ClearMotion(hand);
        foreach (var model in models)
            if (model != null && model.Root)
                model.Root.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        Destroy(speedSlash);
        Destroy(smoke);
        Destroy(trailMaterial);
        Destroy(ghostMaterial);
        foreach (var ghost in ghosts)
        {
            if (ghost == null)
                continue;
            if (ghost.Root) Destroy(ghost.Root.gameObject);
            Destroy(ghost.Mesh);
        }
        foreach (var model in models)
        {
            if (model == null)
                continue;
            if (model.Root) Destroy(model.Root.gameObject);
            Destroy(model.Mesh);
        }
    }
}


internal sealed class RapidSweepAura : MonoBehaviour
{
    const int Columns = 25;
    const int Rows = 6;
    const int StrawCount = 30;
    const int FlameVertices = Columns * Rows;
    static readonly float[] Levels = { .02f, .08f, .25f, .48f, .70f, 1f };
    static readonly float[] Widths = { .45f, .81f, 1f, .98f, .81f, .51f };
    Mesh mesh;
    Material material;
    Transform body;
    Camera view;
    bool gold;
    Vector3[] vertices;
    Color[] colors;

    internal static RapidSweepAura Spawn(Transform body, Camera view, bool gold)
    {
        var shader = Shader.Find("Sprites/Default");
        if (!shader) return null;
        var root = new GameObject("Rapid Sweep aura");
        var aura = root.AddComponent<RapidSweepAura>();
        aura.body = body;
        aura.view = view;
        aura.gold = gold;
        aura.vertices = new Vector3[FlameVertices + (gold ? StrawCount * 4 : 0)];
        aura.colors = new Color[aura.vertices.Length];
        aura.mesh = new Mesh { name = "Rapid Sweep flame envelope" };
        aura.mesh.MarkDynamic();
        aura.mesh.vertices = aura.vertices;
        var indices = new System.Collections.Generic.List<int>();
        void Quad(int a, int b, int c, int d)
        {
            indices.Add(a); indices.Add(b); indices.Add(c);
            indices.Add(a); indices.Add(c); indices.Add(d);
        }
        for (int row = 0; row < Rows - 1; row++)
            for (int column = 0; column < Columns - 1; column++)
            {
                int corner = row * Columns + column;
                Quad(corner, corner + Columns, corner + Columns + 1, corner + 1);
            }
        if (gold)
            for (int i = FlameVertices; i < aura.vertices.Length; i += 4)
                Quad(i, i + 1, i + 2, i + 3);
        aura.mesh.SetTriangles(indices, 0, false);
        root.AddComponent<MeshFilter>().sharedMesh = aura.mesh;
        aura.material = new Material(shader);
        root.AddComponent<MeshRenderer>().sharedMaterial = aura.material;
        return aura;
    }

    void LateUpdate()
    {
        if (!body || !view) return;
        float t = Time.time;
        float width = gold ? 7.6f : 5.3f;
        float height = (gold ? 13.8f : 8.6f) * 1.5f;
        Color outer = gold ? new Color(1f, .58f, .035f) : new Color(1f, .23f, .025f);
        Color inner = gold ? new Color(1f, .94f, .45f) : new Color(1f, .72f, .13f);
        for (int row = 0; row < Rows; row++)
            for (int column = 0; column < Columns; column++)
            {
                float x = column * 2f / (Columns - 1) - 1f;
                float edge = Mathf.Abs(x);
                float up = Levels[row];
                float flicker = Mathf.Sin(t * 15f + column * 2.9f - row * 1.7f);
                float tongues = (column % 3 == 1 ? .32f : -.12f) + .10f * flicker;
                float y = up + Mathf.Pow(up, 3f) * (tongues - .30f * edge);
                float flare = 1f + .045f * flicker + .072f * Mathf.Sin(t * 9f + row);
                int index = row * Columns + column;
                // Keep the core behind the mole and wrap the rim around both sides.
                float depth = width * Mathf.Lerp(.25f, -.53f, Mathf.SmoothStep(0f, 1f, edge));
                vertices[index] = new Vector3(x * width * Widths[row] * flare, y * height, depth);
                float rim = Mathf.Clamp01(1f - Mathf.Abs(edge - .84f) * 5.6f);
                float crown = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.42f, .79f, up));
                float foot = row == 1 ? .34f : 0f;
                Color color = Color.Lerp(outer, inner, Mathf.Max(.64f * rim, .66f * crown));
                color.a = Mathf.Clamp01(.18f + rim * .76f + crown * .59f + foot);
                if (column == 0 || column == Columns - 1 || row == 0 || row == Rows - 1)
                    color.a *= row == Rows - 1 ? .72f : .30f;
                colors[index] = color;
            }
        if (gold) UpdateStraw(t, width, height / 1.5f);
        mesh.vertices = vertices;
        mesh.colors = colors;
        mesh.bounds = new Bounds(Vector3.up * 12f, new Vector3(24f, 34f, 24f));
    }

    void OnEnable() => UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += FaceCamera;
    void OnDisable() => UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= FaceCamera;

    void FaceCamera(UnityEngine.Rendering.ScriptableRenderContext context, Camera camera)
    {
        if (camera != view || !body) return;
        Vector3 toCamera = Vector3.ProjectOnPlane(view.transform.position - body.position, Vector3.up);
        Quaternion rotation = toCamera.sqrMagnitude > .04f
            ? Quaternion.LookRotation(-toCamera) : Quaternion.Euler(0, view.transform.eulerAngles.y, 0);
        transform.SetPositionAndRotation(body.position, rotation);
    }

    void UpdateStraw(float t, float width, float height)
    {
        for (int i = 0; i < StrawCount; i++)
        {
            float seed = i * 2.39996f;
            float phase = Mathf.Repeat(t * (.30f + (i % 4) * .085f) + i * .618f, 1f);
            float orbit = seed + phase * 3.2f;
            float radius = width * (.50f + (i % 7) * .056f + phase * .36f);
            Vector3 center = new Vector3(Mathf.Sin(orbit) * radius, phase * height, Mathf.Cos(orbit) * radius - width * .37f);
            Vector3 axis = new Vector3(Mathf.Sin(t * 5f + seed), Mathf.Cos(t * 5f + seed), 0) * (.25f + (i % 4) * .084f);
            Vector3 across = Vector3.Cross(axis, Vector3.forward) * .19f;
            int index = FlameVertices + i * 4;
            vertices[index] = center - axis - across;
            vertices[index + 1] = center + axis - across;
            vertices[index + 2] = center + axis + across;
            vertices[index + 3] = center - axis + across;
            Color color = new Color(.73f + (i % 3) * .11f, .46f + (i % 3) * .12f, .10f,
                Mathf.Clamp01(Mathf.Sin(phase * Mathf.PI) * 1.8f));
            for (int corner = 0; corner < 4; corner++) colors[index + corner] = color;
        }
    }

    void OnDestroy()
    {
        Destroy(mesh);
        Destroy(material);
    }
}


internal sealed class RapidSweepBurst : MonoBehaviour
{
    private readonly Transform[] pieces = new Transform[20];
    private readonly Vector3[] velocities = new Vector3[20];
    private readonly Vector3[] sizes = new Vector3[20];
    private Material material;
    private Mesh mesh;
    private bool smoke;
    private float age;

    internal static void EmitCloth(Vector3 chest)
    {
        var root = new GameObject("Rapid Sweep torn cloth");
        root.transform.position = chest;
        root.AddComponent<RapidSweepBurst>().Build(false);
    }

    internal static void EmitSmoke(Transform owner, Bounds body)
    {
        var root = new GameObject("Rapid Sweep white smoke");
        root.transform.position = body.center;
        root.transform.SetParent(owner,true);
        float height = Mathf.Max(1.8f,body.size.y + .42f);
        float width = Mathf.Max(height*.72f, Mathf.Max(body.size.x,body.size.z)+.48f);
        root.transform.localScale = new Vector3(width,height,width);
        root.AddComponent<RapidSweepBurst>().Build(true);
    }

    private void Build(bool whiteSmoke)
    {
        smoke = whiteSmoke;
        mesh = new Mesh();
        mesh.vertices = smoke ? new[]{Vector3.up,Vector3.right,Vector3.forward,Vector3.left,Vector3.back,Vector3.down}
                              : new[]{new Vector3(-1,1,0),new Vector3(1,.65f,0),new Vector3(.4f,-1,.3f),new Vector3(-.25f,-.35f,-.2f),new Vector3(-.8f,-.7f,0)};
        mesh.triangles = smoke ? new[]{0,2,1,0,3,2,0,4,3,0,1,4,5,1,2,5,2,3,5,3,4,5,4,1}
                               : new[]{0,1,3,1,2,3,0,3,4,3,1,0,3,2,1,4,3,0};
        // Separate face vertices preserve the hard facets in the smoke.
        var source=mesh.vertices;
        var indices=mesh.triangles;
        var faces=new Vector3[indices.Length];
        for(int i=0;i<indices.Length;i++){faces[i]=source[indices[i]];indices[i]=i;}
        mesh.Clear();mesh.vertices=faces;mesh.triangles=indices;mesh.RecalculateNormals();
        material=new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        for(int i=0;i<pieces.Length;i++)
        {
            float angle=i*2.39996f;
            Vector3 radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            var piece=new GameObject(smoke?"Puff":"Scrap");
            pieces[i]=piece.transform;
            pieces[i].SetParent(transform,false);
            pieces[i].localPosition=radial*(smoke?.46f:.55f)+Vector3.up*((i%5-2)*.16f);
            pieces[i].localRotation=Quaternion.Euler(i*41,i*59,i*13);
            sizes[i]=(smoke?new Vector3(.42f,.35f,.40f):new Vector3(.12f,.17f,.09f))*(.85f+.1f*(i%5));
            if(smoke)
            {
                // Five overlapping tiers cover the silhouette from the feet to above the head.
                int tier=i/4;
                float ringAngle=(i%4 + tier*.37f)*Mathf.PI*.5f;
                radial=new Vector3(Mathf.Cos(ringAngle),0,Mathf.Sin(ringAngle));
                pieces[i].localPosition=radial*.28f+Vector3.up*((tier-2)*.21f);
                sizes[i]=new Vector3(.49f,.39f,.49f);
            }
            pieces[i].localScale=sizes[i];
            velocities[i]=smoke ? radial*.26f+Vector3.up*.12f : radial*3.2f+Vector3.up*(.55f+i%4*.3f);
            piece.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=piece.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            var props=new MaterialPropertyBlock();
            Color tint=smoke?Color.white:(i%3==0?new Color(.91f,.88f,.80f):new Color(.13f,.14f,.15f));
            props.SetColor("_BaseColor",tint);props.SetColor("_Color",tint);
            renderer.SetPropertyBlock(props);
        }
    }

    private void Update()
    {
        float dt=Time.deltaTime;
        age+=dt;
        float life=smoke?.38f:.88f;
        if(age>=life){Destroy(gameObject);return;}
        for(int i=0;i<pieces.Length;i++)
        {
            pieces[i].localPosition+=velocities[i]*dt;
            if(!smoke)velocities[i]+=Vector3.down*(6f*dt);
            pieces[i].Rotate(dt*(smoke?24:215),dt*65,dt*42);
            pieces[i].localScale=sizes[i]*(smoke?1+.5f*Mathf.Sin(age/life*Mathf.PI):1)*(1-Mathf.SmoothStep(0,1,(age/life-.5f)*2));
        }
    }
    private void OnDestroy(){Destroy(material);Destroy(mesh);}
}
