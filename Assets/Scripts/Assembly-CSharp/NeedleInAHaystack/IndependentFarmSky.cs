using UnityEngine;

namespace NeedleInAHaystack
{
    [DisallowMultipleComponent]
    internal sealed class IndependentFarmSky : MonoBehaviour
    {
        private const int Width = 256;
        private const int Height = 128;
        private static IndependentFarmSky current;
        private static AssetBundle shaderBundle;
        private Material sky;
        private Material previousSky;
        private bool stormActive;
        private Texture2D panorama;
        private Material cameraSky;
        private Texture2D cameraTexture;
        private Skybox cameraBox;
        private Material oldMaterial;
        private bool addedBox, oldEnabled;
        private static readonly Color[] Colors = {
            new Color(.34f,.65f,.98f), new Color(.22f,.80f,.82f),
            new Color(.68f,.54f,.92f), new Color(.99f,.79f,.23f),
            new Color(.98f,.57f,.37f), new Color(.89f,.53f,.72f),
            new Color(.44f,.81f,.63f), new Color(.49f,.55f,.91f)
        };
        internal static int PaletteCount => Colors.Length;
        private static float Luma(Color c) => .2126f*c.r + .7152f*c.g + .0722f*c.b;

        private void SetPalette(int index)
        {
            if (!cameraSky) cameraSky = new Material(sky);
            if (!cameraTexture) cameraTexture = Instantiate(panorama);
            Color[] pixels = panorama.GetPixels();
            Color hue = Colors[index].linear;
            float hueLuma = Luma(hue);
            for (int i = 0; i < pixels.Length; i++)
            {
                Color original = pixels[i];
                float lum = Luma(original.linear);
                Color chroma = hue - new Color(hueLuma,hueLuma,hueLuma);
                float strength = Mathf.Clamp01((original.maxColorComponent - Mathf.Min(original.r, Mathf.Min(original.g,original.b))) * 3f);
                for (int channel = 0; channel < 3; channel++)
                {
                    float c = chroma[channel];
                    if (c > 0) strength = Mathf.Min(strength,(1f-lum)/c);
                    if (c < 0) strength = Mathf.Min(strength,-lum/c);
                }
                strength *= .65f;
                pixels[i] = new Color(lum+chroma.r*strength,lum+chroma.g*strength,lum+chroma.b*strength).gamma;
            }
            cameraTexture.SetPixels(pixels);
            cameraTexture.Apply();
            cameraSky.SetTexture("_MainTex",cameraTexture);
        }

        private void LateUpdate()
        {
            Camera view = Camera.main;
            if (cameraBox && (!view || cameraBox.gameObject != view.gameObject)) ReleaseCamera();
            if (!view || !cameraSky) return;
            if (!cameraBox)
            {
                cameraBox = view.GetComponent<Skybox>();
                addedBox = !cameraBox;
                if (addedBox) cameraBox = view.gameObject.AddComponent<Skybox>();
                oldMaterial = cameraBox.material;
                oldEnabled = !addedBox && cameraBox.enabled;
            }
            bool active = !stormActive && RecoveryStrawAscension.SkyDaylight >= 1f;
            cameraBox.material = active ? cameraSky : oldMaterial;
            cameraBox.enabled = active || oldEnabled;
        }

        private void ReleaseCamera()
        {
            if (!cameraBox) return;
            cameraBox.material = oldMaterial;
            cameraBox.enabled = oldEnabled;
            if (addedBox) Destroy(cameraBox);
            cameraBox = null;
        }

        internal static void Configure(GameObject owner, ProceduralBiomeProfile biome)
        {
            if (biome == null)
                return;

            if (shaderBundle == null)
                shaderBundle = AssetBundle.LoadFromFile(System.IO.Path.Combine(
                    RecoveryArt.RuntimeFolder, "independent-farm-sky"));
            Shader shader = shaderBundle != null
                ? shaderBundle.LoadAsset<Shader>("Assets/IndependentFarmSky.shader")
                : null;
            if (shader == null)
            {
                Debug.LogError("[IndependentFarmSky] Independent sky shader bundle is unavailable.");
                return;
            }

            IndependentFarmSky presentation = owner.GetComponent<IndependentFarmSky>();
            if (presentation == null)
                presentation = owner.AddComponent<IndependentFarmSky>();
            presentation.ApplyPalette(shader, biome);

            foreach (GameObject root in owner.scene.GetRootGameObjects())
            {
                Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
                foreach (Transform candidate in transforms)
                {
                    if (candidate.name.StartsWith("COZY Outdoor Atmosphere", System.StringComparison.Ordinal)
                        && !owner.transform.IsChildOf(candidate))
                        candidate.gameObject.SetActive(false);
                }
            }
        }

