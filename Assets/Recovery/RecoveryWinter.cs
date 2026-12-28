using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public sealed class RecoveryWinter : MonoBehaviour
{
    static readonly Color Snow = new Color(.89f, .94f, .98f);
    static readonly Dictionary<int, List<Object>> groundAssets = new Dictionary<int, List<Object>>();
    ParticleSystem flakes;
    // Seed both volumes once. Wrapping in world axes preserves parallax as the player moves.
    const int NearCount = 220;
    readonly ParticleSystem.Particle[] snowParticles = new ParticleSystem.Particle[NearCount + 820];
    readonly Vector3[] offsets = new Vector3[NearCount + 820];
    Vector3 previousCameraPosition;
    Light winterSun;
    int daylightScene;
    public static bool Applies(Scene scene) => scene.name == "Lobby" || scene.name == "NeedleInAHaystack";

    void OnEnable() => SceneManager.sceneUnloaded += ReleaseGround;
    void OnDisable() => SceneManager.sceneUnloaded -= ReleaseGround;

    static void ReleaseGround(Scene scene)
    {
        RecoveryLandscape.ReleaseScene(scene);
        if (!groundAssets.TryGetValue(scene.handle, out var assets)) return;
        foreach (var asset in assets) Destroy(asset);
        groundAssets.Remove(scene.handle);
    }

    public static void ApplyGround(Terrain terrain)
    {
        var data = terrain.terrainData;
        var layers = data.terrainLayers;
        // The level may already have applied the winter layers to this runtime copy.
        if (layers.Length == 0 || (layers[0] && layers[0].name == "Faceted snow")) return;
        var scene = terrain.gameObject.scene;
        if (!groundAssets.TryGetValue(scene.handle, out var assets))
        {
            assets = new List<Object>();
            groundAssets.Add(scene.handle, assets);
        }

        var size = new Vector2(data.size.x, data.size.z);
        var origin = terrain.transform.position;
        var powder = MakeGround(origin, size, false);
        assets.Add(powder);
        for (int i = 0; i < layers.Length; ++i)
        {
            bool road = i == 1 && terrain.name == "Compact Nature Terrain";
            var texture = road ? MakeGround(origin, size, true) : powder;
            if (road) assets.Add(texture);
            layers[i] = new TerrainLayer
            {
                name = road ? "Faceted snow and earth" : "Faceted snow",
                tileSize = size,
                diffuseTexture = texture,
                smoothness = .08f
            };
            assets.Add(layers[i]);
        }
        data.terrainLayers = layers;
        terrain.detailObjectDensity = 0f;
    }

    static Texture2D MakeGround(Vector3 origin, Vector2 extent, bool road)
    {
        const int resolution = 192;
        var texture = new Texture2D(resolution, resolution, TextureFormat.RGB24, true)
        {
            name = road ? "Winter path" : "Low-poly snow field",
            wrapMode = TextureWrapMode.Clamp,
            anisoLevel = 4
        };
        var pixels = new Color32[resolution * resolution];
        bool richerSnow = RecoveryWinterPalette.Enabled;
        Color soil = richerSnow ? new Color(.58f, .43f, .32f) : new Color(.54f, .46f, .39f);
        Color shade = new Color(.71f, .81f, .91f);
        Color sunlit = new Color(.99f, .96f, .89f);
        for (int z = 0; z < resolution; ++z)
        for (int x = 0; x < resolution; ++x)
        {
            float worldX = origin.x + x * extent.x / (resolution - 1);
            float worldZ = origin.z + z * extent.y / (resolution - 1);
            float u = worldX * .23f + worldZ * .088f;
            float v = worldZ * .26f - worldX * .064f;
            // Tilt and warp the triangle grid so the facets vary in size and silhouette.
            u += (Mathf.PerlinNoise(worldX * .12f + 45, worldZ * .12f + 9) - .5f) * 1.5f;
            v += (Mathf.PerlinNoise(worldX * .10f + 19, worldZ * .10f + 94) - .5f) * 1.5f;
            int cellU = Mathf.FloorToInt(u);
            int cellV = Mathf.FloorToInt(v);
            int half = u - cellU + v - cellV > 1f ? 1 : 0;
            float facet = FacetValue(cellU, cellV, half);
            float drift = Mathf.PerlinNoise(worldX * .025f + 64, worldZ * .025f + 32);
            Color snow = Snow * (.83f + .07f * drift + .18f * facet);
            if (richerSnow)
                snow = Color.Lerp(shade, sunlit, Mathf.Clamp01(.19f + .55f * facet + .35f * drift));
            float packedSnow = Mathf.InverseLerp(.20f, .77f, drift * .75f + facet * .25f);
            pixels[z * resolution + x] = road ? Color.Lerp(soil, snow, packedSnow) : snow;
        }
        texture.SetPixels32(pixels);
        texture.Apply(true, true);
        return texture;
    }

    static float FacetValue(int x, int z, int half)
    {
        uint hash = unchecked((uint)x * 374761393u + (uint)z * 668265263u + (uint)half * 2246822519u);
        hash = unchecked((hash ^ (hash >> 13)) * 1274126177u);
        return ((hash ^ (hash >> 16)) & 255u) / 255f;
    }

    float nextLobbyGroundCheck;
    void LateUpdate()
    {
        var scene = SceneManager.GetActiveScene();
        if (!Applies(scene)) return;
        if(scene.name=="Lobby" && Time.unscaledTime>=nextLobbyGroundCheck){
            nextLobbyGroundCheck=Time.unscaledTime+1f;
            foreach(var ground in Terrain.activeTerrains){
                if(!ground || !ground.terrainData || ground.gameObject.scene!=scene) continue;
                var layers=ground.terrainData.terrainLayers;
                if(layers.Length>0 && layers[0] && layers[0].name!="Faceted snow") ApplyGround(ground);
            }
        }
        var sun = RenderSettings.sun;
        bool sunnyFarm = scene.name == "NeedleInAHaystack";
        if (sunnyFarm && daylightScene != scene.handle)
        {
            daylightScene = scene.handle;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.92f, .97f, 1f);
            RenderSettings.ambientEquatorColor = new Color(.96f, .97f, .98f);
            RenderSettings.ambientGroundColor = new Color(.88f, .87f, .84f);
            if (!sun)
            {
                foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (light.type == LightType.Directional && light.gameObject.scene == scene && light.isActiveAndEnabled)
                    {
                        RenderSettings.sun = sun = light;
                        break;
                    }
            }
        }
        if (sun && sun != winterSun)
        {
            sun.color = Color.Lerp(sun.color, RecoveryWinterPalette.Enabled ? new Color(1f, .89f, .76f) : new Color(.87f, .94f, 1f), .35f);
            if (sunnyFarm)
            {
                // Farm daylight measured at the Physics Hay forward pass (linear RGB).
                sun.useColorTemperature = false;
                sun.color = new Color(1f, 1.0918505f / 1.86f, .6144394f / 1.86f).gamma;
                sun.transform.rotation = Quaternion.LookRotation(-new Vector3(.3688881f, .5843049f, .7228483f));
                sun.intensity = 1.86f;
            }
            else if (RecoveryWinterPalette.Enabled && sun.shadows != LightShadows.None)
                sun.shadowStrength = Mathf.Max(sun.shadowStrength, .78f);
            winterSun = sun;
        }

        var camera = Camera.main;
        if (!camera && scene.name == "Lobby")
        {
            var lobby = GameObject.Find("Lobby Camera");
            if (lobby) camera = lobby.GetComponent<Camera>();
        }
        if (!camera) return;
        Vector3 center = camera.transform.position;
        if (!flakes || flakes.gameObject.scene != scene)
        {
            if (flakes) Destroy(flakes.gameObject);
            var go = new GameObject("Light winter snowfall");
            SceneManager.MoveGameObjectToScene(go, scene);
            flakes = go.AddComponent<ParticleSystem>();
            var foreground = new GameObject("Near-camera flurries", typeof(RectTransform), typeof(Canvas));
            foreground.transform.SetParent(go.transform, false);
            var canvas = foreground.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MinValue;
            var graphic = new GameObject("Flakes", typeof(RectTransform)).AddComponent<RecoverySnowGraphic>();
            graphic.transform.SetParent(canvas.transform, false);
            graphic.rectTransform.anchorMin = graphic.rectTransform.offsetMin = Vector2.zero;
            graphic.rectTransform.anchorMax = Vector2.one;
            graphic.rectTransform.offsetMax = Vector2.zero;
            graphic.raycastTarget = false;
            flakes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = flakes.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = snowParticles.Length;
            var emission = flakes.emission;
            emission.enabled = false;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.maxParticleSize = .012f;
            if (scene.name == "Lobby")
                renderer.enabled = false;
            else
                RecoveryWeatherArt.Replace(renderer, "Weather/Snow");

            var random = new System.Random(2411);
            for (int i = 0; i < offsets.Length; ++i)
            {
                float width = i < NearCount ? 4f : 18f;
                offsets[i] = new Vector3((float)random.NextDouble() - .5f,
                    (float)random.NextDouble() - .5f, (float)random.NextDouble() - .5f) * width;
                snowParticles[i].startSize = (i < NearCount ? .011f : .034f) * (1f + (float)random.NextDouble());
                snowParticles[i].startColor = Color.white;
                snowParticles[i].startLifetime = snowParticles[i].remainingLifetime = 1000f;
            }
            previousCameraPosition = center;
            flakes.Play();
        }
        flakes.transform.position = center;
        Vector3 travel = center - previousCameraPosition;
        previousCameraPosition = center;
        float dt = Time.deltaTime;
        for (int i = 0; i < offsets.Length; ++i)
        {
            float width = i < NearCount ? 4f : 18f;
            float half = width * .5f;
            Vector3 p = offsets[i] - travel;
            p.x += (.08f + (i % 5) * .026f) * dt;
            p.y -= (.55f + (i % 13) * .048f) * dt;
            p.z += ((i % 7) - 3) * .028f * dt;
            p.x = Mathf.Repeat(p.x + half, width) - half;
            p.y = Mathf.Repeat(p.y + half, width) - half;
            p.z = Mathf.Repeat(p.z + half, width) - half;
            snowParticles[i].position = offsets[i] = p;
        }
        if (scene.name != "Lobby" && flakes.TryGetComponent<ParticleSystemRenderer>(out var snowRenderer))
        {
            var material = snowRenderer.sharedMaterial;
            if (!material || !material.shader || !material.shader.isSupported ||
                material.shader.name == "Hidden/InternalErrorShader")
                RecoveryWeatherArt.Replace(snowRenderer, "Weather/Snow");
        }
        flakes.SetParticles(snowParticles, snowParticles.Length);
    }
}
internal sealed class RecoverySnowGraphic : UnityEngine.UI.MaskableGraphic
{
    readonly Vector2[] positions = new Vector2[84];
    readonly float[] depths = new float[84];
    Camera view;
    Vector3 previousForward;
    float phase;

