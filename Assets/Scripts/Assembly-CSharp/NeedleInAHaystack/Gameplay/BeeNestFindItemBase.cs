using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public class BeeNestFindItemBase : ChargedBuriedFindItem
	{
		[SerializeField]
		[Min(0f)]
		private float sprintTriggerSpeed = 5.2f;

		[SerializeField]
		[Min(0f)]
		private float sprintTriggerSeconds = 0.55f;

		[SerializeField]
		[Min(0f)]
		private float hardImpactSpeed = 5.5f;

		private float sprintExposure;

		private bool brokenPresentationApplied;

		public static event Action<BeeNestFindItemBase, Vector3> SwarmRequestedServer;

		protected override void UpdateItemPresentation()
		{
			base.UpdateItemPresentation();
			if (base.VariantStage != 0)
			{
				ApplyBrokenPresentation();
			}
			else if (base.VariantStage == 0 && base.FindId != 0)
			{
				BuriedBeeBuzzPresentation.Refresh(base.FindId, base.transform.position, 0.85f);
			}
		}

		protected override void OnHeldServerFixedUpdate(HandheldItemController holder)
		{
			base.OnHeldServerFixedUpdate(holder);
			if (base.IsServer && base.VariantStage == 0 && !(holder == null))
			{
				PhysicsPlayerController component = holder.GetComponent<PhysicsPlayerController>();
				TickSprintExposureServer(component, Time.fixedDeltaTime);
			}
		}

		internal bool TickHotbarCarrierServer(PhysicsPlayerController player, float deltaTime)
		{
			if (!base.IsServer || base.VariantStage != 0 || !base.InventoryStowed || player == null)
			{
				return false;
			}
			TickSprintExposureServer(player, deltaTime);
			return base.VariantStage != 0;
		}

		private void TickSprintExposureServer(PhysicsPlayerController player, float deltaTime)
		{
			float num = ((player != null) ? Vector3.ProjectOnPlane(player.ServerObservedVelocity, Vector3.up).magnitude : 0f);
			sprintExposure = ((num >= sprintTriggerSpeed) ? (sprintExposure + Mathf.Max(0f, deltaTime)) : Mathf.Max(0f, sprintExposure - Mathf.Max(0f, deltaTime) * 2f));
			if (sprintExposure >= sprintTriggerSeconds)
			{
				TriggerSwarmServer((player != null) ? (player.transform.position + Vector3.up * 1.1f) : (base.transform.position + Vector3.up * 0.25f), Vector3.up, (player != null) ? player.OwnerClientId : ulong.MaxValue);
			}
		}

		protected override void OnCollisionEnter(Collision collision)
		{
			base.OnCollisionEnter(collision);
			if (base.IsServer && base.VariantStage == 0 && collision.relativeVelocity.magnitude >= hardImpactSpeed)
			{
				ContactPoint contactPoint = ((collision.contactCount > 0) ? collision.GetContact(0) : default(ContactPoint));
				Vector3 breakPoint = ((collision.contactCount > 0) ? contactPoint.point : (base.transform.position + Vector3.up * 0.18f));
				Vector3 breakNormal = ((collision.contactCount > 0 && contactPoint.normal.sqrMagnitude > 0.01f) ? contactPoint.normal : Vector3.up);
				TriggerSwarmServer(breakPoint, breakNormal, base.IsHeld ? base.HolderClientId : base.LastThrowerClientIdServer);
			}
		}

		private void TriggerSwarmServer(Vector3 breakPoint, Vector3 breakNormal, ulong responsiblePlayer)
		{
			if (base.IsServer && base.VariantStage == 0)
			{
				SetVariantStageServer(1);
				ReportStateServer(BuriedFindLifecycle.Consumed, 1, 0uL);
				BreakNestClientRpc(breakPoint, breakNormal);
				SwarmRequestedServer?.Invoke(this, breakPoint + breakNormal.normalized * 0.25f);
				ApplyBrokenPresentation();
			}
		}

		[ClientRpc]
		private void BreakNestClientRpc(Vector3 worldPosition, Vector3 surfaceNormal)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(4197630992u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in worldPosition);
				bufferWriter.WriteValueSafe(in surfaceNormal);
				__endSendClientRpc(ref bufferWriter, 4197630992u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				Vector3 normal = ((surfaceNormal.sqrMagnitude > 0.01f) ? surfaceNormal.normalized : Vector3.up);
				GameplayVfxRouter.Play(GameplayVfxEvent.BeeNestBreakBurst, worldPosition, normal);
				GameplayVfxRouter.Play(GameplayVfxEvent.BeeNestBreakDarkBurst, worldPosition, normal, 0.82f);
				ApplyBrokenPresentation();
			}
		}

		private void ApplyBrokenPresentation()
		{
			if (brokenPresentationApplied)
			{
				return;
			}
			brokenPresentationApplied = true;
			if (base.VisualRoot != null)
			{
				base.VisualRoot.gameObject.SetActive(value: false);
			}
			Collider[] componentsInChildren = GetComponentsInChildren<Collider>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				if (componentsInChildren[i] != null)
				{
					componentsInChildren[i].enabled = false;
				}
			}
		}

		protected override void __initializeVariables()
		{
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(4197630992u, __rpc_handler_4197630992, "BreakNestClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_4197630992(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				reader.ReadValueSafe(out Vector3 value2);
				((BeeNestFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((BeeNestFindItemBase)target).BreakNestClientRpc(value, value2);
				((BeeNestFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "BeeNestFindItemBase";
		}
	}
}
