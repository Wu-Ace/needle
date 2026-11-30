using System;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class TornadoDirector : MonoBehaviour
	{
		private const uint TornadoSeedSalt = 1889194213u;

		[SerializeField]
		private GameObject tornadoPrefab;

		[SerializeField]
		private Transform towerRoot;

		[Tooltip("Quiet time before the first legacy crossing can arrive, in seconds.")]
		[SerializeField]
		[Min(0f)]
		private float firstCrossingDelay = 170f;

		[SerializeField]
		[Min(30f)]
		private float minimumSecondsBetween = 240f;

		[SerializeField]
		[Min(30f)]
		private float maximumSecondsBetween = 420f;

		[SerializeField]
		[Min(0f)]
		private float heartScatter = 16f;

		private System.Random scheduleRandom;

		private double nextCrossingTime = double.MaxValue;

		private NetworkObject activeTornado;

		private bool primed;

		private uint primedForContentSeed;

		private bool needleStormLaunched;

		private int launchedNeedleStormIndex = -1;

		private NetworkObject streamerTornado;

		private static bool ChillRun => HaystackDirector.ActiveServerDirector?.IsChill ?? false;

		public void Configure(GameObject prefab, Transform tower)
		{
			tornadoPrefab = prefab;
			towerRoot = tower;
		}

		internal void DespawnAfterCrewRecoveryServer()
		{
			if (!(NetworkManager.Singleton == null) && NetworkManager.Singleton.IsServer)
			{
				if (activeTornado != null && activeTornado.IsSpawned)
				{
					RuntimeNetworkSpawner.DespawnServer(activeTornado);
				}
				activeTornado = null;
				if (streamerTornado != null && streamerTornado.IsSpawned)
				{
					RuntimeNetworkSpawner.DespawnServer(streamerTornado);
				}
				streamerTornado = null;
				needleStormLaunched = false;
			}
		}

		private void Update()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (!(singleton == null) && singleton.IsListening)
			{
				if (!singleton.IsServer)
				{
					base.enabled = false;
				}
				else if (NeedleGameMode.ProjectEnabled)
				{
					TickNeedleStormServer();
				}
				else
				{
					TickLegacyCrossingServer(singleton);
				}
			}
		}

		private void TickNeedleStormServer()
		{
			WeatherHazardDirector weatherHazardDirector = WeatherHazardDirector.Active ?? WeatherHazardDirector.EnsureInstalled();
			int num;
			if (!ChillRun || (weatherHazardDirector != null && weatherHazardDirector.ChatStormRunning))
			{
				HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
				if ((object)activeServerDirector == null || !activeServerDirector.RescueActive)
				{
					HaystackDirector activeServerDirector2 = HaystackDirector.ActiveServerDirector;
					if (((object)activeServerDirector2 == null || !activeServerDirector2.IsRoyaleMatch) && weatherHazardDirector != null)
					{
						num = (weatherHazardDirector.CombinedStormActive ? 1 : 0);
						if (num != 0 && needleStormLaunched && launchedNeedleStormIndex != Mathf.Max(0, weatherHazardDirector.ActiveNeedleStormIndex))
						{
							if (activeTornado != null && activeTornado.IsSpawned)
							{
								RuntimeNetworkSpawner.DespawnServer(activeTornado);
							}
							activeTornado = null;
							needleStormLaunched = false;
						}
						goto IL_00be;
					}
				}
			}
			num = 0;
			goto IL_00be;
			IL_00be:
			if (num == 0)
			{
				needleStormLaunched = false;
				if (activeTornado != null && activeTornado.IsSpawned)
				{
					TornadoAgent component = activeTornado.GetComponent<TornadoAgent>();
					component?.BeginDissipationServer();
					if (component == null || component.ReadyToDespawnServer)
					{
						RuntimeNetworkSpawner.DespawnServer(activeTornado);
						activeTornado = null;
					}
				}
				else
				{
					activeTornado = null;
				}
			}
			else
			{
				if ((activeTornado != null && activeTornado.IsSpawned) || needleStormLaunched || tornadoPrefab == null || (streamerTornado != null && streamerTornado.IsSpawned))
				{
					return;
				}
				HaystackDirector haystack = HaystackDirector.ActiveServerDirector;
				Vector3 roamCenter = ((haystack != null) ? haystack.DomeCenterWorld : base.transform.position);
				float num2 = ((haystack != null) ? haystack.DomeRadius : 24f);
				float roamRadius = Mathf.Clamp(num2 + 30f, 46f, 82f);
				int eventIndex = (launchedNeedleStormIndex = Mathf.Max(0, weatherHazardDirector.ActiveNeedleStormIndex));
				uint num3 = ((haystack != null) ? ((uint)haystack.LayoutSeed) : StableSceneSeed());
				uint tornadoSeed = MixSeed(num3 ^ 0x709AD0E5, (uint)eventIndex);
				Vector3 spawnPoint = ResolveNeedleStormEntryPosition(roamCenter, roamRadius, tornadoSeed);
				if (TerrainSandService.TryGetTerrainHeight(spawnPoint, out var height))
				{
					spawnPoint.y = height;
				}
				activeTornado = RuntimeNetworkSpawner.SpawnServer(tornadoPrefab, spawnPoint, Quaternion.identity, (GameObject instance) =>
				{
					TornadoAgent component2 = instance.GetComponent<TornadoAgent>();
					if (component2 != null)
					{
						component2.ConfigureStormServer(roamCenter, roamRadius, tornadoSeed, spawnPoint, haystack != null && haystack.DailyQuota.IsFinalStorm);
					}
				});
				needleStormLaunched = activeTornado != null;
			}
		}

		private static Vector3 ResolveNeedleStormEntryPosition(Vector3 roamCenter, float roamRadius, uint seed)
		{
			// Chat weather uses this entry too. Spawn near the current player instead
			// of making them wait for the tornado to travel in from outside the fence.
			var manager = NetworkManager.Singleton;
			var player = manager != null ? manager.LocalClient?.PlayerObject : null;
			if (player == null && manager != null && manager.IsServer)
			{
				foreach (var client in manager.ConnectedClientsList)
				{
					if (client.PlayerObject == null) continue;
					player = client.PlayerObject;
					break;
				}
			}
			if (player != null)
			{
				Vector3 forward = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up);
				if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
				return player.transform.position + forward.normalized * 12f;
			}
			Vector3 vector = Vector3.ProjectOnPlane(TornadoAgent.EvaluateStormPosition(roamCenter, roamRadius, 0f, seed) - roamCenter, Vector3.up);
			if (vector.sqrMagnitude < 0.001f)
			{
				vector = Vector3.right;
			}
			vector.Normalize();
			Vector3 vector2 = roamCenter;
			float num = Mathf.Max(24f, roamRadius + 20f);
			GameObject gameObject = GameObject.Find("Play Area Fence");
			if (gameObject != null)
			{
				vector2 = gameObject.transform.position;
				float num2 = float.PositiveInfinity;
				Collider[] componentsInChildren = gameObject.GetComponentsInChildren<Collider>(includeInactive: true);
				foreach (Collider collider in componentsInChildren)
				{
					if (!(collider == null) && collider.name.Contains("Fence Safety Wall"))
					{
						float magnitude = Vector3.ProjectOnPlane(collider.bounds.center - vector2, Vector3.up).magnitude;
						if (magnitude > 1f)
						{
							num2 = Mathf.Min(num2, magnitude);
						}
					}
				}
				if (float.IsFinite(num2))
				{
					num = num2;
				}
			}
			return vector2 + vector * (num + 14f);
		}

		private void TickLegacyCrossingServer(NetworkManager manager)
		{
			if (ChillRun)
			{
				return;
			}
			ProceduralCampaignLevel proceduralCampaignLevel = ProceduralCampaignLevel.FindForScene(this);
			if (proceduralCampaignLevel == null || tornadoPrefab == null || !TerrainSandService.TryGetTerrainHeight(base.transform.position, out var _))
			{
				return;
			}
			if (primed && primedForContentSeed != proceduralCampaignLevel.ActiveRecipe.ContentSeed)
			{
				primed = false;
				nextCrossingTime = double.MaxValue;
			}
			if (!primed)
			{
				primed = true;
				primedForContentSeed = proceduralCampaignLevel.ActiveRecipe.ContentSeed;
				if (!proceduralCampaignLevel.ActiveRecipe.HasWind)
				{
					nextCrossingTime = double.MaxValue;
					return;
				}
				scheduleRandom = new System.Random((int)(proceduralCampaignLevel.ActiveRecipe.ContentSeed ^ 0x709AD0E5));
				nextCrossingTime = manager.ServerTime.Time + (double)firstCrossingDelay + (double)((float)scheduleRandom.NextDouble() * 60f);
			}
			else if ((!(activeTornado != null) || !activeTornado.IsSpawned) && !(manager.ServerTime.Time < nextCrossingTime))
			{
				LaunchLegacyCrossingServer();
				nextCrossingTime = manager.ServerTime.Time + (double)Mathf.Lerp(minimumSecondsBetween, maximumSecondsBetween, (float)scheduleRandom.NextDouble());
			}
		}

		private void LaunchLegacyCrossingServer()
		{
			Terrain activeTerrain = Terrain.activeTerrain;
			if (activeTerrain == null)
			{
				return;
			}
			Vector3 size = activeTerrain.terrainData.size;
			Vector3 vector = activeTerrain.transform.position + new Vector3(size.x * 0.5f, 0f, size.z * 0.5f);
			float num = Mathf.Min(size.x, size.z) * 0.5f + 14f;
			Vector3 b = ((towerRoot != null) ? towerRoot.position : vector);
			Vector3 vector2 = Vector3.Lerp(base.transform.position, b, (float)scheduleRandom.NextDouble());
			float f = (float)scheduleRandom.NextDouble() * MathF.PI * 2f;
			vector2 += new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * ((float)scheduleRandom.NextDouble() * heartScatter);
			float f2 = (float)scheduleRandom.NextDouble() * MathF.PI * 2f;
			Vector3 vector3 = new Vector3(Mathf.Cos(f2), 0f, Mathf.Sin(f2));
			Vector3 entry = vector + vector3 * num;
			Vector3 vector4 = Vector3.ProjectOnPlane(vector2 - entry, Vector3.up);
			if (vector4.sqrMagnitude < 0.001f)
			{
				vector4 = Vector3.forward;
			}
			Vector3 exit = vector2 + vector4.normalized * num;
			uint meander = (uint)scheduleRandom.Next();
			activeTornado = RuntimeNetworkSpawner.SpawnServer(tornadoPrefab, entry, Quaternion.identity, (GameObject instance) =>
			{
				TornadoAgent component = instance.GetComponent<TornadoAgent>();
				if (component != null)
				{
					component.ConfigureServer(entry, exit, meander);
				}
			});
		}

		internal bool LaunchStreamerTornadoServer()
		{
			if (tornadoPrefab == null || (activeTornado != null && activeTornado.IsSpawned) || (streamerTornado != null && streamerTornado.IsSpawned) || TornadoAgent.ActiveServerTornado != null)
			{
				return false;
			}
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			Vector3 vector = ((activeServerDirector != null) ? activeServerDirector.DomeCenterWorld : base.transform.position);
			float num = ((activeServerDirector != null) ? activeServerDirector.DomeRadius : 24f) + 40f;
			System.Random random = new System.Random((int)DateTime.UtcNow.Ticks);
			float f = (float)random.NextDouble() * MathF.PI * 2f;
			Vector3 vector2 = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f));
			Vector3 entry = ResolveNeedleStormEntryPosition(vector, num, (uint)random.Next());
			Vector3 exit = vector - vector2 * num;
			if (TerrainSandService.TryGetTerrainHeight(entry, out var height))
			{
				entry.y = height;
			}
			uint meander = (uint)random.Next();
			streamerTornado = RuntimeNetworkSpawner.SpawnServer(tornadoPrefab, entry, Quaternion.identity, (GameObject instance) =>
			{
				TornadoAgent component = instance.GetComponent<TornadoAgent>();
				if (component != null)
				{
					component.ConfigureServer(entry, exit, meander);
				}
			});
			return streamerTornado != null;
		}

		private uint StableSceneSeed()
		{
			uint num = 2166136261u;
			string text = base.gameObject.scene.name ?? string.Empty;
			for (int i = 0; i < text.Length; i++)
			{
				num ^= text[i];
				num *= 16777619;
			}
			if (num != 0)
			{
				return num;
			}
			return 1u;
		}

		private static uint MixSeed(uint seed, uint eventIndex)
		{
			uint num = seed ^ (uint)((int)eventIndex + -1640531527 + (int)(seed << 6) + (int)(seed >> 2));
			num ^= num >> 16;
			num *= 2146121005;
			num ^= num >> 15;
			num *= 2221713035u;
			num ^= num >> 16;
			if (num != 0)
			{
				return num;
			}
			return 1u;
		}
	}
}

