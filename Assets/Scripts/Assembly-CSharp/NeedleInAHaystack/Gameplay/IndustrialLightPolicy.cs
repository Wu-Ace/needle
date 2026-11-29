using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class IndustrialLightPolicy
	{
		public const string ModelResource = "Structures/IndustrialLight";

		public const float SourceGround = -0.00734088f;

		public const float SourceTop = 0.1883843f;

		public const float SourceCenterX = -0.2975419f;

		public const float SourceCenterZ = -0.0204294f;

		public const float Height = 2.3f;

		public const float ModelScale = 11.751171f;

		public const float LegReach = 0.661f;

		public static readonly Vector2 LegHub = new Vector2(0.18f, 0.25f);

		public static readonly Vector2 LegFoot = new Vector2(0.58f, 0.045f);

		public const float LegThickness = 0.09f;

		public const float HeadBottom = 1.671f;

		public const float HeadLeft = -0.576f;

		public const float HeadRight = 0.549f;

		public const float HeadBack = -0.195f;

		public const float HeadFront = 0.156f;

		public static readonly Vector3 LensCentre = new Vector3(-0.013f, 2.006f, 0.017f);

		public const float PoleColliderWidth = 0.14f;

		public static readonly Vector3 Size = new Vector3(1.34f, 2.32f, 1.34f);

		public static readonly Color LightColor = new Color(1f, 0.95f, 0.86f);

		public const float LightIntensity = 220f;

		public const float LightRange = 80f;

		public const float SpotAngle = 140f;

		public const float InnerSpotAngle = 100f;

		public const float BeamAimDownDegrees = 24f;

		public const float AimDownDegrees = 13.5f;

		public static readonly Vector3 LightPoint = new Vector3(0f, 5f, 0.17f);

		public const int MaxLights = 8;

		public const float LightDistance = 150f;

		public const float FadeSeconds = 0.25f;

		public const float RankSeconds = 0.25f;

		public const float PowerCheckSeconds = 0.2f;

		public static readonly Color LensGlow = new Color(1f, 0.94f, 0.8f);

		public const float LensGlowIntensity = 6f;

		public static Vector3 ModelOffset => new Vector3(3.4964657f, 0.08626394f, 0.24006939f);

		public static Vector3 HeadCentre => new Vector3(-0.013499975f, 1.9855f, -0.019499995f);

		public static Vector3 HeadSize => new Vector3(1.125f, 0.62899995f, 0.351f);

		public static Quaternion LightRotation => Quaternion.Euler(24f, 0f, 0f);

		public static float LightScale(float night)
		{
			return TorchPolicy.LightScale(night);
		}

		public static void ChooseLit(IReadOnlyList<float> squaredDistances, float night, List<int> lit)
		{
			if (LightScale(night) <= 0f)
			{
				lit.Clear();
			}
			else
			{
				TorchPolicy.ChooseNearest(squaredDistances, 8, 150f, lit);
			}
		}
	}
}
