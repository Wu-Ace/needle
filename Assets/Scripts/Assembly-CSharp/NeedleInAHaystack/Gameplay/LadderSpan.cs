using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class LadderSpan
	{
		public static readonly Vector3 SourceBottom = new Vector3(2.35f, 0f, 0f);

		public static readonly Vector3 SourceTop = new Vector3(0.24f, 3.8f, 0f);

		public static float SourceLength => Vector3.Distance(SourceBottom, SourceTop);

		public static Vector3 PlatformAttachment(Vector3 edge, Vector3 outward)
		{
			return edge + Vector3.ProjectOnPlane(outward, Vector3.up).normalized * 0.12f + Vector3.up * 0.095f;
		}

		public static bool IsDynamic(Vector3 encoded)
		{
			return encoded.x >= 9.5f;
		}

		public static Vector3 Encode(float length)
		{
			return new Vector3(10f, Mathf.Clamp(length, 1.5f, 9f), 5f);
		}

		public static Vector3 Normalize(Vector3 encoded)
		{
			if (!IsDynamic(encoded))
			{
				return PlatformDimensions.Normalize(encoded);
			}
			return Encode(float.IsFinite(encoded.y) ? encoded.y : PlatformDimensions.Default.y);
		}

		public static Vector3 VisualScale(Vector3 encoded)
		{
			if (!IsDynamic(encoded))
			{
				return new Vector3(1f, (encoded.y + 0.025f) / 3.86f, 1f);
			}
			return Vector3.one;
		}

		public static Vector3 LocalBottom(Vector3 encoded)
		{
			if (!IsDynamic(encoded))
			{
				return SourceBottom;
			}
			return SourceBottom * (encoded.y / SourceLength);
		}

		public static Vector3 LocalTop(Vector3 encoded)
		{
			if (!IsDynamic(encoded))
			{
				return SourceTop;
			}
			return SourceTop * (encoded.y / SourceLength);
		}

		public static Vector3 SnapLowerEndpoint(Vector3 top, Vector3 raw, Vector3 edgeTangent)
		{
			Vector3 rhs = Vector3.ProjectOnPlane(edgeTangent, Vector3.up).normalized;
			if (rhs.sqrMagnitude < 0.01f)
			{
				rhs = Vector3.forward;
			}
			Vector3 normalized = Vector3.Cross(Vector3.up, rhs).normalized;
			Vector3 lhs = raw - top;
			float num = Mathf.Max(0.5f, Mathf.Round(Vector3.Dot(lhs, normalized) / 0.5f) * 0.5f);
			return top + normalized * num + Vector3.up * (raw.y - top.y);
		}

		public static bool TryPose(Vector3 platformTop, Vector3 lowerEnd, Vector3 edgeTangent, out Pose pose, out Vector3 encoded)
		{
			pose = default;
			encoded = default;
			Vector3 vector = platformTop - lowerEnd;
			float magnitude = vector.magnitude;
			if (magnitude < 1.5f || magnitude > 9f || vector.y < 0.65f)
			{
				return false;
			}
			Vector3 forward = Vector3.ProjectOnPlane(edgeTangent, vector.normalized).normalized;
			if (forward.sqrMagnitude < 0.01f)
			{
				forward = Vector3.Cross(vector.normalized, Vector3.up).normalized;
			}
			if (forward.sqrMagnitude < 0.01f)
			{
				forward = Vector3.forward;
			}
			Quaternion rotation = Quaternion.LookRotation(Vector3.forward, (SourceTop - SourceBottom).normalized);
			Quaternion quaternion = Quaternion.LookRotation(forward, vector.normalized) * Quaternion.Inverse(rotation);
			encoded = Encode(magnitude);
			pose = new Pose(lowerEnd - quaternion * LocalBottom(encoded), quaternion);
			return true;
		}
	}
}
