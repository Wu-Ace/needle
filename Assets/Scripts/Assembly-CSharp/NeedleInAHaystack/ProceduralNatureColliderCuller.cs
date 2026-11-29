using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal sealed class ProceduralNatureColliderCuller : MonoBehaviour
	{
		private const float ActiveRadius = 44f;

		private const float RefreshInterval = 0.25f;

		private Collider[] colliders = Array.Empty<Collider>();

		private Vector3[] centers = Array.Empty<Vector3>();

		private readonly List<PhysicsPlayerController> activePlayers = new List<PhysicsPlayerController>(6);

		private float nextRefreshAt;

		private const float HayDomeDiscoveryRetrySeconds = 0.5f;

		private HayDomeRenderer activeHayDome;

		private HayDomeFoliageFootprint activeHayFootprint;

		private float nextHayDomeDiscoveryAt;

		private readonly HashSet<int> stormRemovedColliders = new HashSet<int>();

		public void Configure(IReadOnlyList<Collider> configured)
		{
			stormRemovedColliders.Clear();
			int num = configured?.Count ?? 0;
			colliders = new Collider[num];
			centers = new Vector3[num];
			for (int i = 0; i < num; i++)
			{
				Collider collider = configured[i];
				colliders[i] = collider;
				centers[i] = ((collider != null) ? collider.bounds.center : Vector3.zero);
				if (collider != null)
				{
					collider.enabled = false;
				}
			}
			nextRefreshAt = 0f;
		}

		private void Update()
		{
			RefreshActiveHayFootprint();
			if (Time.unscaledTime < nextRefreshAt)
			{
				return;
			}
			nextRefreshAt = Time.unscaledTime + 0.25f;
			PhysicsPlayerController.CopySpawnedPlayers(activePlayers);
			float num = 1936f;
			for (int i = 0; i < colliders.Length; i++)
			{
				if (colliders[i] == null)
				{
					continue;
				}
				bool nearby = false;
				for (int j = 0; j < activePlayers.Count; j++)
				{
					PhysicsPlayerController physicsPlayerController = activePlayers[j];
					if (physicsPlayerController != null && (physicsPlayerController.transform.position - centers[i]).sqrMagnitude <= num)
					{
						nearby = true;
						break;
					}
				}
				SetColliderActive(i, nearby);
			}
		}

		internal void SetStormTreeRemoved(Vector3 treePosition, bool removed)
		{
			for (int i = 0; i < centers.Length; i++)
			{
				if (colliders[i] == null || Vector3.ProjectOnPlane(colliders[i].transform.position - treePosition, Vector3.up).sqrMagnitude > 0.01f)
				{
					continue;
				}
				if (removed)
				{
					stormRemovedColliders.Add(i);
					if (colliders[i] != null)
					{
						colliders[i].enabled = false;
					}
				}
				else
				{
					stormRemovedColliders.Remove(i);
				}
			}
			nextRefreshAt = 0f;
		}

		private void SetColliderActive(int index, bool nearby)
		{
			Collider collider = colliders[index];
			if (collider == null)
			{
				return;
			}
			if (stormRemovedColliders.Contains(index) || activeHayFootprint.Contains(centers[index]))
			{
				if (collider.enabled)
				{
					collider.enabled = false;
				}
			}
			else if (collider.enabled != nearby)
			{
				collider.enabled = nearby;
			}
		}

		private void RefreshActiveHayFootprint()
		{
			HayDomeFoliageFootprint hayDomeFoliageFootprint = activeHayFootprint;
			if (activeHayDome == null || !activeHayDome.isActiveAndEnabled || !activeHayDome.ClearsTerrainFoliage)
			{
				activeHayDome = null;
				if (Time.unscaledTime < nextHayDomeDiscoveryAt)
				{
					activeHayFootprint = default;
					if (hayDomeFoliageFootprint.IsValid)
					{
						nextRefreshAt = 0f;
					}
					return;
				}
				nextHayDomeDiscoveryAt = Time.unscaledTime + 0.5f;
				activeHayDome = UnityEngine.Object.FindFirstObjectByType<HayDomeRenderer>(FindObjectsInactive.Exclude);
				if (activeHayDome != null && (!activeHayDome.ClearsTerrainFoliage || activeHayDome.gameObject.scene != base.gameObject.scene))
				{
					activeHayDome = null;
				}
			}
			activeHayFootprint = ((activeHayDome != null && activeHayDome.isActiveAndEnabled) ? HayDomeFoliageFootprint.Create(activeHayDome.Layout.center, activeHayDome.Layout.radius) : default(HayDomeFoliageFootprint));
			if (!hayDomeFoliageFootprint.ApproximatelyEquals(activeHayFootprint))
			{
				nextRefreshAt = 0f;
			}
		}
	}
}
