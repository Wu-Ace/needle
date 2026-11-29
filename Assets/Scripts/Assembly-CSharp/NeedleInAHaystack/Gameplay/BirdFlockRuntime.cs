using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class BirdFlockRuntime : MonoBehaviour
	{
		private struct Exposure
		{
			internal ulong Item;

			internal float Seconds;

			internal bool Due;

			internal bool GoesAhead;
		}

		private static BirdFlockRuntime instance;

		private readonly List<BirdAgent> birds = new List<BirdAgent>(3);

		private readonly Dictionary<ulong, Exposure> exposure = new Dictionary<ulong, Exposure>();

		private static readonly RaycastHit[] CoverHits = new RaycastHit[64];

		private HaystackDirector director;

		private int seed;

		private float nextTick;

		private float nextReplenish;

		private float calmSince;

		private float lastTick;

		private System.Random random;

		private GameObject prefab;

		private Bounds mapBounds;

		private Terrain[] terrains;

		private BirdFlightSpace flightSpace;

		internal static bool StormUnsafe
		{
			get
			{
				WeatherHazardDirector active = WeatherHazardDirector.Active;
				if (active != null)
				{
					if (!active.CombinedStormWarningActive && !active.CombinedStormActive && !active.HeavyWindActive)
					{
						return active.CurrentWindStrength >= 0.3f;
					}
					return true;
				}
				return false;
			}
		}

		internal static bool NightRoost
		{
			get
			{
				HaystackDirector haystackDirector = ((instance != null) ? instance.director : null);
				if (haystackDirector == null || !haystackDirector.IsSpawned)
				{
					return false;
				}
				return BirdTheftPolicy.RoostsAtNight((ProceduralCampaignLevel.NightDebugOverride >= 0f) ? Mathf.Clamp01(ProceduralCampaignLevel.NightDebugOverride) : haystackDirector.DailyNightAmount);
			}
		}

		internal static bool StayAway
		{
			get
			{
				if (!StormUnsafe)
				{
					return NightRoost;
				}
				return true;
			}
		}

		private void TickInventoryNeedle(ulong clientId, float elapsed)
		{
			if (!InventoryNeedleAvailable(clientId))
			{
				exposure.Remove(clientId);
				return;
			}
			exposure.TryGetValue(clientId, out var value);
			if (value.Item != ulong.MaxValue)
			{
				value = new Exposure
				{
					Item = ulong.MaxValue
				};
			}
			bool num = BirdTheftPolicy.TickExposure(ref value.Seconds, ref value.Due, ref value.GoesAhead, InventoryNeedleHasSky(clientId), elapsed, objective: true, random);
			exposure[clientId] = value;
			if (!num)
			{
				return;
			}
			BirdAgent birdAgent = null;
			float num2 = float.PositiveInfinity;
			foreach (BirdAgent bird in birds)
			{
				if (bird != null && bird.IsTargetingInventoryNeedle(clientId))
				{
					return;
				}
				if (!(bird == null) && bird.CanSwoop)
				{
					float sqrMagnitude = (bird.transform.position - InventoryNeedlePosition(clientId)).sqrMagnitude;
					if (sqrMagnitude < num2)
					{
						birdAgent = bird;
						num2 = sqrMagnitude;
					}
				}
			}
			birdAgent?.TryBeginInventoryNeedleSwoopServer(clientId);
		}

		private static PhysicsPlayerController InventoryNeedlePlayer(ulong id)
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (!(singleton != null) || !singleton.IsServer || !singleton.ConnectedClients.TryGetValue(id, out var value) || !(value.PlayerObject != null))
			{
				return null;
			}
			return value.PlayerObject.GetComponent<PhysicsPlayerController>();
		}

		internal static bool InventoryNeedleAvailable(ulong id)
		{
			PhysicsPlayerController physicsPlayerController = InventoryNeedlePlayer(id);
			HaystackDirector haystackDirector = HaystackDirector.ForClient(id, server: true);
			if (physicsPlayerController != null && !physicsPlayerController.IsCollapsed && !physicsPlayerController.IsOnRescueRope && haystackDirector != null && haystackDirector.PileMode == SearchPileMode.NeedleInHay)
			{
				return haystackDirector.GetEquippedTool(id) == HayTool.Needle;
			}
			return false;
		}

		internal static Vector3 InventoryNeedlePosition(ulong id)
		{
			PhysicsPlayerController physicsPlayerController = InventoryNeedlePlayer(id);
			if (!(physicsPlayerController != null))
			{
				return Vector3.zero;
			}
			return physicsPlayerController.ServerEyePosition + physicsPlayerController.ServerViewRotation * new Vector3(0.1f, -0.22f, 0.65f);
		}

		internal static bool IsInventoryNeedleTheftDue(ulong id)
		{
			if (instance != null && instance.exposure.TryGetValue(id, out var value) && value.Item == ulong.MaxValue)
			{
				return value.Due;
			}
			return false;
		}

		internal static bool IsInventoryNeedleTheftGoingAhead(ulong id)
		{
			if (instance != null && instance.exposure.TryGetValue(id, out var value) && value.Item == ulong.MaxValue)
			{
				return value.GoesAhead;
			}
			return false;
		}

		internal static bool InventoryNeedleHasSky(ulong id)
		{
			return ClearInventoryRay(InventoryNeedlePosition(id), InventoryNeedlePosition(id) + Vector3.up * 80f, id);
		}

		internal static bool ClearInventoryNeedleApproach(BirdAgent bird, ulong id)
		{
			if (InventoryNeedleHasSky(id))
			{
				return ClearInventoryRay(bird.transform.position, InventoryNeedlePosition(id), id);
			}
			return false;
		}

		private static bool ClearInventoryRay(Vector3 from, Vector3 to, ulong id)
		{
			if (instance?.flightSpace != null && !instance.flightSpace.Clear(from, to, 0.1f))
			{
				return false;
			}
			Vector3 vector = to - from;
			int num = Physics.RaycastNonAlloc(from, vector.normalized, CoverHits, vector.magnitude, -1, QueryTriggerInteraction.Ignore);
			if (num == CoverHits.Length)
			{
				return false;
			}
			for (int i = 0; i < num; i++)
			{
				Collider collider = CoverHits[i].collider;
				if (!(collider == null) && !(collider.GetComponentInParent<BirdAgent>() != null) && !BirdRoaming.IsPlayerBoundary(collider))
				{
					PhysicsPlayerController componentInParent = collider.GetComponentInParent<PhysicsPlayerController>();
					if ((object)componentInParent == null || componentInParent.OwnerClientId != id)
					{
						return false;
					}
				}
			}
			return true;
		}

		// Legacy entry point retained for players built with the original startup table.
		private static void Install() { }

		private void Update()
		{
			if (Time.time < nextTick)
			{
				return;
			}
			float elapsed = ((lastTick > 0f) ? Mathf.Max(0f, Time.time - lastTick) : 0f);
			lastTick = Time.time;
			nextTick = Time.time + 0.5f;
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton == null || !singleton.IsServer || !singleton.IsListening)
			{
				return;
			}
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			if (activeServerDirector == null || !activeServerDirector.IsSpawned)
			{
				return;
			}
			if (activeServerDirector != director || activeServerDirector.LayoutSeed != seed || flightSpace == null || random == null)
			{
				bool flag = activeServerDirector == director && activeServerDirector.LayoutSeed == seed;
				if (!flag)
				{
					foreach (BirdAgent bird in birds)
					{
						if (bird != null && bird.IsSpawned)
						{
							RuntimeNetworkSpawner.DespawnServer(bird.NetworkObject);
						}
					}
				}
				birds.Clear();
				exposure.Clear();
				director = activeServerDirector;
				seed = activeServerDirector.LayoutSeed;
				mapBounds = BirdRoaming.MapBounds(activeServerDirector.gameObject.scene, activeServerDirector.DomeCenterWorld);
				terrains = Terrain.activeTerrains;
				flightSpace = new BirdFlightSpace(director, terrains);
				random = new System.Random(seed ^ 0x42495244);
				if (flag)
				{
					BirdAgent[] array = UnityEngine.Object.FindObjectsByType<BirdAgent>(FindObjectsSortMode.None);
					foreach (BirdAgent birdAgent in array)
					{
						if (birdAgent.IsSpawned && birdAgent.BelongsTo(director))
						{
							birdAgent.Configure(director, mapBounds, seed ^ (int)birdAgent.NetworkObjectId, flightSpace);
							birds.Add(birdAgent);
						}
					}
				}
				calmSince = Time.time - 15f;
				nextReplenish = Time.time + 2f;
				elapsed = 0f;
			}
			birds.RemoveAll((BirdAgent b) => b == null || !b.IsSpawned);
			flightSpace.Refresh();
			if (!flightSpace.PlayArea.HasFence)
			{
				return;
			}
			if (StayAway || director.Phase == HayRunPhase.Victory)
			{
				foreach (BirdAgent bird2 in birds)
				{
					bird2.RetreatServer();
				}
				exposure.Clear();
				calmSince = Time.time;
				nextReplenish = Time.time + 15f;
			}
			else
			{
				if (Time.time - calmSince < 15f || singleton.ConnectedClientsList.Count == 0)
				{
					return;
				}
				int num = Mathf.Clamp(singleton.ConnectedClientsList.Count, 3, 6);
				if (birds.Count < num && Time.time >= nextReplenish)
				{
					if ((object)prefab == null)
					{
						prefab = global::RecoveryArt.LoadModel("Wildlife/Bird");
					}
					if (prefab == null)
					{
						nextReplenish = Time.time + 10f;
						return;
					}
					Vector3 point = BirdRoaming.RandomPoint(mapBounds, random);
					float f = (float)random.NextDouble() * MathF.PI * 2f;
					NetworkObject playerObject = singleton.ConnectedClientsList[birds.Count % singleton.ConnectedClientsList.Count].PlayerObject;
					if (playerObject != null)
					{
						point = playerObject.transform.position + new Vector3(Mathf.Sin(f), 0f, Mathf.Cos(f)) * 30f;
					}
					point = flightSpace.PlayArea.Clamp(point, 8f);
					point.y = flightSpace.CruiseAltitude(point, point, 1f);
					int routeSeed = random.Next();
					NetworkObject networkObject = RuntimeNetworkSpawner.SpawnServer(prefab, point, Quaternion.LookRotation(new Vector3(Mathf.Sin(f), 0f, Mathf.Cos(f))), (GameObject go) =>
					{
						SceneManager.MoveGameObjectToScene(go, director.gameObject.scene);
						go.GetComponent<BirdAgent>().Configure(director, mapBounds, routeSeed, flightSpace);
					});
					if (networkObject != null)
					{
						birds.Add(networkObject.GetComponent<BirdAgent>());
					}
					nextReplenish = Time.time + 1f;
				}
				foreach (NetworkClient connectedClients in singleton.ConnectedClientsList)
				{
					NetworkObject playerObject2 = connectedClients.PlayerObject;
					if (playerObject2 == null)
					{
						continue;
					}
					HandheldItemController component = playerObject2.GetComponent<HandheldItemController>();
					PlayerVitals component2 = playerObject2.GetComponent<PlayerVitals>();
					if (component == null || component2 == null || component2.IsDowned || component2.IsDead)
					{
						exposure.Remove(connectedClients.ClientId);
						continue;
					}
					HayPiecePickup hayPiecePickup = component.GetHeldItem(HandSide.Right) as HayPiecePickup;
					if (!Eligible(hayPiecePickup))
					{
						hayPiecePickup = component.GetHeldItem(HandSide.Left) as HayPiecePickup;
					}
					if (!Eligible(hayPiecePickup))
					{
						TickInventoryNeedle(connectedClients.ClientId, elapsed);
						continue;
					}
					exposure.TryGetValue(connectedClients.ClientId, out var value);
					if (value.Item != hayPiecePickup.NetworkObjectId)
					{
						value = new Exposure
						{
							Item = hayPiecePickup.NetworkObjectId
						};
					}
					bool num2 = BirdTheftPolicy.TickExposure(ref value.Seconds, ref value.Due, ref value.GoesAhead, HasOpenSky(hayPiecePickup), elapsed, hayPiecePickup.IsNeedle, random);
					exposure[connectedClients.ClientId] = value;
					if (!num2)
					{
						continue;
					}
					BirdAgent birdAgent2 = null;
					bool flag2 = false;
					float num3 = float.PositiveInfinity;
					foreach (BirdAgent bird3 in birds)
					{
						if (bird3 != null && bird3.IsTargeting(hayPiecePickup))
						{
							flag2 = true;
							break;
						}
						if (!(bird3 == null) && bird3.CanSwoop)
						{
							float sqrMagnitude = (bird3.transform.position - hayPiecePickup.transform.position).sqrMagnitude;
							if (!(sqrMagnitude >= num3))
							{
								num3 = sqrMagnitude;
								birdAgent2 = bird3;
							}
						}
					}
					if (!flag2 && birdAgent2 != null)
					{
						birdAgent2.TryBeginSwoopServer(hayPiecePickup);
					}
				}
			}
		}

		internal static bool IsTheftDue(HayPiecePickup item)
		{
			if (instance != null && item != null && instance.exposure.TryGetValue(item.HolderClientId, out var value) && value.Item == item.NetworkObjectId)
			{
				return value.Due;
			}
			return false;
		}

		internal static bool IsTheftGoingAhead(HayPiecePickup item)
		{
			if (instance != null && item != null && instance.exposure.TryGetValue(item.HolderClientId, out var value) && value.Item == item.NetworkObjectId)
			{
				return value.GoesAhead;
			}
			return false;
		}

		internal static void NotifyStolen(ulong holderClientId)
		{
			instance?.exposure.Remove(holderClientId);
		}

		private static bool Eligible(HayPiecePickup item)
		{
			if (item != null && item.IsHeld && !item.IsCarriedByBird)
			{
				return BirdTheftPolicy.IsValuable(item.IsNeedle, item.Rarity);
			}
			return false;
		}

		internal static bool HolderIsAlive(HayPiecePickup item)
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (item == null || !item.IsHeld || singleton == null || !singleton.ConnectedClients.TryGetValue(item.HolderClientId, out var value) || value.PlayerObject == null)
			{
				return false;
			}
			PlayerVitals component = value.PlayerObject.GetComponent<PlayerVitals>();
			if (component != null && !component.IsDowned)
			{
				return !component.IsDead;
			}
			return false;
		}

		internal static bool HasClearApproach(BirdAgent bird, HayPiecePickup item)
		{
			if (bird != null && item != null && HasOpenSky(item))
			{
				return ClearRay(bird.transform.position, item.transform.position, bird, item);
			}
			return false;
		}

		internal static bool HasOpenSky(HayPiecePickup item)
		{
			if (item != null)
			{
				return ClearRay(item.transform.position, item.transform.position + Vector3.up * 80f, null, item);
			}
			return false;
		}

		private static bool ClearRay(Vector3 from, Vector3 to, BirdAgent bird, HayPiecePickup item)
		{
			if (instance?.flightSpace != null && !instance.flightSpace.Clear(from, to, 0.1f))
			{
				return false;
			}
			Vector3 vector = to - from;
			int num = Physics.RaycastNonAlloc(from, vector.normalized, CoverHits, vector.magnitude, -1, QueryTriggerInteraction.Ignore);
			if (num == CoverHits.Length)
			{
				return false;
			}
			for (int i = 0; i < num; i++)
			{
				Collider collider = CoverHits[i].collider;
				if (!(collider == null) && !(collider.GetComponentInParent<BirdAgent>() != null) && !(collider.GetComponentInParent<HayPiecePickup>() == item) && !BirdRoaming.IsPlayerBoundary(collider))
				{
					PhysicsPlayerController componentInParent = collider.GetComponentInParent<PhysicsPlayerController>();
					if (!(componentInParent != null) || componentInParent.OwnerClientId != item.HolderClientId)
					{
						return false;
					}
				}
			}
			return true;
		}
	}
}
