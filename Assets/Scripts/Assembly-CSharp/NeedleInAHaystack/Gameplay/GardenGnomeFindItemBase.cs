using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public class GardenGnomeFindItemBase : ChargedBuriedFindItem
	{
		private static readonly HashSet<GardenGnomeFindItemBase> ActiveGnomes = new HashSet<GardenGnomeFindItemBase>();

		private Transform settleVisual;

		private Vector3 settleBaseScale;

		private float settleStartedAt = float.NegativeInfinity;

		private bool settleRemoving;

		private bool serverDiscoveryCuePlayed;

		private float nextGnomeLaughAt = float.PositiveInfinity;

		private Transform gnomeAudioFollowAnchor;

		internal const float StormOmenLaughPitch = 0.6f;

		internal static bool LocalPlayerCarriesGnome
		{
			get
			{
				foreach (GardenGnomeFindItemBase activeGnome in ActiveGnomes)
				{
					if (!(activeGnome == null) && activeGnome.IsSpawned && activeGnome.IsHeld && !(activeGnome.NetworkManager == null) && activeGnome.HolderClientId == activeGnome.NetworkManager.LocalClientId)
					{
						return true;
					}
				}
				return false;
			}
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			ActiveGnomes.Add(this);
		}

		public override void OnNetworkDespawn()
		{
			ActiveGnomes.Remove(this);
			DestroyGnomeAudioFollowAnchor();
			base.OnNetworkDespawn();
		}

		public override void OnDestroy()
		{
			DestroyGnomeAudioFollowAnchor();
			base.OnDestroy();
		}

		protected override void OnPickedUpServer(HandheldItemController holder, HandSide hand)
		{
			GnomeDisplayPedestalBase.ClearDisplayedGnomeServer(this);
			if (!serverDiscoveryCuePlayed)
			{
				serverDiscoveryCuePlayed = true;
				PlayGnomeDiscoveryRpc();
				ScheduleNextLaughServer(9f, 18f);
			}
			base.OnPickedUpServer(holder, hand);
		}

		protected override void OnThrownServer(HandheldItemController previousHolder, Vector3 direction, float impulse)
		{
			base.OnThrownServer(previousHolder, direction, impulse);
			WeatherHazardDirector weatherHazardDirector = WeatherHazardDirector.Active ?? WeatherHazardDirector.EnsureInstalled();
			if (weatherHazardDirector != null && base.SourceDirector != null && base.SourceDirector.IsHiddenGnome(base.FindId) && weatherHazardDirector.TryScheduleGnomeTriggeredStormServer())
			{
				PlayStormOmenLaughRpc();
			}
			CaptureGnomeThrowRpc(base.transform.position, base.LastThrowerClientIdServer);
		}

		[Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Reliable)]
		private void PlayStormOmenLaughRpc()
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					Delivery = RpcDelivery.Reliable
				};
				RpcParams rpcParams = default;
				FastBufferWriter bufferWriter = __beginSendRpc(31494228u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
				__endSendRpc(ref bufferWriter, 31494228u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				GameplayEventSfx.PlayAttached(GameplaySfxEvent.GnomeLaugh, EnsureGnomeAudioFollowAnchor(), 0.6f, 1.4f, carriesFar: true);
			}
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
		private void CaptureGnomeThrowRpc(Vector3 position, ulong thrower)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Server
				};
				RpcParams rpcParams = default;
				FastBufferWriter bufferWriter = __beginSendRpc(1092004873u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in position);
				BytePacker.WriteValueBitPacked(bufferWriter, thrower);
				__endSendRpc(ref bufferWriter, 1092004873u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				SessionRecapCapture.RequestMoment(SessionRecapMomentKind.GnomeThrown, position, thrower, ulong.MaxValue, 88);
			}
		}

		protected override void OnServerFixedUpdate()
		{
			base.OnServerFixedUpdate();
			if (base.IsServer && serverDiscoveryCuePlayed && !base.InventoryStowed && !(Time.unscaledTime < nextGnomeLaughAt))
			{
				PlayGnomeLaughRpc();
				ScheduleNextLaughServer(24f, 52f);
			}
		}

		private void ScheduleNextLaughServer(float minimumDelay, float maximumDelay)
		{
			nextGnomeLaughAt = Time.unscaledTime + Random.Range(minimumDelay, maximumDelay);
		}

		[Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Reliable)]
		private void PlayGnomeDiscoveryRpc()
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					Delivery = RpcDelivery.Reliable
				};
				RpcParams rpcParams = default;
				FastBufferWriter bufferWriter = __beginSendRpc(633286053u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
				__endSendRpc(ref bufferWriter, 633286053u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				Transform transform = EnsureGnomeAudioFollowAnchor();
				SessionRecapCapture.RequestMoment(SessionRecapMomentKind.GnomeFound, transform.position, base.HolderClientId, ulong.MaxValue, 85);
				GameplayEventSfx.PlayAttached(GameplaySfxEvent.GnomeDiscovery, transform, 1f, 0.86f);
			}
		}

		[Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Unreliable)]
		private void PlayGnomeLaughRpc()
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					Delivery = RpcDelivery.Unreliable
				};
				RpcParams rpcParams = default;
				FastBufferWriter bufferWriter = __beginSendRpc(3997778799u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
				__endSendRpc(ref bufferWriter, 3997778799u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				Transform owner = EnsureGnomeAudioFollowAnchor();
				GameplayEventSfx.PlayAttached(GameplaySfxEvent.GnomeLaugh, owner, Random.Range(0.97f, 1.04f), 0.62f);
			}
		}

		private Transform EnsureGnomeAudioFollowAnchor()
		{
			if (gnomeAudioFollowAnchor == null)
			{
				GameObject gameObject = new GameObject("Gnome Audio Follow Anchor")
				{
					hideFlags = HideFlags.HideAndDontSave
				};
				gnomeAudioFollowAnchor = gameObject.transform;
			}
			UpdateGnomeAudioFollowAnchor();
			return gnomeAudioFollowAnchor;
		}

		private void DestroyGnomeAudioFollowAnchor()
		{
			if (!(gnomeAudioFollowAnchor == null))
			{
				GameObject obj = gnomeAudioFollowAnchor.gameObject;
				gnomeAudioFollowAnchor = null;
				if (Application.isPlaying)
				{
					Object.Destroy(obj);
				}
				else
				{
					Object.DestroyImmediate(obj);
				}
			}
		}

		private void UpdateGnomeAudioFollowAnchor()
		{
			if (gnomeAudioFollowAnchor == null)
			{
				return;
			}
			Transform anchor = null;
			if (base.InventoryStowed)
			{
				HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
				if (activeLocalDirector != null)
				{
					activeLocalDirector.TryGetBuriedFindPresentationAnchor(base.FindId, out anchor);
				}
			}
			gnomeAudioFollowAnchor.position = ResolveGnomeAudioFollowPosition(base.transform, anchor);
		}

		internal static Vector3 ResolveGnomeAudioFollowPosition(Transform worldActor, Transform inventoryPresentation)
		{
			if (inventoryPresentation != null)
			{
				return inventoryPresentation.position;
			}
			if (!(worldActor != null))
			{
				return Vector3.zero;
			}
			return worldActor.position;
		}

		public override bool TryInteractOwner(HandheldItemController holder)
		{
			if (!base.IsHeld || holder == null || !holder.IsOwner)
			{
				return false;
			}
			GnomeDisplayPedestalBase gnomeDisplayPedestalBase = GnomeDisplayPedestalBase.FindClosestAvailable(base.transform.position, 4f);
			if (gnomeDisplayPedestalBase == null)
			{
				return false;
			}
			RequestDisplayServerRpc(new NetworkObjectReference(gnomeDisplayPedestalBase.NetworkObject));
			return true;
		}

		public override string GetContextPromptOwner(HandheldItemController holder)
		{
			if (!base.IsHeld)
			{
				return string.Empty;
			}
			if (!(GnomeDisplayPedestalBase.FindClosestAvailable(base.transform.position, 4f) != null))
			{
				return base.GetContextPromptOwner(holder);
			}
			return "E  Display trophy    HOLD RIGHT CLICK  Throw    G  Drop";
		}

		[ServerRpc(RequireOwnership = false)]
		private void RequestDisplayServerRpc(NetworkObjectReference pedestalReference, ServerRpcParams rpcParams = default(ServerRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendServerRpc(2976765242u, rpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in pedestalReference, default(FastBufferWriter.ForNetworkSerializable));
				__endSendServerRpc(ref bufferWriter, 2976765242u, rpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (base.IsHeld && base.HolderClientId == rpcParams.Receive.SenderClientId && pedestalReference.TryGet(out var networkObject))
				{
					networkObject.GetComponent<GnomeDisplayPedestalBase>()?.TryDisplayServer(this);
				}
			}
		}

		internal void PlayDisplaySettleLocal(bool removing)
		{
			if (settleVisual == null && base.VisualRoot != null)
			{
				Renderer componentInChildren = base.VisualRoot.GetComponentInChildren<Renderer>(includeInactive: true);
				settleVisual = ((componentInChildren != null) ? componentInChildren.transform : base.VisualRoot);
				settleBaseScale = settleVisual.localScale;
			}
			settleRemoving = removing;
			settleStartedAt = Time.unscaledTime;
		}

		protected override void UpdateItemPresentation()
		{
			base.UpdateItemPresentation();
			UpdateGnomeAudioFollowAnchor();
			if (settleVisual == null || settleStartedAt < 0f)
			{
				return;
			}
			if (GameplayPresentationSettings.ReducedMotion)
			{
				settleVisual.localScale = settleBaseScale;
				settleStartedAt = float.NegativeInfinity;
				return;
			}
			float num = (settleRemoving ? 0.18f : 0.3f);
			float num2 = (Time.unscaledTime - settleStartedAt) / num;
			if (num2 >= 1f)
			{
				settleVisual.localScale = settleBaseScale;
				settleStartedAt = float.NegativeInfinity;
			}
			else
			{
				float num3 = (settleRemoving ? Mathf.Lerp(0.92f, 1f, Mathf.SmoothStep(0f, 1f, num2)) : BuriedFindPolishPolicy.ResolveGnomeSettleScale(num2));
				settleVisual.localScale = settleBaseScale * num3;
			}
		}

		protected override void __initializeVariables()
		{
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(31494228u, __rpc_handler_31494228, "PlayStormOmenLaughRpc", RpcInvokePermission.Everyone);
			__registerRpc(1092004873u, __rpc_handler_1092004873, "CaptureGnomeThrowRpc", RpcInvokePermission.Server);
			__registerRpc(633286053u, __rpc_handler_633286053, "PlayGnomeDiscoveryRpc", RpcInvokePermission.Everyone);
			__registerRpc(3997778799u, __rpc_handler_3997778799, "PlayGnomeLaughRpc", RpcInvokePermission.Everyone);
			__registerRpc(2976765242u, __rpc_handler_2976765242, "RequestDisplayServerRpc", RpcInvokePermission.Everyone);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_31494228(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				((GardenGnomeFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((GardenGnomeFindItemBase)target).PlayStormOmenLaughRpc();
				((GardenGnomeFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1092004873(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				ByteUnpacker.ReadValueBitPacked(reader, out ulong value2);
				((GardenGnomeFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((GardenGnomeFindItemBase)target).CaptureGnomeThrowRpc(value, value2);
				((GardenGnomeFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_633286053(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				((GardenGnomeFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((GardenGnomeFindItemBase)target).PlayGnomeDiscoveryRpc();
				((GardenGnomeFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3997778799(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				((GardenGnomeFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((GardenGnomeFindItemBase)target).PlayGnomeLaughRpc();
				((GardenGnomeFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2976765242(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				ServerRpcParams server = rpcParams.Server;
				((GardenGnomeFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((GardenGnomeFindItemBase)target).RequestDisplayServerRpc(value, server);
				((GardenGnomeFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "GardenGnomeFindItemBase";
		}
	}
}
