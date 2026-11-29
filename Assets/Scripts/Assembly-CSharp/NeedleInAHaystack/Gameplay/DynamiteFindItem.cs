using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class DynamiteFindItem : ExplosiveFindItemBase
	{
		[SerializeField]
		[Min(0.1f)]
		private float minimumStickImpactSpeed = 0.9f;

		private Transform serverAttachment;

		private Vector3 serverLocalPosition;

		private Quaternion serverLocalRotation = Quaternion.identity;

		protected override float BlastRadiusMultiplier => 1.6555f;

		protected override void OnCollisionEnter(Collision collision)
		{
			base.OnCollisionEnter(collision);
			if (!base.IsServer || serverAttachment != null || collision == null || collision.contactCount == 0 || !WasRecentlyThrown(4f) || collision.relativeVelocity.magnitude < minimumStickImpactSpeed || collision.collider == null || collision.collider.isTrigger)
			{
				return;
			}
			Transform transform = ((collision.collider.attachedRigidbody != null) ? collision.collider.attachedRigidbody.transform : collision.collider.transform);
			if (!(transform == null) && !(transform == base.transform) && !transform.IsChildOf(base.transform))
			{
				serverAttachment = transform;
				serverLocalPosition = transform.InverseTransformPoint(base.transform.position);
				serverLocalRotation = Quaternion.Inverse(transform.rotation) * base.transform.rotation;
				if (base.Body != null)
				{
					base.Body.linearVelocity = Vector3.zero;
					base.Body.angularVelocity = Vector3.zero;
					base.Body.useGravity = false;
					base.Body.isKinematic = true;
				}
				ContactPoint contact = collision.GetContact(0);
				ReportStateServer(BuriedFindLifecycle.World, base.VariantStage, 0uL);
				PlayStickPresentationClientRpc(contact.point, contact.normal);
			}
		}

		protected override void OnServerFixedUpdate()
		{
			base.OnServerFixedUpdate();
			if (base.IsServer && base.IsSpawned)
			{
				if (base.InventoryStowed)
				{
					serverAttachment = null;
				}
				else if (!(serverAttachment == null))
				{
					base.transform.SetPositionAndRotation(serverAttachment.TransformPoint(serverLocalPosition), serverAttachment.rotation * serverLocalRotation);
				}
			}
		}

		protected override void OnWorldRecoveryServer()
		{
			serverAttachment = null;
			base.OnWorldRecoveryServer();
		}

		[ClientRpc(Delivery = RpcDelivery.Unreliable)]
		private void PlayStickPresentationClientRpc(Vector3 point, Vector3 normal)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(1084895286u, clientRpcParams, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in point);
				bufferWriter.WriteValueSafe(in normal);
				__endSendClientRpc(ref bufferWriter, 1084895286u, clientRpcParams, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				Vector3 normal2 = ((normal.sqrMagnitude > 0.001f) ? normal.normalized : Vector3.up);
				GameplayVfxRouter.Play(GameplayVfxEvent.ContactPuff, point, normal2, 0.45f);
				GameplayVfxRouter.Play(GameplayVfxEvent.SnapFlash, point, normal2, 0.55f);
			}
		}

		protected override void __initializeVariables()
		{
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(1084895286u, __rpc_handler_1084895286, "PlayStickPresentationClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_1084895286(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				reader.ReadValueSafe(out Vector3 value2);
				((DynamiteFindItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((DynamiteFindItem)target).PlayStickPresentationClientRpc(value, value2);
				((DynamiteFindItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "DynamiteFindItem";
		}
	}
}
