using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
    // Apply the broadcast framing only during rendering. The gameplay camera keeps its
    // original eye position for reach checks, item aiming and server validation.
    [DefaultExecutionOrder(250)]
    internal sealed class FarmBroadcastView : MonoBehaviour
    {
        internal static FarmBroadcastView LocalView;
        private static bool IsPigCameraCollider(Collider candidate)
        {
            // Carrying and dropping pigs changes their colliders within the follow-camera arm.
            // Their movement should not shorten the camera arm like a wall does.
            return candidate.GetComponentInParent<PigNpcItem>() != null;
        }

        internal void PrepareHayCamera(ScriptableRenderContext context, Camera camera)
        {
            if(player && player.IsOwner && camera==player.ViewCamera && !reframedCamera && !filmCamera)BeginCamera(context,camera);
        }
        private readonly RaycastHit[] obstacles = new RaycastHit[24];
        private PhysicsPlayerController player;
        private Pose gameplayPose;
        private Pose lastFarmViewPose;
        private float lastFarmViewFov;
        private bool lastFarmViewShowsPlayer;
        private HaystackDirector lastRenderedFarm;
        private Camera reframedCamera;
        private float? originalSweepFov;
        private float cameraDistance;
        private float obstructionLift;
        private float hayOrbitLift;
        private float hayOrbitVelocity;
        private int hayOrbitFrame = -1;
        private float hayViewBlend;
        private static readonly int HayWindow = Shader.PropertyToID("_BroadcastHayWindow");
        private float sweepCameraProgress;
        private int sweepCameraFrame = -1;
        private Transform arrivingCourier;
        private float courierFocusStart;
        private bool framingTruck;

        internal void FrameCourierArrival(Transform courier, bool unloadingTruck = false)
        {
            if (!unloadingTruck && arrivingCourier && framingTruck) return;
            framingTruck = unloadingTruck;
            arrivingCourier = courier;
            courierFocusStart = -1f;
        }

        internal void ReleaseCourierLook()
        {
            if (!framingTruck && courierFocusStart >= 0f) arrivingCourier = null;
        }
        private FarmActiveRagdoll activeRagdoll;
        private SkinnedMeshRenderer stingHead;
        private int swell; private bool popped;
        private NativeMolePlayer stungMole;
        private float poppedAt;
        private float stingStart;
        private float stingEnd;
        private Animator pullAnimator;
        private Transform[] pullSkinBones;
        private SkinnedMeshRenderer pullSkin;
        private readonly int[] pullCurlIndices = { -1, -1 };
        private readonly float[] pullPreviousCurl = new float[2];
        private readonly Transform[] pullHands = new Transform[2];
        private readonly Vector3[] pullScales = new Vector3[2];
        private readonly Quaternion[] pullRotations = new Quaternion[2];
        private readonly Transform[] pullUpperArms = new Transform[2];
        private readonly Transform[] pullForearms = new Transform[2];
        private readonly Quaternion[] pullUpperRotations = new Quaternion[2];
        private readonly Quaternion[] pullForearmRotations = new Quaternion[2];
        private readonly Vector3[] pullForearmPositions = new Vector3[2];
        private readonly Vector3[] pullWristPositions = new Vector3[2];

        internal void Sting(float seconds=2.7f)
        {
            if(stingHead)return;
            stungMole=GetComponentInChildren<NativeMolePlayer>();
            if(!stungMole)return;
            stingHead=stungMole.GetComponent<SkinnedMeshRenderer>();
            swell=stingHead.sharedMesh.GetBlendShapeIndex("Gift head volume");
            stingStart=Time.time;stingEnd=stingStart+Mathf.Max(.15f,seconds);popped=false;
        }
        private void UpdateSting()
        {
            if(!stingHead || !stungMole)return;
            if(!popped && Time.time<stingEnd){
                float t=Mathf.InverseLerp(stingStart,stingEnd,Time.time);
                float age = Time.time - stingStart;
                float phase = 2f * Mathf.PI * age * (2.2f + 2.4f * t);
                float strength = Mathf.Lerp(3f, 16f, t * t);
                stungMole.BeeShakePivot.localRotation = Quaternion.Euler(
                    strength * .45f * Mathf.Sin(phase * 1.3f), 0f, strength * Mathf.Sin(phase));
                stungMole.SamuraiHeadSwell = Mathf.SmoothStep(0,1,t);
                stingHead.SetBlendShapeWeight(swell,125*stungMole.SamuraiHeadSwell);
                return;
            }
            if(!popped) PopStungHead();
            float elapsed=Time.unscaledTime-poppedAt;
            stungMole.BeeHeadSize=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.67f,1.52f,elapsed));
            if(elapsed>=1.52f)ResetSting();
        }
        internal void PopStungHeadNow(float burstScale = 1f,int renderLayer = -1)
        {
            if (!stingHead) Sting();
            if (!stingHead || !stungMole) return;
            PopStungHead(burstScale,renderLayer);
            stungMole.BeeHeadSize = 0f;
            if (RecoveryIsolation.ReviewRun)
                Debug.Log($"[SahurHead] popped frame={Time.frameCount}");
        }

        private void PopStungHead(float burstScale = 1f,int renderLayer = -1)
        {
            stungMole.BeeShakePivot.localRotation = Quaternion.identity;
            popped=true;poppedAt=Time.unscaledTime;
            stungMole.SamuraiHeadSwell = 0f;
            bool samurai = stungMole.WearingSamurai;
            var p=samurai ? stungMole.BeeHead.position + Vector3.up*.12f : stungMole.BeeHead.TransformPoint(new Vector3(0,.14f,.05f));
            BeeHeadBurst.Play(p,(samurai ? 1.64f : stungMole.BeeHead.lossyScale.y*.76f)*burstScale,renderLayer:renderLayer);
            GameplayVfxRouter.Play(GameplayVfxEvent.BeeNestBreakBurst,p,Vector3.up,2f);
            RecoveryGiftSound.Play("bomb-impact",p,volume:.45f);
            stingHead.SetBlendShapeWeight(swell,0);
        }

        private void ResetSting(){
            if(stungMole){stungMole.SamuraiHeadSwell=0f;stungMole.BeeHeadSize=1;stungMole.BeeShakePivot.localRotation=Quaternion.identity;}
            if(stingHead)stingHead.SetBlendShapeWeight(swell,0);
            stingHead=null;stungMole=null;popped=false;
        }
        private void LateUpdate()
        {
            var farm = HaystackDirector.ActiveLocalDirector;
            if(player && player.IsOwner)LocalView=this;
            bool active = farm && farm.FarmTasksActive && player.CanFrameBroadcast && !player.IsRagdollActive;
            if (active && activeRagdoll == null)
                activeRagdoll = new FarmActiveRagdoll(GetComponent<CrewRagdoll>());
            activeRagdoll?.Sample(active);
            UpdateSting();
            if (active && player.ViewCamera && !stingHead &&
                HayPullFeel.BroadcastPush(player.ViewCamera, out Vector3 point) > .005f && !GetComponentInChildren<NativeMolePlayer>())
                PosePullHands(player.ViewCamera, point);
        }

        private void Update() => RestorePullHands();

        private void FixedUpdate() => activeRagdoll?.Simulate();
        private Transform lastAircraft;
        private float aircraftIntro;
        internal bool celestialView;
        private float nextImpact;

        private void OnCollisionEnter(Collision collision)
        {
            if (!player.CanFrameBroadcast || Time.time < nextImpact || collision.contactCount == 0)
                return;
            var farm = HaystackDirector.ActiveLocalDirector;
            if (!farm || !farm.FarmTasksActive) return;
            ContactPoint contact = collision.GetContact(0);
            if (Mathf.Abs(contact.normal.y) > .55f ||
                Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal)) < 2f)
                return;
            nextImpact = Time.time + .35f;
            float speed = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal));
            activeRagdoll?.Impulse(contact.normal * Mathf.Min(speed * .65f, 4f),
                player.transform.position + Vector3.up * 1.35f);
        }

        private void OnEnable()
        {
            player = GetComponent<PhysicsPlayerController>();
            RenderPipelineManager.beginCameraRendering += BeginCamera;
            RenderPipelineManager.endCameraRendering += EndCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeginCamera;
            RenderPipelineManager.endCameraRendering -= EndCamera;
            RestoreCamera();
            RestorePullHands();
            ResetSting();
            spotlightStarted = -1f;
            RestoreFilmMask(); engravingReturnEnd = -1f;
            hasPlayerShot=stormHolding=false; stormReturnAt=-1f;
            activeRagdoll?.Dispose();
            activeRagdoll = null;
        }

        private const float EngravingReturnDuration = 1.35f;
        private Pose spotlightOrigin;
        private float? spotlightNear;
        private float spotlightLens, spotlightStarted = -1f;
        internal void ReturnFromSpotlight(Pose origin, float fieldOfView)
        {
            spotlightOrigin = origin;
            spotlightLens = fieldOfView;
            spotlightStarted = Time.unscaledTime;
        }

        private void BlendSpotlightReturn(Camera camera, ref Vector3 eye, ref Quaternion rotation)
        {
            if (spotlightStarted < 0f) return;
            float age = Time.unscaledTime - spotlightStarted;
            const float travel = 1.65f;
            if (age >= travel + .45f) { spotlightStarted = -1f; return; }
            float t = Mathf.Clamp01(age / travel);
            float blend = t*t*t*(t*(t*6f-15f)+10f);
            Vector3 playerEye = eye;
            float distance = Vector3.Distance(spotlightOrigin.position, playerEye);
            // Approach from above the player's shoulder, staying above nearby farm props until the final descent.
            float arch = 4f * blend * (1f-blend);
            Vector3 shoulder = Vector3.ProjectOnPlane(playerEye-player.transform.position, Vector3.up).normalized;
            eye = Vector3.Lerp(spotlightOrigin.position, playerEye, blend)
                + arch * (Vector3.up * Mathf.Min(distance*.20f, 10f) + shoulder*2.5f);
            spotlightNear = camera.nearClipPlane;
            float protection = Mathf.SmoothStep(0f, 1f, t*4f)
                * (1f-Mathf.SmoothStep(0f, 1f, (age-travel)/.45f));
            // Leave room for the visible player, including the enlarged sweep pose, on the way back.
            float bodyDepth = Vector3.Dot(player.transform.position + Vector3.up * 1.4f - eye, rotation * Vector3.forward);
            float safeNear = Mathf.Clamp(bodyDepth - 3.5f, spotlightNear.Value, Mathf.Max(spotlightNear.Value, 8f));
            camera.nearClipPlane = Mathf.Lerp(spotlightNear.Value, safeNear, protection);
            rotation = Quaternion.Slerp(spotlightOrigin.rotation, rotation, blend);
            originalSweepFov ??= camera.fieldOfView;
            camera.fieldOfView = Mathf.Lerp(spotlightLens, camera.fieldOfView, blend);
        }
        private Pose engravingPose;
        private float engravingReturnEnd = -1f;
        private int? groundEngravingCameraMask;
        private Camera filmCamera;
        private int filmMask;
        private void RestoreFilmMask()
        {
            if (filmCamera) filmCamera.cullingMask = filmMask;
            filmCamera = null;
        }
        private Pose lastPlayerShot, stormShot;
        private float stormYaw, stormPitch, stormRadius;
        private int jailLookFrame = -1;
        private float jailYaw, jailPitch;
        private int stormLookFrame = -1;
        private bool hasPlayerShot, stormHolding;
        private float stormReturnAt = -1f;
        private RiftMouth lastPortalReturn;

        private void BeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if(camera==reframedCamera || camera==filmCamera || RecoveryStrawAscension.CameraActive)return;
            var farm = HaystackDirector.ActiveLocalDirector;
            if (camera == player.ViewCamera && farm && farm.IsFarmOpeningPlaying)
            {
                var viewTransform = camera.transform;
                gameplayPose = new Pose(viewTransform.position, viewTransform.rotation);
                if (lastRenderedFarm != farm)
                {
                    lastRenderedFarm = farm;
                    lastFarmViewPose = gameplayPose;
                    lastFarmViewFov = camera.fieldOfView;
                    lastFarmViewShowsPlayer = false;
                }
                originalSweepFov = camera.fieldOfView;
                viewTransform.SetPositionAndRotation(lastFarmViewPose.position, lastFarmViewPose.rotation);
                camera.fieldOfView = lastFarmViewFov;
                player.SetBroadcastBodyVisible(lastFarmViewShowsPlayer);
                reframedCamera = camera;
                return;
            }
            if (camera == player.ViewCamera && RecoveryHayEngraving.OpaqueFilm)
            {
                filmCamera = camera;
                filmMask = camera.cullingMask;
                camera.cullingMask = 0;
                return;
            }
            if (camera != player.ViewCamera ||
                (!player.CanFrameBroadcast && !RecoveryEngravingMark.CameraBusy) || RecoveryPigSightlines.Active || RecoveryMeteorLasso.SuppressesSceneRendering ||
                RecoveryStrawAscension.HideHud || AirstrikeGiftCamera.FramingPlane || FilmCameraController.IsActive || NeedleVictoryCinematic.BlocksGameplay)
            {
                if (camera == player.ViewCamera) {
                    cameraDistance = 0f;
                    if (spotlightStarted >= 0f && !player.CanFrameBroadcast && !RecoveryStrawAscension.HideHud) {
                        gameplayPose = new Pose(camera.transform.position,camera.transform.rotation);
                        Vector3 firstPersonEye = gameplayPose.position;
                        Quaternion aim = gameplayPose.rotation;
                        BlendSpotlightReturn(camera, ref firstPersonEye, ref aim);
                        camera.transform.SetPositionAndRotation(firstPersonEye,aim);
                        reframedCamera = camera;
                    }
                }
                return;
            }

            Transform view = camera.transform;
            gameplayPose = new Pose(view.position, view.rotation);
