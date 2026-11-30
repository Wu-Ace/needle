using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal sealed class WindLiftOffWatcher
	{
		private struct BodyState
		{
			public bool Grounded;

			public float NextCueAt;

			public float LastSeenAt;

			public Vector3 Position;
		}

		private static readonly RaycastHit[] GroundHits = new RaycastHit[12];

		private readonly Dictionary<int, BodyState> states = new Dictionary<int, BodyState>();

		private readonly List<Rigidbody> trackedBodies = new List<Rigidbody>(64);

		private readonly List<int> staleIds = new List<int>(32);

		private float nextScanAt;

		private float nextDiscoveryAt;

		public void Tick(float windStrength, Vector3 windDirection)
		{
			if (Time.unscaledTime < nextScanAt)
			{
				return;
			}
			nextScanAt = Time.unscaledTime + 0.18f;
			float num = WeatherHazardDirector.NormalizeWindForPresentation(windStrength);
			if (num < 0.24f)
			{
				return;
			}
			float unscaledTime = Time.unscaledTime;
			if (unscaledTime >= nextDiscoveryAt)
			{
				RefreshTrackedBodies();
				nextDiscoveryAt = unscaledTime + 1.2f;
			}
			for (int num2 = trackedBodies.Count - 1; num2 >= 0; num2--)
			{
				Rigidbody rigidbody = trackedBodies[num2];
				if (!IsEligible(rigidbody))
				{
					trackedBodies.RemoveAt(num2);
				}
				else
				{
					int instanceID = rigidbody.GetInstanceID();
					states.TryGetValue(instanceID, out var value);
					Vector3 position = rigidbody.position;
					bool flag = (value.LastSeenAt > 0f && value.Grounded && rigidbody.IsSleeping() && position == value.Position) || IsGrounded(rigidbody);
					if (value.LastSeenAt > 0f && value.Grounded && !flag && rigidbody.linearVelocity.y > 0.16f && num > 0.42f && unscaledTime >= value.NextCueAt)
					{
						Vector3 vector = rigidbody.worldCenterOfMass - Vector3.up * 0.18f;
						GameplayEventSfx.PlayWorld(GameplaySfxEvent.WindLiftOff, vector, Mathf.Lerp(0.92f, 1.08f, Mathf.Clamp01(rigidbody.linearVelocity.magnitude / 8f)), 0.44f);
						GameplayVfxRouter.Play(GameplayVfxEvent.WindLiftDust, vector, (windDirection.sqrMagnitude > 0.001f) ? windDirection : Vector3.up, num);
						value.NextCueAt = unscaledTime + 3.2f;
					}
					value.Grounded = flag;
					value.LastSeenAt = unscaledTime;
					value.Position = position;
					states[instanceID] = value;
				}
			}
			if (states.Count <= 256)
			{
				return;
			}
			staleIds.Clear();
			foreach (KeyValuePair<int, BodyState> state in states)
			{
				if (unscaledTime - state.Value.LastSeenAt > 3f)
				{
					staleIds.Add(state.Key);
				}
			}
			for (int i = 0; i < staleIds.Count; i++)
			{
				states.Remove(staleIds[i]);
			}
		}

		private void RefreshTrackedBodies()
		{
			StormPhysicsRegistry.CopyActiveBodies(trackedBodies);
			for (int num = trackedBodies.Count - 1; num >= 0; num--)
			{
				if (!IsEligible(trackedBodies[num]))
				{
					trackedBodies.RemoveAt(num);
				}
			}
		}

		private static bool IsEligible(Rigidbody body)
		{
			if (body == null || body.isKinematic || body.TryGetComponent<PhysicsPlayerController>(out var _))
			{
				return false;
			}
			HayWheelbarrowVehicle component4;
			if (!body.TryGetComponent<HandheldItem>(out var _) && !body.TryGetComponent<GrabbableBody>(out var _))
			{
				return body.TryGetComponent<HayWheelbarrowVehicle>(out component4);
			}
			return true;
		}

		private static bool IsGrounded(Rigidbody body)
		{
			Collider componentInChildren = body.GetComponentInChildren<Collider>();
			float maxDistance = ((componentInChildren != null) ? Mathf.Max(0.72f, body.worldCenterOfMass.y - componentInChildren.bounds.min.y + 0.18f) : 0.72f);
			int num = Physics.RaycastNonAlloc(body.worldCenterOfMass, Vector3.down, GroundHits, maxDistance, -1, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < num; i++)
			{
				Collider collider = GroundHits[i].collider;
				if (!(collider == null) && !(collider.attachedRigidbody == body))
				{
					return true;
				}
			}
			return false;
		}
	}
}
