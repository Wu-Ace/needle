using System;

namespace NeedleInAHaystack.Gameplay
{
	public static class HayGambleWheelMath
	{
		public const int BasisPointTotal = 10000;

		public const int OutcomeCount = 5;

		public static int GetBasisPoints(int outcomeIndex)
		{
			return outcomeIndex switch
			{
				0 => 5800, 
				1 => 2975, 
				2 => 900, 
				3 => 300, 
				4 => 25, 
				_ => throw new ArgumentOutOfRangeException("outcomeIndex"), 
			};
		}

		public static int GetMultiplier(int outcomeIndex)
		{
			return outcomeIndex switch
			{
				0 => 0, 
				1 => 1, 
				2 => 2, 
				3 => 5, 
				4 => 100, 
				_ => throw new ArgumentOutOfRangeException("outcomeIndex"), 
			};
		}

		public static int ResolveOutcomeIndex(int rollBasisPoints)
		{
			if (rollBasisPoints < 0 || rollBasisPoints >= 10000)
			{
				throw new ArgumentOutOfRangeException("rollBasisPoints");
			}
			int num = 0;
			for (int i = 0; i < 5; i++)
			{
				num += GetBasisPoints(i);
				if (rollBasisPoints < num)
				{
					return i;
				}
			}
			throw new InvalidOperationException("The wheel odds do not cover every basis point.");
		}

		public static int CalculatePayout(int raritySaleValue, int multiplier)
		{
			long num = (long)Math.Max(0, raritySaleValue) * (long)Math.Max(0, multiplier);
			if (num < int.MaxValue)
			{
				return (int)num;
			}
			return int.MaxValue;
		}

		public static bool IsAcceptableStake(bool isHeld, bool isNeedle, bool isBundle, HayRarity rarity)
		{
			if (isHeld && !isNeedle && !isBundle)
			{
				return rarity != HayRarity.Common;
			}
			return false;
		}

		public static bool TrySettle(ref HayGambleSpinState state, ref int crewCash)
		{
			if (!state.Active)
			{
				return false;
			}
			state.Active = false;
			if (state.PayoutCredited)
			{
				return false;
			}
			crewCash = (int)Math.Min(2147483647L, (long)Math.Max(0, crewCash) + (long)Math.Max(0, state.Payout));
			state.PayoutCredited = true;
			return true;
		}

		public static float ResolveSegmentCenterDegrees(int outcomeIndex)
		{
			int num = 0;
			for (int i = 0; i < outcomeIndex; i++)
			{
				num += GetBasisPoints(i);
			}
			return ((float)num + (float)GetBasisPoints(outcomeIndex) * 0.5f) / 10000f * 360f;
		}
	}
}
