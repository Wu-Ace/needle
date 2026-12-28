using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(PhysicsPlayerController))]
	public sealed class HandheldItemController : NetworkBehaviour
	{
		private uint pickupAnticipationSequence;

		private uint dropAnticipationSequence;

		private static readonly HandSide[] BothHands = new HandSide[2]
		{
			HandSide.Left,
			HandSide.Right
		};

		[Header("References")]
		[SerializeField]
		private PhysicsPlayerController player;

		[SerializeField]
		private TwoHandGrabController hands;

		[SerializeField]
		private HumanCraneController humanCrane;

		[Header("Pickup targeting")]
		[SerializeField]
		[Min(0.5f)]
		private float maximumPickupDistance = 3.6f;

		[SerializeField]
		[Min(0f)]
		private float pickupAimRadius = 0.13f;

		[SerializeField]
		[Min(0f)]
		private float serverDistanceTolerance = 0.75f;

		[SerializeField]
		[Range(1f, 30f)]
		private float serverPlacementAimTolerance = 14f;

		[SerializeField]
		private LayerMask interactionLayers = -1;

		private readonly List<HandheldItem> itemBuffer = new List<HandheldItem>(24);

		private readonly RaycastHit[] pickupTargetHits = new RaycastHit[1024];

		private readonly RaycastHit[] pickupVisibilityHits = new RaycastHit[64];

		private HandheldItem hoveredPickupItem;

		private HandheldItem hoveredWorldItem;

		private HandheldItem pendingLeftDrop;

		private HandheldItem pendingRightDrop;

		private readonly float[] nextDropRetryAt = new float[2];

		private HandheldItem structurePickupTarget;

		private Action structureTapAction;

		private GameBindingAction structurePickupBinding = GameBindingAction.Interact;

		private float structurePickupHeld;

		private int structurePickupHeldFrame = -1;

		internal const float StructurePickupMaximumFrameSeconds = 1f / 30f;

		internal const float StructurePickupHoldSeconds = 0.5f;

		private HandheldItem lastUnpickableReported;

		public string ContextPrompt
		{
			get
			{
				if (SearchPileModes.ActiveMode == SearchPileMode.NeedleInHay && hoveredPickupItem is PigNpcItem)
				{
					HayPiecePickup hayPiecePickup = (GetHeldItem(HandSide.Right) as HayPiecePickup) ?? (GetHeldItem(HandSide.Left) as HayPiecePickup);
					if ((object)hayPiecePickup != null && !hayPiecePickup.IsNeedle && !hayPiecePickup.IsRare)
					{
						return "E  Feed pig";
					}
				}
                if (hoveredPickupItem is PigNpcItem { IsChestCarryPig: true })
                    return GameLocalization.CurrentCode.StartsWith("zh") ? "E  扛起小猪" : "E  Carry pig";
				if (hoveredPickupItem is PlungerFindItemBase { IsAttached: not false } plungerFindItemBase)
				{
					return plungerFindItemBase.GetContextPromptOwner(this);
				}
				HandheldItem handheldItem = GetHeldItem(HandSide.Right) ?? GetHeldItem(HandSide.Left);
				if (handheldItem != null)
				{
					return handheldItem.GetContextPromptOwner(this);
				}
				if (hoveredWorldItem != null && hoveredWorldItem.AllowsWorldInteract)
				{
					return hoveredWorldItem.GetContextPromptOwner(this);
				}
				if (hoveredPickupItem != null && hoveredPickupItem.IsWorldPickup)
				{
					if (hoveredPickupItem is HayPiecePickup { UsesChargedThrowInput: false })
					{
						return string.Empty;
					}
					if (hoveredPickupItem is HayBucket hayBucket)
					{
						return "E  Pick up    " + EconomyDisplay.HayText("Hay: {0}", hayBucket.ContainedHayPieces);
					}
					return "E  Pick up";
				}
				return string.Empty;
			}
		}

		public HandheldItem HoveredPickupItem
		{
			get
			{
				if (!(hoveredPickupItem != null) || !hoveredPickupItem.IsWorldPickup)
				{
					return null;
				}
				return hoveredPickupItem;
			}
		}

		public HandheldItem HoveredWorldItem
		{
			get
			{
				if (!(hoveredWorldItem != null) || !hoveredWorldItem.AllowsWorldInteract)
				{
					return null;
				}
				return hoveredWorldItem;
			}
		}

		public bool HasAnyHeldItem
		{
			get
			{
				if (!(GetHeldItem(HandSide.Left) != null))
				{
					return GetHeldItem(HandSide.Right) != null;
				}
				return true;
			}
		}

		public bool HasAnyHeldItemServer
		{
			get
			{
				if (base.IsServer)
				{
					return HasAnyHeldItem;
				}
				return false;
			}
		}

		public static float StructurePickupProgress { get; private set; }

		public bool HasPresentedHandItem(HandSide hand)
		{
			Pose pose;
			Vector3 grip;
			Quaternion wrist;
			bool itemLocalWrist;
			if (!(GetHeldItem(hand) != null))
			{
				return TryGetPredictedHayPose(hand, firstPerson: true, out pose, out grip, out wrist, out itemLocalWrist);
			}
			return true;
		}

		public int PresentedHandItemToken(HandSide hand)
		{
			HandheldItem heldItem = GetHeldItem(hand);
			if (heldItem is HayPiecePickup)
			{
				if (hand != HandSide.Left)
				{
					return -2147483646;
				}
				return -2147483647;
			}
			if (heldItem != null)
			{
				return heldItem.GetInstanceID();
			}
			if (!TryGetPredictedHayPose(hand, firstPerson: true, out var _, out var _, out var _, out var _))
			{
				return 0;
			}
			if (hand != HandSide.Left)
			{
				return -2147483646;
			}
			return -2147483647;
		}

		private bool TryGetPredictedHayPose(HandSide hand, bool firstPerson, out Pose pose, out Vector3 grip, out Quaternion wrist, out bool itemLocalWrist)
		{
			pose = default;
			grip = default;
			wrist = Quaternion.identity;
			itemLocalWrist = false;
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if (base.IsOwner && activeLocalDirector != null)
			{
				return activeLocalDirector.TryGetOwnerLocalHandPresentation(base.OwnerClientId, hand, firstPerson, out pose, out grip, out wrist, out itemLocalWrist);
			}
			return false;
		}

		private void RequestPickupOwner(HandheldItem item, HandSide hand)
		{
			if (item == null || item.NetworkObject == null || !item.NetworkObject.IsSpawned || !base.IsSpawned || !base.IsOwner || player == null || player.ViewCamera == null)
			{
				return;
			}
			if (!HaystackDirector.InventoryPickupHasRoomOwner(item))
			{
				GameplayEventSfx.PlayUiDenied();
				return;
			}
			if (item is HayInventoryWorldItem item2)
			{
				HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
				if ((object)activeLocalDirector != null && activeLocalDirector.RefuseRoyaleUseOwner(item2))
				{
					return;
				}
			}
			uint num = ++pickupAnticipationSequence;
			if (!(item is HayPiecePickup { IsFallenChunk: not false }))
			{
				item.AnticipatePickupOwner(this, hand, num);
				HaystackDirector.BeginOwnerPickupPresentation(item, num);
			}
			RequestPickupServerRpc(hand, new NetworkObjectReference(item.NetworkObject), player.ViewCamera.transform.forward, num);
		}

		[ClientRpc]
		private void ResolvePickupAnticipationClientRpc(NetworkObjectReference itemReference, uint sequence, bool accepted, bool stowed)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(2246693100u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in itemReference, default(FastBufferWriter.ForNetworkSerializable));
				BytePacker.WriteValueBitPacked(bufferWriter, sequence);
				bufferWriter.WriteValueSafe(in accepted, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in stowed, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 2246693100u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute || (!networkManager.IsClient && !networkManager.IsHost))
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			if (base.IsOwner)
			{
				HaystackDirector.ResolveOwnerInventoryPickup(sequence, accepted);
				if (itemReference.TryGet(out var networkObject) && !(networkObject == null) && networkObject.TryGetComponent<HandheldItem>(out var component) && (!accepted || (stowed && !HaystackDirector.PickupNeedsInventorySlot(component))))
				{
					component.RejectPickupAnticipation(sequence);
				}
			}
		}

		private void RequestDropOwner(HandSide hand)
		{
			if (base.IsSpawned && base.IsOwner)
			{
				HandheldItem heldItem = GetHeldItem(hand);
				if (!(heldItem == null) && !(heldItem.NetworkObject == null) && heldItem.NetworkObject.IsSpawned)
				{
					uint num = ++dropAnticipationSequence;
					heldItem.AnticipateDropOwner(this, hand, num);
					RequestDropServerRpc(hand, new NetworkObjectReference(heldItem.NetworkObject), num);
				}
			}
		}

		[ClientRpc]
		private void ResolveDropAnticipationClientRpc(NetworkObjectReference itemReference, uint sequence, bool accepted)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(3981708876u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in itemReference, default(FastBufferWriter.ForNetworkSerializable));
				BytePacker.WriteValueBitPacked(bufferWriter, sequence);
				bufferWriter.WriteValueSafe(in accepted, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 3981708876u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (base.IsOwner && itemReference.TryGet(out var networkObject) && !(networkObject == null) && networkObject.TryGetComponent<HandheldItem>(out var component))
				{
					component.ResolveDropAnticipationOwner(sequence, accepted);
				}
			}
		}

		public bool TryGetHoveredPickup(out string displayName, out HandSide pickupHand)
		{
			if (hoveredPickupItem != null && hoveredPickupItem.IsWorldPickup)
			{
				displayName = hoveredPickupItem.DisplayName;
				pickupHand = hoveredPickupItem.PickupHand;
				return true;
			}
			displayName = string.Empty;
			pickupHand = HandSide.Right;
			return false;
		}

		public bool TryGetHoveredWorldItemName(out string displayName)
		{
			if (hoveredWorldItem != null && hoveredWorldItem.AllowsWorldInteract)
			{
				displayName = hoveredWorldItem.DisplayName;
				return true;
			}
			displayName = string.Empty;
			return false;
		}

		private void Reset()
		{
			player = GetComponent<PhysicsPlayerController>();
			hands = GetComponent<TwoHandGrabController>();
			humanCrane = GetComponent<HumanCraneController>();
		}

		private void Awake()
		{
			EnsureReferences();
		}

		private void OnValidate()
		{
			maximumPickupDistance = Mathf.Max(0.5f, maximumPickupDistance);
			pickupAimRadius = Mathf.Max(0f, pickupAimRadius);
			serverDistanceTolerance = Mathf.Max(0f, serverDistanceTolerance);
			serverPlacementAimTolerance = Mathf.Clamp(serverPlacementAimTolerance, 1f, 30f);
			EnsureReferences();
		}

		public override void OnNetworkDespawn()
		{
			if (base.IsOwner)
			{
				CancelPhysicalChargedThrowPresentationOwner();
				structurePickupTarget = null;
				StructurePickupProgress = 0f;
			}
			if (base.IsServer)
			{
				bool restoreSpawnPose = base.NetworkManager != null && base.NetworkManager.IsListening && base.NetworkManager.ConnectedClients.ContainsKey(base.OwnerClientId);
				ForceReleaseAllServer(restoreSpawnPose);
			}
			hoveredPickupItem = null;
			hoveredWorldItem = null;
			pendingLeftDrop = null;
			pendingRightDrop = null;
			base.OnNetworkDespawn();
		}

		public bool TryDropChargedThrowableOwner()
		{
			if (!base.IsSpawned || !base.IsOwner || player == null || !player.AcceptGameplayInput)
			{
				return false;
			}
			HandheldItem handheldItem = GetHeldItem(HandSide.Right) ?? GetHeldItem(HandSide.Left);
			if (handheldItem == null || !handheldItem.UsesChargedThrowInput)
			{
				handheldItem = GetHeldItem(HandSide.Left);
			}
			if (handheldItem == null || !handheldItem.UsesChargedThrowInput)
			{
				return false;
			}
			handheldItem.CancelChargedThrowPresentationOwner(this);
			RequestDropOwner(handheldItem.HoldingHand);
			return true;
		}

		internal void BeginStructurePickupHold(HandheldItem target, Action tapAction = null, GameBindingAction binding = GameBindingAction.Interact)
		{
			structurePickupTarget = target;
			structureTapAction = tapAction;
			structurePickupBinding = binding;
			StructurePickupProgress = 0f;
			structurePickupHeld = 0f;
			structurePickupHeldFrame = Time.frameCount;
		}

		internal static float AccumulateStructureHold(float held, float frameSeconds)
		{
			return held + Mathf.Clamp(frameSeconds, 0f, 1f / 30f);
		}

		public static bool RequiresStructurePickupHold(HandheldItem item)
		{
			if (item is HayInventoryWorldItem hayInventoryWorldItem)
			{
				return HaystackBalance.IsConstructedWorldObject(hayInventoryWorldItem.Tool, hayInventoryWorldItem.ToolActive);
			}
			return false;
		}

		private void UpdateStructurePickupHold()
		{
			if (structurePickupTarget == null)
			{
				StructurePickupProgress = 0f;
				structureTapAction = null;
				return;
			}
			Keyboard current = Keyboard.current;
			bool flag = ((LocalPauseSettingsService.Instance != null) ? LocalPauseSettingsService.Instance.IsBindingPressed(structurePickupBinding) : (((structurePickupBinding != GameBindingAction.Configure) ? current?.eKey : current?.fKey)?.isPressed ?? false));
			bool flag2 = hoveredPickupItem == structurePickupTarget && player.AcceptGameplayInput && structurePickupTarget.IsWorldPickup;
			if (!flag || !flag2)
			{
				bool flag3 = flag2 && !flag && structurePickupHeld >= 0.5f;
				HandheldItem handheldItem = structurePickupTarget;
				Action action = ((flag2 && !flag && !flag3) ? structureTapAction : null);
				structurePickupTarget = null;
				structureTapAction = null;
				StructurePickupProgress = 0f;
				if (flag3)
				{
					RequestPickupOwner(handheldItem, handheldItem.PickupHand);
				}
				else
				{
					action?.Invoke();
				}
				return;
			}
			if (structurePickupHeldFrame != Time.frameCount)
			{
				structurePickupHeldFrame = Time.frameCount;
				structurePickupHeld = AccumulateStructureHold(structurePickupHeld, Time.unscaledDeltaTime);
			}
			StructurePickupProgress = Mathf.Clamp01(structurePickupHeld / 0.5f);
			if (!(StructurePickupProgress < 1f))
			{
				HandheldItem handheldItem2 = structurePickupTarget;
				structurePickupTarget = null;
				structureTapAction = null;
				StructurePickupProgress = 0f;
				RequestPickupOwner(handheldItem2, handheldItem2.PickupHand);
			}
		}

		public void UpdateOwnerTargeting()
		{
			if (!base.IsSpawned || !base.IsOwner || player == null || player.ViewCamera == null || !player.AcceptGameplayInput)
			{
				hoveredPickupItem = null;
				hoveredWorldItem = null;
				structurePickupTarget = null;
				StructurePickupProgress = 0f;
			}
			else
			{
				HandheldItem handheldItem = FindFirstVisibleItem();
				if (handheldItem is HayInventoryWorldItem installed && HaystackDirector.ActiveLocalDirector is HaystackDirector farm && farm.IsFixedFarmMachine(installed.DropId))
				{
					hoveredPickupItem = null;
					hoveredWorldItem = null;
					UpdateStructurePickupHold();
					return;
				}
				if (handheldItem == null && !HasAnyHeldItem)
					handheldItem = PigNpcItem.FindNearbyChestCarryPig(transform.position);
				hoveredPickupItem = ((handheldItem != null && handheldItem.IsWorldPickup) ? handheldItem : null);
				hoveredWorldItem = ((handheldItem != null && handheldItem.AllowsWorldInteract) ? handheldItem : null);
				ReportUnpickableFindOwner(handheldItem);
				UpdateStructurePickupHold();
			}
		}

		private void ReportUnpickableFindOwner(HandheldItem hit)
		{
			if (hit is BuriedFindItem { IsWorldPickup: false } buriedFindItem)
			{
				if ((object)lastUnpickableReported != buriedFindItem)
				{
					lastUnpickableReported = buriedFindItem;
					string text = (buriedFindItem.InventoryStowed ? "already stowed in a hotbar" : ((!buriedFindItem.IsAvailableAsHandheld) ? "not available as handheld" : ((buriedFindItem.Mode != HandheldItemMode.World) ? ("mode is " + buriedFindItem.Mode) : "a pickup is already anticipated")));
					Debug.LogWarning("[PickupDiagnostic] " + buriedFindItem.DisplayName + " (" + buriedFindItem.FindType.ToString() + ") is not pickable: " + text + " | mode=" + buriedFindItem.Mode.ToString() + " stowed=" + buriedFindItem.InventoryStowed + " available=" + buriedFindItem.IsAvailableAsHandheld + " findId=" + buriedFindItem.FindId + " worldPickup=" + buriedFindItem.IsWorldPickup);
				}
			}
			else
			{
				lastUnpickableReported = null;
			}
		}

		public void ProcessOwnerHandInput(bool leftPressed, bool leftReleased, bool leftHeld, bool rightPressed, bool rightReleased, bool rightHeld, out bool consumeLeft, out bool consumeRight)
		{
			consumeLeft = false;
			consumeRight = false;
			if (!base.IsOwner || player == null || !player.AcceptGameplayInput)
			{
				return;
			}
			HandheldItem heldItem = GetHeldItem(HandSide.Left);
			HandheldItem heldItem2 = GetHeldItem(HandSide.Right);
			HandheldItem handheldItem = ((heldItem2 != null && heldItem2.UsesChargedThrowInput) ? heldItem2 : ((heldItem != null && heldItem.UsesChargedThrowInput) ? heldItem : null));
			RadioItem radioItem = (heldItem2 as RadioItem) ?? (heldItem as RadioItem);
			if (RadioItem.IsHeldRadioOwner(player))
			{
				if (leftPressed)
				{
					RadioItem.TryToggleHeldRadioOwner(player);
				}
				if (rightPressed)
				{
					RadioItem.TryCycleHeldRadioOwner(player);
				}
				if (leftPressed | leftReleased | leftHeld)
				{
					consumeLeft = true;
				}
				if (rightPressed | rightReleased | rightHeld)
				{
					consumeRight = true;
				}
				return;
			}
			if (heldItem != null && (leftPressed | leftReleased))
			{
				consumeLeft = true;
			}
			if (heldItem2 != null && (rightPressed | rightReleased))
			{
				consumeRight = true;
			}
			ReconcileHeldButton(HandSide.Left, (handheldItem != null || radioItem != null) ? null : ((heldItem != null && heldItem.HoldingHand == HandSide.Left) ? heldItem : null), leftPressed, leftHeld, ref pendingLeftDrop);
			ReconcileHeldButton(HandSide.Right, (handheldItem != null || radioItem != null) ? null : ((heldItem2 != null && heldItem2.HoldingHand == HandSide.Right) ? heldItem2 : null), rightPressed, rightHeld, ref pendingRightDrop);
			if (handheldItem != null)
			{
				if (leftPressed | leftReleased | leftHeld)
				{
					consumeLeft = true;
				}
				if (rightPressed)
				{
					handheldItem.BeginChargedThrowOwner(this);
				}
				if (rightReleased)
				{
					handheldItem.ReleaseChargedThrowOwner(this);
				}
				if (!rightHeld)
				{
					handheldItem.CancelChargedThrowPresentationOwner(this);
				}
				if (rightPressed | rightReleased | rightHeld)
				{
					consumeRight = true;
				}
			}
			else if (radioItem != null)
			{
				if (rightPressed)
				{
					radioItem.TryCycleTrackOwner(this);
				}
				if (rightPressed | rightReleased | rightHeld)
				{
					consumeRight = true;
				}
			}
			if ((leftPressed || rightPressed) && (RecoveryHayBlower.TryHit(player) || RecoveryHayCourier.TryHit(player, leftPressed ? HandSide.Left : HandSide.Right)))
			{
				consumeLeft |= leftPressed;
				consumeRight |= rightPressed;
				return;
			}
			if (TryUseHeldItemWith(HandSide.Left, leftPressed, leftHeld, heldItem, heldItem2))
			{
				consumeLeft = true;
			}
			if (TryUseHeldItemWith(HandSide.Right, rightPressed, rightHeld, heldItem, heldItem2))
			{
				consumeRight = true;
			}
			if (leftPressed && hoveredWorldItem is RadioItem { AcceptsWorldButtons: not false } radioItem2)
			{
				consumeLeft = true;
				radioItem2.TryToggleWorldPowerOwner(this);
			}
			else if (rightPressed && hoveredWorldItem is RadioItem { AcceptsWorldButtons: not false } radioItem3)
			{
				consumeRight = true;
				radioItem3.TryCycleWorldTrackOwner(this);
			}
			else
			{
				if (!(hoveredPickupItem is HayPiecePickup { IsWorldPickup: not false } hayPiecePickup))
				{
					return;
				}
				HandSide handSide;
				if (leftPressed && !consumeLeft && hands != null && hands.IsOwnerOrdinaryHandFree(HandSide.Left) && GetHeldItem(HandSide.Left) == null)
				{
					handSide = HandSide.Left;
				}
				else
				{
					if (!rightPressed || consumeRight || !(hands != null) || !hands.IsOwnerOrdinaryHandFree(HandSide.Right) || !(GetHeldItem(HandSide.Right) == null))
					{
						return;
					}
					handSide = HandSide.Right;
				}
				if (handSide == HandSide.Left)
				{
					consumeLeft = true;
				}
				else
				{
					consumeRight = true;
				}
				RequestPickupOwner(hayPiecePickup, handSide);
			}
		}

		private void ReconcileHeldButton(HandSide hand, HandheldItem item, bool buttonPressed, bool buttonHeld, ref HandheldItem pendingDrop)
		{
			if (item == null)
			{
				pendingDrop = null;
			}
			else if (!item.UsesHoldToCarryInput)
			{
				if (!buttonPressed || item.IsDropLockedForOwner)
				{
					pendingDrop = null;
				}
				else if (pendingDrop != item || Time.unscaledTime >= nextDropRetryAt[(uint)hand])
				{
					pendingDrop = item;
					nextDropRetryAt[(uint)hand] = Time.unscaledTime + 0.5f;
					RequestDropOwner(hand);
				}
			}
			else if (buttonHeld || item.IsDropLockedForOwner)
			{
				pendingDrop = null;
			}
			else if (pendingDrop != item || Time.unscaledTime >= nextDropRetryAt[(uint)hand])
			{
				pendingDrop = item;
				nextDropRetryAt[(uint)hand] = Time.unscaledTime + 0.5f;
				RequestDropOwner(hand);
			}
		}

		public bool TryHandleInteractOwner()
		{
			if (!base.IsOwner || player == null || !player.AcceptGameplayInput)
			{
				return false;
			}
			var farm = HaystackDirector.ActiveLocalDirector;
            if (farm && farm.TryFarmSaleOwner(player)) return true;
            if (hoveredPickupItem && hoveredPickupItem == RecoveryStarterShredder.Seller && farm && farm.FarmTasksActive) return true;
            if (TryHandlePriorityNeedleInteractOwner())
			{
				return true;
			}
			if (hoveredPickupItem is PlungerFindItemBase { IsAttached: not false } plungerFindItemBase)
			{
				return plungerFindItemBase.TryInteractOwner(this);
			}
			if (hoveredPickupItem is WrappedPackageFindItemBase { CanOpenWhileDropped: not false } wrappedPackageFindItemBase)
			{
				return wrappedPackageFindItemBase.TryInteractOwner(this);
			}
			if (hoveredPickupItem != null && hoveredPickupItem.IsWorldPickup && !(hoveredPickupItem is HayPiecePickup { UsesChargedThrowInput: false }))
			{
				if (!(hoveredPickupItem is BuriedFindItem) && !CanOwnerReserveHandsFor(hoveredPickupItem))
				{
					ShowOwnerFeedback("Free the required hand first");
					return true;
				}
				if (RequiresStructurePickupHold(hoveredPickupItem))
				{
					BeginStructurePickupHold(hoveredPickupItem);
					return true;
				}
				RequestPickupOwner(hoveredPickupItem, hoveredPickupItem.PickupHand);
				return true;
			}
			HandheldItem heldItem = GetHeldItem(HandSide.Right);
			if (TryInteractWithGenericCue(heldItem))
			{
				return true;
			}
			HandheldItem heldItem2 = GetHeldItem(HandSide.Left);
			if (heldItem2 != heldItem && TryInteractWithGenericCue(heldItem2))
			{
				return true;
			}
			return TryInteractWithGenericCue(hoveredWorldItem);
		}

		public bool TryHandlePriorityNeedleInteractOwner()
		{
			if (!base.IsOwner || player == null || player.ViewCamera == null || !player.AcceptGameplayInput)
			{
				return false;
			}
			HayPiecePickup hayPiecePickup = hoveredPickupItem as HayPiecePickup;
			if ((object)hayPiecePickup == null || !hayPiecePickup.IsNeedle || !hayPiecePickup.IsWorldPickup)
			{
				hayPiecePickup = FindFirstVisibleItem() as HayPiecePickup;
				if (hayPiecePickup == null || !hayPiecePickup.IsNeedle || !hayPiecePickup.IsWorldPickup)
				{
					return false;
				}
				hoveredPickupItem = hayPiecePickup;
				hoveredWorldItem = (hayPiecePickup.AllowsWorldInteract ? hayPiecePickup : null);
			}
			HandSide handSide = hayPiecePickup.PickupHand;
			if (hands != null && (!hands.IsOwnerOrdinaryHandFree(handSide) || GetHeldItem(handSide) != null))
			{
				handSide = ((handSide != HandSide.Right) ? HandSide.Right : HandSide.Left);
			}
			RequestPickupOwner(hayPiecePickup, handSide);
			return true;
		}

		private bool TryInteractWithGenericCue(HandheldItem item)
		{
			if (item == null || !item.TryInteractOwner(this))
			{
				return false;
			}
			if (item is RadioItem || item is GardenGnomeFindItemBase || item is WrappedPackageFindItemBase)
			{
				return true;
			}
			GameplayEventSfx.PlayAttached(GameplaySfxEvent.Interact, item.transform, 1f, 0.46f);
			return true;
		}

		public bool TryGetOwnerHandVisualTarget(HandSide hand, out Vector3 worldPoint)
		{
			HandheldItem handheldItem = (base.IsOwner ? GetHeldItem(hand) : null);
			Pose pose;
			Quaternion wrist;
			bool itemLocalWrist;
			if (handheldItem == null)
			{
				return TryGetPredictedHayPose(hand, firstPerson: true, out pose, out worldPoint, out wrist, out itemLocalWrist);
			}
			worldPoint = handheldItem.GetHeldGripWorldPoint(this, hand, authoritativeServerPose: false);
			return IsFinite(worldPoint);
		}

		internal bool TryGetOwnerHeldItemPoseRoot(out Transform poseRoot)
		{
			poseRoot = null;
			if (!base.IsOwner)
			{
				return false;
			}
			FirstPersonArmsRig component = GetComponent<FirstPersonArmsRig>();
			if (component != null)
			{
				return component.TryGetHeldItemPoseRoot(out poseRoot);
			}
			return false;
		}

		public bool TryGetHandVisualTarget(HandSide hand, out Vector3 worldPoint)
		{
			return TryGetHandVisualTarget(hand, base.IsOwner, out worldPoint);
		}

		public bool TryGetHandVisualTarget(HandSide hand, bool firstPerson, out Vector3 worldPoint)
		{
			HandheldItem heldItem = GetHeldItem(hand);
			Pose pose;
			Quaternion wrist;
			bool itemLocalWrist;
			if (heldItem == null)
			{
				return TryGetPredictedHayPose(hand, firstPerson, out pose, out worldPoint, out wrist, out itemLocalWrist);
			}
			worldPoint = ((firstPerson && base.IsOwner) ? heldItem.GetHeldGripWorldPoint(this, hand, authoritativeServerPose: false) : heldItem.GetReplicatedGripWorldPoint(hand));
			return IsFinite(worldPoint);
		}

		public bool TryGetHeldItemPresentationFrame(HandSide hand, bool firstPerson, out Quaternion frame)
		{
			HandheldItem heldItem = GetHeldItem(hand);
			if (heldItem == null)
			{
				bool flag = TryGetPredictedHayPose(hand, firstPerson, out var pose, out var _, out var _, out var _);
				frame = (flag ? pose.rotation : Quaternion.identity);
				return flag;
			}
			if (heldItem.TryGetHeldPresentationFrame(this, firstPerson, out frame))
			{
				return IsFinite(frame);
			}
			return false;
		}

		public bool TryGetHeldItemWristOffset(HandSide hand, out Quaternion localOffset)
		{
			return TryGetHeldItemWristOffset(hand, firstPerson: false, out localOffset);
		}

		public bool TryGetHeldItemWristOffset(HandSide hand, bool firstPerson, out Quaternion localOffset)
		{
			bool usesItemLocalOrientation;
			return TryGetHeldItemWristOffset(hand, firstPerson, out localOffset, out usesItemLocalOrientation);
		}

		public bool TryGetHeldItemWristOffset(HandSide hand, bool firstPerson, out Quaternion localOffset, out bool usesItemLocalOrientation)
		{
			HandheldItem heldItem = GetHeldItem(hand);
			Pose pose;
			Vector3 grip;
			if (heldItem == null)
			{
				return TryGetPredictedHayPose(hand, firstPerson, out pose, out grip, out localOffset, out usesItemLocalOrientation);
			}
			localOffset = heldItem.GetHeldWristOffset(hand, firstPerson);
			usesItemLocalOrientation = heldItem.HeldWristUsesItemLocalOrientation(firstPerson);
			return IsFinite(localOffset);
		}

		public bool TryGetHandGripContact(HandSide hand, out Vector3 point, out Vector3 normal, out Transform itemTransform)
		{
			point = default;
			normal = Vector3.up;
			itemTransform = null;
			if (!base.IsOwner)
			{
				return false;
			}
			HandheldItem heldItem = GetHeldItem(hand);
			if (heldItem == null || !heldItem.TryGetHeldGripWorldNormal(this, hand, out normal))
			{
				return false;
			}
			point = heldItem.GetHeldGripWorldPoint(this, hand, authoritativeServerPose: false);
			itemTransform = heldItem.transform;
			if (IsFinite(point))
			{
				return IsFinite(normal);
			}
			return false;
		}

		public bool IsOwnerHandOccupied(HandSide hand)
		{
			if (base.IsOwner)
			{
				return GetHeldItem(hand) != null;
			}
			return false;
		}

		public bool ShouldSuppressOrdinaryHandTargeting(HandSide hand)
		{
			if (!base.IsOwner)
			{
				return false;
			}
			if (GetHeldItem(hand) != null)
			{
				return true;
			}
			HandheldItem heldItem = GetHeldItem((hand == HandSide.Left) ? HandSide.Right : HandSide.Left);
			if (heldItem != null)
			{
				return heldItem.PrimaryUseHand == hand;
			}
			return false;
		}

		public bool IsServerHandOccupied(HandSide hand)
		{
			if (base.IsServer)
			{
				return GetHeldItem(hand) != null;
			}
			return false;
		}

		internal bool IsServerPrimaryUseHandFree(HandheldItem item)
		{
			if (!base.IsServer || item == null || hands == null || item.PrimaryUseHand == item.HoldingHand || !hands.IsServerOrdinaryHandFree(item.PrimaryUseHand))
			{
				return false;
			}
			HandheldItem heldItem = GetHeldItem(item.PrimaryUseHand);
			if (!(heldItem == null))
			{
				return heldItem == item;
			}
			return true;
		}

		internal bool CanServerReserveHandsFor(HandheldItem item, out string rejection)
		{
			rejection = string.Empty;
			if (!base.IsServer || item == null || hands == null)
			{
				rejection = "Item is not available";
				return false;
			}
			HandSide[] bothHands = BothHands;
			for (int i = 0; i < bothHands.Length; i++)
			{
				HandSide hand = bothHands[i];
				if (item.RequiresHandReservation(hand) && (!hands.IsServerOrdinaryHandFree(hand) || GetHeldItem(hand) != null))
				{
					rejection = (item.OccupiesBothHands ? "Both hands must be free to pick up this item" : ("Your " + hand.ToString().ToLowerInvariant() + " hand is busy"));
					return false;
				}
			}
			return true;
		}

		internal bool BroadcastShowsWorldBody => FarmBroadcastView.LocalView && player && player.CanFrameBroadcast;

        internal bool TryPickUpChestPigOwner()
        {
            if (!IsOwner || !player || !player.AcceptGameplayInput || HasAnyHeldItem) return false;
            var target = hoveredPickupItem as PigNpcItem;
            if (!target && !hoveredPickupItem)
                target = PigNpcItem.FindNearbyChestCarryPig(transform.position);
            if (!target || !target.IsChestCarryPig || !target.IsWorldPickup || !CanOwnerReserveHandsFor(target))
                return false;
            RequestPickupOwner(target, target.PickupHand);
            return true;
        }

        public HandheldItem GetHeldItem(HandSide hand)
		{
			return HandheldItem.FindHeldItem(base.OwnerClientId, hand);
		}

		public bool TryGetViewPose(bool authoritativeServerPose, out Pose pose)
		{
			if (player == null)
			{
				pose = default;
				return false;
			}
			if (authoritativeServerPose)
			{
				pose = new Pose(player.ServerEyePosition, ClampThirdPersonHeldViewRotation(player.ServerViewRotation));
				if (IsFinite(pose.position))
				{
					return IsFinite(pose.rotation);
				}
				return false;
			}
			if (!base.IsOwner || player.ViewCamera == null)
			{
				pose = default;
				return false;
			}
			Transform transform = player.ViewCamera.transform;
			pose = new Pose(transform.position, transform.rotation);
			if (IsFinite(pose.position))
			{
				return IsFinite(pose.rotation);
			}
			return false;
		}

		internal static Quaternion ClampThirdPersonHeldViewRotation(Quaternion viewRotation)
		{
			Vector3 eulerAngles = viewRotation.eulerAngles;
			return Quaternion.Euler(HayHeldPresentationMath.ClampObserverPitch(eulerAngles.x), eulerAngles.y, 0f);
		}

		public void ForceReleaseAllServer(bool restoreSpawnPose)
		{
			if (!base.IsServer)
			{
				return;
			}
			HandheldItem.CopyActiveItems(itemBuffer);
			for (int i = 0; i < itemBuffer.Count; i++)
			{
				HandheldItem handheldItem = itemBuffer[i];
				if (handheldItem != null && handheldItem.IsHeld && handheldItem.HolderClientId == base.OwnerClientId)
				{
					handheldItem.ForceDropServer(restoreSpawnPose);
				}
			}
		}

		public void ReleaseOwnerItemsForInputLoss()
		{
			if (base.IsOwner)
			{
				CancelPhysicalChargedThrowPresentationOwner();
				HandheldItem heldItem = GetHeldItem(HandSide.Left);
				HandheldItem heldItem2 = GetHeldItem(HandSide.Right);
				if (heldItem != null && heldItem.HoldingHand == HandSide.Left)
				{
					RequestDropOwner(HandSide.Left);
				}
				if (heldItem2 != null && heldItem2.HoldingHand == HandSide.Right)
				{
					RequestDropOwner(HandSide.Right);
				}
			}
		}

		public void CancelPhysicalChargedThrowPresentationOwner()
		{
			if (base.IsOwner)
			{
				HandheldItem heldItem = GetHeldItem(HandSide.Right);
				HandheldItem heldItem2 = GetHeldItem(HandSide.Left);
				((heldItem != null && heldItem.UsesChargedThrowInput) ? heldItem : ((heldItem2 != null && heldItem2.UsesChargedThrowInput) ? heldItem2 : null))?.CancelChargedThrowPresentationOwner(this);
			}
		}

		public void CancelPhysicalChargedThrowForEquipmentChangeOwner()
		{
			if (base.IsOwner)
			{
				HandheldItem heldItem = GetHeldItem(HandSide.Right);
				HandheldItem heldItem2 = GetHeldItem(HandSide.Left);
				((heldItem != null && heldItem.UsesChargedThrowInput) ? heldItem : ((heldItem2 != null && heldItem2.UsesChargedThrowInput) ? heldItem2 : null))?.CancelChargedThrowForEquipmentChangeOwner(this);
			}
		}

		internal bool ValidateWorldItemInteractServer(HandheldItem item, float maximumDistance)
		{
			if (base.IsServer && player != null && !player.IsCollapsed && item != null && item.IsSpawned)
			{
				if (!item.IsDeployed)
				{
					return item.IsWorldPickup;
				}
				return true;
			}
			return false;
		}

		internal bool ValidateFloorRayServer(Vector3 requestedPoint, float maximumDistance, float pointTolerance, out RaycastHit floorHit)
		{
			floorHit = default;
			if (!base.IsServer || player == null || !IsFinite(requestedPoint))
			{
				return false;
			}
			Vector3 serverEyePosition = player.ServerEyePosition;
			Vector3 vector = requestedPoint - serverEyePosition;
			float magnitude = vector.magnitude;
			Vector3 vector2 = ((magnitude > 0.0001f) ? (vector / magnitude) : Vector3.zero);
			Vector3 rhs = player.ServerViewRotation * Vector3.forward;
			float num = Mathf.Cos(serverPlacementAimTolerance * (MathF.PI / 180f));
			if (magnitude < 0.05f || magnitude > maximumDistance + serverDistanceTolerance || Vector3.Dot(vector2, rhs) < num || !Physics.Raycast(serverEyePosition, vector2, out floorHit, magnitude + Mathf.Max(0.05f, pointTolerance), interactionLayers, QueryTriggerInteraction.Ignore))
			{
				return false;
			}
			if (Vector3.Distance(floorHit.point, requestedPoint) <= Mathf.Max(0.05f, pointTolerance))
			{
				return HandheldPlacementSurface.AcceptsFloorHit(floorHit.collider, floorHit.normal);
			}
			return false;
		}

		internal void ShowOwnerFeedback(string message, float duration = 2f)
		{
			hands?.ShowInteractionFeedback(message, duration);
		}

		[ServerRpc]
		private void RequestPickupServerRpc(HandSide hand, NetworkObjectReference itemReference, Vector3 proposedViewDirection, uint anticipationSequence)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				if (base.OwnerClientId != networkManager.LocalClientId)
				{
					if (networkManager.LogLevel <= LogLevel.Normal)
					{
						Debug.LogError("Only the owner can invoke a ServerRpc that requires ownership!");
					}
					return;
				}
				ServerRpcParams serverRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendServerRpc(2603616717u, serverRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in hand, default(FastBufferWriter.ForEnums));
				bufferWriter.WriteValueSafe(in itemReference, default(FastBufferWriter.ForNetworkSerializable));
				bufferWriter.WriteValueSafe(in proposedViewDirection);
				BytePacker.WriteValueBitPacked(bufferWriter, anticipationSequence);
				__endSendServerRpc(ref bufferWriter, 2603616717u, serverRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute || (!networkManager.IsServer && !networkManager.IsHost))
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			bool flag = false;
			try
			{
				EnsureReferences();
				if (!itemReference.TryGet(out var networkObject) || networkObject == null || !networkObject.IsSpawned || !networkObject.TryGetComponent<HandheldItem>(out var component))
				{
					SendResult(accepted: false, "Item is no longer available");
					return;
				}
				HaystackDirector haystackDirector = HaystackDirector.ForClient(base.OwnerClientId, server: true);
				bool num = haystackDirector != null && HaystackDirector.PickupNeedsInventorySlot(component);
				bool flag2 = component is HayPiecePickup;
				string rejection = string.Empty;
				if (!num)
				{
					if (flag2 || component.RequiresHandReservation(hand))
					{
						bool num2;
						if (!flag2)
						{
							num2 = !CanServerReserveHandsFor(component, out rejection);
						}
						else
						{
							if (hands == null || !hands.IsServerOrdinaryHandFree(hand))
							{
								goto IL_0224;
							}
							num2 = GetHeldItem(hand) != null;
						}
						if (!num2)
						{
							goto IL_025e;
						}
					}
					goto IL_0224;
				}
				goto IL_025e;
				IL_025e:
				string rejection3;
				if (!ValidatePickupServer(component, proposedViewDirection))
				{
					string message = ((component == null || player == null) ? "That item is no longer available" : ((!component.IsAvailableAsHandheld) ? (component.DisplayName + " cannot be carried right now") : ((component.Mode != HandheldItemMode.World) ? (component.DisplayName + " is not loose in the world") : (component.DisplayName + " is already being picked up"))));
					SendResult(accepted: false, message);
				}
				else if (haystackDirector != null && haystackDirector.RoyaleWaitingToPlay)
				{
					SendResult(accepted: false, "Digging starts when the match begins");
				}
				else if (haystackDirector != null && component is BuriedFindItem item)
				{
					bool flag3 = haystackDirector.TryCollectBuriedFindServer(base.OwnerClientId, item, out var result);
					flag = flag3;
					SendResult(flag3, result);
				}
				else if (haystackDirector != null && component is HayInventoryWorldItem item2)
				{
					bool flag4 = haystackDirector.TryCollectWorldToolServer(base.OwnerClientId, item2, out var result2);
					flag = flag4;
					SendResult(flag4, result2);
				}
				else if (haystackDirector != null && component is HayBucket bucket)
				{
					bool flag5 = haystackDirector.TryCollectBucketServer(base.OwnerClientId, bucket, out var result3);
					flag = flag5;
					SendResult(flag5, result3);
				}
				else if (haystackDirector != null && component is RadioItem radio)
				{
					bool flag6 = haystackDirector.TryCollectRadioServer(base.OwnerClientId, radio, out var result4);
					flag = flag6;
					SendResult(flag6, result4);
				}
				else if (component is HayPiecePickup hayPiecePickup)
				{
					string rejection2;
					if (hayPiecePickup.IsFallenChunk)
					{
						string result5 = "No hay remains in that patch";
						bool flag7 = haystackDirector != null && haystackDirector.TryGrabFromFallenChunkServer(base.OwnerClientId, hand, hayPiecePickup, out result5);
						flag = flag7 && hayPiecePickup.IsHeld;
						SendResult(flag7, result5);
					}
					else if (hayPiecePickup.IsNeedle && haystackDirector != null)
					{
						bool flag8 = haystackDirector.TryCollectNeedleServer(base.OwnerClientId, hayPiecePickup, out var result6, hand);
						flag = flag8;
						SendResult(flag8, result6);
					}
					else if (!hayPiecePickup.TryPickupWithHandServer(this, hand, out rejection2))
					{
						SendResult(accepted: false, rejection2);
					}
					else
					{
						haystackDirector?.PlayHayPickupSfxServer(hayPiecePickup);
						flag = true;
						SendResult(accepted: true, string.Empty);
					}
				}
				else if (!component.TryPickupServer(this, hand, out rejection3))
				{
					SendResult(accepted: false, rejection3);
				}
				else
				{
					GetComponent<NetworkPlayerSfx>()?.PlayGrabServer(hand);
					flag = true;
					SendResult(accepted: true, string.Empty);
				}
				return;
				IL_0224:
				SendResult(accepted: false, string.IsNullOrWhiteSpace(rejection) ? ("Your " + hand.ToString().ToLowerInvariant() + " hand is busy") : rejection);
			}
			finally
			{
				bool stowed = flag && itemReference.TryGet(out var networkObject2) && networkObject2 != null && networkObject2.TryGetComponent<HandheldItem>(out var component2) && !component2.IsHeld;
				ResolvePickupAnticipationClientRpc(itemReference, anticipationSequence, flag, stowed);
			}
		}

		[ServerRpc]
		private void RequestDropServerRpc(HandSide hand, NetworkObjectReference itemReference, uint anticipationSequence)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				if (base.OwnerClientId != networkManager.LocalClientId)
				{
					if (networkManager.LogLevel <= LogLevel.Normal)
					{
						Debug.LogError("Only the owner can invoke a ServerRpc that requires ownership!");
					}
					return;
				}
				ServerRpcParams serverRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendServerRpc(1292253829u, serverRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in hand, default(FastBufferWriter.ForEnums));
				bufferWriter.WriteValueSafe(in itemReference, default(FastBufferWriter.ForNetworkSerializable));
				BytePacker.WriteValueBitPacked(bufferWriter, anticipationSequence);
				__endSendServerRpc(ref bufferWriter, 1292253829u, serverRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute || (!networkManager.IsServer && !networkManager.IsHost))
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			bool flag = false;
			if (!itemReference.TryGet(out var networkObject) || networkObject == null || !networkObject.TryGetComponent<HandheldItem>(out var component) || !component.IsHeldBy(base.OwnerClientId, hand))
			{
				ResolveDropAnticipationClientRpc(itemReference, anticipationSequence, accepted: false);
				return;
			}
			if (!component.TryVoluntaryDropServer(this, hand, out var rejection))
			{
				SendResult(accepted: false, rejection);
				ResolveDropAnticipationClientRpc(itemReference, anticipationSequence, accepted: false);
				return;
			}
			flag = true;
			if (!(component is HayPiecePickup))
			{
				GetComponent<NetworkPlayerSfx>()?.PlayReleaseServer(hand);
			}
			SendResult(accepted: true, string.Empty);
			ResolveDropAnticipationClientRpc(itemReference, anticipationSequence, flag);
		}

		[ClientRpc]
		private void ItemActionResultClientRpc(bool accepted, string message)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(2687127975u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in accepted, default(FastBufferWriter.ForPrimitives));
				bool value = message != null;
				bufferWriter.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
				if (value)
				{
					bufferWriter.WriteValueSafe(message);
				}
				__endSendClientRpc(ref bufferWriter, 2687127975u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (base.IsOwner)
				{
					UnityEngine.Object.FindFirstObjectByType<ProductionCanvasView>(FindObjectsInactive.Include)?.PlayInteractionConfirmation(accepted);
				}
				if (base.IsOwner && !accepted && !string.IsNullOrWhiteSpace(message))
				{
					ShowOwnerFeedback(message, 2.2f);
				}
			}
		}

		private bool TryUseHeldItemWith(HandSide inputHand, bool pressed, bool held, HandheldItem leftItem, HandheldItem rightItem)
		{
			HandheldItem handheldItem = ((rightItem != null && rightItem.PrimaryUseHand == inputHand) ? rightItem : ((leftItem != null && leftItem.PrimaryUseHand == inputHand) ? leftItem : null));
			if (handheldItem == null)
			{
				return false;
			}
			if (handheldItem.UsesChargedThrowInput)
			{
				return pressed | held;
			}
			if (handheldItem is HayPiecePickup)
			{
				return false;
			}
			if (!pressed && (!held || !handheldItem.RepeatsPrimaryUseWhileHeld))
			{
				return false;
			}
			if (hands == null || !hands.IsOwnerOrdinaryHandFree(inputHand) || (GetHeldItem(inputHand) != null && GetHeldItem(inputHand) != handheldItem))
			{
				if (pressed)
				{
					ShowOwnerFeedback("Release your " + inputHand.ToString().ToLowerInvariant() + " hand to use " + handheldItem.DisplayName);
				}
				return true;
			}
			handheldItem.TryPrimaryUseOwner(this);
			return true;
		}

		private bool CanOwnerReserveHandsFor(HandheldItem item)
		{
			if (!base.IsOwner || item == null || hands == null)
			{
				return false;
			}
			HandSide[] bothHands = BothHands;
			for (int i = 0; i < bothHands.Length; i++)
			{
				HandSide hand = bothHands[i];
				if (item.RequiresHandReservation(hand) && (!hands.IsOwnerOrdinaryHandFree(hand) || GetHeldItem(hand) != null))
				{
					ShowOwnerFeedback(item.OccupiesBothHands ? "Both hands must be free to pick up this item" : ("Your " + hand.ToString().ToLowerInvariant() + " hand is busy"));
					return false;
				}
			}
			return true;
		}

		private HandheldItem FindFirstVisibleItem()
		{
			Ray ray = player.ViewCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
			return FindFirstVisibleItem(ray, maximumPickupDistance, pickupAimRadius);
		}

		private HandheldItem FindFirstVisibleItem(Ray ray, float distance, float radius)
		{
			int num = Physics.RaycastNonAlloc(ray, pickupTargetHits, distance, interactionLayers, QueryTriggerInteraction.Collide);
			Collider collider = null;
			HandheldItem handheldItem = null;
			float num2 = float.PositiveInfinity;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = pickupTargetHits[i];
				Collider collider2 = raycastHit.collider;
				if (!(collider2 == null) && !collider2.transform.IsChildOf(base.transform) && !(raycastHit.distance >= num2))
				{
					HandheldItem componentInParent = collider2.GetComponentInParent<HandheldItem>();
					if (!InteractionTargetSurface.Ignore(collider2, componentInParent, base.OwnerClientId) && (!collider2.isTrigger || !(componentInParent == null)))
					{
						num2 = raycastHit.distance;
						collider = collider2;
						handheldItem = componentInParent;
					}
				}
			}
			if (handheldItem != null)
			{
				return handheldItem;
			}
			if (radius <= 0f)
			{
				return null;
			}
			int num3 = Physics.SphereCastNonAlloc(ray, radius, pickupTargetHits, distance, interactionLayers, QueryTriggerInteraction.Collide);
			HandheldItem result = null;
			float num4 = float.PositiveInfinity;
			for (int j = 0; j < num3; j++)
			{
				RaycastHit assistedHit = pickupTargetHits[j];
				Collider collider3 = assistedHit.collider;
				if (collider3 == null || collider3.transform.IsChildOf(base.transform) || assistedHit.distance >= num4)
				{
					continue;
				}
				HandheldItem componentInParent2 = collider3.GetComponentInParent<HandheldItem>();
				if (!InteractionTargetSurface.Ignore(collider3, componentInParent2, base.OwnerClientId) && (!collider3.isTrigger || !(componentInParent2 == null)) && !(componentInParent2 == null))
				{
					float num5 = Vector3.Dot(componentInParent2.PickupWorldPoint - ray.origin, ray.direction.normalized);
					if ((!(collider != null) || !(num5 > num2 + radius + 0.05f)) && HasPickupLineOfSight(ray.origin, assistedHit, componentInParent2, distance))
					{
						num4 = assistedHit.distance;
						result = componentInParent2;
					}
				}
			}
			return result;
		}

		private bool HasPickupLineOfSight(Vector3 origin, RaycastHit assistedHit, HandheldItem candidate, float maximumDistance)
		{
			Vector3 point = assistedHit.point;
			Vector3 vector = point - origin;
			if (!IsFinite(point) || vector.sqrMagnitude < 0.0025f)
			{
				vector = candidate.PickupWorldPoint - origin;
			}
			float magnitude = vector.magnitude;
			if (!float.IsFinite(magnitude) || magnitude < 0.05f || magnitude > maximumDistance + 0.05f)
			{
				return false;
			}
			int num = Physics.RaycastNonAlloc(origin, vector / magnitude, pickupVisibilityHits, magnitude + 0.05f, interactionLayers, QueryTriggerInteraction.Collide);
			Collider collider = null;
			HandheldItem handheldItem = null;
			float num2 = float.PositiveInfinity;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = pickupVisibilityHits[i];
				Collider collider2 = raycastHit.collider;
				if (!(collider2 == null) && !collider2.transform.IsChildOf(base.transform) && !(raycastHit.distance >= num2))
				{
					HandheldItem componentInParent = collider2.GetComponentInParent<HandheldItem>();
					if (!InteractionTargetSurface.Ignore(collider2, componentInParent, base.OwnerClientId) && (!collider2.isTrigger || !(componentInParent == null)))
					{
						num2 = raycastHit.distance;
						collider = collider2;
						handheldItem = componentInParent;
					}
				}
			}
			if (collider != null)
			{
				return handheldItem == candidate;
			}
			return false;
		}

		private bool ValidatePickupServer(HandheldItem item, Vector3 proposedViewDirection)
		{
			if (item != null && item.IsWorldPickup && item.IsAvailableAsHandheld)
			{
				return player != null;
			}
			return false;
		}

		private void SendResult(bool accepted, string message)
		{
			ItemActionResultClientRpc(accepted, message);
		}

		private void EnsureReferences()
		{
			if (player == null)
			{
				player = GetComponent<PhysicsPlayerController>();
			}
			if (hands == null)
			{
				hands = GetComponent<TwoHandGrabController>();
			}
			if (humanCrane == null)
			{
				humanCrane = GetComponent<HumanCraneController>();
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

		private static bool IsFinite(Quaternion value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z))
			{
				return float.IsFinite(value.w);
			}
			return false;
		}

		protected override void __initializeVariables()
		{
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(2246693100u, __rpc_handler_2246693100, "ResolvePickupAnticipationClientRpc", RpcInvokePermission.Server);
			__registerRpc(3981708876u, __rpc_handler_3981708876, "ResolveDropAnticipationClientRpc", RpcInvokePermission.Server);
			__registerRpc(2603616717u, __rpc_handler_2603616717, "RequestPickupServerRpc", RpcInvokePermission.Owner);
			__registerRpc(1292253829u, __rpc_handler_1292253829, "RequestDropServerRpc", RpcInvokePermission.Owner);
			__registerRpc(2687127975u, __rpc_handler_2687127975, "ItemActionResultClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_2246693100(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				ByteUnpacker.ReadValueBitPacked(reader, out uint value2);
				reader.ReadValueSafe(out bool value3, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out bool value4, default(FastBufferWriter.ForPrimitives));
				((HandheldItemController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((HandheldItemController)target).ResolvePickupAnticipationClientRpc(value, value2, value3, value4);
				((HandheldItemController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3981708876(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				ByteUnpacker.ReadValueBitPacked(reader, out uint value2);
				reader.ReadValueSafe(out bool value3, default(FastBufferWriter.ForPrimitives));
				((HandheldItemController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((HandheldItemController)target).ResolveDropAnticipationClientRpc(value, value2, value3);
				((HandheldItemController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2603616717(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				return;
			}
			if (rpcParams.Server.Receive.SenderClientId != target.OwnerClientId)
			{
				if (networkManager.LogLevel <= LogLevel.Normal)
				{
					Debug.LogError("Only the owner can invoke a ServerRpc that requires ownership!");
				}
				return;
			}
			reader.ReadValueSafe(out HandSide value, default(FastBufferWriter.ForEnums));
			reader.ReadValueSafe(out NetworkObjectReference value2, default(FastBufferWriter.ForNetworkSerializable));
			reader.ReadValueSafe(out Vector3 value3);
			ByteUnpacker.ReadValueBitPacked(reader, out uint value4);
			((HandheldItemController)target).__rpc_exec_stage = __RpcExecStage.Execute;
			((HandheldItemController)target).RequestPickupServerRpc(value, value2, value3, value4);
			((HandheldItemController)target).__rpc_exec_stage = __RpcExecStage.Send;
		}

		private static void __rpc_handler_1292253829(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				return;
			}
			if (rpcParams.Server.Receive.SenderClientId != target.OwnerClientId)
			{
				if (networkManager.LogLevel <= LogLevel.Normal)
				{
					Debug.LogError("Only the owner can invoke a ServerRpc that requires ownership!");
				}
				return;
			}
			reader.ReadValueSafe(out HandSide value, default(FastBufferWriter.ForEnums));
			reader.ReadValueSafe(out NetworkObjectReference value2, default(FastBufferWriter.ForNetworkSerializable));
			ByteUnpacker.ReadValueBitPacked(reader, out uint value3);
			((HandheldItemController)target).__rpc_exec_stage = __RpcExecStage.Execute;
			((HandheldItemController)target).RequestDropServerRpc(value, value2, value3);
			((HandheldItemController)target).__rpc_exec_stage = __RpcExecStage.Send;
		}

		private static void __rpc_handler_2687127975(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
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
				((HandheldItemController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((HandheldItemController)target).ItemActionResultClientRpc(value, s);
				((HandheldItemController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "HandheldItemController";
		}
	}
}
