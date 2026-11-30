using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using Unity.Profiling;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class OutdoorWindField : MonoBehaviour
	{
		private static readonly ProfilerMarker PhysicsMarker = new ProfilerMarker(ProfilerCategory.Scripts, "Needle.Weather.OutdoorWindPhysics");

		private const float BodyCacheRefreshSeconds = 0.75f;

		private const float EventAccelerationMultiplier = 10.5f;

		private const float MaximumPhysicalAcceleration = 24f;

		private const float PropDownwindSpeedCap = 12f;

		private const float PlayerDriftScale = 0.62f;

		private const float PlayerDriftSpeedCap = 8.5f;

		private const int SettledHayWakeBudgetPerTick = 40;

		private const double GustCycleSeconds = 13.0;

		private readonly List<StormPhysicsBody> cachedBodies = new List<StormPhysicsBody>(256);

		private readonly List<PhysicsPlayerController> windPlayers = new List<PhysicsPlayerController>(8);

		private readonly HashSet<PhysicsPlayerController> shelteredPlayers = new HashSet<PhysicsPlayerController>();

		private float nextBodyCacheRefreshAt;

		private long lastTossedGustCycle = long.MinValue;

		[SerializeField]
		private bool windEnabled;

		[SerializeField]
		private Vector3 direction = Vector3.right;

		[SerializeField]
		[Min(0f)]
		private float acceleration;

		[SerializeField]
		private Vector3 volumeSize = new Vector3(224f, 48f, 224f);

		private bool suppressLegacyNightWind;

		public bool WindEnabled => windEnabled;

		public Vector3 Direction => direction;

		public float Acceleration => acceleration;

		public bool SuppressesLegacyNightWind => suppressLegacyNightWind;

		public static float GlobalNightStrength { get; set; }

		public void ConfigureRuntime(bool enabled, Vector3 configuredDirection, float configuredAcceleration, Vector3 configuredVolumeSize, bool suppressNightWind = false)
		{
			bool num = windEnabled && acceleration > 0.001f;
			windEnabled = enabled;
			configuredDirection.y = 0f;
			direction = ((configuredDirection.sqrMagnitude > 0.001f) ? configuredDirection.normalized : Vector3.right);
			acceleration = Mathf.Max(0f, configuredAcceleration);
			suppressLegacyNightWind = suppressNightWind;
			volumeSize = new Vector3(Mathf.Max(1f, configuredVolumeSize.x), Mathf.Max(1f, configuredVolumeSize.y), Mathf.Max(1f, configuredVolumeSize.z));
			if (num && (!windEnabled || acceleration <= 0.001f))
			{
				ClearPlayerWindDriftServer();
				shelteredPlayers.Clear();
				lastTossedGustCycle = long.MinValue;
			}
		}

		private void FixedUpdate()
		{
			using (PhysicsMarker.Auto())
			{
				float num = (suppressLegacyNightWind ? 0f : Mathf.Clamp01(GlobalNightStrength));
				if ((!windEnabled || acceleration <= 0f) && num <= 0.02f)
				{
					return;
				}
				NetworkManager singleton = NetworkManager.Singleton;
				if (singleton != null && singleton.IsListening && !singleton.IsServer)
				{
					return;
				}
				float gustMultiplier = (suppressLegacyNightWind ? 1f : ComputeGustMultiplier(Time.time, base.transform.position));
				float num2 = ResolvePhysicalAcceleration(ResolveBaseAcceleration(windEnabled, acceleration, GlobalNightStrength, suppressLegacyNightWind), suppressLegacyNightWind, gustMultiplier);
				if (num2 <= 0.001f)
				{
					return;
				}
				double val = ((NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening) ? NetworkManager.Singleton.ServerTime.Time : Time.unscaledTimeAsDouble);
				long num3 = (long)Math.Floor(Math.Max(0.0, val) / 13.0);
				bool flag = num2 >= 2.5f && num3 != lastTossedGustCycle;
				if (flag)
				{
					lastTossedGustCycle = num3;
				}
				if (Time.unscaledTime >= nextBodyCacheRefreshAt)
				{
					if (NeedleGameMode.ProjectEnabled && suppressLegacyNightWind)
					{
						PhysicsPlayerController.CopySpawnedPlayers(windPlayers);
						cachedBodies.Clear();
						foreach (PhysicsPlayerController windPlayer in windPlayers)
						{
							if (windPlayer != null)
							{
								cachedBodies.Add(new StormPhysicsBody(windPlayer.GetComponent<Rigidbody>()));
							}
						}
					}
					else
					{
						StormPhysicsRegistry.CopyActiveBodyMetadata(cachedBodies);
					}
					nextBodyCacheRefreshAt = Time.unscaledTime + 0.75f;
				}
				int num4 = CrewRagdoll.ExcludeFrom(-1);
				Bounds bounds = new Bounds(base.transform.position + Vector3.up * (volumeSize.y * 0.5f - 8f), volumeSize);
				HaystackDirector haystack = (NeedleGameMode.ProjectEnabled ? HaystackDirector.ActiveServerDirector : null);
				TornadoAgent activeServerTornado = TornadoAgent.ActiveServerTornado;
				int num5 = 40;
				for (int i = 0; i < cachedBodies.Count; i++)
				{
					StormPhysicsBody stormPhysicsBody = cachedBodies[i];
					Rigidbody body = stormPhysicsBody.Body;
					if (body == null || (num4 & (1 << body.gameObject.layer)) == 0 || !bounds.Contains(body.worldCenterOfMass))
					{
						continue;
					}
					Vector3 worldCenterOfMass = body.worldCenterOfMass;
					bool flag2 = activeServerTornado != null && activeServerTornado.OwnsForceAt(worldCenterOfMass);
					Vector3 vector = ((activeServerTornado != null) ? activeServerTornado.GetCoherentWindDirection(worldCenterOfMass) : direction);
					PhysicsPlayerController player = stormPhysicsBody.Player;
					if (player != null)
					{
						if (!IsEligiblePlayer(player))
						{
							continue;
						}
						if (flag2)
						{
							shelteredPlayers.Remove(player);
						}
						else if (IsPlayerSheltered(haystack, activeServerTornado, player))
						{
							if (shelteredPlayers.Add(player))
							{
								player.ServerClearWindDrift();
							}
						}
						else
						{
							shelteredPlayers.Remove(player);
							player.ServerCommandWindDrift(vector * ComputePlayerDriftSpeed(num2));
						}
					}
					else
					{
						if (NeedleGameMode.ProjectEnabled && suppressLegacyNightWind)
						{
							continue;
						}
						HayPiecePickup hay = stormPhysicsBody.Hay;
						HandheldItem item = stormPhysicsBody.Item;
						HayWheelbarrowVehicle wheelbarrow = stormPhysicsBody.Wheelbarrow;
						GrabbableBody grabbable = stormPhysicsBody.Grabbable;
						if (!IsEligibleStormProp(item, wheelbarrow, grabbable) || flag2 || IsBodySheltered(haystack, activeServerTornado, body))
						{
							continue;
						}
						if (body.isKinematic && hay != null && hay.IsWorldPickup && num5 > 0)
						{
							num5--;
							hay.WakeForToolServer(vector * 0.35f, Vector3.zero);
						}
						if (!body.isKinematic)
						{
							float currentDownwindSpeed = Vector3.Dot(body.linearVelocity, vector);
							float num6 = ComputeSafeAcceleration(num2 * ResolvePropWindResponse(body.mass), currentDownwindSpeed, 12f, Time.fixedDeltaTime);
							if (num6 > 0f)
							{
								body.AddForce(vector * num6, ForceMode.Acceleration);
							}
							if (flag)
							{
								float num7 = Mathf.Lerp(1.65f, 0.58f, Mathf.InverseLerp(2f, 55f, body.mass));
								body.AddForce(vector * num7 + Vector3.up * num7 * 0.38f, ForceMode.VelocityChange);
								body.AddTorque(Vector3.Cross(Vector3.up, vector) * num7 * 0.42f, ForceMode.VelocityChange);
							}
						}
					}
				}
			}
		}

		private static bool IsEligibleStormProp(HandheldItem item, HayWheelbarrowVehicle wheelbarrow, GrabbableBody grabbable)
		{
			if (item != null)
			{
				if (!item.IsSpawned || !item.IsWorldPickup)
				{
					return false;
				}
				if (item is HayInventoryWorldItem { Tool: HayTool.Conveyor, ToolActive: not false })
				{
					return false;
				}
				return true;
			}
			if (wheelbarrow != null)
			{
				if (wheelbarrow.IsSpawned)
				{
					if (!(grabbable == null))
					{
						return !grabbable.HasAnyReservation;
					}
					return true;
				}
				return false;
			}
			if (grabbable != null)
			{
				return !grabbable.HasAnyReservation;
			}
			return false;
		}

		private static bool IsPlayerSheltered(HaystackDirector haystack, TornadoAgent tornado, PhysicsPlayerController player)
		{
			if (player == null || player.Body == null)
			{
				return false;
			}
			Vector3 position = player.Body.position;
			Vector3 serverEyePosition = player.ServerEyePosition;
			if (haystack != null && haystack.IsStormSheltered(position, serverEyePosition, 0.42f))
			{
				return true;
			}
			Vector3 worldSample = Vector3.Lerp(player.Body.worldCenterOfMass, serverEyePosition, 0.62f);
			if (tornado != null)
			{
				return tornado.IsShelteredByObstacle(worldSample, player.transform, player.Body);
			}
			return false;
		}

		private static bool IsBodySheltered(HaystackDirector haystack, TornadoAgent tornado, Rigidbody body)
		{
			if (body == null)
			{
				return false;
			}
			Vector3 worldCenterOfMass = body.worldCenterOfMass;
			if (haystack != null && haystack.IsStormSheltered(worldCenterOfMass - Vector3.up * 0.2f, worldCenterOfMass + Vector3.up * 0.28f, 0.22f))
			{
				return true;
			}
			if (tornado != null)
			{
				return tornado.IsShelteredByObstacle(worldCenterOfMass, body.transform, body);
			}
			return false;
		}

		public static bool ShouldApplyGustToss(long gustCycle, ulong networkObjectId)
		{
			long num = (gustCycle * -7046029254386353131L) ^ (long)(networkObjectId + 7146057691288625177L);
			long num2 = (long)((ulong)num ^ ((ulong)num >> 30)) * -4658895280553007687L;
			long num3 = (long)((ulong)num2 ^ ((ulong)num2 >> 27)) * -7723592293110705685L;
			return (((ulong)num3 ^ ((ulong)num3 >> 31)) & 0xFFFF) < 22937;
		}

		public void ClearPlayerWindDriftServer()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton != null && singleton.IsListening && !singleton.IsServer)
			{
				return;
			}
			PhysicsPlayerController[] array = UnityEngine.Object.FindObjectsByType<PhysicsPlayerController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
			foreach (PhysicsPlayerController physicsPlayerController in array)
			{
				if (physicsPlayerController != null && physicsPlayerController.IsSpawned && physicsPlayerController.IsServer)
				{
					physicsPlayerController.ServerClearWindDrift();
				}
			}
		}

		public static float ResolvePhysicalAcceleration(float configuredBaseAcceleration, bool eventDirectorOwned, float gustMultiplier)
		{
			if (!float.IsFinite(configuredBaseAcceleration) || !float.IsFinite(gustMultiplier))
			{
				return 0f;
			}
			float num = (eventDirectorOwned ? 10.5f : 1f);
			return Mathf.Clamp(Mathf.Max(0f, configuredBaseAcceleration) * num * Mathf.Clamp(gustMultiplier, 0.5f, 1.75f), 0f, 24f);
		}

		public static float ComputePlayerDriftSpeed(float physicalAcceleration)
		{
			if (!float.IsFinite(physicalAcceleration))
			{
				return 0f;
			}
			return Mathf.Clamp(Mathf.Max(0f, physicalAcceleration) * 0.62f, 0f, 8.5f);
		}

		public static float ResolvePropWindResponse(float mass)
		{
			if (!float.IsFinite(mass) || mass <= 0f)
			{
				return 0f;
			}
			return Mathf.Lerp(1.2f, 0.62f, Mathf.InverseLerp(3f, 48f, mass));
		}

		public static float ComputeSafeAcceleration(float requestedAcceleration, float currentDownwindSpeed, float speedCap, float fixedDeltaTime)
		{
			if (!float.IsFinite(requestedAcceleration) || !float.IsFinite(currentDownwindSpeed) || !float.IsFinite(speedCap) || !float.IsFinite(fixedDeltaTime) || fixedDeltaTime <= 0f || speedCap <= 0f)
			{
				return 0f;
			}
			float num = speedCap - currentDownwindSpeed;
			return Mathf.Clamp(Mathf.Max(0f, requestedAcceleration), 0f, Mathf.Max(0f, num / fixedDeltaTime));
		}

		private static float ComputeGustMultiplier(float time, Vector3 position)
		{
			float num = Mathf.PerlinNoise(time * 0.075f, position.x * 0.013f);
			float num2 = Mathf.PerlinNoise(position.z * 0.017f, time * 0.19f + 31.7f);
			float num3 = Mathf.Clamp01(num * 0.72f + num2 * 0.28f);
			return Mathf.Lerp(0.62f, 1.68f, num3 * num3 * (3f - 2f * num3));
		}

		public static float ResolveBaseAcceleration(bool configuredWindEnabled, float configuredAcceleration, float globalNightStrength, bool suppressNightWind)
		{
			float num = (configuredWindEnabled ? Mathf.Max(0f, configuredAcceleration) : 0f);
			if (suppressNightWind)
			{
				return num;
			}
			float num2 = Mathf.Clamp01(globalNightStrength);
			return num * (1f + num2 * 1.4f) + num2 * 1.15f;
		}

		private static bool IsEligiblePlayer(PhysicsPlayerController player)
		{
			if (player.IsSpawned && player.Body != null && !player.IsDeveloperSpectator && !player.IsBodyHeldKinematic && !player.IsCollapsed && !player.IsExternallyDriven && !LadderItem.IsPlayerClimbingServer(player))
			{
				return !IndoorStageRope.IsPlayerClimbingServer(player);
			}
			return false;
		}
	}
}
