using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	public struct ConveyorRideState : INetworkSerializable, IEquatable<ConveyorRideState>
	{
		public bool Riding;

		public double Time;

		public Vector3 Position;

		public Vector3 Velocity;

		public Quaternion Rotation;

		public float TurnRate;

		public float SpinRate;

		public AlphaRidePath Path;

		public bool IsMoving
		{
			get
			{
				if (!(Velocity != Vector3.zero) && TurnRate == 0f && SpinRate == 0f)
				{
					return Path.IsTimeDependent;
				}
				return true;
			}
		}

		public Vector3 PositionAt(double time, double maximumExtrapolation)
		{
			if (Path.IsSet && AlphaBeltPaths.TryResolve(in Path, out var path))
			{
				return AlphaBeltRideMath.RidePosition(path, Position, Path.Start, Path.Speed, Path.Centering, AlphaBeltPaths.Seconds(time, Time, maximumExtrapolation));
			}
			float num = (float)Math.Clamp(time - Time, 0.0, maximumExtrapolation);
			Vector3 vector = Vector3.up * Velocity.y;
			Vector3 vector2 = Velocity - vector;
			float num2 = TurnRate * (MathF.PI / 180f);
			if (Mathf.Abs(num2) < 0.0001f)
			{
				return Position + Velocity * num;
			}
			Vector3 vector3 = Vector3.Cross(Vector3.up, vector2);
			return Position + vector * num + vector2 * (Mathf.Sin(num2 * num) / num2) + vector3 * ((1f - Mathf.Cos(num2 * num)) / num2);
		}

		public Quaternion RotationAt(double time, double maximumExtrapolation)
		{
			if (Path.IsSet && AlphaBeltPaths.TryResolve(in Path, out var path))
			{
				return AlphaBeltRideMath.RideRotation(path, Rotation, Path.Start, Path.Speed, Path.Alignment, AlphaBeltPaths.Seconds(time, Time, maximumExtrapolation));
			}
			float num = (float)Math.Clamp(time - Time, 0.0, maximumExtrapolation);
			return Quaternion.AngleAxis(SpinRate * num, Vector3.up) * Rotation;
		}

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref Riding, default(FastBufferWriter.ForPrimitives));
			if (!Riding && serializer.IsReader)
			{
				Position = (Velocity = Vector3.zero);
				Rotation = default;
				TurnRate = (SpinRate = 0f);
				Path = default;
			}
			serializer.SerializeValue(ref Time, default(FastBufferWriter.ForPrimitives));
			if (Riding)
			{
				serializer.SerializeValue(ref Position);
				serializer.SerializeValue(ref Velocity);
				serializer.SerializeValue(ref Rotation);
				serializer.SerializeValue(ref TurnRate, default(FastBufferWriter.ForPrimitives));
				serializer.SerializeValue(ref SpinRate, default(FastBufferWriter.ForPrimitives));
				if (AlphaNetworking.On)
				{
					Path.NetworkSerialize(serializer);
				}
			}
		}

		public bool Equals(ConveyorRideState other)
		{
			if (Riding == other.Riding && Time.Equals(other.Time) && Position.Equals(other.Position) && Velocity.Equals(other.Velocity) && Rotation.Equals(other.Rotation) && TurnRate.Equals(other.TurnRate) && SpinRate.Equals(other.SpinRate))
			{
				return Path.Equals(other.Path);
			}
			return false;
		}
	}
}
