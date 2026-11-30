using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class FencePlacement
	{
		public const float Length = 2.4f;

		public const float Height = 0.8f;

		public static Vector3 End(Pose pose, int sign)
		{
			return pose.position + pose.rotation * Vector3.right * ((float)sign * 2.4f * 0.5f);
		}

		public static bool JoinsAtEnd(Pose a, Pose b)
		{
			if (Vector3.Distance(a.position, b.position) < 1.5600001f)
			{
				return false;
			}
			for (int i = -1; i <= 1; i += 2)
			{
				for (int j = -1; j <= 1; j += 2)
				{
					if (Vector3.Distance(End(a, i), End(b, j)) < 0.12f)
					{
						return true;
					}
				}
			}
			return false;
		}

		public static bool Snap(ref Pose pose)
		{
			Pose pose2 = pose;
			float num = 0.7225f;
			bool result = false;
			foreach (HayInventoryWorldItem activeInstance in HayInventoryWorldItem.ActiveInstances)
			{
				if (activeInstance == null || !activeInstance.ToolActive || activeInstance.Tool != HayTool.Fence)
				{
					continue;
				}
				Pose pose3 = new Pose(activeInstance.transform.position, activeInstance.transform.rotation);
				float num2 = Mathf.DeltaAngle(activeInstance.transform.eulerAngles.y, pose2.rotation.eulerAngles.y);
				Quaternion quaternion = activeInstance.transform.rotation * Quaternion.Euler(0f, Mathf.Round(num2 / 45f) * 45f, 0f);
				for (int i = -1; i <= 1; i += 2)
				{
					for (int j = -1; j <= 1; j += 2)
					{
						Pose pose4 = new Pose(End(pose3, j) - quaternion * Vector3.right * ((float)i * 2.4f * 0.5f), quaternion);
						float sqrMagnitude = (pose4.position - pose2.position).sqrMagnitude;
						if (!(sqrMagnitude >= num) && JoinsAtEnd(pose4, pose3))
						{
							num = sqrMagnitude;
							pose = pose4;
							result = true;
						}
					}
				}
			}
			return result;
		}
	}
}
