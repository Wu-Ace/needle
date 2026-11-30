using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class ConveyorCornerFlowSegment : MonoBehaviour
	{
		private Vector3[] path;

		private Vector3[] pathUps;

		private bool forward;

		public Vector3 FlowDirection { get; private set; } = Vector3.forward;

		internal Vector3[] LocalPath => path;

		internal bool AlongPath => forward;

		internal void Configure(Vector3 direction)
		{
			FlowDirection = direction.normalized;
		}

		internal void ConfigurePath(Vector3[] points, Vector3[] ups, bool alongPath)
		{
			path = points;
			pathUps = ups;
			forward = alongPath;
		}

		internal Vector3 LateralOffset(Vector3 position, Vector3 direction, Vector3 up)
		{
			if (path == null || path.Length < 2)
			{
				return Vector3.zero;
			}
			Vector3 vector = base.transform.InverseTransformPoint(position);
			Vector3 position2 = vector;
			float num = float.PositiveInfinity;
			for (int i = 0; i < path.Length - 1; i++)
			{
				Vector3 vector2 = path[i + 1] - path[i];
				float num2 = Mathf.Clamp01(Vector3.Dot(vector - path[i], vector2) / Mathf.Max(1E-06f, vector2.sqrMagnitude));
				Vector3 vector3 = path[i] + vector2 * num2;
				float sqrMagnitude = (vector3 - vector).sqrMagnitude;
				if (!(sqrMagnitude >= num))
				{
					num = sqrMagnitude;
					position2 = vector3;
				}
			}
			Vector3 normalized = Vector3.Cross(up, direction).normalized;
			return normalized * Vector3.Dot(base.transform.TransformPoint(position2) - position, normalized);
		}

		internal void SamplePath(Vector3 worldPosition, out Vector3 direction, out Vector3 up)
		{
			direction = FlowDirection;
			up = base.transform.up;
			if (path == null || path.Length < 2)
			{
				return;
			}
			Vector3 vector = base.transform.InverseTransformPoint(worldPosition);
			float num = float.PositiveInfinity;
			for (int i = 0; i < path.Length - 1; i++)
			{
				Vector3 vector2 = path[i + 1] - path[i];
				float num2 = Mathf.Clamp01(Vector3.Dot(vector - path[i], vector2) / Mathf.Max(1E-06f, vector2.sqrMagnitude));
				float sqrMagnitude = (vector - (path[i] + vector2 * num2)).sqrMagnitude;
				if (!(sqrMagnitude >= num))
				{
					num = sqrMagnitude;
					direction = base.transform.TransformVector(vector2 * (forward ? 1f : (-1f))).normalized;
					up = base.transform.TransformDirection(Vector3.Slerp(pathUps[i], pathUps[i + 1], num2)).normalized;
				}
			}
		}
	}
}
