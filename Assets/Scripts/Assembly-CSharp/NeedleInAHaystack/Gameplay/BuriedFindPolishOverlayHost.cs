using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	internal sealed class BuriedFindPolishOverlayHost : MonoBehaviour
	{
		private struct Label
		{
			public bool Active;

			public Vector3 WorldPosition;

			public string Text;

			public Color Color;

			public float StartedAt;

			public float EndsAt;
		}

		private const int LabelCapacity = 8;

		private readonly Label[] labels = new Label[8];

		private GUIStyle labelStyle;

		private ChargedBuriedFindItem chargedItem;

		private float charge01;

		private bool hotbarCharging;

		private UnityEngine.Object throwChargeSource;

		private float hotbarChargeStartedAt;

		private float hotbarFullChargeSeconds = 1.1f;

		private Camera worldCamera;

		internal float CurrentHotbarCharge01
		{
			get
			{
				if (!hotbarCharging)
				{
					return 0f;
				}
				return BuriedFindPolishPolicy.ResolveCharge01(Time.unscaledTime - hotbarChargeStartedAt, hotbarFullChargeSeconds);
			}
		}

		private void Awake()
		{
		}

		public void ShowWorldLabel(Vector3 position, string text, Color color, float duration)
		{
			int num = 0;
			float num2 = float.PositiveInfinity;
			for (int i = 0; i < labels.Length; i++)
			{
				if (!labels[i].Active || Time.unscaledTime >= labels[i].EndsAt)
				{
					num = i;
					num2 = float.NegativeInfinity;
					break;
				}
				if (!(labels[i].EndsAt >= num2))
				{
					num2 = labels[i].EndsAt;
					num = i;
				}
			}
			labels[num] = new Label
			{
				Active = true,
				WorldPosition = position,
				Text = (text ?? string.Empty),
				Color = color,
				StartedAt = Time.unscaledTime,
				EndsAt = Time.unscaledTime + Mathf.Max(0.1f, duration)
			};
		}

		public void ShowThrowCharge(ChargedBuriedFindItem item, float normalizedCharge)
		{
			chargedItem = item;
			charge01 = Mathf.Clamp01(normalizedCharge);
		}

		public void ClearThrowCharge(ChargedBuriedFindItem item)
		{
			if (chargedItem == item)
			{
				chargedItem = null;
				charge01 = 0f;
			}
		}

		public void SetHotbarThrowCharge(bool charging, float fullChargeSeconds)
		{
			SetSharedThrowCharge(this, charging, fullChargeSeconds);
		}

		public void SetWorldCarryThrowCharge(UnityEngine.Object source, bool charging, float fullChargeSeconds)
		{
			if (!(source == null))
			{
				SetSharedThrowCharge(source, charging, fullChargeSeconds);
			}
		}

		private void SetSharedThrowCharge(UnityEngine.Object source, bool charging, float fullChargeSeconds)
		{
			if (charging)
			{
				if (!hotbarCharging || throwChargeSource != source)
				{
					if (hotbarCharging && throwChargeSource != null)
					{
						ChargedThrowAudioPresentation.EndCharge(throwChargeSource);
					}
					hotbarChargeStartedAt = Time.unscaledTime;
					throwChargeSource = source;
					Transform anchor = ((Camera.main != null) ? Camera.main.transform : base.transform);
					ChargedThrowAudioPresentation.BeginCharge(throwChargeSource, anchor, fullChargeSeconds);
				}
				hotbarFullChargeSeconds = Mathf.Max(0.1f, fullChargeSeconds);
				hotbarCharging = true;
				Transform anchor2 = ((Camera.main != null) ? Camera.main.transform : base.transform);
				ChargedThrowAudioPresentation.RefreshCharge(throwChargeSource, anchor2);
			}
			else if (hotbarCharging && !(throwChargeSource != source))
			{
				ChargedThrowAudioPresentation.EndCharge(throwChargeSource);
				hotbarCharging = false;
				throwChargeSource = null;
			}
		}

		public void RefreshHotbarThrowCharge()
		{
			if (hotbarCharging && !(throwChargeSource != this))
			{
				Transform anchor = ((Camera.main != null) ? Camera.main.transform : base.transform);
				ChargedThrowAudioPresentation.RefreshCharge(this, anchor);
			}
		}

		public void ResetForPlayerLifecycle()
		{
			if (throwChargeSource != null)
			{
				ChargedThrowAudioPresentation.EndCharge(throwChargeSource);
			}
			hotbarCharging = false;
			throwChargeSource = null;
			chargedItem = null;
			charge01 = 0f;
			hotbarChargeStartedAt = 0f;
			Array.Clear(labels, 0, labels.Length);
		}

		private void OnDisable()
		{
			ResetForPlayerLifecycle();
		}

		private void OnGUI()
		{
        using var sahurUi = SahurImpactFeedback.OffsetGui();
			GameUiTypography.ApplyLegacySkin();
			if (!ModalCanvasIsolation.IsActive && !FilmCameraController.IsActive && !MarketingStagingController.IsActive && !DevAdminPanel.HideGameplayHud)
			{
				if (labelStyle == null)
				{
					labelStyle = new GUIStyle(GUI.skin.label)
					{
						alignment = TextAnchor.MiddleCenter,
						fontSize = 13,
						fontStyle = FontStyle.Bold,
						clipping = TextClipping.Overflow
					};
					labelStyle.normal.textColor = Color.white;
				}
				labelStyle.font = GameUiTypography.SourceFont;
				DrawWorldLabels();
				if (chargedItem != null && chargedItem.IsHeld)
				{
					DrawChargeArc(charge01);
				}
				else if (hotbarCharging)
				{
					DrawChargeArc(BuriedFindPolishPolicy.ResolveCharge01(Time.unscaledTime - hotbarChargeStartedAt, hotbarFullChargeSeconds));
				}
			}
		}

		private void DrawWorldLabels()
		{
			if (worldCamera == null || !worldCamera.isActiveAndEnabled)
			{
				worldCamera = Camera.main;
			}
			if (worldCamera == null)
			{
				return;
			}
			for (int i = 0; i < labels.Length; i++)
			{
				Label label = labels[i];
				if (!label.Active)
				{
					continue;
				}
				if (Time.unscaledTime >= label.EndsAt)
				{
					labels[i].Active = false;
					continue;
				}
				Vector3 vector = worldCamera.WorldToScreenPoint(label.WorldPosition + Vector3.up * 0.28f);
				if (!(vector.z <= 0f))
				{
					float num = Mathf.InverseLerp(label.EndsAt, label.StartedAt, Time.unscaledTime);
					float num2 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(num * 3f));
					Color color = GUI.color;
					GUI.color = new Color(label.Color.r, label.Color.g, label.Color.b, label.Color.a * num2);
					float num3 = (GameplayPresentationSettings.ReducedMotion ? 0f : ((1f - num) * 15f));
					GUI.Label(new Rect(y: (float)Screen.height - vector.y - 9f - num3, x: vector.x - 48f, width: 96f, height: 20f), GameLocalization.Text(label.Text), labelStyle);
					GUI.color = color;
				}
			}
		}

		private void DrawChargeArc(float normalizedCharge)
		{
			Vector2 vector = new Vector2((float)Screen.width * 0.5f, (float)Screen.height * 0.5f + 28f);
			float num = Mathf.Clamp01(normalizedCharge);
			int num2 = Mathf.CeilToInt(num * 9f);
			for (int i = 0; i < 9; i++)
			{
				float num3 = Mathf.Lerp(-62f, 62f, (float)i / 8f);
				float f = num3 * (MathF.PI / 180f);
				Vector2 pivotPoint = vector + new Vector2(Mathf.Sin(f), Mathf.Cos(f)) * 25f;
				Color color = GUI.color;
				Matrix4x4 matrix = GUI.matrix;
				GUI.color = ((i < num2) ? Color.Lerp(new Color(0.9f, 0.82f, 0.62f, 0.88f), Color.white, num) : new Color(1f, 1f, 1f, 0.16f));
				GUIUtility.RotateAroundPivot(0f - num3, pivotPoint);
				GUI.DrawTexture(new Rect(pivotPoint.x - 1.5f, pivotPoint.y - 4f, 3f, 8f), Texture2D.whiteTexture);
				GUI.matrix = matrix;
				GUI.color = color;
			}
		}
	}
}