#if UNITY_EDITOR
            if (EquipmentFieldTrial.Armed(player) && !player.IsCollapsed && !player.IsRagdollActive) {
                if(EquipmentFieldTrial.SideReview){var weaponFocus=player.transform.position+Vector3.up*1.05f+player.transform.forward*.20f;view.position=weaponFocus+player.transform.right*3.4f+Vector3.up*.25f;view.LookAt(weaponFocus);}else {
                    originalSweepFov ??= camera.fieldOfView;
                    camera.fieldOfView=originalSweepFov.Value*Mathf.Lerp(1f,.77f,EquipmentFieldTrial.AimBlend);
                    view.rotation=EquipmentFieldTrial.GunView(view.rotation);
                    view.position=EquipmentFieldTrial.ShoulderEye(player,view.rotation);
                }
                player.SetBroadcastBodyVisible(true); reframedCamera=camera; return;
            }
#endif
            if (RecoveryDrawPrize.Frame(player,view)){player.SetBroadcastBodyVisible(true);reframedCamera=camera;return;}
            var marks = RecoveryEngravingMark.Active;
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                var mark = marks[i];
                if (!mark || mark.Scorched || mark.FlamePoint == Vector3.zero ||
                    (mark.Progress >= 1f && Time.unscaledTime > mark.RevealUntil)) continue;
                if (mark.OnGround)
                {
                    float tangent = Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f);
                    float groundDistance = Mathf.Max(mark.Height, mark.Width / Mathf.Max(.2f, camera.aspect)) * 1.05f / tangent;
                    Vector3 groundShot = mark.ViewCenter + Vector3.up * Mathf.Max(4f, groundDistance);
                    Quaternion groundAim = Quaternion.LookRotation(Vector3.down, -mark.Front);
                    engravingPose = new Pose(groundShot, groundAim);
                    engravingReturnEnd = mark.RevealUntil + EngravingReturnDuration;
                    view.SetPositionAndRotation(groundShot, groundAim);
                    mark.FrameGroundInk(camera);
                    groundEngravingCameraMask = camera.cullingMask;
                    camera.cullingMask &= ~LayerMask.GetMask("OwnerViewmodel", "OwnerFirstPerson", "OwnerFirstPersonFeet");
                    reframedCamera = camera;
                    return;
                }
                bool reveal = mark.Progress >= 1f;
                Vector3 focusPoint = mark.ViewCenter + mark.Right * (mark.Width * (mark.Progress - .5f));
                Vector3 shot = focusPoint + mark.Front * Mathf.Clamp(mark.Height * 2.8f,7f,13f) + Vector3.up * .75f;
                if (reveal)
                {
                    shot = mark.FitSurfaceShot(camera, out focusPoint);
                    player.FaceFarmMark(mark.ViewCenter);
                    engravingPose = new Pose(shot, Quaternion.LookRotation(focusPoint - shot));
                    engravingReturnEnd = mark.RevealUntil + EngravingReturnDuration;
                }
                reframedCamera = camera;
                player.SetBroadcastBodyVisible(true);
                Shader.SetGlobalVector(HayWindow, new Vector4(focusPoint.x, focusPoint.y, focusPoint.z, Mathf.Max(2f, mark.Width * .55f)));
                view.SetPositionAndRotation(shot, Quaternion.LookRotation(focusPoint - shot));
                return;
            }
            Vector3 yaw = Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized;
            if (Mathf.Abs(view.forward.y)>.999f || yaw.sqrMagnitude < .5f) yaw = Quaternion.Euler(0f,player.OwnerYaw,0f)*Vector3.forward;
            Vector3 anchor = player.transform.position + Vector3.up * 1.15f;
            if (player.IsRagdollActive && GetComponent<CrewRagdoll>() is CrewRagdoll falling && falling.HipsBody)
                anchor = falling.HipsBody.position + Vector3.up * .35f;
            float pull = HayPullFeel.BroadcastPush(camera, out _);
            Vector3 arm = -yaw * 2.7f + Vector3.Cross(Vector3.up, yaw) * .85f + Vector3.up * 1.85f;
            float lookUp=Mathf.SmoothStep(0,1,Mathf.Clamp01(view.forward.y));
            arm+=lookUp*(-yaw*1.3f-Vector3.up*2.38f);
            var powered=RecoveryRapidSweep.Powered;
            if (sweepCameraFrame != Time.frameCount)
            {
                sweepCameraFrame = Time.frameCount;
                bool active = powered && powered.gameObject == player.gameObject && powered.Playing;
                float duration = active ? .40f : .55f;
                sweepCameraProgress = Mathf.MoveTowards(sweepCameraProgress, active ? 1f : 0f,
                    Mathf.Min(Time.unscaledDeltaTime, .05f) / duration);
            }
            float sweepBlend = Mathf.SmoothStep(0f, 1f, sweepCameraProgress);
            Vector3 sweepArm = -yaw*4.8f + Vector3.Cross(Vector3.up,yaw)*5.8f + Vector3.up*2.95f;
            int sweepTier = powered && powered.gameObject == player.gameObject && powered.Playing ? powered.ComboTier : 0;
            float auraFraming = sweepTier >= 50 ? 1f : sweepTier >= 10 ? .60f : 0f;
            float flameFraming = auraFraming;
            sweepArm *= 1f + 1.95f * auraFraming + .48f * flameFraming;
            if (sweepTier == 50)
            {
                float sweepOrbit = Mathf.SmoothStep(81f, -81f, powered.StrokeTime / powered.ActiveDuration);
                var activePile = HaystackDirector.ActiveLocalDirector;
                Vector3 outward = activePile
                    ? Vector3.ProjectOnPlane(player.transform.position - activePile.DomeCenterWorld, Vector3.up).normalized : -yaw;
                if (outward.sqrMagnitude < .01f) outward = -yaw;
                float horizontalReach = Vector3.ProjectOnPlane(sweepArm, Vector3.up).magnitude;
                sweepArm = Quaternion.AngleAxis(sweepOrbit, Vector3.up) * outward * horizontalReach
                    + Vector3.up * sweepArm.y;
            }
            arm = Vector3.Lerp(arm, sweepArm, sweepBlend);
            var rover = RecoveryViewerGiftActor.DrivenRover; bool tankView=rover && rover.GetComponent<RecoveryTankGun>();
            if (rover)
            {
                anchor = rover.transform.position + Vector3.up * (1.15f * rover.TankSizeFactor);
                float cameraPitch = tankView ? 12f + (rover.OrbitPitch - 6f) * .5f : rover.OrbitPitch;
                arm = Quaternion.Euler(cameraPitch,rover.transform.eulerAngles.y + rover.OrbitYaw,0f) * (Vector3.back * (tankView ? Mathf.Max(13.2f, 2.5f * rover.TankSizeFactor + 8f) : 5.4f));
            }
            Transform blower = RecoveryHayBlower.CameraTarget;
            bool toolShot=!rover && (blower || RecoveryHayVacuum.CameraTarget || RecoveryHarvestGift.Burning.Count>0);
            if(toolShot)arm=-yaw*3.5f+Vector3.Cross(Vector3.up,yaw)*2.65f+Vector3.up*2.35f;
            float overhead=!rover && !toolShot && !player.IsRagdollActive
                ? Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.55f,1f,-view.forward.y))*(1f-sweepBlend) : 0f;
            arm=Vector3.Slerp(arm,Vector3.up*arm.magnitude,overhead);
            float distance = arm.magnitude;
            Vector3 direction = arm / distance;
            bool useHaySurface = sweepBlend <= 0f || (!rover && !toolShot && farm && farm.PhysicsHay != null);
            int count = Physics.SphereCastNonAlloc(anchor, .18f, direction, obstacles, distance,
                CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = obstacles[i];
                if ((useHaySurface && (hit.collider.GetComponentInParent<PhysicsHayCollider>() || hit.collider.GetComponentInParent<HayExcavationCollider>())) || hit.collider.transform.IsChildOf(player.transform) || (blower && hit.collider.transform.IsChildOf(blower)) || (rover && hit.collider.transform.IsChildOf(rover.transform)) || hit.collider.GetComponentInParent<RecoveryCageVisual>() || hit.collider.GetComponentInParent<HayPiecePickup>() || IsPigCameraCollider(hit.collider))
                    continue;
                distance = Mathf.Min(distance, Mathf.Max(0f, hit.distance - .18f));
            }
            float wantedLift = 1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.35f,1.8f,distance));
            obstructionLift = Mathf.MoveTowards(obstructionLift,wantedLift,Time.unscaledDeltaTime*3f);

            cameraDistance = cameraDistance <= 0f ? distance :
                Mathf.Min(distance, Mathf.MoveTowards(cameraDistance, distance, Time.unscaledDeltaTime * (5f + 20f * auraFraming)));
            Vector3 eye = anchor + direction * cameraDistance + Vector3.up * (2.6f*obstructionLift);
            if(celestialView && view.forward.y<.04f) celestialView=false;
            Vector3 focus = gameplayPose.position + view.forward * (celestialView?45f:2.7f);
            focus = Vector3.Lerp(focus,eye+view.forward*45f,lookUp);
            focus = Vector3.Lerp(focus, anchor + Vector3.up * (.45f + 6.1f * auraFraming + 2.7f * flameFraming) + yaw * .45f, sweepBlend);

            var field=HaystackDirector.ActiveLocalDirector;
            float surface=field ? field.GiftHaySurfaceY(player.transform.position) : float.NegativeInfinity;
            float cover=surface-player.transform.position.y;
            float desired=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.3f,1.6f,cover));
            hayViewBlend=Mathf.MoveTowards(hayViewBlend,desired,Time.unscaledDeltaTime*2f);
            if(toolShot)focus=anchor+yaw*1.0f;
            if (hayViewBlend>0f && !rover && !toolShot)
            {
                var raised=anchor-yaw*3.6f+Vector3.up*2.15f;
                eye=Vector3.Lerp(eye,raised,hayViewBlend*(1f-overhead));
                focus=Vector3.Lerp(focus,anchor+yaw*.55f,hayViewBlend);
            }
            focus=Vector3.Lerp(focus,anchor,overhead);
            var cage = RecoveryCageVisual.Current;
            bool nearCage = cage && cage.gameObject.activeInHierarchy && (cage.FrameBounds.center-anchor).sqrMagnitude < 16f;
            var risingCage=CageAdDisplay.Departing;
            if (risingCage || RecoveryLicensedCage.Remaining > 0f)
            {
                Bounds frame = risingCage ? risingCage.Framing : nearCage ? cage.ShotBounds : new Bounds(anchor, new Vector3(2.8f,3f,2.8f));
                Vector3 playerEye=eye,playerFocus=focus;
                // Keep the player as the vertical reference even while the cage is in the air.
                focus = anchor+Vector3.up*(Mathf.Clamp(frame.center.y-anchor.y,0f,1.15f) + (RecoveryLicensedCage.AdAvailable ? 1.05f : 0f));
                float radius = Mathf.Max(Mathf.Max(frame.extents.x, frame.extents.z) * 1.65f + 3.3f, frame.extents.y * 2.9f);
                var jailAd = risingCage ? risingCage : nearCage ? cage.AdDisplay : null;
                if (jailAd)
                {
                    // Keep the ad between the record banners above and the jail timer below.
                    focus = jailAd.FramingPoint;
                    Vector2 size = jailAd.ScreenSize;
                    float viewHeight = Mathf.Max(size.y / .25f, size.x / (.34f * camera.aspect));
                    radius = Mathf.Max(radius, .5f * viewHeight / Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f));
                }
                if (jailLookFrame < 0)
                {
                    Vector3 side = risingCage ? risingCage.CameraSide : nearCage ? cage.transform.TransformDirection(new Vector3(.72f, 0, 1).normalized) : -yaw;
                    jailYaw = Mathf.Atan2(-side.x, -side.z) * Mathf.Rad2Deg;
                    jailPitch = Mathf.Atan2(1.25f, radius) * Mathf.Rad2Deg;
                }
                if (jailLookFrame != Time.frameCount)
                {
                    Vector2 delta = player.ReadOwnerRagdollLookDeltaDegrees();
                    jailYaw = Mathf.Repeat(jailYaw + delta.x, 360f);
                    jailPitch = Mathf.Clamp(jailPitch + delta.y, -65f, 85f);
                    jailLookFrame = Time.frameCount;
                }
                eye = focus + Quaternion.Euler(jailPitch, jailYaw, 0f) * Vector3.back * radius;
                if (TerrainSandService.TryGetTerrainHeight(eye,out float floor)) eye.y = Mathf.Max(eye.y,floor+1.25f);
                if(risingCage){
                    float t=risingCage.ReturnToPlayer;
                    eye=Vector3.Lerp(eye,playerEye,t);
                    focus=Vector3.Lerp(focus,playerFocus,t);
                }
            }
            else jailLookFrame = -1;
            if (rover)
            {
                // Keep the driver and vehicle in view even when digging into a steep wall.
                eye = anchor + arm + (tankView ? Vector3.up*(5.4f + .8f * (rover.TankSizeFactor-1f)) : Vector3.zero);
                if (TerrainSandService.TryGetTerrainHeight(eye,out float floor))
                    eye.y = Mathf.Max(eye.y,floor + 1.1f);
                if (farm && farm.PhysicsHay != null && farm.PhysicsHay.SurfaceHeight(anchor)<anchor.y+2f)
                    eye.y = Mathf.Max(eye.y, floor + farm.PhysicsHay.HayDepth(eye) + 1.1f);
                focus = anchor + rover.transform.forward * .55f - (tankView ? Vector3.up * .35f : Vector3.zero);
            }
            focus = Vector3.Lerp(focus, anchor + Vector3.up*.48f + yaw*.12f, sweepBlend);
            var mouth=RiftMouth.Current;
            if(mouth && mouth.FramingPortal && farm && !rover && !nearCage && !player.IsRagdollActive){
                var center=farm.DomeCenterWorld;
                Vector3 outwards=Vector3.ProjectOnPlane(anchor-center,Vector3.up).normalized;
                Vector3 wide=anchor-yaw*(farm.DomeRadius*1.7f)+Vector3.up*(farm.DomeHeight*.45f+3);
                float mix=mouth.Wide*(1-.94f*mouth.MoleCloseup);
                eye=Vector3.Lerp(eye,wide,mix);
                focus=Vector3.Lerp(focus,Vector3.Lerp(anchor+yaw*18,mouth.transform.position,.57f)+Vector3.Cross(Vector3.up,yaw)*farm.DomeRadius*.46f,mix);
                if(mouth.BelchCloseup>0){
                    var target=mouth.BelchFocus;
                    var belchDirection=outwards.sqrMagnitude>.01f?outwards:-yaw;
                    var closeEye=target+belchDirection*(mouth.ApertureRadius*2.35f)+Vector3.up*2;
                    eye=Vector3.Lerp(eye,closeEye,mouth.BelchCloseup);
                    focus=Vector3.Lerp(focus,target,mouth.BelchCloseup);
                }
                if(mouth.FilmBlend>0){
                    Vector3 portal=mouth.transform.position;
                    Vector3 filmEye=portal+outwards*(mouth.ApertureRadius*3.4f)-Vector3.up*(mouth.ApertureRadius*.95f);
                    eye=Vector3.Lerp(eye,filmEye,mouth.FilmBlend);
                    focus=Vector3.Lerp(focus,portal-Vector3.up*(mouth.ApertureRadius*.72f),mouth.FilmBlend);
                }
            }
            if(mouth && !rover && !nearCage){eye+=(eye-focus).normalized*(mouth.Strength*2.5f);eye+=Vector3.up*(mouth.Impact*.13f*Mathf.Sin(Time.unscaledTime*90));}
            bool slingView=RecoverySling.Controls(player) && !rover && !nearCage && !risingCage && !mouth && sweepBlend<=0f;
            if (player.IsRagdollActive) focus = anchor;
            Transform aircraft = RecoveryAirdropTrail.ArrivalTarget ? RecoveryAirdropTrail.ArrivalTarget : null;
            if (aircraft && aircraft != lastAircraft)
            {
                lastAircraft=aircraft; celestialView=true; aircraftIntro=Time.unscaledTime; player.FaceFarmMark(aircraft.position);
            }
            if (!aircraft) lastAircraft=null;
            float flightAge = Time.unscaledTime-aircraftIntro;
            if (aircraft && flightAge < 4.4f)
            {
                player.FaceFarmMark(aircraft.position);
                Vector3 side = aircraft.right * (Vector3.Dot(anchor-aircraft.position,aircraft.right)>=0 ? 1f : -1f);
                Vector3 closeEye = aircraft.position + (side + aircraft.forward*.48f + Vector3.up*.24f).normalized
                    * (.56f * RecoveryAirdropTrail.ArrivalRadius) / Mathf.Sin(camera.fieldOfView*.40f*Mathf.Deg2Rad);
                eye = Vector3.Lerp(closeEye,eye,Mathf.SmoothStep(0,1,(flightAge-.5f)/2.7f));
                focus = Vector3.Lerp(aircraft.position,focus,Mathf.SmoothStep(0,1,(flightAge-3.3f)/1.1f));
            }
            reframedCamera = camera;
            player.SetBroadcastBodyVisible(true);
            bool showTruck = false;
            if (arrivingCourier && player.AcceptGameplayInput && !player.IsRagdollActive &&
                !rover && !risingCage && RecoveryLicensedCage.Remaining <= 0f &&
                !(mouth && mouth.Shot > 0f) && !(aircraft && flightAge < 4.4f))
            {
                Vector3 target = arrivingCourier.position + Vector3.up;
                if (courierFocusStart < 0f)
                {
                    courierFocusStart = Time.unscaledTime;
                }
                float elapsed = Time.unscaledTime - courierFocusStart;
                float hold = framingTruck ? 3f : .7f;
                showTruck = framingTruck && elapsed < hold + .5f;
                if (!framingTruck) focus = Vector3.Lerp(target, focus, Mathf.SmoothStep(0f, 1f, (elapsed - hold) / .5f));
                if (elapsed >= hold + .5f) arrivingCourier = null;
            }
            var sweep = player.GetComponent<RecoveryRapidSweep>();
            if (pull <= .005f && farm && !RecoveryViewerGiftActor.DrivenRover && !(sweep && sweep.Playing) &&
                farm.GetEquippedTool(player.OwnerClientId) == HayTool.Hands) activeRagdoll?.ApplyVisual();
            float shake = !rover && !aircraft && !nearCage && !player.IsRagdollActive ? HayPullFeel.BroadcastShake(camera) : 0f;
            Vector3 cameraUp=Vector3.Slerp(Vector3.up,yaw,overhead);
            Quaternion orientation=Quaternion.LookRotation(focus-eye,cameraUp)*Quaternion.Euler(shake*.38f,shake,0f);
            // Keep the high chase position, but frame the ground below the central HUD.
            if (tankView) orientation *= Quaternion.Euler(-12f, 0f, 0f);
            if (player.IsRagdollActive && (player.TornadoCaptured || stormHolding))
            {
                if (!stormHolding)
                {
                    Vector3 angles = (hasPlayerShot ? lastPlayerShot.rotation : orientation).eulerAngles;
                    stormYaw = angles.y;
                    stormPitch = Mathf.DeltaAngle(0f, angles.x);
                    stormRadius = Mathf.Clamp(arm.magnitude, 2.5f, 5f);
                    stormHolding = true;
                    stormReturnAt = -1f;
                }
                if (stormLookFrame != Time.frameCount)
                {
                    stormLookFrame = Time.frameCount;
                    Vector2 delta = player.ReadOwnerRagdollLookDeltaDegrees();
                    stormYaw = Mathf.Repeat(stormYaw + delta.x, 360f);
                    stormPitch = Mathf.Clamp(stormPitch + delta.y, -89.9f, 89.9f);
                }
                orientation = Quaternion.Euler(stormPitch, stormYaw, 0f);
                Vector3 back = orientation * Vector3.back;
                float radius = stormRadius;
                int hits = Physics.SphereCastNonAlloc(anchor, .18f, back, obstacles, radius,
                    CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore);
                for (int i = 0; i < hits; i++)
                {
                    var hit = obstacles[i];
                    if (!hit.collider.transform.IsChildOf(player.transform) && !hit.collider.GetComponentInParent<HayPiecePickup>())
                        radius = Mathf.Min(radius, Mathf.Max(.2f, hit.distance - .1f));
                }
                eye = anchor + back * radius;
                stormShot = new Pose(eye, orientation);
            }
            else
            {
                if(stormHolding){stormHolding=false;stormReturnAt=Time.unscaledTime;}
                if(stormReturnAt>=0f)
                {
                    float t=Mathf.SmoothStep(0f,1f,(Time.unscaledTime-stormReturnAt)/.6f);
                    eye=Vector3.Lerp(stormShot.position,eye,t);
                    orientation=Quaternion.Slerp(stormShot.rotation,orientation,t);
                    if(t>=1f)stormReturnAt=-1f;
                }
                lastPlayerShot=new Pose(eye,orientation);
                hasPlayerShot=true;
            }
            float drivingWide = Mathf.Max(sweepBlend, RecoveryViewerGiftActor.Boosting ? 1f : 0f);
            if (farm && LocalPauseSettingsService.Instance?.EffectiveSettings?.reducedMotion != true) drivingWide = Mathf.Max(drivingWide, farm.KatanaWideBlend * .625f);
            if (tankView || drivingWide > 0f)
            {
                float normalFov = camera.fieldOfView;
                originalSweepFov = normalFov;
                float wideFov = Mathf.Max(normalFov, Mathf.Min(108f, normalFov + 24f));
                camera.fieldOfView = tankView ? 88f + 20f*SahurImpactFeedback.TankLens : Mathf.Lerp(normalFov, wideFov, drivingWide);
            }
            if(slingView && !arrivingCourier && !(aircraft && flightAge<4.4f) && spotlightStarted<0f){RecoverySling.GetShot(out eye,out focus);view.SetPositionAndRotation(eye,Quaternion.LookRotation(focus-eye,Vector3.up));return;}var impactOffset=SahurImpactFeedback.BroadcastShake;
            var settings=LocalPauseSettingsService.Instance?.EffectiveSettings;
            if(settings==null || settings.screenShake && !settings.reducedMotion)
                orientation*=Quaternion.Euler(-impactOffset.y*.09f,impactOffset.x*.09f,0);
            if (engravingReturnEnd > 0f)
            {
                float t = 1f - (engravingReturnEnd - Time.unscaledTime) / EngravingReturnDuration;
                if (t >= 1f) engravingReturnEnd = -1f;
                else
                {
                    float blend = Mathf.SmoothStep(0f, 1f, t);
                    eye = Vector3.Lerp(engravingPose.position, eye, blend);
                    orientation = Quaternion.Slerp(engravingPose.rotation, orientation, blend);
                }
            }
            BlendSpotlightReturn(camera, ref eye, ref orientation);
            Vector3 subject = rover ? anchor : player.transform.position + Vector3.up * 1.05f;
            var outerHeap=farm ? farm.PhysicsHay : null;
            Vector3 orbit = eye - subject;
            float orbitRadius = orbit.magnitude;
            float targetLift = 0f;
            Vector3 horizontal = Vector3.ProjectOnPlane(orbit, Vector3.up).normalized;
            float pitch = Mathf.Asin(Mathf.Clamp(orbit.y / Mathf.Max(.001f,orbitRadius),-1f,1f));
            bool follow = outerHeap != null && orbitRadius > .25f && orbitRadius < 15f && horizontal.sqrMagnitude > .5f;
            if (follow)
            {
                // Short probes to either side begin the lift before the orbit meets a slope.
                for (int side=-1;side<=1;side++){
                    Vector3 probe = subject + Quaternion.AngleAxis(side*9f,Vector3.up)*orbit;
                    if (!outerHeap.TryCellAt(probe,out _,out _)) continue;
                    float overlap = outerHeap.SurfaceHeight(probe) + camera.nearClipPlane + .35f - probe.y;
                    if (overlap <= 0f) continue;
                    float raisedPitch = Mathf.Asin(Mathf.Clamp((orbit.y+overlap)/orbitRadius,-1f,.985f));
                    targetLift = Mathf.Max(targetLift,raisedPitch-pitch);
                }
            }
            if(hayOrbitFrame!=Time.frameCount){
                if(hayOrbitFrame < Time.frameCount-1){hayOrbitLift=0f;hayOrbitVelocity=0f;}
                hayOrbitFrame=Time.frameCount;
                hayOrbitLift=Mathf.SmoothDamp(hayOrbitLift,targetLift,ref hayOrbitVelocity,
                    targetLift>hayOrbitLift?.12f:.26f,3f,Mathf.Min(Time.unscaledDeltaTime,.04f));
            }
            if(follow && hayOrbitLift>.0001f){
                float raised=Mathf.Min(Mathf.PI*.5f,pitch+hayOrbitLift);
                Vector3 lifted=orbitRadius*(horizontal*Mathf.Cos(raised)+Vector3.up*Mathf.Sin(raised));
                orientation=Quaternion.FromToRotation(-orbit,-lifted)*orientation;
                eye=subject+lifted;
            }
            if (outerHeap != null)
            {
                if (sweepBlend > 0f && !rover && !toolShot && !nearCage && !aircraft && !player.IsRagdollActive)
                {
                    // Keep the sightline above the hay banks as the sweep camera orbits.
                    Vector3 target = anchor + Vector3.up * .48f;
                    Vector3 sightStart = target + Vector3.up * HayCameraLift(outerHeap, target);
                    Vector3 horizontalArm = Vector3.ProjectOnPlane(eye - target, Vector3.up);
                    int steps = Mathf.Max(1, Mathf.CeilToInt(horizontalArm.magnitude / .25f));
                    float lift = 0f;
                    for (int step = 1; step <= steps; step++)
                    {
                        float fraction = step / (float)steps;
                        Vector3 sample = Vector3.Lerp(sightStart, eye, fraction);
                        lift = Mathf.Max(lift, HayCameraLift(outerHeap, sample) / fraction);
                    }
                    Vector3 previousEye = eye;
                    if (lift > horizontalArm.magnitude && horizontalArm.sqrMagnitude > .01f)
                        eye = new Vector3(target.x, Mathf.Max(eye.y, sightStart.y + horizontalArm.magnitude), target.z);
                    else
                        eye.y += lift;
                    if (eye != previousEye && (target - previousEye).sqrMagnitude > .001f && (target - eye).sqrMagnitude > .001f)
                        orientation = Quaternion.FromToRotation(target - previousEye, target - eye) * orientation;
                }
            }

            // The delivery route points into the pile. Cut to its outer side after
            // player orbit corrections so neither the shot nor its return crosses the hay.
            if (showTruck)
            {
                Vector3 aim = arrivingCourier.position + Vector3.up * 2.2f;
                float halfAngle = camera.fieldOfView * .5f * Mathf.Deg2Rad;
                float truckDistance = Mathf.Max(9f, 6f / (Mathf.Tan(halfAngle) * Mathf.Min(camera.aspect, 1.35f)));
                eye = aim + (arrivingCourier.right - arrivingCourier.forward * .55f + Vector3.up * .42f).normalized * truckDistance;
                if (outerHeap != null)
                {
                    for (int i = 1; i <= 24; i++)
                    {
                        float t = i / 24f;
                        eye.y += Mathf.Max(0f, HayCameraLift(outerHeap, Vector3.Lerp(aim, eye, t))) / t;
                    }
                }
                orientation = Quaternion.LookRotation(aim - eye, Vector3.up);
            }

            if (outerHeap != null)
            {
                // Keep the whole near plane clear even while the smooth orbit lift catches up.
                float near = camera.nearClipPlane;
                float halfHeight = near * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f);
                Vector3 right = orientation * Vector3.right * (halfHeight * camera.aspect);
                Vector3 up = orientation * Vector3.up * halfHeight;
                Vector3 center = eye + orientation * Vector3.forward * near;
                float clearance = HayCameraLift(outerHeap, eye);
                for (int row = -1; row <= 1; row++)
                {
                    for (int column = -1; column <= 1; column++)
                        clearance = Mathf.Max(clearance, HayCameraLift(outerHeap, center + row * up + column * right));
                }
                eye.y += clearance;
            }
            if (!showTruck && follow && !rover && !toolShot && !aircraft && !player.IsRagdollActive)
                global::BuriedCottage.FrameInterior(player.transform.position,ref eye,ref orientation);
            // Tool framing, orbit smoothing and hay clearance can all move the eye
            // after the initial obstruction cast. Check the final arm against the exhibit.
            if (!showTruck && !aircraft && field && field.TryGetComponent<global::RecoveryBlindbox>(out var blindbox) && blindbox.Exhibit)
            {
                Vector3 finalArm = eye - anchor;
                float length = finalArm.magnitude;
                if (length > .01f)
                {
                    float near = camera.nearClipPlane;
                    float halfHeight = near * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f);
                    float nearRadius = Mathf.Sqrt(near * near + halfHeight * halfHeight *
                        (1f + camera.aspect * camera.aspect));
                    Vector3 directionToEye = finalArm / length;
                    int hitCount = Physics.SphereCastNonAlloc(anchor, Mathf.Max(.12f, nearRadius),
                        directionToEye, obstacles, length, 1 << 0, QueryTriggerInteraction.Ignore);
                    float safeLength = length;
                    for (int i = 0; i < hitCount; i++)
                    {
                        var hit = obstacles[i];
                        if (hit.collider.transform.IsChildOf(blindbox.Exhibit))
                            safeLength = Mathf.Min(safeLength, Mathf.Max(0f, hit.distance - .07f));
                    }
                    eye = anchor + directionToEye * safeLength;
                }
            }
            #if UNITY_EDITOR
            if(player.TryGetComponent<KayKnightTrial>(out var knightFollow) && spotlightStarted<0f && !slingView)
                eye+=orientation*knightFollow.CameraMotion;
