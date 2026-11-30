using System;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class EpiPenItem : HandheldItem
	{
		[SerializeField]
		[Min(0.5f)]
		private float reviveRange = 3.2f;

		[SerializeField]
		[Range(1f, 100f)]
		private int revivedHealth = 35;

		[SerializeField]
		private LayerMask interactionLayers = -1;

		private bool TryGetAimedDownedOwner(HandheldItemController holder, out PlayerVitals target)
		{
			target = null;
			PhysicsPlayerController physicsPlayerController = ((holder != null) ? holder.GetComponent<PhysicsPlayerController>() : null);
			if (physicsPlayerController == null || physicsPlayerController.ViewCamera == null)
			{
				return false;
			}
			Transform transform = physicsPlayerController.ViewCamera.transform;
			RaycastHit[] array = Physics.RaycastAll(transform.position, transform.forward, reviveRange, interactionLayers, QueryTriggerInteraction.Ignore);
			Array.Sort(array, (RaycastHit left, RaycastHit right) => left.distance.CompareTo(right.distance));
			for (int num = 0; num < array.Length; num++)
			{
				Collider collider = array[num].collider;
				if (!(collider == null) && !(collider.transform == physicsPlayerController.transform) && !collider.transform.IsChildOf(physicsPlayerController.transform) && !collider.transform.IsChildOf(base.transform))
				{
					PlayerVitals componentInParent = collider.GetComponentInParent<PlayerVitals>();
					if (componentInParent == null || componentInParent == physicsPlayerController.GetComponent<PlayerVitals>())
					{
						return false;
					}
					if (!componentInParent.IsSpawned || !componentInParent.IsDowned || componentInParent.IsDead)
					{
						return false;
					}
					target = componentInParent;
					return true;
				}
			}
			return false;
		}

		public override bool TryPrimaryUseOwner(HandheldItemController holder)
		{
			if (holder == null || !holder.IsOwner || !IsHeldBy(holder.OwnerClientId, base.PickupHand))
			{
				return false;
			}
			if (!TryGetAimedDownedOwner(holder, out var target))
			{
				holder.ShowOwnerFeedback("Aim at a downed crewmate.");
				return false;
			}
			ReviveServerRpc(new NetworkObjectReference(holder.NetworkObject), new NetworkObjectReference(target.NetworkObject));
			return true;
		}

		public override string GetContextPromptOwner(HandheldItemController holder)
		{
			if (holder != null && IsHeldBy(holder.OwnerClientId, base.PickupHand))
			{
				if (!TryGetAimedDownedOwner(holder, out var _))
				{
					return "LEFT CLICK  Revive    RIGHT CLICK  Drop    Aim at a downed crewmate";
				}
				return "LEFT CLICK  Revive    RIGHT CLICK  Drop";
			}
			return base.GetContextPromptOwner(holder);
		}

		[ServerRpc(RequireOwnership = false)]
		private void ReviveServerRpc(NetworkObjectReference holderReference, NetworkObjectReference targetReference, ServerRpcParams rpcParams = default(ServerRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendServerRpc(1463632783u, rpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in holderReference, default(FastBufferWriter.ForNetworkSerializable));
				bufferWriter.WriteValueSafe(in targetReference, default(FastBufferWriter.ForNetworkSerializable));
				__endSendServerRpc(ref bufferWriter, 1463632783u, rpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute || (!networkManager.IsServer && !networkManager.IsHost))
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			ulong senderClientId = rpcParams.Receive.SenderClientId;
			if (!holderReference.TryGet(out var networkObject))
			{
				return;
			}
			if (networkObject.OwnerClientId != senderClientId || !IsHeldBy(senderClientId, base.PickupHand))
			{
				SendReviveResult(senderClientId, holderReference, accepted: false, "Epi pen is not held.");
				return;
			}
			if (!targetReference.TryGet(out var networkObject2))
			{
				SendReviveResult(senderClientId, holderReference, accepted: false, "Crewmate is unavailable.");
				return;
			}
			PhysicsPlayerController component = networkObject.GetComponent<PhysicsPlayerController>();
			PlayerVitals component2 = networkObject2.GetComponent<PlayerVitals>();
			if (component == null || component2 == null || !component2.IsDowned || component2.IsDead)
			{
				SendReviveResult(senderClientId, holderReference, accepted: false, "That crewmate cannot be revived.");
				return;
			}
			if (component2.gameObject == networkObject.gameObject)
			{
				SendReviveResult(senderClientId, holderReference, accepted: false, "You cannot revive yourself.");
				return;
			}
			if (!CanReviveFromServerView(component, networkObject.transform, component2))
			{
				SendReviveResult(senderClientId, holderReference, accepted: false, "Move closer and aim at the downed crewmate.");
				return;
			}
			if (!component2.ReviveServer(revivedHealth))
			{
				SendReviveResult(senderClientId, holderReference, accepted: false, "That crewmate cannot be revived.");
				return;
			}
			NeedleRunFunStats.RecordRevive(senderClientId, component2.OwnerClientId);
			SendReviveResult(senderClientId, holderReference, accepted: true, "Crewmate revived.");
			ResetItemServer();
			CampaignVanStockItem component3 = GetComponent<CampaignVanStockItem>();
			if (component3 != null)
			{
				CampaignVanHub campaignVanHub = UnityEngine.Object.FindFirstObjectByType<CampaignVanHub>();
				if (campaignVanHub != null)
				{
					campaignVanHub.NotifyStockConsumedServer(component3);
				}
				else
				{
					component3.ResetStockServer();
				}
			}
		}

		private bool CanReviveFromServerView(PhysicsPlayerController holderPlayer, Transform holderRoot, PlayerVitals target)
		{
			Vector3 serverEyePosition = holderPlayer.ServerEyePosition;
			Vector3 vector = ResolveDownedAimPoint(target) - serverEyePosition;
			float magnitude = vector.magnitude;
			if (magnitude < 0.05f || magnitude > reviveRange + 0.8f)
			{
				return false;
			}
			Vector3 vector2 = vector / magnitude;
			if (Vector3.Dot(holderPlayer.ServerViewRotation * Vector3.forward, vector2) < 0.6f)
			{
				return false;
			}
			RaycastHit[] array = Physics.RaycastAll(serverEyePosition, vector2, magnitude + 0.15f, interactionLayers, QueryTriggerInteraction.Ignore);
			Array.Sort(array, (RaycastHit left, RaycastHit right) => left.distance.CompareTo(right.distance));
			for (int num = 0; num < array.Length; num++)
			{
				Collider collider = array[num].collider;
				if (!(collider == null) && !(collider.transform == holderRoot) && !collider.transform.IsChildOf(holderRoot) && !collider.transform.IsChildOf(base.transform))
				{
					return collider.GetComponentInParent<PlayerVitals>() == target;
				}
			}
			return true;
		}

		private static Vector3 ResolveDownedAimPoint(PlayerVitals target)
		{
			if (target == null)
			{
				return Vector3.zero;
			}
			CrewRagdoll component = target.GetComponent<CrewRagdoll>();
			Transform transform = ((component != null) ? component.HipsAnchor : null);
			if (!(transform != null))
			{
				return target.transform.position + Vector3.up * 0.5f;
			}
			return transform.position;
		}

		private void SendReviveResult(ulong clientId, NetworkObjectReference holderReference, bool accepted, string message)
		{
			ClientRpcParams clientRpcParams = new ClientRpcParams
			{
				Send = new ClientRpcSendParams
				{
					TargetClientIds = new ulong[1] { clientId }
				}
			};
			ReviveResultClientRpc(holderReference, accepted, message, clientRpcParams);
		}

		[ClientRpc]
		private void ReviveResultClientRpc(NetworkObjectReference holderReference, bool accepted, string message, ClientRpcParams clientRpcParams = default(ClientRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendClientRpc(1222999448u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in holderReference, default(FastBufferWriter.ForNetworkSerializable));
				bufferWriter.WriteValueSafe(in accepted, default(FastBufferWriter.ForPrimitives));
				bool value = message != null;
				bufferWriter.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
				if (value)
				{
					bufferWriter.WriteValueSafe(message);
				}
				__endSendClientRpc(ref bufferWriter, 1222999448u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (holderReference.TryGet(out var networkObject))
				{
					networkObject.GetComponent<HandheldItemController>()?.ShowOwnerFeedback(message, accepted ? 1.8f : 2.2f);
				}
			}
		}

		protected override void __initializeVariables()
		{
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(1463632783u, __rpc_handler_1463632783, "ReviveServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(1222999448u, __rpc_handler_1222999448, "ReviveResultClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_1463632783(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				reader.ReadValueSafe(out NetworkObjectReference value2, default(FastBufferWriter.ForNetworkSerializable));
				ServerRpcParams server = rpcParams.Server;
				((EpiPenItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((EpiPenItem)target).ReviveServerRpc(value, value2, server);
				((EpiPenItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1222999448(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				reader.ReadValueSafe(out bool value2, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out bool value3, default(FastBufferWriter.ForPrimitives));
				string s = null;
				if (value3)
				{
					reader.ReadValueSafe(out s, false);
				}
				ClientRpcParams client = rpcParams.Client;
				((EpiPenItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((EpiPenItem)target).ReviveResultClientRpc(value, value2, s, client);
				((EpiPenItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "EpiPenItem";
		}
	}
}
