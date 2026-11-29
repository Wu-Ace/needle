using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(PhysicsPlayerController))]
	public sealed class PlayerFallRecovery : NetworkBehaviour
	{
		[SerializeField]
		private PhysicsPlayerController player;

		[SerializeField]
		private TwoHandGrabController hands;

		[SerializeField]
		private float recoverBelowWorldY = -20f;

		[SerializeField]
		[Min(0.1f)]
		private float recoveryCooldown = 1f;

		private double nextRecoveryTime;

		private CrewRagdoll ragdoll;

		public event Action ServerPlayerRecovered;

		private float LowestTrackedY()
		{
			float y = player.Body.position.y;
			Transform transform = ((ragdoll != null && ragdoll.IsRagdolling) ? ragdoll.HipsAnchor : null);
			if (!(transform != null))
			{
				return y;
			}
			return Mathf.Min(y, transform.position.y);
		}

		private void Reset()
		{
			player = GetComponent<PhysicsPlayerController>();
			hands = GetComponent<TwoHandGrabController>();
			ragdoll = GetComponent<CrewRagdoll>();
		}

		private void Awake()
		{
			ResolveReferences();
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			ResolveReferences();
		}

		private void FixedUpdate()
		{
			if (base.IsSpawned && base.IsServer && !(player == null) && !(player.Body == null) && !player.IsAdminGhost && !(LowestTrackedY() >= recoverBelowWorldY) && !(base.NetworkManager == null) && !(base.NetworkManager.ServerTime.Time < nextRecoveryTime))
			{
				RecoverPlayerServer();
			}
		}

		public bool RecoverPlayerServer()
		{
			if (!base.IsSpawned || !base.IsServer || player == null || player.Body == null)
			{
				return false;
			}
			hands?.ForceReleaseAllServer(emitSfx: false, restoreHandheldSpawnPose: true);
			if (!player.ResetToSpawnServer("fell_out_of_world"))
			{
				return false;
			}
			nextRecoveryTime = ((base.NetworkManager != null) ? (base.NetworkManager.ServerTime.Time + (double)recoveryCooldown) : (Time.unscaledTimeAsDouble + (double)recoveryCooldown));
			ServerPlayerRecovered?.Invoke();
			return true;
		}

		private void ResolveReferences()
		{
			if (player == null)
			{
				player = GetComponent<PhysicsPlayerController>();
			}
			if (hands == null)
			{
				hands = GetComponent<TwoHandGrabController>();
			}
			if (ragdoll == null)
			{
				ragdoll = GetComponent<CrewRagdoll>();
			}
		}

		protected override void __initializeVariables()
		{
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			base.__initializeRpcs();
		}

		protected override string __getTypeName()
		{
			return "PlayerFallRecovery";
		}
	}
}
