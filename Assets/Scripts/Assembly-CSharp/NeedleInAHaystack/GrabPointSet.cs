using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(BoxCollider))]
	public sealed class GrabPointSet : MonoBehaviour
	{
		[Serializable]
		public struct GrabPoint
		{
			[SerializeField]
			private Vector3 localPosition;

			[SerializeField]
			private Vector3 localNormal;

			public Vector3 LocalPosition => localPosition;

			public Vector3 LocalNormal => localNormal;

			public GrabPoint(Vector3 localPosition, Vector3 localNormal)
			{
				this.localPosition = localPosition;
				this.localNormal = ((localNormal.sqrMagnitude > 0f) ? localNormal.normalized : Vector3.up);
			}
		}

		public const int GridSize = 3;

		public const int FaceCount = 6;

		public const int PointsPerFace = 9;

		public const int ExpectedPointCount = 54;

		[SerializeField]
		private BoxCollider sourceCollider;

		[SerializeField]
		[Range(0f, 0.45f)]
		private float edgeInset = 0.18f;

		[SerializeField]
		[Min(0f)]
		private float surfaceOffset = 0.01f;

		[SerializeField]
		[HideInInspector]
		private List<GrabPoint> points = new List<GrabPoint>(54);

		public int Count
		{
			get
			{
				if (points == null)
				{
					return 0;
				}
				return points.Count;
			}
		}

		public BoxCollider SourceCollider => sourceCollider;

		public IReadOnlyList<GrabPoint> Points => points;

		private void Reset()
		{
			sourceCollider = GetComponent<BoxCollider>();
			Regenerate();
		}

		private void Awake()
		{
			EnsureSourceCollider();
			if (points == null || points.Count != 54)
			{
				Regenerate();
			}
		}

		private void OnValidate()
		{
			edgeInset = Mathf.Clamp(edgeInset, 0f, 0.45f);
			surfaceOffset = Mathf.Max(0f, surfaceOffset);
			EnsureSourceCollider();
			Regenerate();
		}

		[ContextMenu("Regenerate Grab Points")]
		public void Regenerate()
		{
			EnsureSourceCollider();
			if (points == null)
			{
				points = new List<GrabPoint>(54);
			}
			points.Clear();
			if (!(sourceCollider == null))
			{
				Vector3 center = sourceCollider.center;
				Vector3 halfSize = sourceCollider.size * 0.5f;
				AddFace(center, halfSize, Vector3.right, Vector3.up, Vector3.forward);
				AddFace(center, halfSize, Vector3.left, Vector3.up, Vector3.back);
				AddFace(center, halfSize, Vector3.up, Vector3.forward, Vector3.right);
				AddFace(center, halfSize, Vector3.down, Vector3.forward, Vector3.left);
				AddFace(center, halfSize, Vector3.forward, Vector3.up, Vector3.left);
				AddFace(center, halfSize, Vector3.back, Vector3.up, Vector3.right);
			}
		}

		public GrabPoint GetPoint(int index)
		{
			ValidateIndex(index);
			return points[index];
		}

		public bool TryGetPoint(int index, out GrabPoint point)
		{
			if (index < 0 || index >= Count)
			{
				point = default;
				return false;
			}
			point = points[index];
			return true;
		}

		public Vector3 GetWorldPosition(int index)
		{
			ValidateIndex(index);
			return base.transform.TransformPoint(points[index].LocalPosition);
		}

		public Vector3 GetWorldNormal(int index)
		{
			ValidateIndex(index);
			return base.transform.TransformDirection(points[index].LocalNormal).normalized;
		}

		public Pose GetWorldPose(int index)
		{
			Vector3 worldNormal = GetWorldNormal(index);
			Vector3 upwards = ((Mathf.Abs(Vector3.Dot(worldNormal, Vector3.up)) > 0.98f) ? base.transform.forward : Vector3.up);
			return new Pose(GetWorldPosition(index), Quaternion.LookRotation(worldNormal, upwards));
		}

		public bool TryGetWorldPoint(int index, out Vector3 position, out Vector3 normal)
		{
			if (!TryGetPoint(index, out var point))
			{
				position = default;
				normal = default;
				return false;
			}
			position = base.transform.TransformPoint(point.LocalPosition);
			normal = base.transform.TransformDirection(point.LocalNormal).normalized;
			return true;
		}

		public BoxGrabFace GetFace(int index)
		{
			ValidateIndex(index);
			return (BoxGrabFace)(index / 9);
		}

		public bool IsSidePoint(int index)
		{
			BoxGrabFace face = GetFace(index);
			return Mathf.Abs(((sourceCollider != null) ? sourceCollider.transform : base.transform).TransformDirection(FaceLocalNormal(face)).normalized.y) <= 0.5f;
		}

		public static Vector3 FaceLocalNormal(BoxGrabFace face)
		{
			return face switch
			{
				BoxGrabFace.PositiveX => Vector3.right, 
				BoxGrabFace.NegativeX => Vector3.left, 
				BoxGrabFace.PositiveY => Vector3.up, 
				BoxGrabFace.NegativeY => Vector3.down, 
				BoxGrabFace.PositiveZ => Vector3.forward, 
				_ => Vector3.back, 
			};
		}

		private void AddFace(Vector3 colliderCenter, Vector3 halfSize, Vector3 faceNormal, Vector3 rowAxis, Vector3 columnAxis)
		{
			float axisExtent = GetAxisExtent(halfSize, faceNormal);
			float axisExtent2 = GetAxisExtent(halfSize, rowAxis);
			float axisExtent3 = GetAxisExtent(halfSize, columnAxis);
			float num = axisExtent2 * (1f - edgeInset);
			float num2 = axisExtent3 * (1f - edgeInset);
			Vector3 normalized = faceNormal.normalized;
			for (int i = 0; i < 3; i++)
			{
				float t = (float)i / 2f;
				float num3 = Mathf.Lerp(0f - num, num, t);
				for (int j = 0; j < 3; j++)
				{
					float t2 = (float)j / 2f;
					float num4 = Mathf.Lerp(0f - num2, num2, t2);
					Vector3 position = colliderCenter + normalized * (axisExtent + surfaceOffset) + rowAxis * num3 + columnAxis * num4;
					Vector3 position2 = sourceCollider.transform.TransformPoint(position);
					Vector3 normalized2 = sourceCollider.transform.TransformDirection(normalized).normalized;
					Vector3 localPosition = base.transform.InverseTransformPoint(position2);
					Vector3 normalized3 = base.transform.InverseTransformDirection(normalized2).normalized;
					points.Add(new GrabPoint(localPosition, normalized3));
				}
			}
		}

		private static float GetAxisExtent(Vector3 halfSize, Vector3 axis)
		{
			axis = new Vector3(Mathf.Abs(axis.x), Mathf.Abs(axis.y), Mathf.Abs(axis.z));
			return Vector3.Dot(halfSize, axis);
		}

		private void EnsureSourceCollider()
		{
			if (sourceCollider == null)
			{
				sourceCollider = GetComponent<BoxCollider>();
			}
		}

		private void ValidateIndex(int index)
		{
			if (index < 0 || index >= Count)
			{
				throw new ArgumentOutOfRangeException("index", index, $"Grab point index must be between 0 and {Count - 1}.");
			}
		}
	}
}
