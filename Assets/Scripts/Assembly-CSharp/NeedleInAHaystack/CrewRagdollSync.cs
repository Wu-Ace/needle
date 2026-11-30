using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(CrewRagdoll))]
	[DefaultExecutionOrder(135)]
	public sealed class CrewRagdollSync : NetworkBehaviour
	{
		private const float SendIntervalSeconds = 0.05f;

		private const float RoyaleSendIntervalSeconds = 0.1f;

		private const float SnapDistance = 2.2f;

		private const float MaximumPublishedSpeed = 36f;

		private const float MaximumAcceptedSampleAge = 0.75f;

		private const float MaximumObserverCorrectionSpeed = 18f;

		private readonly NetworkVariable<Vector3> networkHipsPosition = new NetworkVariable<Vector3>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

		private readonly NetworkVariable<Vector3> networkHipsVelocity = new NetworkVariable<Vector3>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

		private readonly NetworkVariable<double> networkSampleServerTime = new NetworkVariable<double>(0.0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

		private readonly NetworkVariable<bool> networkPosePublished = new NetworkVariable<bool>(value: false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

		private readonly NetworkVariable<uint> networkPoseGeneration = new NetworkVariable<uint>(0u, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

		private CrewRagdoll ragdoll;

		private float nextSendAt;

		private bool localRagdollWasActive;

		private uint ownerGeneration;

		private uint activeObservedGeneration;

		private uint lastCompletedObservedGeneration;

		private void Awake()
		{
			ragdoll = GetComponent<CrewRagdoll>();
		}

		private void FixedUpdate()
		{
			if (!base.IsSpawned || ragdoll == null || !ragdoll.IsRagdolling)
			{
				if (base.IsOwner && base.IsSpawned && networkPosePublished.Value)
				{
					networkPosePublished.Value = false;
				}
				if (localRagdollWasActive)
				{
					localRagdollWasActive = false;
					if (!base.IsOwner && activeObservedGeneration != 0)
					{
						lastCompletedObservedGeneration = activeObservedGeneration;
					}
					activeObservedGeneration = 0u;
				}
				return;
			}
			Rigidbody hipsBody = ragdoll.HipsBody;
			if (hipsBody == null)
			{
				return;
			}
			if (base.IsOwner)
			{
				if (!localRagdollWasActive)
				{
					localRagdollWasActive = true;
					uint num = ((ownerGeneration > networkPoseGeneration.Value) ? ownerGeneration : networkPoseGeneration.Value);
					ownerGeneration = num + 1;
					if (ownerGeneration == 0)
					{
						ownerGeneration = 1u;
					}
					networkPoseGeneration.Value = ownerGeneration;
					nextSendAt = 0f;
				}
				if (Time.time < nextSendAt)
				{
					return;
				}
				nextSendAt = Time.time + (RoyaleNetworkDiet.Active ? 0.1f : 0.05f);
				if (IsFinite(hipsBody.position) && IsFinite(hipsBody.linearVelocity))
				{
					networkHipsPosition.Value = hipsBody.position;
					networkHipsVelocity.Value = Vector3.ClampMagnitude(hipsBody.linearVelocity, 36f);
					networkSampleServerTime.Value = base.NetworkManager.ServerTime.Time;
					if (!networkPosePublished.Value)
					{
						networkPosePublished.Value = true;
					}
				}
			}
			else
			{
				if (!networkPosePublished.Value || hipsBody.isKinematic)
				{
					return;
				}
				if (!localRagdollWasActive)
				{
					localRagdollWasActive = true;
					activeObservedGeneration = 0u;
				}
				uint value = networkPoseGeneration.Value;
				if (value == 0 || (activeObservedGeneration == 0 && value == lastCompletedObservedGeneration))
				{
					return;
				}
				activeObservedGeneration = value;
				float num2 = (float)(((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : 0.0) - networkSampleServerTime.Value);
				if (!float.IsFinite(num2) || num2 < -0.1f || num2 > 0.75f || !IsFinite(networkHipsPosition.Value) || !IsFinite(networkHipsVelocity.Value))
				{
					return;
				}
				float num3 = Mathf.Clamp(num2, 0f, 0.25f);
				Vector3 vector = Vector3.ClampMagnitude(networkHipsVelocity.Value, 36f);
				Vector3 vector2 = networkHipsPosition.Value + vector * num3;
				if (!IsFinite(vector2))
				{
					return;
				}
				Vector3 vector3 = vector2 - hipsBody.position;
				if (!CanLetObserverSettle(vector3, vector))
				{
					if (vector3.sqrMagnitude > 4.84f)
					{
						float maxLength = 18f * Mathf.Max(Time.fixedDeltaTime, 0.001f);
						Vector3 targetHipsPosition = hipsBody.position + Vector3.ClampMagnitude(vector3, maxLength);
						ragdoll.RebaseSimulation(targetHipsPosition, vector);
					}
					else
					{
						Vector3 desiredHipsVelocity = vector + Vector3.ClampMagnitude(vector3 * 12f, 14f);
						ragdoll.MatchSimulationVelocity(desiredHipsVelocity, 1f - Mathf.Exp(-24f * Time.fixedDeltaTime));
					}
				}
			}
		}

		internal static bool CanLetObserverSettle(Vector3 error, Vector3 velocity)
		{
			if (error.sqrMagnitude < 0.0625f)
			{
				return velocity.sqrMagnitude < 0.0225f;
			}
			return false;
		}

		public void ServerCommandCarryTarget(int pointIndex, Vector3 targetWorld, Vector3 anchorVelocity, float spring, float damping, float forceBudget)
		{
			if (base.IsServer && !(ragdoll == null))
			{
				if (base.IsOwner)
				{
					ragdoll.ApplyCarrySpring(pointIndex, targetWorld, anchorVelocity, spring, damping, forceBudget);
					return;
				}
				ClientRpcParams clientRpcParams = new ClientRpcParams
				{
					Send = new ClientRpcSendParams
					{
						TargetClientIds = new ulong[1] { base.OwnerClientId }
					}
				};
				ApplyCarryTargetClientRpc(pointIndex, targetWorld, anchorVelocity, spring, damping, forceBudget, clientRpcParams);
			}
		}

		[ClientRpc(Delivery = RpcDelivery.Unreliable)]
		private void ApplyCarryTargetClientRpc(int pointIndex, Vector3 targetWorld, Vector3 anchorVelocity, float spring, float damping, float forceBudget, ClientRpcParams clientRpcParams = default(ClientRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendClientRpc(2732617050u, clientRpcParams, RpcDelivery.Unreliable);
				BytePacker.WriteValueBitPacked(bufferWriter, pointIndex);
				bufferWriter.WriteValueSafe(in targetWorld);
				bufferWriter.WriteValueSafe(in anchorVelocity);
				bufferWriter.WriteValueSafe(in spring, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in damping, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in forceBudget, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 2732617050u, clientRpcParams, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (base.IsOwner)
				{
					ragdoll?.ApplyCarrySpring(pointIndex, targetWorld, anchorVelocity, spring, damping, forceBudget);
				}
			}
		}

		private static bool IsFinite(Vector3 value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y))
			{
				return float.IsFinite(value.z);
			}
			return false;
		}

		protected override void __initializeVariables()
		{
			if (networkHipsPosition == null)
			{
				throw new Exception("CrewRagdollSync.networkHipsPosition cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkHipsPosition.Initialize(this);
			__nameNetworkVariable(networkHipsPosition, "networkHipsPosition");
			NetworkVariableFields.Add(networkHipsPosition);
			if (networkHipsVelocity == null)
			{
				throw new Exception("CrewRagdollSync.networkHipsVelocity cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkHipsVelocity.Initialize(this);
			__nameNetworkVariable(networkHipsVelocity, "networkHipsVelocity");
			NetworkVariableFields.Add(networkHipsVelocity);
			if (networkSampleServerTime == null)
			{
				throw new Exception("CrewRagdollSync.networkSampleServerTime cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkSampleServerTime.Initialize(this);
			__nameNetworkVariable(networkSampleServerTime, "networkSampleServerTime");
			NetworkVariableFields.Add(networkSampleServerTime);
			if (networkPosePublished == null)
			{
				throw new Exception("CrewRagdollSync.networkPosePublished cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkPosePublished.Initialize(this);
			__nameNetworkVariable(networkPosePublished, "networkPosePublished");
			NetworkVariableFields.Add(networkPosePublished);
			if (networkPoseGeneration == null)
			{
				throw new Exception("CrewRagdollSync.networkPoseGeneration cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkPoseGeneration.Initialize(this);
			__nameNetworkVariable(networkPoseGeneration, "networkPoseGeneration");
			NetworkVariableFields.Add(networkPoseGeneration);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(2732617050u, __rpc_handler_2732617050, "ApplyCarryTargetClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_2732617050(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				ByteUnpacker.ReadValueBitPacked(reader, out int value);
				reader.ReadValueSafe(out Vector3 value2);
				reader.ReadValueSafe(out Vector3 value3);
				reader.ReadValueSafe(out float value4, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out float value5, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out float value6, default(FastBufferWriter.ForPrimitives));
				ClientRpcParams client = rpcParams.Client;
				((CrewRagdollSync)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((CrewRagdollSync)target).ApplyCarryTargetClientRpc(value, value2, value3, value4, value5, value6, client);
				((CrewRagdollSync)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "CrewRagdollSync";
		}
	}
}
