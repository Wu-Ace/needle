using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	internal static class HudOutline
	{
		internal static readonly Color Stroke = Color.black;

		internal const float Width = 1.6f;

		internal static readonly Vector2 IconDistance = new Vector2(1.6f, -1.6f);

		internal static void Text(TMP_Text label)
		{
			if (label != null)
			{
				PlainTextOutline.ApplyWidthInUnits(label, Stroke, 1.6f);
			}
		}

		internal static void Icon(Image image)
		{
			if (image == null)
			{
				return;
			}
			Shadow[] components = image.GetComponents<Shadow>();
			foreach (Shadow shadow in components)
			{
				if (shadow.GetType() == typeof(Shadow))
				{
					Object.Destroy(shadow);
				}
			}
			Outline obj = image.GetComponent<Outline>() ?? image.gameObject.AddComponent<Outline>();
			obj.effectColor = Stroke;
			obj.effectDistance = IconDistance;
			obj.useGraphicAlpha = true;
		}

		internal static void Remove(Graphic graphic)
		{
			if (!(graphic == null))
			{
				Shadow[] components = graphic.GetComponents<Shadow>();
				for (int i = 0; i < components.Length; i++)
				{
					Object.Destroy(components[i]);
				}
			}
		}
	}
}
