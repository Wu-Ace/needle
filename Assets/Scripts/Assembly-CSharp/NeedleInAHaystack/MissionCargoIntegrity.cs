using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(Rigidbody), typeof(GrabbableBody))]
	public sealed class MissionCargoIntegrity : HandheldItem
	{
		public const float ReplacementFuseCarryMass = 5.5f;

		[SerializeField]
		private MissionCargoKind missionKind;

		[SerializeField]
		[Min(1f)]
		private int maximumIntegrity = 100;

		[SerializeField]
		[Min(0f)]
		private float minimumDamageImpactSpeed = 5.8f;

		[SerializeField]
		[Min(0.1f)]
		private float fullDamageImpactSpeed = 13f;

		[SerializeField]
		[Min(1f)]
		private int minimumImpactDamage = 4;

		[SerializeField]
		[Min(1f)]
		private int maximumImpactDamage = 42;

		[SerializeField]
		[Min(0f)]
		private float damageCooldownSeconds = 0.3f;

		[SerializeField]
		[Min(0f)]
		private float damageGraceSeconds = 1.5f;

		private readonly NetworkVariable<MissionCargoKind> networkKind = new NetworkVariable<MissionCargoKind>(MissionCargoKind.TowerModule);

		private readonly NetworkVariable<int> networkIntegrity = new NetworkVariable<int>(100);

		private readonly NetworkVariable<ulong> networkObjectiveOwnerId = new NetworkVariable<ulong>(ulong.MaxValue);

		private ulong preparedObjectiveOwnerId = ulong.MaxValue;

		private GrabbableBody grabbable;

		private Rigidbody cargoBody;

		private BoxCollider rootCollider;

		private Vector3 authoredColliderCenter;

		private Vector3 authoredColliderSize;

		private float authoredMass;

		private Renderer[] authoredRenderers = Array.Empty<Renderer>();

		private GameObject fuseVisualRoot;

		private double damageArmedAt;

		private double nextDamageAt;

		private double nextMissingFailureCoordinatorLogAt;

		private bool serverFailureSignalled;

		public MissionCargoKind AuthoredKind => missionKind;

		public MissionCargoKind Kind
		{
			get
			{
				if (!base.IsSpawned)
				{
					return missionKind;
				}
				return networkKind.Value;
			}
		}

		public ulong ObjectiveOwnerNetworkObjectId => networkObjectiveOwnerId.Value;

		public int MaximumIntegrity => Mathf.Max(1, maximumIntegrity);

		public int CurrentIntegrity => Mathf.Clamp(networkIntegrity.Value, 0, MaximumIntegrity);

		public float Integrity01 => (float)CurrentIntegrity / (float)MaximumIntegrity;

		public bool IsBroken => CurrentIntegrity <= 0;

		public bool UsesHandheldCarry => Kind == MissionCargoKind.ReplacementFuse;

		public override bool IsAvailableAsHandheld
		{
			get
			{
				if (UsesHandheldCarry)
				{
					return !IsBroken;
				}
				return false;
			}
		}

		public override string DisplayName
		{
			get
			{
				if (Kind != MissionCargoKind.ReplacementFuse)
				{
					return "Tower Module";
				}
				return "Replacement Fuse";
			}
		}

		public string ObjectiveInstruction
		{
			get
			{
				if (Kind != MissionCargoKind.ReplacementFuse)
				{
					return "Attach this to the top of the tower.";
				}
				return "Replace the blown fuse halfway up the tower.";
			}
		}

		public event Action<MissionCargoIntegrity> Changed;

		protected override void Awake()
		{
			base.Awake();
			grabbable = GetComponent<GrabbableBody>();
			cargoBody = GetComponent<Rigidbody>();
			rootCollider = GetComponent<BoxCollider>();
			if (rootCollider != null)
			{
				authoredColliderCenter = rootCollider.center;
				authoredColliderSize = rootCollider.size;
			}
			authoredMass = ((cargoBody != null) ? cargoBody.mass : 1f);
			authoredRenderers = GetComponentsInChildren<Renderer>(includeInactive: true);
			damageArmedAt = Time.timeAsDouble + (double)damageGraceSeconds;
			ApplyKindPresentation(missionKind);
		}

		protected override void OnValidate()
		{
			base.OnValidate();
			maximumIntegrity = Mathf.Max(1, maximumIntegrity);
			minimumDamageImpactSpeed = Mathf.Max(0f, minimumDamageImpactSpeed);
			fullDamageImpactSpeed = Mathf.Max(minimumDamageImpactSpeed + 0.1f, fullDamageImpactSpeed);
			minimumImpactDamage = Mathf.Clamp(minimumImpactDamage, 1, maximumIntegrity);
			maximumImpactDamage = Mathf.Clamp(maximumImpactDamage, minimumImpactDamage, maximumIntegrity);
			damageCooldownSeconds = Mathf.Max(0f, damageCooldownSeconds);
			damageGraceSeconds = Mathf.Max(0f, damageGraceSeconds);
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			NetworkVariable<MissionCargoKind> networkVariable = networkKind;
			networkVariable.OnValueChanged = (NetworkVariable<MissionCargoKind>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<MissionCargoKind>.OnValueChangedDelegate(HandleKindChanged));
			NetworkVariable<int> networkVariable2 = networkIntegrity;
			networkVariable2.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Combine(networkVariable2.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandleIntegrityChanged));
			if (base.IsServer)
			{
				serverFailureSignalled = false;
				nextMissingFailureCoordinatorLogAt = 0.0;
				networkKind.Value = missionKind;
				networkIntegrity.Value = MaximumIntegrity;
				networkObjectiveOwnerId.Value = ((missionKind == MissionCargoKind.TowerModule) ? base.NetworkObjectId : preparedObjectiveOwnerId);
			}
			ApplyKindPresentation(networkKind.Value);
			Changed?.Invoke(this);
		}

		public override void OnNetworkDespawn()
		{
			NetworkVariable<MissionCargoKind> networkVariable = networkKind;
			networkVariable.OnValueChanged = (NetworkVariable<MissionCargoKind>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<MissionCargoKind>.OnValueChangedDelegate(HandleKindChanged));
			NetworkVariable<int> networkVariable2 = networkIntegrity;
			networkVariable2.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Remove(networkVariable2.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandleIntegrityChanged));
			base.OnNetworkDespawn();
		}

		public void PrepareRuntimeFuseServer(ulong objectiveOwnerNetworkObjectId)
		{
			missionKind = MissionCargoKind.ReplacementFuse;
			preparedObjectiveOwnerId = objectiveOwnerNetworkObjectId;
			base.gameObject.name = "Replacement Fuse";
			ApplyKindPresentation(MissionCargoKind.ReplacementFuse);
		}

		public override bool TryPrimaryUseOwner(HandheldItemController holder)
		{
			return false;
		}

		public override bool TryInteractOwner(HandheldItemController holder)
		{
			if (holder == null || !holder.IsOwner || !UsesHandheldCarry || !IsHeldBy(holder.OwnerClientId, base.PickupHand))
			{
				return false;
			}
			RequestInstallHeldFuseServerRpc(new NetworkObjectReference(holder.NetworkObject));
			return true;
		}

		public override string GetContextPromptOwner(HandheldItemController holder)
		{
			if (holder != null && UsesHandheldCarry && IsHeldBy(holder.OwnerClientId, base.PickupHand))
			{
				string text = ((base.PickupHand == HandSide.Right) ? "RIGHT CLICK" : "LEFT CLICK");
				return "E  Install in glowing socket    " + text + "  Drop";
			}
			return base.GetContextPromptOwner(holder);
		}

		protected override bool CanPickupServer(HandheldItemController holder, HandSide hand, out string rejection)
		{
			if (!UsesHandheldCarry)
			{
				rejection = "The Tower Module must be carried as an object";
				return false;
			}
			if (IsBroken)
			{
				rejection = "The Replacement Fuse is broken";
				return false;
			}
			rejection = string.Empty;
			return true;
		}

		internal void CompleteHandheldInstallationServer(Pose installedPose)
		{
			if (base.IsServer && UsesHandheldCarry && base.IsHeld)
			{
				CompleteDeploymentServer(installedPose);
			}
		}

		[ServerRpc(RequireOwnership = false)]
		private void RequestInstallHeldFuseServerRpc(NetworkObjectReference holderReference, ServerRpcParams rpcParams = default(ServerRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendServerRpc(880043002u, rpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in holderReference, default(FastBufferWriter.ForNetworkSerializable));
				__endSendServerRpc(ref bufferWriter, 880043002u, rpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute || (!networkManager.IsServer && !networkManager.IsHost))
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			ulong senderClientId = rpcParams.Receive.SenderClientId;
			if (!holderReference.TryGet(out var networkObject) || networkObject == null || networkObject.OwnerClientId != senderClientId || !UsesHandheldCarry || !IsHeldBy(senderClientId, base.PickupHand))
			{
				SendFuseInstallResult(senderClientId, success: false, "Replacement Fuse is not held");
				return;
			}
			RepairSocket[] array = UnityEngine.Object.FindObjectsByType<RepairSocket>(FindObjectsSortMode.None);
			foreach (RepairSocket repairSocket in array)
			{
				if (!(repairSocket == null) && repairSocket.TryAcceptHeldFuse(this))
				{
					NetworkPoseSnap.SnapIfPresent(base.gameObject);
					SendFuseInstallResult(senderClientId, success: true, "Fuse replaced - install the Tower Module at the top.");
					return;
				}
			}
			string message = (IsBroken ? "The Replacement Fuse is broken; the run has failed." : "Move the held Replacement Fuse fully into its glowing socket first");
			SendFuseInstallResult(senderClientId, success: false, message);
		}

		private void SendFuseInstallResult(ulong clientId, bool success, string message)
		{
			if (!(base.NetworkManager == null) && base.NetworkManager.IsListening)
			{
				FuseInstallResultClientRpc(success, message, new ClientRpcParams
				{
					Send = new ClientRpcSendParams
					{
						TargetClientIds = new ulong[1] { clientId }
					}
				});
			}
		}

		[ClientRpc]
		private void FuseInstallResultClientRpc(bool success, string message, ClientRpcParams rpcParams = default(ClientRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendClientRpc(539474769u, rpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in success, default(FastBufferWriter.ForPrimitives));
				bool value = message != null;
				bufferWriter.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
				if (value)
				{
					bufferWriter.WriteValueSafe(message);
				}
				__endSendClientRpc(ref bufferWriter, 539474769u, rpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute || (!networkManager.IsClient && !networkManager.IsHost))
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			if (!string.IsNullOrWhiteSpace(message))
			{
				NetworkManager singleton = NetworkManager.Singleton;
				if (!(singleton == null) && singleton.LocalClient != null)
				{
					NetworkObject playerObject = singleton.LocalClient.PlayerObject;
					((playerObject != null) ? playerObject.GetComponent<TwoHandGrabController>() : null)?.ShowInteractionFeedback(message, success ? 4f : 2.4f);
				}
			}
		}

		public void ApplyPartyCarryTuning(int partySize)
		{
			if (grabbable == null)
			{
				grabbable = GetComponent<GrabbableBody>();
			}
			grabbable?.ApplyPartySize(partySize);
			if (Kind == MissionCargoKind.ReplacementFuse)
			{
				grabbable?.OverrideRuntimeBaseMass(5.5f);
			}
		}

		public bool ApplyDamageServer(int damage)
		{
			if (!base.IsSpawned || !base.IsServer || damage <= 0 || IsBroken)
			{
				return false;
			}
			networkIntegrity.Value = Mathf.Max(0, CurrentIntegrity - damage);
			if (networkIntegrity.Value == 0)
			{
				FailRunForBrokenCargoServer();
			}
			return true;
		}

		public void ResetIntegrityServer()
		{
			serverFailureSignalled = false;
			damageArmedAt = Time.timeAsDouble + (double)damageGraceSeconds;
			nextDamageAt = damageArmedAt;
			if (base.IsSpawned && base.IsServer)
			{
				networkIntegrity.Value = MaximumIntegrity;
			}
		}

		private void OnCollisionEnter(Collision collision)
		{
			if (!base.IsSpawned || !base.IsServer || IsBroken || collision == null || Time.timeAsDouble < damageArmedAt || Time.timeAsDouble < nextDamageAt || grabbable == null || grabbable.HasAnyReservation)
			{
				return;
			}
			NetworkLevelTimer networkLevelTimer = UnityEngine.Object.FindFirstObjectByType<NetworkLevelTimer>();
			if ((!(networkLevelTimer != null) || networkLevelTimer.Phase == LevelTimerPhase.Running) && (!(collision.collider != null) || !(collision.collider.GetComponentInParent<PhysicsPlayerController>() != null)))
			{
				float impactSpeed = CalculateNormalImpactSpeed(collision);
				int num = CalculateImpactDamage(MaximumIntegrity, impactSpeed, minimumDamageImpactSpeed, fullDamageImpactSpeed, minimumImpactDamage, maximumImpactDamage);
				if (num > 0)
				{
					nextDamageAt = Time.timeAsDouble + (double)damageCooldownSeconds;
					ApplyDamageServer(num);
				}
			}
		}

		private void Update()
		{
			if (base.IsSpawned && base.IsServer && IsBroken && !serverFailureSignalled)
			{
				FailRunForBrokenCargoServer();
			}
		}

		public static int CalculateImpactDamage(int maximumIntegrity, float impactSpeed, float minimumImpactSpeed = 5.8f, float fullImpactSpeed = 13f, int minimumDamage = 4, int maximumDamage = 42)
		{
			maximumIntegrity = Mathf.Max(1, maximumIntegrity);
			minimumImpactSpeed = Mathf.Max(0f, minimumImpactSpeed);
			fullImpactSpeed = Mathf.Max(minimumImpactSpeed + 0.1f, fullImpactSpeed);
			minimumDamage = Mathf.Clamp(minimumDamage, 1, maximumIntegrity);
			maximumDamage = Mathf.Clamp(maximumDamage, minimumDamage, maximumIntegrity);
			if (!float.IsFinite(impactSpeed) || impactSpeed < minimumImpactSpeed)
			{
				return 0;
			}
			float num = Mathf.InverseLerp(minimumImpactSpeed, fullImpactSpeed, impactSpeed);
			return Mathf.Clamp(Mathf.CeilToInt(Mathf.Lerp(minimumDamage, maximumDamage, num * num)), 1, maximumIntegrity);
		}

		private static float CalculateNormalImpactSpeed(Collision collision)
		{
			float num = 0f;
			for (int i = 0; i < collision.contactCount; i++)
			{
				Vector3 normal = collision.GetContact(i).normal;
				num = Mathf.Max(num, Mathf.Abs(Vector3.Dot(collision.relativeVelocity, normal)));
			}
			return num;
		}

		private void FailRunForBrokenCargoServer()
		{
			if (!base.IsServer || serverFailureSignalled)
			{
				return;
			}
			CampaignVanHub active = CampaignVanHub.Active;
			if (active != null)
			{
				if (active.FailRunFromMissionCargoServer())
				{
					serverFailureSignalled = true;
				}
				return;
			}
			NetworkLevelCoordinator networkLevelCoordinator = ((NetworkLevelCoordinator.Instance != null) ? NetworkLevelCoordinator.Instance : UnityEngine.Object.FindFirstObjectByType<NetworkLevelCoordinator>());
			if (networkLevelCoordinator != null)
			{
				serverFailureSignalled = true;
				networkLevelCoordinator.FailRunServer();
			}
			else if (Time.unscaledTimeAsDouble >= nextMissingFailureCoordinatorLogAt)
			{
				nextMissingFailureCoordinatorLogAt = Time.unscaledTimeAsDouble + 2.0;
				Debug.LogError("[MissionCargo] " + DisplayName + " broke, but no run coordinator is available yet; retrying.", this);
			}
		}

		private void HandleKindChanged(MissionCargoKind _, MissionCargoKind current)
		{
			missionKind = current;
			base.gameObject.name = DisplayName;
			ApplyKindPresentation(current);
			Changed?.Invoke(this);
		}

		private void HandleIntegrityChanged(int previous, int current)
		{
			if (current < previous)
			{
				Vector3 position = ResolvePopupPosition();
				if (current <= 0)
				{
					MissionCargoPopup.Show(position, DisplayName.ToUpperInvariant() + " BROKEN\nRUN FAILED", new Color(1f, 0.1f, 0.06f));
				}
				else
				{
					MissionCargoPopup.Show(position, $"-{previous - current} INTEGRITY", new Color(1f, 0.4f, 0.08f));
				}
			}
			Changed?.Invoke(this);
		}

		private Vector3 ResolvePopupPosition()
		{
			Bounds bounds = new Bounds(base.transform.position, Vector3.zero);
			bool flag = false;
			Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				if (!(renderer == null) && renderer.enabled)
				{
					if (!flag)
					{
						bounds = renderer.bounds;
						flag = true;
					}
					else
					{
						bounds.Encapsulate(renderer.bounds);
					}
				}
			}
			if (!flag)
			{
				return base.transform.position + Vector3.up * 0.7f;
			}
			return bounds.center + Vector3.up * (bounds.extents.y + 0.25f);
		}

		private void ApplyKindPresentation(MissionCargoKind kind)
		{
			if (kind == MissionCargoKind.TowerModule)
			{
				if (cargoBody != null)
				{
					cargoBody.mass = authoredMass;
				}
				if (rootCollider != null)
				{
					rootCollider.center = authoredColliderCenter;
					rootCollider.size = authoredColliderSize;
				}
				for (int i = 0; i < authoredRenderers.Length; i++)
				{
					if (authoredRenderers[i] != null)
					{
						authoredRenderers[i].enabled = true;
					}
				}
				if (fuseVisualRoot != null)
				{
					fuseVisualRoot.SetActive(value: false);
				}
				grabbable?.GrabPoints?.Regenerate();
				return;
			}
			for (int j = 0; j < authoredRenderers.Length; j++)
			{
				if (authoredRenderers[j] != null)
				{
					authoredRenderers[j].enabled = false;
				}
			}
			if (cargoBody != null)
			{
				cargoBody.mass = 5.5f;
			}
			if (rootCollider != null)
			{
				rootCollider.center = new Vector3(0f, 0.08f, 0f);
				rootCollider.size = new Vector3(0.9f, 0.85f, 0.8f);
			}
			EnsureFuseVisual();
			fuseVisualRoot.SetActive(value: true);
			ConfigureHeldPresentationRuntime(fuseVisualRoot.transform, HandSide.Right, configuredOccupiesBothHands: true, new Vector3(0f, -0.44f, 0.74f), Vector3.zero, new Vector3(0.29f, 0.03f, 0f), new Vector3(-0.29f, 0.03f, 0f), new Vector3(0f, 0.08f, 0f));
			grabbable?.GrabPoints?.Regenerate();
			WeatherElectricalHazard.EnsureOn(base.gameObject, WeatherElectricalElementKind.ReplacementFuse);
		}

		private void EnsureFuseVisual()
		{
			if (!(fuseVisualRoot != null))
			{
				fuseVisualRoot = new GameObject("Replacement Fuse Visual");
				fuseVisualRoot.transform.SetParent(base.transform, worldPositionStays: false);
				CreateFusePiece("Fuse Body", new Vector3(0f, 0.08f, 0f), new Vector3(0.82f, 0.58f, 0.72f), new Color(0.95f, 0.22f, 0.08f));
				CreateFusePiece("Fuse Top", new Vector3(0f, 0.43f, 0f), new Vector3(0.9f, 0.13f, 0.8f), new Color(0.12f, 0.14f, 0.16f));
				CreateFusePiece("Fuse Bottom", new Vector3(0f, -0.27f, 0f), new Vector3(0.9f, 0.13f, 0.8f), new Color(0.12f, 0.14f, 0.16f));
				CreateFusePiece("Fuse Label", new Vector3(0f, 0.09f, -0.37f), new Vector3(0.48f, 0.18f, 0.025f), new Color(1f, 0.82f, 0.16f));
			}
		}

		private void CreateFusePiece(string pieceName, Vector3 localPosition, Vector3 localScale, Color color)
		{
			GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
			obj.name = pieceName;
			obj.transform.SetParent(fuseVisualRoot.transform, worldPositionStays: false);
			obj.transform.localPosition = localPosition;
			obj.transform.localScale = localScale;
			Collider component = obj.GetComponent<Collider>();
			if (component != null)
			{
				component.enabled = false;
				UnityEngine.Object.Destroy(component);
			}
			Renderer component2 = obj.GetComponent<Renderer>();
			Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
			if (component2 != null && shader != null)
			{
				Material material = new Material(shader)
				{
					color = color
				};
				if (material.HasProperty("_BaseColor"))
				{
					material.SetColor("_BaseColor", color);
				}
				material.SetFloat("_Smoothness", 0.08f);
				component2.material = material;
			}
		}

		protected override void __initializeVariables()
		{
			if (networkKind == null)
			{
				throw new Exception("MissionCargoIntegrity.networkKind cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkKind.Initialize(this);
			__nameNetworkVariable(networkKind, "networkKind");
			NetworkVariableFields.Add(networkKind);
			if (networkIntegrity == null)
			{
				throw new Exception("MissionCargoIntegrity.networkIntegrity cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkIntegrity.Initialize(this);
			__nameNetworkVariable(networkIntegrity, "networkIntegrity");
			NetworkVariableFields.Add(networkIntegrity);
			if (networkObjectiveOwnerId == null)
			{
				throw new Exception("MissionCargoIntegrity.networkObjectiveOwnerId cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkObjectiveOwnerId.Initialize(this);
			__nameNetworkVariable(networkObjectiveOwnerId, "networkObjectiveOwnerId");
			NetworkVariableFields.Add(networkObjectiveOwnerId);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(880043002u, __rpc_handler_880043002, "RequestInstallHeldFuseServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(539474769u, __rpc_handler_539474769, "FuseInstallResultClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_880043002(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				ServerRpcParams server = rpcParams.Server;
				((MissionCargoIntegrity)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((MissionCargoIntegrity)target).RequestInstallHeldFuseServerRpc(value, server);
				((MissionCargoIntegrity)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_539474769(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out bool value, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out bool value2, default(FastBufferWriter.ForPrimitives));
				string s = null;
				if (value2)
				{
					reader.ReadValueSafe(out s, false);
				}
				ClientRpcParams client = rpcParams.Client;
				((MissionCargoIntegrity)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((MissionCargoIntegrity)target).FuseInstallResultClientRpc(value, s, client);
				((MissionCargoIntegrity)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "MissionCargoIntegrity";
		}
	}
}
