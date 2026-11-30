using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public class PigPlushFindItemBase : ChargedBuriedFindItem
	{
		private float localRevealStartedAt = float.NegativeInfinity;

		private Vector3 revealBaseScale;

		internal void PlayPunchlineServer()
		{
			if (base.IsServer)
			{
				PlayPunchlineClientRpc(base.transform.position);
			}
		}

		[ClientRpc]
		private void PlayPunchlineClientRpc(Vector3 worldPosition)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(1021998114u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in worldPosition);
				__endSendClientRpc(ref bufferWriter, 1021998114u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				localRevealStartedAt = Time.unscaledTime;
				revealBaseScale = ((base.VisualRoot != null) ? base.VisualRoot.localScale : Vector3.one);
				GameplayEventSfx.PlayAttached(GameplaySfxEvent.PackageUnwrap, base.transform, 1.42f, 0.46f);
				GameplayVfxRouter.Play(GameplayVfxEvent.DiscoveryBurst, worldPosition + Vector3.up * 0.16f, Vector3.up, 0.72f);
			}
		}

		protected override void UpdateItemPresentation()
		{
			base.UpdateItemPresentation();
			if (base.VisualRoot == null || localRevealStartedAt < 0f)
			{
				return;
			}
			if (GameplayPresentationSettings.ReducedMotion)
			{
				base.VisualRoot.localScale = revealBaseScale;
				localRevealStartedAt = float.NegativeInfinity;
				return;
			}
			float num = (Time.unscaledTime - localRevealStartedAt) / 0.26f;
			if (num >= 1f)
			{
				base.VisualRoot.localScale = revealBaseScale;
				localRevealStartedAt = float.NegativeInfinity;
			}
			else
			{
				float num2 = BuriedFindPolishPolicy.ResolveGnomeSettleScale(num);
				base.VisualRoot.localScale = revealBaseScale * num2;
			}
		}

		protected override void __initializeVariables()
		{
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(1021998114u, __rpc_handler_1021998114, "PlayPunchlineClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_1021998114(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				((PigPlushFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PigPlushFindItemBase)target).PlayPunchlineClientRpc(value);
				((PigPlushFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "PigPlushFindItemBase";
		}
	}
}
