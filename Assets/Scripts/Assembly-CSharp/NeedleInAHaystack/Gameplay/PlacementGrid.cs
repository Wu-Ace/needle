using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class PlacementGrid
	{
		public const float CellSize = 1f;

		public const float YawStepDegrees = 90f;

		public const int PreviewRadiusCells = 4;

		public static bool Applies(HayTool tool)
		{
			if (HaystackBalance.IsConstructableTool(tool))
			{
				if (tool != HayTool.Ladder && tool != HayTool.Bridge && tool != HayTool.FlexiblePipe)
				{
					return tool != HayTool.ConveyorDetector;
				}
				return false;
			}
			return false;
		}

		public static int Cell(float coordinate)
		{
			return Mathf.FloorToInt(coordinate / 1f);
		}

		public static float CellCenter(int cell)
		{
			return ((float)cell + 0.5f) * 1f;
		}

		public static Vector3 SnapPosition(Vector3 point)
		{
			return new Vector3(CellCenter(Cell(point.x)), point.y, CellCenter(Cell(point.z)));
		}

		public static float SnapYaw(float degrees)
		{
			return Mathf.Repeat(Mathf.Round(degrees / 90f) * 90f, 360f);
		}

		public static Quaternion SnapRotation(Quaternion rotation, Vector3 up)
		{
			up = ((up.sqrMagnitude > 1E-06f) ? up.normalized : Vector3.up);
			Vector3 vector = Vector3.ProjectOnPlane(rotation * Vector3.forward, Vector3.up);
			float degrees = ((vector.sqrMagnitude > 1E-06f) ? (Mathf.Atan2(vector.x, vector.z) * 57.29578f) : 0f);
			Vector3 vector2 = Quaternion.Euler(0f, SnapYaw(degrees), 0f) * Vector3.forward;
			Vector3 vector3 = Vector3.ProjectOnPlane(vector2, up);
			return Quaternion.LookRotation((vector3.sqrMagnitude > 1E-06f) ? vector3.normalized : vector2, up);
		}
	}
}
