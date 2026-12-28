using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class AnimalToolCombat
	{
		private sealed class Target
		{
			internal NetworkBehaviour Actor;

			internal IAnimalToolTarget Receiver;

			internal Collider[] Shapes;
		}

		private static readonly Dictionary<NetworkBehaviour, Target> Targets = new Dictionary<NetworkBehaviour, Target>();

		private static readonly RaycastHit[] Blockers = new RaycastHit[64];

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void Reset()
		{
			Targets.Clear();
		}

		internal static void Register(NetworkBehaviour actor)
		{
			if (actor is IAnimalToolTarget receiver)
			{
				Targets[actor] = new Target
				{
					Actor = actor,
					Receiver = receiver,
					Shapes = actor.GetComponentsInChildren<Collider>(includeInactive: true)
				};
			}
		}

		internal static void Unregister(NetworkBehaviour actor)
		{
			Targets.Remove(actor);
		}

		internal static bool IsWeapon(HayTool tool)
		{
			if (tool != HayTool.Shovel && tool != HayTool.Pitchfork)
			{
				return tool == HayTool.Laser;
			}
			return true;
		}

		internal static Ray OwnerAim(PhysicsPlayerController player)
		{
			Transform transform = ((player.ViewCamera != null) ? player.ViewCamera.transform : null);
			if (!(transform != null))
			{
				return new Ray(player.ServerEyePosition, player.ServerViewRotation * Vector3.forward);
			}
			return new Ray(transform.position, transform.forward);
		}

		internal static int Damage(HayTool tool)
		{
			return tool switch
			{
				HayTool.Hands => 2,
                HayTool.Katana => 5,
                HayTool.Shovel => 4, 
				HayTool.Pitchfork => 7, 
				HayTool.Laser => 20, 
				_ => 0, 
			};
		}

		internal static Vector3 Impulse(HayTool tool, Vector3 direction)
		{
			if (tool == HayTool.Laser)
			{
				return Vector3.zero;
			}
			return Vector3.ProjectOnPlane(direction, Vector3.up).normalized * ((tool == HayTool.Pitchfork) ? 4f : 3.2f) + Vector3.up * 1.4f;
		}

		internal static bool FindTarget(PhysicsPlayerController player, HayTool tool, Ray aim, out IAnimalToolTarget receiver, out Vector3 point, bool snakeMelee = false)
		{
			receiver = null;
			point = default;
			if (player == null || !(IsWeapon(tool) || (snakeMelee && (tool == HayTool.Hands || tool == HayTool.Katana))))
			{
				return false;
			}
			float num = tool switch
			{
				HayTool.Pitchfork => 2.9f, 
				HayTool.Laser => 60f, 
				_ => 2.6f, 
			};
			float num2 = num + 0.35f;
			foreach (Target value in Targets.Values)
			{
				if ((snakeMelee && !(value.Actor is SnakeAgent)) || value.Actor == null || !value.Actor.IsSpawned || !value.Actor.gameObject.activeInHierarchy || value.Actor.gameObject.scene != player.gameObject.scene || !value.Receiver.CanReceiveToolStrike || (value.Actor is HorseNpcItem horseNpcItem && horseNpcItem.RiderClientId == player.OwnerClientId))
				{
					continue;
				}
				Vector3 vector = value.Actor.transform.position;
				float num3 = float.PositiveInfinity;
				bool flag = false;
				Collider[] shapes = value.Shapes;
				foreach (Collider collider in shapes)
				{
					if (!(collider == null) && collider.enabled && collider.gameObject.activeInHierarchy && (!collider.isTrigger || value.Actor is SnakeAgent))
					{
						flag = true;
						float distance = Mathf.Clamp(Vector3.Dot(collider.bounds.center - aim.origin, aim.direction), 0f, num);
						Vector3 point2 = aim.GetPoint(distance);
						Vector3 vector2 = ((collider is MeshCollider { convex: false }) ? collider.bounds.ClosestPoint(point2) : collider.ClosestPoint(point2));
						float sqrMagnitude = (vector2 - point2).sqrMagnitude;
						if (sqrMagnitude < num3)
						{
							num3 = sqrMagnitude;
							vector = vector2;
						}
					}
				}
				float num4 = Vector3.Dot(vector - aim.origin, aim.direction);
				if (!(num4 < 0f) && !(num4 > num) && !(num4 >= num2))
				{
					if (!flag)
					{
						num3 = (vector - aim.GetPoint(num4)).sqrMagnitude;
					}
					if (!(num3 > 0.122499995f) && HasClearContact(player.transform, value.Actor.transform, aim.origin, vector))
					{
						num2 = num4;
						point = vector;
						receiver = value.Receiver;
					}
				}
			}
			return receiver != null;
		}

		internal static bool HasClearContact(Transform player, Transform target, Vector3 origin, Vector3 point)
		{
			Vector3 vector = point - origin;
			if (vector.sqrMagnitude < 0.001f)
			{
				return true;
			}
			int num = Physics.RaycastNonAlloc(origin, vector.normalized, Blockers, vector.magnitude, -1, QueryTriggerInteraction.Ignore);
			if (num == Blockers.Length)
			{
				return false;
			}
			for (int i = 0; i < num; i++)
			{
				Transform transform = Blockers[i].transform;
				if (transform != null && !transform.IsChildOf(player) && !transform.IsChildOf(target))
				{
					return false;
				}
			}
			return true;
		}
	}
}
