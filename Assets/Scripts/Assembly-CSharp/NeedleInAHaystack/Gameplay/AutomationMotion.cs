using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class AutomationMotion
	{
		internal const float FlatShortSwingLift = 0.0001f;

		internal static Vector3 DronePosition(AutomationFlightState state, float progress)
		{
			if (state.Phase == 5)
			{
				float num = Mathf.Clamp01(progress);
				Vector3 vector = state.From - state.Pivot;
				Vector3 vector2 = Vector3.ProjectOnPlane(vector, Vector3.up);
				return state.Pivot + Quaternion.AngleAxis(num * 900f, Vector3.up) * vector2 * (1f - num) + Vector3.up * Mathf.Lerp(vector.y, 14f, num);
			}
			float num2 = Vector3.Distance(state.From, state.ViaA);
			float num3 = Vector3.Distance(state.ViaA, state.ViaB);
			float num4 = Vector3.Distance(state.ViaB, state.To);
			float num5 = Mathf.Clamp01(progress) * (num2 + num3 + num4);
			if (num5 < num2)
			{
				return Vector3.Lerp(state.From, state.ViaA, Mathf.SmoothStep(0f, 1f, num5 / Mathf.Max(num2, 0.001f)));
			}
			if (num5 < num2 + num3)
			{
				return Vector3.Lerp(state.ViaA, state.ViaB, Mathf.SmoothStep(0f, 1f, (num5 - num2) / Mathf.Max(num3, 0.001f)));
			}
			return Vector3.Lerp(state.ViaB, state.To, Mathf.SmoothStep(0f, 1f, (num5 - num2 - num3) / Mathf.Max(num4, 0.001f)));
		}

		internal static float SwingLift(float height, bool shortWay)
		{
			if (!shortWay)
			{
				return Mathf.Abs(height);
			}
			return 0f - Mathf.Max(0.0001f, Mathf.Abs(height));
		}

		internal static bool LongWayRound(AutomationFlightState state)
		{
			if (state.Phase == 2)
			{
				return !(state.Lift < 0f);
			}
			return false;
		}

		internal static bool SwingDirectionsDiffer(AutomationFlightState state)
		{
			int num;
			Vector3 vector;
			if (!(state.ViaA != Vector3.zero))
			{
				num = ((state.ViaB != Vector3.zero) ? 1 : 0);
				if (num == 0)
				{
					vector = state.From;
					goto IL_0036;
				}
			}
			else
			{
				num = 1;
			}
			vector = state.ViaA;
			goto IL_0036;
			IL_0036:
			Vector3 vector2 = vector;
			Vector3 vector3 = ((num != 0) ? state.ViaB : state.To);
			if ((vector2 - vector3).sqrMagnitude < 1E-06f)
			{
				return false;
			}
			return Mathf.Abs(SwingDegrees(vector2 - state.Pivot, vector3 - state.Pivot, longWay: false)) < 179.99f;
		}

		internal static Vector3 ArmPosition(AutomationFlightState state, float progress)
		{
			bool longWay = LongWayRound(state);
			float lift = Mathf.Abs(state.Lift);
			if (state.ViaA != Vector3.zero || state.ViaB != Vector3.zero)
			{
				float num = ArmArcLength(state.From, state.ViaA, state.Pivot, 0f, longWay: false);
				float num2 = ArmArcLength(state.ViaA, state.ViaB, state.Pivot, lift, longWay);
				float num3 = ArmArcLength(state.ViaB, state.To, state.Pivot, 0f, longWay: false);
				float num4 = Mathf.Clamp01(progress) * (num + num2 + num3);
				if (num4 < num)
				{
					return ArmArc(state.From, state.ViaA, state.Pivot, num4 / Mathf.Max(0.001f, num), 0f);
				}
				if (num4 < num + num2)
				{
					return ArmArc(state.ViaA, state.ViaB, state.Pivot, (num4 - num) / Mathf.Max(0.001f, num2), lift, longWay);
				}
				return ArmArc(state.ViaB, state.To, state.Pivot, (num4 - num - num2) / Mathf.Max(0.001f, num3), 0f);
			}
			return ArmArc(state.From, state.To, state.Pivot, progress, lift, longWay);
		}

		private static float SwingDegrees(Vector3 from, Vector3 to, bool longWay)
		{
			float num = Mathf.DeltaAngle(Mathf.Atan2(from.x, from.z) * 57.29578f, Mathf.Atan2(to.x, to.z) * 57.29578f);
			if (longWay && Mathf.Abs(num) < 179.99f)
			{
				num += (float)((num >= 0f) ? (-360) : 360);
			}
			return num;
		}

		private static Vector3 ArmArc(Vector3 start, Vector3 end, Vector3 pivot, float progress, float lift, bool longWay = false)
		{
			if ((start - end).sqrMagnitude < 1E-06f)
			{
				return end;
			}
			float num = Mathf.Clamp01(progress);
			float num2 = ((num < 0.12f) ? (num * num / 0.2112f) : ((num > 0.88f) ? (1f - (1f - num) * (1f - num) / 0.2112f) : ((num - 0.06f) / 0.88f)));
			Vector3 vector = start - pivot;
			Vector3 to = end - pivot;
			float num3 = Mathf.Atan2(vector.x, vector.z) * 57.29578f;
			float num4 = SwingDegrees(vector, to, longWay);
			float f = (num3 + num4 * num2) * (MathF.PI / 180f);
			float num5 = Mathf.Lerp(new Vector2(vector.x, vector.z).magnitude, new Vector2(to.x, to.z).magnitude, num2);
			return pivot + new Vector3(Mathf.Sin(f) * num5, Mathf.Lerp(vector.y, to.y, num2) + Mathf.Sin(num2 * MathF.PI) * lift, Mathf.Cos(f) * num5);
		}

		private static float ArmArcLength(Vector3 from, Vector3 to, Vector3 pivot, float lift, bool longWay)
		{
			if ((from - to).sqrMagnitude < 1E-06f)
			{
				return 0f;
			}
			Vector3 vector = from - pivot;
			Vector3 to2 = to - pivot;
			float magnitude = new Vector2(vector.x, vector.z).magnitude;
			float magnitude2 = new Vector2(to2.x, to2.z).magnitude;
			float num = Mathf.Abs(SwingDegrees(vector, to2, longWay)) * (MathF.PI / 180f) * (magnitude + magnitude2) * 0.5f;
			return Mathf.Sqrt(num * num + (magnitude2 - magnitude) * (magnitude2 - magnitude) + (to2.y - vector.y) * (to2.y - vector.y)) + Mathf.Abs(lift) * 2f;
		}

		internal static float ArmDuration(AutomationFlightState state, int level, float perkMultiplier)
		{
			float num = 0f;
			float num2 = 0f;
			Vector3 vector = ArmPosition(state, 0f);
			for (int i = 1; i <= 32; i++)
			{
				Vector3 vector2 = ArmPosition(state, (float)i / 32f);
				num += Vector3.Distance(vector, vector2);
				Vector3 vector3 = Vector3.ProjectOnPlane(vector - state.Pivot, Vector3.up);
				Vector3 to = Vector3.ProjectOnPlane(vector2 - state.Pivot, Vector3.up);
				if (vector3.sqrMagnitude > 0.0001f && to.sqrMagnitude > 0.0001f)
				{
					num2 += Vector3.Angle(vector3, to);
				}
				vector = vector2;
			}
			float num3 = Mathf.Min(Mathf.Max(2f, 2f * AutomationBalance.ArmSpeed(level) / AutomationBalance.ArmSpeed(3)), AutomationBalance.ArmSpeed(level) * Mathf.Max(1f, perkMultiplier)) * AutomationBalance.RobotArmMotionMultiplier(level);
			return Mathf.Max(1.3f, Mathf.Max(num / 1.1f, num2 / 55f)) / num3;
		}

		internal static float Progress(AutomationFlightState state, double now)
		{
			return Mathf.Clamp01((float)((now - state.Started) / (double)Mathf.Max(0.01f, state.Duration)));
		}
	}
}
