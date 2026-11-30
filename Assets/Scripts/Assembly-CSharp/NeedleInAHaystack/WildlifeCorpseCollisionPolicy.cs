using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class WildlifeCorpseCollisionPolicy
	{
		private const int MaximumSupportHits = 24;

		private const float Gravity = 18f;

		private const float MaximumFallSpeed = 18f;

		private const float SupportPadding = 0.06f;

		private static readonly RaycastHit[] SupportHits = new RaycastHit[24];

		public static void Enter(Rigidbody body, Transform actorRoot, Collider[] colliders, ref WildlifeCorpseSettleState state)
		{
			if (state.Initialized)
			{
				return;
			}
			state.Initialized = true;
			state.BottomOffset = ResolveBottomOffset(actorRoot, colliders);
			state.DownwardSpeed = ((body != null) ? Mathf.Max(0f, 0f - body.linearVelocity.y) : 0f);
			if (colliders != null)
			{
				foreach (Collider collider in colliders)
				{
					if (collider != null)
					{
						collider.enabled = false;
					}
				}
			}
			if (!(body == null))
			{
				body.linearVelocity = Vector3.zero;
				body.angularVelocity = Vector3.zero;
				body.detectCollisions = false;
				body.useGravity = false;
				body.isKinematic = true;
			}
		}

		public static void TickSettleServer(Rigidbody body, Transform actorRoot, float deltaTime, ref WildlifeCorpseSettleState state)
		{
			if (body == null || actorRoot == null || !state.Initialized || state.Settled)
			{
				return;
			}
			float num = Mathf.Clamp(deltaTime, 0f, 0.1f);
			state.DownwardSpeed = Mathf.Min(18f, state.DownwardSpeed + 18f * num);
			float num2 = state.DownwardSpeed * num;
			Vector3 position = body.position;
			float num3 = Mathf.Max(0.08f, state.BottomOffset + 0.06f);
			Vector3 origin = position + Vector3.up * num3;
			float maxDistance = num3 + num2 + 0.06f;
			int num4 = Physics.RaycastNonAlloc(origin, Vector3.down, SupportHits, maxDistance, -1, QueryTriggerInteraction.Ignore);
			float num5 = float.PositiveInfinity;
			RaycastHit raycastHit = default;
			for (int i = 0; i < num4; i++)
			{
				RaycastHit raycastHit2 = SupportHits[i];
				if (CanSupportCorpse(raycastHit2.collider, raycastHit2.normal, actorRoot) && !(raycastHit2.distance >= num5))
				{
					num5 = raycastHit2.distance;
					raycastHit = raycastHit2;
				}
			}
			if (raycastHit.collider != null)
			{
				float num6 = raycastHit.point.y + state.BottomOffset;
				if (position.y - num2 <= num6 + 0.06f)
				{
					position.y = num6;
					body.MovePosition(position);
					state.DownwardSpeed = 0f;
					state.Settled = true;
					return;
				}
			}
			body.MovePosition(position + Vector3.down * num2);
		}

		internal static bool CanSupportCorpse(Collider collider, Vector3 surfaceNormal, Transform actorRoot)
		{
			if (collider == null || collider.isTrigger || surfaceNormal.y < 0.55f)
			{
				return false;
			}
			if (actorRoot != null && collider.transform.IsChildOf(actorRoot))
			{
				return false;
			}
			return collider.attachedRigidbody == null;
		}

		private static float ResolveBottomOffset(Transform actorRoot, Collider[] colliders)
		{
			if (actorRoot == null || colliders == null)
			{
				return 0.05f;
			}
			float num = float.PositiveInfinity;
			foreach (Collider collider in colliders)
			{
				if (!(collider == null) && collider.enabled)
				{
					num = Mathf.Min(num, collider.bounds.min.y);
				}
			}
			if (float.IsPositiveInfinity(num))
			{
				return 0.05f;
			}
			return Mathf.Clamp(actorRoot.position.y - num, 0.02f, 1.5f);
		}
	}
}