#endif
            view.SetPositionAndRotation(eye,orientation);
            RecoveryViewerGifts.CaptureBroadcast(camera);
            SahurImpactFeedback.Capture(camera);
            HayPullFeel.CaptureBroadcastProjection(camera);
            RecoveryNeedleZone.CaptureBroadcastCamera(camera);
        }

        private static float HayCameraLift(HayHeightfield heap, Vector3 point)
        {
            return heap.HayDepth(point) > .01f
                ? Mathf.Max(0f, heap.SurfaceHeight(point) + .22f - point.y)
                : 0f;
        }

        private void PosePullHands(Camera camera, Vector3 pullPoint)
        {
            if (!pullAnimator)
            {
                pullAnimator = System.Array.Find(GetComponentsInChildren<Animator>(true), a => a.isHuman);
                foreach (var renderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (!renderer.sharedMesh || renderer.sharedMesh.name != "Original replacement streamer Grabby Mole") continue;
                    pullSkin = renderer;
                    pullSkinBones = renderer.bones;
                    pullCurlIndices[0] = renderer.sharedMesh.GetBlendShapeIndex("Left hay rake");
                    pullCurlIndices[1] = renderer.sharedMesh.GetBlendShapeIndex("Right hay rake");
                    break;
                }
            }
            if (!pullAnimator) return;
            for (int i = 0; i < pullHands.Length; i++)
            {
                bool left = i == 0;
                HayPullFeel.ArmPose(camera, left, out Vector3 offset, out float size, out float roll);
                if (size <= 1f) continue;
                Transform hand = PullVisualBone(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                Transform upper = PullVisualBone(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                Transform forearm = PullVisualBone(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                if (!hand || !upper || !forearm) continue;
                Vector3 shoulder = upper.position;
                Vector3 elbow = forearm.position;
                Vector3 wrist = hand.position;
                float upperLength = Vector3.Distance(shoulder, elbow);
                float forearmLength = Vector3.Distance(elbow, wrist);
                if (upperLength < .01f || forearmLength < .01f) continue;
                pullHands[i] = hand;
                pullScales[i] = hand.localScale;
                pullRotations[i] = hand.localRotation;
                pullUpperArms[i] = upper;
                pullForearms[i] = forearm;
                pullUpperRotations[i] = upper.localRotation;
                pullForearmRotations[i] = forearm.localRotation;
                pullForearmPositions[i] = forearm.localPosition;
                pullWristPositions[i] = hand.localPosition;

                float side = left ? -1f : 1f;
                float weight = Mathf.Clamp01((size - 1f) / .80f);
                Vector3 up = transform.up;
                Vector3 outward = transform.right * side;
                Vector3 towardHay = (pullPoint - shoulder).normalized;
                float stretch = 1f + .28f * weight;
                upperLength *= stretch;
                forearmLength *= stretch;
                forearm.localPosition *= stretch;
                hand.localPosition *= stretch;
                Vector3 reach = shoulder + towardHay * ((upperLength + forearmLength) * .90f + offset.z * .68f);
                Vector3 surfaceTangent = Vector3.Cross(up, towardHay).normalized;
                if (Vector3.Dot(surfaceTangent, outward) < 0f) surfaceTangent = -surfaceTangent;
                reach += surfaceTangent * (.13f + Mathf.Abs(offset.x) * 1.7f);
                Vector3 delta = Vector3.Lerp(wrist, reach, Mathf.Sqrt(weight)) - shoulder;
                Vector3 axis = delta.sqrMagnitude > .0001f ? delta.normalized : towardHay;
                float distance = Mathf.Clamp(delta.magnitude, Mathf.Abs(upperLength - forearmLength) + .001f,
                    upperLength + forearmLength - .001f);
                float along = (upperLength * upperLength - forearmLength * forearmLength + distance * distance) / (2f * distance);
                float bend = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
                Vector3 elbowSide = Vector3.ProjectOnPlane(outward - up * .38f, axis).normalized;
                Vector3 elbowGoal = shoulder + axis * along + elbowSide * bend;
                upper.rotation = Quaternion.FromToRotation(elbow - shoulder, elbowGoal - shoulder) * upper.rotation;
                Vector3 wristGoal = shoulder + axis * distance;
                forearm.rotation = Quaternion.FromToRotation(hand.position - forearm.position, wristGoal - forearm.position) * forearm.rotation;
                hand.localScale *= 1f + weight * .92f;
                hand.rotation = Quaternion.AngleAxis(roll, transform.right) * hand.rotation;
                int curl = pullCurlIndices[i];
                if (pullSkin && curl >= 0)
                {
                    pullPreviousCurl[i] = pullSkin.GetBlendShapeWeight(curl);
                    pullSkin.SetBlendShapeWeight(curl, Mathf.Clamp01(roll / 46f) * 100f);
                }
            }
        }

        private Transform PullVisualBone(HumanBodyBones role)
        {
            Transform bone = pullAnimator.GetBoneTransform(role);
            if (!bone || pullSkinBones == null) return bone;
            foreach (Transform skinBone in pullSkinBones)
                if (skinBone && skinBone.name == bone.name) return skinBone;
            return bone;
        }

        private void EndCamera(ScriptableRenderContext context, Camera camera)
        {
            RecoverySling.CaptureAimProjection(camera);
            var farm = HaystackDirector.ActiveLocalDirector;
            if (player && camera == player.ViewCamera && camera != filmCamera && farm && !farm.IsFarmOpeningPlaying)
            {
                lastRenderedFarm = farm;
                EnemyImpactFeedback.ViewProjection=camera.projectionMatrix*camera.worldToCameraMatrix;
#if UNITY_EDITOR
                if(EquipmentFieldTrial.Armed(player)&&!EquipmentFieldTrial.SideReview)
                    EquipmentFieldTrial.RecordCrosshair(camera);
#endif
                lastFarmViewPose = new Pose(camera.transform.position, camera.transform.rotation);
                lastFarmViewFov = camera.fieldOfView;
                lastFarmViewShowsPlayer = camera == reframedCamera;
            }
            if (player && camera == player.ViewCamera && farm && farm.WaitingForMoleReveal) {
                if (!stungMole) stungMole = GetComponentInChildren<NativeMolePlayer>();
                if (stungMole && !stungMole.WearingSamurai) farm.RenderedMoleReveal();
            }
            if (camera == filmCamera) RestoreFilmMask();
            if (camera == reframedCamera) RestoreCamera();
        }

        private void RestoreCamera()
        {
            if (!reframedCamera) return;
            HayPullFeel.EndBroadcastProjection(reframedCamera);
            reframedCamera.transform.SetPositionAndRotation(gameplayPose.position, gameplayPose.rotation);
            if (spotlightNear.HasValue) {
                reframedCamera.nearClipPlane = spotlightNear.Value;
                spotlightNear = null;
            }
            Shader.SetGlobalVector(HayWindow, Vector4.zero);
            if (originalSweepFov.HasValue)
            {
                reframedCamera.fieldOfView = originalSweepFov.Value;
                originalSweepFov = null;
            }
            if (groundEngravingCameraMask.HasValue)
            {
                reframedCamera.cullingMask = groundEngravingCameraMask.Value;
                groundEngravingCameraMask = null;
            }
            reframedCamera = null;
            activeRagdoll?.RestoreVisual();
            if (player) player.SetBroadcastBodyVisible(false);
        }

        private void RestorePullHands()
        {
            for (int i = 0; i < pullHands.Length; i++)
            {
                Transform hand = pullHands[i];
                if (!hand) continue;
                pullUpperArms[i].localRotation = pullUpperRotations[i];
                pullForearms[i].localRotation = pullForearmRotations[i];
                pullForearms[i].localPosition = pullForearmPositions[i];
                hand.localPosition = pullWristPositions[i];
                hand.localScale = pullScales[i];
                hand.localRotation = pullRotations[i];
                if (pullSkin && pullCurlIndices[i] >= 0)
                    pullSkin.SetBlendShapeWeight(pullCurlIndices[i], pullPreviousCurl[i]);
                pullHands[i] = null;
            }
        }
    }
}

namespace NeedleInAHaystack
{
    internal sealed class BeeHeadBurst : MonoBehaviour
    {
        static Mesh art;
        float started,radius;
        Transform anchor;
        Vector3 localContact;
        internal static void Play(Vector3 center,float radius,Transform anchor=null,int renderLayer=-1){
            var obj=new GameObject("Bee head comic burst");
            if (renderLayer >= 0) obj.layer = renderLayer;
            obj.transform.position=center;
            if(!art)art=BuildBurst();
            obj.AddComponent<MeshFilter>().sharedMesh=art;
            var renderer=obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=GiftCastArt.Ink;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            var burst=obj.AddComponent<BeeHeadBurst>();
            burst.started=Time.time;burst.radius=radius;
            burst.anchor=anchor;
            if(anchor) burst.localContact=anchor.InverseTransformPoint(center);
            obj.transform.localScale=Vector3.one*radius;
        }
        static Mesh BuildBurst(){
            const int points=30;
            var vertices=new Vector3[(points+1)*3];
            var colors=new Color[vertices.Length];var triangles=new int[points*9];
            for(int layer=0;layer<3;layer++){
                int center=layer*(points+1);
                float size=layer==0?1:layer==1?.89f:.64f;
                Color tint=layer==0?new Color(.19f,.09f,.06f):layer==1?new Color(1,.55f,.04f):new Color(1,1,.80f);
                vertices[center]=Vector3.back*(.012f*layer);colors[center]=tint;
                for(int i=0;i<points;i++){
                    float a=i*2*Mathf.PI/points;
                    float r=size*(i%2==0?.97f+.13f*Mathf.Sin(i*5f):.65f);
                    vertices[center+i+1]=vertices[center]+new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*r;
                    colors[center+i+1]=tint;
                    int k=(layer*points+i)*3;
                    triangles[k]=center;triangles[k+1]=center+1+(i+1)%points;triangles[k+2]=center+1+i;
                }
            }
            var mesh=new Mesh{name="Bee burst",vertices=vertices,colors=colors,triangles=triangles};mesh.RecalculateBounds();return mesh;
        }
        void OnEnable()=>RenderPipelineManager.beginCameraRendering+=FaceCamera;
        void OnDisable()=>RenderPipelineManager.beginCameraRendering-=FaceCamera;
        void FaceCamera(ScriptableRenderContext ctx,Camera cam){
            if(anchor) transform.position=anchor.TransformPoint(localContact);
            transform.rotation=cam.transform.rotation;
        }
        void Update(){
            float age=Time.time-started;
            if(age>=.34f){Destroy(gameObject);return;}
            float scale=(1+.18f*Mathf.Sin(Mathf.PI*Mathf.Clamp01(age/.16f)))*
                (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.15f,.34f,age)));
            transform.localScale=Vector3.one*(radius*scale);
        }
    }
}


