using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class DogSavePolicy
	{
		internal const int MaximumSavedDogs = 6;

		internal static void Normalize(List<NeedleDogSaveData> dogs)
		{
			if (dogs == null)
			{
				return;
			}
			dogs.RemoveAll((NeedleDogSaveData dog) => dog == null);
			if (dogs.Count > 6)
			{
				dogs.RemoveRange(6, dogs.Count - 6);
			}
			foreach (NeedleDogSaveData dog in dogs)
			{
				NeedleDogSaveData needleDogSaveData = dog;
				if (needleDogSaveData.tamerId == null)
				{
					needleDogSaveData.tamerId = string.Empty;
				}
				dog.fetched = Math.Max(0, dog.fetched);
				if (!IsFinite(dog.position))
				{
					dog.respawn = true;
				}
				if (!float.IsFinite(dog.yaw))
				{
					dog.yaw = 0f;
				}
				if (!IsFinite(dog.home))
				{
					dog.home = (IsFinite(dog.position) ? dog.position : Vector3.zero);
				}
			}
		}

		internal static bool TryResolveRestorePose(NeedleDogSaveData record, out Vector3 position, out Quaternion rotation, out Vector3 home)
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
