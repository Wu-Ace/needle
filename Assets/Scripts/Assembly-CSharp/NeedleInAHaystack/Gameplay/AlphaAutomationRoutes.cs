using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class AlphaAutomationRoutes
	{
		internal static int SuppressedRestarts;

		private const ushort ToOwn = 1;

		private const ushort ContactOwn = 2;

		private const ushort DurationOwn = 4;

		private const ushort DestinationOwn = 8;

		private const ushort CargoOwn = 16;

		private const ushort ViaAOwn = 32;

		private const ushort ViaAFrom = 64;

		private const ushort ViaBOwn = 128;

		private const ushort ViaBFrom = 256;

		private const ushort ViaBTo = 512;

		private const ushort PivotOwn = 1024;

		private const ushort HarvestOwn = 2048;

		private const ushort LiftOwn = 4096;

		internal static bool IsRedundantRestart(HayTool tool, in AutomationFlightState current, in AutomationFlightState next)
		{
			if (tool != HayTool.Drone && tool != HayTool.RobotArm && tool != HayTool.RobotVacuum)
			{
				return false;
			}
			if (next.Phase == 5 || (next.Phase == 1 && tool != HayTool.Drone))
			{
				return false;
			}
			if (IsHold(tool, in current))
			{
				return SameRoute(in current, in next);
			}
			return false;
		}

		internal static bool IsHold(HayTool tool, in AutomationFlightState state)
		{
			if (!Same(state.From, state.To))
			{
				return false;
			}
			switch (tool)
			{
			case HayTool.Drone:
				if (Same(state.ViaA, state.From))
				{
					return Same(state.ViaB, state.From);
				}
				return false;
			default:
				if (Same(state.ViaA, state.From) || IsZero(state.ViaA))
				{
					if (!Same(state.ViaB, state.From))
					{
						return IsZero(state.ViaB);
					}
					return true;
				}
				return false;
			case HayTool.RobotVacuum:
				return true;
			}
		}

		internal static bool SameRoute(in AutomationFlightState a, in AutomationFlightState b)
		{
			if (a.Phase == b.Phase && Same(a.From, b.From) && Same(a.To, b.To) && Same(a.Contact, b.Contact) && a.Destination == b.Destination && a.CargoNetworkId == b.CargoNetworkId && Same(a.ViaA, b.ViaA) && Same(a.ViaB, b.ViaB) && Same(a.Pivot, b.Pivot) && Same(a.HarvestDirection, b.HarvestDirection))
			{
				return a.Lift.Equals(b.Lift);
			}
			return false;
		}

		private static bool Same(Vector3 a, Vector3 b)
		{
			if (a.x.Equals(b.x) && a.y.Equals(b.y))
			{
				return a.z.Equals(b.z);
			}
			return false;
		}

		private static bool IsZero(Vector3 v)
		{
			if (v.x == 0f && v.y == 0f)
			{
				return v.z == 0f;
			}
			return false;
		}

		internal static ushort Mask(in AutomationFlightState state)
		{
			int num = 0;
			if (!Same(state.To, state.From))
			{
				num |= 1;
			}
			if (!IsZero(state.Contact))
			{
				num |= 2;
			}
			if (state.Duration != 0f)
			{
				num |= 4;
			}
			if (state.Destination != 0)
			{
				num |= 8;
			}
			if (state.CargoNetworkId != 0L)
			{
				num |= 0x10;
			}
			if (Same(state.ViaA, state.From))
			{
				num |= 0x40;
			}
			else if (!IsZero(state.ViaA))
			{
				num |= 0x20;
			}
			if (Same(state.ViaB, state.From))
			{
				num |= 0x100;
			}
			else if (Same(state.ViaB, state.To))
			{
				num |= 0x200;
			}
			else if (!IsZero(state.ViaB))
			{
				num |= 0x80;
			}
			if (!IsZero(state.Pivot))
			{
				num |= 0x400;
			}
			if (!IsZero(state.HarvestDirection))
			{
				num |= 0x800;
			}
			if (state.Lift != 0f)
			{
				num |= 0x1000;
			}
			return (ushort)num;
		}

		internal static void Serialize<T>(BufferSerializer<T> serializer, ref AutomationFlightState state) where T : IReaderWriter
		{
			ushort value = (ushort)(serializer.IsWriter ? Mask(in state) : 0);
			serializer.SerializeValue(ref state.Phase);
			serializer.SerializeValue(ref value, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref state.From);
			serializer.SerializeValue(ref state.Started, default(FastBufferWriter.ForPrimitives));
			if (serializer.IsReader)
			{
				state.To = state.From;
				state.Contact = (state.ViaA = (state.ViaB = (state.Pivot = (state.HarvestDirection = Vector3.zero))));
				state.Duration = (state.Lift = 0f);
				state.Destination = 0u;
				state.CargoNetworkId = 0uL;
			}
			if ((value & 1) != 0)
			{
				serializer.SerializeValue(ref state.To);
			}
			if ((value & 2) != 0)
			{
				serializer.SerializeValue(ref state.Contact);
			}
			if ((value & 4) != 0)
			{
				serializer.SerializeValue(ref state.Duration, default(FastBufferWriter.ForPrimitives));
			}
			if ((value & 8) != 0)
			{
				serializer.SerializeValue(ref state.Destination, default(FastBufferWriter.ForPrimitives));
			}
			if ((value & 0x10) != 0)
			{
				serializer.SerializeValue(ref state.CargoNetworkId, default(FastBufferWriter.ForPrimitives));
			}
			if ((value & 0x20) != 0)
			{
				serializer.SerializeValue(ref state.ViaA);
			}
			else if ((value & 0x40) != 0 && serializer.IsReader)
			{
				state.ViaA = state.From;
			}
			if ((value & 0x80) != 0)
			{
				serializer.SerializeValue(ref state.ViaB);
			}
			else if (serializer.IsReader)
			{
				if ((value & 0x100) != 0)
				{
					state.ViaB = state.From;
				}
				else if ((value & 0x200) != 0)
				{
					state.ViaB = state.To;
				}
			}
			if ((value & 0x400) != 0)
			{
				serializer.SerializeValue(ref state.Pivot);
			}
			if ((value & 0x800) != 0)
			{
				serializer.SerializeValue(ref state.HarvestDirection);
			}
			if ((value & 0x1000) != 0)
			{
				serializer.SerializeValue(ref state.Lift, default(FastBufferWriter.ForPrimitives));
			}
		}
	}
}
