using System.Collections;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

internal sealed class RecoveryBeeCombo : MonoBehaviour
{
    internal const int HiveComboCount = 50;
    const int HiveBurstCount = 168;
    const int StingScreenBeeCount = 96;
    internal static bool Playing { get; private set; }
    PhysicsPlayerController player;
    HaystackDirector pile;
    RecoveryViewerGifts.Sender sender;
    Rigidbody body;
    Camera shot;
    Vector3 origin, side, forward;
    int generation;
    bool locked;
    bool trackClearPending;
    ParticleSystemRenderer beeArt;
    Material propMaterial;
    NativeMolePlayer growingMole;
    Mesh detachedHeadMesh;
    bool Valid => player && body && pile && pile.GiftPileGeneration == generation &&
        !pile.IsVictory && !pile.IsPileResetting && !CampaignVanHub.ResettingGiftWorld;

    internal void Begin(HaystackDirector director, PhysicsPlayerController target, RecoveryViewerGifts.Sender owner, int count)
    {
        pile = director;
        player = target;
        sender = owner;
        generation = pile.GiftPileGeneration;
        body = target.Body;
        StartCoroutine(Play(count));
    }

    IEnumerator Play(int count)
    {
        if (!Valid || !player.ViewCamera || body.isKinematic)
        {
            Destroy(gameObject);
            yield break;
        }
        var authoredSwarm = Resources.Load<GameObject>("buriedfinds/BeeSwarm");
        if (authoredSwarm) beeArt = authoredSwarm.GetComponentInChildren<ParticleSystemRenderer>(true);
        Playing = locked = true;
        origin = body.position;
        forward = Vector3.ProjectOnPlane(player.ViewCamera.transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < .1f) forward = Vector3.forward;
        side = Vector3.Cross(Vector3.up, forward);
        body.linearVelocity = Vector3.zero;
        body.isKinematic = true;
        if (count == HiveComboCount)
        {
            player.SetYeetShotBodyVisible(true);
            shot = new GameObject("Bee combo camera").AddComponent<Camera>();
            shot.transform.SetParent(transform);
            shot.CopyFrom(player.ViewCamera);
            shot.depth += 14;
            shot.cullingMask &= ~LayerMask.GetMask("OwnerViewmodel", "OwnerFirstPerson", "OwnerFirstPersonFeet");
            shot.fieldOfView = 63f;
            yield return Hive();
        }
        else yield return StingChain();
        Debug.Log($"[BeeCombo] x{count} cleared={sender.Removed} completed={Valid}");
        Destroy(gameObject);
    }

