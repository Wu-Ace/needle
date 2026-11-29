using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(-1200)]
	[DisallowMultipleComponent]
	public sealed class OutdoorTowerZone : MonoBehaviour
	{
		[SerializeField]
		[Min(0f)]
		private int zoneIndex;

		[SerializeField]
		private string displayName = "Tower Site";

		[SerializeField]
		private GameLevelManager levelManager;

		[SerializeField]
		private Transform gameplayContentRoot;

		[SerializeField]
		private GameObject playerSpawnRoot;

		[SerializeField]
		private Transform navigationWaypoint;

		[SerializeField]
		private Transform mapRewardSpawn;

		[SerializeField]
		private RepairSocket repairSocket;

		private readonly Dictionary<Renderer, bool> authoredRendererStates = new Dictionary<Renderer, bool>();

		private readonly Dictionary<Collider, bool> authoredColliderStates = new Dictionary<Collider, bool>();

		private GrabbableBody[] grabbables = Array.Empty<GrabbableBody>();

		private HandheldItem[] handheldItems = Array.Empty<HandheldItem>();

		private VehicleCrane[] vehicleCranes = Array.Empty<VehicleCrane>();

		private OutdoorTowerZoneState runtimeState;

		public int ZoneIndex => zoneIndex;

		public string DisplayName
		{
			get
			{
				if (!string.IsNullOrWhiteSpace(displayName))
				{
					return displayName;
				}
				return $"Tower {zoneIndex + 1}";
			}
		}

		public GameLevelManager LevelManager => levelManager;

		public Vector3 NavigationPosition
		{
			get
			{
				if (!(navigationWaypoint != null))
				{
					return base.transform.position;
				}
				return navigationWaypoint.position;
			}
		}

		public Pose MapRewardPose
		{
			get
			{
				if (!(mapRewardSpawn != null))
				{
					return new Pose(NavigationPosition + Vector3.up, Quaternion.identity);
				}
				return new Pose(mapRewardSpawn.position, mapRewardSpawn.rotation);
			}
		}

		public OutdoorTowerZoneState RuntimeState => runtimeState;

		public event Action<OutdoorTowerZone> Completed;

		private void Awake()
		{
			ResolveContent();
			CaptureAuthoredPresentation();
		}

		private void OnEnable()
		{
			if (levelManager != null)
			{
				levelManager.LevelCompleted -= HandleLevelCompleted;
				levelManager.LevelCompleted += HandleLevelCompleted;
			}
		}

		private void OnDisable()
		{
			if (levelManager != null)
			{
				levelManager.LevelCompleted -= HandleLevelCompleted;
			}
		}

		private void LateUpdate()
		{
			if (runtimeState != OutdoorTowerZoneState.Active)
			{
				RefreshPresentationInventory();
				ApplyPresentation(runtimeState == OutdoorTowerZoneState.Completed, collide: false);
			}
		}

		public void Configure(int index, string title, GameLevelManager manager, Transform contentRoot, GameObject spawns, Transform waypoint, Transform rewardSpawn, RepairSocket socket)
		{
			zoneIndex = Mathf.Max(0, index);
			displayName = (string.IsNullOrWhiteSpace(title) ? $"Tower {zoneIndex + 1}" : title.Trim());
			levelManager = manager;
			gameplayContentRoot = contentRoot;
			playerSpawnRoot = spawns;
			navigationWaypoint = waypoint;
			mapRewardSpawn = rewardSpawn;
			repairSocket = socket;
			ResolveContent();
			CaptureAuthoredPresentation();
		}

		public void ApplyReplicatedState(OutdoorTowerZoneState state)
		{
			runtimeState = state;
			RefreshPresentationInventory();
			bool render = state != OutdoorTowerZoneState.Future;
			ApplyPresentation(render, state == OutdoorTowerZoneState.Active);
			if (repairSocket != null)
			{
				Collider component = repairSocket.GetComponent<Collider>();
				if (component != null)
				{
					component.enabled = state == OutdoorTowerZoneState.Active;
				}
			}
			if (playerSpawnRoot != null)
			{
				playerSpawnRoot.SetActive(state == OutdoorTowerZoneState.Active);
			}
			if (state != OutdoorTowerZoneState.Active)
			{
				ApplyServerBodyState(dynamic: false);
			}
		}

		public void PrepareActiveServer(int partySize)
		{
			ResetVehicleCranesServer();
			if (levelManager != null)
			{
				levelManager.InitializeLevel(partySize);
			}
			ApplyServerBodyState(dynamic: true);
			ApplyReplicatedState(OutdoorTowerZoneState.Active);
		}

		public void PrepareFutureServer(int partySize, bool resetContent)
		{
			ResetVehicleCranesServer();
			if (resetContent && levelManager != null)
			{
				levelManager.InitializeLevel(partySize);
			}
			ApplyServerBodyState(dynamic: false);
			ApplyReplicatedState(OutdoorTowerZoneState.Future);
		}

		public void CompleteServer()
		{
			ResetVehicleCranesServer();
			for (int i = 0; i < handheldItems.Length; i++)
			{
				if (handheldItems[i] != null)
				{
					handheldItems[i].ResetItemServer();
				}
			}
			for (int j = 0; j < grabbables.Length; j++)
			{
				if (grabbables[j] != null)
				{
					grabbables[j].ReleaseAllPoints();
				}
			}
			ApplyServerBodyState(dynamic: false);
			ApplyReplicatedState(OutdoorTowerZoneState.Completed);
		}

		private void ResolveContent()
		{
			if (levelManager == null)
			{
				levelManager = GetComponent<GameLevelManager>();
			}
			if (!(gameplayContentRoot != null))
			{
				return;
			}
			grabbables = gameplayContentRoot.GetComponentsInChildren<GrabbableBody>(includeInactive: true);
			HandheldItem[] componentsInChildren = gameplayContentRoot.GetComponentsInChildren<HandheldItem>(includeInactive: true);
			List<HandheldItem> list = new List<HandheldItem>(componentsInChildren.Length);
			foreach (HandheldItem handheldItem in componentsInChildren)
			{
				if (handheldItem != null && handheldItem.IsAvailableAsHandheld)
				{
					list.Add(handheldItem);
				}
			}
			handheldItems = list.ToArray();
			vehicleCranes = gameplayContentRoot.GetComponentsInChildren<VehicleCrane>(includeInactive: true);
		}

		private void ResetVehicleCranesServer()
		{
			for (int i = 0; i < vehicleCranes.Length; i++)
			{
				if (vehicleCranes[i] != null)
				{
					vehicleCranes[i].ResetCraneServer();
				}
			}
		}

		private void HandleLevelCompleted()
		{
			Completed?.Invoke(this);
		}

		private void CaptureAuthoredPresentation()
		{
			authoredRendererStates.Clear();
			authoredColliderStates.Clear();
			RefreshPresentationInventory();
		}

		private void RefreshPresentationInventory()
		{
			if (gameplayContentRoot == null)
			{
				return;
			}
			Renderer[] componentsInChildren = gameplayContentRoot.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				if (renderer != null && !authoredRendererStates.ContainsKey(renderer))
				{
					authoredRendererStates.Add(renderer, renderer.enabled);
				}
			}
			Collider[] componentsInChildren2 = gameplayContentRoot.GetComponentsInChildren<Collider>(includeInactive: true);
			foreach (Collider collider in componentsInChildren2)
			{
				if (collider != null && !authoredColliderStates.ContainsKey(collider))
				{
					authoredColliderStates.Add(collider, collider.enabled);
				}
			}
		}

		private void ApplyPresentation(bool render, bool collide)
		{
			foreach (KeyValuePair<Renderer, bool> authoredRendererState in authoredRendererStates)
			{
				if (authoredRendererState.Key != null)
				{
					authoredRendererState.Key.enabled = render && authoredRendererState.Value;
				}
			}
			foreach (KeyValuePair<Collider, bool> authoredColliderState in authoredColliderStates)
			{
				if (authoredColliderState.Key != null)
				{
					authoredColliderState.Key.enabled = collide && authoredColliderState.Value;
				}
			}
		}

		private void ApplyServerBodyState(bool dynamic)
		{
			for (int i = 0; i < grabbables.Length; i++)
			{
				SetBodyDynamic((grabbables[i] != null) ? grabbables[i].Body : null, dynamic);
			}
			for (int j = 0; j < handheldItems.Length; j++)
			{
				SetBodyDynamic((handheldItems[j] != null) ? handheldItems[j].Body : null, dynamic);
			}
		}

		private static void SetBodyDynamic(Rigidbody body, bool dynamic)
		{
			if (!(body == null))
			{
				if (!body.isKinematic)
				{
					body.linearVelocity = Vector3.zero;
					body.angularVelocity = Vector3.zero;
				}
				body.isKinematic = !dynamic;
				body.useGravity = dynamic;
				if (dynamic)
				{
					body.WakeUp();
				}
			}
		}
	}
}
