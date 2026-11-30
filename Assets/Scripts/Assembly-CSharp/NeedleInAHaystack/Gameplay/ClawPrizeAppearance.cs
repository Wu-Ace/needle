using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class ClawPrizeAppearance : MonoBehaviour
	{
		[SerializeField]
		private ClawPrizeRarity rarity;

		private bool cash;

		private Renderer[] targets;

		private Color[] baseColors;

		private bool baseTinted;

		private float glintOffset;

		private MaterialPropertyBlock block;

		private static readonly int Emission = Shader.PropertyToID("_EmissionColor");

		private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

		internal static readonly Color CashGlintColor = new Color(1f, 0.93f, 0.62f);

		internal const float CashGlintPeriod = 2.4f;

		internal const float CashGlintSeconds = 0.45f;

		public int PresentedStage { get; set; } = -1;

		public bool Cash => cash;

		public void Configure(ClawPrizeRarity value)
		{
			Configure(value, cash);
		}

		public void Configure(ClawPrizeRarity value, bool cashPrize)
		{
			rarity = value;
			cash = cashPrize;
			targets = GetComponentsInChildren<Renderer>(includeInactive: true);
			baseColors = new Color[targets.Length];
			for (int i = 0; i < targets.Length; i++)
			{
				Material material = ((targets[i] != null) ? targets[i].sharedMaterial : null);
				baseColors[i] = ((material != null && material.HasProperty(BaseColor)) ? material.GetColor(BaseColor) : Color.white);
			}
			glintOffset = (float)(GetInstanceID() & 0x3FF) * 0.0023f;
			if (block == null)
			{
				block = new MaterialPropertyBlock();
			}
			Apply(Time.time);
		}

		private void OnEnable()
		{
			Configure(rarity, cash);
		}

		private void Update()
		{
			if ((int)rarity >= 2 || cash)
			{
				Apply(Time.time);
			}
		}

		public static float EmissionStrength(float seconds, bool reducedMotion)
		{
			if (!reducedMotion)
			{
				return 2f + 0.8f * Mathf.Sin(seconds * MathF.PI);
			}
			return 2f;
		}

		public static float CashGlint(float seconds, bool reducedMotion)
		{
			if (reducedMotion)
			{
				return 0.3f;
			}
			float num = Mathf.Repeat(seconds, 2.4f);
			if (!(num >= 0.45f))
			{
				return 0.7f * Mathf.Sin(num / 0.45f * MathF.PI);
			}
			return 0f;
		}

		private void Apply(float seconds)
		{
			if (targets == null)
			{
				return;
			}
			bool reducedMotion = GameplayPresentationSettings.ReducedMotion;
			Color color = (((int)rarity < 2) ? Color.black : ((rarity == ClawPrizeRarity.Legendary) ? new Color(1f, 0.68f, 0.075f) : new Color(0.94f, 0.045f, 0.025f))) * EmissionStrength(seconds, reducedMotion);
			float num = (cash ? CashGlint(seconds + glintOffset, reducedMotion) : 0f);
			if (num > 0f)
			{
				color = Color.Lerp(color, CashGlintColor * 2.4f, num);
			}
			bool flag = cash || baseTinted;
			for (int i = 0; i < targets.Length; i++)
			{
				Renderer renderer = targets[i];
				if (!(renderer == null))
				{
					renderer.GetPropertyBlock(block);
					block.SetColor(Emission, color);
					if (flag)
					{
						block.SetColor(BaseColor, Color.Lerp(baseColors[i], CashGlintColor, num));
					}
					renderer.SetPropertyBlock(block);
				}
			}
			baseTinted = cash;
		}
	}
}
