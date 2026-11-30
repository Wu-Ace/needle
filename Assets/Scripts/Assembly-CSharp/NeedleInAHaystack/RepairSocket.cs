using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(Collider))]
	public sealed class RepairSocket : MonoBehaviour
	{
		[SerializeField]
		private GrabbableBody designatedRepairBody;

		[SerializeField]
		private Transform snapPose;

		[SerializeField]
		private Collider acceptanceTrigger;

		[SerializeField]
		private string objectiveName = "Tower Module Socket";

		private readonly HashSet<Collider> candidateColliders = new HashSet<Collider>();

		private bool objectiveAvailable = true;

		public GrabbableBody DesignatedRepairBody => designatedRepairBody;

		public string ObjectiveName
		{
			get
			{
				if (!string.IsNullOrWhiteSpace(objectiveName))
				{
					return objectiveName;
				}
				return "Repair Socket";
			}
		}

		public bool IsCompleted { get; private set; }

		public bool IsObjectiveAvailable => objectiveAvailable;

		public bool HasCandidate
		{
			get
			{
				if (objectiveAvailable && candidateColliders.Count > 0)
				{
					return !IsCompleted;
				}
				return false;
			}
		}

		public event Action<RepairSocket, GrabbableBody> Accepted;

		public static bool IsAimingAtSocketOwner(PhysicsPlayerController player)
		{
			if (player == null || !player.IsOwner || player.ViewCamera == null)
			{
				return false;
			}
			Transform transform = player.ViewCamera.transform;
			RepairSocket[] array = UnityEngine.Object.FindObjectsByType<RepairSocket>(FindObjectsSortMode.None);
			foreach (RepairSocket repairSocket in array)
			{
				if (!(repairSocket == null) && !repairSocket.IsCompleted && repairSocket.IsObjectiveAvailable)
				{
					Collider collider = ((repairSocket.acceptanceTrigger != null) ? repairSocket.acceptanceTrigger : repairSocket.GetComponent<Collider>());
					Vector3 vector = ((collider != null) ? collider.bounds.center : repairSocket.transform.position) - transform.position;
					float magnitude = vector.magnitude;
					if (!(magnitude < 0.05f) && !(magnitude > 7.5f) && Vector3.Dot(transform.forward, vector / magnitude) >= Mathf.Cos(0.34906584f))
					{
						return true;
					}
				}
			}
			return false;
		}

		public static bool IsObjectiveAvailableFor(GrabbableBody body)
		{
			if (body == null)
			{
				return false;
			}
			RepairSocket[] array = UnityEngine.Object.FindObjectsByType<RepairSocket>(FindObjectsSortMode.None);
			foreach (RepairSocket repairSocket in array)
			{
				if (repairSocket != null && repairSocket.designatedRepairBody == body)
				{
					if (repairSocket.objectiveAvailable)
					{
						return !repairSocket.IsCompleted;
					}
					return false;
				}
			}
			MissionCargoIntegrity component = body.GetComponent<MissionCargoIntegrity>();
			if (component != null)
			{
				return component.Kind == MissionCargoKind.ReplacementFuse;
			}
			return false;
		}

		private void Reset()
		{
			acceptanceTrigger = GetComponent<Collider>();
			acceptanceTrigger.isTrigger = true;
			snapPose = base.transform;
		}

		private void Awake()
		{
			if (acceptanceTrigger == null)
			{
				acceptanceTrigger = GetComponent<Collider>();
			}
			if (snapPose == null)
			{
				snapPose = base.transform;
			}
			if (Application.isPlaying)
			{
				RepairPairBeacon repairPairBeacon = GetComponent<RepairPairBeacon>();
				if (repairPairBeacon == null)
				{
					repairPairBeacon = base.gameObject.AddComponent<RepairPairBeacon>();
				}
				repairPairBeacon.Configure(this);
			}
		}

		private void OnValidate()
		{
			if (acceptanceTrigger == null)
			{
				acceptanceTrigger = GetComponent<Collider>();
			}
			if (acceptanceTrigger != null)
			{
				acceptanceTrigger.isTrigger = true;
			}
			if (snapPose == null)
			{
				snapPose = base.transform;
			}
		}

		private void OnTriggerEnter(Collider other)
		{
			if (objectiveAvailable && ResolveGrabbable(other) == designatedRepairBody)
			{
				candidateColliders.Add(other);
			}
		}

		private void OnTriggerExit(Collider other)
		{
			if (ResolveGrabbable(other) == designatedRepairBody)
			{
				candidateColliders.Remove(other);
			}
		}

		public bool CanAccept(GrabbableBody candidate)
		{
			MissionCargoIntegrity missionCargoIntegrity = ((candidate != null) ? candidate.GetComponent<MissionCargoIntegrity>() : null);
			if (!IsCompleted && objectiveAvailable && candidate != null && candidate == designatedRepairBody && (missionCargoIntegrity == null || !missionCargoIntegrity.IsBroken))
			{
				return candidateColliders.Count > 0;
			}
			return false;
		}

		public void ConfigureRuntime(GrabbableBody designatedBody, Transform configuredSnapPose, Collider configuredAcceptanceTrigger, string configuredObjectiveName)
		{
			designatedRepairBody = designatedBody;
			snapPose = ((configuredSnapPose != null) ? configuredSnapPose : base.transform);
			acceptanceTrigger = ((configuredAcceptanceTrigger != null) ? configuredAcceptanceTrigger : GetComponent<Collider>());
			if (acceptanceTrigger != null)
			{
				acceptanceTrigger.isTrigger = true;
			}
			objectiveName = configuredObjectiveName?.Trim() ?? string.Empty;
			candidateColliders.Clear();
		}

		public void BindDesignatedBodyRuntime(GrabbableBody designatedBody, string configuredObjectiveName = null)
		{
			designatedRepairBody = designatedBody;
			if (!string.IsNullOrWhiteSpace(configuredObjectiveName))
			{
				objectiveName = configuredObjectiveName.Trim();
			}
			candidateColliders.Clear();
		}

		public void SetObjectiveAvailable(bool available)
		{
			if (objectiveAvailable != available)
			{
				objectiveAvailable = available;
				candidateColliders.Clear();
			}
		}

		public bool TryAccept(GrabbableBody candidate)
		{
			if (!CanAccept(candidate))
			{
				return false;
			}
			return AcceptValidated(candidate);
		}

		public bool TryAcceptHeldFuse(MissionCargoIntegrity cargo)
		{
			if (cargo == null || cargo.Kind != MissionCargoKind.ReplacementFuse || !cargo.IsHeld || IsCompleted || !objectiveAvailable)
			{
				return false;
			}
			GrabbableBody component = cargo.GetComponent<GrabbableBody>();
			if (component == null || component != designatedRepairBody || cargo.IsBroken || acceptanceTrigger == null || snapPose == null)
			{
				return false;
			}
			Bounds bounds = acceptanceTrigger.bounds;
			Vector3 position = component.transform.position;
			if ((bounds.ClosestPoint(position) - position).sqrMagnitude > 0.0324f)
			{
				return false;
			}
			Pose installedPose = new Pose(snapPose.position, snapPose.rotation);
			cargo.CompleteHandheldInstallationServer(installedPose);
			if (!cargo.IsHeld)
			{
				return AcceptValidated(component);
			}
			return false;
		}

		private bool AcceptValidated(GrabbableBody candidate)
		{
			if (candidate == null)
			{
				return false;
			}
			Rigidbody body = candidate.Body;
			candidate.ReleaseAllPoints();
			if (!body.isKinematic)
			{
				body.linearVelocity = Vector3.zero;
				body.angularVelocity = Vector3.zero;
			}
			body.isKinematic = true;
			body.position = snapPose.position;
			body.rotation = snapPose.rotation;
			IsCompleted = true;
			candidateColliders.Clear();
			if (candidate.TryGetComponent<InstalledObjectiveVisual>(out var component))
			{
				component.MarkInstalledServer();
			}
			Accepted?.Invoke(this, candidate);
			return true;
		}

		public bool TryAcceptCandidate()
		{
			return TryAccept(designatedRepairBody);
		}

		public void ResetSocket()
		{
			IsCompleted = false;
			candidateColliders.Clear();
			if (designatedRepairBody != null && designatedRepairBody.TryGetComponent<InstalledObjectiveVisual>(out var component))
			{
				component.ClearInstalledServer();
			}
		}

		private static GrabbableBody ResolveGrabbable(Collider other)
		{
			if (other == null)
			{
				return null;
			}
			if (other.attachedRigidbody != null && other.attachedRigidbody.TryGetComponent<GrabbableBody>(out var component))
			{
				return component;
			}
			return other.GetComponentInParent<GrabbableBody>();
		}
	}
}