    IEnumerator StingChain()
    {
        var screenSwarm = CreateBeeParticles("Sting screen swarm", StingScreenBeeCount, out float screenMeshSize);
        var screenParticles = new ParticleSystem.Particle[StingScreenBeeCount];
        float swarmStart = Time.time;
        if (screenSwarm) screenSwarm.Play();
        var bees = new GameObject("Stinging bees").transform;
        bees.SetParent(transform);
        for (int i = 0; i < 14; i++)
        {
            var bee = MakeBee(bees, .22f);
            float angle = i * 2.4f;
            bee.localPosition = new Vector3(Mathf.Cos(angle), (i % 5) * .27f, Mathf.Sin(angle)) * (1.15f + .15f * (i % 3));
            bee.localRotation = Quaternion.Euler(0, i * 137f, 0);
        }
        var hitFlash = player.GetComponent<HitFlash>() ?? player.gameObject.AddComponent<HitFlash>();
        var mole = player.GetComponentInChildren<NativeMolePlayer>(true);
        for (int i = 0; i < 10 && Valid; i++)
        {
            Vector3 from = body.position;
            Vector3 to = origin + side * ((i % 2 == 0 ? -1f : 1f) * Mathf.Lerp(1.4f, 2.7f, i / 9f)) + Vector3.up * (i + 1) * 1.4f;
            hitFlash.PlayBeeSting();
            if (mole) mole.FlashBeeSting();
            float duration = Mathf.Lerp(.32f, .15f, i / 9f);
            float began = Time.time;
            while (Valid && Time.time < began + duration)
            {
                float t = Mathf.Clamp01((Time.time - began) / duration);
                Move(Vector3.Lerp(from, to, Mathf.Sin(t * Mathf.PI * .5f)));
                bees.position = body.position;
                OrbitBees(bees, 1.35f, .55f);
                DrawStingScreenSwarm(screenSwarm, screenParticles, screenMeshSize, Time.time - swarmStart, Mathf.Lerp(.65f, 1f, i / 9f));
                yield return null;
            }
            if (Valid) Move(to);
        }
        if (!Valid) yield break;
        Destroy(bees.gameObject);
        Vector3 peak = body.position;
        growingMole = mole;
        if (!growingMole) yield break;
        var head = growingMole.CreateDetachedBeeHead(transform, out detachedHeadMesh);
        if (!head) yield break;
        Quaternion headRotation = head.rotation;
        Vector3 standingOffset = head.position - peak;
        Vector3 ground = PotatoWarning.Ground(origin);
        Vector3 restingHead = new Vector3(origin.x, ground.y + Mathf.Max(.12f, -detachedHeadMesh.bounds.min.y), origin.z);
        Vector3 fallingHead = head.position;
        NeedleInAHaystack.BeeHeadBurst.Play(head.position, 2.6f);
        RecoveryGiftSound.Play("bomb-impact", peak, null, .72f);
        growingMole.BeeBodyGrowth = .025f;
        growingMole.BeeHeadSize = 0f;
        float fall = Time.time;
        while (Valid && Time.time < fall + 1.55f)
        {
            float t = (Time.time - fall) / 1.55f;
            float fallProgress = Mathf.Clamp01(t / .67f);
            float verticalProgress = fallProgress * fallProgress;
            float bounce = t < .67f ? 0f : Mathf.Abs(Mathf.Sin((t - .67f) * 19f)) * (1f - t) * 2.7f;
            Vector3 headPosition = Vector3.Lerp(fallingHead, restingHead, fallProgress);
            headPosition.y = Mathf.Lerp(fallingHead.y, restingHead.y, verticalProgress) + bounce;
            head.position = headPosition;

            // Travel with the head while the player keeps their regular camera and look input.
            Vector3 playerPosition = Vector3.Lerp(peak, origin, fallProgress);
            playerPosition.y = Mathf.Lerp(peak.y, origin.y, verticalProgress) + bounce;
            Move(playerPosition);
            DrawStingScreenSwarm(screenSwarm, screenParticles, screenMeshSize, Time.time - swarmStart, 1f - Mathf.SmoothStep(0f, 1f, t));
            head.rotation = headRotation * Quaternion.Euler(0, 0, Mathf.Sin(t * 14f) * (1f - t) * 48f);
            yield return null;
        }
        if (!Valid) yield break;
        Move(origin);
        if (screenSwarm) screenSwarm.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        head.SetPositionAndRotation(restingHead, headRotation);
        yield return new WaitForSeconds(.24f);
        if (!Valid) yield break;
        float growthStart = Time.time;
        while (Valid && Time.time < growthStart + .92f)
        {
            float t = Mathf.Clamp01((Time.time - growthStart) / .92f);
            float growth = t < .81f ? Mathf.SmoothStep(.025f, 1.08f, t / .81f) :
                Mathf.SmoothStep(1.08f, 1f, (t - .81f) / .19f);
            if (growingMole) growingMole.BeeBodyGrowth = growth;
            head.position = Vector3.LerpUnclamped(restingHead, origin + standingOffset, growth);
            head.rotation = headRotation;
            yield return null;
        }
        RestoreMole();
        Destroy(head.gameObject);
        yield return new WaitForSeconds(.25f);
    }

