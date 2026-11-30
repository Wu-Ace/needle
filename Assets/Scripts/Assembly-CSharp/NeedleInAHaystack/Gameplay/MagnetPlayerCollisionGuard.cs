using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DefaultExecutionOrder(19000)]
	internal sealed class MagnetPlayerCollisionGuard : MonoBehaviour
	{
		private readonly List<(Collider item, Collider player)> pairs = new List<(Collider, Collider)>();

		private readonly List<PhysicsPlayerController> players = new List<PhysicsPlayerController>();

		private readonly List<(Collider item, Collider obstacle)> obstacles = new List<(Collider, Collider)>();

		private readonly List<Collider> itemColliders = new List<Collider>();

		private Collider[] nearby = new Collider[32];

		private float protectedUntil;

		private float nextScan;

		internal static void Protect(GameObject item)
		{
			MagnetPlayerCollisionGuard magnetPlayerCollisionGuard = item.GetComponent<MagnetPlayerCollisionGuard>() ?? item.AddComponent<MagnetPlayerCollisionGuard>();
			magnetPlayerCollisionGuard.enabled = true;
			magnetPlayerCollisionGuard.protectedUntil = Time.unscaledTime + 0.35f;
			magnetPlayerCollisionGuard.ProtectObstacles();
			if (Time.unscaledTime < magnetPlayerCollisionGuard.nextScan)
			{
				return;
			}
			magnetPlayerCollisionGuard.nextScan = Time.unscaledTime + 0.25f;
			PhysicsPlayerController.CopySpawnedPlayers(magnetPlayerCollisionGuard.players);
			foreach (PhysicsPlayerController player in magnetPlayerCollisionGuard.players)
			{
				if (player != null && player.gameObject.scene == item.scene)
				{
					magnetPlayerCollisionGuard.ProtectAgainst(player.GetComponent<CapsuleCollider>());
				}
			}
		}

		internal void ProtectAgainst(Collider player)
		{
			if (player == null)
			{
				return;
			}
			Rigidbody component = GetComponent<Rigidbody>();
			Collider[] componentsInChildren = GetComponentsInChildren<Collider>(includeInactive: true);
			foreach (Collider collider in componentsInChildren)
			{
				if (collider == player || collider.attachedRigidbody != component)
				{
					continue;
				}
				bool flag = false;
				foreach (var pair in pairs)
				{
					if (pair.item == collider && pair.player == player)
					{
						flag = true;
						break;
					}
				}
				if (!flag && !Physics.GetIgnoreCollision(collider, player))
				{
					pairs.Add((collider, player));
					Physics.IgnoreCollision(collider, player, ignore: true);
				}
			}
		}

		private void FixedUpdate()
		{
			bool flag = Time.unscaledTime < protectedUntil;
			if (flag)
			{
				ProtectObstacles();
			}
			else
			{
				RestoreObstacles();
			}
			bool flag2 = GetComponent<HandheldItem>()?.IsHeld ?? false;
			for (int num = pairs.Count - 1; num >= 0; num--)
			{
				(Collider, Collider) tuple = pairs[num];
				if (tuple.Item1 == null || tuple.Item2 == null)
				{
					pairs.RemoveAt(num);
				}
				else
				{
					TwoHandGrabController component = tuple.Item2.GetComponent<TwoHandGrabController>();
					GrabbableBody component2 = GetComponent<GrabbableBody>();
					bool flag3 = component != null && component2 != null && (component.IsHoldingGrabbableOwner(component2) || component.IsHoldingGrabbableServer(component2));
					Bounds bounds = tuple.Item2.bounds;
					bounds.Expand(0.15f);
					if ((flag | flag2 | flag3) || (tuple.Item1.enabled && tuple.Item2.enabled && bounds.Intersects(tuple.Item1.bounds)))
					{
						if (!Physics.GetIgnoreCollision(tuple.Item1, tuple.Item2))
						{
							Physics.IgnoreCollision(tuple.Item1, tuple.Item2, ignore: true);
						}
					}
					else
					{
						Physics.IgnoreCollision(tuple.Item1, tuple.Item2, ignore: false);
						pairs.RemoveAt(num);
					}
				}
			}
			if (!flag && pairs.Count == 0)
			{
				base.enabled = false;
			}
		}

		private void OnDisable()
		{
			RestoreObstacles();
			foreach (var pair in pairs)
			{
				if (pair.item != null && pair.player != null)
				{
					Physics.IgnoreCollision(pair.item, pair.player, ignore: false);
				}
			}
			pairs.Clear();
		}

		private void ProtectObstacles()
		{
			Rigidbody component = GetComponent<Rigidbody>();
			if (component == null)
			{
				return;
			}
			GetComponentsInChildren(includeInactive: true, itemColliders);
			Vector3 vector = (component.isKinematic ? Vector3.zero : (component.linearVelocity * Time.fixedDeltaTime));
			foreach (Collider itemCollider in itemColliders)
			{
				if (itemCollider == null || !itemCollider.enabled || itemCollider.isTrigger || itemCollider.attachedRigidbody != component)
				{
					continue;
				}
				Bounds bounds = itemCollider.bounds;
				bounds.Encapsulate(new Bounds(bounds.center + vector, bounds.size));
				bounds.Expand(0.2f);
				int num;
				while (true)
				{
					num = Physics.OverlapBoxNonAlloc(bounds.center, bounds.extents, nearby, Quaternion.identity, -1, QueryTriggerInteraction.Ignore);
					if (num < nearby.Length)
					{
						break;
					}
					Array.Resize(ref nearby, nearby.Length * 2);
				}
				for (int i = 0; i < num; i++)
				{
					Collider collider = nearby[i];
					if (!(collider == null) && !(collider is TerrainCollider) && !(collider.attachedRigidbody == component) && !(collider.GetComponentInParent<PhysicsPlayerController>() != null) && !Physics.GetIgnoreCollision(itemCollider, collider))
					{
						Physics.IgnoreCollision(itemCollider, collider, ignore: true);
						obstacles.Add((itemCollider, collider));
					}
				}
			}
		}

		private void RestoreObstacles()
		{
			foreach (var obstacle in obstacles)
			{
				if (obstacle.item != null && obstacle.obstacle != null)
				{
					Physics.IgnoreCollision(obstacle.item, obstacle.obstacle, ignore: false);
				}
			}
			obstacles.Clear();
		}
	}
}
