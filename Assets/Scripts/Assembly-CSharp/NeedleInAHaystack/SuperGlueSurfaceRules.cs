using UnityEngine;

namespace NeedleInAHaystack
{
	public static class SuperGlueSurfaceRules
	{
		public readonly struct BoxFaceGeometry
		{
			public readonly Vector3 Center;

			public readonly Vector3 Normal;

			public readonly Vector3 AxisU;

			public readonly Vector3 AxisV;

			public readonly float HalfWidth;

			public readonly float HalfHeight;

			public bool IsValid
			{
				get
				{
					if (IsFinite(Center) && IsFinite(Normal) && IsFinite(AxisU) && IsFinite(AxisV) && Normal.sqrMagnitude > 0.99f && AxisU.sqrMagnitude > 0.99f && AxisV.sqrMagnitude > 0.99f && HalfWidth > 0.001f)
					{
						return HalfHeight > 0.001f;
					}
					return false;
				}
			}

			public BoxFaceGeometry(Vector3 center, Vector3 normal, Vector3 axisU, Vector3 axisV, float halfWidth, float halfHeight)
			{
				Center = center;
				Normal = normal;
				AxisU = axisU;
				AxisV = axisV;
				HalfWidth = halfWidth;
				HalfHeight = halfHeight;
			}
		}

		public static bool TrySolveFaceSnapPose(BoxFaceGeometry movingFace, BoxFaceGeometry stationaryFace, Vector3 movingPosition, Quaternion movingRotation, Vector3 movingContact, Vector3 stationaryContact, float maximumTranslation, out Pose snappedPose)
		{
			snappedPose = default;
			if (!movingFace.IsValid || !stationaryFace.IsValid || !IsFinite(movingPosition) || !IsFinite(movingContact) || !IsFinite(stationaryContact) || !IsFinite(movingRotation) || QuaternionLengthSquared(movingRotation) < 0.5f || maximumTranslation < 0f || !float.IsFinite(maximumTranslation))
			{
				return false;
			}
			movingRotation = Quaternion.Normalize(movingRotation);
			Vector3 vector = -stationaryFace.Normal;
			Quaternion quaternion = Quaternion.FromToRotation(movingFace.Normal, vector);
			Vector3 vector2 = quaternion * movingFace.AxisV;
			Vector3[] array = new Vector3[4]
			{
				stationaryFace.AxisV,
				stationaryFace.AxisU,
				-stationaryFace.AxisV,
				-stationaryFace.AxisU
			};
			float num = float.PositiveInfinity;
			Pose pose = default;
			Quaternion quaternion2 = Quaternion.identity;
			for (int i = 0; i < array.Length; i++)
			{
				Quaternion quaternion3 = Quaternion.AngleAxis(Vector3.SignedAngle(vector2, array[i], vector), vector) * quaternion;
				Quaternion quaternion4 = Quaternion.Normalize(quaternion3 * movingRotation);
				Vector3 vector3 = stationaryContact - quaternion3 * (movingContact - movingPosition);
				if (IsFinite(vector3) && IsFinite(quaternion4))
				{
					float num2 = Quaternion.Angle(movingRotation, quaternion4);
					if (!(num2 >= num))
					{
						num = num2;
						pose = new Pose(vector3, quaternion4);
						quaternion2 = quaternion3;
					}
				}
			}
			if (!float.IsFinite(num) || (pose.position - movingPosition).sqrMagnitude > maximumTranslation * maximumTranslation)
			{
				return false;
			}
			Vector3 lhs = quaternion2 * movingFace.Normal;
			Vector3 lhs2 = quaternion2 * movingFace.AxisV;
			float num3 = Vector3.Dot(lhs, stationaryFace.Normal);
			float num4 = Mathf.Max(Mathf.Abs(Vector3.Dot(lhs2, stationaryFace.AxisV)), Mathf.Abs(Vector3.Dot(lhs2, stationaryFace.AxisU)));
			if (num3 > -0.9995f || num4 < 0.9995f)
			{
				return false;
			}
			snappedPose = pose;
			return true;
		}