    protected override void Awake()
    {
        base.Awake();
        var random = new System.Random(941);
        for (int i = 0; i < positions.Length; i++)
        {
            positions[i] = new Vector2((float)random.NextDouble(), (float)random.NextDouble());
            depths[i] = (float)random.NextDouble();
        }
    }

    void LateUpdate()
    {
        var camera = Camera.main;
        Vector2 turn = Vector2.zero;
        if (camera && camera == view)
        {
            Vector3 projection = camera.WorldToViewportPoint(camera.transform.position + previousForward);
            if (projection.z > .25f) turn = new Vector2(projection.x - .5f, projection.y - .5f);
        }
        view = camera;
        if (view) previousForward = view.transform.forward;
        float dt = Time.deltaTime;
        phase += dt;
        for (int i = 0; i < positions.Length; i++)
        {
            float depth = depths[i];
            var p = positions[i] + turn;
            p.x += (.008f + .012f * Mathf.Sin(phase + i)) * dt * (1f + depth);
            p.y -= (.045f + .14f * depth) * dt;
            positions[i] = new Vector2(Mathf.Repeat(p.x, 1f), Mathf.Repeat(p.y, 1f));
        }
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = rectTransform.rect;
        for (int i = 0; i < positions.Length; i++)
        {
            Vector2 center = rect.min + Vector2.Scale(positions[i], rect.size);
            float radius = (.0014f + .0028f * depths[i]) * rect.height;
            int start = mesh.currentVertCount;
            mesh.AddVert(center, new Color32(255, 254, 250, 228), Vector2.zero);
            for (int edge = 0; edge < 6; edge++)
            {
                float angle = edge * Mathf.PI / 3f + i;
                var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                mesh.AddVert(center + dir * radius, new Color32(202, 221, 234, 68), Vector2.zero);
            }
            for (int edge = 0; edge < 6; edge++)
                mesh.AddTriangle(start, start + 1 + edge, start + 1 + (edge + 1) % 6);
        }
    }
}
