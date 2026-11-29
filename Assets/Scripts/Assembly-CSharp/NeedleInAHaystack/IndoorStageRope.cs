using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject))]
	public sealed class IndoorStageRope : NetworkBehaviour
	{
		private sealed class ClimbCommand
		{
			public PhysicsPlayerController Player;

			public float Input;

			public double UpdatedAt;
		}

		private static readonly Dictionary<ulong, IndoorStageRope> ActiveServerRopes = new Dictionary<ulong, IndoorStageRope>();

		private static readonly Dictionary<ulong, double> ReclaimAllowedAt = new Dictionary<ulong, double>();

		[Header("Stage rope")]
		[SerializeField]
		[Min(0f)]
		private int stageIndex;

		[SerializeField]
		private Transform topAnchor;

		[SerializeField]
		private Transform bottomAnchor;

		[SerializeField]
		private Transform topDismountAnchor;

		[SerializeField]
		private LineRenderer ropeLine;

		[SerializeField]
		private BoxCollider climbVolume;

		[SerializeField]
		[Min(0.05f)]
		private float deployDuration = 0.8f;

		[Header("Climbing")]
		[SerializeField]
		[Min(0.1f)]
		private float climbSpeed = 3.5f;

		[SerializeField]
		[Min(0.1f)]
		private float climbAcceleration = 34f;

		[SerializeField]
		[Min(0f)]
		private float ropeStandOff = 0.54f;

		[SerializeField]
		[Min(0f)]
		private float stickSpring = 38f;

		[SerializeField]
		[Min(0f)]
		private float stickDamping = 9f;

		[SerializeField]
		[Min(0f)]
		private float maximumStickAcceleration = 30f;

		[SerializeField]
		[Range(10f, 60f)]
		private float inputSendRate = 30f;

		[SerializeField]
		[Range(0.1f, 1f)]
		private float commandTimeout = 0.35f;

		[SerializeField]
		[Min(0f)]
		private float regionTolerance = 0.18f;

		[SerializeField]
		[Min(0f)]
		private float jumpOffPush = 1.6f;

		[SerializeField]
		[Min(0f)]
		private float jumpRegrabDelay = 0.3f;

		private readonly Dictionary<ulong, ClimbCommand> serverCommands = new Dictionary<ulong, ClimbCommand>();

		private readonly Dictionary<ulong, uint> serverSequences = new Dictionary<ulong, uint>();

		private readonly List<ulong> cleanupIds = new List<ulong>(4);

		private bool deployed;

		private float visualDeployFraction;

		private double serverClimbReadyAt;

		private float nextLocalSendTime;

		private float lastLocalInput;

		private uint localSequence;

		private bool localEngaged;

		public int StageIndex => stageIndex;

		public bool IsDeployed => deployed;

		public float VisualDeployFraction => visualDeployFraction;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			ActiveServerRopes.Clear();
			ReclaimAllowedAt.Clear();
		}

		private void Awake()
		{
			ApplyPresentation(immediate: true);
		}

		private void OnValidate()
		{
			stageIndex = Mathf.Max(0, stageIndex);
			deployDuration = Mathf.Max(0.05f, deployDuration);
			climbSpeed = Mathf.Max(0.1f, climbSpeed);
			climbAcceleration = Mathf.Max(0.1f, climbAcceleration);
			ropeStandOff = Mathf.Max(0f, ropeStandOff);
			stickSpring = Mathf.Max(0f, stickSpring);
			stickDamping = Mathf.Max(0f, stickDamping);
			maximumStickAcceleration = Mathf.Max(0f, maximumStickAcceleration);
			inputSendRate = Mathf.Clamp(inputSendRate, 10f, 60f);
			commandTimeout = Mathf.Clamp(commandTimeout, 0.1f, 1f);
			regionTolerance = Mathf.Max(0f, regionTolerance);
			jumpOffPush = Mathf.Max(0f, jumpOffPush);
			jumpRegrabDelay = Mathf.Max(0f, jumpRegrabDelay);
		}

		public void Configure(int configuredStageIndex, Transform configuredTopAnchor, Transform configuredBottomAnchor, Transform configuredTopDismountAnchor, LineRenderer configuredLine, BoxCollider configuredClimbVolume)
		{
			stageIndex = Mathf.Max(0, configuredStageIndex);
			topAnchor = configuredTopAnchor;
			bottomAnchor = configuredBottomAnchor;
			topDismountAnchor = configuredTopDismountAnchor;
			ropeLine = configuredLine;
			climbVolume = configuredClimbVolume;
			visualDeployFraction = 0f;
			deployed = false;
			ApplyPresentation(immediate: true);
		}

		public void SetDeployed(bool shouldDeploy)
		{
			if (deployed == shouldDeploy)
			{
				ApplyPresentation(immediate: false);
				return;
			}
			deployed = shouldDeploy;
			if (!deployed)
			{
				visualDeployFraction = 0f;
				ClearLocalInput();
				if (base.IsServer)
				{
					ReleaseAllServerClimbers();
				}
			}
			else if (base.IsServer)
			{
				double num = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
				serverClimbReadyAt = num + (double)deployDuration;
			}
			ApplyPresentation(immediate: true);
		}

		private void Update()
		{
			float target = (deployed ? 1f : 0f);
			visualDeployFraction = Mathf.MoveTowards(visualDeployFraction, target, Time.unscaledDeltaTime / Mathf.Max(0.05f, deployDuration));
			ApplyPresentation(immediate: false);
			UpdateLocalClimbInput();
		}

		private void FixedUpdate()
		{
			if (base.IsSpawned && base.IsServer)
			{
				TickServerClimbers();
			}
		}

		public override void OnNetworkDespawn()
		{
			ClearLocalInput();
			if (base.IsServer)
			{
				ReleaseAllServerClimbers();
			}
			base.OnNetworkDespawn();
		}

		private void OnDisable()
		{
			ClearLocalInput();
			if (base.IsServer)
			{
				ReleaseAllServerClimbers();
			}
		}

		public static bool IsPlayerClimbingServer(PhysicsPlayerController player)
		{
			IndoorStageRope rope;
			return TryGetActiveServerRope(player, out rope);
		}

		public static bool TryJumpOffServer(PhysicsPlayerController player, float jumpVelocity)
		{
			if (!TryGetActiveServerRope(player, out var rope))
			{
				return false;
			}
			rope.JumpOffServer(player, jumpVelocity);
			return true;
		}

		private static bool TryGetActiveServerRope(PhysicsPlayerController player, out IndoorStageRope rope)
		{
			rope = null;
			if (player == null || !player.IsSpawned || !player.IsServer)
			{
				return false;
			}
			ulong ownerClientId = player.OwnerClientId;
			if (!ActiveServerRopes.TryGetValue(ownerClientId, out rope) || rope == null || !rope.serverCommands.TryGetValue(ownerClientId, out var value) || value == null)
			{
				ActiveServerRopes.Remove(ownerClientId);
				rope = null;
				return false;
			}
			if (((rope.NetworkManager != null) ? rope.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble) - value.UpdatedAt > (double)rope.commandTimeout || !rope.CanPlayerClimbServer(player, rope.regionTolerance))
			{
				rope.ReleaseServerClimber(ownerClientId);
				rope = null;
				return false;
			}
			return true;
		}

		private void UpdateLocalClimbInput()
		{
			if (!base.IsSpawned || !base.IsClient || base.NetworkManager == null || base.NetworkManager.LocalClient == null || base.NetworkManager.LocalClient.PlayerObject == null)
			{
				ClearLocalInput();
				return;
			}
			PhysicsPlayerController component = base.NetworkManager.LocalClient.PlayerObject.GetComponent<PhysicsPlayerController>();
			bool flag = deployed && visualDeployFraction >= 0.98f && component != null && component.IsOwner && component.AcceptGameplayInput && IsInsideClimbVolume(component, 0.08f) && !IsPastTopDismount(component);
			float num = 0f;
			if (flag)
			{
				LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
				Keyboard current = Keyboard.current;
				bool flag2 = ((instance != null) ? instance.IsBindingPressed(GameBindingAction.MoveForward) : (current?.wKey.isPressed ?? false));
				bool num2 = ((instance != null) ? instance.IsBindingPressed(GameBindingAction.MoveBackward) : (current?.sKey.isPressed ?? false));
				if (flag2)
				{
					num++;
				}
				if (num2)
				{
					num--;
				}
			}
			bool flag3 = false;
			if (flag && Mathf.Abs(num) >= 0.05f && !localEngaged)
			{
				localEngaged = true;
				flag3 = true;
			}
			else if (!flag && localEngaged)
			{
				localEngaged = false;
				flag3 = true;
			}
			if (!localEngaged)
			{
				num = 0f;
			}
			float unscaledTime = Time.unscaledTime;
			bool flag4 = !Mathf.Approximately(num, lastLocalInput);
			bool flag5 = localEngaged && unscaledTime >= nextLocalSendTime;
			if (flag3 || flag4 || flag5)
			{
				lastLocalInput = num;
				nextLocalSendTime = unscaledTime + 1f / Mathf.Max(10f, inputSendRate);
				SubmitClimbInputServerRpc(num, ++localSequence);
			}
		}

		private void ClearLocalInput()
		{
			lastLocalInput = 0f;
			nextLocalSendTime = 0f;
			localEngaged = false;
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
		private void SubmitClimbInputServerRpc(float input, uint sequence, RpcParams rpcParams = default(RpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcParams rpcParams2 = rpcParams;
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Everyone,
					Delivery = RpcDelivery.Unreliable
				};
				FastBufferWriter bufferWriter = __beginSendRpc(4239686904u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in input, default(FastBufferWriter.ForPrimitives));
				BytePacker.WriteValueBitPacked(bufferWriter, sequence);
				__endSendRpc(ref bufferWriter, 4239686904u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			ulong senderClientId = rpcParams.Receive.SenderClientId;
			if (!float.IsFinite(input) || !IsNewerSequence(sequence, serverSequences.TryGetValue(senderClientId, out var value) ? value : 0u))
			{
				return;
			}
			serverSequences[senderClientId] = sequence;
			PhysicsPlayerController player = ResolveServerPlayer(senderClientId);
			IndoorStageRope value2;
			if (!CanPlayerClimbServer(player, regionTolerance))
			{
				ReleaseServerClimber(senderClientId);
			}
			else if ((!(Mathf.Abs(input) < 0.05f) || (serverCommands.ContainsKey(senderClientId) && ActiveServerRopes.TryGetValue(senderClientId, out value2) && !(value2 != this))) && TryClaimServerClimber(player))
			{
				if (!serverCommands.TryGetValue(senderClientId, out var value3))
				{
					value3 = new ClimbCommand
					{
						Player = player
					};
					serverCommands.Add(senderClientId, value3);
				}
				value3.Player = player;
				value3.Input = Mathf.Clamp(input, -1f, 1f);
				value3.UpdatedAt = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
			}
		}

		private PhysicsPlayerController ResolveServerPlayer(ulong clientId)
		{
			if (base.NetworkManager == null || !base.NetworkManager.ConnectedClients.TryGetValue(clientId, out var value) || value.PlayerObject == null)
			{
				return null;
			}
			return value.PlayerObject.GetComponent<PhysicsPlayerController>();
		}

		private bool TryClaimServerClimber(PhysicsPlayerController player)
		{
			if (player == null)
			{
				return false;
			}
			double num = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
			if (ReclaimAllowedAt.TryGetValue(player.OwnerClientId, out var value))
			{
				if (num < value)
				{
					return false;
				}
				ReclaimAllowedAt.Remove(player.OwnerClientId);
			}
			if (LadderItem.IsPlayerClimbingServer(player))
			{
				return false;
			}
			if (ActiveServerRopes.TryGetValue(player.OwnerClientId, out var value2))
			{
				return value2 == this;
			}
			ActiveServerRopes[player.OwnerClientId] = this;
			player.ServerSetExternallyDriven(driven: true);
			return true;
		}

		private void TickServerClimbers()
		{
			if (serverCommands.Count == 0)
			{
				return;
			}
			double num = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
			cleanupIds.Clear();
			foreach (KeyValuePair<ulong, ClimbCommand> serverCommand in serverCommands)
			{
				ClimbCommand value = serverCommand.Value;
				if (value == null || value.Player == null || !value.Player.IsSpawned || !ActiveServerRopes.TryGetValue(serverCommand.Key, out var value2) || value2 != this || num - value.UpdatedAt > (double)commandTimeout || !CanPlayerClimbServer(value.Player, regionTolerance))
				{
					cleanupIds.Add(serverCommand.Key);
				}
				else
				{
					ApplyClimbForceServer(value.Player, value.Input);
				}
			}
			for (int i = 0; i < cleanupIds.Count; i++)
			{
				ReleaseServerClimber(cleanupIds[i]);
			}
		}

		private bool CanPlayerClimbServer(PhysicsPlayerController player, float tolerance)
		{
			double num = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
			if (!base.IsServer || !deployed || num < serverClimbReadyAt || player == null || player.Body == null || player.IsBodyHeldKinematic || !IsInsideClimbVolume(player, tolerance) || IsPastTopDismount(player))
			{
				return false;
			}
			TwoHandGrabController component = player.GetComponent<TwoHandGrabController>();
			if (component != null && (component.IsBeingCarriedServer || component.IsCarryingPlayerServer))
			{
				return false;
			}
			HumanCraneController component2 = player.GetComponent<HumanCraneController>();
			if (!(component2 == null))
			{
				if (!component2.IsMountedServer)
				{
					return !component2.HasMountedRider;
				}
				return false;
			}
			return true;
		}

		private bool IsInsideClimbVolume(PhysicsPlayerController player, float tolerance)
		{
			if (player == null || player.Body == null || climbVolume == null)
			{
				return false;
			}
			Vector3 vector = climbVolume.transform.InverseTransformPoint(player.Body.worldCenterOfMass) - climbVolume.center;
			Vector3 vector2 = climbVolume.size * 0.5f;
			Vector3 lossyScale = climbVolume.transform.lossyScale;
			Vector3 vector3 = new Vector3(tolerance / Mathf.Max(0.001f, Mathf.Abs(lossyScale.x)), tolerance / Mathf.Max(0.001f, Mathf.Abs(lossyScale.y)), tolerance / Mathf.Max(0.001f, Mathf.Abs(lossyScale.z)));
			if (Mathf.Abs(vector.x) <= vector2.x + vector3.x && Mathf.Abs(vector.y) <= vector2.y + vector3.y)
			{
				return Mathf.Abs(vector.z) <= vector2.z + vector3.z;
			}
			return false;
		}

		private void ApplyClimbForceServer(PhysicsPlayerController player, float input)
		{
			Rigidbody body = player.Body;
			if (!(body == null) && !(topAnchor == null) && !(bottomAnchor == null))
			{
				Vector3 position = topAnchor.position;
				Vector3 position2 = bottomAnchor.position;
				Vector3 vector = (position - position2).normalized;
				if (vector.sqrMagnitude < 0.9f)
				{
					vector = Vector3.up;
				}
				Vector3 worldCenterOfMass = body.worldCenterOfMass;
				float num = Mathf.Clamp(Vector3.Dot(worldCenterOfMass - position2, vector), 0f, Vector3.Distance(position, position2));
				Vector3 vector2 = position2 + vector * num;
				Vector3 vector3 = Vector3.ProjectOnPlane(worldCenterOfMass - vector2, vector);
				Vector3 vector4 = ((vector3.sqrMagnitude > 0.0001f) ? vector3.normalized : Vector3.forward);
				Vector3 vector5 = vector2 + vector4 * ropeStandOff;
				float num2 = Vector3.Distance(position, position2);
				float num3 = Mathf.Max(0f, num2 - num);
				if (input > 0.05f && topDismountAnchor != null && num3 < 1.25f)
				{
					ApplyTopTransferServer(body, worldCenterOfMass, vector5, num3);
					return;
				}
				float num4 = Vector3.Dot(body.linearVelocity, vector);
				float num5 = Mathf.Clamp((Mathf.Clamp(input, -1f, 1f) * climbSpeed - num4) / Mathf.Max(0.001f, Time.fixedDeltaTime), 0f - climbAcceleration, climbAcceleration);
				Vector3 vector6 = Vector3.ProjectOnPlane(body.linearVelocity, vector);
				Vector3 vector7 = Vector3.ProjectOnPlane(vector5 - worldCenterOfMass, vector) * stickSpring - vector6 * stickDamping;
				vector7 = Vector3.ClampMagnitude(vector7, maximumStickAcceleration);
				player.ServerCommandForce((vector * num5 + vector7) * body.mass);
			}
		}

		private void ApplyTopTransferServer(Rigidbody body, Vector3 center, Vector3 ropeTarget, float distanceToTop)
		{
			Vector3 position = topDismountAnchor.position;
			float num = 1f - Mathf.Clamp01(distanceToTop / 1.25f);
			num = num * num * (3f - 2f * num);
			Vector3 vector = Vector3.Lerp(ropeTarget, position, num) - center;
			Vector3 vector2 = (((vector.sqrMagnitude > 0.0001f) ? (vector.normalized * climbSpeed) : Vector3.zero) - body.linearVelocity) / Mathf.Max(0.001f, Time.fixedDeltaTime) + vector * (stickSpring * 0.45f);
			PhysicsPlayerController component = body.GetComponent<PhysicsPlayerController>();
			component?.ServerCommandForce(Vector3.ClampMagnitude(vector2, climbAcceleration) * body.mass);
			PhysicsPlayerController physicsPlayerController = component;
			if (physicsPlayerController != null && IsPastTopDismount(physicsPlayerController))
			{
				double num2 = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
				ReclaimAllowedAt[physicsPlayerController.OwnerClientId] = num2 + (double)Mathf.Max(0.55f, jumpRegrabDelay);
				ReleaseServerClimber(physicsPlayerController.OwnerClientId);
			}
		}

		private bool IsPastTopDismount(PhysicsPlayerController player)
		{
			if (player == null || player.Body == null || topDismountAnchor == null)
			{
				return false;
			}
			Vector3 worldCenterOfMass = player.Body.worldCenterOfMass;
			Vector3 rhs = Vector3.ProjectOnPlane(topDismountAnchor.position - topAnchor.position, Vector3.up);
			float magnitude = rhs.magnitude;
			if (magnitude < 0.001f)
			{
				return false;
			}
			rhs /= magnitude;
			float num = Vector3.Dot(worldCenterOfMass - topAnchor.position, rhs);
			float num2 = Mathf.Min(0.55f, magnitude * 0.3f);
			if (worldCenterOfMass.y >= topAnchor.position.y + 0.2f)
			{
				return num >= num2;
			}
			return false;
		}

		private void JumpOffServer(PhysicsPlayerController player, float jumpVelocity)
		{
			if (!(player == null) && !(player.Body == null))
			{
				Rigidbody body = player.Body;
				Vector3 vector = ClosestRopePoint(body.worldCenterOfMass);
				Vector3 vector2 = Vector3.ProjectOnPlane(body.worldCenterOfMass - vector, Vector3.up).normalized;
				if (vector2.sqrMagnitude < 0.0001f)
				{
					vector2 = Vector3.back;
				}
				ReleaseServerClimber(player.OwnerClientId);
				double num = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
				ReclaimAllowedAt[player.OwnerClientId] = num + (double)jumpRegrabDelay;
				player.ServerCommandVelocity(Vector3.up * Mathf.Max(0f, jumpVelocity) + vector2 * jumpOffPush);
			}
		}

		private Vector3 ClosestRopePoint(Vector3 worldPoint)
		{
			if (topAnchor == null || bottomAnchor == null)
			{
				return base.transform.position;
			}
			Vector3 position = bottomAnchor.position;
			Vector3 vector = topAnchor.position - position;
			float sqrMagnitude = vector.sqrMagnitude;
			float num = ((sqrMagnitude > 0.0001f) ? Mathf.Clamp01(Vector3.Dot(worldPoint - position, vector) / sqrMagnitude) : 0f);
			return position + vector * num;
		}

		private void ReleaseServerClimber(ulong clientId)
		{
			serverCommands.Remove(clientId);
			if (ActiveServerRopes.TryGetValue(clientId, out var value) && value == this)
			{
				ActiveServerRopes.Remove(clientId);
				if (base.NetworkManager != null && base.NetworkManager.ConnectedClients.TryGetValue(clientId, out var value2) && value2.PlayerObject != null)
				{
					value2.PlayerObject.GetComponent<PhysicsPlayerController>()?.ServerSetExternallyDriven(driven: false);
				}
			}
		}

		private void ReleaseAllServerClimbers()
		{
			cleanupIds.Clear();
			foreach (KeyValuePair<ulong, IndoorStageRope> activeServerRope in ActiveServerRopes)
			{
				if (activeServerRope.Value == this)
				{
					cleanupIds.Add(activeServerRope.Key);
				}
			}
			for (int i = 0; i < cleanupIds.Count; i++)
			{
				ActiveServerRopes.Remove(cleanupIds[i]);
			}
			serverCommands.Clear();
			cleanupIds.Clear();
		}

		private void ApplyPresentation(bool immediate)
		{
			if (immediate && !deployed)
			{
				visualDeployFraction = 0f;
			}
			bool flag = deployed || visualDeployFraction > 0.001f;
			if (ropeLine != null)
			{
				ropeLine.enabled = flag;
				if (topAnchor != null && bottomAnchor != null)
				{
					ropeLine.positionCount = 2;
					ropeLine.SetPosition(0, topAnchor.position);
					ropeLine.SetPosition(1, Vector3.Lerp(topAnchor.position, bottomAnchor.position, visualDeployFraction));
				}
			}
			if (climbVolume != null)
			{
				climbVolume.enabled = deployed && visualDeployFraction >= 0.98f;
			}
		}

		private static bool IsNewerSequence(uint current, uint previous)
		{
			if (current != previous)
			{
				return current - previous < 2147483648u;
			}
			return false;
		}

		protected override void __initializeVariables()
		{
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(4239686904u, __rpc_handler_4239686904, "SubmitClimbInputServerRpc", RpcInvokePermission.Everyone);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_4239686904(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out float value, default(FastBufferWriter.ForPrimitives));
				ByteUnpacker.ReadValueBitPacked(reader, out uint value2);
				RpcParams ext = rpcParams.Ext;
				((IndoorStageRope)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((IndoorStageRope)target).SubmitClimbInputServerRpc(value, value2, ext);
				((IndoorStageRope)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "IndoorStageRope";
		}
	}
}