		public static bool TryGetSideFaceGeometry(GrabbableBody body, int pointIndex, out BoxFaceGeometry geometry)
		{
			geometry = default;
			if (body == null || pointIndex < 0 || pointIndex >= body.PointCount)
			{
				return false;
			}
			GrabPointSet component = body.GetComponent<GrabPointSet>();
			BoxCollider boxCollider = ((component != null) ? component.SourceCollider : null);
			if (boxCollider == null)
			{
				return false;
			}
			BoxGrabFace face = component.GetFace(pointIndex);
			Vector3 vector = Vector3.up;
			float num = boxCollider.size.y * 0.5f;
			Vector3 vector2;
			Vector3 vector3;
			float num2;
			float num3;
			switch (face)
			{
			case BoxGrabFace.PositiveX:
				vector2 = Vector3.right;
				vector3 = Vector3.forward;
				num2 = boxCollider.size.x * 0.5f;
				num3 = boxCollider.size.z * 0.5f;
				break;
			case BoxGrabFace.NegativeX:
				vector2 = Vector3.left;
				vector3 = Vector3.back;
				num2 = boxCollider.size.x * 0.5f;
				num3 = boxCollider.size.z * 0.5f;
				break;
			case BoxGrabFace.PositiveZ:
				vector2 = Vector3.forward;
				vector3 = Vector3.left;
				num2 = boxCollider.size.z * 0.5f;
				num3 = boxCollider.size.x * 0.5f;
				break;
			case BoxGrabFace.NegativeZ:
				vector2 = Vector3.back;
				vector3 = Vector3.right;
				num2 = boxCollider.size.z * 0.5f;
				num3 = boxCollider.size.x * 0.5f;
				break;
			case BoxGrabFace.PositiveY:
				vector2 = Vector3.up;
				vector3 = Vector3.right;
				vector = Vector3.forward;
				num2 = boxCollider.size.y * 0.5f;
				num3 = boxCollider.size.x * 0.5f;
				num = boxCollider.size.z * 0.5f;
				break;
			case BoxGrabFace.NegativeY:
				vector2 = Vector3.down;
				vector3 = Vector3.left;
				vector = Vector3.forward;
				num2 = boxCollider.size.y * 0.5f;
				num3 = boxCollider.size.x * 0.5f;
				num = boxCollider.size.z * 0.5f;
				break;
			default:
				return false;
			}
			Transform transform = boxCollider.transform;
			Vector3 value = transform.TransformVector(vector3 * num3);
			Vector3 value2 = transform.TransformVector(vector * num);
			Vector3 normalized = transform.TransformDirection(vector2);
			if (!TryNormalize(normalized, out normalized) || !TryNormalize(value, out var normalized2) || !TryNormalize(value2, out var normalized3))
			{
				return false;
			}
			geometry = new BoxFaceGeometry(transform.TransformPoint(boxCollider.center + vector2 * num2), normalized, normalized2, normalized3, value.magnitude, value2.magnitude);
			return geometry.IsValid;
		}

		public static bool TryGetSideFaceCenterPointIndex(GrabbableBody body, Vector3 worldHitNormal, out int pointIndex)
		{
			pointIndex = -1;
			if (body == null || !TryNormalize(worldHitNormal, out worldHitNormal))
			{
				return false;
			}
			float num = 0.7f;
			for (int i = 0; i < 6; i++)
			{
				int num2 = i * 9 + 4;
				if (TryGetSideFaceGeometry(body, num2, out var geometry))
				{
					float num3 = Vector3.Dot(geometry.Normal, worldHitNormal);
					if (num3 > num)
					{
						num = num3;
						pointIndex = num2;
					}
				}
			}
			return pointIndex >= 0;
		}

