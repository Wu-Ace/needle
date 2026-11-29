using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class DogPopulationRuntime : MonoBehaviour
	{
		private const uint DogSeedSalt = 1146046291u;

		internal const string DogResourcePath = "Wildlife/Dog";

		private static DogPopulationRuntime instance;

		private readonly List<NetworkObject> spawned = new List<NetworkObject>(4);

		private readonly List<DogNpcItem> scratch = new List<DogNpcItem>(4);

		private readonly Collider[] clearanceHits = new Collider[16];

		private readonly RaycastHit[] skyHits = new RaycastHit[8];

		private readonly RaycastHit[] sightHits = new RaycastHit[16];

		private int releasedForSceneHandle;

		private uint releasedForContentSeed;

		private bool released;

		private bool warnedMissingPrefab;

		private float nextAttemptAt;

		private float nextWildDueAt = float.PositiveInfinity;

		private int sequence;

		private ProceduralCampaignLevel cachedLevel;

		private WildlifePlayArea playArea;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void EnsureRuntime()
		{
			if (!(instance != null))
			{
				GameObject obj = new GameObject("Dog Population Runtime");
				UnityEngine.Object.DontDestroyOnLoad(obj);
				instance = obj.AddComponent<DogPopulationRuntime>();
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
			spawned.Clear();
			nextAttemptAt = 0f;
			nextWildDueAt = float.PositiveInfinity;
			sequence = 0;
			cachedLevel = null;
			playArea = null;
		}

		private void Update()
		{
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
			activeServerDirector.TickDogBonesServer();
			if (Time.unscaledTime < nextAttemptAt)
			{
				return;
			}
			nextAttemptAt = Time.unscaledTime + 0.75f;
			spawned.RemoveAll((NetworkObject dog) => dog == null || !dog.IsSpawned);
			if (!activeServerDirector.DogsAllowedServer)
			{
				if (released)
				{
					DespawnTrackedServer();
				}
				released = false;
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
			if (released && releasedForSceneHandle == num && releasedForContentSeed == contentSeed)
			{
				MaintainServer(activeServerDirector);
				return;
			}
			playArea = WildlifePlayArea.Capture(activeServerDirector.DomeCenterWorld, 70f);
			if (DogPopulationPolicy.MayRelease(FullGameFeatures.Enabled, activeServerDirector.IsCompetitive, activeServerDirector.IsRoyaleMatch || RoyaleSession.IsActive, activeServerDirector.IsImpossible, activeServerDirector.IsBonusSearchLevel, playArea.HasFence) && activeServerDirector.IsInitializedForDogsServer)
			{
				bool flag = released && releasedForSceneHandle == num;
				DespawnTrackedServer(flag ? activeServerDirector.gameObject.scene : default(Scene));
				if (ReleaseSavedServer(activeServerDirector, contentSeed))
				{
					released = true;
					releasedForSceneHandle = num;
					releasedForContentSeed = contentSeed;
					System.Random random = new System.Random((int)(contentSeed ^ 0x444F4753));
					nextWildDueAt = Time.unscaledTime + DogPopulationPolicy.FirstWildDelay(random.NextDouble());
				}
			}
		}

		private bool ReleaseSavedServer(HaystackDirector director, uint contentSeed)
		{
			GameObject gameObject = global::RecoveryArt.LoadModel("Wildlife/Dog");
			if (gameObject == null || gameObject.GetComponent<DogNpcItem>() == null)
			{
				if (!warnedMissingPrefab)
				{
					Debug.LogWarning("Dog population is waiting for the authored Resources/Wildlife/Dog prefab (Tools/Needle in a Haystack/Build Dog and Bone).");
				}
				warnedMissingPrefab = true;
				return false;
			}
			List<NeedleDogSaveData> list = director.TakeRestoredDogsServer();
			if (list == null || CountTamedServer(director) > 0)
			{
				return true;
			}
			System.Random random = new System.Random((int)(contentSeed ^ 0x444F4753 ^ 0x52455354));
			int num = Mathf.Min(list.Count, 3);
			for (int i = 0; i < num; i++)
			{
				NeedleDogSaveData record = list[i];
				if (record == null)
				{
					continue;
				}
				int seed = random.Next();
				if (DogSavePolicy.TryResolveRestorePose(record, out var position, out var rotation, out var home))
				{
					NetworkObject networkObject = RuntimeNetworkSpawner.SpawnServer(gameObject, position, rotation, (GameObject actor) =>
					{
						actor.GetComponent<DogNpcItem>()?.ConfigureBeforeSpawnServer(home, seed, tamed: true, fromSave: true, record.tamerId, record.fetched);
					});
					if (networkObject != null)
					{
						spawned.Add(networkObject);
					}
					continue;
				}
				for (int num2 = 0; num2 < 48; num2++)
				{
					if (TryDrawSpot(director, random, edgeBand: false, out var spot))
					{
						NetworkObject networkObject2 = RuntimeNetworkSpawner.SpawnServer(gameObject, spot, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), (GameObject actor) =>
						{
							actor.GetComponent<DogNpcItem>()?.ConfigureBeforeSpawnServer(spot, seed, tamed: true, fromSave: false, record.tamerId, record.fetched);
						});
						if (networkObject2 != null)
						{
							spawned.Add(networkObject2);
						}
						break;
					}
				}
			}
			return true;
		}

		private void MaintainServer(HaystackDirector director)
		{
			if (playArea == null || !playArea.HasFence)
			{
				return;
			}
			DogNpcItem.CopySpawnedDogs(scratch);
			int num = 0;
			int num2 = 0;
			foreach (DogNpcItem item in scratch)
			{
				if (!(item == null) && !(item.gameObject.scene != director.gameObject.scene))
				{
					if (item.IsTamed)
					{
						num2++;
					}
					else
					{
						num++;
					}
					RecoverIfLostServer(director, item);
				}
			}
			scratch.Clear();
			if (num > 0)
			{
				nextWildDueAt = Mathf.Max(nextWildDueAt, Time.unscaledTime);
				return;
			}
			if (!float.IsFinite(nextWildDueAt))
			{
				nextWildDueAt = Time.unscaledTime + DogPopulationPolicy.ReturnDelay(new System.Random((int)(releasedForContentSeed ^ 0x444F4753) + ++sequence).NextDouble());
			}
			if (DogPopulationPolicy.ShouldSpawnWild(num, num2, Time.unscaledTime, nextWildDueAt))
			{
				if (SpawnWildServer(director))
				{
					nextWildDueAt = float.PositiveInfinity;
				}
				else
				{
					nextWildDueAt = Time.unscaledTime + 5f;
				}
			}
		}

		private bool SpawnWildServer(HaystackDirector director)
		{
			GameObject gameObject = global::RecoveryArt.LoadModel("Wildlife/Dog");
			if (gameObject == null || gameObject.GetComponent<DogNpcItem>() == null)
			{
				return false;
			}
			System.Random random = new System.Random((int)(releasedForContentSeed ^ 0x444F4753) + ++sequence * 7919);
			if (!TryDrawArrivalSpot(director, random, out var spot))
			{
				return false;
			}
			int seed = random.Next();
			NetworkObject networkObject = RuntimeNetworkSpawner.SpawnServer(gameObject, spot, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), (GameObject actor) =>
			{
				actor.GetComponent<DogNpcItem>()?.ConfigureBeforeSpawnServer(spot, seed, tamed: false, fromSave: false, string.Empty, 0);
			});
			if (networkObject == null)
			{
				return false;
			}
			spawned.Add(networkObject);
			return true;
		}

		private bool TryDrawArrivalSpot(HaystackDirector director, System.Random random, out Vector3 spot)
		{
			spot = default;
			if (playArea == null)
			{
				playArea = WildlifePlayArea.Capture(director.DomeCenterWorld, 70f);
			}
			if (!playArea.HasFence)
			{
				return false;
			}
			int num = DogPopulationPolicy.NearRings(director.DomeRadius, playArea.FarthestWallDistance);
			for (int i = 0; i < 2; i++)
			{
				for (int j = 0; j < num; j++)
				{
					for (int k = 0; k < 16; k++)
					{
						if (TryDrawNearSpot(director, random, j, i == 0, out spot))
						{
							return true;
						}
					}
				}
			}
			for (int l = 0; l < 64; l++)
			{
				if (TryDrawSpot(director, random, edgeBand: true, out spot))
				{
					return true;
				}
			}
			return false;
		}

		private bool TryDrawNearSpot(HaystackDirector director, System.Random random, int ring, bool inSight, out Vector3 spot)
		{
			float num = (float)random.NextDouble() * MathF.PI * 2f;
			float num2 = DogPopulationPolicy.NearRingDistance(director.DomeRadius, ring, random.NextDouble());
			spot = director.DomeCenterWorld + new Vector3(Mathf.Sin(num), 0f, Mathf.Cos(num)) * num2;
			if (!playArea.Contains(spot, 4f) || !IsClearOfPlayers(spot))
			{
				return false;
			}
			float num3 = director.DomeRadius + 12f;
			if (Vector3.ProjectOnPlane(spot - director.DomeCenterWorld, Vector3.up).sqrMagnitude < num3 * num3)
			{
				return false;
			}
			if (!TerrainSandService.TryGetTerrainHeight(spot, out var height))
			{
				return false;
			}
			spot.y = height;
			if (DuckLake.IsSubmergedGround(spot) || !IsLevelGround(spot))
			{
				return false;
			}
			float num4 = 0.8f;
			if (!IsClearOfObstacles(spot, num, new Vector3(num4, 0.45f, num4), looseHayIsClear: true))
			{
				return false;
			}
			int num5 = Physics.RaycastNonAlloc(spot + Vector3.up * 1.2f, Vector3.up, skyHits, 12f, -1, QueryTriggerInteraction.Ignore);
			if (num5 >= skyHits.Length)
			{
				return false;
			}
			for (int i = 0; i < num5; i++)
			{
				Collider collider = skyHits[i].collider;
				skyHits[i] = default;
				if (collider != null && !(collider is TerrainCollider) && collider.GetComponentInParent<HayPiecePickup>() == null)
				{
					return false;
				}
			}
			if (inSight)
			{
				return IsInSightOfHeap(director, spot);
			}
			return true;
		}

		private bool IsInSightOfHeap(HaystackDirector director, Vector3 spot)
		{
			Vector3 vector = Vector3.ProjectOnPlane(spot - director.DomeCenterWorld, Vector3.up);
			if (vector.sqrMagnitude < 0.01f)
			{
				return false;
			}
			Vector3 vector2 = director.DomeCenterWorld + vector.normalized * (director.DomeRadius + 1f);
			vector2.y = (TerrainSandService.TryGetTerrainHeight(vector2, out var height) ? height : director.DomeCenterWorld.y) + 1.7f;
			Vector3 vector3 = spot + Vector3.up * 0.25f - vector2;
			float magnitude = vector3.magnitude;
			if (magnitude < 0.01f)
			{
				return true;
			}
			int num = Physics.RaycastNonAlloc(vector2, vector3 / magnitude, sightHits, magnitude, -1, QueryTriggerInteraction.Ignore);
			bool result = num < sightHits.Length;
			for (int i = 0; i < num; i++)
			{
				Collider collider = sightHits[i].collider;
				sightHits[i] = default;
				if (!(collider == null) && !(collider.GetComponentInParent<HayPiecePickup>() != null) && !(collider.GetComponentInParent<PhysicsPlayerController>() != null) && !(collider.GetComponentInParent<HayExcavationCollider>() != null) && !(collider.GetComponentInParent<PhysicsHayCollider>() != null) && !(collider.GetComponentInParent<PigNpcItem>() != null) && !(collider.GetComponentInParent<HorseNpcItem>() != null) && !(collider.GetComponentInParent<DogNpcItem>() != null))
				{
					result = false;
				}
			}
			return result;
		}

		private static bool IsLevelGround(Vector3 spot)
		{
			float num = spot.y;
			float num2 = spot.y;
			float num3 = 0.8f;
			for (int i = 0; i < 4; i++)
			{
				if (!TerrainSandService.TryGetTerrainHeight(spot + new Vector3((i < 2) ? num3 : (0f - num3), 0f, (i % 2 == 0) ? num3 : (0f - num3)), out var height))
				{
					return false;
				}
				num = Mathf.Min(num, height);
				num2 = Mathf.Max(num2, height);
			}
			return DogPopulationPolicy.IsLevel(num, num2);
		}

		private static bool IsClearOfPlayers(Vector3 spot)
		{
			float num = float.PositiveInfinity;
			if (NetworkManager.Singleton != null)
			{
				foreach (NetworkClient connectedClients in NetworkManager.Singleton.ConnectedClientsList)
				{
					if (connectedClients?.PlayerObject != null)
					{
						num = Mathf.Min(num, Vector3.ProjectOnPlane(connectedClients.PlayerObject.transform.position - spot, Vector3.up).magnitude);
					}
				}
			}
			return DogPopulationPolicy.IsClearOfPlayers(num);
		}

		private bool IsClearOfObstacles(Vector3 spot, float angle, Vector3 halfExtents, bool looseHayIsClear)
		{
			int num = Physics.OverlapBoxNonAlloc(spot + Vector3.up * 0.6f, halfExtents, clearanceHits, Quaternion.Euler(0f, angle * 57.29578f, 0f), -1, QueryTriggerInteraction.Ignore);
			bool result = !looseHayIsClear || num < clearanceHits.Length;
			for (int i = 0; i < num; i++)
			{
				Collider collider = clearanceHits[i];
				clearanceHits[i] = null;
				if (!(collider == null) && !(collider is TerrainCollider) && (!looseHayIsClear || !(collider.GetComponentInParent<HayPiecePickup>() != null)))
				{
					result = false;
				}
			}
			return result;
		}

		internal static WildlifePlayArea ReleasedPlayArea(HaystackDirector director)
		{
			if (instance == null || !instance.released || director == null || instance.playArea == null || instance.cachedLevel == null || instance.releasedForSceneHandle != director.gameObject.scene.handle || instance.cachedLevel.ActiveRecipe.ContentSeed != instance.releasedForContentSeed)
			{
				return null;
			}
			return instance.playArea;
		}

		internal static void DespawnWildServer(DogNpcItem dog)
		{
			if (!(dog == null) && dog.IsSpawned && dog.IsServer && !dog.IsTamed)
			{
				if (instance != null)
				{
					instance.spawned.Remove(dog.NetworkObject);
					instance.nextWildDueAt = Time.unscaledTime + DogPopulationPolicy.ReturnDelay(new System.Random((int)(instance.releasedForContentSeed ^ 0x444F4753) + ++instance.sequence).NextDouble());
				}
				RuntimeNetworkSpawner.DespawnServer(dog.NetworkObject);
			}
		}

		internal static void NoteTamedServer(DogNpcItem dog)
		{
			if (!(instance == null) && !(dog == null))
			{
				instance.nextWildDueAt = Time.unscaledTime + DogPopulationPolicy.ReturnDelay(new System.Random((int)(instance.releasedForContentSeed ^ 0x444F4753) + ++instance.sequence).NextDouble());
			}
		}

		private void RecoverIfLostServer(HaystackDirector director, DogNpcItem dog)
		{
			Vector3 position = dog.transform.position;
			if ((!TerrainSandService.TryGetTerrainHeight(position, out var height) || !(position.y < height - 1f)) && playArea.Contains(position, -3f) && position.y >= director.DomeCenterWorld.y - 100f)
			{
				return;
			}
			System.Random random = new System.Random((int)(releasedForContentSeed ^ 0x444F4753) + ++sequence * 7919);
			for (int i = 0; i < 48; i++)
			{
				if (TryDrawSpot(director, random, edgeBand: false, out var spot))
				{
					dog.RecoverLostDogServer(spot);
					break;
				}
			}
		}

		private bool TryDrawSpot(HaystackDirector director, System.Random random, bool edgeBand, out Vector3 spot)
		{
			spot = default;
			if (playArea == null)
			{
				playArea = WildlifePlayArea.Capture(director.DomeCenterWorld, 70f);
			}
			if (!playArea.HasFence)
			{
				return false;
			}
			float num = (float)random.NextDouble() * MathF.PI * 2f;
			if (edgeBand)
			{
				float inset = Mathf.Lerp(4f, 12f, (float)random.NextDouble());
				spot = playArea.PointNearBoundary(num, inset);
			}
			else
			{
				float num2 = Mathf.Max(0f, playArea.Radius - 12f);
				spot = playArea.Center + new Vector3(Mathf.Cos(num), 0f, Mathf.Sin(num)) * Mathf.Lerp(Mathf.Min(num2, director.DomeRadius + 12f), num2, (float)random.NextDouble());
			}
			if (!playArea.Contains(spot, 2f))
			{
				return false;
			}
			float num3 = director.DomeRadius + 12f;
			if (Vector3.ProjectOnPlane(spot - director.DomeCenterWorld, Vector3.up).sqrMagnitude < num3 * num3)
			{
				return false;
			}
			if (edgeBand && !IsClearOfPlayers(spot))
			{
				return false;
			}
			if (!TerrainSandService.TryGetTerrainHeight(spot, out var height))
			{
				return false;
			}
			spot.y = height;
			if (DuckLake.IsSubmergedGround(spot))
			{
				return false;
			}
			return IsClearOfObstacles(spot, num, new Vector3(0.35f, 0.45f, 0.6f), looseHayIsClear: false);
		}

		private void DespawnTrackedServer(Scene keepTamedIn = default(Scene))
		{
			DogNpcItem.CopySpawnedDogs(scratch);
			foreach (DogNpcItem item in scratch)
			{
				if (!(item == null) && item.IsSpawned && item.IsServer && !DogPopulationPolicy.KeepsOnRelease(item.IsTamed, keepTamedIn.IsValid() && item.gameObject.scene == keepTamedIn))
				{
					spawned.Remove(item.NetworkObject);
					RuntimeNetworkSpawner.DespawnServer(item.NetworkObject);
				}
			}
			scratch.Clear();
			spawned.RemoveAll((NetworkObject dog) => dog == null || !dog.IsSpawned);
		}

		private int CountTamedServer(HaystackDirector director)
		{
			DogNpcItem.CopySpawnedDogs(scratch);
			int num = 0;
			foreach (DogNpcItem item in scratch)
			{
				if (item != null && item.IsTamed && item.gameObject.scene == director.gameObject.scene)
				{
					num++;
				}
			}
			scratch.Clear();
			return num;
		}
	}
}
