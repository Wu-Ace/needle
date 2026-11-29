using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class TorchPolicy
	{
		public const float FootHeight = 0.05f;

		public const float FootRadius = 0.16f;

		public const float SocketTop = 0.21f;

		public const float SocketRadius = 0.062f;

		public const float PoleRadius = 0.045f;

		public const float PoleTop = 1.5f;

		public const float BasketBottom = 1.47f;

		public const float BasketTop = 1.8f;

		public const float BasketBottomRadius = 0.1f;

		public const float BasketTopRadius = 0.15f;

		public const int BasketBars = 8;

		public const float FlameBase = 1.58f;

		public const float LightHeight = 1.92f;

		public static readonly Vector3 Size = new Vector3(0.4f, 1.82f, 0.4f);

		public const string FlameResource = "VFX/Campfire/Campfire Particles";

		public const float FlameScale = 0.42f;

		public const float EmberSizeScale = 0.7f;

		public static readonly Color LightColor = new Color(1f, 0.62f, 0.32f);

		public const float LightIntensity = 3.08f;

		public const float LightRange = 9f;

		public const int MaxLights = 8;

		public const float LightDistance = 40f;

		public const int MaxFlames = 24;

		public const float FlameDistance = 70f;

		public const float CrackleDistance = 10f;

		public const float CrackleVolume = 0.35f;

		public const float FadeSeconds = 0.4f;

		public const float RankSeconds = 0.25f;

		public const float NightLightStart = 0.1f;

		public const float NightLightFull = 0.6f;

		public static float LightScale(float night)
		{
			if (!float.IsFinite(night))
			{
				return 0f;
			}
			return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.6f, night));
		}

		public static void ChooseNearest(IReadOnlyList<float> squaredDistances, int maximum, float range, List<int> chosen)
		{
			chosen.Clear();
			if (squaredDistances == null || maximum <= 0 || !(range > 0f))
			{
				return;
			}
			float num = range * range;
			for (int i = 0; i < maximum; i++)
			{
				int num2 = -1;
				float num3 = float.PositiveInfinity;
				for (int j = 0; j < squaredDistances.Count; j++)
				{
					float num4 = squaredDistances[j];
					if (num4 <= num && !(num4 >= num3) && !chosen.Contains(j))
					{
						num2 = j;
						num3 = num4;
					}
				}
				if (num2 < 0)
				{
					break;
				}
				chosen.Add(num2);
			}
		}

		public static void ChooseLit(IReadOnlyList<float> squaredDistances, float night, List<int> lit)
		{
			if (LightScale(night) <= 0f)
			{
				lit.Clear();
			}
			else
			{
				ChooseNearest(squaredDistances, 8, 40f, lit);
			}
		}

		public static void ChooseFlames(IReadOnlyList<float> squaredDistances, List<int> burning)
		{
			ChooseNearest(squaredDistances, 24, 70f, burning);
		}
	}
}
