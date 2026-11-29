using System;
using System.Collections.Concurrent;
using Unity.Collections;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class StackContactIsolation
	{
		private readonly struct SurfaceSettings
		{
			public readonly float MinimumWalkableNormalDot;

			public readonly float StaticFriction;

			public readonly float DynamicFriction;

			public SurfaceSettings(float minimumWalkableNormalDot, float staticFriction, float dynamicFriction)
			{
				MinimumWalkableNormalDot = minimumWalkableNormalDot;
				StaticFriction = staticFriction;
				DynamicFriction = dynamicFriction;
			}
		}

		private readonly struct StackTractionSettings
		{
			public readonly float MinimumSupportNormalDot;

			public readonly float StaticFriction;

			public readonly float DynamicFriction;

			public StackTractionSettings(float minimumSupportNormalDot, float staticFriction, float dynamicFriction)
			{
				MinimumSupportNormalDot = minimumSupportNormalDot;
				StaticFriction = staticFriction;
				DynamicFriction = dynamicFriction;
			}
		}

		private const float MaximumWallNormalDot = 0.35f;

		private static readonly ConcurrentDictionary<int, byte> PlayerColliderIds = new ConcurrentDictionary<int, byte>();

		private static readonly ConcurrentDictionary<int, byte> AntiWedgePlayerColliderIds = new ConcurrentDictionary<int, byte>();

		private static readonly ConcurrentDictionary<int, SurfaceSettings> SurfaceColliderIds = new ConcurrentDictionary<int, SurfaceSettings>();

		private static readonly ConcurrentDictionary<int, StackTractionSettings> StackColliderIds = new ConcurrentDictionary<int, StackTractionSettings>();

		private static readonly object SubscriptionLock = new object();

		private static bool subscribed;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			PlayerColliderIds.Clear();
			AntiWedgePlayerColliderIds.Clear();
			SurfaceColliderIds.Clear();
			StackColliderIds.Clear();
			lock (SubscriptionLock)
			{
				Physics.ContactModifyEvent -= HandleContactModify;
				Physics.ContactModifyEventCCD -= HandleContactModify;
				Physics.ContactModifyEvent += HandleContactModify;
				Physics.ContactModifyEventCCD += HandleContactModify;
				subscribed = true;
			}
		}

		public static void RegisterPlayer(Collider collider)
		{
			if (!(collider == null))
			{
				EnsureSubscribed();
				collider.hasModifiableContacts = true;
				PlayerColliderIds[collider.GetInstanceID()] = 0;
			}
		}

		public static void UnregisterPlayer(Collider collider)
		{
			if (collider != null)
			{
				int instanceID = collider.GetInstanceID();
				PlayerColliderIds.TryRemove(instanceID, out var value);
				AntiWedgePlayerColliderIds.TryRemove(instanceID, out value);
			}
		}

		internal static void SetPlayerAntiWedge(Collider collider, bool active)
		{
			if (!(collider == null))
			{
				int instanceID = collider.GetInstanceID();
				if (active)
				{
					EnsureSubscribed();
					collider.hasModifiableContacts = true;
					PlayerColliderIds[instanceID] = 0;
					AntiWedgePlayerColliderIds[instanceID] = 0;
				}
				else
				{
					AntiWedgePlayerColliderIds.TryRemove(instanceID, out var _);
				}
			}
		}

		public static void RegisterSurface(Collider collider, float minimumWalkableNormalDot, float staticFriction, float dynamicFriction)
		{
			if (!(collider == null))
			{
				EnsureSubscribed();
				collider.hasModifiableContacts = true;
				SurfaceColliderIds[collider.GetInstanceID()] = new SurfaceSettings(Mathf.Clamp01(minimumWalkableNormalDot), Mathf.Max(0f, staticFriction), Mathf.Max(0f, dynamicFriction));
			}
		}

		public static bool TryGetSurfaceSettings(Collider collider, out float minimumWalkableNormalDot, out float staticFriction, out float dynamicFriction)
		{
			if (collider != null && SurfaceColliderIds.TryGetValue(collider.GetInstanceID(), out var value))
			{
				minimumWalkableNormalDot = value.MinimumWalkableNormalDot;
				staticFriction = value.StaticFriction;
				dynamicFriction = value.DynamicFriction;
				return true;
			}
			minimumWalkableNormalDot = 0f;
			staticFriction = 0f;
			dynamicFriction = 0f;
			return false;
		}

		public static void UnregisterSurface(Collider collider)
		{
			if (collider != null)
			{
				SurfaceColliderIds.TryRemove(collider.GetInstanceID(), out var _);
			}
		}

		public static void RegisterStackSurface(Collider collider, float minimumSupportNormalDot, float staticFriction, float dynamicFriction)
		{
			if (!(collider == null))
			{
				EnsureSubscribed();
				collider.hasModifiableContacts = true;
				StackColliderIds[collider.GetInstanceID()] = new StackTractionSettings(Mathf.Clamp01(minimumSupportNormalDot), Mathf.Max(0f, staticFriction), Mathf.Max(0f, dynamicFriction));
			}
		}

		public static void UnregisterStackSurface(Collider collider)
		{
			if (collider != null)
			{
				StackColliderIds.TryRemove(collider.GetInstanceID(), out var _);
			}
		}

		private static void EnsureSubscribed()
		{
			if (subscribed)
			{
				return;
			}
			lock (SubscriptionLock)
			{
				if (!subscribed)
				{
					Physics.ContactModifyEvent += HandleContactModify;
					Physics.ContactModifyEventCCD += HandleContactModify;
					subscribed = true;
				}
			}
		}

		private static void HandleContactModify(PhysicsScene scene, NativeArray<ModifiableContactPair> pairs)
		{
			for (int i = 0; i < pairs.Length; i++)
			{
				ModifiableContactPair pair = pairs[i];
				int colliderInstanceID = pair.colliderInstanceID;
				int otherColliderInstanceID = pair.otherColliderInstanceID;
				bool flag = PlayerColliderIds.ContainsKey(colliderInstanceID);
				bool flag2 = PlayerColliderIds.ContainsKey(otherColliderInstanceID);
				if (!flag && !flag2)
				{
					if (StackColliderIds.TryGetValue(colliderInstanceID, out var value) && StackColliderIds.TryGetValue(otherColliderInstanceID, out var value2))
					{
						ModifyStackContacts(pair, value, value2);
					}
				}
				else
				{
					bool antiWedge = (flag && AntiWedgePlayerColliderIds.ContainsKey(colliderInstanceID)) || (flag2 && AntiWedgePlayerColliderIds.ContainsKey(otherColliderInstanceID));
					SurfaceSettings value3 = default;
					bool hasRegisteredSurface = (flag && SurfaceColliderIds.TryGetValue(otherColliderInstanceID, out value3)) || (flag2 && SurfaceColliderIds.TryGetValue(colliderInstanceID, out value3));
					ModifyPlayerContacts(pair, antiWedge, hasRegisteredSurface, value3);
				}
			}
		}

		private static void ModifyStackContacts(ModifiableContactPair pair, StackTractionSettings first, StackTractionSettings second)
		{
			float minimumSupportNormalDot = Mathf.Max(first.MinimumSupportNormalDot, second.MinimumSupportNormalDot);
			float staticFriction = Mathf.Max(first.StaticFriction, second.StaticFriction);
			float dynamicFriction = Mathf.Max(first.DynamicFriction, second.DynamicFriction);
			for (int i = 0; i < pair.contactCount; i++)
			{
				if (ShouldApplyStackTraction(pair.GetNormal(i), firstIsStackSurface: true, secondIsStackSurface: true, minimumSupportNormalDot))
				{
					pair.SetStaticFriction(i, staticFriction);
					pair.SetDynamicFriction(i, dynamicFriction);
					pair.SetBounciness(i, 0f);
				}
			}
		}

		private static bool ShouldApplyStackTraction(Vector3 normal, bool firstIsStackSurface, bool secondIsStackSurface, float minimumSupportNormalDot)
		{
			if (!firstIsStackSurface || !secondIsStackSurface)
			{
				return false;
			}
			float num = (float.IsNaN(minimumSupportNormalDot) ? 1f : Mathf.Clamp01(minimumSupportNormalDot));
			return GetAbsoluteVerticalNormalDot(normal) >= num;
		}

		private static void ModifyPlayerContacts(ModifiableContactPair pair, bool antiWedge, bool hasRegisteredSurface, SurfaceSettings surfaceSettings)
		{
			for (int i = 0; i < pair.contactCount; i++)
			{
				Vector3 normal = pair.GetNormal(i);
				bool flag = IsWallContact(normal);
				if (ShouldOverrideTangentialFriction(normal, antiWedge, hasRegisteredSurface, surfaceSettings.MinimumWalkableNormalDot))
				{
					if (antiWedge | flag)
					{
						pair.SetStaticFriction(i, 0f);
						pair.SetDynamicFriction(i, 0f);
						pair.SetBounciness(i, 0f);
					}
					else
					{
						pair.SetStaticFriction(i, surfaceSettings.StaticFriction);
						pair.SetDynamicFriction(i, surfaceSettings.DynamicFriction);
						pair.SetBounciness(i, 0f);
					}
				}
			}
		}

		private static bool ShouldOverrideTangentialFriction(Vector3 normal, bool antiWedge, bool hasRegisteredSurface, float minimumWalkableNormalDot)
		{
			float num = (float.IsNaN(minimumWalkableNormalDot) ? 1f : Math.Max(0f, Math.Min(1f, minimumWalkableNormalDot)));
			if (!antiWedge && !IsWallContact(normal))
			{
				if (hasRegisteredSurface)
				{
					return GetAbsoluteVerticalNormalDot(normal) >= num;
				}
				return false;
			}
			return true;
		}

		private static bool IsWallContact(Vector3 normal)
		{
			return GetAbsoluteVerticalNormalDot(normal) <= 0.35f;
		}

		private static float GetAbsoluteVerticalNormalDot(Vector3 normal)
		{
			double num = (double)normal.x * (double)normal.x + (double)normal.y * (double)normal.y + (double)normal.z * (double)normal.z;
			if (num <= 1E-08 || double.IsNaN(num) || double.IsInfinity(num))
			{
				return float.NaN;
			}
			double num2 = (double)Math.Abs(normal.y) / Math.Sqrt(num);
			if (!double.IsNaN(num2) && !double.IsInfinity(num2))
			{
				return (float)num2;
			}
			return float.NaN;
		}
	}
}
