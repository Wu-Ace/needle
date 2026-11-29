using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class HayBalerStationMarker : MonoBehaviour
	{
		[SerializeField]
		private Collider interactionCollider;

		[SerializeField]
		private Collider depositCollider;

		[SerializeField]
		private HayShredderOutputVfx outputVfx;

		private HayShredderGateMotion gateMotion;

		private HayInventoryWorldItem owningMachine;

		private bool machineResolved;

		private Transform payoutHole;

		private float payoutHoleRetryAt;

		private static readonly List<HayBalerStationMarker> EnabledStations = new List<HayBalerStationMarker>();

		public Collider InteractionCollider
		{
			get
			{
				if (!(interactionCollider != null))
				{
					return GetComponent<Collider>();
				}
				return interactionCollider;
			}
		}

		public Collider DepositCollider => depositCollider;

		public bool HasPower
		{
			get
			{
				if (!machineResolved)
				{
					owningMachine = GetComponentInParent<HayInventoryWorldItem>();
					machineResolved = true;
				}
				HayInventoryWorldItem hayInventoryWorldItem = owningMachine;
				if (hayInventoryWorldItem != null && hayInventoryWorldItem.Tool == HayTool.Shredder && hayInventoryWorldItem.ToolActive)
				{
					return hayInventoryWorldItem.HasPower;
				}
				return false;
			}
		}

		public Vector3 PayoutWorldPosition
		{
			get
			{
				Transform transform = ((base.transform.parent != null) ? base.transform.parent : base.transform);
				if (payoutHole == null && Time.unscaledTime >= payoutHoleRetryAt)
				{
					payoutHole = FindNamedChild(transform, "Shredder Intake Hole");
					payoutHoleRetryAt = Time.unscaledTime + 2f;
				}
				Transform transform2 = payoutHole;
				if (transform2 != null)
				{
					return transform2.position + transform.up * 0.16f;
				}
				if (TryGetIntakeTravelPath(base.transform.position, out var _, out var holePoint, out var _))
				{
					return holePoint + transform.up * 0.16f;
				}
				return base.transform.position + base.transform.up * 0.35f;
			}
		}

		public Vector3 PigEjectWorldPosition
		{
			get
			{
				Transform transform = ((base.transform.parent != null) ? base.transform.parent : base.transform);
				Transform transform2 = FindNamedChild(transform, "Processed Hay Top Output");
				if (transform2 != null)
				{
					return transform2.position;
				}
				Renderer[] componentsInChildren = transform.GetComponentsInChildren<Renderer>(includeInactive: true);
				float num = float.NegativeInfinity;
				Vector3 vector = transform.position;
				foreach (Renderer renderer in componentsInChildren)
				{
					if (!(renderer == null) && renderer.enabled)
					{
						Bounds bounds = renderer.bounds;
						if (!(bounds.max.y <= num))
						{
							num = bounds.max.y;
							vector = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
						}
					}
				}
				if (!float.IsNegativeInfinity(num))
				{
					return vector + transform.up * 0.08f;
				}
				return transform.position + transform.up * 2.5f;
			}
		}

		public Vector3 PigEjectWorldNormal
		{
			get
			{
				Transform transform = ((base.transform.parent != null) ? base.transform.parent : base.transform);
				Transform transform2 = FindNamedChild(transform, "Processed Hay Top Output");
				if (!(transform2 != null))
				{
					return transform.up;
				}
				return transform2.up;
			}
		}

		internal static List<HayBalerStationMarker> Enabled => EnabledStations;

		private void OnEnable()
		{
			if (!EnabledStations.Contains(this))
			{
				EnabledStations.Add(this);
			}
		}

		private void OnDisable()
		{
			EnabledStations.Remove(this);
		}

		private void Awake()
		{
			DisableDecorativeOverheadColliders();
			MakeInteractionVolumeNonBlocking();
			EnsureDepositZone();
			PrepareGateMotion();
		}

		private void Reset()
		{
			interactionCollider = GetComponent<Collider>();
		}

		private void OnValidate()
		{
			if (interactionCollider == null)
			{
				interactionCollider = GetComponent<Collider>();
			}
		}

		public void Configure(Collider configuredCollider)
		{
			interactionCollider = ((configuredCollider != null) ? configuredCollider : GetComponent<Collider>());
		}

		public void ConfigureDeposit(Collider configuredInteractionCollider, Collider configuredDepositCollider, HayShredderOutputVfx configuredOutputVfx = null)
		{
			interactionCollider = ((configuredInteractionCollider != null) ? configuredInteractionCollider : GetComponent<Collider>());
			depositCollider = configuredDepositCollider;
			outputVfx = configuredOutputVfx;
			EnsureDepositZone();
		}

		public void PlayProcessedHay(int credits)
		{
			ResolveOutputVfx();
			outputVfx?.PlayProcessedHay(credits);
		}

		public void PlayIntakeAccepted(Vector3 sourceWorld)
		{
			if (gateMotion == null)
			{
				PrepareGateMotion();
			}
			gateMotion?.Play();
			if (TryGetIntakeTravelPath(sourceWorld, out var _, out var holePoint, out var _))
			{
				GameplayVfxRouter.Play(GameplayVfxEvent.ContactPuff, holePoint, base.transform.up, 0.24f);
			}
		}

		public bool TryGetIntakeTravelPath(Vector3 sourceWorld, out Vector3 trayPoint, out Vector3 holePoint, out Vector3 hiddenExit)
		{
			Transform transform = ((base.transform.parent != null) ? base.transform.parent : base.transform);
			Collider collider = FindIntakeSurface((DepositCollider != null) ? DepositCollider : InteractionCollider);
			if (collider == null)
			{
				trayPoint = (holePoint = (hiddenExit = sourceWorld));
				return false;
			}
			Transform transform2 = FindNamedChild(transform, "Shredder Intake Hole");
			Bounds bounds = collider.bounds;
			Vector3 vector = transform.InverseTransformPoint(sourceWorld);
			Vector3 vector2 = transform.InverseTransformPoint(bounds.center);
			Vector3 vector3 = transform.InverseTransformVector(bounds.extents);
			vector3 = new Vector3(Mathf.Abs(vector3.x), Mathf.Abs(vector3.y), Mathf.Abs(vector3.z));
			float num = vector2.y + vector3.y + 0.035f;
			float x = Mathf.Clamp(vector.x, vector2.x - vector3.x * 0.82f, vector2.x + vector3.x * 0.82f);
			float z = Mathf.Clamp(vector.z, vector2.z - vector3.z * 0.15f, vector2.z + vector3.z * 0.78f);
			trayPoint = transform.TransformPoint(new Vector3(x, num, z));
			if (transform2 != null)
			{
				holePoint = transform2.position;
			}
			else
			{
				holePoint = transform.TransformPoint(new Vector3(x, num + 0.015f, vector2.z - vector3.z * 0.7f));
			}
			hiddenExit = holePoint - transform.up * 0.72f - transform.forward * 0.12f;
			return true;
		}

		private void ResolveOutputVfx()
		{
			if (!(outputVfx != null))
			{
				Transform transform = ((base.transform.parent != null) ? base.transform.parent : base.transform);
				outputVfx = transform.GetComponentInChildren<HayShredderOutputVfx>(includeInactive: true);
			}
		}

		private void PrepareGateMotion()
		{
			Transform transform = ((base.transform.parent != null) ? base.transform.parent : base.transform);
			Transform transform2 = FindNamedChild(transform, "Shredder Intake Gate") ?? FindNamedChild(transform, "Bottom Intake Tray");
			if (!(transform2 == null))
			{
				gateMotion = transform.GetComponent<HayShredderGateMotion>();
				if (gateMotion == null)
				{
					gateMotion = transform.gameObject.AddComponent<HayShredderGateMotion>();
				}
				gateMotion.Configure(transform2);
			}
		}

		private static Transform FindNamedChild(Transform root, string childName)
		{
			if (root == null)
			{
				return null;
			}
			Transform[] componentsInChildren = root.GetComponentsInChildren<Transform>(includeInactive: true);
			foreach (Transform transform in componentsInChildren)
			{
				if (transform != null && transform.name.Equals(childName, StringComparison.OrdinalIgnoreCase))
				{
					return transform;
				}
			}
			return null;
		}

		private void EnsureDepositZone()
		{
			if (!Application.isPlaying)
			{
				return;
			}
			if (depositCollider != null)
			{
				depositCollider.isTrigger = true;
				(depositCollider.GetComponent<HayBalerDepositZone>() ?? depositCollider.gameObject.AddComponent<HayBalerDepositZone>()).Configure(this);
				return;
			}
			Collider collider = InteractionCollider;
			if (!(collider == null))
			{
				Collider collider2 = FindIntakeSurface(collider);
				Transform parent = ((base.transform.parent != null) ? base.transform.parent : base.transform);
				GameObject obj = new GameObject("Hay Deposit Trigger");
				obj.layer = base.gameObject.layer;
				obj.transform.SetParent(parent, worldPositionStays: true);
				Bounds bounds = collider2.bounds;
				Vector3 position = bounds.center + Vector3.up * (bounds.extents.y + 0.2652f);
				obj.transform.SetPositionAndRotation(position, collider2.transform.rotation);
				BoxCollider boxCollider = obj.AddComponent<BoxCollider>();
				boxCollider.isTrigger = true;
				boxCollider.size = new Vector3(Mathf.Max(1.1f, bounds.size.x * 1.04f), 0.78f, Mathf.Max(0.72f, bounds.size.z * 1.04f));
				depositCollider = boxCollider;
				obj.AddComponent<HayBalerDepositZone>().Configure(this);
			}
		}

		private Collider FindIntakeSurface(Collider fallback)
		{
			Collider[] componentsInChildren = ((base.transform.parent != null) ? base.transform.parent : base.transform).GetComponentsInChildren<Collider>(includeInactive: true);
			foreach (Collider collider in componentsInChildren)
			{
				if (collider != null && collider.name.IndexOf("Bottom Intake", StringComparison.OrdinalIgnoreCase) >= 0)
				{
					return collider;
				}
			}
			foreach (Collider collider2 in componentsInChildren)
			{
				if (collider2 != null && !collider2.isTrigger && collider2.name.IndexOf("Shredder Intake", StringComparison.OrdinalIgnoreCase) >= 0)
				{
					return collider2;
				}
			}
			return fallback;
		}

		private void DisableDecorativeOverheadColliders()
		{
			Transform[] componentsInChildren = ((base.transform.parent != null) ? base.transform.parent : base.transform).GetComponentsInChildren<Transform>(includeInactive: true);
			foreach (Transform transform in componentsInChildren)
			{
				if (transform == null)
				{
					continue;
				}
				bool flag = transform.name.IndexOf("Baler Wheel", StringComparison.OrdinalIgnoreCase) >= 0;
				bool flag2 = transform.name.IndexOf("Baler Chute", StringComparison.OrdinalIgnoreCase) >= 0;
				bool flag3 = transform.name.IndexOf("Shredder Intake Shell", StringComparison.OrdinalIgnoreCase) >= 0;
				if (flag || flag2 || flag3)
				{
					Collider[] components = transform.GetComponents<Collider>();
					for (int j = 0; j < components.Length; j++)
					{
						components[j].enabled = false;
					}
				}
			}
		}

		private void MakeInteractionVolumeNonBlocking()
		{
			Collider collider = InteractionCollider;
			if (!(collider == null))
			{
				collider.enabled = true;
				collider.isTrigger = true;
			}
		}
	}
}