    IEnumerator Hive()
    {
        var burst = CreateBeeParticles("Hive burst bees", HiveBurstCount, out float meshSize);
        var particles = new ParticleSystem.Particle[HiveBurstCount];
        var flight = new Vector3[HiveBurstCount];
        var headings = new Vector3[HiveBurstCount];
        var terrain = Terrain.activeTerrains;
        var hive = new GameObject("Giant hive").transform;
        hive.SetParent(transform);
        for (int band = 0; band < 7; band++)
        {
            float width = Mathf.Lerp(3f, 10f, Mathf.Sin((band + 1) * Mathf.PI / 8f));
            Shape(hive, PrimitiveType.Sphere, Vector3.up * band * .71f,
                new Vector3(width, 1.75f, width), new Color(.94f, .49f + (band % 2) * .08f, .08f));
        }
        Shape(hive, PrimitiveType.Sphere, side * 4.59f + Vector3.up * 2.15f,
            new Vector3(.45f, 1.47f, 1.83f), new Color(.18f,.09f,.03f));
        var escort = new GameObject("Hive escort").transform;
        escort.SetParent(transform);
        for (int i = 0; i < 32; i++)
        {
            float angle = i * 2.4f;
            MakeBee(escort, .52f).localPosition = new Vector3(Mathf.Cos(angle) * 5.7f, 4f + i % 5 * .46f, Mathf.Sin(angle) * 5.7f);
        }
        Vector3 ground = PotatoWarning.Ground(origin);
        Vector3 center = pile.DomeCenterWorld;
        Vector3 fromCenter = Vector3.ProjectOnPlane(ground - center, Vector3.up);
        Vector3 radial = fromCenter.sqrMagnitude > .01f ? fromCenter.normalized : forward;
        // Allow for the physical pile footprint and the full orbit of the escort bees.
        float safeRadius = pile.DomeRadius * 1.06f + 1f + 8f;
        Vector3 landing = PotatoWarning.Ground(center + radial * Mathf.Max(safeRadius, fromCenter.magnitude), terrain);
        Vector3 landingGround = landing;
        float began = Time.time;
        while (Valid && Time.time < began + 2.3f)
        {
            float t = (Time.time - began) / 2.3f;
            landing.y = HiveSurface(landingGround).y;
            hive.position = landing + Vector3.up * (1f + 18f * (1f - Mathf.Pow(Mathf.Clamp01((t - .33f) / .67f), 3f)));
            escort.position = hive.position;
            OrbitBees(escort, 6.3f, 3.9f);
            Frame(Vector3.Lerp(landing, hive.position, .48f) + Vector3.up * 1.5f, 17f);
            yield return null;
        }
        if (!Valid) yield break;
        landing.y = HiveSurface(landingGround).y;
        hive.position = landing + Vector3.up;
        Clear(ground, 8f);
        RecoveryGiftSound.Play("bomb-impact", ground, null, 1f);
        yield return new WaitForSeconds(.48f);
        if (!Valid) yield break;
        player.SetYeetShotBodyVisible(false);
        var legs = new Transform[2];
        for (int i = 0; i < legs.Length; i++)
        {
            legs[i] = new GameObject("Player leg").transform;
            legs[i].SetParent(hive, false);
            legs[i].localPosition = new Vector3((i * 2 - 1) * .52f, 0, 0);
            Shape(legs[i], PrimitiveType.Sphere, Vector3.down * .68f,
                new Vector3(.48f, 1.5f, .48f), new Color(.39f,.23f,.14f));
            Shape(legs[i], PrimitiveType.Sphere, new Vector3(0,-1.28f,.22f),
                new Vector3(.6f,.38f,.86f), new Color(.81f,.55f,.36f));
        }
        float effectRadius = Mathf.Max(8f, pile.DomeRadius + 1.5f);
        const float runDuration = 6f;
        float run = Time.time;
        int clearedPasses = 0;
        while (Valid && Time.time < run + runDuration)
        {
            float t = Time.time - run;
            float turn = 360f * Mathf.SmoothStep(0, 1, t / runDuration);
            Vector3 outward = Quaternion.Euler(0, turn, 0) * radial;
            const float weaveFrequency = 4.85f;
            const float weaveWidth = 2.8f;
            Vector3 tangent = Vector3.Cross(Vector3.up, outward);
            float lateral = Mathf.Sin(t * weaveFrequency) * weaveWidth;
            float lateralSpeed = Mathf.Cos(t * weaveFrequency) * weaveWidth * weaveFrequency;
            float progress = Mathf.Clamp01(t / runDuration);
            float forwardSpeed = (safeRadius + weaveWidth) * (2f * Mathf.PI / runDuration) * 6f * progress * (1f - progress);
            Vector3 lap = center + outward * (effectRadius + lateral);
            Vector3 runningDirection = tangent * Mathf.Max(4f, forwardSpeed) + outward * lateralSpeed;
            float entry = Mathf.SmoothStep(0, 1, t / .65f);
            float pathRadius = Mathf.Lerp(Mathf.Max(safeRadius, fromCenter.magnitude), safeRadius + weaveWidth + lateral, entry);
            Vector3 next = HiveSurface(PotatoWarning.Ground(center + outward * pathRadius, terrain));
            hive.position = next + Vector3.up * (1.54f + Mathf.Abs(Mathf.Sin(t * 15f)) * .24f);
            hive.rotation = Quaternion.LookRotation(runningDirection) *
                Quaternion.Euler(Mathf.Sin(t * 12f) * 9f, Mathf.Sin(t * 11f) * 11f, -Mathf.Cos(t * weaveFrequency) * 22f);
            escort.position = hive.position;
            OrbitBees(escort, 6.6f, 2.4f);
            for (int i = 0; i < legs.Length; i++)
                legs[i].localRotation = Quaternion.Euler(Mathf.Sin(t * 24f + i * Mathf.PI) * 59f, 0, 0);
            Move(next + Vector3.up * Mathf.Max(.4f, origin.y - ground.y));
            if (!trackClearPending && t >= .4f + clearedPasses * .66f)
            {
                StartCoroutine(ClearHiveTrack(PotatoWarning.Ground(Vector3.Lerp(ground, lap, entry), terrain), 3.5f));
                clearedPasses++;
            }
            Vector3 focus = next + Vector3.up * 2.6f;
            Vector3 cameraOffset = outward * 12f - Vector3.Cross(Vector3.up, outward) * 5f + Vector3.up * .5f;
            shot.transform.SetPositionAndRotation(focus + cameraOffset, Quaternion.LookRotation(-cameraOffset));
            yield return null;
        }
        if (!Valid) yield break;
        origin = body.position;
        Destroy(escort.gameObject);

        Vector3 opening = hive.position + radial * 3.8f + Vector3.up * 2.4f;
        side = radial;
        forward = Vector3.Cross(radial, Vector3.up);
        var shell = new Transform[hive.childCount - legs.Length];
        for (int i = 0; i < shell.Length; i++) shell[i] = hive.GetChild(i);
        foreach (var leg in legs) leg.gameObject.SetActive(false);
        HotPotatoShockwave.Play(hive.position, 10f);
        PotatoCloud.Play(hive.position, 6f);
        player.SetYeetShotBodyVisible(true);
        HotPotatoShockwave.Play(opening, 4f);
        RecoveryGiftSound.Play("bomb-impact", opening, null, .5f);
        Frame(origin + Vector3.up * 2.7f, 11f);
        if (burst)
        {
            Vector3 towards = (shot.transform.position - opening).normalized;
            Vector3 cameraRight = shot.transform.right;
            Vector3 cameraUp = shot.transform.up;
            for (int i = 0; i < particles.Length; i++)
            {
                float angle = i * 2.39996f;
                float spread = Mathf.Sqrt((i + .5f) / particles.Length);
                Vector3 fan = cameraRight * Mathf.Cos(angle) + cameraUp * Mathf.Sin(angle);
                Vector3 direction = (towards + fan * spread * .92f).normalized;
                flight[i] = direction * (6.5f + i % 12 * .58f);
                headings[i] = Quaternion.LookRotation(direction).eulerAngles;
            }
            burst.Play();
        }
        float release = Time.time;
        while (Valid && Time.time < release + 2.2f)
        {
            float t = Time.time - release;
            for (int i = 0; i < shell.Length; i++)
            {
                Vector3 scatter = Quaternion.Euler(0, i * 137.5f, 0) * forward;
                shell[i].position += (scatter * 8f + Vector3.up * (6f - t * 9f)) * Time.deltaTime;
                shell[i].Rotate(170f * Time.deltaTime, 130f * Time.deltaTime, 0);
                shell[i].localScale *= Mathf.Pow(.045f, Time.deltaTime);
            }
            if (burst)
            {
                int visible = 0;
                for (int i = 0; i < particles.Length; i++)
                {
                    float drift = t - (i % 23) * .026f;
                    if (drift < 0f) continue;
                    particles[visible++] = new ParticleSystem.Particle
                    {
                        position = opening + flight[i] * drift,
                        rotation3D = headings[i] + Vector3.forward * (Mathf.Sin(t * 40f + i) * 15f),
                        startSize = (.28f + .08f * (i % 4)) / meshSize,
                        startColor = Color.white,
                        startLifetime = 3f,
                        remainingLifetime = 3f - drift,
                        randomSeed = (uint)(i + 1)
                    };
                }
                burst.SetParticles(particles, visible);
            }
            yield return null;
        }
        Destroy(hive.gameObject);
    }

