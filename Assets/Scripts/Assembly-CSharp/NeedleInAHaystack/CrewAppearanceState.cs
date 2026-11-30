using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[Serializable]
	public struct CrewAppearanceState : INetworkSerializable, IEquatable<CrewAppearanceState>
	{
		public uint TopRgba;

		public uint PantsRgba;

		public uint HelmetRgba;

		public uint GlovesRgba;

		public uint BootsRgba;

		public uint AccentRgba;

		public byte FaceExpression;

		public SkinLoadout Skins;

		public byte HairStyle;

		public CrewFaceExpression Expression => (CrewFaceExpression)Mathf.Clamp(FaceExpression, 0, 4);

		public CrewHairStyle Hair
		{
			get
			{
				if (HairStyle != 1)
				{
					return CrewHairStyle.Short;
				}
				return CrewHairStyle.Long;
			}
		}

		public CrewAppearanceState(Color32 top, Color32 pants, Color32 helmet, Color32 gloves, Color32 boots, Color32 accent, CrewFaceExpression faceExpression)
		{
			TopRgba = Pack(top);
			PantsRgba = Pack(pants);
			HelmetRgba = Pack(helmet);
			GlovesRgba = Pack(gloves);
			BootsRgba = Pack(boots);
			AccentRgba = Pack(accent);
			FaceExpression = (byte)faceExpression;
			Skins = default;
			HairStyle = 0;
		}

		public CrewAppearanceState WithHairStyle(CrewHairStyle style)
		{
			CrewAppearanceState result = this;
			result.HairStyle = ((style == CrewHairStyle.Long) ? ((byte)1) : ((byte)0));
			return result;
		}

		public Color32 GetColor(CrewAppearancePart part)
		{
			return Unpack(part switch
			{
				CrewAppearancePart.Top => TopRgba, 
				CrewAppearancePart.Pants => TopRgba, 
				CrewAppearancePart.Helmet => HelmetRgba, 
				CrewAppearancePart.Gloves => GlovesRgba, 
				CrewAppearancePart.Boots => BootsRgba, 
				CrewAppearancePart.Accent => AccentRgba, 
				_ => TopRgba, 
			});
		}

		public CrewAppearanceState WithColor(CrewAppearancePart part, Color32 color)
		{
			uint num = Pack(ForceOpaque(color));
			CrewAppearanceState result = this;
			switch (part)
			{
			case CrewAppearancePart.Top:
			case CrewAppearancePart.Pants:
				result.TopRgba = num;
				result.PantsRgba = num;
				break;
			case CrewAppearancePart.Helmet:
				result.HelmetRgba = num;
				break;
			case CrewAppearancePart.Gloves:
				result.GlovesRgba = num;
				break;
			case CrewAppearancePart.Boots:
				result.BootsRgba = num;
				break;
			case CrewAppearancePart.Accent:
				result.AccentRgba = num;
				break;
			}
			return result;
		}

		public CrewAppearanceState WithExpression(CrewFaceExpression expression)
		{
			CrewAppearanceState result = this;
			result.FaceExpression = (byte)Mathf.Clamp((int)expression, 0, 4);
			return result;
		}

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref TopRgba, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref PantsRgba, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref HelmetRgba, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref GlovesRgba, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref BootsRgba, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref AccentRgba, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref FaceExpression);
			serializer.SerializeValue(ref Skins, default(FastBufferWriter.ForNetworkSerializable));
			serializer.SerializeValue(ref HairStyle);
		}

		public bool Equals(CrewAppearanceState other)
		{
			if (TopRgba == other.TopRgba && PantsRgba == other.PantsRgba && HelmetRgba == other.HelmetRgba && GlovesRgba == other.GlovesRgba && BootsRgba == other.BootsRgba && AccentRgba == other.AccentRgba && FaceExpression == other.FaceExpression && Skins.Equals(other.Skins))
			{
				return HairStyle == other.HairStyle;
			}
			return false;
		}

		public override bool Equals(object obj)
		{
			if (obj is CrewAppearanceState other)
			{
				return Equals(other);
			}
			return false;
		}

		public override int GetHashCode()
		{
			return (int)((((((((((((((((TopRgba * 397) ^ PantsRgba) * 397) ^ HelmetRgba) * 397) ^ GlovesRgba) * 397) ^ BootsRgba) * 397) ^ AccentRgba) * 397) ^ FaceExpression) * 397) ^ (uint)Skins.GetHashCode()) * 397) ^ HairStyle);
		}

		public static bool operator ==(CrewAppearanceState left, CrewAppearanceState right)
		{
			return left.Equals(right);
		}

		public static bool operator !=(CrewAppearanceState left, CrewAppearanceState right)
		{
			return !left.Equals(right);
		}

		private static uint Pack(Color32 color)
		{
			color = ForceOpaque(color);
			return (uint)(color.r | (color.g << 8) | (color.b << 16) | -16777216);
		}

		private static Color32 Unpack(uint packed)
		{
			return new Color32((byte)(packed & 0xFF), (byte)((packed >> 8) & 0xFF), (byte)((packed >> 16) & 0xFF), byte.MaxValue);
		}

		private static Color32 ForceOpaque(Color32 color)
		{
			color.a = byte.MaxValue;
			return color;
		}
	}
}
