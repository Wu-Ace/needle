using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(9000)]
	internal sealed class LobbyPlayerPresencePolish : MonoBehaviour
	{
		private sealed class PlayerRecord
		{
			public readonly Transform[] VisualTransforms = new Transform[24];

			public readonly Vector3[] OriginalScales = new Vector3[24];

			public PhysicsPlayerController Player;

			public int InstanceId;

			public int VisualCount;

			public Vector3 LastPosition;

			public float JoinedAt;

			public bool Seen;

			public bool Settling;
		}

		private static LobbyPlayerPresencePolish instance;

		private readonly PlayerRecord[] players = new PlayerRecord[6];

		private readonly List<PhysicsPlayerController> discoveredPlayers = new List<PhysicsPlayerController>(6);

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			instance = null;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void Bootstrap()
		{
			if (Application.isPlaying && !(instance != null))
			{
				GameObject obj = new GameObject("Lobby Player Presence Polish");
				Object.DontDestroyOnLoad(obj);
				instance = obj.AddComponent<LobbyPlayerPresencePolish>();
			}
		}

		private void Awake()
		{
			if (instance != null && instance != this)
			{
				Object.Destroy(base.gameObject);
				return;
			}
			instance = this;
			EnsurePlayerRecords();
		}

		private void OnEnable()
		{
			if (!(instance != this))
			{
				EnsurePlayerRecords();
				PhysicsPlayerController.Spawned += HandlePlayerSpawned;
				PhysicsPlayerController.Despawned += HandlePlayerDespawned;
				DiscoverPlayers();
			}
		}

		private void OnDisable()
		{
			PhysicsPlayerController.Spawned -= HandlePlayerSpawned;
			PhysicsPlayerController.Despawned -= HandlePlayerDespawned;
		}

		private void Update()
		{
			AnimateSettles();
		}

		private void HandlePlayerSpawned(PhysicsPlayerController player)
		{
			if (player == null || !player.isActiveAndEnabled)
			{
				return;
			}
			int instanceID = player.GetInstanceID();
			PlayerRecord playerRecord = FindRecord(instanceID) ?? FindEmptyRecord();
			if (playerRecord != null)
			{
				if (playerRecord.InstanceId == 0)
				{
					BeginJoin(playerRecord, player, instanceID);
				}
				playerRecord.Seen = true;
				playerRecord.LastPosition = player.transform.position;
			}
		}

		private void HandlePlayerDespawned(PhysicsPlayerController player)
		{
			if (!(player == null))
			{
				PlayerRecord playerRecord = FindRecord(player.GetInstanceID());
				if (playerRecord != null)
				{
					EndPresence(playerRecord);
				}
			}
		}

		private void DiscoverPlayers()
		{
			EnsurePlayerRecords();
			for (int i = 0; i < players.Length; i++)
			{
				players[i].Seen = false;
			}
			PhysicsPlayerController.CopySpawnedPlayers(discoveredPlayers);
			for (int j = 0; j < discoveredPlayers.Count; j++)
			{
				PhysicsPlayerController physicsPlayerController = discoveredPlayers[j];
				if (physicsPlayerController == null || !physicsPlayerController.isActiveAndEnabled || physicsPlayerController.NetworkObject == null || !physicsPlayerController.NetworkObject.IsSpawned)
				{
					continue;
				}
				int instanceID = physicsPlayerController.GetInstanceID();
				PlayerRecord playerRecord = FindRecord(instanceID);
				if (playerRecord == null)
				{
					playerRecord = FindEmptyRecord();
				}
				if (playerRecord != null)
				{
					if (playerRecord.InstanceId == 0)
					{
						BeginJoin(playerRecord, physicsPlayerController, instanceID);
					}
					playerRecord.Seen = true;
					playerRecord.LastPosition = physicsPlayerController.transform.position;
				}
			}
			for (int k = 0; k < players.Length; k++)
			{
				PlayerRecord playerRecord2 = players[k];
				if (playerRecord2.InstanceId != 0 && !playerRecord2.Seen)
				{
					EndPresence(playerRecord2);
				}
			}
		}

		private void EnsurePlayerRecords()
		{
			for (int i = 0; i < players.Length; i++)
			{
				ref PlayerRecord reference = ref players[i];
				if (reference == null)
				{
					reference = new PlayerRecord();
				}
			}
		}

		private PlayerRecord FindRecord(int instanceId)
		{
			for (int i = 0; i < players.Length; i++)
			{
				if (players[i].InstanceId != 0 && players[i].InstanceId == instanceId)
				{
					return players[i];
				}
			}
			return null;
		}

		private PlayerRecord FindEmptyRecord()
		{
			for (int i = 0; i < players.Length; i++)
			{
				if (players[i].InstanceId == 0)
				{
					return players[i];
				}
			}
			return null;
		}

		private static void BeginJoin(PlayerRecord record, PhysicsPlayerController player, int instanceId)
		{
			record.Player = player;
			record.InstanceId = instanceId;
			record.LastPosition = player.transform.position;
			record.JoinedAt = Time.unscaledTime;
			record.VisualCount = CollectVisualTransforms(player, record);
			record.Settling = !GameplayPresentationSettings.ReducedMotion && record.VisualCount > 0;
			ApplyScale(record, record.Settling ? 0.94f : 1f);
			GameplayVfxRouter.Play(GameplayVfxEvent.ContactPuff, ResolveFeetPosition(player), Vector3.up, 0.22f);
		}

		private static void EndPresence(PlayerRecord record)
		{
			RestoreScale(record);
			GameplayVfxRouter.Play(GameplayVfxEvent.ContactPuff, record.LastPosition + Vector3.up * 0.05f, Vector3.up, 0.12f);
			record.Player = null;
			record.InstanceId = 0;
			record.VisualCount = 0;
			record.Settling = false;
			record.Seen = false;
		}

		private void AnimateSettles()
		{
			for (int i = 0; i < players.Length; i++)
			{
				ref PlayerRecord reference = ref players[i];
				PlayerRecord playerRecord = reference ?? (reference = new PlayerRecord());
				if (playerRecord.Player != null)
				{
					playerRecord.LastPosition = playerRecord.Player.transform.position;
				}
				if (playerRecord.Settling)
				{
					float num = Time.unscaledTime - playerRecord.JoinedAt;
					bool reducedMotion = GameplayPresentationSettings.ReducedMotion;
					ApplyScale(playerRecord, LobbyPlayerPresencePolishPolicy.ResolveJoinScale(num, reducedMotion));
					if (reducedMotion || !(num < 0.18f))
					{
						RestoreScale(playerRecord);
						playerRecord.Settling = false;
					}
				}
			}
		}

		private static int CollectVisualTransforms(PhysicsPlayerController player, PlayerRecord record)
		{
			Renderer[] componentsInChildren = player.GetComponentsInChildren<Renderer>(includeInactive: true);
			int num = 0;
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				if (num >= record.VisualTransforms.Length)
				{
					break;
				}
				Renderer renderer = componentsInChildren[i];
				if (!LobbyPlayerPresencePolishPolicy.IsSafeVisualTransform(player.transform, renderer) || IsReferencedSkinBone(renderer.transform, componentsInChildren))
				{
					continue;
				}
				Transform transform = renderer.transform;
				bool flag = false;
				for (int j = 0; j < num; j++)
				{
					if (!(record.VisualTransforms[j] != transform))
					{
						flag = true;
						break;
					}
				}
				if (!flag)
				{
					record.VisualTransforms[num] = transform;
					record.OriginalScales[num] = transform.localScale;
					num++;
				}
			}
			return num;
		}

		private static bool IsReferencedSkinBone(Transform candidate, Renderer[] renderers)
		{
			for (int i = 0; i < renderers.Length; i++)
			{
				if (!(renderers[i] is SkinnedMeshRenderer skinnedMeshRenderer))
				{
					continue;
				}
				if (skinnedMeshRenderer.rootBone == candidate)
				{
					return true;
				}
				Transform[] bones = skinnedMeshRenderer.bones;
				for (int j = 0; j < bones.Length; j++)
				{
					if (bones[j] == candidate)
					{
						return true;
					}
				}
			}
			return false;
		}

		private static Vector3 ResolveFeetPosition(PhysicsPlayerController player)
		{
			Collider component = player.GetComponent<Collider>();
			if (component == null)
			{
				return player.transform.position + Vector3.up * 0.05f;
			}
			Bounds bounds = component.bounds;
			return new Vector3(bounds.center.x, bounds.min.y + 0.05f, bounds.center.z);
		}

		private static void ApplyScale(PlayerRecord record, float multiplier)
		{
			for (int i = 0; i < record.VisualCount; i++)
			{
				Transform transform = record.VisualTransforms[i];
				if (transform != null)
				{
					transform.localScale = record.OriginalScales[i] * multiplier;
				}
			}
		}

		private static void RestoreScale(PlayerRecord record)
		{
			if (record != null)
			{
				ApplyScale(record, 1f);
				for (int i = 0; i < record.VisualCount; i++)
				{
					record.VisualTransforms[i] = null;
					record.OriginalScales[i] = default;
				}
			}
		}

		private void OnDestroy()
		{
			for (int i = 0; i < players.Length; i++)
			{
				if (players[i] != null)
				{
					RestoreScale(players[i]);
				}
			}
			if (instance == this)
			{
				instance = null;
			}
		}
	}
}
