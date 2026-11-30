using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack.Gameplay
{
	public class WrappedPackageFindItemBase : ChargedBuriedFindItem
	{
		public const int ResolvedPigStage = 32;

		[SerializeField]
		[Range(2f, 8f)]
		private int nestedBoxCount = 4;

		[SerializeField]
		private string pigResourcePath = "BuriedFinds/PigPlush";

		[SerializeField]
		[Min(0.05f)]
		private float punchlinePauseSeconds = 0.34f;

		private readonly NetworkVariable<bool> finalRevealPending = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<bool> networkWasCarried = new NetworkVariable<bool>(value: false);

		private Vector3 authoredVisualScale;

		private Vector3 authoredColliderSize;

		private Vector3 authoredColliderCenter;

		private BoxCollider packageCollider;

		private bool presentationInitialized;

		private float finalRevealAt = float.PositiveInfinity;

		private float localStepAnimationStartedAt = float.NegativeInfinity;

		private WrappedPackageReward packageReward;

		private bool rewardResolved;

		public bool CanOpenWhileDropped
		{
			get
			{
				if (!base.IsHeld && !base.InventoryStowed && networkWasCarried.Value)
				{
					return !finalRevealPending.Value;
				}
				return false;
			}
		}

		public override bool IsAvailableAsHandheld
		{
			get
			{
				if (base.IsAvailableAsHandheld)
				{
					return !finalRevealPending.Value;
				}
				return false;
			}
		}

		public override bool AllowsWorldInteract
		{
			get
			{
				if (!base.AllowsWorldInteract)
				{
					return CanOpenWhileDropped;
				}
				return true;
			}
		}

		internal override bool TryStowInHotbarServer()
		{
			if (!base.TryStowInHotbarServer())
			{
				return false;
			}
			networkWasCarried.Value = true;
			return true;
		}

		public override bool TryInteractOwner(HandheldItemController holder)
		{
			if (!CanOpenWhileDropped || holder == null || !holder.IsOwner)
			{
				return false;
			}
			OpenNextServerRpc();
			return true;
		}

		public override string GetContextPromptOwner(HandheldItemController holder)
		{
			if (CanOpenWhileDropped)
			{
				return "E  Open";
			}
			if (!base.IsHeld)
			{
				return string.Empty;
			}
			return "HOLD RIGHT CLICK  Throw    G  Drop";
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			ApplyStagePresentation(base.VariantStage);
		}

		protected override void UpdateItemPresentation()
		{
			base.UpdateItemPresentation();
			ApplyStagePresentation(base.VariantStage);
		}

		[ServerRpc(RequireOwnership = false)]
		private void OpenNextServerRpc(ServerRpcParams rpcParams = default(ServerRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendServerRpc(3241469857u, rpcParams, RpcDelivery.Reliable);
				__endSendServerRpc(ref bufferWriter, 3241469857u, rpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute || (!networkManager.IsServer && !networkManager.IsHost))
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			if (!CanOpenWhileDropped || base.NetworkManager == null || !base.NetworkManager.ConnectedClients.TryGetValue(rpcParams.Receive.SenderClientId, out var value) || value.PlayerObject == null)
			{
				return;
			}
			PhysicsPlayerController component = value.PlayerObject.GetComponent<PhysicsPlayerController>();
			if (!(component == null) && !((component.ServerEyePosition - base.transform.position).sqrMagnitude > 20.25f))
			{
				int num = base.VariantStage + 1;
				if (num < nestedBoxCount)
				{
					PackageStepClientRpc(base.transform.position, num, nestedBoxCount);
					SetVariantStageServer(num);
					ReportStateServer(BuriedFindLifecycle.World, num, 0uL);
				}
				else
				{
					finalRevealPending.Value = true;
					packageReward = (WrappedPackageReward)UnityEngine.Random.Range(0, 5);
					NeedleRunFunStats.RecordPackageOpened(rpcParams.Receive.SenderClientId);
					finalRevealAt = Time.unscaledTime + Mathf.Max(0.05f, punchlinePauseSeconds);
					PackageStepClientRpc(base.transform.position, nestedBoxCount, nestedBoxCount);
				}
			}
		}

		protected override void OnServerFixedUpdate()
		{
			base.OnServerFixedUpdate();
			if (base.IsServer && finalRevealPending.Value && !(Time.unscaledTime < finalRevealAt))
			{
				ResolveRewardServer();
			}
		}

		[ClientRpc]
		private void PackageStepClientRpc(Vector3 worldPosition, int nextStage, int totalBoxes)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				ClientRpcParams clientRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendClientRpc(2807077444u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in worldPosition);
				BytePacker.WriteValueBitPacked(bufferWriter, nextStage);
				BytePacker.WriteValueBitPacked(bufferWriter, totalBoxes);
				__endSendClientRpc(ref bufferWriter, 2807077444u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				localStepAnimationStartedAt = Time.unscaledTime;
				GameplayEventSfx.PlayAttached(GameplaySfxEvent.PackageUnwrap, base.transform, Mathf.Lerp(0.92f, 1.12f, Mathf.InverseLerp(0f, totalBoxes, nextStage)), 0.72f);
				GameplayVfxRouter.Play(GameplayVfxEvent.ContactPuff, worldPosition + Vector3.up * 0.08f, Vector3.up, 0.6f);
				GameplayVfxRouter.Play(GameplayVfxEvent.PickupChaff, worldPosition, Vector3.up, 0.35f);
			}
		}

		private void ApplyStagePresentation(int stage)
		{
			if (base.VisualRoot == null)
			{
				return;
			}
			if (!presentationInitialized)
			{
				presentationInitialized = true;
				authoredVisualScale = base.VisualRoot.localScale;
				packageCollider = GetComponent<BoxCollider>();
				if (packageCollider != null)
				{
					authoredColliderSize = packageCollider.size;
					authoredColliderCenter = packageCollider.center;
				}
			}
			float b = Mathf.Pow(0.72f, Mathf.Clamp(stage, 0, nestedBoxCount - 1));
			b = Mathf.Max(0.22f, b);
			Vector3 vector = Vector3.Scale(authoredVisualScale, Vector3.one * b);
			float num = Time.unscaledTime - localStepAnimationStartedAt;
			if (!GameplayPresentationSettings.ReducedMotion && num >= 0f && num < 0.24f)
			{
				float num2 = num / 0.24f;
				float y = ((num2 < 0.42f) ? Mathf.Lerp(1f, 0.72f, num2 / 0.42f) : Mathf.Lerp(0.72f, 1f, (num2 - 0.42f) / 0.58f));
				float num3 = ((num2 > 0.42f) ? (Mathf.Sin((num2 - 0.42f) / 0.58f * MathF.PI) * 0.09f) : 0f);
				vector = Vector3.Scale(vector, new Vector3(1f + num3, y, 1f + num3));
			}
			base.VisualRoot.localScale = vector;
			if (packageCollider != null)
			{
				packageCollider.size = authoredColliderSize * b;
				packageCollider.center = authoredColliderCenter * b;
			}
		}

		private void ResolveRewardServer()
		{
			if (!base.IsServer || !base.IsSpawned || rewardResolved || !finalRevealPending.Value)
			{
				return;
			}
			finalRevealAt = Time.unscaledTime + 1f;
			if (packageReward == WrappedPackageReward.Snake && NeedleGameMode.IsFreePlayScene(this))
			{
				packageReward = WrappedPackageReward.Plushie;
			}
			Vector3 position = base.transform.position;
			if (packageCollider != null)
			{
				position.y = packageCollider.bounds.min.y;
			}
			position.y += 0.08f;
			Quaternion rotation = Quaternion.Euler(0f, base.transform.eulerAngles.y, 0f);
			BuriedFindItem find = null;
			NetworkObject networkObject;
			if (packageReward == WrappedPackageReward.RareHay)
			{
				networkObject = ((base.SourceDirector != null) ? base.SourceDirector.SpawnPackageRareHayServer(position, rotation) : null);
				if (networkObject == null)
				{
					packageReward = WrappedPackageReward.Plushie;
				}
			}
			else
			{
				networkObject = null;
			}
			BuriedFindType type = ((packageReward == WrappedPackageReward.Plunger) ? BuriedFindType.Plunger : ((packageReward != WrappedPackageReward.BowlingBall) ? BuriedFindType.WrappedPackage : BuriedFindType.BowlingBall));
			int stage = ((packageReward == WrappedPackageReward.Plushie) ? 8 : 0);
			if (networkObject == null)
			{
				GameObject gameObject = global::RecoveryArt.LoadModel(packageReward switch
				{
					WrappedPackageReward.Snake => "Wildlife/Snake", 
					WrappedPackageReward.Plunger => "BuriedFinds/Plunger", 
					WrappedPackageReward.BowlingBall => "BuriedFinds/BowlingBall", 
					_ => pigResourcePath, 
				});
				if (gameObject == null || gameObject.GetComponent<NetworkObject>() == null || ((packageReward == WrappedPackageReward.Snake) ? (gameObject.GetComponent<SnakeAgent>() == null) : (gameObject.GetComponent<BuriedFindItem>() == null)))
				{
					return;
				}
				networkObject = RuntimeNetworkSpawner.SpawnServer(gameObject, position, rotation, (GameObject actor) =>
				{
					if (base.gameObject.scene.IsValid() && base.gameObject.scene.isLoaded && actor.scene != base.gameObject.scene)
					{
						SceneManager.MoveGameObjectToScene(actor, base.gameObject.scene);
					}
					Physics.SyncTransforms();
					float num = float.PositiveInfinity;
					Collider[] componentsInChildren = actor.GetComponentsInChildren<Collider>();
					foreach (Collider collider in componentsInChildren)
					{
						if (collider.enabled && !collider.isTrigger)
						{
							num = Mathf.Min(num, collider.bounds.min.y);
						}
					}
					if (float.IsFinite(num))
					{
						actor.transform.position += Vector3.up * (position.y - num);
					}
					if (actor.TryGetComponent<Rigidbody>(out var component))
					{
						component.position = actor.transform.position;
					}
					find = actor.GetComponent<BuriedFindItem>();
					find?.ConfigureBeforeSpawnServer(base.SourceDirector, base.FindId, type, stage);
					actor.GetComponent<SnakeAgent>()?.ConfigureActiveServer(actor.transform.position, (int)base.FindId);
				});
			}
			if (!(networkObject == null))
			{
				rewardResolved = true;
				base.SourceDirector?.CommitPackageRewardServer(base.FindId, (find != null) ? new BuriedFindType?(type) : ((BuriedFindType?)null), stage, new Pose(networkObject.transform.position, networkObject.transform.rotation));
				if (find != null)
				{
					find.ReportStateServer(BuriedFindLifecycle.World, stage, 0uL);
					find.GetComponent<PigPlushFindItemBase>()?.PlayPunchlineServer();
				}
				else
				{
					ReportStateServer(BuriedFindLifecycle.Consumed, base.VariantStage, 0uL);
				}
				finalRevealAt = float.PositiveInfinity;
				RuntimeNetworkSpawner.DespawnServer(base.NetworkObject);
			}
		}

		protected override void __initializeVariables()
		{
			if (finalRevealPending == null)
			{
				throw new Exception("WrappedPackageFindItemBase.finalRevealPending cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			finalRevealPending.Initialize(this);
			__nameNetworkVariable(finalRevealPending, "finalRevealPending");
			NetworkVariableFields.Add(finalRevealPending);
			if (networkWasCarried == null)
			{
				throw new Exception("WrappedPackageFindItemBase.networkWasCarried cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkWasCarried.Initialize(this);
			__nameNetworkVariable(networkWasCarried, "networkWasCarried");
			NetworkVariableFields.Add(networkWasCarried);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(3241469857u, __rpc_handler_3241469857, "OpenNextServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(2807077444u, __rpc_handler_2807077444, "PackageStepClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_3241469857(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				ServerRpcParams server = rpcParams.Server;
				((WrappedPackageFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((WrappedPackageFindItemBase)target).OpenNextServerRpc(server);
				((WrappedPackageFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2807077444(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				ByteUnpacker.ReadValueBitPacked(reader, out int value2);
				ByteUnpacker.ReadValueBitPacked(reader, out int value3);
				((WrappedPackageFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((WrappedPackageFindItemBase)target).PackageStepClientRpc(value, value2, value3);
				((WrappedPackageFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "WrappedPackageFindItemBase";
		}
	}
}
