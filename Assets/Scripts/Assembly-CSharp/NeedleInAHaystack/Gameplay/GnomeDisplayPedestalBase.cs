using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[RequireComponent(typeof(NetworkObject))]
	public class GnomeDisplayPedestalBase : NetworkBehaviour
	{
		private static readonly HashSet<GnomeDisplayPedestalBase> Active = new HashSet<GnomeDisplayPedestalBase>();

		[SerializeField]
		private Transform displaySocket;

		private readonly NetworkVariable<NetworkObjectReference> displayedGnome = new NetworkVariable<NetworkObjectReference>();

		private Light localGuideLight;

		private float localGuideIntensity;

		private float displayAccentUntil;

		public bool IsOccupied
		{
			get
			{
				NetworkObject networkObject;
				return displayedGnome.Value.TryGet(out networkObject);
			}
		}

		protected virtual void OnEnable()
		{
			Active.Add(this);
		}

		protected virtual void OnDisable()
		{
			Active.Remove(this);
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			NetworkVariable<NetworkObjectReference> networkVariable = displayedGnome;
			networkVariable.OnValueChanged = (NetworkVariable<NetworkObjectReference>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<NetworkObjectReference>.OnValueChangedDelegate(HandleDisplayedGnomeChanged));
			EnsureGuideLight();
		}

		public override void OnNetworkDespawn()
		{
			NetworkVariable<NetworkObjectReference> networkVariable = displayedGnome;
			networkVariable.OnValueChanged = (NetworkVariable<NetworkObjectReference>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<NetworkObjectReference>.OnValueChangedDelegate(HandleDisplayedGnomeChanged));
			base.OnNetworkDespawn();
		}

		private void Update()
		{
			EnsureGuideLight();
			bool num = !IsOccupied && GardenGnomeFindItemBase.LocalPlayerCarriesGnome;
			float num2 = Mathf.Max(b: (Time.unscaledTime < displayAccentUntil) ? 0.55f : 0f, a: num ? 0.32f : 0f);
			localGuideIntensity = Mathf.MoveTowards(localGuideIntensity, num2, Time.unscaledDeltaTime * ((num2 > localGuideIntensity) ? 1.8f : 1.2f));
			if (localGuideLight != null)
			{
				localGuideLight.enabled = localGuideIntensity > 0.005f;
				localGuideLight.intensity = localGuideIntensity;
			}
		}

		public static GnomeDisplayPedestalBase FindClosestAvailable(Vector3 position, float range)
		{
			GnomeDisplayPedestalBase result = null;
			float num = range * range;
			foreach (GnomeDisplayPedestalBase item in Active)
			{
				if (!(item == null) && item.IsSpawned && !item.IsOccupied)
				{
					float sqrMagnitude = (item.transform.position - position).sqrMagnitude;
					if (!(sqrMagnitude >= num))
					{
						num = sqrMagnitude;
						result = item;
					}
				}
			}
			return result;
		}

		internal static void ClearDisplayedGnomeServer(GardenGnomeFindItemBase gnome)
		{
			if (gnome == null || !gnome.IsServer)
			{
				return;
			}
			foreach (GnomeDisplayPedestalBase item in Active)
			{
				if (!(item == null) && item.IsServer && item.displayedGnome.Value.TryGet(out var networkObject) && !(networkObject != gnome.NetworkObject))
				{
					item.ClearDisplayedGnomeServerInternal(gnome);
				}
			}
		}

		internal static bool TryRestoreAnyServer(GardenGnomeFindItemBase gnome)
		{
			if (gnome == null || !gnome.IsServer)
			{
				return false;
			}
			GnomeDisplayPedestalBase gnomeDisplayPedestalBase = null;
			float num = float.PositiveInfinity;
			foreach (GnomeDisplayPedestalBase item in Active)
			{
				if (!(item == null) && item.IsServer && item.IsSpawned && !item.IsOccupied)
				{
					float sqrMagnitude = (item.transform.position - gnome.transform.position).sqrMagnitude;
					if (!(sqrMagnitude >= num))
					{
						num = sqrMagnitude;
						gnomeDisplayPedestalBase = item;
					}
				}
			}
			if (gnomeDisplayPedestalBase != null)
			{
				return gnomeDisplayPedestalBase.RestoreDisplayedServer(gnome);
			}
			return false;
		}

		public bool TryDisplayServer(GardenGnomeFindItemBase gnome)
		{
			if (!base.IsServer || gnome == null || !gnome.IsHeld || IsOccupied || (gnome.transform.position - base.transform.position).sqrMagnitude > 25f)
			{
				return false;
			}
			if (!gnome.TryGetCurrentHolderServer(out var holder) || !gnome.TryDropForDisplayServer(holder))
			{
				return false;
			}
			Transform transform = ((displaySocket != null) ? displaySocket : base.transform);
			if (gnome.Body != null)
			{
				gnome.Body.isKinematic = true;
			}
			gnome.transform.SetPositionAndRotation(transform.position, transform.rotation);
			displayedGnome.Value = new NetworkObjectReference(gnome.NetworkObject);
			gnome.ReportStateServer(BuriedFindLifecycle.Displayed, gnome.VariantStage, base.NetworkObjectId, transform.name);
			DisplayFeedbackClientRpc(new NetworkObjectReference(gnome.NetworkObject), transform.position);
			return true;
		}

		private bool RestoreDisplayedServer(GardenGnomeFindItemBase gnome)
		{
			if (!base.IsServer || gnome == null || !gnome.IsSpawned || IsOccupied)
			{
				return false;
			}
			Transform transform = ((displaySocket != null) ? displaySocket : base.transform);
			if (gnome.Body != null)
			{
				gnome.Body.linearVelocity = Vector3.zero;
				gnome.Body.angularVelocity = Vector3.zero;
				gnome.Body.isKinematic = true;
			}
			gnome.transform.SetPositionAndRotation(transform.position, transform.rotation);
			displayedGnome.Value = new NetworkObjectReference(gnome.NetworkObject);
			gnome.ReportStateServer(BuriedFindLifecycle.Displayed, gnome.VariantStage, base.NetworkObjectId, transform.name);
			return true;
		}

		private void ClearDisplayedGnomeServerInternal(GardenGnomeFindItemBase gnome)
		{
			if (base.IsServer)
			{
				displayedGnome.Value = default;
				DisplayRemovedClientRpc((gnome != null) ? new NetworkObjectReference(gnome.NetworkObject) : default(NetworkObjectReference), (displaySocket != null) ? displaySocket.position : base.transform.position);
			}
		}

		[ClientRpc]
		private void DisplayFeedbackClientRpc(NetworkObjectReference gnomeReference, Vector3 worldPosition)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(596692764u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in gnomeReference, default(FastBufferWriter.ForNetworkSerializable));
				bufferWriter.WriteValueSafe(in worldPosition);
				__endSendClientRpc(ref bufferWriter, 596692764u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				displayAccentUntil = Time.unscaledTime + 0.38f;
				Transform transform = null;
				if (gnomeReference.TryGet(out var networkObject))
				{
					networkObject.GetComponent<GardenGnomeFindItemBase>()?.PlayDisplaySettleLocal(removing: false);
					transform = networkObject.transform;
				}
				if (transform != null)
				{
					GameplayEventSfx.PlayAttached(GameplaySfxEvent.GnomeDisplay, transform, 0.92f, 0.72f);
				}
				else
				{
					GameplayEventSfx.PlayWorld(GameplaySfxEvent.GnomeDisplay, worldPosition, 0.92f, 0.72f);
				}
				GameplayVfxRouter.Play(GameplayVfxEvent.SnapFlash, worldPosition + Vector3.up * 0.08f, Vector3.up, 0.62f);
				GameplayVfxRouter.Play(GameplayVfxEvent.DiscoveryBurst, worldPosition + Vector3.up * 0.22f, Vector3.up, 0.45f);
			}
		}

		[ClientRpc]
		private void DisplayRemovedClientRpc(NetworkObjectReference gnomeReference, Vector3 worldPosition)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(2743745937u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in gnomeReference, default(FastBufferWriter.ForNetworkSerializable));
				bufferWriter.WriteValueSafe(in worldPosition);
				__endSendClientRpc(ref bufferWriter, 2743745937u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				Transform transform = null;
				if (gnomeReference.TryGet(out var networkObject))
				{
					networkObject.GetComponent<GardenGnomeFindItemBase>()?.PlayDisplaySettleLocal(removing: true);
					transform = networkObject.transform;
				}
				if (transform != null)
				{
					GameplayEventSfx.PlayAttached(GameplaySfxEvent.GnomeDisplay, transform, 1.08f, 0.28f);
				}
				else
				{
					GameplayEventSfx.PlayWorld(GameplaySfxEvent.GnomeDisplay, worldPosition, 1.08f, 0.28f);
				}
				GameplayVfxRouter.Play(GameplayVfxEvent.ContactPuff, worldPosition, Vector3.up, 0.28f);
			}
		}

		private void HandleDisplayedGnomeChanged(NetworkObjectReference previous, NetworkObjectReference current)
		{
			if (current.TryGet(out var _))
			{
				displayAccentUntil = Time.unscaledTime + 0.32f;
			}
		}

		private void EnsureGuideLight()
		{
			if (!(localGuideLight != null) && Application.isPlaying)
			{
				GameObject gameObject = new GameObject("Local Gnome Guide Light");
				gameObject.transform.SetParent((displaySocket != null) ? displaySocket : base.transform, worldPositionStays: false);
				gameObject.transform.localPosition = Vector3.up * 0.12f;
				localGuideLight = gameObject.AddComponent<Light>();
				localGuideLight.type = LightType.Point;
				localGuideLight.range = 2.2f;
				localGuideLight.color = new Color(1f, 0.78f, 0.36f);
				localGuideLight.shadows = LightShadows.None;
				localGuideLight.intensity = 0f;
				localGuideLight.enabled = false;
			}
		}

		protected override void __initializeVariables()
		{
			if (displayedGnome == null)
			{
				throw new Exception("GnomeDisplayPedestalBase.displayedGnome cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			displayedGnome.Initialize(this);
			__nameNetworkVariable(displayedGnome, "displayedGnome");
			NetworkVariableFields.Add(displayedGnome);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(596692764u, __rpc_handler_596692764, "DisplayFeedbackClientRpc", RpcInvokePermission.Server);
			__registerRpc(2743745937u, __rpc_handler_2743745937, "DisplayRemovedClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_596692764(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				reader.ReadValueSafe(out Vector3 value2);
				((GnomeDisplayPedestalBase)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((GnomeDisplayPedestalBase)target).DisplayFeedbackClientRpc(value, value2);
				((GnomeDisplayPedestalBase)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2743745937(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				reader.ReadValueSafe(out Vector3 value2);
				((GnomeDisplayPedestalBase)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((GnomeDisplayPedestalBase)target).DisplayRemovedClientRpc(value, value2);
				((GnomeDisplayPedestalBase)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "GnomeDisplayPedestalBase";
		}
	}
}
