using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class PaintingCanvasData
	{
		internal readonly ulong Id;

		internal readonly byte[] Pixels = new byte[12800];

		internal readonly Color32[] Palette = new Color32[256];

		internal int PaletteCount = 1;

		internal bool Ready;

		internal double RequestedAt = double.NegativeInfinity;

		internal Texture2D Texture;

		internal Material Material;

		internal Color32[] Display;

		internal bool DisplayDirty;

		internal int UploadedFrame = -1;

		internal PaintingCanvasData(ulong id)
		{
			Id = id;
			Palette[0] = PaintingPolicy.Ground;
		}
	}
}
