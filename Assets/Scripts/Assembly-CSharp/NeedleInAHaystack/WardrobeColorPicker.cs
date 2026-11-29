using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(RawImage))]
	public sealed class WardrobeColorPicker : MonoBehaviour, IPointerDownHandler, IEventSystemHandler, IDragHandler
	{
		public const int PaletteColumns = 48;

		public const int PaletteRows = 28;

		[SerializeField]
		private RawImage display;

		[SerializeField]
		private RectTransform selectionCursor;

		private Texture2D paletteTexture;

		private Color32 selectedColor = new Color32(62, 120, 194, byte.MaxValue);

		private Vector2Int selectedCell = new Vector2Int(28, 24);

		public Color32 SelectedColor => selectedColor;

		public Texture2D PaletteTexture => paletteTexture;

		public event Action<Color32> ColorChanged;

		public void Configure(RawImage pickerDisplay, RectTransform cursor)
		{
			display = pickerDisplay;
			selectionCursor = cursor;
			EnsurePaletteTexture();
			UpdateCursor();
		}

		private void Awake()
		{
			if (display == null)
			{
				display = GetComponent<RawImage>();
			}
			EnsurePaletteTexture();
			UpdateCursor();
			GridCursorSelectable.Attach(base.gameObject, (Vector2Int step) =>
			{
				SelectCell(selectedCell.x + step.x, selectedCell.y + step.y, notify: true);
			});
		}

		private void OnEnable()
		{
			EnsurePaletteTexture();
			UpdateCursor();
		}

		public void OnPointerDown(PointerEventData eventData)
		{
			SelectAtScreenPoint(eventData.position, eventData.pressEventCamera);
		}

		public void OnDrag(PointerEventData eventData)
		{
			SelectAtScreenPoint(eventData.position, eventData.pressEventCamera);
		}

		public void SetColorWithoutNotify(Color color)
		{
			selectedColor = color;
			selectedCell = FindNearestCell(selectedColor);
			UpdateCursor();
		}

		public static Color32 SampleCell(int column, int row)
		{
			column = Mathf.Clamp(column, 0, 47);
			row = Mathf.Clamp(row, 0, 27);
			float h = (float)column / 48f;
			if (row <= 4)
			{
				byte num = (byte)Mathf.RoundToInt((float)row / 4f * 255f);
				return new Color32(num, num, num, byte.MaxValue);
			}
			if (row == 5 || row == 13 || row == 20)
			{
				return new Color32(18, 20, 24, byte.MaxValue);
			}
			if (row <= 12)
			{
				float t = (float)(row - 6) / 6f;
				return Color.HSVToRGB(h, Mathf.Lerp(0.72f, 0.34f, t), Mathf.Lerp(0.18f, 1f, t));
			}
			if (row <= 19)
			{
				float t2 = (float)(row - 14) / 5f;
				return Color.HSVToRGB(h, Mathf.Lerp(0.88f, 0.52f, t2), Mathf.Lerp(0.16f, 1f, t2));
			}
			float t3 = (float)(row - 21) / 6f;
			return Color.HSVToRGB(h, 0.94f, Mathf.Lerp(0.14f, 1f, t3));
		}

		public static Color32[] GeneratePalettePixels()
		{
			Color32[] array = new Color32[1344];
			for (int i = 0; i < 28; i++)
			{
				for (int j = 0; j < 48; j++)
				{
					array[i * 48 + j] = SampleCell(j, i);
				}
			}
			return array;
		}

		private void SelectAtScreenPoint(Vector2 screenPoint, Camera eventCamera)
		{
			if (!(display == null) && display.raycastTarget)
			{
				RectTransform rectTransform = display.rectTransform;
				if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, eventCamera, out var localPoint))
				{
					Rect rect = rectTransform.rect;
					float num = Mathf.InverseLerp(rect.xMin, rect.xMax, localPoint.x);
					float num2 = Mathf.InverseLerp(rect.yMin, rect.yMax, localPoint.y);
					int column = Mathf.Clamp(Mathf.FloorToInt(num * 48f), 0, 47);
					int row = Mathf.Clamp(Mathf.FloorToInt(num2 * 28f), 0, 27);
					SelectCell(column, row, notify: true);
				}
			}
		}

		private void SelectCell(int column, int row, bool notify)
		{
			selectedCell = new Vector2Int(Mathf.Clamp(column, 0, 47), Mathf.Clamp(row, 0, 27));
			Color32 other = SampleCell(selectedCell.x, selectedCell.y);
			bool flag = !selectedColor.Equals(other);
			selectedColor = other;
			UpdateCursor();
			if (notify & flag)
			{
				ColorChanged?.Invoke(selectedColor);
			}
		}

		private Vector2Int FindNearestCell(Color32 target)
		{
			int num = int.MaxValue;
			Vector2Int result = Vector2Int.zero;
			for (int i = 0; i < 28; i++)
			{
				for (int j = 0; j < 48; j++)
				{
					Color32 color = SampleCell(j, i);
					int num2 = color.r - target.r;
					int num3 = color.g - target.g;
					int num4 = color.b - target.b;
					int num5 = num2 * num2 + num3 * num3 + num4 * num4;
					if (num5 < num)
					{
						num = num5;
						result = new Vector2Int(j, i);
					}
				}
			}
			return result;
		}

		private void EnsurePaletteTexture()
		{
			if (paletteTexture == null)
			{
				paletteTexture = new Texture2D(48, 28, TextureFormat.RGBA32, mipChain: false, linear: true)
				{
					name = "Wardrobe Color Grid",
					filterMode = FilterMode.Point,
					wrapMode = TextureWrapMode.Clamp,
					anisoLevel = 0,
					hideFlags = HideFlags.DontSave
				};
				paletteTexture.SetPixels32(GeneratePalettePixels());
				paletteTexture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			}
			if (display != null && display.texture != paletteTexture)
			{
				display.texture = paletteTexture;
			}
		}

		private void UpdateCursor()
		{
			if (!(selectionCursor == null))
			{
				RectTransform rectTransform = selectionCursor;
				Vector2 anchorMin = (selectionCursor.anchorMax = new Vector2(((float)selectedCell.x + 0.5f) / 48f, ((float)selectedCell.y + 0.5f) / 28f));
				rectTransform.anchorMin = anchorMin;
				selectionCursor.anchoredPosition = Vector2.zero;
			}
		}

		private void OnDestroy()
		{
			if (!(paletteTexture == null))
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(paletteTexture);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(paletteTexture);
				}
				paletteTexture = null;
			}
		}
	}
}
