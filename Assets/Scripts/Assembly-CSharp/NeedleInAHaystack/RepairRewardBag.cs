using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(-1040)]
	[DisallowMultipleComponent]
	public sealed class RepairRewardBag : NetworkBehaviour
	{
		[SerializeField]
		private CampaignVanHub vanHub;

		[SerializeField]
		private GrabbableBody grabbableBody;

		[SerializeField]
		private Transform towerSpawn;

		[Tooltip("Which payout bag this is. The plane drops one bag per connected player, so higher indices stay parked in smaller crews.")]
		[SerializeField]
		[Min(0f)]
		private int bagIndex;

		[Tooltip("Model instantiated above the bag while it descends; destroyed on landing.")]
		[SerializeField]
		private GameObject parachuteVisual;

		[SerializeField]
		[Min(0.5f)]
		private float parachuteFallSpeed = 2.6f;

		private Renderer[] renderers = Array.Empty<Renderer>();

		private Collider[] colliders = Array.Empty<Collider>();

		private Rigidbody body;

		private readonly NetworkVariable<bool> networkSpawnedOut = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<bool> networkBanked = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<bool> networkParachuting = new NetworkVariable<bool>(value: false);

		private GameObject parachuteInstance;

		private Quaternion parachuteUprightRotation = Quaternion.identity;

		private RigidbodyConstraints constraintsBeforeParachute;

		private bool hasSavedParachuteConstraints;

		public bool IsBanked => networkBanked.Value;

		public bool IsPayoutInboundServer
		{
			get
			{
				if (base.IsServer && !networkBanked.Value && !networkSpawnedOut.Value && vanHub != null && vanHub.IsReadyToDepart && vanHub.HasRewardFlybyRouteServer)
				{
					return vanHub.IsRewardBagActiveServer(bagIndex);
				}
				return false;
			}
		}

		public bool IsWaitingInWorld => networkSpawnedOut.Value;

		internal bool IsParachuting => networkParachuting.Value;

		private void Awake()
		{
			renderers = GetComponentsInChildren<Renderer>(includeInactive: true);
			colliders = GetComponentsInChildren<Collider>(includeInactive: true);
			body = GetComponent<Rigidbody>();
			ApplyPresentation();
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			NetworkVariable<bool> networkVariable = networkSpawnedOut;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleStateChanged));
			NetworkVariable<bool> networkVariable2 = networkBanked;
			networkVariable2.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable2.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleStateChanged));
			NetworkVariable<bool> networkVariable3 = networkParachuting;
			networkVariable3.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable3.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleParachutingChanged));
			ApplyPresentation();
			ToggleParachuteVisual(networkParachuting.Value);
		}

		public override void OnNetworkDespawn()
		{
			NetworkVariable<bool> networkVariable = networkSpawnedOut;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleStateChanged));
			NetworkVariable<bool> networkVariable2 = networkBanked;
			networkVariable2.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable2.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleStateChanged));
			NetworkVariable<bool> networkVariable3 = networkParachuting;
			networkVariable3.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable3.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleParachutingChanged));
			RestoreConstraintsAfterParachute();
			ToggleParachuteVisual(active: false);
			base.OnNetworkDespawn();
		}

		private void FixedUpdate()
		{
			if (!base.IsSpawned || !base.IsServer)
			{
				return;
			}
			if (networkParachuting.Value)
			{
				TickParachuteServer();
			}
			else if (!networkSpawnedOut.Value && !networkBanked.Value && !(vanHub == null) && vanHub.IsReadyToDepart && vanHub.IsRewardBagActiveServer(bagIndex))
			{
				Pose dropPose;
				Pose landingPose;
				if (!vanHub.HasRewardFlybyRouteServer)
				{
					MaterializeAtTowerServer();
				}
				else if (vanHub.TryBeginRewardFlybyServer() && vanHub.TryGetRewardAirdropServer(bagIndex, out dropPose, out landingPose))
				{
					MaterializeAirdropServer(dropPose, landingPose);
				}
			}
		}

		private void TickParachuteServer()
		{
			bool flag = grabbableBody != null && grabbableBody.HasAnyReservation;
			if ((body == null || body.isKinematic) | flag)
			{
				networkParachuting.Value = false;
				return;
			}
			CampaignVanStockItem.ApplyParachuteDescent(body, parachuteFallSpeed, holdUpright: false, Quaternion.identity);
			body.MoveRotation(parachuteUprightRotation);
		}

		private void OnCollisionEnter(Collision collision)
		{
			HandleParachuteContactServer(collision);
		}

		private void OnCollisionStay(Collision collision)
		{
			HandleParachuteContactServer(collision);
		}

		private void HandleParachuteContactServer(Collision collision)
		{
			if (!base.IsSpawned || !base.IsServer || !networkParachuting.Value || collision == null)
			{
				return;
			}
			CampaignVanStockItem campaignVanStockItem = ((collision.collider != null) ? collision.collider.GetComponentInParent<CampaignVanStockItem>() : null);
			if (!(campaignVanStockItem != null) || !campaignVanStockItem.IsParachuting)
			{
				RepairRewardBag repairRewardBag = ((collision.collider != null) ? collision.collider.GetComponentInParent<RepairRewardBag>() : null);
				if (!(repairRewardBag != null) || !(repairRewardBag != this) || !repairRewardBag.IsParachuting)
				{
					networkParachuting.Value = false;
				}
			}
		}

		private void MaterializeAirdropServer(Pose dropPose, Pose landingPose)
		{
			parachuteUprightRotation = CampaignVanStockItem.CalculateUprightRotation(dropPose.rotation);
			base.transform.SetPositionAndRotation(dropPose.position, parachuteUprightRotation);
			if (body != null)
			{
				body.isKinematic = false;
				body.position = dropPose.position;
				body.rotation = parachuteUprightRotation;
				LockRotationForParachute(body);
				body.linearVelocity = Vector3.down * 2f;
				body.angularVelocity = Vector3.zero;
				body.WakeUp();
			}
			if (grabbableBody != null)
			{
				grabbableBody.SetResetPose(landingPose.position + Vector3.up * 0.4f, landingPose.rotation);
			}
			NetworkPoseSnap.SnapIfPresent(base.gameObject);
			networkSpawnedOut.Value = true;
			networkParachuting.Value = true;
			ApplyPresentation();
		}

		private void MaterializeAtTowerServer()
		{
			RestoreConstraintsAfterParachute();
			Vector3 position = ((towerSpawn != null) ? towerSpawn.position : base.transform.position);
			position += new Vector3((float)(bagIndex % 2) * 0.9f - 0.45f, 0f, (float)(bagIndex / 2) * 0.9f);
			base.transform.SetPositionAndRotation(position, Quaternion.identity);
			if (body != null)
			{
				body.isKinematic = false;
				body.position = position;
				body.rotation = Quaternion.identity;
				body.linearVelocity = Vector3.zero;
				body.angularVelocity = Vector3.zero;
				body.WakeUp();
			}
			if (grabbableBody != null)
			{
				grabbableBody.SetResetPose(position, Quaternion.identity);
			}
			NetworkPoseSnap.SnapIfPresent(base.gameObject);
			networkSpawnedOut.Value = true;
			ApplyPresentation();
		}

		public bool TryBankAboardServer(CampaignVanHub hub)
		{
			if (!base.IsServer)
			{
				return false;
			}
			if (networkBanked.Value || !networkSpawnedOut.Value)
			{
				return true;
			}
			if (hub == null || !hub.IsPointAboardServer(base.transform.position))
			{
				return false;
			}
			networkBanked.Value = true;
			networkSpawnedOut.Value = false;
			networkParachuting.Value = false;
			if (body != null)
			{
				body.linearVelocity = Vector3.zero;
				body.angularVelocity = Vector3.zero;
				body.isKinematic = true;
			}
			ApplyPresentation();
			return true;
		}

		private void HandleStateChanged(bool previous, bool current)
		{
			ApplyPresentation();
		}

		private void HandleParachutingChanged(bool previous, bool current)
		{
			if (!current)
			{
				RestoreConstraintsAfterParachute();
			}
			ToggleParachuteVisual(current);
		}

		private void LockRotationForParachute(Rigidbody target)
		{
			if (!(target == null))
			{
				if (!hasSavedParachuteConstraints)
				{
					constraintsBeforeParachute = target.constraints;
					hasSavedParachuteConstraints = true;
				}
				target.constraints = constraintsBeforeParachute | RigidbodyConstraints.FreezeRotation;
			}
		}

		private void RestoreConstraintsAfterParachute()
		{
			if (hasSavedParachuteConstraints)
			{
				if (body != null)
				{
					body.constraints = constraintsBeforeParachute;
				}
				hasSavedParachuteConstraints = false;
			}
		}

		private void ToggleParachuteVisual(bool active)
		{
			if (!active)
			{
				if (parachuteInstance != null)
				{
					UnityEngine.Object.Destroy(parachuteInstance);
					parachuteInstance = null;
				}
			}
			else if (!(parachuteInstance != null))
			{
				parachuteInstance = CreateParachutePresentation(base.transform, "Payout Parachute");
			}
		}

		private GameObject CreateParachutePresentation(Transform cargo, string instanceName)
		{
			return CampaignVanStockItem.InstantiateParachutePresentation(parachuteVisual, cargo, instanceName);
		}

		private void ApplyPresentation()
		{
			bool value = networkSpawnedOut.Value;
			for (int i = 0; i < renderers.Length; i++)
			{
				if (renderers[i] != null)
				{
					renderers[i].enabled = value;
				}
			}
			for (int j = 0; j < colliders.Length; j++)
			{
				if (colliders[j] != null)
				{
					colliders[j].enabled = value;
				}
			}
			if (!value && body != null && (base.NetworkManager == null || !base.NetworkManager.IsListening || base.IsServer))
			{
				if (!body.isKinematic)
				{
					body.linearVelocity = Vector3.zero;
					body.angularVelocity = Vector3.zero;
				}
				body.isKinematic = true;
				body.Sleep();
			}
		}

		protected override void __initializeVariables()
		{
			if (networkSpawnedOut == null)
			{
				throw new Exception("RepairRewardBag.networkSpawnedOut cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkSpawnedOut.Initialize(this);
			__nameNetworkVariable(networkSpawnedOut, "networkSpawnedOut");
			NetworkVariableFields.Add(networkSpawnedOut);
			if (networkBanked == null)
			{
				throw new Exception("RepairRewardBag.networkBanked cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkBanked.Initialize(this);
			__nameNetworkVariable(networkBanked, "networkBanked");
			NetworkVariableFields.Add(networkBanked);
			if (networkParachuting == null)
			{
				throw new Exception("RepairRewardBag.networkParachuting cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkParachuting.Initialize(this);
			__nameNetworkVariable(networkParachuting, "networkParachuting");
			NetworkVariableFields.Add(networkParachuting);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			base.__initializeRpcs();
		}

		protected override string __getTypeName()
		{
			return "RepairRewardBag";
		}
	}
}
