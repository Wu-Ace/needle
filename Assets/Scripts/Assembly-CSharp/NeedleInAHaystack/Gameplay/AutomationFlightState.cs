using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public struct AutomationFlightState : INetworkSerializable, IEquatable<AutomationFlightState>
	{
		public byte Phase;

		public Vector3 From;

		public Vector3 To;

		public Vector3 Contact;

		public double Started;

		public float Duration;

		public uint Destination;

		public ulong CargoNetworkId;

		public Vector3 ViaA;

		public Vector3 ViaB;

		public Vector3 Pivot;

		public Vector3 HarvestDirection;

		public float Lift;

		public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
		{
			if (AlphaNetworking.On)
			{
				AlphaAutomationRoutes.Serialize(s, ref this);
				return;
			}
			s.SerializeValue(ref Phase);
			s.SerializeValue(ref From);
			s.SerializeValue(ref To);
			s.SerializeValue(ref Contact);
			s.SerializeValue(ref Started, default(FastBufferWriter.ForPrimitives));
			s.SerializeValue(ref Duration, default(FastBufferWriter.ForPrimitives));
			s.SerializeValue(ref Destination, default(FastBufferWriter.ForPrimitives));
			s.SerializeValue(ref CargoNetworkId, default(FastBufferWriter.ForPrimitives));
			s.SerializeValue(ref ViaA);
			s.SerializeValue(ref ViaB);
			s.SerializeValue(ref Pivot);
			s.SerializeValue(ref HarvestDirection);
			s.SerializeValue(ref Lift, default(FastBufferWriter.ForPrimitives));
		}

		public bool Equals(AutomationFlightState o)
		{
			if (Phase == o.Phase && From == o.From && To == o.To && Contact == o.Contact && Started.Equals(o.Started) && Duration.Equals(o.Duration) && Destination == o.Destination && CargoNetworkId == o.CargoNetworkId && ViaA == o.ViaA && ViaB == o.ViaB && Pivot == o.Pivot && HarvestDirection == o.HarvestDirection)
			{
				return Lift.Equals(o.Lift);
			}
			return false;
		}
	}
}
