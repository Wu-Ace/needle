using UnityEngine;

// World-space puffs stay at the point where an actor appears or vanishes.
internal sealed class RecoveryGiftSpawnSmoke : MonoBehaviour
{
    internal const float LeadTime = .16f;
    static Mesh puffMesh;
    static Material puffMaterial;
    Renderer[] hidden;
    float revealAt;

    internal static void Play(Transform actor, float scale, int count = 12)
    {
        var reveal = actor.gameObject.AddComponent<RecoveryGiftSpawnSmoke>();
        var renderers = actor.GetComponentsInChildren<Renderer>();
        reveal.hidden = System.Array.FindAll(renderers, renderer => !renderer.forceRenderingOff);
        foreach (var renderer in reveal.hidden) renderer.forceRenderingOff = true;
        reveal.revealAt = Time.time + LeadTime;

        Burst(actor, scale, count, departing: false);
    }

    internal static void Depart(Transform actor, float scale, int count = 12)
    {
        Burst(actor, scale, count, departing: true);
    }

    internal static void TransformSmoke(Transform actor)
    {
        Burst(actor, 1f, 24, departing: false, transforming: true);
    }

    static void Burst(Transform actor, float scale, int count, bool departing, bool transforming = false)
    {
        var root = new GameObject(departing ? "Gift departure white smoke" : "Gift spawn white smoke");
        if (transforming) root.name = "Cyclone transformation smoke";
        if (departing)
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, actor.gameObject.scene);
        else
            root.transform.SetParent(actor, false);
        root.transform.position = actor.position;
        var particles = root.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = .15f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.55f, .9f);
        main.startSpeed = 0;
        main.maxParticles = count;
        main.simulationSpace = transforming ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
        main.useUnscaledTime = true;
        main.stopAction = ParticleSystemStopAction.Destroy;
        var emission = particles.emission;
        emission.enabled = false;
        var shape = particles.shape;
        shape.enabled = false;
        var size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(
            new Keyframe(0, transforming ? .95f : .28f), new Keyframe(.24f, 1), new Keyframe(.52f, .85f), new Keyframe(1, 0)));
        var particleRenderer = root.GetComponent<ParticleSystemRenderer>();
        particleRenderer.renderMode = ParticleSystemRenderMode.Mesh;
        particleRenderer.mesh = GetPuffMesh();
        particleRenderer.sharedMaterial = GetPuffMaterial();
        particleRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        particleRenderer.receiveShadows = false;
        particles.Play();
        for (int i = 0; i < count; i++)
        {
            float angle = i * 2.399963f;
            Vector3 outward = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            var puff = new ParticleSystem.EmitParams
            {
                position = actor.position + (outward * .13f + Vector3.up * .21f) * scale,
                velocity = (outward * (1.2f + .65f * (i % 4) / 3f) +
                    Vector3.up * (.45f + .95f * (i % 5) / 4f)) * scale,
                startSize = (.54f + .40f * (i % 7) / 6f) * scale,
                rotation3D = new Vector3(i * 31, i * 47, i * 61)
            };
            if (transforming)
            {
                // Cover the swap on its first frame, including while running.
                float height = .32f + .46f * (i % 4);
                puff.position = outward * .28f + Vector3.up * height;
                puff.velocity = outward * (1.45f + .22f * (i % 5)) + Vector3.up * (.55f + .22f * (i % 3));
                puff.startSize = .91f + .11f * (i % 3);
                puff.startLifetime = .48f + .04f * (i % 6);
            }
            particles.Emit(puff, 1);
        }
    }

    void Update()
    {
        if (Time.time >= revealAt) Destroy(this);
    }

    void OnDisable()
    {
        if (hidden == null) return;
        foreach (var renderer in hidden)
            if (renderer) renderer.forceRenderingOff = false;
        hidden = null;
    }

    internal static Material GetPuffMaterial()
    {
        if (puffMaterial) return puffMaterial;
        puffMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"))
            { name = "Gift spawn smoke white", color = new Color(.93f, .96f, 1f) };
        puffMaterial.SetFloat("_Smoothness", 0);
        puffMaterial.SetColor("_EmissionColor", new Color(.42f, .46f, .51f));
        puffMaterial.EnableKeyword("_EMISSION");
        return puffMaterial;
    }

    internal static Mesh GetPuffMesh()
    {
        if (puffMesh) return puffMesh;
        float t = (1 + Mathf.Sqrt(5)) / 2;
        Vector3[] points = {
            new Vector3(-1,t,0), new Vector3(1,t,0), new Vector3(-1,-t,0), new Vector3(1,-t,0),
            new Vector3(0,-1,t), new Vector3(0,1,t), new Vector3(0,-1,-t), new Vector3(0,1,-t),
            new Vector3(t,0,-1), new Vector3(t,0,1), new Vector3(-t,0,-1), new Vector3(-t,0,1)
        };
        int[] faces = {
            0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
        };
        var vertices = new Vector3[faces.Length * 4];
        var triangles = new int[vertices.Length];
        int next = 0;
        for (int i = 0; i < faces.Length; i += 3)
        {
            Vector3 a = points[faces[i]], b = points[faces[i + 1]], c = points[faces[i + 2]];
            Vector3 ab = a + b, bc = b + c, ca = c + a;
            var facets = new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca };
            foreach (Vector3 point in facets)
            {
                vertices[next] = point.normalized * .5f;
                triangles[next] = next;
                next++;
            }
        }
        puffMesh = new Mesh { name = "Faceted gift smoke puff", vertices = vertices, triangles = triangles };
        puffMesh.RecalculateNormals();
        puffMesh.RecalculateBounds();
        return puffMesh;
    }
}

