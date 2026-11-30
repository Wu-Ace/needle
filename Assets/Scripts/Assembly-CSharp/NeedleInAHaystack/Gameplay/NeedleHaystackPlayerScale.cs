using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class NeedleHaystackPlayerScale
	{
		public const int MinimumPlayers = 1;

		public const int MaximumPlayers = 6;

		public const int ColossalSize = 7;

		public const int TitanSize = 8;

		public const int MaximumHaystackSize = 8;

		public const int DefaultPlayers = 1;

		public const int DefaultNewRunSize = 2;

		public const int LegacySavePlayers = 4;

		public const byte CurrentScaleVersion = 3;

		public const byte ImpossibleScaleVersion = 4;

		public const byte SpreadMultiHaystackScaleVersion = 5;

		public const byte WideMultiHaystackScaleVersion = 6;

		public const byte MultiHaystackScaleVersion = 7;

		public const byte TallColossalScaleVersion = 8;

		public const byte MaximumScaleVersion = 10;

		public const float NewRunSizeMultiplier = 1.1f;

		public const float NewRunSurfaceMultiplier = 1.21f;

		private const float FormerTwoPlayerSize = 1.18f;

		private const float MultiplayerSize = 1.416f;

		private const float SoloPieces = 1f;

		private const float MultiplayerPieces = 1.6666666f;

		private static readonly float[] SizeMultipliers = new float[8] { 1.18f, 1.416f, 1.5576f, 1.5576f, 1.6992f, 1.6992f, 1.8691201f, 2.1494882f };

		private static readonly double[] PieceMultipliers = new double[8] { 1.0, 1.6666666666666667, 2.2183333333333333, 2.2183333333333333, 2.88, 2.88, 3.83328, 5.82993972 };

		private static readonly int[] SelectableHaystackSizes = new int[6] { 1, 2, 4, 6, 7, 8 };

		public const float TitanRadiusMultiplier = 1.2f;

		public const float TitanHeightMultiplier = 1.1f;

		public static bool IsMultiHaystackVersion(byte version)
		{
			if (version != 5 && version != 6)
			{
				return version == 7;
			}
			return true;
		}

		public static bool UsesNewRunCurve(byte version)
		{
			if (version != 3 && version != 8 && version != 9 && version != 10 && version != 11)
			{
				return IsMultiHaystackVersion(version);
			}
			return true;
		}

		public static int NormalizeSelectableSize(int value)
		{
			if (value <= 4)
			{
				if (value > 1)
				{
					if (value == 2)
					{
						return 2;
					}
					return 4;
				}
				return 1;
			}
			if (value > 6)
			{
				if (value == 7)
				{
					return 7;
				}
				return 8;
			}
			return 6;
		}

		public static int CycleSelectableSize(int current, int direction)
		{
			int value = NormalizeSelectableSize(current);
			int num = Array.IndexOf(SelectableHaystackSizes, value);
			int num2 = ((direction >= 0) ? 1 : (SelectableHaystackSizes.Length - 1));
			return SelectableHaystackSizes[(num + num2) % SelectableHaystackSizes.Length];
		}

		public static int NewRunSize(int value, bool demo)
		{
			if (!demo)
			{
				return NormalizeSelectableSize(value);
			}
			return Mathf.Min(4, NormalizeSelectableSize(value));
		}

		public static int CycleNewRunSize(int current, int direction, bool demo)
		{
			int num = CycleSelectableSize(current, direction);
			while (demo && num >= 6)
			{
				num = CycleSelectableSize(num, direction);
			}
			return num;
		}

		public static NeedleDifficultyProfile ScaleLegacy(NeedleDifficultyProfile profile, int playerCount)
		{
			bool flag = Normalize(playerCount) == 1;
			float num = (flag ? 1.18f : 1.416f);
			return new NeedleDifficultyProfile(profile.Difficulty, profile.Radius * num, profile.Height * num, Mathf.RoundToInt((float)profile.HayPieces * (flag ? 1f : 1.6666666f)), profile.StrandScale);
		}

		public static byte ResolveSavedScaleVersion(NeedleDifficultyProfile profile, int playerCount, NeedleRunSaveData saved)
		{
			if (saved == null || !saved.initialized)
			{
				return 3;
			}
			if (saved.pileScaleVersion == 11) return 11;
            if (saved.pileScaleVersion == 10) return 10;
			if (saved.pileScaleVersion == 9) return 9;
			if (saved.pileScaleVersion == 4)
			{
				return 4;
			}
			if (saved.pileScaleVersion == 8)
			{
				return 8;
			}
			if (saved.pileScaleVersion == 7)
			{
				return 7;
			}
			if (saved.pileScaleVersion == 6)
			{
				return 6;
			}
			if (saved.pileScaleVersion == 5)
			{
				return 5;
			}
			if (saved.pileScaleVersion == 3)
			{
				return 3;
			}
			if (saved.pileScaleVersion == 2)
			{
				return 2;
			}
			NeedleDifficultyProfile needleDifficultyProfile = ScaleLegacy(profile, playerCount);
			if (saved.totalHayPieces != needleDifficultyProfile.HayPieces || !Mathf.Approximately(saved.radius, needleDifficultyProfile.Radius) || !Mathf.Approximately(saved.height, needleDifficultyProfile.Height))
			{
				return 1;
			}
			return 0;
		}

		internal static float SizeRelativeToLargest(int size)
		{
			return SizeMultipliers[Normalize(size) - 1] / SizeMultipliers[5];
		}

		public static int Normalize(int playerCount)
		{
			return Mathf.Clamp(playerCount, 1, 8);
		}

		public static int NormalizeSaved(int playerCount)
		{
			if (playerCount > 0)
			{
				if (playerCount <= 8)
				{
					return Normalize(playerCount);
				}
				return Math.Min(playerCount, 255);
			}
			return 4;
		}

		public static int ScaleShopPrice(int basePrice, int playerCount)
		{
			double num;
			if (FullGameEconomy.Active)
			{
				num = 1.0;
			}
			else
			{
				double num2;
				switch (Normalize(playerCount))
				{
				case 1:
					num2 = 1.0;
					break;
				case 2:
					num2 = 1.25;
					break;
				case 3:
				case 4:
					num2 = 1.65;
					break;
				default:
					num2 = 2.0;
					break;
				}
				num = num2;
			}
			double num3 = num;
			return WorkTimeEconomy.RoundPurchasePrice((double)Math.Max(0, basePrice) * num3);
		}

		public static int ScaleCrewUpgradePrice(int basePrice, int playerCount)
		{
			double num;
			if (FullGameEconomy.Active)
			{
				num = FullGameEconomy.SharedCrewMultiplier(FullGameEconomy.CrewFactor);
			}
			else
			{
				double num2;
				switch (Normalize(playerCount))
				{
				case 1:
					num2 = 1.0;
					break;
				case 2:
					num2 = 1.3;
					break;
				case 3:
				case 4:
					num2 = 2.5;
					break;
				default:
					num2 = 3.5;
					break;
				}
				num = num2;
			}
			double num3 = num;
			return WorkTimeEconomy.RoundPurchasePrice((double)Math.Max(0, basePrice) * num3);
		}

		public static NeedleDifficultyProfile ScaleProgression(NeedleDifficultyProfile profile, int playerCount)
		{
			NeedleDifficultyProfile needleDifficultyProfile = Scale(profile, playerCount);
			double num;
			switch (Normalize(playerCount))
			{
			case 1:
				num = 4.5;
				break;
			case 2:
				num = 4.8;
				break;
			case 3:
			case 4:
				num = 4.2;
				break;
			default:
				num = 4.0;
				break;
			}
			double num2 = num;
			int num3 = (int)Math.Min(30000000.0, Math.Round((double)needleDifficultyProfile.HayPieces * num2));
			float num4 = (float)Math.Pow((double)num3 / (double)needleDifficultyProfile.HayPieces, 1.0 / 3.0);
			return new NeedleDifficultyProfile(profile.Difficulty, needleDifficultyProfile.Radius * num4, needleDifficultyProfile.Height * num4, num3, needleDifficultyProfile.StrandScale);
		}

		public static int ProgressionRenderBudget(int players)
		{
			if (Normalize(players) != 1)
			{
				return 3502080;
			}
			return 2920448;
		}

		public static NeedleDifficultyProfile ScaleNewRun(NeedleDifficultyProfile profile, int playerCount)
		{
			NeedleDifficultyProfile needleDifficultyProfile = Scale(profile, playerCount);
			return new NeedleDifficultyProfile(needleDifficultyProfile.Difficulty, needleDifficultyProfile.Radius * 1.1f, needleDifficultyProfile.Height * 1.1f, (int)Math.Round((double)needleDifficultyProfile.HayPieces * 1.331), needleDifficultyProfile.StrandScale);
		}

		public static NeedleDifficultyProfile ScaleTallColossal(NeedleDifficultyProfile profile)
		{
			NeedleDifficultyProfile needleDifficultyProfile = ScaleNewRun(profile, 7);
			return new NeedleDifficultyProfile(needleDifficultyProfile.Difficulty, needleDifficultyProfile.Radius, needleDifficultyProfile.Height * 2f, (int)Math.Min(30000000.0, Math.Round((double)needleDifficultyProfile.HayPieces * 2.0)), needleDifficultyProfile.StrandScale);
		}

		public static NeedleDifficultyProfile ScaleTitan(NeedleDifficultyProfile profile)
		{
			NeedleDifficultyProfile needleDifficultyProfile = ScaleNewRun(profile, 7);
			double a = (double)needleDifficultyProfile.HayPieces * 2.0 * 1.2000000476837158 * 1.2000000476837158 * 1.100000023841858;
			return new NeedleDifficultyProfile(needleDifficultyProfile.Difficulty, needleDifficultyProfile.Radius * 1.2f, needleDifficultyProfile.Height * 2f * 1.1f, (int)Math.Min(50000000.0, Math.Round(a)), needleDifficultyProfile.StrandScale);
		}

		public static NeedleDifficultyProfile CapPreTitan(NeedleDifficultyProfile profile)
		{
			if (profile.HayPieces > 30000000)
			{
				return new NeedleDifficultyProfile(profile.Difficulty, profile.Radius, profile.Height, 30000000, profile.StrandScale);
			}
			return profile;
		}

		public static NeedleDifficultyProfile ScaleImpossibleRun()
		{
			NeedleDifficultyProfile needleDifficultyProfile = ScaleNewRun(NeedleRunDifficultyCatalog.Get(NeedleRunDifficulty.Easy), 6);
			return new NeedleDifficultyProfile(needleDifficultyProfile.Difficulty, needleDifficultyProfile.Radius * 1.1f, needleDifficultyProfile.Height * 1.1f, (int)Math.Round((double)needleDifficultyProfile.HayPieces * 1.331), needleDifficultyProfile.StrandScale);
		}

		public static NeedleDifficultyProfile Scale(NeedleDifficultyProfile profile, int playerCount)
		{
			int num = Normalize(playerCount);
			float num2 = SizeMultipliers[num - 1];
			double num3 = PieceMultipliers[num - 1];
			return new NeedleDifficultyProfile(profile.Difficulty, profile.Radius * num2, profile.Height * num2, Math.Max(1, (int)Math.Round((double)profile.HayPieces * num3)), profile.StrandScale);
		}

		public static string DisplayName(int playerCount)
		{
			return NormalizeSelectableSize(playerCount) switch
			{
				1 => "SMALL", 
				2 => "MEDIUM", 
				4 => "LARGE", 
				6 => "MASSIVE", 
				7 => "COLOSSAL", 
				_ => "TITAN", 
			};
		}
	}
}
