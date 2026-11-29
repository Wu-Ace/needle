using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class SandbagItem : HandheldItem
	{
		private const int FullCharge = 100;

		[SerializeField]
		[Range(1f, 50f)]
		private int drainPerPour = 2;

		[SerializeField]
		[Min(0.05f)]
		private float pourInterval = 0.22f;

		[SerializeField]
		[Min(0.5f)]
		private float pourRange = 4.6f;

		[Tooltip("Optional translucent material cloned for the pour preview ring.")]
		[SerializeField]
		private Material previewMaterialTemplate;

		private readonly NetworkVariable<int> networkCharge = new NetworkVariable<int>(100);

		private float nextOwnerPourTime;

		private LineRenderer previewRing;

		private Material previewRingMaterial;

		private bool previewRingBlocked;

		public int ChargePercent => Mathf.Clamp(networkCharge.Value, 0, 100);

		public override bool RepeatsPrimaryUseWhileHeld => true;

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			if (base.IsServer)
			{
				networkCharge.Value = 100;
			}
		}

		public override bool TryPrimaryUseOwner(HandheldItemController holder)
		{
			if (holder == null || !holder.IsOwner || !IsHeldBy(holder.OwnerClientId, base.PickupHand))
			{
				return false;
			}
			if (Time.unscaledTime < nextOwnerPourTime)
			{
				return true;
			}
			nextOwnerPourTime = Time.unscaledTime + pourInterval;
			if (networkCharge.Value <= 0)
			{
				holder.ShowOwnerFeedback("The sandbag is empty");
				return true;
			}
			PhysicsPlayerController component = holder.GetComponent<PhysicsPlayerController>();
			Camera camera = ((component != null) ? component.ViewCamera : null);
			if (camera == null)
			{
				return true;
			}
			if (!Physics.Raycast(camera.transform.position, camera.transform.forward, out var hitInfo, pourRange, -1, QueryTriggerInteraction.Ignore) || hitInfo.normal.y < 0.45f || hitInfo.collider.transform.IsChildOf(holder.transform))
			{
				holder.ShowOwnerFeedback("Aim at open ground to pour");
				return true;
			}
			if (TerrainSandService.IsPourBlocked(hitInfo.point))
			{
				holder.ShowOwnerFeedback("Sand cannot go under the van, the crane or the tower");
				return true;
			}
			PourServerRpc(new NetworkObjectReference(holder.NetworkObject), hitInfo.point);
			return true;
		}

		public override string GetContextPromptOwner(HandheldItemController holder)
		{
			if (holder != null && IsHeldBy(holder.OwnerClientId, base.PickupHand))
			{
				if (networkCharge.Value <= 0)
				{
					return "RIGHT CLICK  Drop    The sandbag is empty";
				}
				return $"HOLD LEFT CLICK  Pour sand    RIGHT CLICK  Drop    {ChargePercent}% sand left";
			}
			return base.GetContextPromptOwner(holder);
		}

		protected override void UpdateItemPresentation()
		{
			base.UpdateItemPresentation();
			if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
			{
				HandheldItemController handheldItemController = FindLocalHolder();
				Vector3 point = default;
				bool flag = handheldItemController != null && IsHeldBy(handheldItemController.OwnerClientId, base.PickupHand) && networkCharge.Value > 0 && TryGetOwnerPourPoint(handheldItemController, out point);
				bool blocked = flag && TerrainSandService.IsPourBlocked(point);
				UpdatePreviewRing(flag, point, blocked);
			}
		}

		private HandheldItemController FindLocalHolder()
		{
			NetworkObject networkObject = ((base.NetworkManager != null && base.NetworkManager.LocalClient != null) ? base.NetworkManager.LocalClient.PlayerObject : null);
			if (!(networkObject != null))
			{
				return null;
			}
			return networkObject.GetComponent<HandheldItemController>();
		}

		public override void OnDestroy()
		{
			if (previewRingMaterial != null)
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(previewRingMaterial);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(previewRingMaterial);
				}
			}
			base.OnDestroy();
		}

		private bool TryGetOwnerPourPoint(HandheldItemController holder, out Vector3 point)
		{
			point = default;
			PhysicsPlayerController component = holder.GetComponent<PhysicsPlayerController>();
			Camera camera = ((component != null) ? component.ViewCamera : null);
			if (camera == null)
			{
				return false;
			}
			if (!Physics.Raycast(camera.transform.position, camera.transform.forward, out var hitInfo, pourRange, -1, QueryTriggerInteraction.Ignore) || hitInfo.normal.y < 0.45f || hitInfo.collider.transform.IsChildOf(holder.transform) || hitInfo.collider.transform.IsChildOf(base.transform))
			{
				return false;
			}
			point = hitInfo.point;
			return true;
		}

		private void UpdatePreviewRing(bool visible, Vector3 point, bool blocked)
		{
			if (previewRing == null)
			{
				if (!visible)
				{
					return;
				}
				GameObject gameObject = new GameObject("Sand Pour Preview Ring");
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				previewRing = gameObject.AddComponent<LineRenderer>();
				previewRing.loop = true;
				previewRing.useWorldSpace = true;
				previewRing.positionCount = 48;
				previewRing.startWidth = 0.09f;
				previewRing.endWidth = 0.09f;
				previewRing.shadowCastingMode = ShadowCastingMode.Off;
				previewRing.receiveShadows = false;
				previewRingMaterial = ((previewMaterialTemplate != null) ? new Material(previewMaterialTemplate) : new Material(Shader.Find("Sprites/Default")));
				previewRingMaterial.hideFlags = HideFlags.HideAndDontSave;
				previewRingBlocked = !blocked;
				previewRing.sharedMaterial = previewRingMaterial;
			}
			if (blocked != previewRingBlocked)
			{
				previewRingBlocked = blocked;
				Color color = (blocked ? new Color(0.9f, 0.16f, 0.12f, 0.55f) : new Color(0.96f, 0.84f, 0.45f, 0.55f));
				if (previewRingMaterial.HasProperty("_BaseColor"))
				{
					previewRingMaterial.SetColor("_BaseColor", color);
				}
				if (previewRingMaterial.HasProperty("_Color"))
				{
					previewRingMaterial.color = color;
				}
			}
			if (previewRing.gameObject.activeSelf != visible)
			{
				previewRing.gameObject.SetActive(visible);
			}
			if (visible)
			{
				for (int i = 0; i < 48; i++)
				{
					float f = (float)i / 48f * MathF.PI * 2f;
					Vector3 vector = point + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * 2.4f;
					vector.y = (TerrainSandService.TryGetTerrainHeight(vector, out var height) ? (height + 0.06f) : (point.y + 0.06f));
					previewRing.SetPosition(i, vector);
				}
			}
		}

		[ServerRpc(RequireOwnership = false)]
		private void PourServerRpc(NetworkObjectReference holderReference, Vector3 point)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				ServerRpcParams serverRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendServerRpc(1797884204u, serverRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in holderReference, default(FastBufferWriter.ForNetworkSerializable));
				bufferWriter.WriteValueSafe(in point);
				__endSendServerRpc(ref bufferWriter, 1797884204u, serverRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute || (!networkManager.IsServer && !networkManager.IsHost))
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			if (networkCharge.Value > 0 && holderReference.TryGet(out var networkObject) && IsHeldBy(networkObject.OwnerClientId, base.PickupHand) && IsFinite(point) && !(Vector3.Distance(point, base.transform.position) > pourRange + 4f))
			{
				TerrainSandService instance = TerrainSandService.Instance;
				if (!(instance == null) && instance.RecordPourServer(point))
				{
					networkCharge.Value = Mathf.Max(0, networkCharge.Value - drainPerPour);
				}
			}
		}

		private static bool IsFinite(Vector3 value)
		{
			if (!float.IsNaN(value.x) && !float.IsInfinity(value.x) && !float.IsNaN(value.y) && !float.IsInfinity(value.y) && !float.IsNaN(value.z))
			{
				return !float.IsInfinity(value.z);
			}
			return false;
		}

		protected override void __initializeVariables()
		{
			if (networkCharge == null)
			{
				throw new Exception("SandbagItem.networkCharge cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkCharge.Initialize(this);
			__nameNetworkVariable(networkCharge, "networkCharge");
			NetworkVariableFields.Add(networkCharge);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(1797884204u, __rpc_handler_1797884204, "PourServerRpc", RpcInvokePermission.Everyone);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_1797884204(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				reader.ReadValueSafe(out Vector3 value2);
				((SandbagItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((SandbagItem)target).PourServerRpc(value, value2);
				((SandbagItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "SandbagItem";
		}
	}
}
