using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class BuriedFindRuntimeCoordinator : MonoBehaviour
	{
		private readonly struct RevealPresentationIdentity : IEquatable<RevealPresentationIdentity>
		{
			private readonly ulong networkObjectId;

			private readonly uint findId;

			public RevealPresentationIdentity(ulong networkObjectId, uint findId)
			{
				this.networkObjectId = networkObjectId;
				this.findId = findId;
			}

			public bool Equals(RevealPresentationIdentity other)
			{
				if (networkObjectId == other.networkObjectId)
				{
					return findId == other.findId;
				}
				return false;
			}

			public override bool Equals(object obj)
			{
				if (obj is RevealPresentationIdentity other)
				{
					return Equals(other);
				}
				return false;
			}

			public override int GetHashCode()
			{
				return (networkObjectId.GetHashCode() * 397) ^ (int)findId;
			}
		}

		private static BuriedFindRuntimeCoordinator instance;

		private static uint nextTransientFindId = 4026531840u;

		private static uint nextPurchasedFindId = 3489660928u;

		private readonly HashSet<HaystackDirector> subscribed = new HashSet<HaystackDirector>();

		private readonly HashSet<HaystackDirector> pendingReconciliation = new HashSet<HaystackDirector>();

		private readonly List<HaystackDirector> reconciliationScratch = new List<HaystackDirector>(2);

		private readonly List<HaystackDirector> directorDiscoveryScratch = new List<HaystackDirector>(2);

		private readonly List<BuriedFindItem> findDiscoveryScratch = new List<BuriedFindItem>(32);

		private readonly HashSet<RevealPresentationIdentity> presentedNetworkFinds = new HashSet<RevealPresentationIdentity>();

		private float nextDirectorScanAt;

		private float nextRestoreRetryAt;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void EnsureRuntime()
		{
			if (!(instance != null))
			{
				GameObject obj = new GameObject("Buried Find Runtime");
				UnityEngine.Object.DontDestroyOnLoad(obj);
				instance = obj.AddComponent<BuriedFindRuntimeCoordinator>();
			}
		}

		private void OnEnable()
		{
			SceneManager.sceneLoaded += HandleSceneLoaded;
			BeeNestFindItemBase.SwarmRequestedServer += HandleSwarmRequestedServer;
			BeeSwarmControllerBase.DamageRequestedServer += HandleSwarmDamageServer;
		}

		private void OnDisable()
		{
			SceneManager.sceneLoaded -= HandleSceneLoaded;
			BeeNestFindItemBase.SwarmRequestedServer -= HandleSwarmRequestedServer;
			BeeSwarmControllerBase.DamageRequestedServer -= HandleSwarmDamageServer;
			foreach (HaystackDirector item in subscribed)
			{
				if (item != null)
				{
					item.BuriedFindRevealedServer -= HandleRevealServer;
				}
			}
			subscribed.Clear();
			pendingReconciliation.Clear();
			reconciliationScratch.Clear();
		}

		private void HandleSceneLoaded(Scene _, LoadSceneMode __)
		{
			presentedNetworkFinds.Clear();
			foreach (HaystackDirector item in subscribed)
			{
				if (item != null)
				{
					pendingReconciliation.Add(item);
				}
			}
			SubscribeDirectors();
		}

		private void Update()
		{
			if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
			{
				return;
			}
			if (Time.unscaledTime >= nextDirectorScanAt)
			{
				nextDirectorScanAt = Time.unscaledTime + 1f;
				subscribed.RemoveWhere((HaystackDirector director) => director == null || !director.IsSpawned);
				pendingReconciliation.RemoveWhere((HaystackDirector director) => director == null || !director.IsSpawned || !subscribed.Contains(director));
				SubscribeDirectors();
			}
			if (pendingReconciliation.Count == 0 || Time.unscaledTime < nextRestoreRetryAt)
			{
				return;
			}
			nextRestoreRetryAt = Time.unscaledTime + 0.5f;
			reconciliationScratch.Clear();
			foreach (HaystackDirector item in pendingReconciliation)
			{
				reconciliationScratch.Add(item);
			}
			for (int num = 0; num < reconciliationScratch.Count; num++)
			{
				HaystackDirector haystackDirector = reconciliationScratch[num];
				if (haystackDirector != null && haystackDirector.IsSpawned && RestorePromotedFindsServer(haystackDirector))
				{
					pendingReconciliation.Remove(haystackDirector);
				}
			}
			reconciliationScratch.Clear();
		}

		internal static void NotifyFindSpawned(BuriedFindItem item)
		{
			if (item == null || !item.IsSpawned || item.FindId == 0 || item.NetworkObject == null)
			{
				return;
			}
			if (instance == null)
			{
				EnsureRuntime();
			}
			if (!(instance == null))
			{
				RevealPresentationIdentity item2 = new RevealPresentationIdentity(item.NetworkObjectId, item.FindId);
				if (instance.presentedNetworkFinds.Add(item2))
				{
					BuriedFindRevealPresentation.Play(item);
				}
			}
		}

		internal static void RequestReconciliationServer(HaystackDirector director)
		{
			if (director == null || !director.IsServer || !director.IsSpawned)
			{
				return;
			}
			if (instance == null)
			{
				EnsureRuntime();
			}
			if (!(instance == null))
			{
				instance.subscribed.Add(director);
				instance.pendingReconciliation.Add(director);
				instance.nextRestoreRetryAt = 0f;
				if (instance.RestorePromotedFindsServer(director))
				{
					instance.pendingReconciliation.Remove(director);
				}
			}
		}

		private void SubscribeDirectors()
		{
			if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
			{
				return;
			}
			HaystackDirector.CopyActiveDirectors(directorDiscoveryScratch);
			for (int i = 0; i < directorDiscoveryScratch.Count; i++)
			{
				HaystackDirector haystackDirector = directorDiscoveryScratch[i];
				if (!(haystackDirector == null) && haystackDirector.IsSpawned && subscribed.Add(haystackDirector))
				{
					haystackDirector.BuriedFindRevealedServer += HandleRevealServer;
					pendingReconciliation.Add(haystackDirector);
					if (RestorePromotedFindsServer(haystackDirector))
					{
						pendingReconciliation.Remove(haystackDirector);
					}
				}
			}
		}

		private static void HandleRevealServer(BuriedFindReveal reveal)
		{
			HaystackDirector director = reveal.Director;
			if (director == null || reveal.FindId == 0 || !TryResolveAnchoredRevealPosition(director, reveal.Position, out var resolved))
			{
				return;
			}
			if (HaystackDirector.OrdinaryDiscoveryTool(reveal.Type) != HayTool.None)
			{
				if (!director.RevealPortableFanServer(reveal.FindId, resolved, reveal.Rotation))
				{
					instance?.pendingReconciliation.Add(director);
				}
			}
			else
			{
				SpawnFindServer(director, reveal.FindId, reveal.Type, resolved, reveal.Rotation, 0, BuriedFindLifecycle.Revealed, 0uL, "", "", anchorUntilPickedUp: true, playRevealPresentation: true);
			}
		}

		private static BuriedFindItem SpawnFindServer(HaystackDirector director, uint findId, BuriedFindType type, Vector3 position, Quaternion rotation, int variantStage, BuriedFindLifecycle requestedLifecycle, ulong attachmentNetworkId = 0uL, string attachmentSocket = "", string attachmentTargetPath = "", bool anchorUntilPickedUp = false, bool playRevealPresentation = false, Dictionary<uint, BuriedFindItem> existingById = null)
		{
			BuriedFindItem value = null;
			if (existingById != null)
			{
				existingById.TryGetValue(findId, out value);
			}
			else
			{
				value = FindExistingForDirector(director, findId);
			}
			if (value != null)
			{
				value.ReportStateServer(requestedLifecycle, variantStage, attachmentNetworkId, attachmentSocket, attachmentTargetPath);
				if (playRevealPresentation)
				{
					value.PlayBuriedRevealPresentationServer();
				}
				return value;
			}
			string text;
			switch (type)
			{
			case BuriedFindType.BeeNest:
				text = "BuriedFinds/BeeNest";
				break;
			case BuriedFindType.WrappedPackage:
			{
				HayTool hayTool = BuriedFindInventory.ToTool(type, variantStage);
				text = ((hayTool == HayTool.PigPlush || hayTool == HayTool.MrTidy) ? "BuriedFinds/PigPlush" : "BuriedFinds/WrappedPackage");
				break;
			}
			case BuriedFindType.GardenGnome:
				text = "BuriedFinds/GardenGnome";
				break;
			case BuriedFindType.BowlingBall:
				text = "BuriedFinds/BowlingBall";
				break;
			case BuriedFindType.UnlabeledPills:
				text = "FullGameTools/UnlabeledPills";
				break;
			case BuriedFindType.Basketball:
				text = "FullGameTools/Basketball";
				break;
			case BuriedFindType.Plunger:
				text = "BuriedFinds/Plunger";
				break;
			case BuriedFindType.Nail:
				text = "BuriedFinds/Nail";
				break;
			case BuriedFindType.Bomb:
				text = "BuriedFinds/Bomb";
				break;
			case BuriedFindType.Dynamite:
				text = "BuriedFinds/Dynamite";
				break;
			case BuriedFindType.Rock:
				text = "BuriedFinds/Rock";
				break;
			case BuriedFindType.Carrot:
				text = "BuriedFinds/Carrot";
				break;
			case BuriedFindType.Megaphone:
				text = "FullGameTools/Megaphone";
				break;
			case BuriedFindType.Balloon:
				text = "FullGameTools/Balloon";
				break;
			case BuriedFindType.AirstrikeRemote:
				text = "FullGameTools/AirstrikeRemote";
				break;
			case BuriedFindType.JokerNeedle:
				text = "BuriedFinds/Nail";
				break;
			case BuriedFindType.Dice:
				text = "BuriedFinds/Dice";
				break;
			case BuriedFindType.SoulOrb:
				text = "BuriedFinds/SoulOrb";
				break;
			case BuriedFindType.Bone:
				text = "BuriedFinds/Bone";
				break;
			default:
				text = string.Empty;
				break;
			}
			string text2 = text;
			GameObject gameObject = (string.IsNullOrEmpty(text2) ? null : global::RecoveryArt.LoadModel(text2));
			if (gameObject == null)
			{
				Debug.LogError("Buried find prefab is not authored/registered: " + text2);
				return null;
			}
			BuriedFindItem item = null;
			if (RuntimeNetworkSpawner.SpawnServer(gameObject, position, rotation, (GameObject actor) =>
			{
				Scene scene = ((director != null) ? director.gameObject.scene : default(Scene));
				if (scene.IsValid() && scene.isLoaded && actor.scene.handle != scene.handle)
				{
					SceneManager.MoveGameObjectToScene(actor, scene);
				}
				item = actor.GetComponent<BuriedFindItem>();
				item?.ConfigureBeforeSpawnServer(director, findId, type, variantStage, anchorUntilPickedUp);
			}) == null || item == null)
			{
				return null;
			}
			item.ReportStateServer(requestedLifecycle, variantStage, attachmentNetworkId, attachmentSocket, attachmentTargetPath);
			existingById?.Add(findId, item);
			if (playRevealPresentation)
			{
				item.PlayBuriedRevealPresentationServer();
			}
			return item;
		}

		private static BuriedFindItem FindExistingForDirector(HaystackDirector director, uint findId)
		{
			if (director == null || findId == 0)
			{
				return null;
			}
			BuriedFindItem buriedFindItem = BuriedFindItem.FindSpawnedById(findId);
			if (!BelongsToDirector(buriedFindItem, director))
			{
				return null;
			}
			return buriedFindItem;
		}

		private static bool BelongsToDirector(BuriedFindItem item, HaystackDirector director)
		{
			if (item != null && director != null && item.SourceDirector == director)
			{
				return item.gameObject.scene.handle == director.gameObject.scene.handle;
			}
			return false;
		}

		private Dictionary<uint, BuriedFindItem> BuildActorLookup(HaystackDirector director)
		{
			Dictionary<uint, BuriedFindItem> dictionary = new Dictionary<uint, BuriedFindItem>(Mathf.Max(1, (!(director != null)) ? 1 : director.BuriedFindCount));
			if (director == null)
			{
				return dictionary;
			}
			BuriedFindItem.CopySpawnedFinds(findDiscoveryScratch);
			for (int i = 0; i < findDiscoveryScratch.Count; i++)
			{
				BuriedFindItem buriedFindItem = findDiscoveryScratch[i];
				if (BelongsToDirector(buriedFindItem, director) && buriedFindItem.FindId != 0 && !dictionary.ContainsKey(buriedFindItem.FindId))
				{
					dictionary.Add(buriedFindItem.FindId, buriedFindItem);
				}
			}
			return dictionary;
		}

		public static bool DevSpawnTransientFindServer(HaystackDirector director, BuriedFindType type, Vector3 position, Quaternion rotation, out string failure)
		{
			failure = string.Empty;
			if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer || director == null || !director.IsSpawned)
			{
				failure = "The server-side buried-object runtime is not ready.";
				return false;
			}
			uint findId = ResolveTransientFindId();
			BuriedFindItem buriedFindItem = SpawnFindServer(director, findId, type, position, rotation, 0, BuriedFindLifecycle.World, 0uL, "", "", anchorUntilPickedUp: true, playRevealPresentation: true);
			if (buriedFindItem == null)
			{
				failure = $"The {type} network prefab is missing or not registered.";
				return false;
			}
			if (buriedFindItem.Body != null)
			{
				buriedFindItem.Body.linearVelocity = Vector3.zero;
				buriedFindItem.Body.angularVelocity = Vector3.zero;
				buriedFindItem.Body.useGravity = false;
				buriedFindItem.Body.isKinematic = true;
				buriedFindItem.Body.Sleep();
			}
			return true;
		}

		public static BuriedFindItem SpawnPurchasedExplosiveServer(HaystackDirector director, BuriedFindType type, Pose pose, out string failure)
		{
			failure = string.Empty;
			if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer || director == null || !director.IsSpawned || (type != BuriedFindType.Bomb && type != BuriedFindType.Dynamite))
			{
				failure = "The explosive delivery runtime is not ready.";
				return null;
			}
			if (!director.HasExternalBuriedFindCapacityServer)
			{
				failure = "There are too many saved explosive deliveries.";
				return null;
			}
			bool hotPotato = type == BuriedFindType.Bomb && global::RecoveryAirdropTrail.Dispatching;
			var player = NetworkManager.Singleton.LocalClient?.PlayerObject;
            bool keepBombInPlace = false;
            if (hotPotato && player != null)
            {
                Vector3 origin = player.transform.position;
                Vector3 forward = Vector3.ProjectOnPlane(pose.position - origin, Vector3.up).normalized;
                var playerCapsule = player.GetComponentInChildren<CapsuleCollider>();
                float playerHeight = playerCapsule ? Mathf.Max(1.8f, playerCapsule.bounds.size.y) : 1.8f;
                const float clearance = 1.65f;
                float modelClearance = playerHeight * 1.65f * .5f * 1.48f + .12f;
                Bounds bombExclusion = default;
                bool hasBlindbox = director.TryGetComponent<RecoveryBlindbox>(out var blindbox)
                    && blindbox.TryChestExclusion(out bombExclusion);
                if (hasBlindbox) bombExclusion.Expand(2f * modelClearance);
                keepBombInPlace = true;
                for (int i = 0; i < 16; i++)
                {
                    var side = Quaternion.Euler(0f, ((i + 1) / 2) * 22.5f * (i % 2 == 0 ? 1f : -1f), 0f) * forward;
                    var point = origin + side * 4.1f + Vector3.up * 2f;
                    // Search at the player's depth. The column surface may be the roof of a tunnel.
                    if ((hasBlindbox && bombExclusion.Contains(point)) ||
                        Physics.CheckSphere(point, clearance, ~0, QueryTriggerInteraction.Ignore)) continue;
                    pose.position = point;
                    keepBombInPlace = false;
                    break;
                }
                if (keepBombInPlace)
                {
                    Vector3 fallback = origin + Vector3.up * 2f;
                    if (hasBlindbox && bombExclusion.Contains(fallback))
                    {
                        Vector3 left = new Vector3(bombExclusion.min.x - .05f, fallback.y, fallback.z);
                        Vector3 right = new Vector3(bombExclusion.max.x + .05f, fallback.y, fallback.z);
                        Vector3 back = new Vector3(fallback.x, fallback.y, bombExclusion.min.z - .05f);
                        Vector3 front = new Vector3(fallback.x, fallback.y, bombExclusion.max.z + .05f);
                        var candidates = new[] { left, right, back, front };
                        float closest = float.PositiveInfinity;
                        foreach (var candidate in candidates)
                        {
                            float distance = (candidate - fallback).sqrMagnitude;
                            if (distance >= closest) continue;
                            closest = distance;
                            pose.position = candidate;
                        }
                        keepBombInPlace = Physics.CheckSphere(pose.position, clearance, ~0, QueryTriggerInteraction.Ignore);
                    }
                    else pose.position = fallback;
                }
            }
			uint num = 0u;
			for (int i = 0; i < 4096; i++)
			{
				uint num2 = ResolvePurchasedFindId();
				if (director.TryRegisterExternalBuriedFindServer(num2, type, pose))
				{
					num = num2;
					break;
				}
			}
			if (num == 0)
			{
				failure = "There are too many saved explosive deliveries.";
				return null;
			}
			BuriedFindItem buriedFindItem = SpawnFindServer(director, num, type, pose.position, pose.rotation, 0, BuriedFindLifecycle.World, 0uL);
			if (buriedFindItem != null)
			{
				if (hotPotato)
				{
                    if (keepBombInPlace && buriedFindItem.Body != null)
                    {
                        var body = buriedFindItem.Body;
                        body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                        body.isKinematic = true;
                        foreach (var collider in buriedFindItem.GetComponentsInChildren<Collider>(true))
                            if (!collider.isTrigger) collider.enabled = false;
                    }
                    var sender = RecoveryGiftPanel.BindPotato(buriedFindItem.transform);
                    if (sender != null) sender.Model = buriedFindItem.transform;
                    if(buriedFindItem is ExplosiveFindItemBase hotBomb) hotBomb.hotPotatoAccent=true;
					var visual = buriedFindItem.transform.Find("Visual");
					if (visual != null)
					{
						float width = 0f;
                        MeshRenderer shell = null;
						foreach (var mesh in visual.GetComponentsInChildren<MeshRenderer>())
                        {
                            if (!mesh.enabled || mesh.name == "Object_3") continue;
                            var size = mesh.bounds.size;
                            float diameter = Mathf.Min(size.x,size.y,size.z);
                            if (diameter <= width) continue;
                            width = diameter;
                            shell = mesh;
                        }
						var capsule = player != null ? player.GetComponentInChildren<CapsuleCollider>() : null;
						float height = capsule != null ? Mathf.Max(1.8f, capsule.bounds.size.y) : 1.8f;
						if (width > 0.001f)
							visual.localScale *= height * 1.65f / width;
						var sphere = buriedFindItem.GetComponent<SphereCollider>();
                        if (sphere && width > .001f)
                        {
                            Vector3 scale = buriedFindItem.transform.lossyScale;
                            var shellBounds = shell.bounds;
                            sphere.center = buriedFindItem.transform.InverseTransformPoint(shellBounds.center);
                            sphere.radius = shellBounds.extents.y / Mathf.Max(.001f, Mathf.Max(Mathf.Abs(scale.x),Mathf.Abs(scale.y),Mathf.Abs(scale.z)));
                            foreach (var collider in visual.GetComponentsInChildren<Collider>(true))
                                if (!collider.isTrigger) collider.enabled = false;
                        }
                        if (sender != null)
                        {
                            var badge = new GameObject("Hot Potato sender anchor").transform;
                            badge.SetParent(visual, false);
                            badge.position = shell ? shell.bounds.center : visual.position;
                            sender.Model = badge;
                        }
                        var body = buriedFindItem.GetComponent<Rigidbody>();
                        if (body && !body.isKinematic) body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                        Debug.Log($"[HotPotato] body width before={width}, target={height * 1.65f}");
					}
				}
				return buriedFindItem;
			}
			director.TryRemoveExternalBuriedFindRecordServer(num);
			failure = $"The {type} network prefab is missing or not registered.";
			return null;
		}

		public static BuriedFindItem SpawnClawPrizeServer(HaystackDirector director, ClawPrizeRarity rarity, Pose pose, bool cash = false)
		{
			if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer || director == null || !director.IsSpawned || (int)rarity > 3)
			{
				return null;
			}
			for (int i = 0; i < 4096; i++)
			{
				uint findId = ResolvePurchasedFindId();
				if (director.TryRegisterExternalBuriedFindServer(findId, BuriedFindType.WrappedPackage, pose))
				{
					BuriedFindItem buriedFindItem = SpawnFindServer(director, findId, BuriedFindType.WrappedPackage, pose.position, pose.rotation, cash ? PigPlushFindItem.CashPrizeStage(rarity) : ((int)(8 + rarity)), BuriedFindLifecycle.World, 0uL);
					if (buriedFindItem != null)
					{
						return buriedFindItem;
					}
					director.TryRemoveExternalBuriedFindRecordServer(findId);
					return null;
				}
			}
			return null;
		}

		public static BuriedFindItem SpawnStreamerSupplyCrateServer(HaystackDirector director, Pose pose)
		{
			return SpawnStreamerFindServer(director, BuriedFindType.WrappedPackage, pose);
		}

		public static BuriedFindItem SpawnStreamerFindServer(HaystackDirector director, BuriedFindType type, Pose pose)
		{
			if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer || !HaystackDirector.IsDeliverableFindType(type) || director == null || !director.IsSpawned || !director.HasExternalBuriedFindCapacityServer)
			{
				return null;
			}
			for (int i = 0; i < 4096; i++)
			{
				uint findId = ResolvePurchasedFindId();
				if (director.TryRegisterExternalBuriedFindServer(findId, type, pose))
				{
					BuriedFindItem buriedFindItem = SpawnFindServer(director, findId, type, pose.position, pose.rotation, 0, BuriedFindLifecycle.World, 0uL);
					if (buriedFindItem != null)
					{
						return buriedFindItem;
					}
					director.TryRemoveExternalBuriedFindRecordServer(findId);
					return null;
				}
			}
			return null;
		}

		public static BuriedFindItem SpawnMrTidyServer(HaystackDirector director, Pose pose)
		{
			if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer || director == null || !director.IsSpawned)
			{
				return null;
			}
			for (int i = 0; i < 4096; i++)
			{
				uint findId = ResolvePurchasedFindId();
				if (director.TryRegisterExternalBuriedFindServer(findId, BuriedFindType.WrappedPackage, pose))
				{
					BuriedFindItem buriedFindItem = SpawnFindServer(director, findId, BuriedFindType.WrappedPackage, pose.position, pose.rotation, 24, BuriedFindLifecycle.World, 0uL);
					if (buriedFindItem != null)
					{
						return buriedFindItem;
					}
					director.TryRemoveExternalBuriedFindRecordServer(findId);
					return null;
				}
			}
			return null;
		}

		internal static BuriedFindItem SpawnStoredLootServer(HaystackDirector director, uint findId, BuriedFindType type, int variantStage, Pose pose)
		{
			if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer || director == null || !director.IsSpawned || findId == 0)
			{
				return null;
			}
			return SpawnFindServer(director, findId, type, pose.position, pose.rotation, variantStage, BuriedFindLifecycle.World, 0uL);
		}

		internal static BuriedFindItem SpawnPatchCarrotServer(HaystackDirector director, uint id, Pose pose)
		{
			if (!director.TryRegisterExternalBuriedFindServer(id, BuriedFindType.Carrot, pose))
			{
				return null;
			}
			BuriedFindItem buriedFindItem = SpawnFindServer(director, id, BuriedFindType.Carrot, pose.position, pose.rotation, 0, BuriedFindLifecycle.World, 0uL, "", "", anchorUntilPickedUp: true);
			if (buriedFindItem == null)
			{
				director.TryRemoveExternalBuriedFindRecordServer(id);
			}
			return buriedFindItem;
		}

		internal static BuriedFindItem SpawnCourtBasketballServer(HaystackDirector director, Pose pose)
		{
			if (!FullGameFeatures.Enabled)
			{
				return null;
			}
			BuriedFindItem buriedFindItem = BuriedFindItem.FindSpawnedById(3154116609u);
			if (buriedFindItem != null)
			{
				return buriedFindItem;
			}
			if (!director.TryRegisterExternalBuriedFindServer(3154116609u, BuriedFindType.Basketball, pose))
			{
				return null;
			}
			BuriedFindItem buriedFindItem2 = SpawnFindServer(director, 3154116609u, BuriedFindType.Basketball, pose.position, pose.rotation, 0, BuriedFindLifecycle.World, 0uL);
			if (buriedFindItem2 == null)
			{
				director.TryRemoveExternalBuriedFindRecordServer(3154116609u);
			}
			return buriedFindItem2;
		}

		public static BuriedFindItem SpawnSurfaceRockServer(HaystackDirector director, uint findId, Pose pose, out string failure)
		{
			failure = string.Empty;
			if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer || director == null || !director.IsSpawned || findId < 3221225472u || findId >= 3489660928u)
			{
				failure = "The surface-rock runtime is not ready.";
				return null;
			}
			if (!director.TryRegisterExternalBuriedFindServer(findId, BuriedFindType.Rock, pose))
			{
				failure = "That surface rock already exists or the save actor limit was reached.";
				return null;
			}
			BuriedFindItem buriedFindItem = SpawnFindServer(director, findId, BuriedFindType.Rock, pose.position, pose.rotation, 0, BuriedFindLifecycle.World, 0uL);
			if (buriedFindItem != null)
			{
				return buriedFindItem;
			}
			director.TryRemoveExternalBuriedFindRecordServer(findId);
			failure = "The Rock network prefab is missing or not registered.";
			return null;
		}

		internal static BuriedFindItem SpawnTributeGnomeServer(HaystackDirector director, Pose pose, int day)
		{
			uint num = ResolvePurchasedFindId();
			if (!director.TryRegisterExternalBuriedFindServer(num, BuriedFindType.GardenGnome, pose))
			{
				return null;
			}
			BuriedFindItem buriedFindItem = SpawnFindServer(director, num, BuriedFindType.GardenGnome, pose.position, pose.rotation, 0, BuriedFindLifecycle.World, 0uL, "", "", anchorUntilPickedUp: true);
			if (buriedFindItem == null)
			{
				director.TryRemoveExternalBuriedFindRecordServer(num);
				return null;
			}
			director.RegisterTributeGnomeDayServer(num, day);
			return buriedFindItem;
		}

		private static uint ResolvePurchasedFindId()
		{
			for (int i = 0; i < 268435455; i++)
			{
				uint num = nextPurchasedFindId++;
				if (num < 3489660928u || num >= 3758096384u)
				{
					num = (nextPurchasedFindId = 3489660928u);
				}
				if (BuriedFindItem.FindSpawnedById(num) == null)
				{
					return num;
				}
			}
			return 3758096383u;
		}

		private static uint ResolveTransientFindId()
		{
			for (int i = 0; i < 4096; i++)
			{
				uint num = nextTransientFindId++;
				if (num == 0)
				{
					num = (nextTransientFindId = 4026531840u);
				}
				if (BuriedFindItem.FindSpawnedById(num) == null)
				{
					return num;
				}
			}
			return (uint)(Environment.TickCount | int.MinValue);
		}

		private bool RestorePromotedFindsServer(HaystackDirector director)
		{
			if (director == null || !director.IsSpawned || director.BuriedFindCount <= 0)
			{
				return false;
			}
			Dictionary<uint, BuriedFindItem> dictionary = BuildActorLookup(director);
			bool result = true;
			for (int i = 0; i < director.BuriedFindCount; i++)
			{
				if (!director.TryGetBuriedFindSnapshot(i, out var snapshot) || snapshot == null || snapshot.findId == 0 || snapshot.lifecycle == 4 || snapshot.lifecycle == 6)
				{
					continue;
				}
				if (HaystackDirector.OrdinaryDiscoveryTool((BuriedFindType)snapshot.type) != HayTool.None)
				{
					if (snapshot.lifecycle != 0 && !director.RevealPortableFanServer(snapshot.findId, new Vector3(snapshot.positionX, snapshot.positionY, snapshot.positionZ), Quaternion.Euler(0f, new Quaternion(snapshot.rotationX, snapshot.rotationY, snapshot.rotationZ, snapshot.rotationW).eulerAngles.y, 0f)))
					{
						result = false;
					}
					continue;
				}
				if ((byte)snapshot.type == 9)
				{
					int lifecycle = snapshot.lifecycle;
					if (lifecycle == 0 || lifecycle == 1)
					{
						if (!CarrotPatch.TryResolveOutdoorFindPose(director, snapshot.findId, out var pose) || !director.TryUpdateBuriedFindStateServer(snapshot.findId, BuriedFindLifecycle.World, pose.position, pose.rotation, snapshot.variantStage, 0uL))
						{
							result = false;
							continue;
						}
						snapshot.lifecycle = 2;
						snapshot.positionX = pose.position.x;
						snapshot.positionY = pose.position.y;
						snapshot.positionZ = pose.position.z;
						snapshot.rotationX = pose.rotation.x;
						snapshot.rotationY = pose.rotation.y;
						snapshot.rotationZ = pose.rotation.z;
						snapshot.rotationW = pose.rotation.w;
						if (dictionary.TryGetValue(snapshot.findId, out var value) && value is CarrotFindItem carrotFindItem)
						{
							carrotFindItem.RelocateBuriedCarrotServer(pose);
						}
					}
				}
				if (dictionary.TryGetValue(snapshot.findId, out var value2))
				{
					if (value2 is GardenGnomeFindItemBase gnome && snapshot.lifecycle == 3)
					{
						GnomeDisplayPedestalBase.TryRestoreAnyServer(gnome);
					}
					if (value2 is PlungerFindItemBase plungerFindItemBase && (snapshot.attachmentNetworkId != 0L || !string.IsNullOrWhiteSpace(snapshot.attachmentTargetPath)))
					{
						plungerFindItemBase.RestoreAttachmentServer(snapshot.attachmentNetworkId, snapshot.attachmentSocket, snapshot.attachmentTargetPath);
					}
					continue;
				}
				Quaternion quaternion = new Quaternion(snapshot.rotationX, snapshot.rotationY, snapshot.rotationZ, snapshot.rotationW);
				if (quaternion.x * quaternion.x + quaternion.y * quaternion.y + quaternion.z * quaternion.z + quaternion.w * quaternion.w < 0.01f)
				{
					quaternion = Quaternion.identity;
				}
				BuriedFindLifecycle buriedFindLifecycle = (BuriedFindLifecycle)snapshot.lifecycle;
				if (buriedFindLifecycle == BuriedFindLifecycle.Inventory || (buriedFindLifecycle == BuriedFindLifecycle.Displayed && (byte)snapshot.type == 2))
				{
					buriedFindLifecycle = BuriedFindLifecycle.World;
				}
				Vector3 resolved = new Vector3(snapshot.positionX, snapshot.positionY, snapshot.positionZ);
				bool flag = buriedFindLifecycle == BuriedFindLifecycle.Hidden || buriedFindLifecycle == BuriedFindLifecycle.Revealed;
				if (buriedFindLifecycle == BuriedFindLifecycle.Hidden)
				{
					if (!director.TryGetBuriedFindAnchorPose(snapshot.logicalStrandIndex, out var pose2))
					{
						result = false;
						continue;
					}
					resolved = pose2.position;
					quaternion = pose2.rotation;
				}
				if (flag && !TryResolveAnchoredRevealPosition(director, resolved, out resolved))
				{
					result = false;
					continue;
				}
				BuriedFindItem buriedFindItem = SpawnFindServer(director, snapshot.findId, (BuriedFindType)snapshot.type, resolved, quaternion.normalized, snapshot.variantStage, buriedFindLifecycle, snapshot.attachmentNetworkId, snapshot.attachmentSocket, snapshot.attachmentTargetPath, flag || ((byte)snapshot.type == 9 && CarrotPatch.IsPatchId(snapshot.findId) && snapshot.variantStage == 0), playRevealPresentation: false, dictionary);
				if (buriedFindItem == null)
				{
					result = false;
					continue;
				}
				if (buriedFindItem is AirstrikeRemoteFindItem airstrikeRemoteFindItem && snapshot.airstrikeActive)
				{
					airstrikeRemoteFindItem.RestoreAirstrikeServer(snapshot.airstrikeElapsed, snapshot.airstrikeNextBomb, snapshot.airstrikeRadius, snapshot.airstrikeHeight, (snapshot.airstrikeRouteSaved && float.IsFinite(snapshot.airstrikeRouteYaw)) ? new float?(snapshot.airstrikeRouteYaw) : ((float?)null));
				}
				if (buriedFindItem is ExplosiveFindItemBase explosiveFindItemBase && snapshot.explosiveFuseLit)
				{
					explosiveFindItemBase.RestoreFuseServer(lit: true, snapshot.explosiveFuseRemainingSeconds);
				}
				if (buriedFindItem is GardenGnomeFindItemBase gnome2 && buriedFindLifecycle == BuriedFindLifecycle.Displayed)
				{
					GnomeDisplayPedestalBase.TryRestoreAnyServer(gnome2);
				}
				if (buriedFindItem is PlungerFindItemBase plungerFindItemBase2 && (snapshot.attachmentNetworkId != 0L || !string.IsNullOrWhiteSpace(snapshot.attachmentTargetPath)))
				{
					plungerFindItemBase2.RestoreAttachmentServer(snapshot.attachmentNetworkId, snapshot.attachmentSocket, snapshot.attachmentTargetPath);
				}
			}
			return result;
		}

		private static void HandleSwarmRequestedServer(BeeNestFindItemBase nest, Vector3 position)
		{
			if (!(NetworkManager.Singleton == null) && NetworkManager.Singleton.IsServer && !NeedleGameMode.IsFreePlayScene(nest))
			{
				GameObject gameObject = global::RecoveryArt.LoadModel("BuriedFinds/BeeSwarm");
				if (!(gameObject == null))
				{
					RuntimeNetworkSpawner.SpawnServer(gameObject, position, Quaternion.identity)?.GetComponent<BeeSwarmController>()?.BeginServer();
				}
			}
		}

		private static void HandleSwarmDamageServer(PlayerVitals vitals, float damage, Vector3 sourceWorld, bool sentByChat)
		{
			if (!(vitals == null) && !vitals.IsDowned && (sentByChat || !NeedleGameMode.IsFreePlayScene(vitals)))
			{
				int sting = Mathf.Min(Mathf.Max(1, Mathf.RoundToInt(damage)), vitals.Health - 1);
                if (sting > 0) vitals.ApplyDamageServer(sting, sourceWorld);
			}
		}

		public static void DespawnForRunResetServer(HaystackDirector director)
		{
			if (director == null || NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
			{
				return;
			}
			BuriedFindItem[] array = UnityEngine.Object.FindObjectsByType<BuriedFindItem>(FindObjectsSortMode.None);
			foreach (BuriedFindItem buriedFindItem in array)
			{
				if (!(buriedFindItem == null) && !(buriedFindItem.SourceDirector != director) && !(buriedFindItem.NetworkObject == null))
				{
					RuntimeNetworkSpawner.DespawnServer(buriedFindItem.NetworkObject);
				}
			}
			BeeSwarmControllerBase[] array2 = UnityEngine.Object.FindObjectsByType<BeeSwarmControllerBase>(FindObjectsSortMode.None);
			for (int j = 0; j < array2.Length; j++)
			{
				if (array2[j] != null && array2[j].NetworkObject != null)
				{
					RuntimeNetworkSpawner.DespawnServer(array2[j].NetworkObject);
				}
			}
			if (instance == null)
			{
				EnsureRuntime();
			}
			if (instance != null)
			{
				instance.pendingReconciliation.Add(director);
				instance.nextRestoreRetryAt = 0f;
			}
		}

		public static void DespawnHiddenForRefillServer(HaystackDirector director)
		{
			DespawnHiddenForRefillServer(director, null);
		}

		public static void DespawnHiddenForRefillServer(HaystackDirector director, ICollection<uint> reburied)
		{
			if (director == null || !director.IsServer)
			{
				return;
			}
			Dictionary<uint, int> dictionary = new Dictionary<uint, int>();
			for (int i = 0; i < director.BuriedFindCount; i++)
			{
				if (director.TryGetBuriedFindSnapshot(i, out var snapshot) && snapshot != null && snapshot.findId != 0)
				{
					dictionary[snapshot.findId] = snapshot.lifecycle;
				}
			}
			BuriedFindItem[] array = UnityEngine.Object.FindObjectsByType<BuriedFindItem>(FindObjectsSortMode.None);
			foreach (BuriedFindItem buriedFindItem in array)
			{
				if (buriedFindItem.SourceDirector == director && buriedFindItem.NetworkObject != null && (RetiresWithOldPile(dictionary.TryGetValue(buriedFindItem.FindId, out var value), value) || (reburied != null && reburied.Contains(buriedFindItem.FindId))))
				{
					RuntimeNetworkSpawner.DespawnServer(buriedFindItem.NetworkObject);
				}
			}
			if (instance == null)
			{
				EnsureRuntime();
			}
			if (instance != null)
			{
				instance.pendingReconciliation.Add(director);
				instance.nextRestoreRetryAt = 0f;
			}
		}

		internal static bool RetiresWithOldPile(bool hasRecord, int lifecycle)
		{
			if (hasRecord)
			{
				return lifecycle == 0;
			}
			return false;
		}

		internal static int SettleForNewHaystackServer(HaystackDirector director, ICollection<uint> releasedFromOldPile)
		{
			if (director == null || !director.IsServer || !director.IsSpawned)
			{
				return 0;
			}
			List<BuriedFindItem> list = new List<BuriedFindItem>();
			BuriedFindItem.CopySpawnedFinds(list);
			int num = 0;
			foreach (BuriedFindItem item in list)
			{
				if (!BelongsToDirector(item, director) || item.IsHeld || item.InventoryStowed)
				{
					continue;
				}
				if (releasedFromOldPile != null && releasedFromOldPile.Contains(item.FindId))
				{
					if (item.ReleaseFromOldPileServer())
					{
						num++;
					}
				}
				else
				{
					item.WakeLooseServer();
				}
			}
			return num;
		}

		public static void FlushForSaveServer(HaystackDirector director)
		{
			if (director == null || NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
			{
				return;
			}
			BuriedFindItem[] array = UnityEngine.Object.FindObjectsByType<BuriedFindItem>(FindObjectsSortMode.None);
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i] != null && array[i].SourceDirector == director)
				{
					array[i].FlushPersistenceServer();
				}
			}
		}

		private static bool TryResolveAnchoredRevealPosition(HaystackDirector director, Vector3 source, out Vector3 resolved)
		{
			resolved = source;
			if (director != null && float.IsFinite(source.x) && float.IsFinite(source.y))
			{
				return float.IsFinite(source.z);
			}
			return false;
		}
	}
}