        private void ApplyPalette(Shader shader, ProceduralBiomeProfile biome)
        {
            if (sky == null)
            {
                previousSky = RenderSettings.skybox;
                sky = new Material(shader) { name = "Independent Farm Sky" };
                panorama = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
                {
                    wrapModeU = TextureWrapMode.Repeat,
                    wrapModeV = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                sky.SetTexture("_MainTex", panorama);
                sky.SetColor("_Tint", Color.gray);
            }

            bool richerSky = RecoveryWinterPalette.Enabled;
            Color zenith = richerSky ? Color.Lerp(biome.SkyColor, new Color(.28f, .59f, .83f), .55f) : biome.SkyColor;
            Color horizon = richerSky ? Color.Lerp(biome.HorizonColor, new Color(.98f, .83f, .73f), .46f) : biome.HorizonColor;
            var pixels = new Color[Width * Height];
            for (int y = 0; y < Height; y++)
            {
                float latitude = ((y + 0.5f) / Height - 0.5f) * Mathf.PI;
                float altitude = Mathf.Sin(latitude);
                float radius = Mathf.Cos(latitude);
                Color background = altitude >= 0f
                    ? Color.Lerp(horizon, zenith, Mathf.Pow(altitude, 0.55f))
                    : Color.Lerp(horizon, biome.GroundColor, -altitude);
                for (int x = 0; x < Width; x++)
                {
                    float longitude = (x + 0.5f) / Width * 2f * Mathf.PI;
                    float nx = Mathf.Cos(longitude) * radius;
                    float nz = Mathf.Sin(longitude) * radius;
                    float broad = Mathf.PerlinNoise(9f + nx * 3f + altitude * 7f, 13f + nz * 3f);
                    float detail = Mathf.PerlinNoise(21f + nx * 8f, 31f + nz * 8f + altitude * 4f);
                    float cloud = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.49f, 0.72f, broad * 0.75f + detail * 0.25f));
                    cloud *= Mathf.SmoothStep(0f, 1f, (altitude - 0.23f) * 5f);
                    Color cloudColor = richerSky
                        ? Color.Lerp(new Color(.77f, .83f, .94f), new Color(1f, .96f, .88f), detail)
                        : new Color(.82f, .87f, .92f);
                    pixels[y * Width + x] = Color.Lerp(background, cloudColor, cloud);
                }
            }
            panorama.SetPixels(pixels);
            panorama.Apply();
            var progress = CampaignProgressService.Instance;
            int saved = progress != null ? progress.ActiveSkyPalette : 0;
            int fallback = progress != null ? (int)((uint)progress.ActiveRunSeed % PaletteCount) : 0;
            SetPalette(saved >= 1 && saved <= PaletteCount ? saved - 1 : fallback);
            RenderSettings.skybox = sky;
            current = this;
            Debug.Log("[IndependentFarmSky] Applied biome sky and procedural cloud layer.");
        }

        internal static bool ApplyActive(bool winterSkyAvailable)
        {
            if (current == null || current.sky == null || (winterSkyAvailable && !current.stormActive) || RecoveryStrawAscension.SkyDaylight < 1f)
                return false;
            RenderSettings.skybox = current.sky;
            return true;
        }
        internal static void SetStorm(float amount)
        {
            if (current == null || current.sky == null)
                return;
            current.stormActive = amount > 0f;
            current.sky.SetFloat("_Exposure", Mathf.Lerp(1f, 0.52f, amount));
            current.sky.SetColor("_Tint", Color.Lerp(Color.gray, new Color(0.34f, 0.40f, 0.49f), amount));
        }

        private void OnDestroy()
        {
            if (current == this)
                current = null;
            if (sky != null && RenderSettings.skybox == sky)
                RenderSettings.skybox = previousSky;
            ReleaseCamera();
            Destroy(cameraSky);
            Destroy(cameraTexture);
            Destroy(sky);
            Destroy(panorama);
        }
    }
}




