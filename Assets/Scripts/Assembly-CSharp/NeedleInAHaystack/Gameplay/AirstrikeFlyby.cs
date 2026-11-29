using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class AirstrikeFlyby : MonoBehaviour
	{
		internal struct Route
		{
			public Vector3 Center;

			public Vector3 Forward;

			public float Radius;

			public float Height;

			public double StartedAt;

			public double FinalDropAt;
			public bool ShortApproach;

		}

		internal const string PlaneResourcePath = "FullGameTools/Airstrike Plane Visual";

		internal const float StaleTrackingSeconds = 1.5f;

		private const int StaleTrackingFrames = 3;

		private const double SameStrikeSeconds = 5.0;

		private static readonly Dictionary<uint, AirstrikeFlyby> byStrike = new Dictionary<uint, AirstrikeFlyby>();

		private uint key;

		private UnityEngine.Object owner;

		private Route route;

		private bool tracked = true;

		private double lastTrackedAt;

		private int lastTrackedFrame;

		private double clock = double.NegativeInfinity;

		private double releasedAt = -1.0;

		private double departAt = -1.0;

		private float presentationAtRelease;

		private float departFrom;

		private float presentation = float.NegativeInfinity;

		private bool collidersOn = true;

		private bool finished;

		internal MeshFilter[] HullMeshes { get; private set; }
        private Renderer[] planeRenderers = Array.Empty<Renderer>();

		private Collider[] planeColliders = Array.Empty<Collider>();

		private AirstrikeEngineEffects engines;

		private LineRenderer warpFlash;

		private Material warpMaterial;

		internal bool Visible { get; private set; }

		internal bool Departing => departAt >= 0.0;

		internal bool Finished => finished;

		internal float PresentationElapsed => presentation;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			byStrike.Clear();
		}

		internal static AirstrikeFlyby Track(AirstrikeFlyby current, UnityEngine.Object owner, uint key, Route route, double now)
		{
			if (!float.IsFinite(route.Forward.sqrMagnitude) || route.Forward.sqrMagnitude < 0.0001f)
			{
				route.Forward = Vector3.forward;
			}
			route.Forward = route.Forward.normalized;
			AirstrikeFlyby airstrikeFlyby = ((current != null && !current.finished && current.owner == owner) ? current : null);
			if (airstrikeFlyby == null && byStrike.TryGetValue(key, out var value) && value != null && !value.finished && value.owner == null && Math.Abs(value.route.StartedAt - route.StartedAt) <= 5.0)
			{
				airstrikeFlyby = value;
			}
			bool flag = false;
			if (airstrikeFlyby == null)
			{
				airstrikeFlyby = Create(key);
				if (airstrikeFlyby == null)
				{
					return null;
				}
				flag = true;
			}
			airstrikeFlyby.owner = owner;
			airstrikeFlyby.route = route;
			airstrikeFlyby.lastTrackedAt = now;
			airstrikeFlyby.lastTrackedFrame = Time.frameCount;
			if (!airstrikeFlyby.tracked || airstrikeFlyby.Departing)
			{
				airstrikeFlyby.tracked = true;
				airstrikeFlyby.releasedAt = -1.0;
				airstrikeFlyby.departAt = -1.0;
			}
			if (flag)
			{
				airstrikeFlyby.Tick(now);
			}
			return airstrikeFlyby;
		}

		internal void Release(UnityEngine.Object caller, bool leaveNow)
		{
			if (finished || caller != owner)
			{
				return;
			}
			owner = null;
			if (Departing)
			{
				return;
			}
			if (leaveNow)
			{
				if (!Visible)
				{
					Finish();
					return;
				}
				tracked = false;
				departFrom = presentation;
				departAt = clock;
				engines?.SetRunning(value: false);
			}
			else if (tracked)
			{
				Untrack(clock);
			}
		}

		internal static bool IsPlaneCollider(Collider collider)
		{
			if (collider == null)
			{
				return false;
			}
			Rigidbody attachedRigidbody = collider.attachedRigidbody;
			if (!(attachedRigidbody != null))
			{
				return collider.GetComponentInParent<AirstrikeFlyby>() != null;
			}
			AirstrikeFlyby component;
			return attachedRigidbody.TryGetComponent<AirstrikeFlyby>(out component);
		}

		private void LateUpdate()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton == null || !singleton.IsListening)
			{
				Finish();
			}
			else
			{
				Tick(singleton.ServerTime.Time);
			}
		}

		internal void Tick(double now)
		{
			if (finished)
			{
				return;
			}
			if (now < clock)
			{
				now = clock;
			}
			clock = now;
			if (tracked && owner == null)
			{
				Untrack(now);
			}
			else if (tracked && Time.frameCount - lastTrackedFrame > 3 && now - lastTrackedAt > 1.5)
			{
				Untrack(now);
			}
			float num = AirstrikePolicy.Duration(route.Radius);
			Vector3 position;
			float intensity;
			float num3;
			bool flag;
			bool running;
			if (Departing)
			{
				float num2 = (float)(now - departAt);
				if (AirstrikePolicy.EarlyDepartureComplete(num2))
				{
					Finish();
					return;
				}
				position = AirstrikePolicy.EarlyDeparturePosition(route.Center, route.Forward, route.Radius, route.Height, departFrom, num2);
				intensity = AirstrikePolicy.EarlyDepartureFlash(num2);
				num3 = LoopLevel(departFrom, num) * (1f - Mathf.Clamp01(num2 / 0.8f));
				flag = true;
				running = false;
			}
			else
			{
				float elapsed = (float)(now - route.StartedAt);
				if (route.ShortApproach) elapsed = AirstrikePolicy.GiftRouteElapsed(elapsed);
				presentation = (tracked ? AirstrikePolicy.PresentationElapsed(route.Radius, elapsed, now, route.FinalDropAt) : Mathf.Min(num, presentationAtRelease + (float)(now - releasedAt)));
				if (!tracked && presentation >= num)
				{
					Finish();
					return;
				}
				flag = presentation >= 0f && presentation < num;
				position = AirstrikePolicy.PresentationPlanePosition(route.Center, route.Forward, route.Radius, route.Height, presentation);
				intensity = (flag ? AirstrikePolicy.WarpFlash(route.Radius, presentation) : 0f);
				num3 = (flag ? LoopLevel(presentation, num) : 0f);
				running = flag && presentation < num - 0.8f;
			}

			base.transform.SetPositionAndRotation(position, Quaternion.LookRotation(route.Forward) * Quaternion.Euler(0f, AirstrikePolicy.PlaneYawOffset, 0f));
			SetShown(flag);
			UpdateWarpFlash(intensity);
			engines?.SetRunning(running);
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.PlaneFlybyEngine, base.transform, flag, num3 * 0.8f);
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.TornadoRumble, base.transform, flag, num3 * 0.9f);
		}

		internal Bounds VisibleBounds()
		{
			Bounds bounds = new Bounds(transform.position, Vector3.zero);
			foreach (Renderer renderer in planeRenderers)
			{
				if (renderer != null && renderer.enabled) bounds.Encapsulate(renderer.bounds);
			}
			return bounds;
		}

		private static float LoopLevel(float presentationElapsed, float duration)
		{
			return Mathf.Clamp01(presentationElapsed / 3f) * Mathf.Clamp01((duration - presentationElapsed) / 2f);
		}

		private void Untrack(double now)
		{
			tracked = false;
			owner = null;
			presentationAtRelease = (float.IsFinite(presentation) ? presentation : ((float)(now - route.StartedAt)));
			releasedAt = now;
		}

		private void SetShown(bool shown)
		{
			Visible = shown;
			Renderer[] array = planeRenderers;
			foreach (Renderer renderer in array)
			{
				if (renderer != null && renderer.enabled != shown)
				{
					renderer.enabled = shown;
				}
			}
			if (collidersOn == shown)
			{
				return;
			}
			collidersOn = shown;
			Collider[] array2 = planeColliders;
			foreach (Collider collider in array2)
			{
				if (collider != null)
				{
					collider.enabled = shown;
				}
			}
		}

		private void UpdateWarpFlash(float intensity)
		{
			if (intensity > 0f && warpFlash == null)
			{
				Material material = global::RecoveryArt.LoadMaterial("FullGameTools/Laser Beam");
				if (material == null)
				{
					return;
				}
				warpMaterial = new Material(material);
				GameObject gameObject = new GameObject("Airstrike arrival flash");
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				warpFlash = gameObject.AddComponent<LineRenderer>();
				warpFlash.sharedMaterial = warpMaterial;
				warpFlash.positionCount = 2;
				warpFlash.useWorldSpace = true;
				warpFlash.numCapVertices = 8;
				warpFlash.shadowCastingMode = ShadowCastingMode.Off;
				warpFlash.receiveShadows = false;
			}
			if (!(warpFlash == null))
			{
				warpFlash.enabled = intensity > 0f;
				if (!(intensity <= 0f))
				{
					warpMaterial.SetColor("_BaseColor", new Color(5f, 8f, 12f, intensity));
					warpFlash.widthMultiplier = 12f * intensity;
					Vector3 vector = ((Camera.main != null) ? Camera.main.transform.right : Vector3.right);
					Vector3 position = base.transform.position;
					warpFlash.SetPosition(0, position - vector * (90f * intensity));
					warpFlash.SetPosition(1, position + vector * (90f * intensity));
				}
			}
		}

		private static AirstrikeFlyby Create(uint key)
		{
			GameObject gameObject = global::RecoveryArt.LoadModel("FullGameTools/Airstrike Plane Visual");
			if (gameObject == null)
			{
				return null;
			}
			GameObject gameObject2 = new GameObject("Bombardiro Crocodilo");
            var croc=GiftCastArt.Model("Croc",gameObject2.transform);
            croc.localScale=Vector3.one*(240f/croc.GetComponent<MeshFilter>().sharedMesh.bounds.size.z);
            croc.localRotation=Quaternion.Euler(0,-AirstrikePolicy.PlaneYawOffset,0);
            gameObject2.name="Bombardiro Crocodilo flyby";
            FogExemptPresentation.Apply(gameObject2);
			AirstrikeFlyby airstrikeFlyby = gameObject2.AddComponent<AirstrikeFlyby>();
			airstrikeFlyby.key = key;
			airstrikeFlyby.HullMeshes=gameObject2.GetComponentsInChildren<MeshFilter>();
            airstrikeFlyby.planeRenderers = gameObject2.GetComponentsInChildren<Renderer>(includeInactive: true);
			airstrikeFlyby.engines = gameObject2.AddComponent<AirstrikeEngineEffects>();
			airstrikeFlyby.planeColliders = AddPlaneCollision(gameObject2);
			byStrike[key] = airstrikeFlyby;
			return airstrikeFlyby;
		}

		private static Collider[] AddPlaneCollision(GameObject planeObject)
		{
			List<Collider> list = new List<Collider>();
			MeshFilter[] componentsInChildren = planeObject.GetComponentsInChildren<MeshFilter>(includeInactive: true);
			foreach (MeshFilter meshFilter in componentsInChildren)
			{
				if (meshFilter.sharedMesh == null)
				{
					continue;
				}
				if (meshFilter.TryGetComponent<Collider>(out var component))
				{
					list.Add(component);
					continue;
				}
				Vector3 size = meshFilter.sharedMesh.bounds.size;
				if (!(Mathf.Min(size.x, Mathf.Min(size.y, size.z)) <= 1E-05f))
				{
					MeshCollider meshCollider = meshFilter.gameObject.AddComponent<MeshCollider>();
					meshCollider.sharedMesh = meshFilter.sharedMesh;
					meshCollider.convex = true;
					list.Add(meshCollider);
				}
			}
			if (!planeObject.TryGetComponent<Rigidbody>(out var component2))
			{
				component2 = planeObject.AddComponent<Rigidbody>();
			}
			component2.isKinematic = true;
			component2.useGravity = false;
			component2.interpolation = RigidbodyInterpolation.None;
			return list.ToArray();
		}

		private void Finish()
		{
			if (!finished)
			{
				finished = true;
				Visible = false;
				Cleanup();
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(base.gameObject);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(base.gameObject);
				}
			}
		}

		private void Cleanup()
		{
			if (byStrike.TryGetValue(key, out var value) && value == this)
			{
				byStrike.Remove(key);
			}
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.TornadoRumble, base.transform, playing: false);
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.PlaneFlybyEngine, base.transform, playing: false);
			if (warpMaterial != null)
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(warpMaterial);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(warpMaterial);
				}
			}
			warpMaterial = null;
			warpFlash = null;
		}

		private void OnDestroy()
		{
			finished = true;
			Cleanup();
		}
	}
}

