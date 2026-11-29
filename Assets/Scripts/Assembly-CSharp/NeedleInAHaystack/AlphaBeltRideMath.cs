using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class AlphaBeltRideMath
	{
		public const float CenteringStrength = 4f;

		public const float CenteringMaximumSpeed = 1.5f;

		public const float AlignDegreesPerSecond = 300f;

		public const float HeadingBlend = 0.25f;

		public const double PathHeartbeatSeconds = 20.0;

		public const double PathMaximumExtrapolation = 30.0;

		public const double SubTicks = 256.0;

		public const float StartResolution = 1024f;

		public const float SpeedResolution = 4096f;

		public const float MaximumStart = 63.999023f;

		public const float MaximumSpeed = 15.999756f;

		public static uint TickRate { get; private set; } = 30u;

		public static void UseTickRate(uint rate)
		{
			if (rate != 0)
			{
				TickRate = rate;
			}
		}

		public static double UnitsPerSecond(uint tickRate)
		{
			return (double)tickRate * 256.0;
		}

		public static long TimeUnits(double time, uint tickRate)
		{
			return (long)Math.Round(time * UnitsPerSecond(tickRate));
		}

		public static double TimeFromUnits(long units, uint tickRate)
		{
			return (double)units / UnitsPerSecond(tickRate);
		}

		public static double QuantizeTime(double time, uint tickRate)
		{
			if (!double.IsFinite(time))
			{
				return time;
			}
			return TimeFromUnits(TimeUnits(time, tickRate), tickRate);
		}

		public static int Tick(double time, uint tickRate, out int subTick)
		{
			long num = TimeUnits(time, tickRate);
			long num2 = ((num >= 0) ? (num / 256) : (-((-num + 255) / 256)));
			subTick = (int)(num - num2 * 256);
			return (int)num2;
		}

		public static ushort EncodeStart(float start)
		{
			return (ushort)Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(0f, start) * 1024f), 0, 65535);
		}

		public static float DecodeStart(ushort value)
		{
			return (float)(int)value / 1024f;
		}

		public static float QuantizeStart(float start)
		{
			return DecodeStart(EncodeStart(start));
		}

		public static ushort EncodeSpeed(float speed)
		{
			return (ushort)Mathf.Clamp(Mathf.RoundToInt(float.IsFinite(speed) ? (Mathf.Max(0f, speed) * 4096f) : 0f), 0, 65535);
		}

		public static float DecodeSpeed(ushort value)
		{
			return (float)(int)value / 4096f;
		}

		public static float QuantizeSpeed(float speed)
		{
			return DecodeSpeed(EncodeSpeed(speed));
		}

		public static Vector3 PointAt(AlphaPolyline path, float s)
		{
			if (s <= 0f)
			{
				return path.Points[0] + path.EntryStep * s;
			}
			float length = path.Length;
			if (s >= length)
			{
				return path.Points[path.Points.Length - 1] + path.ExitStep * (s - length);
			}
			int num = path.PieceAt(s);
			float num2 = path.Distance[num + 1] - path.Distance[num];
			return Vector3.Lerp(path.Points[num], path.Points[num + 1], (num2 > 0f) ? ((s - path.Distance[num]) / num2) : 0f);
		}

		public static float HeadingAt(AlphaPolyline path, float s)
		{
			if (s <= 0f)
			{
				return path.Heading[0];
			}
			if (s >= path.Length)
			{
				return path.Heading[path.Heading.Length - 1];
			}
			int num = path.PieceAt(s);
			float num2 = path.Distance[num + 1] - path.Distance[num];
			float num3 = s - path.Distance[num];
			float num4 = path.PieceHeading[num];
			float num5 = Mathf.Min(num2 * 0.5f, 0.25f);
			if (num5 <= 0f)
			{
				return num4;
			}
			if (num > 0 && num3 < num5)
			{
				return Mathf.Lerp(path.Heading[num], num4, num3 / num5);
			}
			if (num + 2 < path.Points.Length && num2 - num3 < num5)
			{
				return Mathf.Lerp(num4, path.Heading[num + 1], (num3 - (num2 - num5)) / num5);
			}
			return num4;
		}

		public static void Frame(float heading, out Vector3 forward, out Vector3 right)
		{
			float f = heading * (MathF.PI / 180f);
			float num = Mathf.Sin(f);
			float num2 = Mathf.Cos(f);
			forward = new Vector3(num, 0f, num2);
			right = new Vector3(num2, 0f, 0f - num);
		}

		public static float Project(AlphaPolyline path, Vector3 position)
		{
			float num = float.PositiveInfinity;
			float result = 0f;
			for (int i = 0; i < path.Points.Length - 1; i++)
			{
				float num2 = path.Distance[i + 1] - path.Distance[i];
				if (!(num2 <= 1E-05f))
				{
					Vector3 vector = path.Points[i];
					Vector3 vector2 = path.Points[i + 1];
					float num3 = vector2.x - vector.x;
					float num4 = vector2.z - vector.z;
					float num5 = Mathf.Clamp01(((position.x - vector.x) * num3 + (position.z - vector.z) * num4) / (num3 * num3 + num4 * num4));
					float num6 = vector.x + num3 * num5 - position.x;
					float num7 = vector.z + num4 * num5 - position.z;
					float num8 = num6 * num6 + num7 * num7;
					if (!(num8 >= num))
					{
						num = num8;
						result = path.Distance[i] + num2 * num5;
					}
				}
			}
			return result;
		}

		public static float Lateral(AlphaPolyline path, float s, Vector3 position)
		{
			Frame(HeadingAt(path, s), out var _, out var right);
			Vector3 vector = position - PointAt(path, s);
			return vector.x * right.x + vector.z * right.z;
		}

		public static float LateralAt(float lateral, float seconds)
		{
			if (seconds <= 0f || lateral == 0f)
			{
				return lateral;
			}
			float num = Mathf.Abs(lateral);
			float num2 = Mathf.Sign(lateral);
			float num3 = 0.375f;
			if (num > num3)
			{
				float num4 = (num - num3) / 1.5f;
				if (seconds <= num4)
				{
					return num2 * (num - 1.5f * seconds);
				}
				seconds -= num4;
				num = num3;
			}
			return num2 * num * Mathf.Exp(-4f * seconds);
		}

		public static Vector3 RidePosition(AlphaPolyline path, Vector3 anchor, float start, float speed, bool centering, float seconds)
		{
			if (seconds <= 0f)
			{
				return anchor;
			}
			Vector3 vector = PointAt(path, start);
			Frame(HeadingAt(path, start), out var forward, out var right);
			Vector3 vector2 = anchor - vector;
			float num = vector2.x * forward.x + vector2.z * forward.z;
			float num2 = vector2.x * right.x + vector2.z * right.z;
			float s = start + speed * seconds;
			Vector3 vector3 = PointAt(path, s);
			Frame(HeadingAt(path, s), out var forward2, out var right2);
			if (centering)
			{
				num2 = LateralAt(num2, seconds);
			}
			return new Vector3(vector3.x + forward2.x * num + right2.x * num2, vector3.y + vector2.y, vector3.z + forward2.z * num + right2.z * num2);
		}

		public static Quaternion AlignedRotation(AlphaPolyline path, float s, byte alignment)
		{
			return Quaternion.Euler(0f, HeadingAt(path, s) + ((alignment == 2) ? (-90f) : 0f), 0f);
		}

		public static Quaternion RideRotation(AlphaPolyline path, Quaternion rotation, float start, float speed, byte alignment, float seconds)
		{
			if (alignment == 0 || seconds <= 0f)
			{
				return rotation;
			}
			return Quaternion.RotateTowards(rotation, AlignedRotation(path, start + speed * seconds, alignment), 300f * seconds);
		}

		public static byte Shape(string name, int points, bool ascending)
		{
			uint num = 2166136261u;
			if (name != null)
			{
				for (int i = 0; i < name.Length; i++)
				{
					num ^= name[i];
					num *= 16777619;
				}
			}
			num ^= (uint)points;
			num *= 16777619;
			num ^= (uint)(ascending ? 1 : 0);
			num *= 16777619;
			return (byte)(num ^ (num >> 8) ^ (num >> 16) ^ (num >> 24));
		}
	}
}
