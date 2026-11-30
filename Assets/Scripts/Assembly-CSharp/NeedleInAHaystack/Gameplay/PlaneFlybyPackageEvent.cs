using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class PlaneFlybyPackageEvent : MonoBehaviour
	{
		private const float FallbackFenceRadius = 82f;

		private const float FlightAltitude = 42f;

		private const float DropAltitude = 27f;

		private const float RouteOvershoot = 44f;

		private const float EngineFadeRouteFraction = 0.12f;

		private const double ReloadDeliveryGraceSeconds = 2.0;

		private const string PresentationAssetsResource = "NeedleInAHaystack/PlaneFlybyPresentationAssets";

		private const string FogFreePlaneShaderResource = "NeedleInAHaystack/Shaders/PlaneFogFreeOpaque";

		private static PlaneFlybyPackageEvent instance;

		private HaystackDirector director;

		private PlaneFlybyPackagePlan plan;

		private int configuredSeed;

		private float lastElapsed;

		private bool configured;

		private bool serverSpawnAttempted;

		private bool localParachuteAttached;

		private bool vanDoorsOpenedForRun;

		private bool localPlaneCompleted;

		private float weatherPauseStartedAtElapsed = -1f;

		private float accumulatedWeatherPauseSeconds;

		private Vector3 fenceCenter;

		private float fenceRadius;

		private Vector3 landingPoint;

		private bool landingReady;

		private float nextLandingCheck;

		private readonly Collider[] landingObstacles = new Collider[64];

		private GameObject planeVisual;

		private GameObject parachuteVisual;

		private PlaneFlybyPresentationAssets presentationAssets;

		private readonly List<Material> localPlaneMaterials = new List<Material>();

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void EnsureRuntime()
		{
			if (!(instance != null))
			{
				GameObject obj = new GameObject("Plane Flyby Package Event");
				Object.DontDestroyOnLoad(obj);
				instance = obj.AddComponent<PlaneFlybyPackageEvent>();
			}
		}

		private void OnEnable()
		{
			SceneManager.sceneLoaded += HandleSceneLoaded;
		}

		private void OnDisable()
		{
			SceneManager.sceneLoaded -= HandleSceneLoaded;
			ClearPresentation();
		}

		private void HandleSceneLoaded(Scene _, LoadSceneMode __)
		{
			ResetEvent();
		}

		private void Update()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			HaystackDirector haystackDirector = ((singleton != null && singleton.IsServer && !singleton.IsClient) ? HaystackDirector.ActiveServerDirector : HaystackDirector.ActiveLocalDirector);
			if (haystackDirector == null || !haystackDirector.IsSpawned)
			{
				if (director != null)
				{
					ResetEvent();
				}
				return;
			}
			float elapsedSeconds = haystackDirector.ElapsedSeconds;
			bool flag = configured && haystackDirector == director && elapsedSeconds + 2f < lastElapsed;
			if ((!configured || haystackDirector != director || haystackDirector.LayoutSeed != configuredSeed) | flag)
			{
				Configure(haystackDirector);
			}
			lastElapsed = elapsedSeconds;
			if (haystackDirector.IsImpossible || haystackDirector.RescueActive || haystackDirector.IsVictory || haystackDirector.HasCompletedRun)
			{
				ClearPresentation();
				return;
			}
			if (!landingReady)
			{
				if (Time.unscaledTime < nextLandingCheck)
				{
					return;
				}
				nextLandingCheck = Time.unscaledTime + 1f;
				landingReady = TryResolveLanding(haystackDirector);
				if (!landingReady)
				{
					return;
				}
			}
			bool flag2 = IsSupplyPlaneWeatherBlocked();
			float num = ResolveWeatherAdjustedElapsed(elapsedSeconds, flag2);
			CampaignVanHub active = CampaignVanHub.Active;
			if (active != null)
			{
				vanDoorsOpenedForRun = PlaneFlybyPackagePolicy.LatchVanDoorsOpened(vanDoorsOpenedForRun, active.Phase);
			}
			if (!vanDoorsOpenedForRun)
			{
				HidePlane();
				return;
			}
			if (flag2)
			{
				HidePlane();
				return;
			}
			if (haystackDirector.Phase != HayRunPhase.Searching && haystackDirector.Phase != HayRunPhase.NeedleExposed)
			{
				HidePlane();
				return;
			}
			UpdatePlane(num);
			TryAttachParachute(num);
			NetworkManager singleton2 = NetworkManager.Singleton;
			if (!(singleton2 == null) && singleton2.IsListening && singleton2.IsServer && !serverSpawnAttempted)
			{
				double num2 = plan.DropAtSeconds + 10.0 + 1.1 + 2.0;
				if ((double)num > num2)
				{
					serverSpawnAttempted = true;
				}
				else if ((double)num >= plan.DropAtSeconds)
				{
					SpawnPackageServer(num);
				}
			}
		}

		private void Configure(HaystackDirector current)
		{
			ClearPresentation();
			director = current;
			configuredSeed = current.LayoutSeed;
			plan = PlaneFlybyPackagePolicy.Resolve(configuredSeed);
			landingReady = TryResolveLanding(current);
			nextLandingCheck = 0f;
			serverSpawnAttempted = false;
			localParachuteAttached = false;
			vanDoorsOpenedForRun = false;
			localPlaneCompleted = false;
			weatherPauseStartedAtElapsed = -1f;
			accumulatedWeatherPauseSeconds = 0f;
			configured = true;
			lastElapsed = current.ElapsedSeconds;
		}

		private void ResetEvent()
		{
			ClearPresentation();
			director = null;
			configured = false;
			configuredSeed = 0;
			serverSpawnAttempted = false;
			localParachuteAttached = false;
			vanDoorsOpenedForRun = false;
			localPlaneCompleted = false;
			weatherPauseStartedAtElapsed = -1f;
			accumulatedWeatherPauseSeconds = 0f;
			lastElapsed = 0f;
		}

		private float ResolveWeatherAdjustedElapsed(float rawElapsed, bool blocked)
		{
			if (blocked)
			{
				if (weatherPauseStartedAtElapsed < 0f)
				{
					weatherPauseStartedAtElapsed = rawElapsed;
				}
				return Mathf.Max(0f, weatherPauseStartedAtElapsed - accumulatedWeatherPauseSeconds);
			}
			if (weatherPauseStartedAtElapsed >= 0f)
			{
				accumulatedWeatherPauseSeconds += Mathf.Max(0f, rawElapsed - weatherPauseStartedAtElapsed);
				weatherPauseStartedAtElapsed = -1f;
			}
			return Mathf.Max(0f, rawElapsed - accumulatedWeatherPauseSeconds);
		}

		private static bool IsSupplyPlaneWeatherBlocked()
		{
			WeatherHazardDirector active = WeatherHazardDirector.Active;
			if ((!(active != null) || (!active.CombinedStormWarningActive && !active.CombinedStormActive)) && !(TornadoAgent.ActiveTornado != null))
			{
				return AirstrikeRemoteFindItem.AnyActive;
			}
			return true;
		}

		private void SpawnPackageServer(double elapsed)
		{
			serverSpawnAttempted = true;
			if (BuriedFindItem.FindSpawnedById(plan.FindId) != null)
			{
				return;
			}
			BuriedFindType type = PlaneFlybyPackagePolicy.ResolveFindType(plan.Payload, out var variantStage);
			string text = plan.Payload switch
			{
				PlaneFlybyPayloadKind.BeeNest => "BuriedFinds/BeeNest", 
				PlaneFlybyPayloadKind.WrappedPackage => "BuriedFinds/WrappedPackage", 
				PlaneFlybyPayloadKind.GardenGnome => "BuriedFinds/GardenGnome", 
				PlaneFlybyPayloadKind.BowlingBall => "BuriedFinds/BowlingBall", 
				PlaneFlybyPayloadKind.Plunger => "BuriedFinds/Plunger", 
				PlaneFlybyPayloadKind.Nail => "BuriedFinds/Nail", 
				PlaneFlybyPayloadKind.PigPlush => "BuriedFinds/PigPlush", 
				_ => string.Empty, 
			};
			GameObject gameObject = global::RecoveryArt.LoadModel(text);
			if (gameObject == null)
			{
				Debug.LogWarning("Plane flyby package prefab is unavailable: " + text);
				return;
			}
			float progress = Mathf.Clamp01((float)((elapsed - plan.DropAtSeconds) / 10.0));
			Vector3 position = Vector3.Lerp(landingPoint + Vector3.up * 27f, landingPoint, Mathf.SmoothStep(0f, 1f, progress));
			Vector2 vector = PlaneFlybyPackagePolicy.ResolveRouteDirection(plan);
			Vector3 forward = new Vector3(vector.x, 0f, vector.y);
			director?.TryRegisterPlaneDropServer(plan.FindId, type, variantStage, new Pose(landingPoint, Quaternion.LookRotation(forward, Vector3.up)));
			RuntimeNetworkSpawner.SpawnServer(gameObject, position, Quaternion.LookRotation(forward, Vector3.up), (GameObject actor) =>
			{
				Scene scene = ((director != null) ? director.gameObject.scene : default(Scene));
				if (scene.IsValid() && scene.isLoaded && actor.scene.handle != scene.handle)
				{
					SceneManager.MoveGameObjectToScene(actor, scene);
				}
				actor.GetComponent<BuriedFindItem>()?.ConfigureBeforeSpawnServer(director, plan.FindId, type, variantStage);
				actor.AddComponent<PlanePackageParachuteDescent>().Configure(landingPoint, Mathf.Max(0.1f, 10f * (1f - progress)));
			});
		}

		private void UpdatePlane(double elapsed)
		{
			double num = plan.DropAtSeconds - 7.5;
			double num2 = plan.DropAtSeconds + 7.5;
			if (elapsed < num || localPlaneCompleted)
			{
				HidePlane();
				return;
			}
			if (planeVisual == null && elapsed > num2)
			{
				localPlaneCompleted = true;
				return;
			}
			if (planeVisual == null)
			{
				GameObject gameObject = ResolvePresentationAssets()?.SupplyPlanePrefab;
				if (gameObject == null)
				{
					return;
				}
				planeVisual = Object.Instantiate(gameObject, base.transform, worldPositionStays: false);
				planeVisual.name = "Package Flyby Supply Plane (Local Presentation)";
				planeVisual.SetActive(value: true);
				ApplyFogFreePlaneMaterials(planeVisual);
			}
			float num3 = Mathf.Max(0.1f, (float)(num2 - num));
			float num4 = ((float)elapsed - (float)num) / num3;
			Vector2 vector = PlaneFlybyPackagePolicy.ResolveRouteDirection(plan);
			Vector3 vector2 = new Vector3(vector.x, 0f, vector.y);
			float num5 = fenceRadius + 44f;
			Vector3 vector3 = landingPoint + Vector3.up * 42f;
			planeVisual.transform.SetPositionAndRotation(Vector3.LerpUnclamped(vector3 - vector2 * num5, vector3 + vector2 * num5, num4), Quaternion.LookRotation(vector2, Vector3.up));
			float intensity = Mathf.Clamp01(num4 / 0.12f) * Mathf.Clamp01((1f - num4) / 0.12f);
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.PlaneFlybyEngine, planeVisual.transform, playing: true, intensity);
			PlaneSmokeTrail.SetEmitting(planeVisual.transform, active: true);
			if (elapsed > num2 && !IsPlaneVisibleToAnyActiveCamera())
			{
				localPlaneCompleted = true;
				HidePlane();
			}
		}

		private void TryAttachParachute(double elapsed)
		{
			if (localParachuteAttached || elapsed < plan.DropAtSeconds || elapsed > plan.DropAtSeconds + 10.0 + 1.1)
			{
				return;
			}
			BuriedFindItem buriedFindItem = BuriedFindItem.FindSpawnedById(plan.FindId);
			if (!(buriedFindItem == null))
			{
				GameObject visualPrefab = ResolvePresentationAssets()?.ParachutePrefab;
				parachuteVisual = CampaignVanStockItem.InstantiateParachutePresentation(visualPrefab, buriedFindItem.transform, "Package Parachute (Local Presentation)", 4.25f);
				if (!(parachuteVisual == null))
				{
					parachuteVisual.AddComponent<PlanePackageParachuteLifetime>().Configure(plan.DropAtSeconds + 10.0, director);
					localParachuteAttached = true;
				}
			}
		}

		private void HidePlane()
		{
			if (planeVisual == null)
			{
				return;
			}
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.PlaneFlybyEngine, planeVisual.transform, playing: false, 0f);
			PlaneSmokeTrail.SetEmitting(planeVisual.transform, active: false);
			Object.Destroy(planeVisual);
			planeVisual = null;
			for (int i = 0; i < localPlaneMaterials.Count; i++)
			{
				if (localPlaneMaterials[i] != null)
				{
					Object.Destroy(localPlaneMaterials[i]);
				}
			}
			localPlaneMaterials.Clear();
		}

		private void ApplyFogFreePlaneMaterials(GameObject visual)
		{
			if (visual == null)
			{
				return;
			}
			Shader shader = Resources.Load<Shader>("NeedleInAHaystack/Shaders/PlaneFogFreeOpaque");
			if (shader == null)
			{
				Debug.LogWarning("Fog-free supply-plane shader is unavailable.");
				return;
			}
			Renderer[] componentsInChildren = visual.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				Material[] sharedMaterials = renderer.sharedMaterials;
				Material[] array = new Material[sharedMaterials.Length];
				for (int j = 0; j < sharedMaterials.Length; j++)
				{
					Material material = sharedMaterials[j];
					Material material2 = new Material(shader)
					{
						name = ((material != null) ? (material.name + " (Fog Free Flyby)") : "Fog Free Flyby"),
						hideFlags = HideFlags.HideAndDontSave
					};
					if (material != null)
					{
						material2.SetTexture("_BaseMap", material.mainTexture);
						material2.SetColor("_BaseColor", material.color);
					}
					array[j] = material2;
					localPlaneMaterials.Add(material2);
				}
				renderer.sharedMaterials = array;
			}
		}

		private bool IsPlaneVisibleToAnyActiveCamera()
		{
			if (planeVisual == null)
			{
				return false;
			}
			Renderer[] componentsInChildren = planeVisual.GetComponentsInChildren<Renderer>(includeInactive: false);
			Camera[] allCameras = Camera.allCameras;
			foreach (Camera camera in allCameras)
			{
				if (camera == null || !camera.isActiveAndEnabled)
				{
					continue;
				}
				Plane[] planes = GeometryUtility.CalculateFrustumPlanes(camera);
				for (int j = 0; j < componentsInChildren.Length; j++)
				{
					if (componentsInChildren[j] != null && GeometryUtility.TestPlanesAABB(planes, componentsInChildren[j].bounds))
					{
						return true;
					}
				}
			}
			return false;
		}

		private void ClearPresentation()
		{
			HidePlane();
			if (parachuteVisual != null)
			{
				Object.Destroy(parachuteVisual);
			}
			parachuteVisual = null;
		}

		private PlaneFlybyPresentationAssets ResolvePresentationAssets()
		{
			if ((object)presentationAssets == null)
			{
				presentationAssets = Resources.Load<PlaneFlybyPresentationAssets>("NeedleInAHaystack/PlaneFlybyPresentationAssets");
			}
			return presentationAssets;
		}

		private bool TryResolveLanding(HaystackDirector current)
		{
			WildlifePlayArea wildlifePlayArea = WildlifePlayArea.Capture(current.DomeCenterWorld, 82f);
			if (!wildlifePlayArea.HasFence)
			{
				return false;
			}
			fenceCenter = wildlifePlayArea.Center;
			fenceRadius = wildlifePlayArea.Radius;
			for (int i = 0; i < 4; i++)
			{
				for (int j = 0; j < 64; j++)
				{
					float angle = plan.LandingAngleRadians + (float)j * 2.3999631f;
					Vector3 b = wildlifePlayArea.PointNearBoundary(angle, 4f);
					float t = i switch
					{
						0 => plan.LandingRadius01, 
						1 => 0.9f, 
						2 => 0.6f, 
						_ => 0.45f, 
					};
					Vector3 vector = Vector3.Lerp(wildlifePlayArea.Center, b, t);
					if (!wildlifePlayArea.Contains(vector, 3f) || !current.OutsideHayFootprints(vector, 2f) || !TerrainSandService.TryGetTerrainHeight(vector, out var height))
					{
						continue;
					}
					vector.y = height + 0.42f;
					if (DuckLake.IsSubmergedGround(new Vector3(vector.x, height, vector.z)))
					{
						continue;
					}
					int num = Physics.OverlapCapsuleNonAlloc(vector + Vector3.up * 0.4f, vector + Vector3.up * 27f, 0.75f, landingObstacles, -1, QueryTriggerInteraction.Ignore);
					bool flag = num == landingObstacles.Length;
					for (int k = 0; k < num; k++)
					{
						if (flag)
						{
							break;
						}
						Collider collider = landingObstacles[k];
						if (!(collider == null) && !(collider is TerrainCollider) && !(collider.GetComponentInParent<PhysicsPlayerController>() != null) && !(collider.GetComponentInParent<HandheldItem>() != null) && !(collider.attachedRigidbody != null))
						{
							flag = true;
						}
					}
					if (!flag)
					{
						landingPoint = vector;
						return true;
					}
				}
			}
			return false;
		}
	}
}