namespace NeedleInAHaystack.Gameplay
{
	[DefaultExecutionOrder(15000)]
	internal sealed class AirstrikeGiftCamera : MonoBehaviour
	{
		private AirstrikeRemoteFindItem strike;
		private AirstrikeFlyby plane;
		private Camera gameplayCamera;

		private Vector3 forward;
		private Vector3 right;

		private float returnStarted = -1f;
		private bool applied;
		private bool strikeComplete;
		private Vector3 savedPosition;
		private Quaternion savedRotation;
		private int savedMask;
		private float savedFov, savedFar;
		private int firstPersonMask;
		private float nextBlastAccent;


		private Volume stormVolume;
		private VolumeProfile stormProfile;
		private Light adjustedSun;
		private float savedSunIntensity;
		private float savedAmbientIntensity;
		private float stormWeight;
		private const float IntroShotSeconds = 3.1f;
        private float dropCloseupUntil;
        private bool sawDrop;
        private Vector3? firstImpact;
        private void TrackFirstImpact(Vector3 point, bool hitHay)
        {
            if (firstImpact.HasValue || !strike || !strike.HasDropped) return;
            firstImpact = point;
            sawDrop = true;
            dropCloseupUntil = Time.unscaledTime + .45f;
        }
		MeshRenderer heroPlane;
        Renderer realHull;
        bool hullWasHidden, composited;
        void PresentHull(Vector3 cameraPoint,Quaternion cameraRotation,Vector3 center,float distance){
            if(!plane || plane.HullMeshes.Length==0 || distance<1) return;
            var hull=plane.HullMeshes[0];
            if(!heroPlane){
                var node=new GameObject("Airstrike flyby foreground");
                node.transform.SetParent(transform,false);
                node.AddComponent<MeshFilter>().sharedMesh=hull.sharedMesh;
                realHull=hull.GetComponent<Renderer>();
                heroPlane=node.AddComponent<MeshRenderer>();
                heroPlane.sharedMaterials=realHull.sharedMaterials;
                heroPlane.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                heroPlane.receiveShadows=false;
            }
            // The painted mountains surround the playable field. Preserve the hull's projection
            // while bringing its draw inside that scenery for the aircraft insert only.
            float ratio=2.8f/distance;
            heroPlane.transform.SetPositionAndRotation(cameraPoint+(hull.transform.position-cameraPoint)*ratio,hull.transform.rotation);
            heroPlane.transform.localScale=hull.transform.lossyScale*ratio;
            hullWasHidden=realHull.forceRenderingOff;realHull.forceRenderingOff=true;
            heroPlane.enabled=true;composited=true;
        }
        bool playedEntrance;
        private Vector3? departureCamera;
        internal bool ShowingFlyby => strike && plane && plane.Visible && (strike.ShowingDeparture || (firstImpact.HasValue && Time.unscaledTime < dropCloseupUntil));
        internal static bool FramingPlane => activeShot && activeShot.ShowingFlyby;
        internal static Transform EscapeTarget => activeShot && activeShot.plane && activeShot.plane.Visible ? activeShot.plane.transform : null;