		public static bool AreOpposingSideFacesCompatible(BoxFaceGeometry coated, BoxFaceGeometry candidate, float maximumSurfaceDistance, float maximumTangentialOffset, float minimumOpposingNormalDot, float maximumPenetration, out Vector3 coatedContact, out Vector3 candidateContact)
		{
			coatedContact = default;
			candidateContact = default;
			if (!coated.IsValid || !candidate.IsValid)
			{
				return false;
			}
			maximumSurfaceDistance = Mathf.Max(0.001f, maximumSurfaceDistance);
			maximumTangentialOffset = Mathf.Max(0f, maximumTangentialOffset);
			minimumOpposingNormalDot = Mathf.Clamp01(minimumOpposingNormalDot);
			maximumPenetration = Mathf.Max(0f, maximumPenetration);
			if (Vector3.Dot(coated.Normal, candidate.Normal) > 0f - minimumOpposingNormalDot)
			{
				return false;
			}
			Vector3 vector = candidate.Center - coated.Center;
			float num = Vector3.Dot(vector, coated.Normal);
			float num2 = Vector3.Dot(-vector, candidate.Normal);
			if (num > maximumSurfaceDistance || num2 > maximumSurfaceDistance || num < 0f - maximumPenetration || num2 < 0f - maximumPenetration)
			{
				return false;
			}
			if (HasSeparatingAxis(coated, candidate, vector, coated.AxisU, maximumTangentialOffset) || HasSeparatingAxis(coated, candidate, vector, coated.AxisV, maximumTangentialOffset) || HasSeparatingAxis(coated, candidate, vector, candidate.AxisU, maximumTangentialOffset) || HasSeparatingAxis(coated, candidate, vector, candidate.AxisV, maximumTangentialOffset))
			{
				return false;
			}
			Vector3 point = (coated.Center + candidate.Center) * 0.5f;
			coatedContact = ClosestPointOnFace(coated, point);
			candidateContact = ClosestPointOnFace(candidate, coatedContact);
			coatedContact = ClosestPointOnFace(coated, candidateContact);
			candidateContact = ClosestPointOnFace(candidate, coatedContact);
			if (IsFinite(coatedContact))
			{
				return IsFinite(candidateContact);
			}
			return false;
		}

		public static bool AreOpposingSidePointsCompatible(Vector3 coatedPoint, Vector3 coatedNormal, Vector3 candidatePoint, Vector3 candidateNormal, float maximumSurfaceDistance, float maximumTangentialOffset, float minimumOpposingNormalDot, float maximumPenetration)
		{
			if (!IsFinite(coatedPoint) || !IsFinite(candidatePoint) || !TryNormalize(coatedNormal, out var normalized) || !TryNormalize(candidateNormal, out var normalized2))
			{
				return false;
			}
			maximumSurfaceDistance = Mathf.Max(0.001f, maximumSurfaceDistance);
			maximumTangentialOffset = Mathf.Max(0f, maximumTangentialOffset);
			minimumOpposingNormalDot = Mathf.Clamp01(minimumOpposingNormalDot);
			maximumPenetration = Mathf.Max(0f, maximumPenetration);
			Vector3 vector = candidatePoint - coatedPoint;
			if (vector.sqrMagnitude > maximumSurfaceDistance * maximumSurfaceDistance || Vector3.Dot(normalized, normalized2) > 0f - minimumOpposingNormalDot)
			{
				return false;
			}
			float num = Vector3.Dot(vector, normalized);
			float num2 = Vector3.Dot(-vector, normalized2);
			if (num < 0f - maximumPenetration || num2 < 0f - maximumPenetration)
			{
				return false;
			}
			return (vector - normalized * num).sqrMagnitude <= maximumTangentialOffset * maximumTangentialOffset;
		}

		public static bool IsVisibleSurfacePoint(Vector3 origin, Transform targetRoot, Vector3 point, Vector3 pointNormal, LayerMask layers, float surfaceTolerance)
		{
			if (targetRoot == null || !IsFinite(origin) || !IsFinite(point) || !IsFinite(pointNormal))
			{
				return false;
			}
			Vector3 vector = point - origin;
			float magnitude = vector.magnitude;
			if (magnitude < 0.01f)
			{
				return true;
			}
			if (pointNormal.sqrMagnitude > 0.0001f && Vector3.Dot(pointNormal.normalized, origin - point) <= 0.001f)
			{
				return false;
			}
			if (!Physics.Raycast(origin, vector / magnitude, out var hitInfo, magnitude + 0.02f, layers, QueryTriggerInteraction.Ignore))
			{
				return true;
			}
			if (hitInfo.transform == targetRoot || hitInfo.transform.IsChildOf(targetRoot))
			{
				return magnitude - hitInfo.distance <= Mathf.Max(0.01f, surfaceTolerance);
			}
			return false;
		}

