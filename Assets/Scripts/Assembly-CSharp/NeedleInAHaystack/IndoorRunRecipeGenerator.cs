using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class IndoorRunRecipeGenerator
	{
		private struct DeterministicRandom
		{
			private uint state;

			public DeterministicRandom(uint seed)
			{
				state = ((seed == 0) ? 2654435769u : seed);
			}

			public uint NextUInt()
			{
				uint num = state;
				num ^= num << 13;
				num ^= num >> 17;
				num ^= num << 5;
				state = ((num == 0) ? 2738958700u : num);
				return state;
			}

			public bool NextBool()
			{
				return (NextUInt() & 1) != 0;
			}

			public int NextInt(int minimumInclusive, int maximumExclusive)
			{
				if (maximumExclusive <= minimumInclusive)
				{
					return minimumInclusive;
				}
				uint num = (uint)(maximumExclusive - minimumInclusive);
				return minimumInclusive + (int)(NextUInt() % num);
			}
		}

		public const int PropCatalogCount = 7;

		private const int ConservativePlayerContributionCentimeters = 350;

		private const float SeesawLeverArm = 3.25f;

		private const float SeesawSafetyDivisor = 1.25f;

		private const float PlayerMassKilograms = 80f;

		private const float SeesawPlayerLeverArm = 4.1f;

		private const float SeesawPlayerCounterbalanceAssist = 0.72f;

		private const float StandardGravity = 9.81f;

		private static readonly int[] PropWeightTenths = new int[7] { 18, 26, 31, 15, 43, 29, 37 };

		private static readonly int[] PropStackHeightCentimeters = new int[7] { 100, 200, 140, 75, 280, 115, 240 };

		private static readonly float[] PropBaseMass = new float[7] { 9.77f, 11.15f, 11.23f, 7.85f, 11.24f, 11.57f, 11.18f };

		private static readonly int[] BaseTargetHeightCentimeters = new int[8] { 625, 710, 790, 870, 960, 1050, 1170, 1300 };

		private static readonly uint[] SafeMasks = new uint[8] { 90u, 86u, 117u, 118u, 123u, 125u, 127u, 127u };

		public static IndoorRunRecipe Generate(uint seed, int partySize)
		{
			partySize = Mathf.Clamp(partySize, 1, 4);
			DeterministicRandom random = new DeterministicRandom((seed == 0) ? 3272702557u : seed);
			int num = random.NextInt(2, 8);
			int num2 = PickSeparatedStage(ref random, num);
			IndoorStageModifierKind[] array = BuildModifiers(ref random, num, num2);
			IndoorRunRecipe indoorRunRecipe = new IndoorRunRecipe
			{
				GenerationVersion = 1,
				Seed = seed,
				PartySize = (byte)partySize
			};
			for (int i = 0; i < 8; i++)
			{
				int num3 = Mathf.Min(7, 4 + i / 2);
				int num4 = random.NextInt(-22, 23);
				int num5 = BaseTargetHeightCentimeters[i] + num4;
				int num6 = Mathf.Max(100, num5 - 350);
				uint num7 = SelectCertifiedPropMask(ref random, num3, num6, i);
				IndoorStageObjectiveKind indoorStageObjectiveKind = ((i == num) ? IndoorStageObjectiveKind.ExactWeightScale : ((i == num2) ? IndoorStageObjectiveKind.Seesaw : IndoorStageObjectiveKind.HangingInsertion));
				uint num8 = 0u;
				int scaleTargetTenths = 0;
				uint seesawWitnessMask = 0u;
				int seesawRequiredTorqueTenths = 0;
				switch (indoorStageObjectiveKind)
				{
				case IndoorStageObjectiveKind.ExactWeightScale:
					num8 = SelectSubset(ref random, num7, 2, Mathf.Min(4, num3));
					scaleTargetTenths = SumWeightTenths(num8);
					break;
				case IndoorStageObjectiveKind.Seesaw:
					seesawWitnessMask = SelectHeaviestPhysicalSubset(num7, Mathf.Min(4, num3));
					seesawRequiredTorqueTenths = GetRequiredSeesawTorqueTenths();
					break;
				}
				IndoorStageRecipe stage = new IndoorStageRecipe
				{
					StageIndex = (byte)i,
					ObjectiveKind = indoorStageObjectiveKind,
					ModifierKind = array[i],
					SupplySide = ((!random.NextBool()) ? IndoorSupplySide.Right : IndoorSupplySide.Left),
					ContentSeed = (int)random.NextUInt(),
					SelectedPropMask = num7,
					ScaleWitnessMask = num8,
					SeesawWitnessMask = seesawWitnessMask,
					RequiredPropCount = (byte)num3,
					TargetHeightCentimeters = (ushort)num5,
					TargetXCentimeters = (short)random.NextInt(-575, 576),
					MinimumHeightCentimeters = (ushort)num6,
					ScaleTargetTenths = scaleTargetTenths,
					SeesawRequiredTorqueTenths = seesawRequiredTorqueTenths
				};
				indoorRunRecipe.SetStage(i, stage);
			}
			if (!TryValidate(indoorRunRecipe, out var reason))
			{
				throw new InvalidOperationException($"Deterministic indoor recipe {seed} failed validation: {reason}");
			}
			return indoorRunRecipe;
		}

		public static bool TryValidate(IndoorRunRecipe recipe, out string reason)
		{
			reason = string.Empty;
			if (!recipe.IsInitialized || recipe.PartySize < 1 || recipe.PartySize > 4)
			{
				reason = "invalid generation version or party size";
				return false;
			}
			int num = 0;
			int num2 = 0;
			int num3 = 0;
			int num4 = -1;
			int num5 = -1;
			int num6 = 0;
			int num7 = 0;
			for (int i = 0; i < 8; i++)
			{
				IndoorStageRecipe stage = recipe.GetStage(i);
				if (stage.StageIndex != i || stage.RequiredPropCount < 1 || CountBits(stage.SelectedPropMask) != stage.RequiredPropCount || (stage.SelectedPropMask & 0xFFFFFF80u) != 0)
				{
					reason = $"stage {i} has an invalid selected prop set";
					return false;
				}
				if (SumStackHeightCentimeters(stage.SelectedPropMask) < stage.MinimumHeightCentimeters || stage.TargetHeightCentimeters < stage.MinimumHeightCentimeters || Mathf.Abs(stage.TargetXCentimeters) > 600)
				{
					reason = $"stage {i} lacks its certified height witness";
					return false;
				}
				switch (stage.ObjectiveKind)
				{
				case IndoorStageObjectiveKind.HangingInsertion:
					num++;
					if (stage.ScaleWitnessMask != 0 || stage.SeesawWitnessMask != 0)
					{
						reason = $"insertion stage {i} carries an unrelated witness";
						return false;
					}
					break;
				case IndoorStageObjectiveKind.ExactWeightScale:
					num2++;
					num4 = i;
					if (!IsNonTrivialSubset(stage.ScaleWitnessMask, stage.SelectedPropMask) || SumWeightTenths(stage.ScaleWitnessMask) != stage.ScaleTargetTenths)
					{
						reason = $"scale stage {i} has no exact subset witness";
						return false;
					}
					break;
				case IndoorStageObjectiveKind.Seesaw:
				{
					num3++;
					num5 = i;
					int num8 = SumSeesawTorqueTenths(stage.SeesawWitnessMask, 1);
					if (!IsNonTrivialSubset(stage.SeesawWitnessMask, stage.SelectedPropMask) || stage.SeesawRequiredTorqueTenths <= 0 || num8 < Mathf.CeilToInt((float)stage.SeesawRequiredTorqueTenths * 1.25f))
					{
						reason = $"seesaw stage {i} has no torque-margin witness";
						return false;
					}
					break;
				}
				default:
					reason = $"stage {i} has an unknown objective";
					return false;
				}
				if (stage.ModifierKind == IndoorStageModifierKind.FanFromWest || stage.ModifierKind == IndoorStageModifierKind.FanFromEast)
				{
					num6++;
				}
				else if (stage.ModifierKind == IndoorStageModifierKind.SlipperyFloor)
				{
					num7++;
				}
				if ((i == 0 && stage.ModifierKind != IndoorStageModifierKind.None) || (stage.ObjectiveKind == IndoorStageObjectiveKind.ExactWeightScale && stage.ModifierKind != IndoorStageModifierKind.None) || (stage.ObjectiveKind == IndoorStageObjectiveKind.Seesaw && stage.ModifierKind != IndoorStageModifierKind.None))
				{
					reason = $"stage {i} has an unsafe modifier combination";
					return false;
				}
			}
			if (num != 6 || num2 != 1 || num3 != 1 || Mathf.Abs(num4 - num5) <= 1 || num6 < 2 || num7 < 2)
			{
				reason = "run distribution contract was not satisfied";
				return false;
			}
			return true;
		}

		public static int GetPropWeightTenths(int catalogIndex)
		{
			if (catalogIndex < 0 || catalogIndex >= 7)
			{
				throw new ArgumentOutOfRangeException("catalogIndex");
			}
			return PropWeightTenths[catalogIndex];
		}

		public static int GetPropStackHeightCentimeters(int catalogIndex)
		{
			if (catalogIndex < 0 || catalogIndex >= 7)
			{
				throw new ArgumentOutOfRangeException("catalogIndex");
			}
			return PropStackHeightCentimeters[catalogIndex];
		}

		public static int GetPropSeesawTorqueTenths(int catalogIndex, int partySize)
		{
			if (catalogIndex < 0 || catalogIndex >= 7)
			{
				throw new ArgumentOutOfRangeException("catalogIndex");
			}
			float[] array = new float[4] { 1f, 1.75f, 2.55f, 3.25f };
			return Mathf.RoundToInt(PropBaseMass[catalogIndex] * array[Mathf.Clamp(partySize, 1, 4) - 1] * 9.81f * 3.25f * 10f);
		}

		public static int GetRequiredSeesawTorqueTenths()
		{
			return Mathf.CeilToInt(9009.504f);
		}

		public static int CountBits(uint mask)
		{
			int num = 0;
			while (mask != 0)
			{
				mask &= mask - 1;
				num++;
			}
			return num;
		}

		private static int PickSeparatedStage(ref DeterministicRandom random, int first)
		{
			int[] array = new int[8];
			int maximumExclusive = 0;
			for (int i = 2; i < 8; i++)
			{
				if (Mathf.Abs(i - first) > 1)
				{
					array[maximumExclusive++] = i;
				}
			}
			return array[random.NextInt(0, maximumExclusive)];
		}

		private static IndoorStageModifierKind[] BuildModifiers(ref DeterministicRandom random, int scaleStage, int seesawStage)
		{
			IndoorStageModifierKind[] array = new IndoorStageModifierKind[8];
			int[] array2 = new int[8];
			int count = 0;
			for (int i = 1; i < 8; i++)
			{
				if (i != scaleStage && i != seesawStage)
				{
					array2[count++] = i;
				}
			}
			Shuffle(array2, count, ref random);
			array[array2[0]] = IndoorStageModifierKind.SlipperyFloor;
			array[array2[1]] = IndoorStageModifierKind.SlipperyFloor;
			count = 0;
			for (int j = 1; j < 8; j++)
			{
				if (j != scaleStage && j != seesawStage && array[j] == IndoorStageModifierKind.None)
				{
					array2[count++] = j;
				}
			}
			Shuffle(array2, count, ref random);
			array[array2[0]] = (random.NextBool() ? IndoorStageModifierKind.FanFromWest : IndoorStageModifierKind.FanFromEast);
			array[array2[1]] = (random.NextBool() ? IndoorStageModifierKind.FanFromWest : IndoorStageModifierKind.FanFromEast);
			return array;
		}

		private static uint SelectCertifiedPropMask(ref DeterministicRandom random, int count, int minimumHeight, int stageIndex)
		{
			for (int i = 0; i < 64; i++)
			{
				uint num = SelectSubset(ref random, 127u, count, count);
				if (SumStackHeightCentimeters(num) >= minimumHeight)
				{
					return num;
				}
			}
			return SafeMasks[Mathf.Clamp(stageIndex, 0, SafeMasks.Length - 1)];
		}

		private static uint SelectSubset(ref DeterministicRandom random, uint allowedMask, int minimumCount, int maximumCount)
		{
			int max = CountBits(allowedMask);
			int num = Mathf.Clamp(random.NextInt(minimumCount, maximumCount + 1), 1, max);
			int[] array = new int[7];
			int count = 0;
			for (int i = 0; i < 7; i++)
			{
				if ((allowedMask & (uint)(1 << i)) != 0)
				{
					array[count++] = i;
				}
			}
			Shuffle(array, count, ref random);
			uint num2 = 0u;
			for (int j = 0; j < num; j++)
			{
				num2 |= (uint)(1 << array[j]);
			}
			return num2;
		}

		private static uint SelectHeaviestPhysicalSubset(uint allowedMask, int count)
		{
			uint num = 0u;
			for (int i = 0; i < count; i++)
			{
				int num2 = -1;
				float num3 = float.NegativeInfinity;
				for (int j = 0; j < 7; j++)
				{
					uint num4 = (uint)(1 << j);
					if ((allowedMask & num4) != 0 && (num & num4) == 0 && !(PropBaseMass[j] <= num3))
					{
						num3 = PropBaseMass[j];
						num2 = j;
					}
				}
				if (num2 >= 0)
				{
					num |= (uint)(1 << num2);
				}
			}
			return num;
		}

		private static bool IsNonTrivialSubset(uint witness, uint selected)
		{
			int num = CountBits(witness);
			if (witness != 0 && (witness & ~selected) == 0 && num >= 2)
			{
				return num <= 4;
			}
			return false;
		}

		private static int SumWeightTenths(uint mask)
		{
			int num = 0;
			for (int i = 0; i < 7; i++)
			{
				if ((mask & (uint)(1 << i)) != 0)
				{
					num += PropWeightTenths[i];
				}
			}
			return num;
		}

		private static int SumStackHeightCentimeters(uint mask)
		{
			int num = 0;
			for (int i = 0; i < 7; i++)
			{
				if ((mask & (uint)(1 << i)) != 0)
				{
					num += PropStackHeightCentimeters[i];
				}
			}
			return num;
		}

		private static int SumSeesawTorqueTenths(uint mask, int partySize)
		{
			int num = 0;
			for (int i = 0; i < 7; i++)
			{
				if ((mask & (uint)(1 << i)) != 0)
				{
					num += GetPropSeesawTorqueTenths(i, partySize);
				}
			}
			return num;
		}

		private static void Shuffle(int[] values, int count, ref DeterministicRandom random)
		{
			for (int num = count - 1; num > 0; num--)
			{
				int num2 = random.NextInt(0, num + 1);
				ref int reference = ref values[num];
				ref int reference2 = ref values[num2];
				int num3 = values[num2];
				int num4 = values[num];
				reference = num3;
				reference2 = num4;
			}
		}
	}
}
