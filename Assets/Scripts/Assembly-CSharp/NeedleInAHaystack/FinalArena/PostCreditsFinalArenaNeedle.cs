using System;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.FinalArena
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(Rigidbody), typeof(SphereCollider))]
	public sealed class PostCreditsFinalArenaNeedle : NetworkBehaviour
	{
		[SerializeField]
		private Vector3 pedestalPosition = new Vector3(0f, 38f, 0f);

		[SerializeField]
		private Vector3 pedestalEuler = new Vector3(0f, 0f, 90f);

		[SerializeField]
		private SphereCollider claimTrigger;

		private readonly NetworkVariable<ulong> networkHolderClientId = new NetworkVariable<ulong>(ulong.MaxValue);

		private PostCreditsFinalArenaController arena;

		private Rigidbody body;

		public ulong HolderClientId => networkHolderClientId.Value;

		public bool IsHeld => HolderClientId != ulong.MaxValue;

		public void Configure(Pose pedestalPose)
		{
			pedestalPosition = pedestalPose.position;
			pedestalEuler = pedestalPose.rotation.eulerAngles;
		}

		private void Awake()
		{
			arena = UnityEngine.Object.FindFirstObjectByType<PostCreditsFinalArenaController>();
			body = GetComponent<Rigidbody>();
			claimTrigger = ((claimTrigger != null) ? claimTrigger : GetComponent<SphereCollider>());
			if (claimTrigger != null)
			{
				claimTrigger.isTrigger = true;
				claimTrigger.radius = Mathf.Max(0.8f, claimTrigger.radius);
			}
			if (body != null)
			{
				body.isKinematic = true;
				body.useGravity = false;
			}
			if (base.transform.Find("Arena Canonical Needle") == null)
			{
				GameObject obj = HayInventoryWorldItem.CreateNeedleModelVisual();
				obj.name = "Arena Canonical Needle";
				obj.transform.SetParent(base.transform, worldPositionStays: false);
			}
		}

		public override void OnNetworkSpawn()
		{
			NetworkVariable<ulong> networkVariable = networkHolderClientId;
			networkVariable.OnValueChanged = (NetworkVariable<ulong>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<ulong>.OnValueChangedDelegate(HandleHolderChanged));
			if (base.IsServer)
			{
				networkHolderClientId.Value = ulong.MaxValue;
				ResetToPedestalServer();
			}
			ApplyClaimState(networkHolderClientId.Value);
		}

		public override void OnNetworkDespawn()
		{
			NetworkVariable<ulong> networkVariable = networkHolderClientId;
			networkVariable.OnValueChanged = (NetworkVariable<ulong>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<ulong>.OnValueChangedDelegate(HandleHolderChanged));
		}

		private void FixedUpdate()
		{
			if (base.IsServer && base.IsSpawned)
			{
				if (!IsHeld)
				{
					TryClaimNearestPlayerServer();
					return;
				}
				if (!TryResolveHolderServer(out var player, out var vitals) || vitals.IsDead || vitals.IsDowned || player.IsDeveloperSpectator)
				{
					ResetToPedestalServer();
					return;
				}
				Quaternion serverViewRotation = player.ServerViewRotation;
				Vector3 position = player.ServerEyePosition + serverViewRotation * new Vector3(0.33f, -0.2f, 0.42f);
				base.transform.SetPositionAndRotation(position, serverViewRotation * Quaternion.Euler(0f, 0f, 90f));
			}
		}

		private void OnTriggerEnter(Collider other)
		{
			if (base.IsServer && base.IsSpawned && !IsHeld && !(arena == null) && arena.GameplayLive && !(other == null))
			{
				PhysicsPlayerController componentInParent = other.GetComponentInParent<PhysicsPlayerController>();
				PlayerVitals componentInParent2 = other.GetComponentInParent<PlayerVitals>();
				if (!(componentInParent == null) && !(componentInParent2 == null) && componentInParent.IsSpawned && !componentInParent.IsDeveloperSpectator && !componentInParent2.IsDead && !componentInParent2.IsDowned && arena.CanClientClaimNeedleServer(componentInParent.OwnerClientId))
				{
					networkHolderClientId.Value = componentInParent.OwnerClientId;
					ApplyClaimState(networkHolderClientId.Value);
				}
			}
		}

		private void TryClaimNearestPlayerServer()
		{
			if (arena == null || !arena.GameplayLive || base.NetworkManager == null)
			{
				return;
			}
			float num = 2.1025002f;
			ulong num2 = ulong.MaxValue;
			foreach (NetworkClient value in base.NetworkManager.ConnectedClients.Values)
			{
				NetworkObject playerObject = value.PlayerObject;
				if (playerObject == null)
				{
					continue;
				}
				PhysicsPlayerController component = playerObject.GetComponent<PhysicsPlayerController>();
				PlayerVitals component2 = playerObject.GetComponent<PlayerVitals>();
				if (!(component == null) && !(component2 == null) && !component.IsDeveloperSpectator && !component2.IsDead && !component2.IsDowned && arena.CanClientClaimNeedleServer(value.ClientId))
				{
					float sqrMagnitude = (component.ServerEyePosition - base.transform.position).sqrMagnitude;
					if (!(sqrMagnitude > num))
					{
						num = sqrMagnitude;
						num2 = value.ClientId;
					}
				}
			}
			if (num2 != ulong.MaxValue)
			{
				networkHolderClientId.Value = num2;
				ApplyClaimState(num2);
			}
		}

		public void ResetToPedestalServer()
		{
			if (base.IsServer)
			{
				networkHolderClientId.Value = ulong.MaxValue;
				base.transform.SetPositionAndRotation(pedestalPosition, Quaternion.Euler(pedestalEuler));
				ApplyClaimState(networkHolderClientId.Value);
			}
		}

		private bool TryResolveHolderServer(out PhysicsPlayerController player, out PlayerVitals vitals)
		{
			player = null;
			vitals = null;
			if (base.NetworkManager == null || !base.NetworkManager.ConnectedClients.TryGetValue(networkHolderClientId.Value, out var value) || value.PlayerObject == null)
			{
				return false;
			}
			player = value.PlayerObject.GetComponent<PhysicsPlayerController>();
			vitals = value.PlayerObject.GetComponent<PlayerVitals>();
			if (player != null)
			{
				return vitals != null;
			}
			return false;
		}

		private void HandleHolderChanged(ulong _, ulong current)
		{
			ApplyClaimState(current);
		}

		private void ApplyClaimState(ulong holderClientId)
		{
			if (claimTrigger != null)
			{
				claimTrigger.enabled = holderClientId == ulong.MaxValue;
			}
		}

		protected override void __initializeVariables()
		{
			if (networkHolderClientId == null)
			{
				throw new Exception("PostCreditsFinalArenaNeedle.networkHolderClientId cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkHolderClientId.Initialize(this);
			__nameNetworkVariable(networkHolderClientId, "networkHolderClientId");
			NetworkVariableFields.Add(networkHolderClientId);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			base.__initializeRpcs();
		}

		protected override string __getTypeName()
		{
			return "PostCreditsFinalArenaNeedle";
		}
	}
}