		private static AirstrikeGiftCamera activeShot;
		internal static bool HasActiveShot => activeShot;



		internal static void AccentExplosion(Vector3 impact, float blastRadius)
		{
			var shot = activeShot;
			if (!shot || !shot.strike || shot.strike.VariantStage != 1
				|| shot.strike.GiftElapsed < 3.5f || Time.unscaledTime < shot.nextBlastAccent)
			{
				return;
			}
			shot.nextBlastAccent = Time.unscaledTime + 0.115f;
			ExplosionFlashPresentation.PlayAirstrikeAccent(impact, Mathf.Clamp(blastRadius * 1.6f, 2.8f, 8f));
		}

		internal void Initialize(AirstrikeRemoteFindItem source, AirstrikeFlyby flyby, Vector3 forward)
		{
			strike = source;
            if (source.GiftElapsed < AirstrikeIntro.RouteDelay) gameObject.AddComponent<AirstrikeIntro>();
			if (activeShot && activeShot != this) Destroy(activeShot.gameObject);
			activeShot = this;
			plane = flyby;

			this.forward = forward.normalized;
			right = Vector3.Cross(Vector3.up, this.forward);

			firstPersonMask = LayerMask.GetMask("OwnerFirstPerson", "OwnerFirstPersonFeet");
			stormProfile = ScriptableObject.CreateInstance<VolumeProfile>();
			var grade = stormProfile.Add<ColorAdjustments>();
			grade.postExposure.Override(-1.45f);
			grade.saturation.Override(-22f);
			stormVolume = gameObject.AddComponent<Volume>();
			stormVolume.isGlobal = true;
			stormVolume.priority = 100f;
			stormVolume.sharedProfile = stormProfile;
			stormVolume.weight = 0f;
		}

