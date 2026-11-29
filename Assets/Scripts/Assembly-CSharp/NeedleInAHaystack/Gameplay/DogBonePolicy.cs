namespace NeedleInAHaystack.Gameplay
{
	internal static class DogBonePolicy
	{
		internal const uint FirstId = 2986344448u;

		internal const uint IdCount = 16777216u;

		internal const int MaximumLooseBones = 8;

		internal const int MaximumBoneRecords = 32;

		internal const float DropLift = 0.35f;

		internal const float DropPopSpeed = 1.6f;

		internal static bool IsBoneId(uint id)
		{
			if (id >= 2986344448u)
			{
				return (uint)((int)id - -1308622848) < 16777216u;
			}
			return false;
		}

		internal static uint NextId(uint cursor)
		{
			uint num = (IsBoneId(cursor) ? ((uint)((int)cursor - -1308622848 + 1)) : 0u);
			return 2986344448u + num % 16777216;
		}

		internal static bool MayDrop(int looseBones, int boneRecords, out bool retireOldestLoose)
		{
			retireOldestLoose = looseBones >= 8 || boneRecords >= 32;
			if (retireOldestLoose)
			{
				return looseBones > 0;
			}
			return true;
		}
	}
}
