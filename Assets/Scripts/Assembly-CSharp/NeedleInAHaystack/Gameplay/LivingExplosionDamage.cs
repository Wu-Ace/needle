using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack.Gameplay
{
	public static class LivingExplosionDamage
	{
		private sealed class Target
		{
			internal NetworkBehaviour Actor;

			internal ILivingExplosionReceiver Receiver;

			internal Collider[] Shapes;
		}

		private static readonly Dictionary<NetworkBehaviour, Target> Targets = new Dictionary<NetworkBehaviour, Target>();

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void Reset()
		{
			Targets.Clear();
		}

		public static void Register(NetworkBehaviour actor)
		{
			AnimalToolCombat.Register(actor);
			if (!(actor == null) && actor.IsServer && actor is ILivingExplosionReceiver receiver)
			{
				Targets[actor] = new Target
				{
					Actor = actor,
					Receiver = receiver,
					Shapes = actor.GetComponentsInChildren<Collider>(includeInactive: true)
				};
			}
		}

		public static void Unregister(NetworkBehaviour actor)
		{
			AnimalToolCombat.Unregister(actor);
			Targets.Remove(actor);
		}

		public static int ApplyServer(Scene scene, Vector3 origin, float radius) => ApplyServer(scene, origin, radius, null);

		internal static int ApplyFarmPrizeServer(Scene scene, Vector3 origin, float radius)
		{
			return ApplyServer(scene, origin, radius, null, farmPrize: true);
		}

		internal static int ApplyServer(Scene scene, Vector3 origin, float radius, Vector3? groundOrigin, bool farmPrize = false)
		{
			if (!float.IsFinite(radius) || radius <= 0f)
			{
				return 0;
			}
			int num = 0;
			List<Target> value;
			using (CollectionPool<List<Target>, Target>.Get(out value))
			{
				value.AddRange(Targets.Values);
				foreach (Target item in value)
				{
					NetworkBehaviour actor = item.Actor;
					if (!(actor == null) && actor.IsSpawned && actor.IsServer && !(actor.gameObject.scene != scene) && (!farmPrize || actor is PigNpcItem) && item.Receiver.IsAliveForExplosion && (Intersects(origin, radius, actor.transform.position, item.Shapes)
						|| (groundOrigin.HasValue && Intersects(groundOrigin.Value, radius, actor.transform.position, item.Shapes))))
					{
						item.Receiver.ReceiveExplosionServer(origin);
						num++;
					}
				}
				return num + RecoveryHayCourier.ApplyExplosionServer(scene, origin, radius, groundOrigin);
			}
		}

		public static bool Intersects(Vector3 origin, float radius, Vector3 fallbackPosition, Collider[] shapes)
		{
			if (!float.IsFinite(radius) || radius < 0f)
			{
				return false;
			}
			float num = radius * radius;
			if ((fallbackPosition - origin).sqrMagnitude <= num)
			{
				return true;
			}
			if (shapes == null)
			{
				return false;
			}
			foreach (Collider collider in shapes)
			{
				if (!(collider == null) && collider.enabled && collider.gameObject.activeInHierarchy && (((collider is MeshCollider { convex: false }) ? collider.bounds.ClosestPoint(origin) : collider.ClosestPoint(origin)) - origin).sqrMagnitude <= num)
				{
					return true;
				}
			}
			return false;
		}
	}
}
