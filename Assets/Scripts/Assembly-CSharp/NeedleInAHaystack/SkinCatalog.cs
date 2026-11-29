using System;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class SkinCatalog
	{
		public const bool Enabled = true;

		public const int TargetCount = 12;

		public static readonly string[] TargetNames = new string[12]
		{
			"Jumpsuit", "Gloves", "Boots", "Strap", "Hair", "Pitchfork", "Shovel", "Vacuum", "Bucket", "Wheelbarrow",
			"Metal detector", "Magnet"
		};

		public static readonly string[] PatternNames = new string[9] { "Original", "Candy stripe", "Confetti", "Patchwork", "Woodland camo", "Ink marble", "Contour lines", "Starlight", "Aurora" };

		public static bool TryGetTarget(HayTool tool, out SkinTarget target)
		{
			target = tool switch
			{
				HayTool.Pitchfork => SkinTarget.Pitchfork, 
				HayTool.Shovel => SkinTarget.Shovel, 
				HayTool.Vacuum => SkinTarget.Vacuum, 
				HayTool.Bucket => SkinTarget.Bucket, 
				HayTool.Wheelbarrow => SkinTarget.Wheelbarrow, 
				HayTool.MetalDetector => SkinTarget.MetalDetector, 
				HayTool.Magnet => SkinTarget.Magnet, 
				_ => (SkinTarget)byte.MaxValue, 
			};
			return (int)target < 12;
		}

		public static HayTool Tool(SkinTarget target)
		{
			return target switch
			{
				SkinTarget.Pitchfork => HayTool.Pitchfork, 
				SkinTarget.Shovel => HayTool.Shovel, 
				SkinTarget.Vacuum => HayTool.Vacuum, 
				SkinTarget.Bucket => HayTool.Bucket, 
				SkinTarget.Wheelbarrow => HayTool.Wheelbarrow, 
				SkinTarget.MetalDetector => HayTool.MetalDetector, 
				SkinTarget.Magnet => HayTool.Magnet, 
				_ => HayTool.None, 
			};
		}

		public static uint Hash(string text)
		{
			uint num = 2166136261u;
			string text2 = text ?? string.Empty;
			foreach (char c in text2)
			{
				num ^= c;
				num *= 16777619;
			}
			num ^= num >> 16;
			num *= 2146121005;
			num ^= num >> 15;
			num *= 2221713035u;
			return num ^ (num >> 16);
		}

		public static SkinReward Generate(string receipt, ClawPrizeRarity rarity)
		{
			if (!Guid.TryParseExact(receipt, "N", out var _) || rarity > ClawPrizeRarity.Exclusive)
			{
				throw new ArgumentException("Invalid skin prize receipt or rarity.");
			}
			uint num = Hash(receipt);
			uint num2 = Hash(receipt + ":pattern") % 100;
			SkinPattern skinPattern;
			switch (rarity)
			{
			case ClawPrizeRarity.Common:
			{
				int num6;
				switch (num2)
				{
				default:
					num6 = 3;
					break;
				case 60u:
				case 61u:
				case 62u:
				case 63u:
				case 64u:
				case 65u:
				case 66u:
				case 67u:
				case 68u:
				case 69u:
				case 70u:
				case 71u:
				case 72u:
				case 73u:
				case 74u:
				case 75u:
				case 76u:
				case 77u:
				case 78u:
				case 79u:
				case 80u:
				case 81u:
				case 82u:
				case 83u:
				case 84u:
				case 85u:
				case 86u:
				case 87u:
				case 88u:
				case 89u:
				case 90u:
				case 91u:
					num6 = 2;
					break;
				case 0u:
				case 1u:
				case 2u:
				case 3u:
				case 4u:
				case 5u:
				case 6u:
				case 7u:
				case 8u:
				case 9u:
				case 10u:
				case 11u:
				case 12u:
				case 13u:
				case 14u:
				case 15u:
				case 16u:
				case 17u:
				case 18u:
				case 19u:
				case 20u:
				case 21u:
				case 22u:
				case 23u:
				case 24u:
				case 25u:
				case 26u:
				case 27u:
				case 28u:
				case 29u:
				case 30u:
				case 31u:
				case 32u:
				case 33u:
				case 34u:
				case 35u:
				case 36u:
				case 37u:
				case 38u:
				case 39u:
				case 40u:
				case 41u:
				case 42u:
				case 43u:
				case 44u:
				case 45u:
				case 46u:
				case 47u:
				case 48u:
				case 49u:
				case 50u:
				case 51u:
				case 52u:
				case 53u:
				case 54u:
				case 55u:
				case 56u:
				case 57u:
				case 58u:
				case 59u:
					num6 = 1;
					break;
				}
				skinPattern = (SkinPattern)num6;
				break;
			}
			case ClawPrizeRarity.Rare:
			{
				int num4;
				switch (num2)
				{
				default:
					num4 = 5;
					break;
				case 55u:
				case 56u:
				case 57u:
				case 58u:
				case 59u:
				case 60u:
				case 61u:
				case 62u:
				case 63u:
				case 64u:
				case 65u:
				case 66u:
				case 67u:
				case 68u:
				case 69u:
				case 70u:
				case 71u:
				case 72u:
				case 73u:
				case 74u:
				case 75u:
				case 76u:
				case 77u:
				case 78u:
				case 79u:
				case 80u:
				case 81u:
				case 82u:
				case 83u:
				case 84u:
				case 85u:
				case 86u:
				case 87u:
				case 88u:
				case 89u:
					num4 = 3;
					break;
				case 0u:
				case 1u:
				case 2u:
				case 3u:
				case 4u:
				case 5u:
				case 6u:
				case 7u:
				case 8u:
				case 9u:
				case 10u:
				case 11u:
				case 12u:
				case 13u:
				case 14u:
				case 15u:
				case 16u:
				case 17u:
				case 18u:
				case 19u:
				case 20u:
				case 21u:
				case 22u:
				case 23u:
				case 24u:
				case 25u:
				case 26u:
				case 27u:
				case 28u:
				case 29u:
				case 30u:
				case 31u:
				case 32u:
				case 33u:
				case 34u:
				case 35u:
				case 36u:
				case 37u:
				case 38u:
				case 39u:
				case 40u:
				case 41u:
				case 42u:
				case 43u:
				case 44u:
				case 45u:
				case 46u:
				case 47u:
				case 48u:
				case 49u:
				case 50u:
				case 51u:
				case 52u:
				case 53u:
				case 54u:
					num4 = 4;
					break;
				}
				skinPattern = (SkinPattern)num4;
				break;
			}
			case ClawPrizeRarity.Legendary:
			{
				int num5;
				switch (num2)
				{
				default:
					num5 = 7;
					break;
				case 60u:
				case 61u:
				case 62u:
				case 63u:
				case 64u:
				case 65u:
				case 66u:
				case 67u:
				case 68u:
				case 69u:
				case 70u:
				case 71u:
				case 72u:
				case 73u:
				case 74u:
				case 75u:
				case 76u:
				case 77u:
				case 78u:
				case 79u:
				case 80u:
				case 81u:
				case 82u:
				case 83u:
				case 84u:
				case 85u:
				case 86u:
				case 87u:
				case 88u:
				case 89u:
				case 90u:
				case 91u:
				case 92u:
					num5 = 6;
					break;
				case 0u:
				case 1u:
				case 2u:
				case 3u:
				case 4u:
				case 5u:
				case 6u:
				case 7u:
				case 8u:
				case 9u:
				case 10u:
				case 11u:
				case 12u:
				case 13u:
				case 14u:
				case 15u:
				case 16u:
				case 17u:
				case 18u:
				case 19u:
				case 20u:
				case 21u:
				case 22u:
				case 23u:
				case 24u:
				case 25u:
				case 26u:
				case 27u:
				case 28u:
				case 29u:
				case 30u:
				case 31u:
				case 32u:
				case 33u:
				case 34u:
				case 35u:
				case 36u:
				case 37u:
				case 38u:
				case 39u:
				case 40u:
				case 41u:
				case 42u:
				case 43u:
				case 44u:
				case 45u:
				case 46u:
				case 47u:
				case 48u:
				case 49u:
				case 50u:
				case 51u:
				case 52u:
				case 53u:
				case 54u:
				case 55u:
				case 56u:
				case 57u:
				case 58u:
				case 59u:
					num5 = 5;
					break;
				}
				skinPattern = (SkinPattern)num5;
				break;
			}
			default:
			{
				int num3;
				switch (num2)
				{
				default:
					num3 = 6;
					break;
				case 60u:
				case 61u:
				case 62u:
				case 63u:
				case 64u:
				case 65u:
				case 66u:
				case 67u:
				case 68u:
				case 69u:
				case 70u:
				case 71u:
				case 72u:
				case 73u:
				case 74u:
				case 75u:
				case 76u:
				case 77u:
				case 78u:
				case 79u:
				case 80u:
				case 81u:
				case 82u:
				case 83u:
				case 84u:
				case 85u:
				case 86u:
				case 87u:
				case 88u:
				case 89u:
					num3 = 7;
					break;
				case 0u:
				case 1u:
				case 2u:
				case 3u:
				case 4u:
				case 5u:
				case 6u:
				case 7u:
				case 8u:
				case 9u:
				case 10u:
				case 11u:
				case 12u:
				case 13u:
				case 14u:
				case 15u:
				case 16u:
				case 17u:
				case 18u:
				case 19u:
				case 20u:
				case 21u:
				case 22u:
				case 23u:
				case 24u:
				case 25u:
				case 26u:
				case 27u:
				case 28u:
				case 29u:
				case 30u:
				case 31u:
				case 32u:
				case 33u:
				case 34u:
				case 35u:
				case 36u:
				case 37u:
				case 38u:
				case 39u:
				case 40u:
				case 41u:
				case 42u:
				case 43u:
				case 44u:
				case 45u:
				case 46u:
				case 47u:
				case 48u:
				case 49u:
				case 50u:
				case 51u:
				case 52u:
				case 53u:
				case 54u:
				case 55u:
				case 56u:
				case 57u:
				case 58u:
				case 59u:
					num3 = 8;
					break;
				}
				skinPattern = (SkinPattern)num3;
				break;
			}
			}
			SkinPattern skinPattern2 = skinPattern;
			return new SkinReward
			{
				receipt = receipt,
				target = (int)(Hash(receipt + ":target") % 12),
				style = (((num & 0xFFFFFF) << 8) | ((uint)rarity << 4) | (uint)skinPattern2)
			};
		}

		public static bool IsValidStyle(uint style)
		{
			if (style != 0)
			{
				if ((style & 0xF) >= 1 && (style & 0xF) <= 8)
				{
					return (style & 0xC0) == 0;
				}
				return false;
			}
			return true;
		}

		public static ClawPrizeRarity Rarity(uint style)
		{
			return (ClawPrizeRarity)((style >> 4) & 3);
		}

		public static SkinPattern Pattern(uint style)
		{
			return (SkinPattern)(style & 0xF);
		}

		public static Vector4 Parameters(uint style)
		{
			if (style != 0)
			{
				return new Vector4(style & 0xF, (style >> 8) & 0xFFF, (style >> 20) & 0xFFF, (style >> 4) & 3);
			}
			return Vector4.zero;
		}

		public static Color RarityColor(ClawPrizeRarity rarity)
		{
			return rarity switch
			{
				ClawPrizeRarity.Common => new Color(0.36f, 0.86f, 0.16f), 
				ClawPrizeRarity.Rare => new Color(0.1f, 0.48f, 1f), 
				ClawPrizeRarity.Legendary => new Color(1f, 0.69f, 0.06f), 
				_ => new Color(1f, 0.19f, 0.22f), 
			};
		}

		public static string Name(uint style)
		{
			return GameLocalization.Text(PatternNames[(uint)Pattern(style)]);
		}

		public static string TargetName(SkinTarget target)
		{
			return GameLocalization.Text(TargetNames[(uint)target]);
		}
	}
}
