using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject))]
	public sealed class IndoorStageButton : NetworkBehaviour
	{
		private static readonly List<IndoorStageButton> ActiveButtons = new List<IndoorStageButton>();

		[Header("Stage action")]
		[SerializeField]
		private IndoorStageDirector director;

		[SerializeField]
		[Min(-1f)]
		private int stageIndex = -1;

		[SerializeField]
		private bool requireObjectives;

		[SerializeField]
		private string promptLabel = "Begin Run";

		[Header("Interaction")]
		[SerializeField]
		private Collider interactionCollider;

		[SerializeField]
		private Transform interactionPoint;

		[SerializeField]
		[Min(0.5f)]
		private float maximumDistance = 3.25f;

		[SerializeField]
		[Range(0.5f, 1f)]
		private float minimumAimDot = 0.92f;

		[SerializeField]
		private LayerMask interactionLayers = -1;

		[SerializeField]
		[Min(0.05f)]
		private float serverPressCooldown = 0.4f;

		[Header("Button presentation")]
		[SerializeField]
		private Transform movingButton;

		[SerializeField]
		private Renderer buttonRenderer;

		[SerializeField]
		[Min(0.005f)]
		private float pressTravel = 0.08f;

		[SerializeField]
		[Min(0.05f)]
		private float pressDuration = 0.24f;

		[SerializeField]
		private Color readyColor = new Color(0.2f, 0.95f, 0.34f, 1f);

		[SerializeField]
		private Color lockedColor = new Color(0.78f, 0.18f, 0.12f, 1f);

		[SerializeField]
		private Color completedColor = new Color(0.18f, 0.58f, 0.9f, 1f);

		private readonly NetworkVariable<double> lastAcceptedPressAt = new NetworkVariable<double>(double.NegativeInfinity);

		private MaterialPropertyBlock propertyBlock;

		private Vector3 movingButtonRestPosition;

		private double nextServerPressTime;

		private TwoHandGrabController localHands;

		private PhysicsPlayerController localPlayer;

		public int StageIndex => stageIndex;

		public bool RequireObjectives => requireObjectives;

		public string PromptLabel
		{
			get
			{
				if (!string.IsNullOrWhiteSpace(promptLabel))
				{
					return promptLabel;
				}
				return "Activate";
			}
		}

		public bool IsReady
		{
			get
			{
				if (director != null)
				{
					return director.CanCompleteStage(stageIndex, requireObjectives);
				}
				return false;
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetActiveButtons()
		{
			ActiveButtons.Clear();
		}

		private void Reset()
		{
			interactionCollider = GetComponent<Collider>();
			interactionPoint = base.transform;
			movingButton = base.transform;
			buttonRenderer = GetComponentInChildren<Renderer>(includeInactive: true);
		}

		private void Awake()
		{
			ResolveReferences();
			movingButtonRestPosition = ((movingButton != null) ? movingButton.localPosition : Vector3.zero);
			propertyBlock = new MaterialPropertyBlock();
		}

		private void OnEnable()
		{
			if (!ActiveButtons.Contains(this))
			{
				ActiveButtons.Add(this);
			}
		}

		private void OnDisable()
		{
			ActiveButtons.Remove(this);
		}

		private void OnValidate()
		{
			stageIndex = Mathf.Max(-1, stageIndex);
			maximumDistance = Mathf.Max(0.5f, maximumDistance);
			minimumAimDot = Mathf.Clamp(minimumAimDot, 0.5f, 1f);
			serverPressCooldown = Mathf.Max(0.05f, serverPressCooldown);
			pressTravel = Mathf.Max(0.005f, pressTravel);
			pressDuration = Mathf.Max(0.05f, pressDuration);
			ResolveReferences();
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			NetworkVariable<double> networkVariable = lastAcceptedPressAt;
			networkVariable.OnValueChanged = (NetworkVariable<double>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<double>.OnValueChangedDelegate(HandlePressTimeChanged));
			ApplyButtonVisual();
		}

		public override void OnNetworkDespawn()
		{
			NetworkVariable<double> networkVariable = lastAcceptedPressAt;
			networkVariable.OnValueChanged = (NetworkVariable<double>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<double>.OnValueChangedDelegate(HandlePressTimeChanged));
			localHands = null;
			localPlayer = null;
			base.OnNetworkDespawn();
		}

		private void Update()
		{
			AnimatePress();
			ApplyButtonVisual();
			UpdateOwnerInteraction();
		}

		public void Configure(IndoorStageDirector configuredDirector, int configuredStageIndex, Collider configuredInteractionCollider, Transform configuredInteractionPoint, Renderer configuredButtonRenderer, bool configuredRequireObjectives, string configuredPromptLabel, float configuredMaximumDistance = 3.25f, float configuredPressTravel = 0.08f)
		{
			director = configuredDirector;
			stageIndex = Mathf.Max(-1, configuredStageIndex);
			interactionCollider = configuredInteractionCollider;
			interactionPoint = ((configuredInteractionPoint != null) ? configuredInteractionPoint : base.transform);
			buttonRenderer = configuredButtonRenderer;
			movingButton = ((configuredButtonRenderer != null) ? configuredButtonRenderer.transform : base.transform);
			requireObjectives = configuredRequireObjectives;
			promptLabel = ((!string.IsNullOrWhiteSpace(configuredPromptLabel)) ? configuredPromptLabel.Trim() : ((stageIndex < 0) ? "Begin Run" : $"Complete Level {stageIndex + 1}"));
			maximumDistance = Mathf.Max(0.5f, configuredMaximumDistance);
			pressTravel = Mathf.Max(0.005f, configuredPressTravel);
			movingButtonRestPosition = movingButton.localPosition;
		}

		public void ConfigureActivationColors(Color ready, Color locked, Color completed)
		{
			readyColor = ready;
			lockedColor = locked;
			completedColor = completed;
		}

		private void UpdateOwnerInteraction()
		{
			if (base.IsSpawned && base.IsClient && !(director == null) && director.IsStageCurrent(stageIndex))
			{
				ResolveLocalPlayer();
				if (!(localPlayer == null) && !(localHands == null) && localPlayer.IsOwner && localPlayer.AcceptGameplayInput && IsOwnerAimingAtButton(localPlayer))
				{
					string message = (director.CanCompleteStage(stageIndex, requireObjectives) ? ("E  " + PromptLabel) : "BUTTON LOCKED  Complete the landing objective first");
					localHands.ShowInteractionFeedback(message, 0.12f);
				}
			}
		}

		public static bool TryHandleAimedButtonOwner(PhysicsPlayerController player, TwoHandGrabController hands)
		{
			if (player == null || hands == null || !player.IsOwner || !hands.IsOwner || !player.AcceptGameplayInput || player.gameObject != hands.gameObject)
			{
				return false;
			}
			for (int num = ActiveButtons.Count - 1; num >= 0; num--)
			{
				IndoorStageButton indoorStageButton = ActiveButtons[num];
				if (indoorStageButton == null)
				{
					ActiveButtons.RemoveAt(num);
				}
				else if (indoorStageButton.TryHandleInteractOwner(player, hands))
				{
					return true;
				}
			}
			return false;
		}

		private bool TryHandleInteractOwner(PhysicsPlayerController player, TwoHandGrabController hands)
		{
			if (!base.IsSpawned || !base.IsClient || director == null || !director.IsStageCurrent(stageIndex) || !IsOwnerAimingAtButton(player))
			{
				return false;
			}
			if (!director.CanCompleteStage(stageIndex, requireObjectives))
			{
				hands.ShowInteractionFeedback("Complete the landing objective before pressing this button", 1.8f);
				return true;
			}
			RequestPressServerRpc();
			hands.ShowInteractionFeedback("Activating button...", 0.8f);
			return true;
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestPressServerRpc(RpcParams rpcParams = default(RpcParams))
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
					InvokePermission = RpcInvokePermission.Everyone
				};
				FastBufferWriter bufferWriter = __beginSendRpc(345435635u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				__endSendRpc(ref bufferWriter, 345435635u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			ulong senderClientId = rpcParams.Receive.SenderClientId;
			if (!ValidatePressServer(senderClientId, out var rejection))
			{
				SendResult(senderClientId, accepted: false, rejection);
				return;
			}
			double networkTime = GetNetworkTime();
			if (networkTime < nextServerPressTime)
			{
				SendResult(senderClientId, accepted: false, "The button is resetting");
				return;
			}
			if (!director.TryAdvanceStageServer(stageIndex, requireObjectives))
			{
				SendResult(senderClientId, accepted: false, "That stage button is currently locked");
				return;
			}
			nextServerPressTime = networkTime + (double)serverPressCooldown;
			lastAcceptedPressAt.Value = networkTime;
			string message = ((stageIndex < 0) ? "Run started - Level 1 timer is live!" : (director.IsCampaignComplete ? $"Level {stageIndex + 1} complete - staircase cleared!" : $"Level {stageIndex + 1} complete - next landing unlocked"));
			SendResult(senderClientId, accepted: true, message);
		}

		private bool ValidatePressServer(ulong sender, out string rejection)
		{
			rejection = "Move closer and look directly at the button";
			if (!base.IsServer || director == null || interactionCollider == null || base.NetworkManager == null || !base.NetworkManager.ConnectedClients.TryGetValue(sender, out var value) || value.PlayerObject == null || !value.PlayerObject.IsSpawned || value.PlayerObject.OwnerClientId != sender || !value.PlayerObject.TryGetComponent<PhysicsPlayerController>(out var component) || !director.CanCompleteStage(stageIndex, requireObjectives))
			{
				return false;
			}
			Vector3 serverEyePosition = component.ServerEyePosition;
			Vector3 obj = ((interactionPoint != null) ? interactionPoint.position : interactionCollider.bounds.center);
			Vector3 vector = interactionCollider.ClosestPoint(serverEyePosition);
			Vector3 vector2 = obj - serverEyePosition;
			float magnitude = vector2.magnitude;
			float num = Vector3.Distance(serverEyePosition, vector);
			if (!IsFinite(obj) || !IsFinite(vector) || !float.IsFinite(magnitude) || !float.IsFinite(num) || magnitude < 0.05f || num > maximumDistance + 0.2f)
			{
				return false;
			}
			Vector3 vector3 = vector2 / magnitude;
			if (Vector3.Dot(component.ServerViewRotation * Vector3.forward, vector3) < minimumAimDot)
			{
				return false;
			}
			if (!Physics.Raycast(serverEyePosition, vector3, out var hitInfo, magnitude + 0.25f, interactionLayers, QueryTriggerInteraction.Collide) || !BelongsToButton(hitInfo.collider))
			{
				rejection = "The button is blocked from view";
				return false;
			}
			rejection = string.Empty;
			return true;
		}

		private bool IsOwnerAimingAtButton(PhysicsPlayerController player)
		{
			Camera camera = ((player != null) ? player.ViewCamera : null);
			if (camera == null || interactionCollider == null)
			{
				return false;
			}
			if (Physics.Raycast(new Ray(camera.transform.position, camera.transform.forward), out var hitInfo, maximumDistance, interactionLayers, QueryTriggerInteraction.Collide))
			{
				return BelongsToButton(hitInfo.collider);
			}
			return false;
		}

		private bool BelongsToButton(Collider candidate)
		{
			if (candidate != null)
			{
				if (!(candidate == interactionCollider))
				{
					return candidate.transform.IsChildOf(base.transform);
				}
				return true;
			}
			return false;
		}

		private void ResolveLocalPlayer()
		{
			NetworkManager networkManager = base.NetworkManager;
			NetworkObject networkObject = ((networkManager != null && networkManager.LocalClient != null) ? networkManager.LocalClient.PlayerObject : null);
			if (networkObject == null)
			{
				localPlayer = null;
				localHands = null;
			}
			else if (localPlayer == null || localPlayer.NetworkObject != networkObject)
			{
				localPlayer = networkObject.GetComponent<PhysicsPlayerController>();
				localHands = networkObject.GetComponent<TwoHandGrabController>();
			}
		}

		private void AnimatePress()
		{
			if (!(movingButton == null))
			{
				double num = GetNetworkTime() - lastAcceptedPressAt.Value;
				float num2 = ((pressDuration > 0f) ? Mathf.Clamp01((float)(num / (double)pressDuration)) : 1f);
				float num3 = ((num2 < 0.5f) ? (num2 * 2f) : ((1f - num2) * 2f));
				movingButton.localPosition = movingButtonRestPosition + Vector3.back * (pressTravel * num3);
			}
		}

		private void ApplyButtonVisual()
		{
			if (!(buttonRenderer == null))
			{
				bool flag = director != null && director.IsStageCurrent(stageIndex);
				Color value = ((director != null && (director.IsCampaignComplete || (stageIndex >= 0 && director.ActiveStageIndex > stageIndex) || (stageIndex < 0 && !director.IsTutorialActive))) ? completedColor : ((flag && director.CanCompleteStage(stageIndex, requireObjectives)) ? readyColor : lockedColor));
				if (propertyBlock == null)
				{
					propertyBlock = new MaterialPropertyBlock();
				}
				buttonRenderer.GetPropertyBlock(propertyBlock);
				propertyBlock.SetColor("_BaseColor", value);
				propertyBlock.SetColor("_Color", value);
				buttonRenderer.SetPropertyBlock(propertyBlock);
			}
		}

		private void HandlePressTimeChanged(double _, double __)
		{
			ApplyButtonVisual();
		}

		private void SendResult(ulong clientId, bool accepted, string message)
		{
			if (!(base.NetworkManager == null) && base.NetworkManager.ConnectedClients.ContainsKey(clientId))
			{
				PressResultClientRpc(accepted, message, new ClientRpcParams
				{
					Send = new ClientRpcSendParams
					{
						TargetClientIds = new ulong[1] { clientId }
					}
				});
			}
		}

		[ClientRpc]
		private void PressResultClientRpc(bool accepted, string message, ClientRpcParams clientRpcParams = default(ClientRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendClientRpc(1364717283u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in accepted, default(FastBufferWriter.ForPrimitives));
				bool value = message != null;
				bufferWriter.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
				if (value)
				{
					bufferWriter.WriteValueSafe(message);
				}
				__endSendClientRpc(ref bufferWriter, 1364717283u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				ResolveLocalPlayer();
				if (localHands != null && !string.IsNullOrWhiteSpace(message))
				{
					localHands.ShowInteractionFeedback(message, accepted ? 2f : 2.4f);
				}
			}
		}

		private double GetNetworkTime()
		{
			if (!(base.NetworkManager != null) || !base.IsSpawned)
			{
				return Time.unscaledTimeAsDouble;
			}
			return base.NetworkManager.ServerTime.Time;
		}

		private void ResolveReferences()
		{
			if (director == null)
			{
				director = UnityEngine.Object.FindFirstObjectByType<IndoorStageDirector>();
			}
			if (interactionCollider == null)
			{
				interactionCollider = GetComponent<Collider>();
			}
			if (interactionPoint == null)
			{
				interactionPoint = base.transform;
			}
			if (movingButton == null)
			{
				movingButton = ((buttonRenderer != null) ? buttonRenderer.transform : base.transform);
			}
			if (buttonRenderer == null)
			{
				buttonRenderer = GetComponentInChildren<Renderer>(includeInactive: true);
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
			if (lastAcceptedPressAt == null)
			{
				throw new Exception("IndoorStageButton.lastAcceptedPressAt cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			lastAcceptedPressAt.Initialize(this);
			__nameNetworkVariable(lastAcceptedPressAt, "lastAcceptedPressAt");
			NetworkVariableFields.Add(lastAcceptedPressAt);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(345435635u, __rpc_handler_345435635, "RequestPressServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(1364717283u, __rpc_handler_1364717283, "PressResultClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_345435635(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				RpcParams ext = rpcParams.Ext;
				((IndoorStageButton)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((IndoorStageButton)target).RequestPressServerRpc(ext);
				((IndoorStageButton)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1364717283(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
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
				ClientRpcParams client = rpcParams.Client;
				((IndoorStageButton)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((IndoorStageButton)target).PressResultClientRpc(value, s, client);
				((IndoorStageButton)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "IndoorStageButton";
		}
	}
}
