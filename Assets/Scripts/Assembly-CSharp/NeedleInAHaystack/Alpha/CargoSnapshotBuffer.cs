using System;
using UnityEngine;

namespace NeedleInAHaystack.Alpha
{
	internal sealed class CargoSnapshotBuffer
	{
		internal const int Capacity = 16;

		internal const byte RestFlag = 1;

		internal const byte TeleportFlag = 2;

		internal const int MaximumGapTicks = 4;

		private readonly double[] times = new double[16];

		private readonly Vector3[] positions = new Vector3[16];

		private readonly Quaternion[] rotations = new Quaternion[16];

		private readonly byte[] flags = new byte[16];

		private int count;

		internal int Count => count;

		internal double NewestTime
		{
			get
			{
				if (count <= 0)
				{
					return double.NegativeInfinity;
				}
				return times[count - 1];
			}
		}

		internal double OldestTime
		{
			get
			{
				if (count <= 0)
				{
					return double.PositiveInfinity;
				}
				return times[0];
			}
		}

		internal void Clear()
		{
			count = 0;
		}

		internal bool TryGetNewest(out Vector3 position, out Quaternion rotation, out byte snapshotFlags)
		{
			if (count == 0)
			{
				position = Vector3.zero;
				rotation = Quaternion.identity;
				snapshotFlags = 0;
				return false;
			}
			position = positions[count - 1];
			rotation = rotations[count - 1];
			snapshotFlags = flags[count - 1];
			return true;
		}

		internal bool Insert(double time, Vector3 position, Quaternion rotation, byte snapshotFlags)
		{
			if (double.IsNaN(time) || double.IsInfinity(time))
			{
				return false;
			}
			int num = count;
			while (num > 0 && times[num - 1] > time)
			{
				num--;
			}
			if (num > 0 && times[num - 1] == time)
			{
				positions[num - 1] = position;
				rotations[num - 1] = rotation;
				flags[num - 1] = snapshotFlags;
				return true;
			}
			if (count == 16)
			{
				if (num == 0)
				{
					return false;
				}
				Discard(1);
				num--;
			}
			for (int num2 = count; num2 > num; num2--)
			{
				times[num2] = times[num2 - 1];
				positions[num2] = positions[num2 - 1];
				rotations[num2] = rotations[num2 - 1];
				flags[num2] = flags[num2 - 1];
			}
			times[num] = time;
			positions[num] = position;
			rotations[num] = rotation;
			flags[num] = snapshotFlags;
			count++;
			return true;
		}

		internal void SeedIfAhead(double render, Vector3 position, Quaternion rotation)
		{
			if (count <= 0 || !(times[0] <= render))
			{
				Insert(render, position, rotation, 0);
			}
		}

		internal void DropThrough(double time)
		{
			int i;
			for (i = 0; i < count && times[i] <= time; i++)
			{
			}
			Discard(i);
		}

		internal bool Sample(double render, double maximumGap, double tickSeconds, out Vector3 position, out Quaternion rotation, out bool settled)
		{
			position = Vector3.zero;
			rotation = Quaternion.identity;
			settled = false;
			if (count == 0)
			{
				return false;
			}
			if (render < times[0])
			{
				position = positions[0];
				rotation = rotations[0];
				return true;
			}
			int num = count - 1;
			while (num > 0 && times[num] > render)
			{
				num--;
			}
			if (num == count - 1)
			{
				position = positions[num];
				rotation = rotations[num];
				settled = (flags[num] & 1) != 0;
				Discard(num);
				return true;
			}
			int num2 = num + 1;
			if ((flags[num2] & 2) != 0)
			{
				position = positions[num];
				rotation = rotations[num];
			}
			else
			{
				double num3 = times[num];
				double num4 = times[num2];
				if (num4 - num3 > maximumGap)
				{
					num3 = Math.Max(num3, num4 - tickSeconds);
				}
				float t = ((num4 > num3) ? ((float)Math.Clamp((render - num3) / (num4 - num3), 0.0, 1.0)) : 1f);
				position = Vector3.LerpUnclamped(positions[num], positions[num2], t);
				rotation = Quaternion.Slerp(rotations[num], rotations[num2], t);
			}
			Discard(num);
			return true;
		}

		private void Discard(int drop)
		{
			if (drop > 0)
			{
				if (drop >= count)
				{
					count = 0;
					return;
				}
				int length = count - drop;
				Array.Copy(times, drop, times, 0, length);
				Array.Copy(positions, drop, positions, 0, length);
				Array.Copy(rotations, drop, rotations, 0, length);
				Array.Copy(flags, drop, flags, 0, length);
				count = length;
			}
		}
	}
}