    void DrawStingScreenSwarm(ParticleSystem swarm, ParticleSystem.Particle[] particles, float meshSize,
        float elapsed, float density)
    {
        Camera camera = player.ViewCamera;
        if (!swarm || !camera) return;

        Transform view = camera.transform;
        Vector3 eye = view.position;
        Vector3 forwardView = view.forward;
        Vector3 rightView = view.right;
        Vector3 upView = view.up;
        Vector3 rotation = view.rotation.eulerAngles;
        float slope = Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad);
        float width = slope * camera.aspect;
        int visible = Mathf.RoundToInt(particles.Length * density);
        for (int i = 0; i < visible; i++)
        {
            float phase = Mathf.Repeat(i * .618034f + elapsed * (.33f + i % 5 * .073f), 1f);
            float direction = i % 2 == 0 ? 1f : -1f;
            float x = Mathf.Lerp(-1.32f, 1.32f, phase) * direction;
            float y = Mathf.Lerp(-1.12f, 1.12f, Mathf.Repeat(i * .414214f, 1f)) +
                Mathf.Sin(phase * 6.283185f + i) * .18f;
            float depth = 1.4f + i % 13 * .31f + .45f * Mathf.Sin(phase * Mathf.PI);
            particles[i] = new ParticleSystem.Particle
            {
                position = eye + depth * (forwardView + rightView * (x * width) + upView * (y * slope)),
                rotation3D = rotation + new Vector3(0f, direction * 90f, Mathf.Sin(elapsed * 37f + i) * 20f),
                startSize = depth * (.09f + i % 4 * .014f) / meshSize,
                startColor = Color.white,
                startLifetime = 1f,
                remainingLifetime = 1f,
                randomSeed = (uint)(i + 1)
            };
        }
        swarm.SetParticles(particles, visible);
    }

    ParticleSystem CreateBeeParticles(string name, int capacity, out float meshSize)
    {
        meshSize = 1f;
        if (!beeArt || !beeArt.mesh) return null;

        var obj = new GameObject(name);
        obj.SetActive(false);
        obj.transform.SetParent(transform, false);
        var particles = obj.AddComponent<ParticleSystem>();
        var main = particles.main;
        main.playOnAwake = false;
        main.maxParticles = capacity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        var emission = particles.emission;
        emission.enabled = false;
        var shape = particles.shape;
        shape.enabled = false;

        var renderer = obj.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = beeArt.mesh;
        renderer.sharedMaterials = beeArt.sharedMaterials;
        renderer.enableGPUInstancing = beeArt.enableGPUInstancing;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Vector3 size = renderer.mesh.bounds.size;
        meshSize = Mathf.Max(.001f, size.x, size.y, size.z);
        obj.SetActive(true);
        return particles;
    }

    IEnumerator ClearHiveTrack(Vector3 point, float radius)
    {
        trackClearPending = true;
        HotPotatoShockwave.Play(point, radius);
        yield return null;
        if (Valid)
        {
            int cleared = pile.RemoveGiftBombMainPassServer(point, radius, player.OwnerClientId);
            sender.Removed += cleared;
            if (cleared > 0 && pile.UsesPhysicsPile)
            {
                yield return null;
                if (Valid) sender.Removed += pile.RemoveGiftBombBonusPassServer(point, radius, cleared);
            }
        }
        trackClearPending = false;
    }

    void Clear(Vector3 point, float radius)
    {
        sender.Removed += pile.RemoveGiftBombHayServer(point, radius, player.OwnerClientId);
        HotPotatoShockwave.Play(point, radius);
    }

    Transform MakeBee(Transform parent, float scale)
    {
        var bee = new GameObject("Original swarm bee").transform;
        bee.SetParent(parent, false);
        if (!beeArt || !beeArt.mesh) return bee;
        var mesh = beeArt.mesh;
        bee.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = bee.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = beeArt.sharedMaterials;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Vector3 size = mesh.bounds.size;
        bee.localScale = Vector3.one * (scale / Mathf.Max(.001f, size.x, size.y, size.z));
        return bee;
    }

    Vector3 HiveSurface(Vector3 ground)
    {
        var heap = pile.PhysicsHay;
        if (heap == null) return ground;
        Vector3 center = ground;
        ground.y = Mathf.Max(ground.y, heap.SurfaceHeight(center));
        for (int ring = 1; ring <= 2; ring++)
            for (int i = 0; i < 16; i++)
            {
                float angle = i * Mathf.PI / 8f;
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (4f * ring);
                ground.y = Mathf.Max(ground.y, heap.SurfaceHeight(center + offset));
            }
        return ground;
    }

    static void OrbitBees(Transform hive, float radius, float height)
    {
        for (int i = 0; i < hive.childCount; i++)
        {
            float angle = i * 2.39996f + Time.time * (3f + i % 4 * .4f);
            float distance = radius * (.76f + .08f * (i % 5));
            Transform bee = hive.GetChild(i);
            bee.localPosition = new Vector3(Mathf.Cos(angle) * distance,
                height + Mathf.Sin(angle * 2f + i) * radius * .24f, Mathf.Sin(angle) * distance);
            bee.localRotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(angle), .12f, Mathf.Cos(angle)));
        }
    }

    Transform Shape(Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Color color)
    {
        var item = GameObject.CreatePrimitive(type);
        item.transform.SetParent(parent, false);
        item.transform.localPosition = position;
        item.transform.localScale = scale;
        item.GetComponent<Collider>().enabled = false;
        var properties = new MaterialPropertyBlock();
        properties.SetColor("_BaseColor", color);
        properties.SetColor("_Color", color);
        var renderer = item.GetComponent<Renderer>();
        if (!propMaterial)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader) propMaterial = new Material(shader);
        }
        if (propMaterial) renderer.sharedMaterial = propMaterial;
        renderer.SetPropertyBlock(properties);
        return item.transform;
    }

    void Frame(Vector3 focus, float distance, float elevation = .35f)
    {
        Vector3 offset = side * distance - forward * distance * .22f + Vector3.up * distance * elevation;
        shot.transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset));
    }

    void Move(Vector3 point)
    {
        body.position = point;
        player.transform.position = point;
    }

    void RestoreMole()
    {
        if (!growingMole) return;
        growingMole.BeeHeadSize = 1f;
        growingMole.BeeBodyGrowth = 1f;
        growingMole = null;
    }

    void OnDestroy()
    {
        RestoreMole();
        if (detachedHeadMesh) Destroy(detachedHeadMesh);
        if (propMaterial) Destroy(propMaterial);
        if (!locked) return;
        Playing = false;
        if (!body) return;
        if (player)
        {
            Move(origin);
            if (shot) player.SetYeetShotBodyVisible(false);
        }
        body.isKinematic = false;
        body.linearVelocity = Vector3.zero;
    }
}
