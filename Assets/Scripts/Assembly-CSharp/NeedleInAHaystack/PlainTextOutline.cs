using TMPro;
using UnityEngine;
using UnityEngine.TextCore;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class PlainTextOutline : MonoBehaviour
	{
		private static readonly int UnderlayColorId = Shader.PropertyToID("_UnderlayColor");

		private static readonly int UnderlayDilateId = Shader.PropertyToID("_UnderlayDilate");

		private static readonly int GradientScaleId = Shader.PropertyToID("_GradientScale");

		private static readonly int WeightNormalId = Shader.PropertyToID("_WeightNormal");

		private static readonly int WeightBoldId = Shader.PropertyToID("_WeightBold");

		private static readonly int FaceDilateId = Shader.PropertyToID("_FaceDilate");

		internal const float MaximumDilate = 0.7f;

		private TMP_Text label;

		private Material original;

		private Material outlined;

		[SerializeField]
		private Color stroke = Color.black;

		[SerializeField]
		private float thickness = 0.4f;

		[SerializeField]
		private float strokeUnits;

		public static void Apply(TMP_Text text)
		{
			if (!(text == null))
			{
				(text.GetComponent<PlainTextOutline>() ?? text.gameObject.AddComponent<PlainTextOutline>()).RefreshMaterial();
			}
		}

		public static void Apply(TMP_Text text, Color color, float width)
		{
			if (!(text == null))
			{
				PlainTextOutline plainTextOutline = text.GetComponent<PlainTextOutline>() ?? text.gameObject.AddComponent<PlainTextOutline>();
				if (plainTextOutline.stroke != color || !Mathf.Approximately(plainTextOutline.thickness, width) || plainTextOutline.strokeUnits > 0f)
				{
					plainTextOutline.ReleaseMaterial();
				}
				plainTextOutline.stroke = color;
				plainTextOutline.thickness = width;
				plainTextOutline.strokeUnits = 0f;
				plainTextOutline.RefreshMaterial();
			}
		}

		public static void ApplyWidthInUnits(TMP_Text text, Color color, float units)
		{
			if (!(text == null))
			{
				PlainTextOutline plainTextOutline = text.GetComponent<PlainTextOutline>() ?? text.gameObject.AddComponent<PlainTextOutline>();
				if (plainTextOutline.stroke != color)
				{
					plainTextOutline.ReleaseMaterial();
				}
				plainTextOutline.stroke = color;
				plainTextOutline.strokeUnits = Mathf.Max(0.0001f, units);
				plainTextOutline.RefreshMaterial();
			}
		}

		internal static float DilateForStroke(TMP_Text text, Material material, float units)
		{
			if (text == null || material == null || units <= 0f || !material.HasProperty(GradientScaleId))
			{
				return 0f;
			}
			TMP_FontAsset font = text.font;
			if (font == null)
			{
				return 0f;
			}
			FaceInfo faceInfo = font.faceInfo;
			float fontSize = text.fontSize;
			if (faceInfo.pointSize <= 0f || fontSize <= 0f)
			{
				return 0f;
			}
			float num = ((faceInfo.scale > 0f) ? faceInfo.scale : 1f);
			float num2 = fontSize / faceInfo.pointSize * num * (text.isOrthographic ? 1f : 0.1f);
			float num3 = material.GetFloat(GradientScaleId);
			float num4;
			if (material.IsKeywordEnabled("RATIOS_OFF"))
			{
				num4 = num3;
			}
			else
			{
				float num5 = 0f;
				if (material.HasProperty(WeightNormalId) && material.HasProperty(WeightBoldId))
				{
					num5 = Mathf.Max(material.GetFloat(WeightNormalId), material.GetFloat(WeightBoldId)) / 4f;
				}
				float num6 = (material.HasProperty(FaceDilateId) ? material.GetFloat(FaceDilateId) : 0f);
				num4 = (num3 - 1f) * (1f - num5 - num6);
			}
			if (num4 <= 0f || num2 <= 0f)
			{
				return 0f;
			}
			return Mathf.Min(0.7f, units / (num4 * num2));
		}

		private float TargetDilate(Material material)
		{
			if (strokeUnits <= 0f)
			{
				return Mathf.Min(0.7f, thickness);
			}
			float num = DilateForStroke(label, material, strokeUnits);
			if (!(num > 0f))
			{
				return Mathf.Min(0.7f, thickness);
			}
			return num;
		}

		private void OnEnable()
		{
			Canvas.willRenderCanvases += RefreshMaterial;
			RefreshMaterial();
		}

		private void OnDisable()
		{
			Canvas.willRenderCanvases -= RefreshMaterial;
		}

		private void LateUpdate()
		{
			RefreshMaterial();
		}

		private void RefreshMaterial()
		{
			if (label == null)
			{
				label = GetComponent<TMP_Text>();
			}
			if (label == null)
			{
				return;
			}
			if (outlined != null && label.fontSharedMaterial == outlined && outlined.IsKeywordEnabled("UNDERLAY_ON") && outlined.GetColor(UnderlayColorId) == stroke)
			{
				float num = TargetDilate(outlined);
				if (!Mathf.Approximately(outlined.GetFloat(UnderlayDilateId), num))
				{
					outlined.SetFloat(UnderlayDilateId, num);
					label.UpdateMeshPadding();
				}
				return;
			}
			Material material = label.fontSharedMaterial;
			if (material == null && label.font != null)
			{
				material = label.font.material;
			}
			if (!(material == null) && material.HasProperty(UnderlayDilateId))
			{
				Material material2 = new Material(material);
				ReleaseMaterial();
				original = label.fontSharedMaterial;
				outlined = material2;
				outlined.name += " (plain outer outline)";
				outlined.hideFlags = HideFlags.HideAndDontSave;
				outlined.SetFloat("_OutlineWidth", 0f);
				outlined.DisableKeyword("OUTLINE_ON");
				outlined.DisableKeyword("UNDERLAY_INNER");
				outlined.EnableKeyword("UNDERLAY_ON");
				outlined.SetColor(UnderlayColorId, stroke);
				outlined.SetFloat("_UnderlayOffsetX", 0f);
				outlined.SetFloat("_UnderlayOffsetY", 0f);
				outlined.SetFloat("_UnderlaySoftness", 0f);
				outlined.SetFloat(UnderlayDilateId, TargetDilate(outlined));
				label.fontSharedMaterial = outlined;
				label.UpdateMeshPadding();
			}
		}

		private void OnDestroy()
		{
			ReleaseMaterial();
		}

		private void ReleaseMaterial()
		{
			if (!(outlined == null))
			{
				if (label != null && label.fontSharedMaterial == outlined)
				{
					label.fontSharedMaterial = original;
				}
				if (Application.isPlaying)
				{
					Object.Destroy(outlined);
				}
				else
				{
					Object.DestroyImmediate(outlined);
				}
				outlined = null;
			}
		}
	}
}
