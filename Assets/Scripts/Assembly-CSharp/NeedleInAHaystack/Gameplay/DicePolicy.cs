using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class DicePolicy
	{
		public const int FaceCount = 6;

		private static readonly int[] PayoutPercents = new int[6] { -100, -50, -20, 20, 50, 100 };

		public const double TargetWinShare = 0.5;

		public const float LoadedCenterOfMassFraction = 0f;

		public const float MinimumThrowSpin = 14f;

		public const float MaximumThrowSpin = 24f;

		public const float MaximumAngularVelocity = 40f;

		public const float MinimumTumbleRadians = MathF.PI * 2f;

		public const float RestLinearSpeed = 0.06f;

		public const float RestAngularSpeed = 0.3f;

		public const float RestSeconds = 0.5f;

		public const float MinimumRollSeconds = 0.3f;

		public const float RollTimeoutSeconds = 30f;

		public const float TeleportDistance = 6f;

		public const double IncomeMinutesPerStake = 1.0;

		public const double RechargeSeconds = 60.0;

		public const int MaximumStakeCredits = 100000000;

		public static readonly int[] StakePercentOptions = new int[4] { 1, 5, 10, 25 };

		public const int DefaultStakePercent = 10;

		public static int WinningFaceCount
		{
			get
			{
				int num = 0;
				for (int i = 1; i <= 6; i++)
				{
					if (PayoutPercent(i) > 0)
					{
						num++;
					}
				}
				return num;
			}
		}

		public static double FairExpectedValuePercent
		{
			get
			{
				double num = 0.0;
				for (int i = 1; i <= 6; i++)
				{
					num += (double)PayoutPercent(i);
				}
				return num / 6.0;
			}
		}

		public static Vector3 LoadedCornerDirection => (LocalFaceNormal(1) + LocalFaceNormal(2) + LocalFaceNormal(3)).normalized;

		public static int PayoutPercent(int face)
		{
			if (face < 1 || face > 6)
			{
				return 0;
			}
			return PayoutPercents[face - 1];
		}

		public static double ExpectedValuePercent(IReadOnlyList<double> faceWeights)
		{
			if (faceWeights == null || faceWeights.Count < 6)
			{
				return 0.0;
			}
			double num = 0.0;
			double num2 = 0.0;
			for (int i = 1; i <= 6; i++)
			{
				double num3 = Math.Max(0.0, faceWeights[i - 1]);
				num += num3;
				num2 += num3 * (double)PayoutPercent(i);
			}
			if (!(num > 0.0))
			{
				return 0.0;
			}
			return num2 / num;
		}

		public static double ExpectedValuePercentAtWinShare(double winShare)
		{
			double num = Math.Clamp(double.IsNaN(winShare) ? 0.5 : winShare, 0.0, 1.0);
			double num2 = 0.0;
			double num3 = 0.0;
			int num4 = 0;
			for (int i = 1; i <= 6; i++)
			{
				int num5 = PayoutPercent(i);
				if (num5 > 0)
				{
					num2 += (double)num5;
					num4++;
				}
				else
				{
					num3 += (double)num5;
				}
			}
			int val = 6 - num4;
			return num * num2 / (double)Math.Max(1, num4) + (1.0 - num) * num3 / (double)Math.Max(1, val);
		}

		public static Vector3 LoadedCenterOfMassOffset(Vector3 halfExtents, float fraction)
		{
			Vector3 a = LocalFaceNormal(1) + LocalFaceNormal(2) + LocalFaceNormal(3);
			float num = (float.IsNaN(fraction) ? 0f : Mathf.Clamp(fraction, 0f, 0.9f));
			return Vector3.Scale(a, new Vector3(Mathf.Abs(halfExtents.x), Mathf.Abs(halfExtents.y), Mathf.Abs(halfExtents.z))) * num;
		}

		public static Vector3 LoadedCenterOfMass(BoxCollider box, float fraction)
		{
			if (!(box == null))
			{
				return box.center + LoadedCenterOfMassOffset(box.size * 0.5f, fraction);
			}
			return Vector3.zero;
		}

		public static Vector3 LocalFaceNormal(int face)
		{
			return face switch
			{
				1 => Vector3.up, 
				6 => Vector3.down, 
				2 => Vector3.left, 
				5 => Vector3.right, 
				3 => Vector3.back, 
				4 => Vector3.forward, 
				_ => Vector3.zero, 
			};
		}

		public static int FaceUp(Quaternion rotation)
		{
			if (!(rotation.x * rotation.x + rotation.y * rotation.y + rotation.z * rotation.z + rotation.w * rotation.w > 1E-06f))
			{
				return 1;
			}
			Vector3 rhs = Quaternion.Inverse(rotation.normalized) * Vector3.up;
			int result = 1;
			float num = float.NegativeInfinity;
			for (int i = 1; i <= 6; i++)
			{
				float num2 = Vector3.Dot(LocalFaceNormal(i), rhs);
				if (!(num2 <= num))
				{
					num = num2;
					result = i;
				}
			}
			return result;
		}

		public static Vector3 RandomSpin(float u1, float u2, float u3)
		{
			float num = Mathf.Clamp(2f * Clamp01(u1) - 1f, -1f, 1f);
			float f = MathF.PI * 2f * Clamp01(u2);
			float num2 = Mathf.Sqrt(Mathf.Max(0f, 1f - num * num));
			Vector3 vector = new Vector3(num2 * Mathf.Cos(f), num2 * Mathf.Sin(f), num);
			if (vector.sqrMagnitude < 1E-06f)
			{
				vector = Vector3.right;
			}
			return vector.normalized * Mathf.Lerp(14f, 24f, Clamp01(u3));
		}

		public static Quaternion RandomOrientation(float u1, float u2, float u3)
		{
			u1 = Clamp01(u1);
			float f = MathF.PI * 2f * Clamp01(u2);
			float f2 = MathF.PI * 2f * Clamp01(u3);
			float num = Mathf.Sqrt(1f - u1);
			float num2 = Mathf.Sqrt(u1);
			Quaternion quaternion = new Quaternion(num * Mathf.Sin(f), num * Mathf.Cos(f), num2 * Mathf.Sin(f2), num2 * Mathf.Cos(f2));
			float num3 = Mathf.Sqrt(quaternion.x * quaternion.x + quaternion.y * quaternion.y + quaternion.z * quaternion.z + quaternion.w * quaternion.w);
			if (!(num3 < 1E-06f))
			{
				return new Quaternion(quaternion.x / num3, quaternion.y / num3, quaternion.z / num3, quaternion.w / num3);
			}
			return Quaternion.identity;
		}

		private static float Clamp01(float value)
		{
			if (!float.IsNaN(value))
			{
				return Mathf.Clamp01(value);
			}
			return 0f;
		}

		public static int StakeFloorCredits(int stage)
		{
			if (stage > 0)
			{
				return stage switch
				{
					1 => 1500, 
					2 => 2500, 
					3 => 5000, 
					4 => 10000, 
					_ => 20000, 
				};
			}
			return 500;
		}

		public static double RechargeShare(double secondsSinceLastRoll)
		{
			if (double.IsNaN(secondsSinceLastRoll))
			{
				return 1.0;
			}
			return Math.Clamp(secondsSinceLastRoll / 60.0, 0.0, 1.0);
		}

		public static int NormalizeStakePercent(int percent)
		{
			if (Array.IndexOf(StakePercentOptions, percent) < 0)
			{
				return 10;
			}
			return percent;
		}

		public static int StakeCreditsFromCash(long crewCash, int percent, double secondsSinceLastRoll)
		{
			return WholeDollars(Math.Min(100000000.0, (double)Math.Max(0L, crewCash) * (double)NormalizeStakePercent(percent) / 100.0) * RechargeShare(secondsSinceLastRoll));
		}

		public static int StakeCredits(int stage, double creditsPerMinute, double secondsSinceLastRoll)
		{
			double num = (double.IsFinite(creditsPerMinute) ? Math.Max(0.0, creditsPerMinute) : 0.0);
			return WholeDollars(Math.Min(100000000.0, Math.Max(StakeFloorCredits(stage), num * 1.0)) * RechargeShare(secondsSinceLastRoll));
		}

		public static int OutcomeCredits(int face, int stakeCredits, long crewCash)
		{
			int num = PayoutPercent(face);
			if (num == 0 || stakeCredits <= 0)
			{
				return 0;
			}
			long num2 = WholeDollars(Math.Abs((double)stakeCredits * (double)num / 100.0));
			long num3 = Math.Max(0L, crewCash);
			if (num <= 0)
			{
				return -(int)Math.Min(num2, num3);
			}
			return CrewCashPolicy.Room(num3, num2);
		}

		private static int WholeDollars(double credits)
		{
			if (!(credits > 0.0))
			{
				return 100;
			}
			double num = Math.Round(Math.Min(credits, 100000000.0) / 100.0, MidpointRounding.AwayFromZero);
			return (int)Math.Max(100.0, num * 100.0);
		}
	}
}
