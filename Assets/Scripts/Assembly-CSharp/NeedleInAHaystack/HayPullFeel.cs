using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
    [DefaultExecutionOrder(1000)]
    internal sealed class HayPullFeel : MonoBehaviour
    {
        private sealed class Flipbook
        {
            internal Texture2D Atlas;
            internal int Frames, Columns, Rows;
            internal float Aspect;

            internal static Flipbook Load(string name)
            {
                string path = Path.Combine(Application.streamingAssetsPath, "HayPull", name);
                if (!File.Exists(path + ".png") || !File.Exists(path + ".txt")) return null;
                string[] info = File.ReadAllText(path + ".txt").Split(',');
                if(info.Length<3 || !int.TryParse(info[0],out int frames) || !int.TryParse(info[1],out int columns) || !int.TryParse(info[2],out int rows) || frames<=0 || columns<=0 || rows<=0 || frames>(long)columns*rows)return null;
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!texture.LoadImage(File.ReadAllBytes(path + ".png"), true))
                {
                    Destroy(texture);
                    return null;
                }
                texture.wrapMode = TextureWrapMode.Clamp;

                return new Flipbook { Atlas = texture, Frames = frames, Columns = columns,
                    Rows = rows, Aspect = (float)texture.width / columns / texture.height * rows };
            }

            internal void Draw(Vector2 center, float width, float phase, float opacity, bool flip, Color? tint = null)
            {
                int frame = Mathf.Clamp(Mathf.FloorToInt(Frames * phase), 0, Frames - 1);
                float height = width / Aspect;
                float cellWidth = 1f / Columns, cellHeight = 1f / Rows;
                float u = (frame % Columns + (flip ? 1 : 0)) * cellWidth;
                float v = 1f - (frame / Columns + 1) * cellHeight;
                GUI.color = tint ?? new Color(1, 1, 1, opacity);
                GUI.DrawTextureWithTexCoords(new Rect(center.x - width * .5f, center.y - height * .5f, width, height),
                    Atlas, new Rect(u, v, flip ? -cellWidth : cellWidth, cellHeight), true);
            }
        }

        private struct Stroke
        {
            internal Vector3 Point;
            internal float Time;
            internal int Side;
            internal bool Released, HandGrab, UseCollectSound;
        }

        private static HayPullFeel active;
        private Camera view;
        private Stroke left, right;
        private float lastStroke = -100f, rhythm, zoom, appliedFov, nativeFov, speedAt = -100f;
        private float handZoomAt = float.NegativeInfinity;
        private float beatAt, skyOffset, nextSkyFrame;
        private float shakeStrength;
        private bool fovApplied;
        private Flipbook impact, wind, speed;
        private const float DigImpactDuration = .28f;
        private float nextContinuousDigImpactAt;
        private static readonly System.Random DigImpactRandom = new System.Random();
        private readonly List<Flipbook> digImpacts = new List<Flipbook>(3);
        private readonly List<(Flipbook Animation, float Start, float Size)> digHits =
            new List<(Flipbook Animation, float Start, float Size)>(8);
        private ParticleSystem fountain;
        private Material fountainMaterial;
        private AudioSource sound;
        private AudioClip rip, beat, collect;
        private Texture2D ghost;
        private Texture2D animatedSky, sourceSky;
        private Material skyMaterial;
        private Color32[] skyPixels, shiftedSky;
        private Vector3 latestPoint;
        private Matrix4x4 broadcastProjection;
        private int broadcastFrame = -1;
        private readonly List<Transform> boundaryTrees = new List<Transform>();
        private readonly List<(Transform Tree, Vector3 LocalPosition)> posedTrees =
            new List<(Transform, Vector3)>();
        internal const float MoleRakeDuration = .28f;

        internal static bool MoleRake(Camera camera,out float age,out int side){
            age=active ? Time.unscaledTime-active.lastPoseAt : float.PositiveInfinity;
            side=active ? active.LastStrokeSide : -1;
            return active && active.view==camera && age<MoleRakeDuration;
        }
        internal int StrokeCount { get; private set; }
        private float lastPoseAt = -100f;
        internal static void PlayEmptyGrab(PhysicsPlayerController owner)
        {
            var feel = For(owner);
            if (!feel || Time.unscaledTime - feel.lastPoseAt < Gameplay.HaystackDirector.NormalHandGrabInterval) return;
            active = feel;
            feel.LastStrokeSide = NextSide(owner.ViewCamera);
            feel.lastPoseAt = Time.unscaledTime;
        }
        internal int LastStrokeSide { get; private set; }
        internal static int NextSide(Camera camera) => camera && camera.TryGetComponent<HayPullFeel>(out var feel) && feel.LastStrokeSide<0 ? 1 : -1;

        internal static void Play(PhysicsPlayerController owner, Vector3 point, HandSide hand, bool showDigImpact = true)
        {
            var feel = For(owner);
            if (!feel) return;
            var farm = Gameplay.HaystackDirector.ActiveLocalDirector;
            bool handGrab = farm && farm.FarmTasksActive && farm.GetEquippedTool(owner.OwnerClientId) == Gameplay.HayTool.Hands;
            if (showDigImpact) feel.QueueDigImpact();
            feel.Pull(point, hand, handGrab, showDigImpact && feel.collect != null);
        }

        internal static void PlayDigImpact(PhysicsPlayerController owner)
        {
            For(owner)?.QueueDigImpact();
        }

        internal static void PlayContinuousDigImpact(PhysicsPlayerController owner)
        {
            var feel = For(owner);
            float now = Time.unscaledTime;
            if (!feel || now < feel.nextContinuousDigImpactAt) return;
            feel.nextContinuousDigImpactAt = now + .05f;
            feel.QueueDigImpact();
        }

        private void QueueDigImpact()
        {
            if (collect) sound.PlayOneShot(collect, GameplaySfxPlayback.ResolveSfxVolume(.55f));
            if (digImpacts.Count == 0) return;
            float now = Time.unscaledTime;
            while (digHits.Count > 0 && now - digHits[0].Start >= DigImpactDuration)
                digHits.RemoveAt(0);

            var animation = digImpacts[DigImpactRandom.Next(digImpacts.Count)];
            float size = Mathf.Lerp(.75f, 2f, (float)DigImpactRandom.NextDouble());
            digHits.Add((animation, now, size));
        }

        internal static void RapidSpray(PhysicsPlayerController owner,Vector3 point,int side, int comboTier)
        {
            var feel = For(owner);
            if (!feel) return;
            if (comboTier >= 10) feel.StartCoroutine(feel.SprayCombo(point, side, comboTier));
            else feel.Spray(point, side, true);
        }

        private static HayPullFeel For(PhysicsPlayerController owner)
        {
            if (!owner || !owner.IsOwner || !owner.ViewCamera || !owner.ViewCamera.enabled ||
                SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
            Camera camera = owner.ViewCamera;
            if (!camera.TryGetComponent(out HayPullFeel feel))
            {
                feel = camera.gameObject.AddComponent<HayPullFeel>();
                feel.Initialize(camera);
            }
            return feel;
        }

        private void Initialize(Camera camera)
        {
            view = camera;
            impact = Flipbook.Load("impact");
            wind = Flipbook.Load("wind");
            speed = Flipbook.Load("speed");
            foreach (string name in new[] { "punch_impact", "impact_ring", "critical_hit" })
            {
                var animation = Flipbook.Load("dig_" + name);
                if (animation != null) digImpacts.Add(animation);
            }
            var audioObject = new GameObject("Hay pull local audio");
            audioObject.transform.SetParent(transform, false);
            sound = audioObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.spatialBlend = 0f;
            collect = Resources.Load<AudioClip>("LandingComboPop");
            rip = MakeSound("Hay fiber snap", .14f, true);
            beat = MakeSound("Hay rhythm", .12f, false);
            ghost = new Texture2D(32, 16, TextureFormat.RGBA32, false);
            var colors = new Color[32 * 16];
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 32; x++)
            {
                float t = x / 31f;
                float width = Mathf.Sin(t * Mathf.PI) * .44f;
                float a = Mathf.Clamp01((width - Mathf.Abs(y / 15f - .5f)) * 14f);
                colors[y * 32 + x] = new Color(1f, .88f, .60f, a);
            }
            ghost.SetPixels(colors);
            ghost.Apply();
            MakeFountain();
            foreach (var root in camera.gameObject.scene.GetRootGameObjects())
            {
                Transform boundary = root.transform.Find("Natural Boundary");
                if (!boundary) continue;
                foreach (Transform tree in boundary)
                    if (tree.name.IndexOf("Pine", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        tree.name.IndexOf("Fir", StringComparison.OrdinalIgnoreCase) >= 0)
                        boundaryTrees.Add(tree);
            }
        }

        private static AudioClip MakeSound(string name, float duration, bool noisy)
        {
            const int rate = 24000;
            var data = new float[Mathf.CeilToInt(rate * duration)];
            var random = new System.Random(58);
            float previous = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / rate;
                float n = (float)random.NextDouble() * 2f - 1f;
                float tone = Mathf.Sin(t * 6.283185f * (112f - t * 450f));
                data[i] = (noisy ? (n - previous) * .26f + .24f * tone : tone * .5f)
                    * Mathf.Min(i / 22f, 1f) * Mathf.Exp(-t * 34f);
                previous = n;
            }
            AudioClip clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void MakeFountain()
        {
            var emitter = new GameObject("Hay pull straw fountain");
            emitter.transform.SetParent(transform, false);
            emitter.layer = gameObject.layer;
            fountain = emitter.AddComponent<ParticleSystem>();
            fountain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = fountain.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 5500;
            main.gravityModifier = 1.15f;
            main.startRotation3D = true;
            var emission = fountain.emission;
            emission.enabled = false;
            var rotation = fountain.rotationOverLifetime;
            rotation.enabled = true;
            rotation.separateAxes = true;
            rotation.x = new ParticleSystem.MinMaxCurve(-10f, 10f);
            rotation.z = new ParticleSystem.MinMaxCurve(-9f, 9f);
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                fountainMaterial = new Material(shader) { mainTexture = ghost };
                fountain.GetComponent<ParticleSystemRenderer>().sharedMaterial = fountainMaterial;
            }
            fountain.Play();
        }

        
        private void Pull(Vector3 point, HandSide hand, bool handGrab, bool useCollectSound)
        {
            float now = Time.unscaledTime;
            if (now - lastStroke < .085f) return;
            active = this;
            StrokeCount++;
            float previousRhythm = rhythm;
            rhythm = Mathf.Min(1f, rhythm + .26f);
            if (previousRhythm < .44f && rhythm >= .44f && now - speedAt > .48f) speedAt = now;
            latestPoint = point;
            lastStroke = now;
            lastPoseAt = now;
            if (handGrab) handZoomAt = now;
            int side=NextSide(view);
            LastStrokeSide=side;
            var stroke = new Stroke { Point = point, Time = now, Side = side, HandGrab = handGrab, UseCollectSound = useCollectSound };
            if (side < 0) left = stroke; else right = stroke;
        }

        private void ReleaseHay(ref Stroke stroke, float now)
        {
            if (stroke.Side == 0 || stroke.Released || now - stroke.Time < (stroke.HandGrab ? .018f : .049f)) return;
            stroke.Released = true;
            if (!stroke.UseCollectSound) sound.PlayOneShot(rip, GameplaySfxPlayback.ResolveSfxVolume(stroke.HandGrab ? .55f : .44f));
            Spray(stroke.Point, stroke.Side);
        }

        private void Spray(Vector3 point, int side, bool rapid = false)
        {
            Vector3 lateral = view.transform.right * side;
            Vector3 away = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
            int count = rapid ? 840 : 420;
            int tuftCount = rapid ? 110 : 55;
            for (int i = 0; i < count; i++)
            {
                bool tuft = i < tuftCount;
                float gold = UnityEngine.Random.value;
                var particle = new ParticleSystem.EmitParams
                {
                    position = point - away * .09f,
                    velocity = lateral * UnityEngine.Random.Range(1.1f, 5.5f) +
                        Vector3.up * (tuft ? UnityEngine.Random.Range(5.4f, 7.1f) : UnityEngine.Random.Range(3.2f, 6.4f))
                        - away * UnityEngine.Random.Range(1.3f, 4.3f),
                    startSize = tuft ? UnityEngine.Random.Range(.26f, .48f) : UnityEngine.Random.Range(.065f, .17f),
                    startLifetime = UnityEngine.Random.Range(.52f, tuft ? .98f : .79f),
                    rotation3D = UnityEngine.Random.insideUnitSphere * 180f,
                    startColor = Color.Lerp(new Color(.70f, .37f, .09f), new Color(1f, .84f, .33f), gold)
                };
                if (rapid)
                {
                    var v=particle.velocity;
                    particle.velocity=new Vector3(v.x*1.35f,v.y*1.38f,v.z*1.35f);
                    particle.startSize*=1.25f;
                    particle.startLifetime*=1.12f;
                }
                HayVisualBudget.Emit(fountain, particle, 1, true);
                if (i < (rapid ? 72 : 36))
                {
                    var hop = particle;
                    Vector2 patch = UnityEngine.Random.insideUnitCircle * .65f;
                    hop.position = point + new Vector3(patch.x, 0, patch.y);
                    hop.velocity = Vector3.up * 1.25f;
                    hop.startLifetime = .22f;
                    HayVisualBudget.Emit(fountain, hop, 1, true);
                }
                if (tuft)
                {
                    particle.rotation3D += new Vector3(0, 0, 53);
                    HayVisualBudget.Emit(fountain, particle, 1, true);
                }
            }
        }

        private System.Collections.IEnumerator SprayCombo(Vector3 point, int side, int tier)
        {
            Vector3 lateral = view.transform.right * side;
            Vector3 away = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
            float size = tier switch { 100 => 1.80f, 50 => 1.52f, _ => 1.22f };
            float spread = tier switch { 100 => 1.48f, 50 => 1.31f, _ => 1.14f };
            int frames = tier switch { 100 => 4, 50 => 3, _ => 2 };
            int tailCount = tier switch { 100 => 90, 50 => 66, _ => 42 };
            for (int frame = 0; frame < frames; frame++)
            {
                if (frame > 0) yield return null;
                if (!fountain || !view) yield break;
                int count = HayVisualBudget.Reserve(fountain, frame == 0 ? HayVisualBudget.StartsPerFrame : tailCount, true);
                for (int i = 0; i < count; i++)
                {
                    bool tuft = i % 3 == 0;
                    Vector2 offset = UnityEngine.Random.insideUnitCircle * (.15f * frame * spread);
                    Vector3 velocity = lateral * UnityEngine.Random.Range(1.5f, 7.4f)
                        + Vector3.up * UnityEngine.Random.Range(tuft ? 7.4f : 4.4f, tuft ? 9.8f : 8.8f)
                        - away * UnityEngine.Random.Range(1.75f, 5.8f);
                    fountain.Emit(new ParticleSystem.EmitParams
                    {
                        position = point - away * .09f + new Vector3(offset.x, 0f, offset.y),
                        velocity = velocity * spread,
                        startSize = (tuft ? UnityEngine.Random.Range(.32f, .60f) : UnityEngine.Random.Range(.08f, .21f)) * size,
                        startLifetime = UnityEngine.Random.Range(.58f, tuft ? 1.10f : .88f),
                        rotation3D = UnityEngine.Random.insideUnitSphere * 180f,
                        startColor = Color.Lerp(new Color(.70f, .37f, .09f), new Color(1f, .84f, .33f), UnityEngine.Random.value)
                    }, 1);
                }
            }
        }


        internal static void ArmPose(Camera camera, bool isLeft, out Vector3 offset, out float size, out float roll)
        {
            offset = Vector3.zero;
            size = 1f;
            roll = 0f;
            if (!active || active.view != camera) return;
            Stroke stroke = isLeft ? active.left : active.right;
            float age = Time.unscaledTime - stroke.Time;
            if (stroke.Side == 0 || age >= .185f) return;
            float reach = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-.008f, .036f, age));
            float drag = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.036f, .127f, age));
            float envelope = reach * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.13f, .185f, age)));
            offset = new Vector3(stroke.Side * (.04f + .30f * drag), 0f, .23f - .13f * drag);
            offset *= envelope;
            size = 1f + .80f * envelope;
            roll = Mathf.Sin(drag * Mathf.PI * .5f) * envelope * 46f;
        }

        internal static float TreeBounce(Vector3 position)
        {
            if (!active || Time.unscaledTime - active.lastStroke >= .24f) return 0;
            float distance = Vector3.Distance(position, active.latestPoint);
            float reach = 1f - Mathf.InverseLerp(6f, 65f, distance);
            float phase = Mathf.Clamp01((Time.unscaledTime - active.lastStroke - distance * .0013f) / .15f);
            return Mathf.Sin(phase * Mathf.PI) * reach * (.13f + active.rhythm * .25f);
        }

        internal static float BroadcastPush(Camera camera, out Vector3 point)
        {
            point = active && active.view == camera ? active.latestPoint : Vector3.zero;
            return active && active.view == camera ? Mathf.Clamp01(active.zoom / 8.5f) : 0f;
        }

        internal static float BroadcastShake(Camera camera)
        {
            if (!active || active.view != camera) return 0f;
            return Mathf.Sin(Time.unscaledTime * 38f) * active.shakeStrength;
        }

        internal static void CaptureBroadcastProjection(Camera camera)
        {
            if (!active || active.view != camera) return;
            active.broadcastProjection = camera.projectionMatrix * camera.worldToCameraMatrix;
            active.broadcastFrame = Time.frameCount;
            active.PoseBoundaryTrees();
        }

        private void PoseBoundaryTrees()
        {
            RestoreBoundaryTrees();
            foreach (Transform tree in boundaryTrees)
            {
                if (!tree) continue;
                float bounce = TreeBounce(tree.position);
                if (bounce <= .001f) continue;
                posedTrees.Add((tree, tree.localPosition));
                tree.position += Vector3.up * bounce;
            }
        }

        private void RestoreBoundaryTrees()
        {
            foreach (var pose in posedTrees)
                if (pose.Tree) pose.Tree.localPosition = pose.LocalPosition;
            posedTrees.Clear();
        }

        internal static void EndBroadcastProjection(Camera camera)
        {
            if (active && active.view == camera) active.RestoreBoundaryTrees();
        }

        private void LateUpdate()
        {
            if (!view || !view.enabled || Time.timeScale <= 0f) { RestoreView(); return; }
            float now = Time.unscaledTime;
            ReleaseHay(ref left, now);
            ReleaseHay(ref right, now);
            float dt = Time.unscaledDeltaTime;
            float shakeTarget = now - lastStroke >= .049f && now - lastStroke < .14f ? .27f : 0f;
            shakeStrength = Mathf.Lerp(shakeStrength, shakeTarget, 1f - Mathf.Exp(-17f * dt));
            rhythm = Mathf.MoveTowards(rhythm, 0f, dt * (now - lastStroke > .32f ? 2.0f : .62f));
            zoom = Mathf.Lerp(zoom, rhythm * 8.5f, 1f - Mathf.Exp(-6f * dt));
            if (!fovApplied || !Mathf.Approximately(view.fieldOfView, appliedFov)) nativeFov = view.fieldOfView;
            float age = now - handZoomAt;
            float handZoom = age < .12f ? Mathf.SmoothStep(0f, 8f, age / .12f)
                : Mathf.SmoothStep(8f, 0f, (age - .12f) / .32f);
            appliedFov = Mathf.Max(Mathf.Min(30f, nativeFov), nativeFov - Mathf.Max(zoom, handZoom));
            view.fieldOfView = appliedFov;
            fovApplied = true;
            if (rhythm > .04f && now >= beatAt)
            {
                beatAt = now + Mathf.Lerp(.48f, .22f, rhythm);
                sound.PlayOneShot(beat, GameplaySfxPlayback.ResolveSfxVolume(.14f * Mathf.Lerp(.35f, 1f, rhythm)));
            }
            skyOffset += dt * Mathf.Lerp(.003f, .15f, rhythm);
            Shader.SetGlobalFloat("_HayPullCloudOffset", skyOffset);
            AdvanceSky(now, dt);
        }

        private void AdvanceSky(float now, float dt)
        {
            Material currentSky = RenderSettings.skybox;
            if (skyMaterial != currentSky || (skyMaterial && animatedSky && skyMaterial.mainTexture != animatedSky))
                RestoreSky();
            if (!skyMaterial && rhythm > .01f && currentSky && currentSky.HasProperty("_MainTex") &&
                currentSky.mainTexture is Texture2D texture && texture.isReadable && texture.width <= 512 &&
                texture.width >= 128 && texture.height * 2 == texture.width)
            {
                skyMaterial = currentSky;
                sourceSky = texture;
                skyPixels = texture.GetPixels32();
                shiftedSky = new Color32[skyPixels.Length];
                animatedSky = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false)
                    { wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp };
                skyMaterial.mainTexture = animatedSky;
            }
            if (!animatedSky) return;
            if (now < nextSkyFrame) return;
            nextSkyFrame = now + .045f;
            int width = animatedSky.width;
            int shift = Mathf.FloorToInt(skyOffset * width / (2f * Mathf.PI)) % width;
            for (int row = 0; row < animatedSky.height; row++)
            {
                int start = row * width;
                Array.Copy(skyPixels, start + shift, shiftedSky, start, width - shift);
                Array.Copy(skyPixels, start, shiftedSky, start + width - shift, shift);
            }
            animatedSky.SetPixels32(shiftedSky);
            animatedSky.Apply(false);
        }

        private void OnGUI()
        {
        using var sahurUi = SahurImpactFeedback.OffsetGui();
            if (Event.current.type != EventType.Repaint || !view || !view.enabled || Time.timeScale <= 0f) return;
            float now = Time.unscaledTime;
            Matrix4x4 matrix = GUI.matrix;
            Color color = GUI.color;
            try
            {
                float speedPhase = (now - speedAt) / .35f;
                if (speed != null && speedPhase >= 0f && speedPhase < 1f)
                    speed.Draw(new Vector2(Screen.width * .5f, Screen.height * .5f), Screen.width,
                        speedPhase, .60f * (1f - speedPhase), false);
                DrawStroke(left, now);
                DrawStroke(right, now);
                var center = new Vector2(Screen.width * .5f, Screen.height * .5f);
                float width = Mathf.Min(Screen.width, Screen.height) * .46f;
                foreach (var hit in digHits)
                {
                    float phase = (now - hit.Start) / DigImpactDuration;
                    if (phase < 0f || phase >= 1f) continue;
                    float growth = Mathf.Lerp(.70f, 1f, Mathf.Clamp01(phase * 2f));
                    float opacity = 1f - Mathf.SmoothStep(0f, 1f, (phase - .68f) / .32f);
                    float size = width * hit.Size * growth;
                    float frame = Mathf.Lerp(.06f, .76f, phase);
                    float offset = Mathf.Max(1f, Mathf.Min(Screen.width, Screen.height) * .0025f);
                    var outline = new Color(.50f, .50f, .50f, opacity * .85f);
                    hit.Animation.Draw(center + Vector2.right * offset, size, frame, outline.a, false, outline);
                    hit.Animation.Draw(center + Vector2.left * offset, size, frame, outline.a, false, outline);
                    hit.Animation.Draw(center + Vector2.up * offset, size, frame, outline.a, false, outline);
                    hit.Animation.Draw(center + Vector2.down * offset, size, frame, outline.a, false, outline);
                    hit.Animation.Draw(center, size, frame, opacity, false);
                }
            }
            finally { GUI.matrix = matrix; GUI.color = color; }
        }

        private void DrawStroke(Stroke stroke, float now)
        {
            float age = now - stroke.Time - .036f;
            if (stroke.Side == 0 || age < 0f || age >= .17f) return;
            Vector2 center;
            bool broadcast = Time.frameCount - broadcastFrame <= 1 && broadcastFrame >= 0;
            if (broadcast)
            {
                Vector3 p = stroke.Point;
                Vector4 projected = broadcastProjection * new Vector4(p.x, p.y, p.z, 1f);
                if (projected.w <= view.nearClipPlane) return;
                center = new Vector2((.5f + projected.x / (2f * projected.w)) * Screen.width,
                    (.5f - projected.y / (2f * projected.w)) * Screen.height);
            }
            else
            {
                Vector3 screen = view.WorldToScreenPoint(stroke.Point);
                if (screen.z <= view.nearClipPlane) return;
                center = new Vector2(screen.x, Screen.height - screen.y);
            }
            float size = Mathf.Min(Screen.height, Screen.width);
            float visibility = 1f - Mathf.SmoothStep(0f, 1f, age / .17f);
            var swipe = center + new Vector2(stroke.Side * size * (.05f + age * .52f), 0f);
            if (age > .015f && age < .052f && impact != null)
                impact.Draw(swipe, size * .08f, .06f, visibility * .32f, false);
            if (wind != null)
                wind.Draw(swipe, size * .23f, Mathf.Lerp(.17f, .94f, age / .17f), visibility * .68f, stroke.Side < 0);
            if (age > .035f)
            {
                GUI.color = new Color(1f, .94f, .75f, visibility * .58f);
                for (int i = 0; i < 2; i++)
                {
                    float dx = stroke.Side * size * (.045f + i * .024f);
                    var offset = new Vector2(dx + stroke.Side * size * age * .42f, size * (.018f + i * .02f));
                    Matrix4x4 original = GUI.matrix;
                    GUIUtility.RotateAroundPivot(stroke.Side * 12f, center + offset);
                    GUI.DrawTexture(new Rect(center.x + dx - size * .09f, center.y + offset.y,
                        size * (.10f - i * .024f), size * .027f), ghost);
                    GUI.matrix = original;
                }
            }
        }


        private void RestoreView()
        {
            if (view && fovApplied && Mathf.Approximately(view.fieldOfView, appliedFov)) view.fieldOfView = nativeFov;
            fovApplied = false;
            rhythm = zoom = 0f;
            handZoomAt = float.NegativeInfinity;
        }

        private void RestoreSky()
        {
            if (skyMaterial && animatedSky && skyMaterial.mainTexture == animatedSky) skyMaterial.mainTexture = sourceSky;
            if (animatedSky) Destroy(animatedSky);
            skyMaterial = null;
            animatedSky = null;
        }

        private void OnDisable()
        {
            RestoreBoundaryTrees();
            RestoreView();
            RestoreSky();
            if (active == this)
            {
                Shader.SetGlobalFloat("_HayPullCloudOffset", 0f);
                active = null;
            }
        }

        private void OnDestroy()
        {
            Destroy(impact?.Atlas);
            Destroy(wind?.Atlas);
            Destroy(speed?.Atlas);
            foreach (var animation in digImpacts) Destroy(animation.Atlas);
            Destroy(ghost);
            Destroy(fountainMaterial);
            Destroy(rip);
            Destroy(beat);
            if (sound) Destroy(sound.gameObject);
        }
    }
}
