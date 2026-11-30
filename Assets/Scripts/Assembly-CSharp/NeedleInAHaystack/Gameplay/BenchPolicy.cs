using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class BenchPolicy
	{
		public const string ModelResource = "Structures/Bench";

		public const int SeatCount = 3;

		public const float SourceGround = 0.9709f;

		public const float SourceSeatTop = 190.4173f;

		public const float SeatHeight = 0.54f;

		public const float ModelScale = 0.0028504105f;

		public const float HalfLength = 0.9032f;

		public const float HalfDepth = 0.9822f;

		public const float TableTop = 0.9132f;

		public const float TableUnderside = 0.8586f;

		public const float TableHalfLength = 0.9021f;

		public const float TableHalfDepth = 0.508f;

		public const float SeatUnderside = 0.486f;

		public const float SeatBackZ = 0.7307f;

		public const float SeatFrontZ = 0.9753f;

		public const float SupportBottom = 0.3644f;

		public const float SupportInnerX = 0.6376f;

		public const float SupportOuterX = 0.7255f;

		public const float LegInnerX = 0.7046f;

		public const float LegOuterX = 0.8042f;

		public const float LegFootInnerZ = 0.624f;

		public const float LegFootOuterZ = 0.7506f;

		public const float LegTopY = 0.8514f;

		public const float LegTopInnerZ = 0.2372f;

		public const float LegTopOuterZ = 0.3637f;

		public static readonly Vector3 Size = new Vector3(1.82f, 0.92f, 1.98f);

		public static readonly float[] SeatX = new float[3] { -0.6f, 0f, 0.6f };

		public const float HipJointAboveSeat = 0.085f;

		public const float HipJointFromSeatBack = 0.105f;

		public const float ShinForwardDegrees = 8f;

		public const float FootHalfSpread = 0.12f;

		public const float CrewHipJointHeight = 1.0705f;

		public const float ExitClearance = 0.6f;

		public const float HandAlongThigh = 0.48f;

		public const float HandAboveThigh = 0.085f;

		public const float HandOutward = 0.045f;

		public static readonly Vector3 SeatedElbowPole = new Vector3(0.3f, -0.6f, -0.7f);

		public const int ExitChoices = 4;

		public static Vector3 ModelOffset => new Vector3(0f, -0.0027674637f, 0f);

		public static bool IsValidSeat(int seat)
		{
			if (seat >= 0)
			{
				return seat < 3;
			}
			return false;
		}

		public static Vector3 HipJointLocal(int seat)
		{
			return new Vector3(SeatX[Mathf.Clamp(seat, 0, 2)], 0.625f, 0.83570004f);
		}

		public static Vector3 SeatRootLocal(int seat)
		{
			return HipJointLocal(seat) - Vector3.up * 1.0705f;
		}

		public static Vector3 ExitLocal(int seat, int choice)
		{
			float num = SeatX[Mathf.Clamp(seat, 0, 2)];
			return choice switch
			{
				0 => new Vector3(num, 0f, 1.5753f), 
				1 => new Vector3(num, 0f, -1.5822f), 
				2 => new Vector3(Mathf.Sign((num == 0f) ? 1f : num) * 1.5032f, 0f, 0.85300004f), 
				_ => new Vector3(num, 0.9132f, 0f), 
			};
		}

		public static Vector3 SeatedAnkleLocal(int seat, float side, float thigh, float shin, float ankleHeight)
		{
			Vector3 vector = HipJointLocal(seat);
			thigh = Mathf.Max(0.05f, thigh);
			shin = Mathf.Max(0.05f, shin);
			float f = MathF.PI * 2f / 45f;
			float num = Mathf.Clamp(ankleHeight + shin * Mathf.Cos(f) - vector.y, (0f - thigh) * 0.9f, thigh * 0.9f);
			float num2 = Mathf.Sqrt(thigh * thigh - num * num);
			return new Vector3(vector.x + Mathf.Sign(side) * 0.12f, ankleHeight, vector.z + num2 + shin * Mathf.Sin(f));
		}

		public static Quaternion SeatRotation(Quaternion bench)
		{
			Vector3 vector = Vector3.ProjectOnPlane(bench * Vector3.forward, Vector3.up);
			if (vector.sqrMagnitude < 0.0001f)
			{
				vector = Vector3.ProjectOnPlane(bench * Vector3.up, Vector3.up);
			}
			if (!(vector.sqrMagnitude < 0.0001f))
			{
				return Quaternion.LookRotation(vector.normalized, Vector3.up);
			}
			return Quaternion.identity;
		}

		public static float SeatYaw(Quaternion bench)
		{
			return SeatRotation(bench).eulerAngles.y;
		}

		public static int ChooseSeat(int takenMask, float localX)
		{
			int result = -1;
			float num = float.PositiveInfinity;
			for (int i = 0; i < 3; i++)
			{
				if ((takenMask & (1 << i)) == 0)
				{
					float num2 = Mathf.Abs(SeatX[i] - (float.IsFinite(localX) ? localX : 0f));
					if (!(num2 >= num))
					{
						num = num2;
						result = i;
					}
				}
			}
			return result;
		}

		public static int FreeSeats(int takenMask)
		{
			int num = 0;
			for (int i = 0; i < 3; i++)
			{
				if ((takenMask & (1 << i)) == 0)
				{
					num++;
				}
			}
			return num;
		}
	}
}