		private void OnEnable()
		{
            BombFindItem.GiftGroundContact += TrackFirstImpact;
			RenderPipelineManager.beginCameraRendering += BeginCamera;
			RenderPipelineManager.endCameraRendering += EndCamera;
		}

		private void OnDisable()
		{
            BombFindItem.GiftGroundContact -= TrackFirstImpact;
            
			RenderPipelineManager.beginCameraRendering -= BeginCamera;
			RenderPipelineManager.endCameraRendering -= EndCamera;
			if (activeShot == this) activeShot = null;
			if (stormVolume) stormVolume.weight = 0f;
			RestoreCamera();
		}

		private void OnDestroy()
		{
			if (stormProfile) Destroy(stormProfile);
		}

		internal void EndStrike(bool complete)
		{
			if (complete) strikeComplete = true;
			else Destroy(gameObject);
		}

		private void LateUpdate()
		{
			RestoreCamera();
			gameplayCamera = Camera.main;
            
            if(!playedEntrance && plane && plane.Visible && !strike.ShowingDeparture && !AirstrikeIntro.CoversHud){playedEntrance=true; RecoveryGiftSound.Play("croc-entrance",plane.transform.position,volume:.86f);}
            

			if ((!strikeComplete && (!strike || !strike.IsSpawned || strike.VariantStage == 3))
				|| HaystackDirector.ActiveLocalDirector == null
				|| (returnStarted >= 0f && Time.unscaledTime >= returnStarted + 0.9f))
			{
				Destroy(gameObject);
				return;
			}

			if (returnStarted < 0f && (!plane || !plane.Visible) && (strikeComplete || (strike && strike.HasDropped)))
			{
				returnStarted = Time.unscaledTime;
			}

			float elapsed = strike ? strike.GiftElapsed : 1.1f;
            if (strike && strike.HasDropped && !sawDrop)
            {
                sawDrop = true;
                dropCloseupUntil = Time.unscaledTime + 3.5f;
            }
			stormWeight = RecoveryWinterPalette.Enabled ? 0f : Mathf.SmoothStep(0f, 1f, elapsed / 1.1f);
			if (returnStarted >= 0f)
			{
				stormWeight *= 1f - Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - returnStarted) / 0.9f);
			}
			if (stormVolume)
			{
				stormVolume.weight = LocalPauseSettingsService.Instance?.IsPauseMenuOpen == true
					|| global::RecoveryStrawAscension.HideHud ? 0f : stormWeight;
			}
		}

		private void BeginCamera(ScriptableRenderContext context, Camera camera)
		{
			if (camera != gameplayCamera || applied || !ShowingFlyby || (!strikeComplete && (!strike || !strike.IsSpawned || strike.VariantStage == 3))
				|| global::RecoveryStrawAscension.HideHud
				|| LocalPauseSettingsService.Instance?.IsPauseMenuOpen == true)
			{
				return;
			}

			float elapsed = strike ? strike.GiftElapsed : 1.1f;
			camera.transform.GetPositionAndRotation(out savedPosition, out savedRotation);
			savedFov = camera.fieldOfView; savedFar=camera.farClipPlane;
			savedMask = camera.cullingMask;
			Vector3 position = savedPosition;
			Quaternion rotation = savedRotation;
			float fov = savedFov;
			bool flybyShot = ShowingFlyby;
			if (flybyShot)
			{
				float progress = Mathf.Clamp01(elapsed / IntroShotSeconds);
				Bounds bounds = plane.VisibleBounds();
				float size=Mathf.Max(5f,bounds.extents.magnitude);
                Vector3 angle=(right*Mathf.Lerp(.70f,1.7f,progress)+forward*Mathf.Lerp(1.5f,.24f,progress)+Vector3.up*.64f).normalized;
                fov=Mathf.Lerp(54f,60f,progress);
                camera.farClipPlane=Mathf.Max(savedFar,size*6f);
                // Broadside composition: fit the actual hull in both screen axes.
                Quaternion facing=Quaternion.LookRotation(-angle,Vector3.up);
                float tanY=Mathf.Tan(fov*.5f*Mathf.Deg2Rad), tanX=tanY*camera.aspect;
                float distance=0f;
                foreach(var visual in plane.HullMeshes){
                    if(!visual.sharedMesh) continue;
                    Bounds hull=visual.sharedMesh.bounds;
                    for(int corner=0;corner<8;corner++){
                        Vector3 sign=new Vector3((corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1);
                        Vector3 vertex=visual.transform.TransformPoint(hull.center+Vector3.Scale(hull.extents,sign));
                        Vector3 v=Quaternion.Inverse(facing)*(vertex-bounds.center);
                        distance=Mathf.Max(distance,Mathf.Max(Mathf.Abs(v.x)/tanX,Mathf.Abs(v.y)/tanY)-v.z);
                    }
                }
                Vector3 subjectCenter=bounds.center+forward*size*.43f*(1-progress);
                position=ClearCameraPosition(subjectCenter+angle*distance*Mathf.Lerp(.68f,1.04f,progress));
                rotation=Quaternion.LookRotation(subjectCenter-position,Vector3.up);
                if(!sawDrop && !strike.ShowingDeparture) PresentHull(position,rotation,bounds.center,Vector3.Distance(bounds.center,position));
                if (sawDrop && !strike.ShowingDeparture)
                {
                    Vector3 subject = firstImpact ?? (strike.LeadingGiftBomb ? strike.LeadingGiftBomb.transform.position : bounds.center);
                    float framing = Mathf.Clamp(size * 1.45f,6f,13f);
                    position = ClearCameraPosition(subject + right * framing - forward * (framing*.55f) + Vector3.up * (framing*.38f));
                    rotation = Quaternion.LookRotation(subject - position);
                    fov = 43f;
                }
				if (strike.ShowingDeparture)
                {
                    departureCamera ??= ClearCameraPosition(bounds.center + (right * 1.1f - forward * 1.6f + Vector3.up * .45f) * size);
                    position = departureCamera.Value; rotation = Quaternion.LookRotation(bounds.center - position); fov = 60f;
                    PresentHull(position, rotation, bounds.center, Vector3.Distance(position, bounds.center));
                }
                camera.cullingMask &= ~firstPersonMask;
			}

			applied = true;
			adjustedSun = RenderSettings.sun;
			savedAmbientIntensity = RenderSettings.ambientIntensity;
			RenderSettings.ambientIntensity = savedAmbientIntensity * Mathf.Lerp(1f, 0.60f, stormWeight);
			if (adjustedSun)
			{
				savedSunIntensity = adjustedSun.intensity;
				adjustedSun.intensity = savedSunIntensity * Mathf.Lerp(1f, 0.42f, stormWeight);
			}

			camera.transform.SetPositionAndRotation(position, rotation);
			camera.fieldOfView = fov;

		}

		private static Vector3 ClearCameraPosition(Vector3 position)
		{
			const float clearance = 1.3f;
			var pile = HaystackDirector.ActiveLocalDirector;
			if (pile && pile.TryGetPhysicsHayTopAbove(position, out var top))
				position.y = Mathf.Max(position.y, top.y + clearance);

			foreach (Terrain terrain in Terrain.activeTerrains)
			{
				Vector3 local = position - terrain.transform.position;
				Vector3 size = terrain.terrainData.size;
				if (local.x >= 0f && local.z >= 0f && local.x <= size.x && local.z <= size.z)
					position.y = Mathf.Max(position.y, terrain.SampleHeight(position) + terrain.transform.position.y + clearance);
			}
			for (int i = 0; i < 5 && Physics.CheckSphere(position, clearance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore); i++)
				position.y += clearance;

			return position;
		}

		private void EndCamera(ScriptableRenderContext context, Camera camera)
		{
			if (camera == gameplayCamera) RestoreCamera();
		}

		private void RestoreCamera()
		{
			if (!applied) return;
			applied = false;

			RenderSettings.ambientIntensity = savedAmbientIntensity;
			if (adjustedSun) adjustedSun.intensity = savedSunIntensity;
			adjustedSun = null;


			if (!gameplayCamera) return;
			gameplayCamera.transform.SetPositionAndRotation(savedPosition, savedRotation);
			if(composited){if(realHull) realHull.forceRenderingOff=hullWasHidden;if(heroPlane)heroPlane.enabled=false;composited=false;}
            gameplayCamera.fieldOfView = savedFov; gameplayCamera.farClipPlane=savedFar;
			gameplayCamera.cullingMask = savedMask;
		}
	}
}

