using System;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class WorldValueLossPopup : MonoBehaviour
	{
		private const float Lifetime = 1.15f;

		private static readonly Color DamageRed = new Color(1f, 0.12f, 0.075f, 1f);

		private TextMeshPro mainText;

		private TextMeshPro shadowText;

		private Vector3 origin;

		private Vector3 drift;

		private float age;

		public static void Show(int amount, Vector3 worldPosition)
		{
			if (amount > 0 && !Application.isBatchMode)
			{
				GameObject obj = new GameObject($"Value Loss -${EconomyDisplay.Money(amount)}");
				obj.transform.position = worldPosition;
				obj.AddComponent<WorldValueLossPopup>().Initialize(amount);
			}
		}

		private void Initialize(int amount)
		{
			origin = base.transform.position;
			float x = Mathf.Sin(origin.x * 2.17f + origin.z * 3.31f + (float)amount) * 0.32f;
			drift = new Vector3(x, 1.45f, 0f);
			shadowText = CreateText("Drop Shadow", new Color(0.05f, 0.012f, 0.008f, 0.86f));
			shadowText.transform.localPosition = new Vector3(0.035f, -0.045f, 0.012f);
			mainText = CreateText("Damage Text", DamageRed);
			mainText.text = $"-${EconomyDisplay.Money(amount)}";
			shadowText.text = mainText.text;
			base.transform.localScale = Vector3.one * 0.05f;
		}

		private TextMeshPro CreateText(string objectName, Color color)
		{
			GameObject obj = new GameObject(objectName);
			obj.transform.SetParent(base.transform, worldPositionStays: false);
			TextMeshPro textMeshPro = obj.AddComponent<TextMeshPro>();
			textMeshPro.alignment = TextAlignmentOptions.Center;
			textMeshPro.fontStyle = FontStyles.Bold;
			textMeshPro.fontSize = 2.2f;
			textMeshPro.textWrappingMode = TextWrappingModes.NoWrap;
			textMeshPro.rectTransform.sizeDelta = new Vector2(5f, 1.4f);
			textMeshPro.color = color;
			textMeshPro.renderer.shadowCastingMode = ShadowCastingMode.Off;
			textMeshPro.renderer.receiveShadows = false;
			textMeshPro.renderer.sortingOrder = ((objectName == "Damage Text") ? 301 : 300);
			return textMeshPro;
		}

		private void LateUpdate()
		{
			age += Time.unscaledDeltaTime;
			float num = Mathf.Clamp01(age / 1.15f);
			float num2 = 1f - Mathf.Pow(1f - num, 2f);
			base.transform.position = origin + drift * num2 + Vector3.up * Mathf.Sin(num * MathF.PI) * 0.28f;
			float b = ((num < 0.18f) ? EaseOutBack(num / 0.18f) : Mathf.Lerp(1f, 0.72f, (num - 0.18f) / 0.82f));
			base.transform.localScale = Vector3.one * Mathf.Max(0.01f, b);
			Camera main = Camera.main;
			if (main != null)
			{
				base.transform.rotation = Quaternion.LookRotation(base.transform.position - main.transform.position, main.transform.up);
				base.transform.Rotate(0f, 0f, Mathf.Sin(num * MathF.PI * 3f) * 3.5f, Space.Self);
			}
			float num3 = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.58f, 1f, num));
			if (mainText != null)
			{
				mainText.color = new Color(DamageRed.r, DamageRed.g, DamageRed.b, num3);
			}
			if (shadowText != null)
			{
				shadowText.color = new Color(0.05f, 0.012f, 0.008f, num3 * 0.86f);
			}
			if (age >= 1.15f)
			{
				UnityEngine.Object.Destroy(base.gameObject);
			}
		}

		internal static float EaseOutBack(float value)
		{
			value = Mathf.Clamp01(value);
			float num = value - 1f;
			return 1f + 2.70158f * num * num * num + 1.70158f * num * num;
		}
	}
}
