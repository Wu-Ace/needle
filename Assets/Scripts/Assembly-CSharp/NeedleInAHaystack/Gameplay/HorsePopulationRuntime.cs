using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class HorsePopulationRuntime : MonoBehaviour
	{
		private const uint HorseSeedSalt = 1213157971u;

		private const uint RestoredHorseSeedSalt = 1396786248u;

		private const string HorseResourcePath = "Wildlife/Horse";

		private const float FenceClearance = 10f;

		private const float BandWidth = 16f;

		private const float DomeClearance = 22f;

		private static HorsePopulationRuntime instance;

		private readonly List<NetworkObject> spawnedHorses = new List<NetworkObject>(2);

		private readonly List<HorseNpcItem> recoveryHorses = new List<HorseNpcItem>(4);

		private readonly Collider[] clearanceHits = new Collider[16];

		private uint releasedForContentSeed;

		private int releasedForSceneHandle;

		private int releasedCount;

		private bool released;

		private bool warnedMissingPrefab;

		private float nextAttemptAt;

		private float nextExtraHorseRollAt;

		private int recoverySequence;

		private readonly List<HorseNpcItem> livingHorses = new List<HorseNpcItem>(4);

		private ProceduralCampaignLevel cachedLevel;

		private Terrain[] cachedTerrains = Array.Empty<Terrain>();

		private WildlifePlayArea playArea;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void EnsureRuntime()
		{
			if (!(instance != null))
			{
				GameObject obj = new GameObject("Horse Population Runtime");
				UnityEngine.Object.DontDestroyOnLoad(obj);
				instance = obj.AddComponent<HorsePopulationRuntime>();
			}
		}

		private void OnEnable()
		{
			SceneManager.sceneLoaded += HandleSceneLoaded;
		}

		private void OnDisable()
		{
			SceneManager.sceneLoaded -= HandleSceneLoaded;
		}

		private void HandleSceneLoaded(Scene _, LoadSceneMode __)
		{
			released = false;
			releasedForSceneHandle = 0;
			releasedForContentSeed = 0u;
			releasedCount = 0;
			spawnedHorses.Clear();
			nextAttemptAt = 0f;
			nextExtraHorseRollAt = 0f;
			recoverySequence = 0;
			cachedLevel = null;
			cachedTerrains = Array.Empty<Terrain>();
			playArea = null;
		}

		private void Update()
		{
			if (Time.unscaledTime < nextAttemptAt)
			{
				return;
			}
			nextAttemptAt = Time.unscaledTime + 0.75f;
			PruneDestroyed();
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton == null || !singleton.IsListening || !singleton.IsServer)
			{
				return;
			}
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			if (activeServerDirector == null || !activeServerDirector.IsSpawned || !FullGameFeatures.Enabled || activeServerDirector.IsCompetitive)
			{
				return;
			}
			int num = activeServerDirector.gameObject.scene.handle;
			if (cachedLevel == null || cachedLevel.gameObject.scene.handle != num)
			{
				cachedLevel = UnityEngine.Object.FindFirstObjectByType<ProceduralCampaignLevel>();
			}
			if (cachedLevel == null)
			{
				return;
			}
			uint contentSeed = cachedLevel.ActiveRecipe.ContentSeed;
			if (released && releasedForSceneHandle == num && releasedForContentSeed == contentSeed && (spawnedHorses.Count > 0 || releasedCount == 0))
			{
				RecoverLostHorsesServer(activeServerDirector);
				MaintainHorsesServer(activeServerDirector);
				return;
			}
			if (cachedTerrains == null || cachedTerrains.Length == 0)
			{
				cachedTerrains = Terrain.activeTerrains;
			}
			if (cachedTerrains == null || cachedTerrains.Length == 0)
			{
				return;
			}
			playArea = WildlifePlayArea.Capture(activeServerDirector.DomeCenterWorld, 70f);
			if (HorsePopulationPolicy.MayRelease(FullGameFeatures.Enabled, activeServerDirector.IsCompetitive, playArea.HasFence))
			{
				DespawnTrackedServer();
				if (ReleaseServer(activeServerDirector, cachedTerrains, contentSeed))
				{
					released = true;
					releasedForSceneHandle = num;
					releasedForContentSeed = contentSeed;
					nextExtraHorseRollAt = Time.unscaledTime + 300f;
				}
			}
		}

		private void MaintainHorsesServer(HaystackDirector director)
		{
			if (playArea == null || !playArea.HasFence)
			{
				return;
			}
			HorseNpcItem.CopySpawnedHorses(livingHorses);
			int num = 0;
			foreach (HorseNpcItem livingHorse in livingHorses)
			{
				if (livingHorse != null && !livingHorse.IsDead && livingHorse.gameObject.scene == director.gameObject.scene)
				{
					num++;
				}
			}
			livingHorses.Clear();
			int num2 = HorsePopulationPolicy.Shortfall(num);
			if (num2 > 0)
			{
				for (int i = 0; i < num2; i++)
				{
					SpawnWildHorseServer(director);
				}
			}
			else if (!(Time.unscaledTime < nextExtraHorseRollAt))
			{
				nextExtraHorseRollAt = Time.unscaledTime + 300f;
				System.Random random = new System.Random((int)(releasedForContentSeed ^ 0x484F5253) + ++recoverySequence * 7919);
				if (HorsePopulationPolicy.ShouldAddHorse(num, random.NextDouble()))
				{
					SpawnWildHorseServer(director);
				}
			}
		}

		private bool SpawnWildHorseServer(HaystackDirector director)
		{
			GameObject gameObject = global::RecoveryArt.LoadModel("Wildlife/Horse");
			if (cachedTerrains == null || cachedTerrains.Length == 0)
			{
				cachedTerrains = Terrain.activeTerrains;
			}
			if (gameObject == null || gameObject.GetComponent<HorseNpcItem>() == null || cachedTerrains == null || cachedTerrains.Length == 0)
			{
				return false;
			}
			System.Random random = new System.Random((int)(releasedForContentSeed ^ 0x484F5253) + ++recoverySequence * 7919);
			for (int i = 0; i < 64; i++)
			{
				if (TryDrawSafeSpot(director, cachedTerrains, random, out var spot))
				{
					int seed = random.Next();
					NetworkObject networkObject = RuntimeNetworkSpawner.SpawnServer(gameObject, spot, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), (GameObject actor) =>
					{
						actor.GetComponent<HorseNpcItem>()?.ConfigureBeforeSpawnServer(spot, seed, tamed: false, fromSave: false);
					});
					if (!(networkObject == null))
					{
						spawnedHorses.Add(networkObject);
						return true;
					}
				}
			}
			return false;
		}

		private bool ReleaseServer(HaystackDirector director, Terrain[] terrains, uint contentSeed)
		{
			GameObject gameObject = global::RecoveryArt.LoadModel("Wildlife/Horse");
			if (gameObject == null || gameObject.GetComponent<HorseNpcItem>() == null)
			{
				if (!warnedMissingPrefab)
				{
					Debug.LogWarning("Horse population is waiting for the authored Resources/Wildlife/Horse prefab (Tools/Needle in a Haystack/Build Horse NPC).");
				}
				warnedMissingPrefab = true;
				return false;
			}
			if (TryReleaseSavedHorsesServer(director, terrains, gameObject, contentSeed))
			{
				releasedCount = spawnedHorses.Count;
				return true;
			}
			System.Random random = new System.Random((int)(contentSeed ^ 0x484F5253));
			int num = HorsePopulationPolicy.ResolveCount(random.NextDouble());
			ResolvePlayArea(director, out var center, out var radius);
			PigPopulationSpawnPolicy.ResolveInsideFenceAnnulus(radius, 10f, 16f, out var minimumRadius, out var maximumRadius);
			int num2 = 0;
			for (int i = 0; i < num * 32; i++)
			{
				if (num2 >= num)
				{
					break;
				}
				float f = (float)random.NextDouble() * MathF.PI * 2f;
				float num3 = Mathf.Lerp(minimumRadius, maximumRadius, (float)random.NextDouble());
				Vector3 spot = center + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * num3;
				int horseSeed = random.Next();
				float num4 = (float)random.NextDouble() * 360f;
				if (playArea != null && playArea.Contains(spot, 10f) && PigPopulationSpawnPolicy.IsSpawnPointAllowed(spot, center, maximumRadius, director.DomeCenterWorld, director.DomeRadius + 22f) && TryGroundSpot(terrains, ref spot, num4))
				{
					NetworkObject networkObject = RuntimeNetworkSpawner.SpawnServer(gameObject, spot, Quaternion.Euler(0f, num4, 0f), (GameObject actor) =>
					{
						actor.GetComponent<HorseNpcItem>()?.ConfigureBeforeSpawnServer(spot, horseSeed, tamed: false, fromSave: false);
					});
					if (!(networkObject == null))
					{
						spawnedHorses.Add(networkObject);
						num2++;
					}
				}
			}
			releasedCount = num2;
			return true;
		}

		private bool TryReleaseSavedHorsesServer(HaystackDirector director, Terrain[] terrains, GameObject prefab, uint contentSeed)
		{
			List<NeedleHorseSaveData> list = director.TakeRestoredHorsesServer();
			if (list == null || list.Count == 0)
			{
				return false;
			}
			System.Random random = new System.Random((int)(contentSeed ^ 0x484F5253 ^ 0x53414448));
			int num = Mathf.Min(list.Count, 8);
			for (int i = 0; i < num; i++)
			{
				NeedleHorseSaveData needleHorseSaveData = list[i];
				if (needleHorseSaveData == null)
				{
					continue;
				}
				int horseSeed = random.Next();
				bool tamed = needleHorseSaveData.tamed;
				if (HorseSavePolicy.TryResolveRestorePose(needleHorseSaveData, out var position, out var rotation, out var home))
				{
					NetworkObject networkObject = RuntimeNetworkSpawner.SpawnServer(prefab, position, rotation, (GameObject actor) =>
					{
						actor.GetComponent<HorseNpcItem>()?.ConfigureBeforeSpawnServer(home, horseSeed, tamed, fromSave: true);
					});
					if (networkObject != null)
					{
						spawnedHorses.Add(networkObject);
					}
					continue;
				}
				for (int num2 = 0; num2 < 64; num2++)
				{
					if (TryDrawSafeSpot(director, terrains, random, out var spot))
					{
						NetworkObject networkObject2 = RuntimeNetworkSpawner.SpawnServer(prefab, spot, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), (GameObject actor) =>
						{
							actor.GetComponent<HorseNpcItem>()?.ConfigureBeforeSpawnServer(spot, horseSeed, tamed, fromSave: false);
						});
						if (networkObject2 != null)
						{
							spawnedHorses.Add(networkObject2);
						}
						break;
					}
				}
			}
			return spawnedHorses.Count > 0;
		}

		private void RecoverLostHorsesServer(HaystackDirector director)
		{
			if (playArea == null || !playArea.HasFence)
			{
				return;
			}
			HorseNpcItem.CopySpawnedHorses(recoveryHorses);
			foreach (HorseNpcItem recoveryHorse in recoveryHorses)
			{
				if (recoveryHorse == null || !recoveryHorse.IsSpawned || recoveryHorse.IsDead || recoveryHorse.gameObject.scene != director.gameObject.scene)
				{
					continue;
				}
				Vector3 position = recoveryHorse.transform.position;
				if ((!TryGetTerrainSurface(cachedTerrains, position, out var height, out var _) || !(position.y < height - 1f)) && playArea.Contains(position, -3f) && position.y >= director.DomeCenterWorld.y - 100f)
				{
					continue;
				}
				System.Random random = new System.Random((int)(releasedForContentSeed ^ 0x484F5253) + ++recoverySequence * 7919);
				for (int i = 0; i < 64; i++)
				{
					if (TryDrawSafeSpot(director, cachedTerrains, random, out var spot))
					{
						recoveryHorse.RecoverLostHorseServer(spot);
						break;
					}
				}
			}
			recoveryHorses.Clear();
		}

		internal static bool RespawnAfterDeathServer(HorseNpcItem dead, HaystackDirector director)
		{
			if (dead == null || !dead.IsSpawned || !dead.IsDead || director == null || !director.IsServer)
			{
				return false;
			}
			EnsureRuntime();
			if (instance != null)
			{
				return instance.ReplaceDeadHorseServer(dead, director);
			}
			return false;
		}

		private bool ReplaceDeadHorseServer(HorseNpcItem dead, HaystackDirector director)
		{
			GameObject gameObject = global::RecoveryArt.LoadModel("Wildlife/Horse");
			if (cachedTerrains == null || cachedTerrains.Length == 0)
			{
				cachedTerrains = Terrain.activeTerrains;
			}
			if (gameObject == null || gameObject.GetComponent<HorseNpcItem>() == null || cachedTerrains == null || cachedTerrains.Length == 0)
			{
				return false;
			}
			ResolvePlayArea(director, out var _, out var _);
			if (playArea == null || !playArea.HasFence)
			{
				return false;
			}
			System.Random random = new System.Random((int)(releasedForContentSeed ^ 0x484F5253) + ++recoverySequence * 7919);
			for (int i = 0; i < 64; i++)
			{
				if (TryDrawSafeSpot(director, cachedTerrains, random, out var spot))
				{
					int seed = random.Next();
					NetworkObject networkObject = RuntimeNetworkSpawner.SpawnServer(gameObject, spot, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), (GameObject actor) =>
					{
						actor.GetComponent<HorseNpcItem>()?.ConfigureBeforeSpawnServer(spot, seed, tamed: false, fromSave: false);
					});
					if (!(networkObject == null))
					{
						spawnedHorses.Add(networkObject);
						spawnedHorses.Remove(dead.NetworkObject);
						RuntimeNetworkSpawner.DespawnServer(dead.NetworkObject);
						return true;
					}
				}
			}
			return false;
		}

		private bool TryDrawSafeSpot(HaystackDirector director, Terrain[] terrains, System.Random random, out Vector3 spot)
		{
			ResolvePlayArea(director, out var center, out var radius);
			float num = Mathf.Max(0f, radius - 10f);
			float a = Mathf.Min(num, Mathf.Max(14f, radius * 0.32f));
			float f = (float)random.NextDouble() * MathF.PI * 2f;
			spot = center + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * Mathf.Lerp(a, num, (float)random.NextDouble());
			if (playArea == null || !playArea.Contains(spot, 10f))
			{
				return false;
			}
			float num2 = director.DomeRadius + 11f;
			if (Vector3.ProjectOnPlane(spot - director.DomeCenterWorld, Vector3.up).sqrMagnitude < num2 * num2)
			{
				return false;
			}
			return TryGroundSpot(terrains, ref spot, (float)random.NextDouble() * 360f);
		}

		private bool TryGroundSpot(Terrain[] terrains, ref Vector3 spot, float yaw)
		{
			if (!TryGetTerrainSurface(terrains, spot, out var height, out var normal) || !PigNpcNavigationPolicy.IsSupportNormalNavigable(normal, 0.72f))
			{
				return false;
			}
			spot.y = height;
			int num = Physics.OverlapBoxNonAlloc(spot + Vector3.up * 1.25f, new Vector3(0.5f, 0.8f, 1.4f), clearanceHits, Quaternion.Euler(0f, yaw, 0f), -1, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < num; i++)
			{
				Collider collider = clearanceHits[i];
				if (collider != null && !(collider is TerrainCollider))
				{
					return false;
				}
			}
			return true;
		}

		private void ResolvePlayArea(HaystackDirector director, out Vector3 center, out float radius)
		{
			if (playArea == null)
			{
				playArea = WildlifePlayArea.Capture(director.DomeCenterWorld, 70f);
			}
			center = playArea.Center;
			radius = playArea.Radius;
		}

		private static bool TryGetTerrainSurface(Terrain[] terrains, Vector3 position, out float height, out Vector3 normal)
		{
			height = 0f;
			normal = Vector3.zero;
			if (terrains == null)
			{
				return false;
			}
			foreach (Terrain terrain in terrains)
			{
				if (!(terrain == null) && !(terrain.terrainData == null))
				{
					Vector3 position2 = terrain.transform.position;
					Vector3 size = terrain.terrainData.size;
					if (!(position.x < position2.x + 2f) && !(position.z < position2.z + 2f) && !(position.x > position2.x + size.x - 2f) && !(position.z > position2.z + size.z - 2f))
					{
						height = terrain.SampleHeight(position) + position2.y;
						normal = terrain.terrainData.GetInterpolatedNormal(Mathf.Clamp01((position.x - position2.x) / Mathf.Max(0.001f, size.x)), Mathf.Clamp01((position.z - position2.z) / Mathf.Max(0.001f, size.z)));
						return true;
					}
				}
			}
			return false;
		}

		private void DespawnTrackedServer()
		{
			for (int num = spawnedHorses.Count - 1; num >= 0; num--)
			{
				NetworkObject networkObject = spawnedHorses[num];
				if (networkObject != null && networkObject.IsSpawned)
				{
					RuntimeNetworkSpawner.DespawnServer(networkObject);
				}
			}
			spawnedHorses.Clear();
		}

		private void PruneDestroyed()
		{
			for (int num = spawnedHorses.Count - 1; num >= 0; num--)
			{
				if (spawnedHorses[num] == null || !spawnedHorses[num].IsSpawned)
				{
					spawnedHorses.RemoveAt(num);
				}
			}
		}
	}
}
