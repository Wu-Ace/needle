using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class PigSavePolicy
	{
		internal const int MaximumRestoredPigs = 32;

		internal static bool TryResolveRestorePose(NeedlePigSaveData record, out Vector3 position, out Quaternion rotation, out Vector3 home)
		{
			position = default;
			rotation = Quaternion.identity;
			home = default;
			if (record == null || record.respawn || !IsFinite(record.position))
			{
				return false;
			}
			position = record.position;
			rotation = Quaternion.Euler(0f, float.IsFinite(record.yaw) ? record.yaw : 0f, 0f);
			home = (IsFinite(record.home) ? record.home : position);
			return true;
		}

		internal static Vector3 KeepAboveGround(Vector3 position, bool hasGround, float groundHeight, float clearance)
		{
			if (hasGround && float.IsFinite(groundHeight) && position.y < groundHeight + clearance)
			{
				position.y = groundHeight + clearance;
			}
			return position;
		}

		private static bool IsFinite(Vector3 value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y))
			{
				return float.IsFinite(value.z);
			}
			return false;
		}
	}
}
