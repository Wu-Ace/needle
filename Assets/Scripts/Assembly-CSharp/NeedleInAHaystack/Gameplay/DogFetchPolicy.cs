using System.Collections.Generic;

namespace NeedleInAHaystack.Gameplay
{
	internal static class DogFetchPolicy
	{
		internal const float FetchRadius = 40f;

		internal const float MaximumItemHeight = 1.05f;

		internal const float SettledSeconds = 2f;

		internal const float SettledSpeed = 0.35f;

		internal const float MouthReach = 0.55f;

		internal const float UnreachableSeconds = 90f;

		internal const float DeliverySeconds = 1.6f;

		internal const float ScanSeconds = 1.25f;

		internal const uint CourtBasketballId = 3154116609u;

		internal static bool IsFetchableFind(BuriedFindType type, uint findId)
		{
			if (type != BuriedFindType.Rock && type != BuriedFindType.Bone && type != BuriedFindType.JokerNeedle && findId != 3154116609u)
			{
				return findId != 0;
			}
			return false;
		}

		internal static bool IsLooseAndSettled(bool held, bool stowed, bool kinematic, bool riding, float speed, bool reserved)
		{
			if (!held && !stowed && !kinematic && !riding && !reserved && float.IsFinite(speed))
			{
				return speed <= 0.35f;
			}
			return false;
		}

		internal static bool IsAtGroundHeight(float itemY, float groundY)
		{
			if (float.IsFinite(itemY) && float.IsFinite(groundY) && itemY - groundY <= 1.05f)
			{
				return itemY - groundY >= -1.5f;
			}
			return false;
		}

		internal static string Key(DogFetchKind kind, uint identity)
		{
			int num = (int)kind;
			return num + ":" + identity;
		}

		internal static int ChooseNearest(IReadOnlyList<float> distances)
		{
			int result = -1;
			float num = float.PositiveInfinity;
			if (distances == null)
			{
				return -1;
			}
			for (int i = 0; i < distances.Count; i++)
			{
				float num2 = distances[i];
				if (float.IsFinite(num2) && !(num2 >= num))
				{
					result = i;
					num = num2;
				}
			}
			return result;
		}
	}
}
