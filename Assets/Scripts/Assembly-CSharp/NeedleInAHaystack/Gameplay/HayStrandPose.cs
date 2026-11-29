using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public readonly struct HayStrandPose
	{
		public int LogicalIndex { get; }

		public int CellIndex { get; }

		public Vector3 Root { get; }

		public Vector3 Direction { get; }

		public float Length { get; }

		public float Width { get; }

		public Color Color { get; }

		public Vector3 Midpoint => Root + Direction * (Length * 0.5f);

		public Quaternion Rotation => Quaternion.LookRotation(Direction, ResolveUp(Direction));

		public HayStrandPose(int logicalIndex, int cellIndex, Vector3 root, Vector3 direction, float length, float width, Color color)
		{
			LogicalIndex = logicalIndex;
			CellIndex = cellIndex;
			Root = root;
			Direction = ((direction.sqrMagnitude > 1E-06f) ? direction.normalized : Vector3.forward);
			Length = Mathf.Max(0.01f, length);
			Width = Mathf.Max(0.002f, width);
			Color = color;
		}

		private static Vector3 ResolveUp(Vector3 direction)
		{
			Vector3 vector = Vector3.ProjectOnPlane(Vector3.up, direction);
			if (vector.sqrMagnitude < 1E-06f)
			{
				vector = Vector3.ProjectOnPlane(Vector3.right, direction);
			}
			if (!(vector.sqrMagnitude > 1E-06f))
			{
				return Vector3.up;
			}
			return vector.normalized;
		}
	}
}
