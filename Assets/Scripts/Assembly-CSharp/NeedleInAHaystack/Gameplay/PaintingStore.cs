using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class PaintingStore
	{
		private const string FaceMaterialResource = "Tutorial/PaperBack";

		private static readonly Dictionary<ulong, PaintingCanvasData> canvases = new Dictionary<ulong, PaintingCanvasData>();

		private static NetworkManager hookedManager;

		private static Material faceTemplate;

		internal static int Count => canvases.Count;

		internal static bool TryGet(ulong id, out PaintingCanvasData data)
		{
			data = null;
			if (id != 0L)
			{
				return canvases.TryGetValue(id, out data);
			}
			return false;
		}

		internal static PaintingCanvasData Ensure(ulong id)
		{
			HookSession();
			if (canvases.TryGetValue(id, out var value))
			{
				return value;
			}
			return canvases[id] = new PaintingCanvasData(id)
			{
				Ready = (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
			};
		}

		internal static void ResetAllBlank()
		{
			foreach (PaintingCanvasData value in canvases.Values)
			{
				Array.Clear(value.Pixels, 0, value.Pixels.Length);
				value.PaletteCount = 1;
				value.Palette[0] = PaintingPolicy.Ground;
				value.Ready = true;
				RefreshDisplay(value);
			}
		}

		internal static void MarkAllStale()
		{
			foreach (PaintingCanvasData value in canvases.Values)
			{
				value.Ready = false;
				value.RequestedAt = double.NegativeInfinity;
			}
		}

		internal static void MarkLoaded(PaintingCanvasData data, int paletteCount)
		{
			data.PaletteCount = Mathf.Clamp(paletteCount, 1, 256);
			data.Ready = true;
			RefreshDisplay(data);
		}

		internal static void SetPaletteEntry(PaintingCanvasData data, byte index, Color32 colour)
		{
			if (index != 0)
			{
				data.Palette[index] = new Color32(colour.r, colour.g, colour.b, byte.MaxValue);
				if (index >= data.PaletteCount)
				{
					data.PaletteCount = index + 1;
				}
			}
		}

		internal static Color32 ColourOf(PaintingCanvasData data, byte index)
		{
			if (index >= data.PaletteCount)
			{
				return data.Palette[0];
			}
			return data.Palette[index];
		}

		internal static void ApplyStroke(PaintingCanvasData data, byte index, int radius, byte[] points)
		{
			PaintingPolicy.Paint(data.Pixels, points, radius, index);
			if (data.Display != null)
			{
				PaintingPolicy.PaintDisplay(data.Display, points, radius, ColourOf(data, index));
				data.DisplayDirty = true;
			}
		}

		internal static void Predict(PaintingCanvasData data, Color32 colour, int radius, byte[] points)
		{
			EnsureDisplay(data);
			PaintingPolicy.PaintDisplay(data.Display, points, radius, colour);
			data.DisplayDirty = true;
		}

		internal static bool ShouldRequest(PaintingCanvasData data, double now)
		{
			if (data == null || data.Ready || now - data.RequestedAt < 4.0)
			{
				return false;
			}
			data.RequestedAt = now;
			return true;
		}

		internal static Texture2D TextureFor(PaintingCanvasData data)
		{
			if (data == null)
			{
				return null;
			}
			EnsureDisplay(data);
			if (data.Texture == null)
			{
				data.Texture = new Texture2D(100, 128, TextureFormat.RGBA32, mipChain: false)
				{
					name = "Painting " + data.Id.ToString("X16"),
					filterMode = FilterMode.Point,
					wrapMode = TextureWrapMode.Clamp,
					anisoLevel = 0,
					hideFlags = HideFlags.DontSave
				};
				data.DisplayDirty = true;
			}
			if (data.DisplayDirty && data.UploadedFrame != Time.frameCount)
			{
				data.UploadedFrame = Time.frameCount;
				data.DisplayDirty = false;
				data.Texture.SetPixels32(data.Display);
				data.Texture.Apply(updateMipmaps: false, makeNoLongerReadable: false);
			}
			return data.Texture;
		}

		internal static Material MaterialFor(PaintingCanvasData data, Material fallback)
		{
			Texture2D texture2D = TextureFor(data);
			if (texture2D == null)
			{
				return fallback;
			}
			if (data.Material == null)
			{
				if (faceTemplate == null)
				{
					faceTemplate = global::RecoveryArt.LoadMaterial("Tutorial/PaperBack");
				}
				Material material = ((faceTemplate != null) ? faceTemplate : fallback);
				if (material == null)
				{
					return null;
				}
				data.Material = new Material(material)
				{
					name = "Painting face " + data.Id.ToString("X16"),
					hideFlags = HideFlags.DontSave
				};
				if (data.Material.HasProperty("_BaseColor"))
				{
					data.Material.SetColor("_BaseColor", Color.white);
				}
			}
			if (data.Material.HasProperty("_BaseMap"))
			{
				data.Material.SetTexture("_BaseMap", texture2D);
			}
			else
			{
				data.Material.mainTexture = texture2D;
			}
			return data.Material;
		}

		private static void EnsureDisplay(PaintingCanvasData data)
		{
			if (data.Display == null)
			{
				data.Display = new Color32[12800];
				PaintingPolicy.FillDisplay(data.Pixels, data.Palette, data.PaletteCount, data.Display);
				data.DisplayDirty = true;
			}
		}

		private static void RefreshDisplay(PaintingCanvasData data)
		{
			if (data.Display != null)
			{
				PaintingPolicy.FillDisplay(data.Pixels, data.Palette, data.PaletteCount, data.Display);
				data.DisplayDirty = true;
			}
		}

		internal static void Clear()
		{
			foreach (PaintingCanvasData value in canvases.Values)
			{
				if (value.Material != null)
				{
					DestroyObject(value.Material);
				}
				if (value.Texture != null)
				{
					DestroyObject(value.Texture);
				}
			}
			canvases.Clear();
		}

		private static void DestroyObject(UnityEngine.Object value)
		{
			if (Application.isPlaying)
			{
				UnityEngine.Object.Destroy(value);
			}
			else
			{
				UnityEngine.Object.DestroyImmediate(value);
			}
		}

		private static void HookSession()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (!(singleton == null) && !(singleton == hookedManager))
			{
				if (hookedManager != null)
				{
					hookedManager.OnClientStopped -= HandleStopped;
					hookedManager.OnServerStopped -= HandleStopped;
				}
				hookedManager = singleton;
				singleton.OnClientStopped += HandleStopped;
				singleton.OnServerStopped += HandleStopped;
			}
		}

		private static void HandleStopped(bool _)
		{
			Clear();
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			canvases.Clear();
			hookedManager = null;
			faceTemplate = null;
		}
	}
}
