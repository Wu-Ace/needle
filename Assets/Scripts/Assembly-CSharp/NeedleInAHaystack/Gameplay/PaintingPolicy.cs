using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class PaintingPolicy
	{
		private interface IPaintSink
		{
			void Plot(int pixel);
		}

		private struct IndexSink : IPaintSink
		{
			public byte[] Pixels;

			public byte Value;

			public int Changed;

			public void Plot(int pixel)
			{
				if (Pixels[pixel] != Value)
				{
					Pixels[pixel] = Value;
					Changed++;
				}
			}
		}

		private struct ColourSink : IPaintSink
		{
			public Color32[] Display;

			public Color32 Value;

			public void Plot(int pixel)
			{
				Display[pixel] = Value;
			}
		}

		internal struct RateLimiter
		{
			private double tokens;

			private double last;

			private bool started;

			internal bool TryTake(double now, double perSecond, double burst)
			{
				if (!started)
				{
					started = true;
					tokens = burst;
					last = now;
				}
				tokens = Math.Min(burst, tokens + Math.Max(0.0, now - last) * perSecond);
				last = now;
				if (tokens < 1.0)
				{
					return false;
				}
				tokens--;
				return true;
			}
		}

		public const int Width = 100;

		public const int Height = 128;

		public const int PixelCount = 12800;

		public const int MaxColours = 256;

		public const byte GroundIndex = 0;

		public static readonly Color32 Ground = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue);

		public static readonly int[] BrushRadii = new int[5] { 0, 1, 2, 4, 8 };

		public const int MaxRadius = 8;

		public const int DefaultBrush = 2;

		public const int MaxPointsPerStroke = 32;

		public const int MaxStrokeLength = 400;

		public const float SendInterval = 1f / 15f;

		public const double StrokesPerSecond = 24.0;

		public const double StrokeBurst = 48.0;

		public const double RequestsPerSecond = 8.0;

		public const double RequestBurst = 64.0;

		public const double SnapshotInterval = 0.1;

		public const int MaxQueuedSnapshots = 128;

		public const double RequestRetrySeconds = 4.0;

		public const float PaintReach = 5.5f;

		public const float EaselGrowth = 1.1666666f;

		public static readonly Vector3 EaselSize = new Vector3(0.75f, 1.8f, 0.72f) * 1.1666666f;

		public const float EaselModelScale = 7f / 48f;

		public const float EaselModelFloor = 0.076f;

		public static readonly Vector3 EaselColliderCenter = new Vector3(0f, 0.9f, 0.01f) * 1.1666666f;

		public static readonly Vector3 EaselColliderSize = new Vector3(0.72f, 1.79f, 0.69f) * 1.1666666f;

		internal static readonly Vector3 BoardCenterModel = new Vector3(-0.0839f, 7.9517f, 1.6843f);

		internal static readonly Vector3 BoardUpModel = new Vector3(0f, 0.98793f, -0.15521f);

		internal static readonly Vector3 BoardFrontModel = new Vector3(0f, 0.15521f, 0.98793f);

		public static readonly Vector3 CanvasSize = new Vector3(3.9914f, 5.1166f, 0.13524f) * (7f / 48f);

		public static readonly Color32[] DefaultSwatches = new Color32[16]
		{
			new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue),
			new Color32(170, 170, 170, byte.MaxValue),
			new Color32(85, 85, 85, byte.MaxValue),
			new Color32(20, 20, 22, byte.MaxValue),
			new Color32(210, 46, 40, byte.MaxValue),
			new Color32(240, 132, 32, byte.MaxValue),
			new Color32(248, 214, 54, byte.MaxValue),
			new Color32(222, 186, 104, byte.MaxValue),
			new Color32(126, 196, 70, byte.MaxValue),
			new Color32(44, 122, 58, byte.MaxValue),
			new Color32(110, 188, 232, byte.MaxValue),
			new Color32(44, 84, 178, byte.MaxValue),
			new Color32(122, 70, 168, byte.MaxValue),
			new Color32(236, 130, 172, byte.MaxValue),
			new Color32(120, 74, 40, byte.MaxValue),
			new Color32(232, 184, 150, byte.MaxValue)
		};

		public static Vector3 EaselCanvasCenter => (BoardCenterModel - Vector3.up * 0.076f) * (7f / 48f);

		public static Quaternion EaselCanvasRotation => Quaternion.LookRotation(-BoardFrontModel, BoardUpModel);

		public static bool KeepsPressIdentity(HayTool tool)
		{
			if (tool != HayTool.BalePress && tool != HayTool.Easel)
			{
				return tool == HayTool.PaintingCanvas;
			}
			return true;
		}

		public static bool CarriesCanvas(HayTool tool)
		{
			if (tool != HayTool.Easel)
			{
				return tool == HayTool.PaintingCanvas;
			}
			return true;
		}

		public static ulong NewCanvasIdentity()
		{
			ulong num = BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0);
			if (num == 0L)
			{
				return 1uL;
			}
			return num;
		}

		public static ulong PurchaseIdentity(HayTool tool)
		{
			if (tool != HayTool.Easel)
			{
				return 0uL;
			}
			return NewCanvasIdentity();
		}

		public static HashSet<ulong> ReferencedCanvases(NeedleRunSaveData run)
		{
			HashSet<ulong> hashSet = new HashSet<ulong>();
			if (run == null)
			{
				return hashSet;
			}
			if (run.toolDrops != null)
			{
				foreach (NeedleToolDropSaveData toolDrop in run.toolDrops)
				{
					if (toolDrop != null && toolDrop.pressIdentity != 0L && CarriesCanvas((HayTool)toolDrop.tool))
					{
						hashSet.Add(toolDrop.pressIdentity);
					}
				}
			}
			if (run.playerInventories != null)
			{
				foreach (NeedlePlayerInventorySaveData playerInventory in run.playerInventories)
				{
					if (playerInventory == null)
					{
						continue;
					}
					for (int i = 0; i < 7; i++)
					{
						ulong num = playerInventory.SlotPressIdentity(i);
						if (num != 0L && CarriesCanvas((HayTool)SavedSlotTool(playerInventory, i)))
						{
							hashSet.Add(num);
						}
					}
				}
			}
			return hashSet;
		}

		private static int SavedSlotTool(NeedlePlayerInventorySaveData inventory, int slot)
		{
			return slot switch
			{
				0 => inventory.slot0, 
				1 => inventory.slot1, 
				2 => inventory.slot2, 
				3 => inventory.slot3, 
				4 => inventory.slot4, 
				5 => inventory.slot5, 
				6 => inventory.slot6, 
				_ => 255, 
			};
		}

		public static bool IsValidStroke(byte[] points, int radius)
		{
			if (points == null || points.Length < 2 || (points.Length & 1) != 0 || points.Length > 64)
			{
				return false;
			}
			if (radius < 0 || radius > 8)
			{
				return false;
			}
			for (int i = 0; i < points.Length; i += 2)
			{
				if (points[i] >= 100 || points[i + 1] >= 128)
				{
					return false;
				}
			}
			return StrokeLength(points) <= 400;
		}

		public static int StrokeLength(byte[] points)
		{
			int num = 0;
			if (points == null)
			{
				return 0;
			}
			for (int i = 2; i + 1 < points.Length; i += 2)
			{
				num += Math.Max(Math.Abs(points[i] - points[i - 2]), Math.Abs(points[i + 1] - points[i - 1]));
			}
			return num;
		}

		public static int BrushRadius(int brush)
		{
			return BrushRadii[Mathf.Clamp(brush, 0, BrushRadii.Length - 1)];
		}

		public static Vector2Int Texel(Vector2 normalized)
		{
			return new Vector2Int(Mathf.Clamp(Mathf.FloorToInt(normalized.x * 100f), 0, 99), Mathf.Clamp(Mathf.FloorToInt(normalized.y * 128f), 0, 127));
		}

		public static int Paint(byte[] pixels, byte[] points, int radius, byte index)
		{
			if (pixels == null || pixels.Length < 12800)
			{
				return 0;
			}
			IndexSink sink = new IndexSink
			{
				Pixels = pixels,
				Value = index
			};
			Cover(points, radius, ref sink);
			return sink.Changed;
		}

		public static void PaintDisplay(Color32[] display, byte[] points, int radius, Color32 colour)
		{
			if (display != null && display.Length >= 12800)
			{
				ColourSink sink = new ColourSink
				{
					Display = display,
					Value = colour
				};
				Cover(points, radius, ref sink);
			}
		}

		private static void Cover<T>(byte[] points, int radius, ref T sink) where T : struct, IPaintSink
		{
			if (points == null || points.Length < 2)
			{
				return;
			}
			radius = Mathf.Clamp(radius, 0, 8);
			int num = points.Length / 2;
			if (num == 1)
			{
				Stamp(points[0], points[1], radius, ref sink);
				return;
			}
			for (int i = 1; i < num; i++)
			{
				Line(points[i * 2 - 2], points[i * 2 - 1], points[i * 2], points[i * 2 + 1], radius, ref sink);
			}
		}

		private static void Line<T>(int x0, int y0, int x1, int y1, int radius, ref T sink) where T : struct, IPaintSink
		{
			int num = Math.Abs(x1 - x0);
			int num2 = ((x0 < x1) ? 1 : (-1));
			int num3 = -Math.Abs(y1 - y0);
			int num4 = ((y0 < y1) ? 1 : (-1));
			int num5 = num + num3;
			while (true)
			{
				Stamp(x0, y0, radius, ref sink);
				if (x0 == x1 && y0 == y1)
				{
					break;
				}
				int num6 = num5 * 2;
				if (num6 >= num3)
				{
					num5 += num3;
					x0 += num2;
				}
				if (num6 <= num)
				{
					num5 += num;
					y0 += num4;
				}
			}
		}

		private static void Stamp<T>(int cx, int cy, int radius, ref T sink) where T : struct, IPaintSink
		{
			int num = radius * radius + radius;
			for (int i = -radius; i <= radius; i++)
			{
				int num2 = cy + i;
				if (num2 < 0 || num2 >= 128)
				{
					continue;
				}
				for (int j = -radius; j <= radius; j++)
				{
					int num3 = cx + j;
					if (num3 >= 0 && num3 < 100 && j * j + i * i <= num)
					{
						sink.Plot(num2 * 100 + num3);
					}
				}
			}
		}

		public static byte ColourIndex(Color32[] palette, ref int count, Color32 colour, bool eraser)
		{
			if (eraser || palette == null || palette.Length == 0)
			{
				return 0;
			}
			count = Mathf.Clamp(count, 1, Mathf.Min(256, palette.Length));
			for (int i = 0; i < count; i++)
			{
				if (palette[i].r == colour.r && palette[i].g == colour.g && palette[i].b == colour.b)
				{
					return (byte)i;
				}
			}
			if (count < Mathf.Min(256, palette.Length))
			{
				palette[count] = new Color32(colour.r, colour.g, colour.b, byte.MaxValue);
				return (byte)count++;
			}
			int num = 0;
			int num2 = int.MaxValue;
			for (int j = 0; j < count; j++)
			{
				int num3 = palette[j].r - colour.r;
				int num4 = palette[j].g - colour.g;
				int num5 = palette[j].b - colour.b;
				int num6 = num3 * num3 + num4 * num4 + num5 * num5;
				if (num6 < num2)
				{
					num2 = num6;
					num = j;
				}
			}
			return (byte)num;
		}

		public static byte[] PaletteBytes(Color32[] palette, int count)
		{
			count = Mathf.Clamp(count, 1, Mathf.Min(256, (palette != null) ? palette.Length : 0));
			if (palette == null || palette.Length == 0)
			{
				return new byte[3] { Ground.r, Ground.g, Ground.b };
			}
			byte[] array = new byte[count * 3];
			for (int i = 0; i < count; i++)
			{
				array[i * 3] = palette[i].r;
				array[i * 3 + 1] = palette[i].g;
				array[i * 3 + 2] = palette[i].b;
			}
			return array;
		}

		public static bool ReadPalette(byte[] bytes, Color32[] palette, out int count)
		{
			count = 0;
			if (bytes == null || palette == null || bytes.Length < 3 || bytes.Length % 3 != 0 || bytes.Length / 3 > Mathf.Min(256, palette.Length))
			{
				return false;
			}
			count = bytes.Length / 3;
			for (int i = 0; i < count; i++)
			{
				palette[i] = new Color32(bytes[i * 3], bytes[i * 3 + 1], bytes[i * 3 + 2], byte.MaxValue);
			}
			return true;
		}

		public static bool IsBlank(byte[] pixels)
		{
			if (pixels == null)
			{
				return true;
			}
			for (int i = 0; i < pixels.Length; i++)
			{
				if (pixels[i] != 0)
				{
					return false;
				}
			}
			return true;
		}

		public static void FillDisplay(byte[] pixels, Color32[] palette, int count, Color32[] display)
		{
			if (pixels != null && palette != null && display != null)
			{
				int num = Mathf.Min(pixels.Length, display.Length);
				for (int i = 0; i < num; i++)
				{
					display[i] = ((pixels[i] < count) ? palette[pixels[i]] : palette[0]);
				}
			}
		}

		public static byte[] Pack(byte[] data)
		{
			if (data == null || data.Length == 0)
			{
				return Array.Empty<byte>();
			}
			List<byte> list = new List<byte>(Mathf.Max(16, data.Length / 8));
			int num = 0;
			int num2 = data.Length;
			while (num < num2)
			{
				int i;
				for (i = 1; num + i < num2 && i < 129 && data[num + i] == data[num]; i++)
				{
				}
				if (i >= 3)
				{
					list.Add((byte)(126 + i));
					list.Add(data[num]);
					num += i;
					continue;
				}
				int num3 = num;
				int num4 = 0;
				while (num < num2 && num4 < 128 && !StartsRun(data, num))
				{
					num++;
					num4++;
				}
				list.Add((byte)(num4 - 1));
				for (int j = num3; j < num3 + num4; j++)
				{
					list.Add(data[j]);
				}
			}
			return list.ToArray();
		}

		private static bool StartsRun(byte[] data, int i)
		{
			if (i + 2 < data.Length && data[i] == data[i + 1])
			{
				return data[i] == data[i + 2];
			}
			return false;
		}

		public static bool Unpack(byte[] packed, byte[] target)
		{
			if (target == null)
			{
				return false;
			}
			if (packed == null || packed.Length == 0)
			{
				Array.Clear(target, 0, target.Length);
				return true;
			}
			int num = 0;
			int num2 = 0;
			while (num < packed.Length)
			{
				int num3 = packed[num++];
				if (num3 < 128)
				{
					int num4 = num3 + 1;
					if (num + num4 > packed.Length || num2 + num4 > target.Length)
					{
						return false;
					}
					Buffer.BlockCopy(packed, num, target, num2, num4);
					num += num4;
					num2 += num4;
					continue;
				}
				int num5 = num3 - 126;
				if (num >= packed.Length || num2 + num5 > target.Length)
				{
					return false;
				}
				byte b = packed[num++];
				for (int i = 0; i < num5; i++)
				{
					target[num2++] = b;
				}
			}
			return num2 == target.Length;
		}

		public static NeedlePaintingSaveData ToSave(ulong canvasId, byte[] pixels, Color32[] palette, int count)
		{
			return new NeedlePaintingSaveData
			{
				canvasId = canvasId,
				width = 100,
				height = 128,
				palette = Convert.ToBase64String(PaletteBytes(palette, count)),
				pixels = Convert.ToBase64String(Pack(pixels))
			};
		}

		public static bool TryFromSave(NeedlePaintingSaveData saved, byte[] pixels, Color32[] palette, out int count)
		{
			count = 1;
			if (saved == null || saved.canvasId == 0L || pixels == null || pixels.Length < 12800 || palette == null)
			{
				return false;
			}
			int width = saved.width;
			int height = saved.height;
			if (width <= 0 || height <= 0 || width > 1024 || height > 1024)
			{
				return false;
			}
			byte[] bytes;
			byte[] packed;
			try
			{
				bytes = Convert.FromBase64String(saved.palette ?? string.Empty);
				packed = Convert.FromBase64String(saved.pixels ?? string.Empty);
			}
			catch (FormatException)
			{
				return false;
			}
			Color32[] array = new Color32[256];
			if (!ReadPalette(bytes, array, out var count2))
			{
				return false;
			}
			byte[] array2 = new byte[width * height];
			if (!Unpack(packed, array2))
			{
				return false;
			}
			for (int i = 0; i < 128; i++)
			{
				int num = ((width == 100 && height == 128) ? i : Mathf.Min(height - 1, i * height / 128));
				for (int j = 0; j < 100; j++)
				{
					int num2 = ((width == 100 && height == 128) ? j : Mathf.Min(width - 1, j * width / 100));
					byte b = array2[num * width + num2];
					pixels[i * 100 + j] = (byte)((b < count2) ? b : 0);
				}
			}
			Array.Copy(array, palette, Mathf.Min(palette.Length, array.Length));
			count = count2;
			return true;
		}
	}
}
