using System;
using System.Collections.Generic;
using System.IO;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;

[DefaultExecutionOrder(100)]
public sealed class RecoveryYeetCannon : MonoBehaviour
{
    static Mesh[] meshes;
    static Material[] materials;
    PhysicsPlayerController player;
    PlayerVitals vitals;
    CrewRagdoll ragdoll;
    GameObject cannon;
    Camera shotCamera;
    float landingBlendUntil;
    Vector3 landingCameraPosition;
    Quaternion landingCameraRotation;
    const float LandingBlendSeconds = .42f;
    Transform barrel;
    float firedAt;
    bool pendingUiKick;
    float orbitYaw, orbitPitch;
    readonly RaycastHit[] orbitHits = new RaycastHit[16];
    FlightRibbonAnchor ribbon;
    const float LaunchSpeed = 35f;
    Light characterFill;
    bool lightingFlight;
    internal static Camera NatureVisibilityCamera { get; private set; }
    float shotStartedAt, shotUntil; Vector3 launchPivot,launchSide;
    Vector3 outgoing, loadOrigin, loadedPosition;
    Rigidbody loadingBody;
    bool loadingBodyCollisions;
    readonly List<Renderer> hiddenGloves = new List<Renderer>();
    readonly List<Renderer> enclosedBody = new List<Renderer>();
    float loadingUntil, hideAt, launchAt, baseHeight, peak;
    readonly Queue<RecoveryViewerGifts.Sender> senders=new Queue<RecoveryViewerGifts.Sender>();
    RecoveryViewerGifts.Sender flightSender;
    bool loading, flying, hasResult;

    internal static bool IsFlying(PhysicsPlayerController controller) =>
        controller.TryGetComponent(out RecoveryYeetCannon flight) && flight.flying;

    public static string Queue() => QueueBatch(RecoveryGiftPanel.OriginalSender, 1);

    internal static string QueueBatch(RecoveryViewerGifts.Sender sender, int count)
    {
        var manager = NetworkManager.Singleton;
        var target = manager ? manager.LocalClient?.PlayerObject : null;
        if (!target || !manager.IsServer || !HaystackDirector.ActiveLocalDirector ||
            !target.TryGetComponent(out PhysicsPlayerController controller) ||
            !target.TryGetComponent(out PlayerVitals health))
            throw new InvalidOperationException("YEET requires an active local host player.");

        LoadModel();
        var flight = Tracker(controller, health);
        for (int i = 0; i < count; i++)
            flight.senders.Enqueue(sender);
        if (sender != null) sender.Waiting = true;
        return "YEET queued";
    }

    internal static RecoveryYeetCannon Tracker(PhysicsPlayerController controller, PlayerVitals health)
    {
        var target = controller.gameObject;
        var flight = target.GetComponent<RecoveryYeetCannon>();
        if (!flight)
        {
            flight = target.gameObject.AddComponent<RecoveryYeetCannon>();
            flight.player = controller;
            flight.vitals = health;
            flight.ragdoll = target.GetComponent<CrewRagdoll>();
        }
        return flight;
    }

    internal static int Deposit(HaystackDirector pile, RecoveryViewerGifts.Sender sender, Func<int> apply)
    {
        var heap = pile.PhysicsHay;
        if (heap == null) return apply();
        var previous = heap.Contributor;
        heap.Contributor = sender;
        try { return apply(); }
        finally
        {
            heap.Contributor = previous;
            var target = NetworkManager.Singleton?.LocalClient?.PlayerObject;
            if (heap.GiftPeak > 0 && target && !target.GetComponent<RecoveryYeetCannon>() &&
                target.TryGetComponent(out PhysicsPlayerController controller) && target.TryGetComponent(out PlayerVitals health))
                Tracker(controller, health);
        }
    }
    string blowerName, peakName, recordName;
    bool blowerFlight;
    float blowerStart, blowerOrigin, blowerPeak;

    internal static void TrackBlower(PhysicsPlayerController controller, RecoveryViewerGifts.Sender sender)
    {
        if (!controller.IsOwner || !controller.Body || controller.Body.isKinematic || !controller.TryGetComponent(out PlayerVitals health)) return;
        var tracker = Tracker(controller, health);
        if (tracker.flying || tracker.loading || tracker.blowerFlight) return;
        tracker.blowerFlight = true;
        tracker.blowerName = sender?.Name;
        tracker.blowerStart = Time.time;
        tracker.blowerOrigin = controller.Body.position.y;
        tracker.blowerPeak = 0f;
    }

    NativeMolePlayer flightMole;
    Quaternion hipsToMole;
    bool launchTumblePending;
    bool descending;
    Rigidbody leftArm, rightArm, leftThigh, rightThigh;

    void CacheLimbs()
    {
        var animator = player.GetComponentInChildren<Animator>(true);
        if (!animator || !animator.isHuman) return;
        Rigidbody Limb(HumanBodyBones bone) => animator.GetBoneTransform(bone)?.GetComponent<Rigidbody>();
        leftArm = Limb(HumanBodyBones.LeftUpperArm);
        rightArm = Limb(HumanBodyBones.RightUpperArm);
        leftThigh = Limb(HumanBodyBones.LeftUpperLeg);
        rightThigh = Limb(HumanBodyBones.RightUpperLeg);
    }

