using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(Collider))]
	public sealed class IndoorStageRecoveryVolume : MonoBehaviour
	{
		[SerializeField]
		private IndoorStageDirector director;

		[SerializeField]
		[Min(-1f)]
		private int owningStageIndex = -1;

		[SerializeField]
		private Collider recoveryTrigger;

		[SerializeField]
		[Min(0.1f)]
		private float recoveryCooldown = 1f;

		private readonly Dictionary<ulong, double> nextRecoveryByClient = new Dictionary<ulong, double>();

		public int OwningStageIndex => owningStageIndex;

		private void Reset()
		{
			recoveryTrigger = GetComponent<Collider>();
			if (recoveryTrigger != null)
			{
				recoveryTrigger.isTrigger = true;
			}
		}

		private void Awake()
		{
			ResolveReferences();
		}

		private void OnDisable()
		{
			nextRecoveryByClient.Clear();
		}

		private void OnValidate()
		{
			owningStageIndex = Mathf.Max(-1, owningStageIndex);
			recoveryCooldown = Mathf.Max(0.1f, recoveryCooldown);
			ResolveReferences();
			if (recoveryTrigger != null)
			{
				recoveryTrigger.isTrigger = true;
			}
		}

		public void Configure(IndoorStageDirector configuredDirector, int configuredOwningStageIndex, Collider configuredTrigger)
		{
			director = configuredDirector;
			owningStageIndex = Mathf.Max(-1, configuredOwningStageIndex);
			recoveryTrigger = ((configuredTrigger != null) ? configuredTrigger : GetComponent<Collider>());
			if (recoveryTrigger != null)
			{
				recoveryTrigger.isTrigger = true;
			}
		}

		private void OnTriggerEnter(Collider other)
		{
			TryRecover(other);
		}

		private void OnTriggerStay(Collider other)
		{
			TryRecover(other);
		}

		private void TryRecover(Collider other)
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton == null || !singleton.IsListening || !singleton.IsServer || director == null || !director.IsStageCurrent(owningStageIndex) || other == null)
			{
				return;
			}
			PhysicsPlayerController physicsPlayerController = other.GetComponentInParent<PhysicsPlayerController>();
			if (physicsPlayerController == null && other.attachedRigidbody != null)
			{
				physicsPlayerController = other.attachedRigidbody.GetComponent<PhysicsPlayerController>();
			}
			if (!(physicsPlayerController == null) && physicsPlayerController.IsSpawned && physicsPlayerController.IsServer && !(physicsPlayerController.Body == null))
			{
				double time = singleton.ServerTime.Time;
				if (!nextRecoveryByClient.TryGetValue(physicsPlayerController.OwnerClientId, out var value) || !(time < value))
				{
					nextRecoveryByClient[physicsPlayerController.OwnerClientId] = time + (double)recoveryCooldown;
					physicsPlayerController.GetComponent<TwoHandGrabController>()?.ForceReleaseAllServer(emitSfx: false, restoreHandheldSpawnPose: true);
					physicsPlayerController.ResetToSpawnServer();
				}
			}
		}

		private void ResolveReferences()
		{
			if (director == null)
			{
				director = Object.FindFirstObjectByType<IndoorStageDirector>();
			}
			if (recoveryTrigger == null)
			{
				recoveryTrigger = GetComponent<Collider>();
			}
		}
	}
}
