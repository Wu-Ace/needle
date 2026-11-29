using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	public struct RoyaleMatchState : INetworkSerializable, IEquatable<RoyaleMatchState>
	{
		public bool Active;

		public byte Phase;

		public ushort Match;

		public byte MinimumPlayers;

		public byte MatchPlayers;

		public double PhaseEndsAt;

		public double StartedAt;

		public Vector3 Centre;

		public float Radius;

		public byte NeedleState;

		public Vector3 NeedlePosition;

		public ulong NeedleHolder;

		public double NeedleHeldSince;

		public float HoldSeconds;

		public double SupplyAt;

		public float SupplyHeading;

		public Vector3 SupplyTarget;

		public byte SupplyCrates;

		public ulong Winner;

		public FixedString64Bytes WinnerName;

		public byte MaxPlayers;

		public float PriceFactor;

		public float SupplyLeadSeconds;

		public float SupplyTailSeconds;

		public float SupplyDescentSeconds;

		public float MusicFadeInSeconds;

		public RoyalePhase PhaseValue => (RoyalePhase)Phase;

		public RoyaleNeedleState NeedleStateValue => (RoyaleNeedleState)NeedleState;

		public float HoldSecondsOrDefault
		{
			get
			{
				if (!(HoldSeconds > 0f))
				{
					return 20f;
				}
				return HoldSeconds;
			}
		}

		public float PriceFactorOrDefault
		{
			get
			{
				if (!(PriceFactor > 0f))
				{
					return 0.25f;
				}
				return PriceFactor;
			}
		}

		public float SupplyLeadOrDefault
		{
			get
			{
				if (!(SupplyLeadSeconds > 0f))
				{
					return 7f;
				}
				return SupplyLeadSeconds;
			}
		}

		public float SupplyTailOrDefault
		{
			get
			{
				if (!(SupplyTailSeconds > 0f))
				{
					return 9f;
				}
				return SupplyTailSeconds;
			}
		}

		public float SupplyDescentOrDefault
		{
			get
			{
				if (!(SupplyDescentSeconds > 0f))
				{
					return 8f;
				}
				return SupplyDescentSeconds;
			}
		}

		public void TakeSettings()
		{
			MinimumPlayers = (byte)Math.Clamp(RoyaleConfig.MinimumPlayers, 1, 255);
			MaxPlayers = (byte)Math.Clamp(RoyaleConfig.MaximumPlayers, 1, 255);
			HoldSeconds = RoyaleConfig.HoldSeconds;
			PriceFactor = RoyaleConfig.PriceFactor;
			SupplyLeadSeconds = RoyaleConfig.SupplyLeadSeconds;
			SupplyTailSeconds = RoyaleConfig.SupplyTailSeconds;
			SupplyDescentSeconds = RoyaleConfig.SupplyDescentSeconds;
			MusicFadeInSeconds = RoyaleConfig.MusicFadeInSeconds;
		}

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref Active, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Phase);
			serializer.SerializeValue(ref Match, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref MinimumPlayers);
			serializer.SerializeValue(ref MatchPlayers);
			serializer.SerializeValue(ref PhaseEndsAt, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref StartedAt, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Centre);
			serializer.SerializeValue(ref Radius, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref NeedleState);
			serializer.SerializeValue(ref NeedlePosition);
			serializer.SerializeValue(ref NeedleHolder, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref NeedleHeldSince, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref HoldSeconds, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref SupplyAt, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref SupplyHeading, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref SupplyTarget);
			serializer.SerializeValue(ref SupplyCrates);
			serializer.SerializeValue(ref Winner, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref WinnerName, default(FastBufferWriter.ForFixedStrings));
			serializer.SerializeValue(ref MaxPlayers);
			serializer.SerializeValue(ref PriceFactor, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref SupplyLeadSeconds, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref SupplyTailSeconds, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref SupplyDescentSeconds, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref MusicFadeInSeconds, default(FastBufferWriter.ForPrimitives));
		}

		public bool Equals(RoyaleMatchState other)
		{
			if (Active == other.Active && Phase == other.Phase && Match == other.Match && MinimumPlayers == other.MinimumPlayers && MatchPlayers == other.MatchPlayers && PhaseEndsAt.Equals(other.PhaseEndsAt) && StartedAt.Equals(other.StartedAt) && Centre.Equals(other.Centre) && Radius.Equals(other.Radius) && NeedleState == other.NeedleState && NeedlePosition.Equals(other.NeedlePosition) && NeedleHolder == other.NeedleHolder && NeedleHeldSince.Equals(other.NeedleHeldSince) && HoldSeconds.Equals(other.HoldSeconds) && SupplyAt.Equals(other.SupplyAt) && SupplyHeading.Equals(other.SupplyHeading) && SupplyTarget.Equals(other.SupplyTarget) && SupplyCrates == other.SupplyCrates && Winner == other.Winner && WinnerName.Equals(other.WinnerName) && MaxPlayers == other.MaxPlayers && PriceFactor.Equals(other.PriceFactor) && SupplyLeadSeconds.Equals(other.SupplyLeadSeconds) && SupplyTailSeconds.Equals(other.SupplyTailSeconds) && SupplyDescentSeconds.Equals(other.SupplyDescentSeconds))
			{
				return MusicFadeInSeconds.Equals(other.MusicFadeInSeconds);
			}
			return false;
		}

		public override bool Equals(object obj)
		{
			if (obj is RoyaleMatchState other)
			{
				return Equals(other);
			}
			return false;
		}

		public override int GetHashCode()
		{
			return HashCode.Combine(Phase, Match, PhaseEndsAt, StartedAt, NeedleState, NeedleHolder, SupplyAt, Winner);
		}
	}
}