    void FlailAfterShot(float elapsed)
    {
        if (elapsed >= 1.15f || !leftArm || !rightArm || !leftThigh || !rightThigh) return;
        // Follow the shoulders through the tumble so the kicks stay across the body.
        Vector3 right = (rightArm.position - leftArm.position).normalized;
        Vector3 up = (leftArm.position + rightArm.position - leftThigh.position - rightThigh.position).normalized;
        Vector3 forward = Vector3.Cross(right, up).normalized;
        float strength = 1f - Mathf.SmoothStep(0f, 1f, elapsed / 1.15f);
        float kick = Mathf.Cos(elapsed * 11f);
        float sweep = Mathf.Cos(elapsed * 8f);
        Vector3 armSwing = (forward * (60f * sweep) + right * (38f * kick)) * strength;
        Vector3 legSwing = right * (56f * kick * strength);
        leftArm.AddTorque(-armSwing, ForceMode.Acceleration);
        rightArm.AddTorque(armSwing, ForceMode.Acceleration);
        leftThigh.AddTorque(legSwing, ForceMode.Acceleration);
        rightThigh.AddTorque(-legSwing, ForceMode.Acceleration);
    }

    void FixedUpdate()
    {
        if (!player || !player.IsSpawned || !HaystackDirector.ActiveLocalDirector)
        {
            Destroy(this);
            return;
        }
        if (HaystackDirector.ActiveLocalDirector.IsPileResetting)
        {
            hasResult = false;
            blowerFlight = false;
            recordTenths = 0;
            recordAt = -100f;
        }
        if (blowerFlight)
        {
            var body = player.Body;
            if (body && !body.isKinematic) blowerPeak = Mathf.Max(blowerPeak, body.position.y - blowerOrigin);
            if (!body || body.isKinematic || vitals.IsDowned || (Time.time - blowerStart > Time.fixedDeltaTime && body.linearVelocity.y <= 0f))
            {
                blowerFlight = false;
                UpdateRecord(blowerPeak, blowerName);
            }
        }
        if (cannon && Time.time >= hideAt && !loading) Destroy(cannon);
        if (vitals.IsDowned)
        {
            if (flying) Finish();
            ReleaseLoadingBody();
            if (cannon) Destroy(cannon);
            return;
        }

        if (flying)
        {
            var body = ragdoll && ragdoll.IsRagdolling ? ragdoll.HipsBody : player.Body;
            if (!body) { Finish(); return; }
            if (flightSender != null) flightSender.Model = body.transform;
            if (launchTumblePending && ragdoll && ragdoll.IsRagdolling && !body.isKinematic)
            {
                var pitchAxis = Vector3.Cross(Vector3.up, outgoing).normalized;
                body.AddTorque(pitchAxis * 5f, ForceMode.VelocityChange);
                CacheLimbs();
                launchTumblePending = false;
            }
            if (ragdoll && ragdoll.IsRagdolling && !body.isKinematic)
            {
                float age = Time.time - launchAt;
                if (age < .55f && body.linearVelocity.y > 0f)
                    body.AddForce(-body.linearVelocity * .85f, ForceMode.Acceleration);
                FlailAfterShot(age);
            }
            if (body.position.y - baseHeight > peak) { peak = body.position.y - baseHeight; peakName = flightSender?.Name; }
            if (Time.time - launchAt < .18f) return;
            if (!player.IsCollapsed) { Finish(); return; }
            float speed = body.linearVelocity.y;
            if (!descending && speed <= 0f && ragdoll && ragdoll.IsRagdolling)
            {
                descending = true;
                if (flightMole) flightMole.SetYeetDescent(true);
            }
            if (descending && ribbon)
            {
                float surface = HaystackDirector.ActiveLocalDirector.GiftHaySurfaceY(body.position);
                if (TerrainSandService.TryGetTerrainHeight(body.position, out float ground)) surface = Mathf.Max(surface, ground);
                if (body.position.y <= surface + .55f) ClearRibbon();
            }
            if (descending && senders.Count > 0 && !body.isKinematic &&
                vitals.TryRecoveryYeetBoostServer(outgoing * LaunchSpeed - body.linearVelocity))
            {
                SpawnCannon(body.position - outgoing * 1.1f, Vector3.ProjectOnPlane(outgoing, Vector3.up).normalized);
                PlayMuzzleEffects();
                shotStartedAt = Time.time;
                hideAt = Time.time + .85f;
                shotUntil = Time.time + 3.75f;
                FollowPlayer(senders.Dequeue(), body.transform);
                Debug.Log($"[YEET] Apex boost interval={Time.time - launchAt:F3} s verticalSpeed={speed:F3} at {peak:F1} m");
                launchAt = Time.time;
                descending = false;
                if (flightMole) flightMole.SetYeetDescent(false);
            }

            return;
        }

        if (senders.Count == 0 || player.IsCollapsed || player.IsExternallyDriven || (!loading && player.IsBodyHeldKinematic))
        {
            if (loading && cannon) Destroy(cannon);
            ReleaseLoadingBody();
            return;
        }
        if (!loading)
        {
            if (blowerFlight)
            {
                UpdateRecord(blowerPeak, blowerName);
                blowerFlight = false;
            }
            BeginLoading();
            return;
        }
        cannon.transform.position = CannonSupport(loadOrigin);
        loadedPosition = cannon.transform.position + Vector3.up * (outgoing.y * .12f - .7f);
        if (Time.time < loadingUntil)
        {
            float progress = Mathf.SmoothStep(0f, 1f, (Time.time - shotStartedAt) / .42f);
            loadingBody.MovePosition(Vector3.Lerp(loadOrigin, loadedPosition, progress));
            if (progress >= 1f && enclosedBody.Count == 0)
                foreach (var renderer in player.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (renderer.forceRenderingOff) continue;
                    renderer.forceRenderingOff = true;
                    enclosedBody.Add(renderer);
                }
            return;
        }
        ReleaseLoadingBody();
        hideAt = Time.time + .8f;
        var beforeLaunch = player.Body.position;
        flightMole = player.GetComponentInChildren<NativeMolePlayer>(true);
        if (flightMole && ragdoll && ragdoll.HipsBody)
        {
            Transform hips = ragdoll.HipsBody.transform;
            Transform visual = flightMole.Skeleton;
            hipsToMole = Quaternion.Inverse(hips.rotation) * visual.rotation;
        }
        if (!vitals.TryCannonLaunchServer(outgoing * LaunchSpeed)) return;
        descending = false;
        if (flightMole) flightMole.BindYeetLimbs();
        if(ribbon) Destroy(ribbon.gameObject);
        ribbon = GiftCastArt.Rainbow(ragdoll && ragdoll.HipsBody ? ragdoll.HipsBody.transform : player.transform, outgoing);
        ribbon.BeginStreaks(player);
        orbitYaw = orbitPitch = 0f;
        shotUntil=Time.time+3.75f;
        vitals.ArmYeetBoundaryRecoveryServer();
        Debug.Log($"[YEET] Ground launch displacement={Vector3.Distance(beforeLaunch, player.Body.position):F3} m");
        PlayMuzzleEffects();
        FollowPlayer(senders.Dequeue(), player.Body.transform);
        peak = 0f;
        flying = true;
        lightingFlight = true;
        launchTumblePending = true;
        launchAt = Time.time;
    }

