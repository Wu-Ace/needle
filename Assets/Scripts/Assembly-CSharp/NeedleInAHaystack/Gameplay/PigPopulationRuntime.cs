using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class PigPopulationRuntime : MonoBehaviour
	{
		private const uint PigSeedSalt = 1346979633u;

		private const uint RestoredPigSeedSalt = 1396790853u;

		private const string PigResourcePath = "Wildlife/Pig";

		private const int AmbientPigCount = 3;

		[Header("Initial inside-fence release")]
		[SerializeField]
		[Min(2f)]
		private float insideFenceClearance = 8f;

		[SerializeField]
		[Min(4f)]
		private float insideFenceBandWidth = 14f;

		[SerializeField]
		[Min(20f)]
		private float insideDomeClearance = 20f;

		private static PigPopulationRuntime instance;

		private readonly List<NetworkObject> spawnedPigs = new List<NetworkObject>(6);

		private readonly List<PigNpcItem> recoveryPigs = new List<PigNpcItem>(8);

		private uint releasedForContentSeed;

		private int releasedForSceneHandle;

		private float nextAttemptAt;

		private int shredRespawnSequence;

		private ProceduralCampaignLevel cachedLevel;

		private Terrain[] cachedTerrains = Array.Empty<Terrain>();

		private WildlifePlayArea playArea;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void EnsureRuntime()
		{
			if (!(instance != null))
			{
				GameObject obj = new GameObject("Pig Population Runtime");
				UnityEngine.Object.DontDestroyOnLoad(obj);
				instance = obj.AddComponent<PigPopulationRuntime>();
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
			releasedForSceneHandle = 0;
			releasedForContentSeed = 0u;
			spawnedPigs.Clear();
			nextAttemptAt = 0f;
			shredRespawnSequence = 0;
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
			if (activeServerDirector == null || !activeServerDirector.IsSpawned)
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
			if (releasedForSceneHandle == num && releasedForContentSeed == contentSeed && spawnedPigs.Count > 0)
			{
				RecoverLostPigsServer(activeServerDirector);
				return;
			}
			if (cachedTerrains == null || cachedTerrains.Length == 0)
			{
				cachedTerrains = Terrain.activeTerrains;
			}
			if (cachedTerrains != null && cachedTerrains.Length != 0)
			{
				playArea = WildlifePlayArea.Capture(activeServerDirector.DomeCenterWorld, 70f);
				if (playArea.HasFence)
				{
					DespawnTrackedServer();
					ReleaseServer(activeServerDirector, cachedTerrains, contentSeed);
					releasedForSceneHandle = num;
					releasedForContentSeed = contentSeed;
				}
			}
		}

		private void ReleaseServer(HaystackDirector director, Terrain[] terrains, uint contentSeed)
		{
			GameObject gameObject = global::RecoveryArt.LoadModel("Wildlife/Pig");
			if (gameObject == null || gameObject.GetComponent<PigNpcItem>() == null)
			{
				Debug.LogWarning("Pig population is waiting for the authored Resources/Wildlife/Pig prefab.");
			}
			else if (!TryReleaseSavedPigsServer(director, terrains, gameObject, contentSeed))
			{
				System.Random random = new System.Random((int)(contentSeed ^ 0x50494731));
				int num = 2 + random.Next(0, 2);
				num += PigPopulationSpawnPolicy.BonusCount(num + 3, (float)random.NextDouble());
				ResolvePlayArea(director, out var center, out var radius);
				PigPopulationSpawnPolicy.ResolveInsideFenceAnnulus(radius, insideFenceClearance, insideFenceBandWidth, out var minimumRadius, out var maximumRadius);
				ReleaseBandServer(center, terrains, gameObject, random, num, minimumRadius, maximumRadius, mayVisitDome: true, director.DomeCenterWorld, director.DomeRadius + Mathf.Max(20f, insideDomeClearance), maximumRadius);
				ReleaseBandServer(center, terrains, gameObject, random, 3, minimumRadius, maximumRadius, mayVisitDome: false, director.DomeCenterWorld, director.DomeRadius + 20f, maximumRadius);
			}
		}

		private bool TryReleaseSavedPigsServer(HaystackDirector director, Terrain[] terrains, GameObject prefab, uint contentSeed)
		{
			List<NeedlePigSaveData> list = director.TakeRestoredPigsServer();
			if (list == null || list.Count == 0)
			{
				return false;
			}
			System.Random random = new System.Random((int)(contentSeed ^ 0x50494731 ^ 0x53415645));
			ResolvePlayArea(director, out var center, out var radius);
			for (int i = 0; i < list.Count && !PigNpcItem.IsPopulationFull; i++)
			{
				NeedlePigSaveData needlePigSaveData = list[i];
				if (needlePigSaveData == null)
				{
					continue;
				}
				int pigSeed = random.Next();
				if (PigSavePolicy.TryResolveRestorePose(needlePigSaveData, out var position, out var rotation, out var home))
				{
					bool visitsDome = needlePigSaveData.visitsDome;
					NetworkObject networkObject = RuntimeNetworkSpawner.SpawnServer(prefab, position, rotation, (GameObject actor) =>
					{
						actor.GetComponent<PigNpcItem>()?.ConfigureRestoredBeforeSpawnServer(home, pigSeed, visitsDome, needlePigSaveData.chestCarryPig, needlePigSaveData.hayEaten);
					});
					if (networkObject != null)
					{
						spawnedPigs.Add(networkObject);
					}
					continue;
				}
				for (int num2 = 0; num2 < 64; num2++)
				{
					if (TryDrawRespawnSpot(director, terrains, random, center, radius, out var spot))
					{
						NetworkObject networkObject2 = RuntimeNetworkSpawner.SpawnServer(prefab, spot, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), (GameObject actor) =>
						{
							var pig = actor.GetComponent<PigNpcItem>();
							if (needlePigSaveData.chestCarryPig)
								pig?.ConfigureChestCarryPigServer(spot, pigSeed, needlePigSaveData.hayEaten);
							else
								pig?.ConfigureBeforeSpawnServer(spot, pigSeed, visitsDome: true);
						});
						if (networkObject2 != null)
						{
							spawnedPigs.Add(networkObject2);
						}
						break;
					}
				}
			}
			return spawnedPigs.Count > 0;
		}

		private void ResolvePlayArea(HaystackDirector director, out Vector3 center, out float radius)
		{
			playArea = WildlifePlayArea.Capture(director.DomeCenterWorld, 70f);
			center = playArea.Center;
			radius = playArea.Radius;
		}

		private void ReleaseBandServer(Vector3 center, Terrain[] terrains, GameObject prefab, System.Random random, int count, float minimumRadius, float maximumRadius, bool mayVisitDome, Vector3 hayKeepOutCenter, float hayKeepOutRadius, float maximumPlayAreaRadius)
		{
			int num = 0;
			for (int i = 0; i < count * 12; i++)
			{
				if (num >= count || PigNpcItem.IsPopulationFull)
				{
					break;
				}
				float f = (float)random.NextDouble() * MathF.PI * 2f;
				float num2 = Mathf.Lerp(minimumRadius, maximumRadius, (float)random.NextDouble());
				Vector3 spot = center + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * num2;
				if (playArea != null && playArea.Contains(spot, insideFenceClearance) && PigPopulationSpawnPolicy.IsSpawnPointAllowed(spot, center, maximumPlayAreaRadius, hayKeepOutCenter, hayKeepOutRadius) && TryGetTerrainSurface(terrains, spot, out var height, out var normal) && PigNpcNavigationPolicy.IsSupportNormalNavigable(normal, 0.72f))
				{
					spot.y = height + 0.34f;
					int pigSeed = random.Next();
					float y = (float)random.NextDouble() * 360f;
					NetworkObject networkObject = RuntimeNetworkSpawner.SpawnServer(prefab, spot, Quaternion.Euler(0f, y, 0f), (GameObject actor) =>
					{
						actor.GetComponent<PigNpcItem>()?.ConfigureBeforeSpawnServer(spot, pigSeed, mayVisitDome);
					});
					if (!(networkObject == null))
					{
						spawnedPigs.Add(networkObject);
						num++;
					}
				}
			}
		}

		private static bool TryGetTerrainSurface(Terrain[] terrains, Vector3 position, out float height, out Vector3 normal)
		{
			height = 0f;
			normal = Vector3.zero;
			foreach (Terrain terrain in terrains)
			{
				if (!(terrain == null) && !(terrain.terrainData == null))
				{
					Vector3 position2 = terrain.transform.position;
					Vector3 size = terrain.terrainData.size;
					if (!(position.x < position2.x + 2f) && !(position.z < position2.z + 2f) && !(position.x > position2.x + size.x - 2f) && !(position.z > position2.z + size.z - 2f))
					{
						height = terrain.SampleHeight(position) + position2.y;
						float x = Mathf.Clamp01((position.x - position2.x) / Mathf.Max(0.001f, size.x));
						float y = Mathf.Clamp01((position.z - position2.z) / Mathf.Max(0.001f, size.z));
						normal = terrain.terrainData.GetInterpolatedNormal(x, y);
						return true;
					}
				}
			}
			return false;
		}

		internal static bool RespawnAfterShreddingServer(PigNpcItem shredded, HaystackDirector director)
		{
			if (shredded == null || director == null || !director.IsServer)
			{
				return false;
			}
			EnsureRuntime();
			if (instance != null)
			{
				return instance.RespawnShreddedPigServer(shredded, director);
			}
			return false;
		}

		private void RecoverLostPigsServer(HaystackDirector director)
		{
			if (playArea == null || !playArea.HasFence)
			{
				return;
			}
			PigNpcItem.CopySpawnedPigs(recoveryPigs);
			foreach (PigNpcItem recoveryPig in recoveryPigs)
			{
				if (recoveryPig == null || !recoveryPig.IsSpawned || recoveryPig.Body == null || recoveryPig.IsHeld || recoveryPig.InventoryStowed || recoveryPig.IsBeingShredded || recoveryPig.IsDead || recoveryPig.gameObject.scene != director.gameObject.scene)
				{
					continue;
				}
				Vector3 position = recoveryPig.Body.position;
				if ((TryGetTerrainSurface(cachedTerrains, position, out var height, out var _) && position.y < height - 1f) || !playArea.Contains(position, -3f) || position.y < director.DomeCenterWorld.y - 100f)
				{
					if (!recoveryPig.TryReturnToThrowerServer(director))
					{
						RespawnShreddedPigServer(recoveryPig, director, recoverExisting: true);
					}
				}
				else if (recoveryPig.NeedsBuriedHayRecoveryServer(director) && !recoveryPig.TryReturnToThrowerServer(director) && !recoveryPig.TryExtractFromHayServer(director))
				{
					RespawnShreddedPigServer(recoveryPig, director, recoverExisting: true);
				}
			}
		}

		private bool RespawnShreddedPigServer(PigNpcItem shredded, HaystackDirector director, bool recoverExisting = false)
		{
			NetworkManager singleton = NetworkManager.Singleton;
			GameObject gameObject = global::RecoveryArt.LoadModel("Wildlife/Pig");
			Terrain[] activeTerrains = Terrain.activeTerrains;
			if (singleton == null || !singleton.IsServer || gameObject == null || activeTerrains == null || activeTerrains.Length == 0)
			{
				return false;
			}
			ResolvePlayArea(director, out var center, out var radius);
			if (!playArea.HasFence)
			{
				return false;
			}
			int seed = (int)(releasedForContentSeed ^ 0x50494731) + ++shredRespawnSequence * 7919;
			System.Random random = new System.Random(seed);
			for (int i = 0; i < 64; i++)
			{
				if (!TryDrawRespawnSpot(director, activeTerrains, random, center, radius, out var spot))
				{
					continue;
				}
				if (recoverExisting)
				{
					shredded.RecoverLostPigServer(spot);
					return true;
				}
				if (PigNpcItem.IsPopulationFull && shredded.IsSpawned)
				{
					spawnedPigs.Remove(shredded.NetworkObject);
					RuntimeNetworkSpawner.DespawnServer(shredded.NetworkObject);
				}
				NetworkObject networkObject = RuntimeNetworkSpawner.SpawnServer(gameObject, spot, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), (GameObject actor) =>
				{
					actor.GetComponent<PigNpcItem>()?.ConfigureBeforeSpawnServer(spot, random.Next(), visitsDome: true);
				});
				if (!(networkObject == null))
				{
					spawnedPigs.Add(networkObject);
					if (shredded.NetworkObject != null)
					{
						spawnedPigs.Remove(shredded.NetworkObject);
						RuntimeNetworkSpawner.DespawnServer(shredded.NetworkObject);
					}
					return true;
				}
			}
			return false;
		}

		private bool TryDrawRespawnSpot(HaystackDirector director, Terrain[] terrains, System.Random random, Vector3 center, float radius, out Vector3 spot)
		{
			float num = director.DomeRadius + 5f;
			float num2 = Mathf.Max(0f, radius - insideFenceClearance);
			float a = Mathf.Min(num2, Mathf.Max(14f, radius * 0.32f));
			float f = (float)random.NextDouble() * MathF.PI * 2f;
			float num3 = Mathf.Lerp(a, num2, (float)random.NextDouble());
			spot = center + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * num3;
			if (playArea == null || !playArea.Contains(spot, insideFenceClearance))
			{
				return false;
			}
			if (Vector3.ProjectOnPlane(spot - director.DomeCenterWorld, Vector3.up).sqrMagnitude < num * num || !TryGetTerrainSurface(terrains, spot, out var height, out var normal) || !PigNpcNavigationPolicy.IsSupportNormalNavigable(normal, 0.72f))
			{
				return false;
			}
			spot.y = height + 0.34f;
			return true;
		}

		private void DespawnTrackedServer()
		{
			for (int num = spawnedPigs.Count - 1; num >= 0; num--)
			{
				NetworkObject networkObject = spawnedPigs[num];
				if (networkObject != null && networkObject.IsSpawned)
				{
					RuntimeNetworkSpawner.DespawnServer(networkObject);
				}
			}
			spawnedPigs.Clear();
		}

		private void PruneDestroyed()
		{
			for (int num = spawnedPigs.Count - 1; num >= 0; num--)
			{
				if (spawnedPigs[num] == null || !spawnedPigs[num].IsSpawned)
				{
					spawnedPigs.RemoveAt(num);
				}
			}
		}
	}
}
