using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using Unity.Profiling;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	internal sealed class WorldAtmospherePolish : MonoBehaviour
	{
		private static readonly ProfilerMarker ApplyMarker = new ProfilerMarker(ProfilerCategory.Scripts, "Needle.Weather.AtmospherePresentation");

		private const float DiscoveryInterval = 1.25f;

		private const float TornadoAudibleDistance = 84f;

		private static readonly RaycastHit[] OcclusionHits = new RaycastHit[24];

		private Transform weatherAnchor;

		private Transform tornadoAnchor;

		private Transform vanAnchor;

		private Transform marketAnchor;

		private Transform forestAnchor;

		private Transform machineAnchor;

		private CampaignVanHub van;

		private CampfireEffects campfire;

		private HayBalerStationMarker machine;

		private PhysicsPlayerController localPlayer;

		private readonly MarketPresentationPolish market = new MarketPresentationPolish();

		private readonly WindLiftOffWatcher liftOff = new WindLiftOffWatcher();

		private readonly List<WetFootstepLayer> wetLayers = new List<WetFootstepLayer>();

		private readonly List<PhysicsPlayerController> playerDiscovery = new List<PhysicsPlayerController>(8);

		private readonly List<ProceduralCrewLocomotion> locomotionDiscovery = new List<ProceduralCrewLocomotion>(8);

		private float nextDiscoveryAt;

		private float smoothedDirectWeatherMix = 1f;

		private AudioPresentationSnapshot appliedSnapshot = (AudioPresentationSnapshot)byte.MaxValue;

		public float CurrentRainStrength { get; private set; }

		public float CurrentWindStrength { get; private set; }

		public float DirectWeatherMix { get; private set; } = 1f;

		public float AmbientWeatherMix { get; private set; } = 1f;

		private void Awake()
		{
			weatherAnchor = CreateAnchor("Storm Wind Bed");
			tornadoAnchor = CreateAnchor("Tornado Direct Bed");
			vanAnchor = CreateAnchor("Van Interior Bed");
			marketAnchor = CreateAnchor("Market Bed");
			forestAnchor = CreateAnchor("Forest Bed");
			machineAnchor = CreateAnchor("Machine Bed");
		}

		private void OnDisable()
		{
			SetAllLoops(playing: false);
			for (int i = 0; i < wetLayers.Count; i++)
			{
				if (wetLayers[i] != null)
				{
					wetLayers[i].SetCoordinator(null);
				}
			}
			wetLayers.Clear();
			market.Reset();
		}

		public void Apply(WeatherHazardDirector source)
		{
			if (source == null)
			{
				return;
			}
			using (ApplyMarker.Auto())
			{
				CurrentRainStrength = Mathf.Clamp01(source.CurrentRainStrength);
				CurrentWindStrength = Mathf.Max(0f, source.CurrentWindStrength);
				if (Time.unscaledTime >= nextDiscoveryAt)
				{
					ResolveWorldAnchors();
					ResolveWetFootstepLayers();
					nextDiscoveryAt = Time.unscaledTime + 1.25f;
				}
				Camera main = Camera.main;
				Vector3 vector = ((main != null) ? main.transform.position : base.transform.position);
				if (weatherAnchor != null)
				{
					weatherAnchor.position = vector;
				}
				if (forestAnchor != null)
				{
					forestAnchor.position = vector;
				}
				TornadoAgent activeTornado = TornadoAgent.ActiveTornado;
				bool flag = activeTornado != null && activeTornado.isActiveAndEnabled;
				float num = (flag ? activeTornado.PresentationStrength01 : 0f);
				bool flag2 = van != null && IsInsideVan(van.transform, vector);
				Vector3 vector2 = (flag ? ResolveTornadoGroundContactPoint(activeTornado.transform.position) : Vector3.zero);
				float distance = (flag ? Vector3.Distance(vector, vector2) : 0f);
				float target = ResolveDirectWeatherMix(flag, distance, occluded: false, flag2, 84f);
				smoothedDirectWeatherMix = SmoothDirectWeatherMix(smoothedDirectWeatherMix, target, Time.unscaledDeltaTime);
				DirectWeatherMix = smoothedDirectWeatherMix;
				AmbientWeatherMix = (flag2 ? 0.22f : 1f);
				if (flag && tornadoAnchor != null)
				{
					tornadoAnchor.position = vector2;
				}
				float num2 = (source.CombinedStormWarningActive ? source.CombinedStormWarningProgress01 : 0f);
				float num3 = WeatherHazardDirector.NormalizeWindForPresentation(CurrentWindStrength);
				float num4 = Mathf.Clamp01(Mathf.Max(source.CombinedStormActive ? Mathf.Max(num3, CurrentRainStrength) : 0f, num2 * 0.62f));
				float num5 = (flag ? (num * DirectWeatherMix) : (num4 * (flag2 ? 0.2f : 1f)));
				GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.StormWind, weatherAnchor, num4 > 0.015f, Mathf.Clamp01(num4 * 0.62f + num5 * 0.46f));
				GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.TornadoAlarm, weatherAnchor, source.CombinedStormWarningActive && !flag);
				GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.StormRumble, tornadoAnchor, flag, Mathf.Clamp01(num5 * 0.54f));
				GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.TornadoRumble, tornadoAnchor, flag, Mathf.Clamp01(num * Mathf.Lerp(0.12f, 1f, DirectWeatherMix) * 0.9f));
				GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.StormRattle, (vanAnchor != null) ? vanAnchor : weatherAnchor, num4 > 0.16f, Mathf.Clamp01(num4 * (flag2 ? 0.28f : 0.48f)));
				UpdateZones(vector, flag2, num3);
				market.Tick(vector, num3, marketAnchor);
				liftOff.Tick(CurrentWindStrength, source.WindDirection);
				UpdateSnapshot(flag2, flag || source.CombinedStormActive);
			}
		}

		private void ResolveWorldAnchors()
		{
			if (localPlayer == null || !localPlayer.isActiveAndEnabled || !localPlayer.IsOwner)
			{
				localPlayer = null;
				PhysicsPlayerController.CopySpawnedPlayers(playerDiscovery);
				for (int i = 0; i < playerDiscovery.Count; i++)
				{
					if (!(playerDiscovery[i] == null) && playerDiscovery[i].IsOwner)
					{
						localPlayer = playerDiscovery[i];
						break;
					}
				}
			}
			if (van == null)
			{
				van = ((CampaignVanHub.Active != null) ? CampaignVanHub.Active : Object.FindFirstObjectByType<CampaignVanHub>());
			}
			if (campfire == null)
			{
				campfire = Object.FindFirstObjectByType<CampfireEffects>();
			}
			if (machine == null)
			{
				machine = Object.FindFirstObjectByType<HayBalerStationMarker>();
			}
			if (van != null && vanAnchor != null)
			{
				vanAnchor.position = ResolveVanEngineWorldPosition(van.transform);
			}
			if (machine != null)
			{
				market.SetMachine(machine.transform);
			}
			if (machine != null && machineAnchor != null)
			{
				machineAnchor.position = machine.transform.position;
			}
			market.Refresh();
			if (marketAnchor != null && market.TryGetCenter(out var value))
			{
				marketAnchor.position = value;
			}
		}

		private void ResolveWetFootstepLayers()
		{
			ProceduralCrewLocomotion.CopyActiveLocomotions(locomotionDiscovery);
			for (int i = 0; i < locomotionDiscovery.Count; i++)
			{
				ProceduralCrewLocomotion proceduralCrewLocomotion = locomotionDiscovery[i];
				if (!(proceduralCrewLocomotion == null))
				{
					WetFootstepLayer wetFootstepLayer = proceduralCrewLocomotion.GetComponent<WetFootstepLayer>();
					if (wetFootstepLayer == null)
					{
						wetFootstepLayer = proceduralCrewLocomotion.gameObject.AddComponent<WetFootstepLayer>();
					}
					wetFootstepLayer.SetCoordinator(this);
					if (!wetLayers.Contains(wetFootstepLayer))
					{
						wetLayers.Add(wetFootstepLayer);
					}
				}
			}
			wetLayers.RemoveAll((WetFootstepLayer layer) => layer == null);
		}

		private void UpdateZones(Vector3 listener, bool insideVan, float wind)
		{
			bool playing = vanAnchor != null && (listener - vanAnchor.position).sqrMagnitude <= 289f;
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.VanAmbience, vanAnchor, playing, insideVan ? 0.7f : 0.24f);
			bool flag = marketAnchor != null && (listener - marketAnchor.position).sqrMagnitude <= 625f;
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.MarketAmbience, marketAnchor, flag, flag ? 0.24f : 0f);
			bool flag2 = campfire != null && (listener - campfire.transform.position).sqrMagnitude <= 324f;
			bool playing2 = !insideVan && !flag && !flag2;
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.ForestAmbience, forestAnchor, playing2, 0.2f);
			bool flag3 = machine != null && (listener - machine.transform.position).sqrMagnitude <= 529f;
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.MachineAmbience, machineAnchor, flag3, flag3 ? 0.13f : 0f);
		}

		private void UpdateSnapshot(bool insideVan, bool storm)
		{
			PhysicsPlayerController physicsPlayerController = localPlayer;
			if (!(physicsPlayerController != null) || !physicsPlayerController.IsCollapsed)
			{
				AudioPresentationSnapshot audioPresentationSnapshot = (insideVan ? AudioPresentationSnapshot.VanInterior : (storm ? AudioPresentationSnapshot.Storm : AudioPresentationSnapshot.Exterior));
				if (audioPresentationSnapshot != appliedSnapshot)
				{
					appliedSnapshot = audioPresentationSnapshot;
					GameplayEventSfx.TransitionSnapshot(audioPresentationSnapshot, insideVan ? 0.22f : 0.42f);
				}
			}
		}

		private void SetAllLoops(bool playing)
		{
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.StormWind, weatherAnchor, playing, 0f);
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.StormRumble, tornadoAnchor, playing, 0f);
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.TornadoRumble, tornadoAnchor, playing, 0f);
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.TornadoAlarm, weatherAnchor, playing, 0f);
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.StormRattle, vanAnchor, playing, 0f);
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.VanAmbience, vanAnchor, playing, 0f);
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.MarketAmbience, marketAnchor, playing, 0f);
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.ForestAmbience, forestAnchor, playing, 0f);
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.MachineAmbience, machineAnchor, playing, 0f);
		}

		public void ResetImmediately()
		{
			CurrentRainStrength = 0f;
			CurrentWindStrength = 0f;
			smoothedDirectWeatherMix = 1f;
			DirectWeatherMix = 1f;
			AmbientWeatherMix = 1f;
			SetAllLoops(playing: false);
			market.Reset();
			appliedSnapshot = AudioPresentationSnapshot.Exterior;
			GameplayEventSfx.TransitionSnapshot(AudioPresentationSnapshot.Exterior, 0.08f);
		}

		private Transform CreateAnchor(string anchorName)
		{
			Transform obj = new GameObject(anchorName).transform;
			obj.SetParent(base.transform, worldPositionStays: false);
			return obj;
		}

		internal static Vector3 ResolveVanEngineWorldPosition(Transform vanTransform)
		{
			if (vanTransform == null)
			{
				return Vector3.zero;
			}
			return vanTransform.TransformPoint(new Vector3(0f, 1.35f, 3.55f));
		}

		internal static Vector3 ResolveTornadoGroundContactPoint(Vector3 tornadoPosition)
		{
			if (TerrainSandService.TryGetTerrainHeight(tornadoPosition, out var height))
			{
				tornadoPosition.y = height;
			}
			return tornadoPosition;
		}

		internal static float ResolveDirectWeatherMix(bool tornadoActive, float distance, bool occluded, bool insideVan, float audibleDistance)
		{
			if (!tornadoActive)
			{
				if (!insideVan)
				{
					return 1f;
				}
				return 0.2f;
			}
			float num = Mathf.Max(1f, audibleDistance);
			float t = Mathf.Clamp01(Mathf.Max(0f, distance) / num);
			float num2 = 1f - Mathf.SmoothStep(0f, 1f, t);
			if (occluded)
			{
				num2 *= 0.34f;
			}
			if (insideVan)
			{
				num2 *= 0.24f;
			}
			return Mathf.Clamp01(num2);
		}

		internal static float SmoothDirectWeatherMix(float current, float target, float deltaTime)
		{
			current = Mathf.Clamp01(current);
			target = Mathf.Clamp01(target);
			if (deltaTime <= 0f)
			{
				return current;
			}
			float num = ((target > current) ? 1.8f : 0.72f);
			return Mathf.MoveTowards(current, target, deltaTime * num);
		}

		internal static bool IsInsideVan(Transform vanTransform, Vector3 worldPoint)
		{
			if (vanTransform == null)
			{
				return false;
			}
			Vector3 vector = vanTransform.InverseTransformPoint(worldPoint);
			if (Mathf.Abs(vector.x) <= 1.58f && vector.y >= 1.18f && vector.y <= 5.1f && vector.z >= -3.05f)
			{
				return vector.z <= 2.65f;
			}
			return false;
		}

		private static bool IsOccluded(Vector3 from, Vector3 to, Transform listenerRoot, Transform tornadoRoot)
		{
			Vector3 vector = to - from;
			float magnitude = vector.magnitude;
			if (magnitude <= 0.1f)
			{
				return false;
			}
			int num = Physics.RaycastNonAlloc(from, vector / magnitude, OcclusionHits, magnitude, -1, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < num; i++)
			{
				Collider collider = OcclusionHits[i].collider;
				if (!(collider == null))
				{
					Transform transform = collider.transform;
					if ((!(listenerRoot != null) || !transform.IsChildOf(listenerRoot)) && (!(tornadoRoot != null) || !transform.IsChildOf(tornadoRoot)))
					{
						return true;
					}
				}
			}
			return false;
		}
	}
}