		public static bool HasUnobstructedSurfaceGap(Vector3 firstPoint, Transform firstRoot, Vector3 secondPoint, Transform secondRoot, LayerMask layers)
		{
			if (firstRoot == null || secondRoot == null || !IsFinite(firstPoint) || !IsFinite(secondPoint))
			{
				return false;
			}
			Vector3 vector = secondPoint - firstPoint;
			float magnitude = vector.magnitude;
			if (magnitude < 0.001f)
			{
				return true;
			}
			RaycastHit[] array = Physics.RaycastAll(firstPoint, vector / magnitude, magnitude, layers, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < array.Length; i++)
			{
				Transform transform = array[i].transform;
				if (!(transform == null) && !IsPartOf(transform, firstRoot) && !IsPartOf(transform, secondRoot))
				{
					return false;
				}
			}
			return true;
		}

		public static bool IsRelativePointSpeedAcceptable(Rigidbody first, Vector3 firstPoint, Rigidbody second, Vector3 secondPoint, float maximumRelativeSpeed)
		{
			if (first == null || second == null || !IsFinite(firstPoint) || !IsFinite(secondPoint))
			{
				return false;
			}
			maximumRelativeSpeed = Mathf.Max(0f, maximumRelativeSpeed);
			Vector3 value = first.GetPointVelocity(firstPoint) - second.GetPointVelocity(secondPoint);
			if (IsFinite(value))
			{
				return value.sqrMagnitude <= maximumRelativeSpeed * maximumRelativeSpeed;
			}
			return false;
		}

		public static bool IsFinite(Vector3 value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y))
			{
				return float.IsFinite(value.z);
			}
			return false;
		}

		public static bool IsFinite(Quaternion value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z))
			{
				return float.IsFinite(value.w);
			}
			return false;
		}

		private static float QuaternionLengthSquared(Quaternion value)
		{
			return value.x * value.x + value.y * value.y + value.z * value.z + value.w * value.w;
		}

		public static bool TryNormalize(Vector3 value, out Vector3 normalized)
		{
			if (!IsFinite(value) || value.sqrMagnitude < 0.0001f)
			{
				normalized = default;
				return false;
			}
			normalized = value.normalized;
			return true;
		}

		private static bool HasSeparatingAxis(BoxFaceGeometry first, BoxFaceGeometry second, Vector3 separation, Vector3 axis, float tolerance)
		{
			if (!TryNormalize(Vector3.ProjectOnPlane(axis, first.Normal), out axis))
			{
				return false;
			}
			float num = Mathf.Abs(Vector3.Dot(separation, axis));
			float num2 = ProjectedRadius(first, axis);
			float num3 = ProjectedRadius(second, axis);
			return num > num2 + num3 + tolerance;
		}

		private static float ProjectedRadius(BoxFaceGeometry face, Vector3 axis)
		{
			return Mathf.Abs(Vector3.Dot(face.AxisU, axis)) * face.HalfWidth + Mathf.Abs(Vector3.Dot(face.AxisV, axis)) * face.HalfHeight;
		}

		private static Vector3 ClosestPointOnFace(BoxFaceGeometry face, Vector3 point)
		{
			Vector3 lhs = point - face.Center;
			float num = Mathf.Clamp(Vector3.Dot(lhs, face.AxisU), 0f - face.HalfWidth, face.HalfWidth);
			float num2 = Mathf.Clamp(Vector3.Dot(lhs, face.AxisV), 0f - face.HalfHeight, face.HalfHeight);
			return face.Center + face.AxisU * num + face.AxisV * num2;
		}

		private static bool IsPartOf(Transform candidate, Transform root)
		{
			if (!(candidate == root) && !candidate.IsChildOf(root))
			{
				return root.IsChildOf(candidate);
			}
			return true;
		}
	}
}
