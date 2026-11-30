using System;
using UnityEngine;

namespace NeedleInAHaystack.Alpha
{
	internal static class CargoStreamCodec
	{
		internal const byte FormatVersion = 1;

		internal const float UnitsPerMetre = 64f;

		internal const double MetresPerUnit = 1.0 / 64.0;

		internal const float PositionThreshold = 0.015f;

		internal const float RotationThresholdDegrees = 1f;

		private static readonly float RotationThresholdCos = Mathf.Cos(MathF.PI / 360f);

		internal const float RestLinearSpeed = 0.05f;

		internal const float RestAngularSpeed = 0.1f;

		internal const float RestStepMetres = 0.004f;

		internal const float RestStepDegrees = 0.5f;

		internal const int RestTicks = 6;

		private const int MaximumStillTicks = 1048576;

		internal const float NearMetres = 20f;

		internal const int FlagBits = 3;

		internal const byte FarFlag = 1;

		internal const byte TeleportFlag = 2;

		internal const byte ScaleFlag = 4;

		internal const int ScheduledFlagBits = 4;

		internal const byte FullTimeFlag = 8;

		internal const double ScheduledTimeUnitsPerSecond = 16384.0;

		internal const byte BindRecord = 1;

		internal const byte RestRecord = 2;

		internal const byte ReleaseRecord = 3;

		internal const byte UnbindRecord = 4;

		internal const byte AnchorRecord = 5;

		private const byte RestHasScale = 1;

		internal const int StateHeaderBytes = 19;

		internal const int ControlHeaderBytes = 11;

		private const int StateCountOffset = 17;

		private const int ControlCountOffset = 9;

		internal const int MaximumStateEntryBytes = 31;

		internal const int ReleaseRecordBytes = 19;

		internal const int UnbindRecordBytes = 3;

		internal const int AnchorRecordBytes = 7;

		internal const int MaximumScheduledEntryBytes = 39;

		private const float SmallestThreeRange = 0.70710677f;

		private const float SmallestThreeSteps = 1023f;

		internal static Vector3Int ChooseAnchor(Vector3 min, Vector3 max, Vector3 fallback)
		{
			Vector3 vector = max - min;
			Vector3 vector2 = ((vector.x < 1021.96875f && vector.y < 1021.96875f && vector.z < 1021.96875f) ? ((min + max) * 0.5f) : fallback);
			return new Vector3Int(AnchorAxis(vector2.x), AnchorAxis(vector2.y), AnchorAxis(vector2.z));
		}

		private static int AnchorAxis(float value)
		{
			if (!float.IsFinite(value))
			{
				return 0;
			}
			return Mathf.Clamp(Mathf.RoundToInt(value), -32767, 32767);
		}

		internal static bool TryQuantize(Vector3 position, Vector3Int anchor, out short x, out short y, out short z)
		{
			x = (y = (z = 0));
			if (TryQuantizeAxis(position.x, anchor.x, out x) && TryQuantizeAxis(position.y, anchor.y, out y))
			{
				return TryQuantizeAxis(position.z, anchor.z, out z);
			}
			return false;
		}

		private static bool TryQuantizeAxis(float value, int anchor, out short units)
		{
			units = 0;
			if (!float.IsFinite(value))
			{
				return false;
			}
			double num = Math.Round(((double)value - (double)anchor) * 64.0);
			if (num < -32768.0 || num > 32767.0)
			{
				return false;
			}
			units = (short)num;
			return true;
		}

		internal static Vector3 Dequantize(short x, short y, short z, Vector3Int anchor)
		{
			return new Vector3((float)((double)anchor.x + (double)x * (1.0 / 64.0)), (float)((double)anchor.y + (double)y * (1.0 / 64.0)), (float)((double)anchor.z + (double)z * (1.0 / 64.0)));
		}

