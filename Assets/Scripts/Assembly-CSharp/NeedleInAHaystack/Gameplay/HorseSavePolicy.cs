using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class HorseSavePolicy
	{
		internal const int MaximumRestoredHorses = 8;

		internal static bool TryResolveRestorePose(NeedleHorseSaveData record, out Vector3 position, out Quaternion rotation, out Vector3 home)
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

		internal static bool IsFinite(Vector3 value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y))
			{
				return float.IsFinite(value.z);
			}
			return false;
		}
	}
}