    void BeginLoading()
    {
        var pile = HaystackDirector.ActiveLocalDirector;
        var origin = player.Body.position;
        var support = CannonSupport(origin);
        var away = Vector3.ProjectOnPlane(origin - pile.PileCenter(0), Vector3.up);
        if (away.sqrMagnitude < .01f) away = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up);
        float angle = 75f * Mathf.Deg2Rad;
        if (!HasLaunchClearance(support - Vector3.up * 1.27f, away.normalized, angle))
        {
            bool found = false;
            for (int i = 0; i < 8; i++)
            {
                var radial = Quaternion.Euler(0f, i * 45f, 0f) * away.normalized;
                if (!HasLaunchClearance(support - Vector3.up * 1.27f, radial, angle)) continue;
                away = radial;
                found = true;
                break;
            }
            if (!found) return;
        }
        outgoing = away.normalized * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle);
        loadOrigin = player.Body.position;
        baseHeight = origin.y;
        SpawnCannon(support, away.normalized);
        loadingBody = player.Body;
        loadingBodyCollisions = loadingBody.detectCollisions;
        loadingBody.linearVelocity = Vector3.zero;
        loadingBody.isKinematic = true;
        loadingBody.detectCollisions = false;
        loading = true;
        loadingUntil = Time.time + .7f;
        shotStartedAt = Time.time;
        shotUntil = loadingUntil + .68f;
    }

    static Vector3 CannonSupport(Vector3 origin)
    {
        var director = HaystackDirector.ActiveLocalDirector;
        origin.y += 1.27f;
        for (int x = -1; x <= 1; x++)
        for (int z = -1; z <= 1; z++)
        {
            var sample = origin + new Vector3(x, 0f, z);
            origin.y = Mathf.Max(origin.y, director.GiftHaySurfaceY(sample) + 1.27f);
        }
        return origin;
    }

    void ReleaseLoadingBody()
    {
        loading = false;
        foreach (var renderer in enclosedBody)
            if (renderer) renderer.forceRenderingOff = false;
        enclosedBody.Clear();
        if (!loadingBody) return;
        loadingBody.isKinematic = false;
        loadingBody.detectCollisions = loadingBodyCollisions;
        loadingBody = null;
    }

    void SpawnCannon(Vector3 position, Vector3 heading)
    {
        if (cannon) Destroy(cannon);
        cannon = new GameObject("YEET cannon");
        if(senders.Count>0 && senders.Peek()!=null)senders.Peek().Model=cannon.transform;
        cannon.transform.SetPositionAndRotation(position, Quaternion.LookRotation(heading, Vector3.up));
        cannon.transform.localScale = Vector3.one * 1.35f;
        barrel = new GameObject("Animated barrel").transform;
        barrel.SetParent(cannon.transform, false);
        barrel.localRotation = Quaternion.Euler(-75f, 0f, 0f);
        firedAt = float.NegativeInfinity;
        launchPivot=position;
        launchSide=cannon.transform.right*.91f+cannon.transform.forward*.38f;
        for (int i = 0; i < meshes.Length; i++)
        {
            var part = new GameObject(materials[i].name);
            part.transform.SetParent(cannon.transform, false);
            if (i != 3 && i != 4) part.transform.SetParent(barrel, false);
            part.AddComponent<MeshFilter>().sharedMesh = meshes[i];
            part.AddComponent<MeshRenderer>().sharedMaterial = materials[i];
        }
    }

    void PlayMuzzleEffects()
    {
        firedAt = Time.time;
        pendingUiKick = player.IsOwner;
        float length = barrel ? barrel.localScale.z : 1f;
        var muzzle = cannon.transform.position + outgoing * (1.74f * length);
        if (!RecoveryArt.Ready)
            GameplayEventSfx.PlayWorld(GameplaySfxEvent.Explosion, muzzle);
        RecoveryGiftSound.Play("yeet-muzzle", muzzle, volume: .9f);
        RecoveryGiftSound.Play("yeet-rush", muzzle, volume: .55f);
        GameplayVfxRouter.PlayScaled(GameplayVfxEvent.ExplosionSmoke, muzzle, outgoing, 1.7f, .85f);
        ExplosionFlashPresentation.PlayAirstrikeAccent(muzzle, 1.5f);
        StartCoroutine(MuzzleCloud(muzzle, outgoing));
    }

    System.Collections.IEnumerator MuzzleCloud(Vector3 origin, Vector3 direction)
    {
        var root = new GameObject("Yeet muzzle burst");
        root.transform.position = origin;
        Destroy(root, 1.1f);
        var sprites = new Transform[15];
        var rays = new Vector3[sprites.Length];
        for(int i=0;i<sprites.Length;i++)
        {
            var puff=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var collider=puff.GetComponent<Collider>();collider.enabled=false;Destroy(collider);
            sprites[i]=puff.transform;
            sprites[i].SetParent(root.transform,false);
            var renderer=puff.GetComponent<Renderer>();
            renderer.sharedMaterial=GiftCastArt.Ink;
            var tint=new MaterialPropertyBlock();
            tint.SetColor("_Color",i<6 ? Color.Lerp(new Color(1f,.28f,.035f),Color.yellow,i/6f) : Color.Lerp(new Color(.25f,.26f,.29f),new Color(.72f,.72f,.68f),(i-6)/8f));
            renderer.SetPropertyBlock(tint);
            float angle=i*2.39996f;
            rays[i]= direction*(1.3f+(i%3)*.45f)+Quaternion.AngleAxis(angle*Mathf.Rad2Deg,direction)*launchSide*(.8f+(i%4)*.17f);
        }
        float start=Time.time;
        while(root && Time.time-start<.95f){
            float t=Time.time-start;
            for(int i=0;i<sprites.Length;i++){
                float life=Mathf.Clamp01(t/(i<6?.21f:.95f));
                sprites[i].localPosition=rays[i]*Mathf.Sqrt(life)+Vector3.up*life*life*.55f;
                float size=(i<6?.66f:.85f)*(.35f+Mathf.Sin(Mathf.PI*life))*(1-life);
                sprites[i].localScale=Vector3.one*size;
            }
            yield return null;
        }
    }
    void Update()
    {
        if (!pendingUiKick) return;
        pendingUiKick = false;
        SahurImpactFeedback.BlastShake();
    }

    void LateUpdate()
    {
        if (barrel)
        {
            float age = Time.time - firedAt;
            float length = loading ? Mathf.Lerp(1f, .68f, Mathf.SmoothStep(0f, 1f, (Time.time - shotStartedAt) / .65f))
                : age < .09f ? Mathf.Lerp(.68f, 1.35f, age / .09f)
                : Mathf.Lerp(1.35f, 1f, Mathf.SmoothStep(0f, 1f, (age - .09f) / .32f));
            float width = 1f / Mathf.Sqrt(length);
            barrel.localScale = new Vector3(width, width, length);
        }
        if (flying && flightMole && ragdoll && ragdoll.IsRagdolling && ragdoll.HipsBody)
        {
            Transform hips = ragdoll.HipsBody.transform;
            flightMole.Skeleton.rotation = hips.rotation * hipsToMole;
            flightMole.Skeleton.position += hips.position - flightMole.HipCenter;
        }
        var follow = player ? player.ViewCamera : null;
        UpdateCharacterFill(follow);
        if (!loading && !flying && shotCamera && follow && player.IsOwner && !vitals.IsDowned &&
            Time.time < landingBlendUntil)
        {
            float t = Mathf.SmoothStep(0f, 1f, 1f - (landingBlendUntil - Time.time) / LandingBlendSeconds);
            shotCamera.transform.SetPositionAndRotation(
                Vector3.Lerp(landingCameraPosition, follow.transform.position, t),
                Quaternion.Slerp(landingCameraRotation, follow.transform.rotation, t));
            return;
        }
        if (!follow || !player.IsOwner || (!cannon && !flying) || (!flying && Time.time >= shotUntil) || vitals.IsDowned ||
            (!loading && !flying))
        {
            EndShot();
            return;
        }

        if (!shotCamera)
        {
            shotCamera = new GameObject("YEET launch camera").AddComponent<Camera>();
            shotCamera.CopyFrom(follow);
            var followSkybox = follow.GetComponent<Skybox>();
            if (followSkybox && followSkybox.enabled && followSkybox.material)
            {
                shotCamera.gameObject.AddComponent<Skybox>().material = followSkybox.material;
            }
            NatureVisibilityCamera = shotCamera;
            shotCamera.depth = follow.depth + 10f;
            shotCamera.cullingMask &= ~LayerMask.GetMask("OwnerViewmodel");
            player.SetYeetShotBodyVisible(true);
            foreach (var renderer in player.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!renderer.sharedMesh) continue;
                string mesh = renderer.sharedMesh.name;
                if (!mesh.StartsWith("CrewMember_Arms", StringComparison.Ordinal) &&
                    mesh != "Original replacement marmouille toon gloves" &&
                    mesh != "Original replacement Blender gloves") continue;
                if (enclosedBody.Remove(renderer))
                {
                    hiddenGloves.Add(renderer);
                    continue;
                }
                if (renderer.forceRenderingOff) continue;
                renderer.forceRenderingOff = true;
                hiddenGloves.Add(renderer);
            }
        }

        var body = ragdoll && ragdoll.IsRagdolling ? ragdoll.HipsBody : player.Body;
        var actor = body ? body.position + Vector3.up * .55f : player.transform.position;
        var pivot = cannon ? cannon.transform.position : launchPivot;
        float chase = flying ? Mathf.SmoothStep(0f, 1f, (Time.time - firedAt) / .14f) : 0f;
        var muzzleCenter = pivot + outgoing * 1.05f;
        var subject = actor - Vector3.up * .55f;
        // Keep the muzzle in the opening composition while tracking the departing hips immediately.
        var center = flying
            ? subject + Vector3.ClampMagnitude(muzzleCenter - subject, .65f) * (1f - chase)
            : muzzleCenter;
        Vector3 offset = launchSide * Mathf.Lerp(4.4f, 6.2f, chase) + Vector3.up * Mathf.Lerp(-1.5f, 2.8f, chase);
        if (flying)
        {
            Vector2 look = player.ReadOwnerRagdollLookDeltaDegrees();
            orbitYaw = Mathf.Repeat(orbitYaw + look.x + 180f, 360f) - 180f;
            float chaseElevation = Mathf.Atan2(2.8f, launchSide.magnitude * 6.2f) * Mathf.Rad2Deg;
            orbitPitch = Mathf.Clamp(orbitPitch + look.y, -75f - chaseElevation, 80f - chaseElevation);
            Vector3 heading = Quaternion.AngleAxis(orbitYaw * chase, Vector3.up) * launchSide.normalized;
            float elevation = Mathf.Atan2(offset.y, Vector3.ProjectOnPlane(offset, Vector3.up).magnitude)
                + orbitPitch * chase * Mathf.Deg2Rad;
            Vector3 direction = heading * Mathf.Cos(elevation) + Vector3.up * Mathf.Sin(elevation);
            float distance = offset.magnitude;
            int count = Physics.SphereCastNonAlloc(center, .15f, direction, orbitHits, distance,
                CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = orbitHits[i];
                if (hit.collider && !hit.collider.transform.IsChildOf(player.transform))
                    distance = Mathf.Min(distance, Mathf.Max(.18f, hit.distance - .1f));
            }
            offset = direction * distance;
        }
        var position = center + offset;
        float blendIn = 1f;
        float blendOut = Mathf.SmoothStep(0f, 1f, (shotUntil - Time.time) / .22f);
        float blend = flying ? 1f : blendIn * blendOut;
        position = Vector3.Lerp(follow.transform.position, position, blend);
        var director = HaystackDirector.ActiveLocalDirector;
        if (director && blend > 0f && chase < 1f)
        {
            float lift = 0f;
            for (int i = 1; i <= 12; i++)
            {
                float t = i / 12f;
                var sample = Vector3.Lerp(center, position, t);
                lift = Mathf.Max(lift, (director.GiftHaySurfaceY(sample) + .3f - sample.y) / t);
            }
            position.y += lift;
        }
        var rotation = Quaternion.LookRotation(center - position, Vector3.up);
        shotCamera.transform.SetPositionAndRotation(
            position,
            Quaternion.Slerp(follow.transform.rotation, rotation, blend));
    }

    void UpdateCharacterFill(Camera follow)
    {
        if (!lightingFlight || !follow || !player.IsCollapsed || !ragdoll || !ragdoll.HipsBody)
        {
            lightingFlight = false;
            if (characterFill) characterFill.enabled = false;
            return;
        }
        if (!characterFill)
        {
            var fill = new GameObject("YEET character fill");
            fill.transform.SetParent(transform, false);
            characterFill = fill.AddComponent<Light>();
            characterFill.type = LightType.Point;
            characterFill.range = 3.5f;
            characterFill.intensity = 2f;
            characterFill.shadows = LightShadows.None;
        }
        var view = shotCamera ? shotCamera : follow;
        Vector3 hips = ragdoll.HipsBody.worldCenterOfMass;
        Vector3 towardView = (view.transform.position - hips).normalized;
        characterFill.transform.position = hips + towardView * 1.2f + view.transform.right * .45f + Vector3.up * .5f;
        characterFill.enabled = true;
    }

    void EndShot()
    {
        if (!shotCamera) return;
        if (NatureVisibilityCamera == shotCamera) NatureVisibilityCamera = null;
        shotCamera.enabled = false;
        Destroy(shotCamera.gameObject);
        shotCamera = null;
        if (player) player.SetYeetShotBodyVisible(false);
        foreach (var renderer in hiddenGloves)
            if (renderer) renderer.forceRenderingOff = false;
        hiddenGloves.Clear();
    }

    static bool HasLaunchClearance(Vector3 origin, Vector3 heading, float angle)
    {
        var direction = heading * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle);
        return !Physics.SphereCast(origin + Vector3.up * 2f, .65f, direction, out _, 26f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    void FollowPlayer(RecoveryViewerGifts.Sender sender, Transform body)
    {
        if (flightSender != sender) ClearFlightSender();
        flightSender = sender;
        if (sender != null)
        {
            sender.Model = body;
            sender.Waiting = true;
        }
    }

    void ClearFlightSender()
    {
        if (flightSender == null) return;
        flightSender.Model = null;
        flightSender.Waiting = senders.Contains(flightSender);
        flightSender = null;
    }

    void RestoreMole()
    {
        descending = false;
        if (flightMole) flightMole.SetYeetDescent(false);
        if (flightMole && flightMole.Skeleton)
            flightMole.Skeleton.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        flightMole = null;
    }

    void ClearRibbon()
    {
        if (!ribbon) return;
        ribbon.gameObject.SetActive(false);
        Destroy(ribbon.gameObject);
        ribbon = null;
    }

    int recordTenths;
    float recordAt = -100f;
    GUIStyle recordType;

    void Finish()
    {
        if (shotCamera && player && !player.IsCollapsed && !vitals.IsDowned)
        {
            landingCameraPosition = shotCamera.transform.position;
            landingCameraRotation = shotCamera.transform.rotation;
            landingBlendUntil = Time.time + LandingBlendSeconds;
        }
        ClearRibbon();
        ClearFlightSender();
        RestoreMole();
        if(cannon) Destroy(cannon);
        flying = false;
        UpdateRecord(peak, peakName);
        Debug.Log($"[YEET] Round peak {peak:F1} m");
    }

    void UpdateRecord(float height, string name)
    {
        int tenths = Mathf.RoundToInt(height * 10f);
        if (tenths > recordTenths && !HaystackDirector.ActiveLocalDirector.IsPileResetting)
        {
            recordName = name;
            recordTenths = tenths;
            recordAt = Time.time;
        }
        hasResult = recordTenths > 0;
    }

    static readonly Dictionary<string,string> flightLabels = new Dictionary<string,string> {
        {"en","Loading|Peak|Waiting for clear space|Peak flight height|Hay peak|Record holder"},
        {"zh-Hans","装填中|最高高度|等待发射区清空|飞行最高高度|草堆最高高度|纪录创造者"},{"zh-Hant","裝填中|最高高度|等候發射區淨空|飛行最高高度|草堆最高高度|紀錄創造者"},
        {"ja","装填中|最高点|発射待機中|飛行最高高度|干し草の最高高度|記録保持者"},{"ko","장전 중|최고점|발사 대기 중|최고 비행 높이|건초 더미 최고 높이|기록 보유자"},
        {"de","Kanone lädt|Maximale Höhe|Warten auf freie Bahn|Höchste Flughöhe|Maximale Heuhöhe|Rekordhalter"},{"fr","Chargement du canon|Hauteur maximale|Zone de tir occupée|Hauteur de vol maximale|Hauteur max. du foin|Record détenu par"},
        {"es","Cargando|Altura máxima|Esperando espacio|Altura máxima de vuelo|Altura máxima del heno|Récord de"},
        {"pt-BR","Carregando|Altura máxima|Aguardando espaço|Altura máxima de voo|Altura máxima do feno|Recorde de"},{"pt-PT","A carregar|Altura máxima|À espera de espaço|Altura máxima de voo|Altura máxima do feno|Recorde de"},
        {"ru","Заряжание|Макс. высота|Ожидание места|Макс. высота полёта|Макс. высота сена|Рекордсмен"},{"pl","Ładowanie działa|Maks. wysokość|Czekanie na miejsce|Maks. wysokość lotu|Maks. wysokość siana|Rekord należy do"},
        {"tr","Yükleniyor|Zirve|Boş alan bekleniyor|En yüksek uçuş irtifası|En yüksek saman yığını|Rekor sahibi"},{"uk","Заряджання|Макс. висота|Очікування місця|Макс. висота польоту|Макс. висота сіна|Рекордсмен"},
        {"it","Caricamento cannone|Altezza massima|In attesa di spazio libero|Altezza massima di volo|Altezza massima del fieno|Record di"},{"th","กำลังบรรจุ|จุดสูงสุด|รอพื้นที่ว่าง|ความสูงสูงสุดในการบิน|ความสูงสูงสุดของกองฟาง|เจ้าของสถิติ"},
        {"cs","Nabíjení|Vrchol|Čekání na prostor|Nejvyšší výška letu|Nejvyšší stoh sena|Držitel rekordu"},{"hu","Töltés|Csúcs|Várakozás szabad helyre|Legnagyobb repülési magasság|A szénakazal csúcsa|Rekordtartó"},
        {"nl","Kanon laden|Maximale hoogte|Wachten op vrije ruimte|Hoogste vlieghoogte|Hoogste hooiberg|Recordhouder"},{"vi","Đang nạp pháo|Độ cao tối đa|Chờ chỗ trống|Độ cao bay tối đa|Chiều cao đống cỏ kỷ lục|Người giữ kỷ lục"},
        {"da","Lader|Tophøjde|Venter på plads|Højeste flyvehøjde|Højeste høstak|Rekordholder"},{"no","Lader|Topphøyde|Venter på plass|Høyeste flyhøyde|Høyeste høystakk|Rekordholder"},
        {"sv","Laddar|Topphöjd|Väntar på plats|Högsta flyghöjd|Högsta höstack|Rekordhållare"},{"fi","Ladataan|Huippu|Odotetaan tilaa|Suurin lentokorkeus|Heinäkasan huippu|Ennätyksen haltija"},
        {"ro","Încărcare|Vârf|Se așteaptă spațiu|Înălțime maximă de zbor|Înălțime maximă a fânului|Deținătorul recordului"},{"bg","Зареждане|Връх|Изчакване за място|Макс. височина на полета|Макс. височина на сеното|Рекордьор"},
        {"el","Γέμιση κανονιού|Μέγιστο ύψος|Αναμονή για χώρο|Μέγιστο ύψος πτήσης|Μέγιστο ύψος σανού|Κάτοχος ρεκόρ"},{"id","Mengisi meriam|Tinggi maksimum|Menunggu area kosong|Ketinggian terbang maksimum|Tumpukan jerami tertinggi|Pemegang rekor"},
        {"ms","Memuatkan|Puncak|Menunggu ruang|Ketinggian penerbangan maksimum|Timbunan jerami tertinggi|Pemegang rekod"},{"ar","جارٍ تلقيم المدفع|أقصى ارتفاع|بانتظار مساحة خالية|أقصى ارتفاع للطيران|أعلى كومة قش|صاحب الرقم القياسي"},
        {"az","Yüklənir|Zirvə|Boş yer gözlənilir|Maksimum uçuş hündürlüyü|Ən hündür ot tayası|Rekord sahibi"},{"my","ဖြည့်နေသည်|အမြင့်ဆုံး|နေရာလွတ် စောင့်နေသည်|အမြင့်ဆုံး ပျံသန်းမှုအမြင့်|အမြင့်ဆုံး မြက်ခြောက်ပုံ|စံချိန်ရှင်"},
        {"he","בטעינה|שיא הגובה|ממתינים לשטח פנוי|גובה טיסה מרבי|גובה ערמת השחת|מחזיק השיא"},{"hr","Punjenje|Vrh|Čekanje slobodnog prostora|Najveća visina leta|Najviši stog sijena|Nositelj rekorda"}
    };
    string flightLocale;
    string[] flightStates;

    internal static void DrawSpeedLines()
    {
        var matrix = GUI.matrix;
        var color = GUI.color;
        Vector2 center = new Vector2(Screen.width, Screen.height) * .5f;
        for (int i = 0; i < 32; i++)
        {
            float angle = i * 2.39996f;
            float phase = Mathf.Repeat(Time.time * 1.8f + i * .618f, 1f);
            Vector2 ray = new Vector2(Mathf.Cos(angle) * center.x, Mathf.Sin(angle) * center.y);
            Vector2 start = center + ray * (.67f + phase * .52f);
            GUI.color = new Color(.88f, .96f, 1f, .75f * Mathf.Sin(phase * Mathf.PI));
            GUIUtility.RotateAroundPivot(Mathf.Atan2(ray.y, ray.x) * Mathf.Rad2Deg, start);
            GUI.DrawTexture(new Rect(start.x, start.y, ray.magnitude * .23f, Mathf.Max(2f, Screen.height / 320f)), Texture2D.whiteTexture);
            GUI.matrix = matrix;
        }
        GUI.color = color;
    }

    void OnGUI()
    {
        using var sahurUi = SahurImpactFeedback.OffsetGui();
        if (!player || !player.IsOwner || !HaystackDirector.ActiveLocalDirector) return;
        if (HayRainIntro.CoversHud || RecoveryStrawAscension.CoversHud || RecoveryHayEngraving.CoversHud ||
            AirstrikeIntro.CoversHud || (TornadoGiftFilm.CoversHud || SharkPaperRelay.CoversHud) || RecoveryMeteorLasso.Active) return;
        if (flying && Event.current.type == EventType.Repaint) DrawSpeedLines();

        string locale = GameLocalization.CurrentCode;
        if (flightStates == null || flightLocale != locale)
        {
            flightLocale = locale;
            flightStates = (flightLabels.TryGetValue(locale == "es-419" ? "es" : locale, out string copy)
                ? copy : flightLabels["en"]).Split('|');
        }
        if (ProductionCanvasHud.CoveringFarm || RecoveryGiftPanel.GridOpen) return;
        int state = loading ? 0 : (flying || blowerFlight) ? 1 : senders.Count > 0 ? 2 : 3;
        string value = state == 3 ? $"{recordTenths / 10f:F1} m" :
            state == 1 ? $"{(blowerFlight ? blowerPeak : peak):F1} m" + (senders.Count > 0 ? $"  +{senders.Count}" : "") : $"×{senders.Count}";
        DrawRecord(GameLocalizationSupplement.ForDisplay(flightStates[state], locale), value, state == 3,
            state == 3 ? HolderLabel(hasResult ? recordName : null) : blowerFlight ? blowerName : flightSender?.Name, 0);
        var heap = HaystackDirector.ActiveLocalDirector.PhysicsHay;
        DrawRecord(GameLocalizationSupplement.ForDisplay(flightStates[4], locale), $"{(heap?.GiftPeak ?? 0) / 10f:F1} m", false, HolderLabel(heap?.PeakHolder), 36);
    }

    string HolderLabel(string name) =>
        GameLocalizationSupplement.ForDisplay(flightStates[5] + " · " + (name ?? "—"), flightLocale);

    static float RecordTop(Rect area, float scale) =>
        Mathf.Max(Screen.height - area.yMax + area.height * .153f, RecoveryHayCountHud.NeedleRowBottom + 6f * scale);

    internal static float RecordRowsBottom(Rect area)
    {
        float scale = Mathf.Min(area.width / 1280f, area.height / 720f);
        return RecordTop(area, scale) + (36f + 33f) * scale;
    }

    internal static Rect FirstRecordBounds, SecondRecordBounds;

    void DrawRecord(string title, string value, bool showRecord, string holder, float offset)
    {
        if (Event.current.type != EventType.Repaint) return;
        float age = Time.time - recordAt;
        bool highlight = showRecord && age < 2f;
        var settings = LocalPauseSettingsService.Instance?.EffectiveSettings;
        float pulse = !highlight || (settings != null && settings.reducedMotion) ? 0f :
            Mathf.Sin(Mathf.PI * Mathf.Clamp01(age / .5f)) * .08f;
        var area = Screen.safeArea;
        float scale = Mathf.Min(area.width / 1280f, area.height / 720f);
        var matrix = GUI.matrix;
        var color = GUI.color;
        GUI.color = Color.white;
        recordType ??= new GUIStyle(GUI.skin.label) { padding = new RectOffset(), wordWrap = false };
        recordType.font = FarmHudCopy.FontForLocale(GameUiTypography.SourceFont);
        recordType.fontStyle = FontStyle.Bold;

        recordType.fontSize = 15;
        float titleWidth = recordType.CalcSize(new GUIContent(title)).x;

        recordType.fontSize = 22;
        float valueWidth = recordType.CalcSize(new GUIContent(value)).x;
        recordType.fontSize = 15;
        float holderWidth = recordType.CalcSize(new GUIContent(holder ?? "—")).x;
        float width = Mathf.Clamp(68f + titleWidth + valueWidth + holderWidth, 320f, area.width / scale - 20f);
        var bounds = new Rect(area.center.x - width * scale / 2, RecordTop(area, scale) + offset * scale, width * scale, 33f * scale);
        if (offset == 0) FirstRecordBounds = bounds;
        else SecondRecordBounds = bounds;
        GUI.matrix = Matrix4x4.TRS(new Vector3(area.center.x - width * scale / 2,
            RecordTop(area, scale) + offset * scale, 0), Quaternion.identity, Vector3.one * scale);
        var gold = new Color(1f,.76f,.32f);
        var cream = new Color(1f,.94f,.78f);
        GUI.DrawTexture(new Rect(0,0,width,33), Texture2D.whiteTexture, ScaleMode.StretchToFill,true,0,gold,0,9);
        GUI.DrawTexture(new Rect(1.5f,1.5f,width-3,30), Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,
            highlight ? new Color(.45f,.22f,.065f) : new Color(.19f,.12f,.07f),0,8);
        // Three ascending gold bars form a miniature height gauge.
        for (int i=0;i<3;i++)
        {
            float h=7+i*5;
            GUI.DrawTexture(new Rect(10+i*5,24-h,3,h),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,gold,0,1);
        }
        recordType.alignment=TextAnchor.MiddleLeft;
        recordType.fontSize=15;
        recordType.normal.textColor=cream;
        GUI.Label(new Rect(32,0,titleWidth+2,33),title,recordType);
        recordType.fontSize=22;
        recordType.normal.textColor=highlight ? Color.white : gold;
        GUI.Label(new Rect(42+titleWidth,0,valueWidth+2,33),value,recordType);
        recordType.fontSize = 15;
        recordType.alignment = TextAnchor.MiddleRight;
        recordType.normal.textColor = cream;
        GUI.Label(new Rect(52+titleWidth+valueWidth,0,width-64-titleWidth-valueWidth,33),holder ?? "—",recordType);
        GUI.matrix=matrix;
        GUI.color=color;
    }

    void OnDestroy()
    { if(ribbon) Destroy(ribbon.gameObject);
        RestoreMole();
        ClearFlightSender();
        foreach (var sender in senders)
            if (sender != null) sender.Waiting = false;
        ReleaseLoadingBody();
        EndShot();
        if (characterFill) Destroy(characterFill.gameObject);
        if (cannon) Destroy(cannon);
    }

    static void LoadModel()
    {
        if (meshes != null) return;
        var path = Path.Combine(Application.streamingAssetsPath, "yeet-cannon.mesh");
        (meshes, materials) = ReadModel(path);
    }

    internal static (Mesh[], Material[]) ReadModel(string path)
    {
        using var file = new BinaryReader(File.OpenRead(path));
        int batches = file.ReadInt32();
        if (batches < 1 || batches > 16) throw new InvalidDataException("Invalid YEET cannon export.");
        var loadedMeshes = new Mesh[batches];
        var loadedMaterials = new Material[batches];
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        for (int i = 0; i < batches; i++)
        {
            var color = new Color(file.ReadSingle(), file.ReadSingle(), file.ReadSingle());
            int count = file.ReadInt32();
            if (count < 3 || count > 16000 || count % 3 != 0)
                throw new InvalidDataException("Invalid YEET cannon geometry.");
            var vertices = new Vector3[count];
            var indices = new int[count];
            for (int j = 0; j < count; j++)
            {
                vertices[j] = new Vector3(file.ReadSingle(), file.ReadSingle(), file.ReadSingle());
                indices[j] = j;
            }
            var mesh = new Mesh { name = "YEET cannon part", vertices = vertices, triangles = indices };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            loadedMeshes[i] = mesh;
            loadedMaterials[i] = new Material(shader) { name = "Cannon finish " + i, color = color };
        }
        return (loadedMeshes, loadedMaterials);

    }
}






