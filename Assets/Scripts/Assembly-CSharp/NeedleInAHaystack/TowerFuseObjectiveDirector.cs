using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class TowerFuseObjectiveDirector : MonoBehaviour
	{
		private const float FuseHeightFraction = 0.52f;

		private const float FuseSocketSideOffset = 0.85f;

		private static readonly Vector3 FuseWorldScale = new Vector3(0.62f, 0.34f, 0.28f);

		[Header("Authored Level Override")]
		[Tooltip("Optional scene-authored halfway fuse socket. Leave empty to use a socket named 'Halfway Fuse Socket', or the legacy runtime fallback.")]
		[SerializeField]
		private RepairSocket authoredFuseSocket;

		private GameLevelManager levelManager;

		private RepairSocket topSocket;

		private RepairSocket fuseSocket;

		private MissionCargoIntegrity fuseCargo;

		private float nextResolveTime;

		private bool serverSpawnAttempted;

		private bool socketRegistered;

		private bool ownsRuntimeSocket;

		private bool usesAuthoredFuseCargo;

		public RepairSocket FuseSocket => fuseSocket;

		public MissionCargoIntegrity FuseCargo => fuseCargo;

		public static void EnsureInstalled(GameLevelManager manager, RepairSocket[] authoredSockets)
		{
			if (manager == null || authoredSockets == null)
			{
				return;
			}
			RepairSocket repairSocket = null;
			foreach (RepairSocket repairSocket2 in authoredSockets)
			{
				MissionCargoIntegrity missionCargoIntegrity = ((repairSocket2 != null && repairSocket2.DesignatedRepairBody != null) ? repairSocket2.DesignatedRepairBody.GetComponent<MissionCargoIntegrity>() : null);
				if (!(missionCargoIntegrity == null) && missionCargoIntegrity.AuthoredKind == MissionCargoKind.TowerModule)
				{
					repairSocket = repairSocket2;
					break;
				}
			}
			if (!(repairSocket == null))
			{
				TowerFuseObjectiveDirector obj = manager.GetComponent<TowerFuseObjectiveDirector>() ?? manager.gameObject.AddComponent<TowerFuseObjectiveDirector>();
				RepairSocket configuredFuseSocket = obj.authoredFuseSocket ?? FindNamedAuthoredFuseSocket(authoredSockets, repairSocket);
				obj.Initialize(manager, repairSocket, configuredFuseSocket);
			}
		}

		private void Initialize(GameLevelManager manager, RepairSocket configuredTopSocket, RepairSocket configuredFuseSocket)
		{
			if (!(levelManager == manager) || !(topSocket == configuredTopSocket) || !(fuseSocket != null) || (!(configuredFuseSocket == null) && !(fuseSocket == configuredFuseSocket)))
			{
				UnbindManager();
				levelManager = manager;
				topSocket = configuredTopSocket;
				ownsRuntimeSocket = configuredFuseSocket == null;
				fuseSocket = configuredFuseSocket ?? BuildHalfwayFuseSocket(topSocket);
				MissionCargoIntegrity missionCargoIntegrity = ((!ownsRuntimeSocket && fuseSocket.DesignatedRepairBody != null) ? fuseSocket.DesignatedRepairBody.GetComponent<MissionCargoIntegrity>() : null);
				usesAuthoredFuseCargo = missionCargoIntegrity != null && missionCargoIntegrity.AuthoredKind == MissionCargoKind.ReplacementFuse;
				topSocket.SetObjectiveAvailable(available: false);
				fuseSocket.SetObjectiveAvailable(available: true);
				levelManager.LevelReset += HandleLevelReset;
				levelManager.PartySizeChanged += HandlePartySizeChanged;
				if (usesAuthoredFuseCargo)
				{
					BindFuse(missionCargoIntegrity);
				}
			}
		}

		private void OnDestroy()
		{
			if (ownsRuntimeSocket && levelManager != null && fuseSocket != null && socketRegistered)
			{
				levelManager.UnregisterRuntimeRepairSocket(fuseSocket);
			}
			UnbindManager();
		}

		private void UnbindManager()
		{
			if (!(levelManager == null))
			{
				levelManager.LevelReset -= HandleLevelReset;
				levelManager.PartySizeChanged -= HandlePartySizeChanged;
			}
		}

		private void Update()
		{
			if (fuseCargo != null)
			{
				RefreshObjectiveSequence();
			}
			else if (usesAuthoredFuseCargo)
			{
				MissionCargoIntegrity missionCargoIntegrity = ((fuseSocket != null && fuseSocket.DesignatedRepairBody != null) ? fuseSocket.DesignatedRepairBody.GetComponent<MissionCargoIntegrity>() : null);
				if (missionCargoIntegrity != null)
				{
					BindFuse(missionCargoIntegrity);
				}
			}
			else
			{
				if (Time.unscaledTime < nextResolveTime)
				{
					return;
				}
				nextResolveTime = Time.unscaledTime + 0.25f;
				ResolveExistingFuse();
				if (fuseCargo != null)
				{
					return;
				}
				NetworkManager singleton = NetworkManager.Singleton;
				if (!serverSpawnAttempted && !(singleton == null) && singleton.IsListening && singleton.IsServer && !(CampaignVanHub.Active == null) && TryGetObjectiveOwnerId(out var objectiveOwnerId))
				{
					serverSpawnAttempted = true;
					if (!SpawnFuseServer(singleton, objectiveOwnerId))
					{
						serverSpawnAttempted = false;
						nextResolveTime = Time.unscaledTime + 2f;
					}
				}
			}
		}

		private void ResolveExistingFuse()
		{
			MissionCargoIntegrity[] array = UnityEngine.Object.FindObjectsByType<MissionCargoIntegrity>(FindObjectsSortMode.None);
			foreach (MissionCargoIntegrity missionCargoIntegrity in array)
			{
				if (!(missionCargoIntegrity == null) && missionCargoIntegrity.Kind == MissionCargoKind.ReplacementFuse && TryGetObjectiveOwnerId(out var objectiveOwnerId) && missionCargoIntegrity.ObjectiveOwnerNetworkObjectId == objectiveOwnerId)
				{
					BindFuse(missionCargoIntegrity);
					break;
				}
			}
		}

		private bool SpawnFuseServer(NetworkManager manager, ulong objectiveOwnerId)
		{
			GameObject gameObject = FindRegisteredMissionCargoPrefab(manager);
			if (gameObject == null)
			{
				Debug.LogError("[TowerFuseObjective] Tower Module prefab is not registered with NGO or is missing MissionCargoIntegrity; the halfway fuse cannot spawn.", this);
				return false;
			}
			Pose requiredMissionCargoVanPose = CampaignVanHub.Active.GetRequiredMissionCargoVanPose(1);
			GameObject gameObject2 = UnityEngine.Object.Instantiate(gameObject, requiredMissionCargoVanPose.position, requiredMissionCargoVanPose.rotation);
			gameObject2.name = "Replacement Fuse";
			gameObject2.transform.localScale = FuseWorldScale;
			MissionCargoIntegrity component = gameObject2.GetComponent<MissionCargoIntegrity>();
			GrabbableBody component2 = gameObject2.GetComponent<GrabbableBody>();
			NetworkObject component3 = gameObject2.GetComponent<NetworkObject>();
			if (component == null || component2 == null || component3 == null)
			{
				UnityEngine.Object.Destroy(gameObject2);
				Debug.LogError("[TowerFuseObjective] Registered mission cargo prefab is incomplete.", this);
				return false;
			}
			component.PrepareRuntimeFuseServer(objectiveOwnerId);
			Pose pose = GroundRootAtMarker(gameObject2, requiredMissionCargoVanPose);
			gameObject2.transform.SetPositionAndRotation(pose.position, pose.rotation);
			component2.SetResetPose(pose.position, pose.rotation);
			component.RecaptureResetPoseAtCurrentWorldPose();
			component.ApplyPartyCarryTuning((!(levelManager != null)) ? 1 : levelManager.PartySize);
			component3.Spawn(destroyWithScene: true);
			NetworkPoseSnap.SnapIfPresent(gameObject2);
			BindFuse(component);
			return fuseCargo != null;
		}

		private static GameObject FindRegisteredMissionCargoPrefab(NetworkManager manager)
		{
			if (manager == null || manager.NetworkConfig == null || manager.NetworkConfig.Prefabs == null)
			{
				return null;
			}
			foreach (NetworkPrefab prefab in manager.NetworkConfig.Prefabs.Prefabs)
			{
				GameObject gameObject = prefab?.Prefab;
				MissionCargoIntegrity missionCargoIntegrity = ((gameObject != null) ? gameObject.GetComponent<MissionCargoIntegrity>() : null);
				if (missionCargoIntegrity != null && missionCargoIntegrity.AuthoredKind == MissionCargoKind.TowerModule)
				{
					return gameObject;
				}
			}
			return null;
		}

		private void BindFuse(MissionCargoIntegrity integrity)
		{
			if (integrity == null || fuseSocket == null || levelManager == null)
			{
				return;
			}
			GrabbableBody component = integrity.GetComponent<GrabbableBody>();
			if (component == null)
			{
				return;
			}
			fuseCargo = integrity;
			integrity.ApplyPartyCarryTuning(levelManager.PartySize);
			if (ownsRuntimeSocket)
			{
				fuseSocket.ConfigureRuntime(component, fuseSocket.transform.Find("Snap Pose"), fuseSocket.GetComponent<Collider>(), "Halfway Fuse Socket");
				if (!socketRegistered)
				{
					levelManager.RegisterRuntimeRepairSocket(fuseSocket);
					socketRegistered = true;
				}
			}
			else
			{
				fuseSocket.BindDesignatedBodyRuntime(component, "Halfway Fuse Socket");
			}
			RefreshObjectiveSequence();
		}

		private void RefreshObjectiveSequence()
		{
			if (!(topSocket == null) && !(fuseSocket == null))
			{
				InstalledObjectiveVisual installedObjectiveVisual = ((fuseCargo != null) ? fuseCargo.GetComponent<InstalledObjectiveVisual>() : null);
				bool flag = fuseSocket.IsCompleted || (installedObjectiveVisual != null && installedObjectiveVisual.IsInstalled);
				fuseSocket.SetObjectiveAvailable(!flag);
				topSocket.SetObjectiveAvailable(flag);
			}
		}

		private bool TryGetObjectiveOwnerId(out ulong objectiveOwnerId)
		{
			objectiveOwnerId = ulong.MaxValue;
			if (topSocket == null || topSocket.DesignatedRepairBody == null)
			{
				return false;
			}
			NetworkObject component = topSocket.DesignatedRepairBody.GetComponent<NetworkObject>();
			if (component == null || !component.IsSpawned)
			{
				return false;
			}
			objectiveOwnerId = component.NetworkObjectId;
			return true;
		}

		private void HandlePartySizeChanged(int partySize)
		{
			fuseCargo?.ApplyPartyCarryTuning(partySize);
		}

		private void HandleLevelReset()
		{
			topSocket?.SetObjectiveAvailable(available: false);
			fuseSocket?.SetObjectiveAvailable(available: true);
			((topSocket != null && topSocket.DesignatedRepairBody != null) ? topSocket.DesignatedRepairBody.GetComponent<MissionCargoIntegrity>() : null)?.ResetIntegrityServer();
			NetworkManager singleton = NetworkManager.Singleton;
			if (!(fuseCargo == null) && !(singleton == null) && singleton.IsListening && singleton.IsServer)
			{
				if (usesAuthoredFuseCargo)
				{
					fuseCargo.ResetItemServer();
					fuseCargo.ResetIntegrityServer();
					NetworkPoseSnap.SnapIfPresent(fuseCargo.gameObject);
				}
				else if (!(CampaignVanHub.Active == null))
				{
					Pose requiredMissionCargoVanPose = CampaignVanHub.Active.GetRequiredMissionCargoVanPose(1);
					GrabbableBody component = fuseCargo.GetComponent<GrabbableBody>();
					Pose pose = GroundRootAtMarker(fuseCargo.gameObject, requiredMissionCargoVanPose);
					component.SetResetPose(pose.position, pose.rotation);
					fuseCargo.ResetItemServer();
					component.ResetBody();
					fuseCargo.ResetIntegrityServer();
					NetworkPoseSnap.SnapIfPresent(fuseCargo.gameObject);
				}
			}
		}

		private static Pose GroundRootAtMarker(GameObject cargo, Pose marker)
		{
			cargo.transform.SetPositionAndRotation(marker.position, marker.rotation);
			Physics.SyncTransforms();
			Collider[] componentsInChildren = cargo.GetComponentsInChildren<Collider>(includeInactive: true);
			bool flag = false;
			Bounds bounds = default;
			foreach (Collider collider in componentsInChildren)
			{
				if (!(collider == null) && !collider.isTrigger && collider.enabled)
				{
					if (!flag)
					{
						bounds = collider.bounds;
						flag = true;
					}
					else
					{
						bounds.Encapsulate(collider.bounds);
					}
				}
			}
			float num = (flag ? (marker.position.y + 0.035f - bounds.min.y) : 0.2f);
			return new Pose(marker.position + Vector3.up * num, marker.rotation);
		}

		private static RepairSocket BuildHalfwayFuseSocket(RepairSocket top)
		{
			Transform transform = ResolveTowerRoot(top.transform);
			Vector3 position = top.transform.position;
			Vector3 position2 = Vector3.Lerp(new Vector3(position.x, transform.position.y, position.z), position, 0.52f) + transform.forward * 0.85f;
			GameObject gameObject = new GameObject("Halfway Fuse Socket");
			gameObject.transform.SetParent(transform, worldPositionStays: true);
			gameObject.transform.SetPositionAndRotation(position2, transform.rotation);
			BoxCollider boxCollider = gameObject.AddComponent<BoxCollider>();
			boxCollider.isTrigger = true;
			boxCollider.size = new Vector3(1.25f, 1.25f, 1.15f);
			Transform transform2 = new GameObject("Snap Pose").transform;
			transform2.SetParent(gameObject.transform, worldPositionStays: false);
			GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
			obj.name = "Fuse Box Housing";
			obj.transform.SetParent(gameObject.transform, worldPositionStays: false);
			obj.transform.localPosition = new Vector3(0f, 0f, 0.27f);
			obj.transform.localScale = new Vector3(1f, 0.9f, 0.16f);
			Collider component = obj.GetComponent<Collider>();
			if (component != null)
			{
				component.enabled = false;
			}
			Renderer component2 = obj.GetComponent<Renderer>();
			Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
			if (component2 != null && shader != null)
			{
				Color color = new Color(0.16f, 0.18f, 0.2f);
				Material material = new Material(shader)
				{
					color = color
				};
				if (material.HasProperty("_BaseColor"))
				{
					material.SetColor("_BaseColor", color);
				}
				material.SetFloat("_Smoothness", 0.12f);
				component2.material = material;
			}
			RepairSocket repairSocket = gameObject.AddComponent<RepairSocket>();
			repairSocket.ConfigureRuntime(null, transform2, boxCollider, "Halfway Fuse Socket");
			return repairSocket;
		}

		private static RepairSocket FindNamedAuthoredFuseSocket(RepairSocket[] authoredSockets, RepairSocket top)
		{
			foreach (RepairSocket repairSocket in authoredSockets)
			{
				if (!(repairSocket == null) && !(repairSocket == top))
				{
					MissionCargoIntegrity missionCargoIntegrity = ((repairSocket.DesignatedRepairBody != null) ? repairSocket.DesignatedRepairBody.GetComponent<MissionCargoIntegrity>() : null);
					if (missionCargoIntegrity != null && missionCargoIntegrity.AuthoredKind == MissionCargoKind.ReplacementFuse)
					{
						return repairSocket;
					}
					if (repairSocket.name.IndexOf("fuse", StringComparison.OrdinalIgnoreCase) >= 0 || repairSocket.ObjectiveName.IndexOf("fuse", StringComparison.OrdinalIgnoreCase) >= 0)
					{
						return repairSocket;
					}
				}
			}
			return null;
		}

		private static Transform ResolveTowerRoot(Transform socket)
		{
			Transform transform = socket;
			while (transform.parent != null)
			{
				if (transform.name.StartsWith("Cell Tower", StringComparison.Ordinal))
				{
					return transform;
				}
				transform = transform.parent;
			}
			return transform;
		}
	}
}
