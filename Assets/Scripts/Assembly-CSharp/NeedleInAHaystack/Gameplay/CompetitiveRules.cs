using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class CompetitiveRules
	{
		private const int CargoBase = 1000000000;

		private const int CargoStride = 32000000;

		public static bool EveryoneReady(int participants, int ready)
		{
			if (participants > 0 && participants < 64 && (participants & (participants - 1)) != 0)
			{
				return (ready & participants) == participants;
			}
			return false;
		}

		public static Vector3 RadialPosition(Vector3 center, float radius, float startAngle, int mask, int slot)
		{
			int num = 0;
			int num2 = 0;
			for (int i = 0; i < 6; i++)
			{
				if ((mask & (1 << i)) != 0)
				{
					num++;
					if (i < slot)
					{
						num2++;
					}
				}
			}
			if (num == 0)
			{
				return center;
			}
			float f = (startAngle + 360f * (float)num2 / (float)num) * (MathF.PI / 180f);
			return center + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * radius;
		}

		public static bool CanExcavate(bool started, int winnerSlot, int actorSlot, int pileSlot)
		{
			if (started && winnerSlot < 0 && actorSlot >= 0)
			{
				return actorSlot == pileSlot;
			}
			return false;
		}

		public static bool CanJoin(bool started, bool finished, string playerId, IReadOnlyList<CompetitiveRacerSaveData> racers, int capacity)
		{
			if (finished || string.IsNullOrWhiteSpace(playerId))
			{
				return false;
			}
			if (racers != null)
			{
				foreach (CompetitiveRacerSaveData racer in racers)
				{
					if (racer?.playerId == playerId)
					{
						return true;
					}
				}
			}
			if (!started)
			{
				return (racers?.Count ?? 0) < Math.Clamp(capacity, 1, 6);
			}
			return false;
		}

		public static uint FirstToolId(int slot)
		{
			return (uint)(268435456 * (Math.Clamp(slot, 0, 5) + 1) + 1);
		}

		public static int ToolSlot(uint id)
		{
			if (id < 268435456 || id >= 1879048192)
			{
				return -1;
			}
			return (int)((id >> 28) - 1);
		}

		public static uint FindId(int slot, uint localId)
		{
			return (uint)(-1610612736 | (Math.Clamp(slot, 0, 5) << 24)) | (localId & 0xFFFFFF);
		}

		public static bool IsRaceFind(uint id)
		{
			if (id >= 2684354560u)
			{
				return id < 2785017856u;
			}
			return false;
		}

		public static bool IsForeignCargo(int id)
		{
			if (id >= 1000000000)
			{
				return id < 1192000000;
			}
			return false;
		}

		public static int CargoLogical(int id)
		{
			if (!IsForeignCargo(id))
			{
				return id;
			}
			return (id - 1000000000) % 32000000;
		}

		public static int CargoSlot(int id)
		{
			if (!IsForeignCargo(id))
			{
				return -1;
			}
			return (id - 1000000000) / 32000000;
		}

		public static int TransferCargo(int id, int fromSlot, int toSlot)
		{
			int num = (IsForeignCargo(id) ? CargoSlot(id) : fromSlot);
			int num2 = CargoLogical(id);
			if (num < 0 || num > 5 || toSlot < 0 || toSlot > 5 || num2 < 0 || num2 >= 32000000)
			{
				throw new ArgumentOutOfRangeException("id");
			}
			if (num != toSlot)
			{
				return 1000000000 + num * 32000000 + num2;
			}
			return num2;
		}

		public static bool ValidCargo(int id, int total, bool competitive)
		{
			if (id >= 0)
			{
				if (id >= total)
				{
					if (competitive && IsForeignCargo(id))
					{
						return CargoLogical(id) < total;
					}
					return false;
				}
				return true;
			}
			return false;
		}
	}
}