		internal static bool IsFinite(Vector3 value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y))
			{
				return float.IsFinite(value.z);
			}
			return false;
		}

		internal static Quaternion Normalize(Quaternion rotation)
		{
			float num = Mathf.Sqrt(rotation.x * rotation.x + rotation.y * rotation.y + rotation.z * rotation.z + rotation.w * rotation.w);
			if (!(num > 1E-06f) || !float.IsFinite(num))
			{
				return Quaternion.identity;
			}
			float num2 = 1f / num;
			return new Quaternion(rotation.x * num2, rotation.y * num2, rotation.z * num2, rotation.w * num2);
		}

		internal static uint PackRotation(Quaternion rotation)
		{
			Quaternion quaternion = Normalize(rotation);
			float num = Mathf.Abs(quaternion.x);
			float num2 = Mathf.Abs(quaternion.y);
			float num3 = Mathf.Abs(quaternion.z);
			float num4 = Mathf.Abs(quaternion.w);
			int num5 = 0;
			float num6 = num;
			if (num2 > num6)
			{
				num5 = 1;
				num6 = num2;
			}
			if (num3 > num6)
			{
				num5 = 2;
				num6 = num3;
			}
			if (num4 > num6)
			{
				num5 = 3;
			}
			float num7;
			float num8;
			float num9;
			float num10;
			switch (num5)
			{
			case 0:
				num7 = quaternion.x;
				num8 = quaternion.y;
				num9 = quaternion.z;
				num10 = quaternion.w;
				break;
			case 1:
				num7 = quaternion.y;
				num8 = quaternion.x;
				num9 = quaternion.z;
				num10 = quaternion.w;
				break;
			case 2:
				num7 = quaternion.z;
				num8 = quaternion.x;
				num9 = quaternion.y;
				num10 = quaternion.w;
				break;
			default:
				num7 = quaternion.w;
				num8 = quaternion.x;
				num9 = quaternion.y;
				num10 = quaternion.z;
				break;
			}
			if (num7 < 0f)
			{
				num8 = 0f - num8;
				num9 = 0f - num9;
				num10 = 0f - num10;
			}
			return (uint)(num5 << 30) | (EncodeComponent(num8) << 20) | (EncodeComponent(num9) << 10) | EncodeComponent(num10);
		}

		internal static Quaternion UnpackRotation(uint packed)
		{
			int num = (int)(packed >> 30);
			float num2 = DecodeComponent(packed >> 20);
			float num3 = DecodeComponent(packed >> 10);
			float num4 = DecodeComponent(packed);
			float num5 = Mathf.Sqrt(Mathf.Max(0f, 1f - num2 * num2 - num3 * num3 - num4 * num4));
			return Normalize(num switch
			{
				0 => new Quaternion(num5, num2, num3, num4), 
				1 => new Quaternion(num2, num5, num3, num4), 
				2 => new Quaternion(num2, num3, num5, num4), 
				_ => new Quaternion(num2, num3, num4, num5), 
			});
		}

		private static uint EncodeComponent(float value)
		{
			return (uint)Mathf.Clamp(Mathf.RoundToInt((value / 0.70710677f * 0.5f + 0.5f) * 1023f), 0, 1023);
		}

		private static float DecodeComponent(uint code)
		{
			return ((float)(code & 0x3FF) / 1023f - 0.5f) * 2f * 0.70710677f;
		}

		internal static bool NeedsSend(Vector3 sentPosition, Quaternion sentRotation, Vector3 position, Quaternion rotation)
		{
			if (!((position - sentPosition).sqrMagnitude > 0.000225f))
			{
				return Mathf.Abs(Quaternion.Dot(sentRotation, rotation)) < RotationThresholdCos;
			}
			return true;
		}

		internal static bool IsStill(bool sleeping, float linearSpeed, float angularSpeed, float stepMetres, float stepDegrees)
		{
			if (!(stepMetres <= 0.004f) || !(stepDegrees <= 0.5f))
			{
				return false;
			}
			if (!sleeping)
			{
				if (linearSpeed <= 0.05f)
				{
					return angularSpeed <= 0.1f;
				}
				return false;
			}
			return true;
		}

		internal static int NextStillTicks(int stillTicks, bool still, bool sleeping)
		{
			if (!still)
			{
				return 0;
			}
			int num = ((stillTicks >= 1048576) ? 1048576 : (Math.Max(0, stillTicks) + 1));
			if (!sleeping || num >= 6)
			{
				return num;
			}
			return 6;
		}

		internal static bool IsAtRest(int stillTicks)
		{
			return stillTicks >= 6;
		}

		internal static float Priority(float distanceMetres, float secondsSinceSent, float speed, bool finalPose, bool firstForClient)
		{
			float num = 1f + Mathf.Clamp(secondsSinceSent, 0f, 5f) * 2f + Mathf.Clamp(speed, 0f, 20f) * 0.25f;
			if (finalPose)
			{
				num += 2f;
			}
			if (firstForClient)
			{
				num++;
			}
			float num2 = Mathf.Max(0f, float.IsFinite(distanceMetres) ? distanceMetres : 0f) / 20f;
			return num * (0.05f + 1f / (1f + num2 * num2));
		}

		internal static int StateEntryBytes(int indexDelta, bool far, bool scale)
		{
			return CargoPacket.VarUIntSize((ulong)(((long)Math.Max(0, indexDelta) << 3) | 7)) + (far ? 12 : 6) + 4 + (scale ? 12 : 0);
		}

		internal static int StateEntryBytesEstimate(bool scale)
		{
			return 11 + (scale ? 12 : 0);
		}

		internal static int BindRecordBytes(ulong networkObjectId)
		{
			return 3 + CargoPacket.VarUIntSize(networkObjectId);
		}

		internal static int RestRecordBytes(bool scale)
		{
			return 20 + (scale ? 12 : 0);
		}

		internal static int ScheduledEntryTailBytes(int flags)
		{
			return (((flags & 8) != 0) ? 8 : 2) + (((flags & 1) != 0) ? 12 : 6) + 4 + (((flags & 4) != 0) ? 12 : 0);
		}

		internal static int ScheduledEntryBytes(ushort index, bool far, bool scale, bool fullTime)
		{
			return CargoPacket.VarUIntSize(((ulong)index << 4) | 0xF) + ScheduledEntryTailBytes((far ? 1 : 0) | (scale ? 4 : 0) | (fullTime ? 8 : 0));
		}

		internal static void WriteScheduledEntry(CargoPacket packet, ushort index, double time, double tickTime, Vector3 position, uint rotation, bool teleport, bool hasScale, Vector3 scale, Vector3Int anchor, out Vector3 sentPosition)
		{
			double num = Math.Round((time - tickTime) * 16384.0);
			bool flag = double.IsFinite(num) && num >= -32768.0 && num <= 32767.0;
			bool num2 = TryQuantize(position, anchor, out var x, out var y, out var z);
			int num3 = (int)(((!num2) ? 1u : 0u) | (uint)(teleport ? 2 : 0) | (uint)(hasScale ? 4 : 0)) | ((!flag) ? 8 : 0);
			packet.WriteVarUInt(((ulong)index << 4) | (uint)num3);
			if (flag)
			{
				packet.WriteInt16((short)num);
			}
			else
			{
				packet.WriteDouble(time);
			}
			if (num2)
			{
				packet.WriteInt16(x);
				packet.WriteInt16(y);
				packet.WriteInt16(z);
				sentPosition = Dequantize(x, y, z, anchor);
			}
			else
			{
				packet.WriteSingle(position.x);
				packet.WriteSingle(position.y);
				packet.WriteSingle(position.z);
				sentPosition = position;
			}
			packet.WriteUInt32(rotation);
			if (hasScale)
			{
				packet.WriteSingle(scale.x);
				packet.WriteSingle(scale.y);
				packet.WriteSingle(scale.z);
			}
		}

		internal static void ReadScheduledEntry(CargoPacket packet, double tickTime, Vector3Int anchor, out ushort index, out double time, out Vector3 position, out uint rotation, out bool teleport, out bool hasScale, out Vector3 scale, out bool near)
		{
			ulong num = packet.ReadVarUInt();
			int num2 = (int)(num & 0xF);
			ulong num3 = num >> 4;
			if (num3 > 65535)
			{
				throw new FormatException("Cargo stream index out of range.");
			}
			index = (ushort)num3;
			time = (((num2 & 8) != 0) ? packet.ReadDouble() : (tickTime + (double)packet.ReadInt16() / 16384.0));
			if (!double.IsFinite(time))
			{
				throw new FormatException("Cargo stream entry time is not finite.");
			}
			near = (num2 & 1) == 0;
			if (near)
			{
				short x = packet.ReadInt16();
				short y = packet.ReadInt16();
				short z = packet.ReadInt16();
				position = Dequantize(x, y, z, anchor);
			}
			else
			{
				float x2 = packet.ReadSingle();
				float y2 = packet.ReadSingle();
				float z2 = packet.ReadSingle();
				position = new Vector3(x2, y2, z2);
			}
			rotation = packet.ReadUInt32();
			teleport = (num2 & 2) != 0;
			hasScale = (num2 & 4) != 0;
			scale = Vector3.one;
			if (hasScale)
			{
				float x3 = packet.ReadSingle();
				float y3 = packet.ReadSingle();
				float z3 = packet.ReadSingle();
				scale = new Vector3(x3, y3, z3);
			}
		}

		internal static void BeginState(CargoPacket packet, ushort sequence, double time, Vector3Int anchor)
		{
			packet.Reset();
			packet.WriteByte(1);
			packet.WriteUInt16(sequence);
			packet.WriteDouble(time);
			packet.WriteInt16((short)anchor.x);
			packet.WriteInt16((short)anchor.y);
			packet.WriteInt16((short)anchor.z);
			packet.WriteUInt16(0);
		}

		internal static void FinishState(CargoPacket packet, int count)
		{
			packet.PatchUInt16(17, (ushort)count);
		}

		internal static void WriteStateEntry(CargoPacket packet, ref int previousIndex, ushort index, Vector3 position, uint rotation, bool teleport, bool hasScale, Vector3 scale, Vector3Int anchor, out Vector3 sentPosition)
		{
			int num = index - previousIndex;
			if (num < 0)
			{
				throw new ArgumentException("Cargo stream entries must be written in ascending index order.");
			}
			bool num2 = TryQuantize(position, anchor, out var x, out var y, out var z);
			byte b = (byte)(((!num2) ? 1u : 0u) | (uint)(teleport ? 2 : 0) | (uint)(hasScale ? 4 : 0));
			packet.WriteVarUInt((ulong)(((long)num << 3) | b));
			if (num2)
			{
				packet.WriteInt16(x);
				packet.WriteInt16(y);
				packet.WriteInt16(z);
				sentPosition = Dequantize(x, y, z, anchor);
			}
			else
			{
				packet.WriteSingle(position.x);
				packet.WriteSingle(position.y);
				packet.WriteSingle(position.z);
				sentPosition = position;
			}
			packet.WriteUInt32(rotation);
			if (hasScale)
			{
				packet.WriteSingle(scale.x);
				packet.WriteSingle(scale.y);
				packet.WriteSingle(scale.z);
			}
			previousIndex = index;
		}

		internal static bool TryReadStateHeader(CargoPacket packet, out ushort sequence, out double time, out Vector3Int anchor, out int count)
		{
			sequence = 0;
			time = 0.0;
			anchor = default;
			count = 0;
			if (!packet.CanRead(19) || packet.ReadByte() != 1)
			{
				return false;
			}
			sequence = packet.ReadUInt16();
			time = packet.ReadDouble();
			short x = packet.ReadInt16();
			short y = packet.ReadInt16();
			short z = packet.ReadInt16();
			anchor = new Vector3Int(x, y, z);
			count = packet.ReadUInt16();
			return double.IsFinite(time);
		}

		internal static void ReadStateEntry(CargoPacket packet, ref int previousIndex, Vector3Int anchor, out ushort index, out Vector3 position, out uint rotation, out bool teleport, out bool hasScale, out Vector3 scale)
		{
			ulong num = packet.ReadVarUInt();
			int num2 = (int)(num & 7);
			ulong num3 = num >> 3;
			if (num3 > 65535 || (long)previousIndex + (long)num3 > 65535)
			{
				throw new FormatException("Cargo stream index out of range.");
			}
			index = (ushort)(previousIndex + (int)num3);
			previousIndex = index;
			if ((num2 & 1) != 0)
			{
				float x = packet.ReadSingle();
				float y = packet.ReadSingle();
				float z = packet.ReadSingle();
				position = new Vector3(x, y, z);
			}
			else
			{
				short x2 = packet.ReadInt16();
				short y2 = packet.ReadInt16();
				short z2 = packet.ReadInt16();
				position = Dequantize(x2, y2, z2, anchor);
			}
			rotation = packet.ReadUInt32();
			teleport = (num2 & 2) != 0;
			hasScale = (num2 & 4) != 0;
			scale = Vector3.one;
			if (hasScale)
			{
				float x3 = packet.ReadSingle();
				float y3 = packet.ReadSingle();
				float z3 = packet.ReadSingle();
				scale = new Vector3(x3, y3, z3);
			}
		}

		internal static void BeginControl(CargoPacket packet, double time)
		{
			packet.Reset();
			packet.WriteByte(1);
			packet.WriteDouble(time);
			packet.WriteUInt16(0);
		}

		internal static void FinishControl(CargoPacket packet, int count)
		{
			packet.PatchUInt16(9, (ushort)count);
		}

		internal static void WriteBind(CargoPacket packet, ushort index, ulong networkObjectId)
		{
			packet.WriteByte(1);
			packet.WriteUInt16(index);
			packet.WriteVarUInt(networkObjectId);
		}

		internal static void WriteRest(CargoPacket packet, ushort index, Vector3 position, uint rotation, bool hasScale, Vector3 scale)
		{
			packet.WriteByte(2);
			packet.WriteUInt16(index);
			packet.WriteByte((byte)(hasScale ? 1 : 0));
			packet.WriteSingle(position.x);
			packet.WriteSingle(position.y);
			packet.WriteSingle(position.z);
			packet.WriteUInt32(rotation);
			if (hasScale)
			{
				packet.WriteSingle(scale.x);
				packet.WriteSingle(scale.y);
				packet.WriteSingle(scale.z);
			}
		}

		internal static void WriteRelease(CargoPacket packet, ushort index, Vector3 position, uint rotation)
		{
			packet.WriteByte(3);
			packet.WriteUInt16(index);
			packet.WriteSingle(position.x);
			packet.WriteSingle(position.y);
			packet.WriteSingle(position.z);
			packet.WriteUInt32(rotation);
		}

		internal static void WriteUnbind(CargoPacket packet, ushort index)
		{
			packet.WriteByte(4);
			packet.WriteUInt16(index);
		}

		internal static void WriteAnchor(CargoPacket packet, Vector3Int anchor)
		{
			packet.WriteByte(5);
			packet.WriteInt16((short)AnchorAxis(anchor.x));
			packet.WriteInt16((short)AnchorAxis(anchor.y));
			packet.WriteInt16((short)AnchorAxis(anchor.z));
		}

		internal static Vector3Int SessionAnchor(Vector3 centre)
		{
			return new Vector3Int(AnchorAxis(centre.x), AnchorAxis(centre.y), AnchorAxis(centre.z));
		}

		internal static bool TryReadControlHeader(CargoPacket packet, out double time, out int count)
		{
			time = 0.0;
			count = 0;
			if (!packet.CanRead(11) || packet.ReadByte() != 1)
			{
				return false;
			}
			time = packet.ReadDouble();
			count = packet.ReadUInt16();
			return double.IsFinite(time);
		}

		internal static bool TryReadControlRecord(CargoPacket packet, out byte kind, out ushort index, out ulong networkObjectId, out Vector3 position, out uint rotation, out bool hasScale, out Vector3 scale)
		{
			kind = packet.ReadByte();
			index = 0;
			networkObjectId = 0uL;
			position = Vector3.zero;
			rotation = 0u;
			hasScale = false;
			scale = Vector3.one;
			switch (kind)
			{
			case 1:
				index = packet.ReadUInt16();
				networkObjectId = packet.ReadVarUInt();
				return true;
			case 2:
			{
				index = packet.ReadUInt16();
				hasScale = (packet.ReadByte() & 1) != 0;
				float x2 = packet.ReadSingle();
				float y2 = packet.ReadSingle();
				float z2 = packet.ReadSingle();
				position = new Vector3(x2, y2, z2);
				rotation = packet.ReadUInt32();
				if (hasScale)
				{
					float x3 = packet.ReadSingle();
					float y3 = packet.ReadSingle();
					float z3 = packet.ReadSingle();
					scale = new Vector3(x3, y3, z3);
				}
				return true;
			}
			case 3:
			{
				index = packet.ReadUInt16();
				float x = packet.ReadSingle();
				float y = packet.ReadSingle();
				float z = packet.ReadSingle();
				position = new Vector3(x, y, z);
				rotation = packet.ReadUInt32();
				return true;
			}
			case 4:
				index = packet.ReadUInt16();
				return true;
			case 5:
			{
				short num = packet.ReadInt16();
				short num2 = packet.ReadInt16();
				short num3 = packet.ReadInt16();
				position = new Vector3(num, num2, num3);
				return true;
			}
			default:
				return false;
			}
		}

		internal static byte[] EncodeStateMessage(ushort sequence, double time, ushort[] indices, Vector3[] positions, Quaternion[] rotations, bool[] teleports)
		{
			int num = indices.Length;
			Vector3 vector = ((num > 0) ? positions[0] : Vector3.zero);
			Vector3 vector2 = vector;
			for (int i = 1; i < num; i++)
			{
				vector = Vector3.Min(vector, positions[i]);
				vector2 = Vector3.Max(vector2, positions[i]);
			}
			CargoPacket cargoPacket = new CargoPacket(19 + num * 31);
			Vector3Int anchor = ChooseAnchor(vector, vector2, vector);
			BeginState(cargoPacket, sequence, time, anchor);
			int previousIndex = 0;
			for (int j = 0; j < num; j++)
			{
				WriteStateEntry(cargoPacket, ref previousIndex, indices[j], positions[j], PackRotation(rotations[j]), teleports[j], hasScale: false, Vector3.one, anchor, out var _);
			}
			FinishState(cargoPacket, num);
			byte[] array = new byte[cargoPacket.Length];
			Buffer.BlockCopy(cargoPacket.Data, 0, array, 0, cargoPacket.Length);
			return array;
		}

		internal static int DecodeStateMessage(byte[] data, out ushort sequence, out double time, ushort[] indices, Vector3[] positions, Quaternion[] rotations, bool[] teleports)
		{
			CargoPacket cargoPacket = new CargoPacket(data.Length);
			Buffer.BlockCopy(data, 0, cargoPacket.Data, 0, data.Length);
			cargoPacket.Load(data.Length);
			try
			{
				if (!TryReadStateHeader(cargoPacket, out sequence, out time, out var anchor, out var count) || count > indices.Length)
				{
					return -1;
				}
				int previousIndex = 0;
				for (int i = 0; i < count; i++)
				{
					ReadStateEntry(cargoPacket, ref previousIndex, anchor, out indices[i], out positions[i], out var rotation, out teleports[i], out var _, out var _);
					rotations[i] = UnpackRotation(rotation);
				}
				return (cargoPacket.Remaining == 0) ? count : (-1);
			}
			catch (FormatException)
			{
				sequence = 0;
				time = 0.0;
				return -1;
			}
		}
	}
}
