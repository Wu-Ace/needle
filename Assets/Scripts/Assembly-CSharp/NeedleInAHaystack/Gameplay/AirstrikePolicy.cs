using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class AirstrikePolicy
	{
		public const string MusicResourcePath = "FullGameTools/Audio/AirstrikeMusic/AirstrikeMusic";

		public const float DepartureSeconds = 2f;

		public const float FailedDropGraceSeconds = 1f;

		public const float WarpSeconds = 0.8f;

		public const float WarpDistance = 600f;

		private static AirstrikeSettings Settings => AirstrikeSettings.Load();

		public static int BombCount => Settings.bombCount;

		public static float PlaneScaleMultiplier => Settings.planeScaleMultiplier;

		public static float PlaneYawOffset => Settings.planeYawOffset;

		internal static float GiftFlightHeightReduction => Mathf.Max(0f, Settings.planeHeightOffset - 34f);

		public static float BlastRadiusMultiplier => Settings.blastRadiusMultiplier;

		public static float HayRemovalMultiplier => Settings.hayRemovalMultiplier;

		public static float EffectRadiusMultiplier => Settings.effectRadiusMultiplier;

		public static float ActivationDelaySeconds => Settings.activationDelaySeconds;

		public static float MusicVolume => Settings.musicVolume;

		public static float SirenVolume => Settings.sirenVolume;

		public static float ApproachSeconds => Settings.approachLeadDistance / (Settings.planeSpeed * Mathf.Max(1f, Settings.approachSpeedMultiplier));

		public static float FallSpeed(float height)
		{
			return Mathf.Max(Settings.minimumBombFallSpeed, (Mathf.Max(0f, height) + Settings.bombFallPadding) / Settings.bombFallSeconds);
		}

		public static float Radius(float radius)
		{
			return Mathf.Clamp(float.IsFinite(radius) ? radius : 20f, 4f, 100f);
		}

		internal static float GiftApproachAdvance => Mathf.Clamp(ApproachSeconds - 0.5f, 0f, 5f);

		internal static float GiftRouteElapsed(float elapsed)
		{
			if (elapsed <= 0f) return elapsed;
			float advance = GiftApproachAdvance;
			float approach = ApproachSeconds - advance;
			return elapsed + advance * Mathf.Clamp01(elapsed / Mathf.Max(0.5f, approach));
		}

		public static float Duration(float radius)
		{
			return DropTime(BombCount - 1, radius) + 2f;
		}

		public static float PresentationElapsed(float radius, float elapsed, double now, double finalDrop)
		{
			float num = DropTime(BombCount - 1, radius);
			if (finalDrop < 0.0)
			{
				return Mathf.Min(elapsed, num);
			}
			return num + Mathf.Clamp((float)(now - finalDrop), 0f, 2f);
		}

		public static float DropTime(int index, float radius)
		{
			return ApproachSeconds + DropPathLength(radius) * ((float)Mathf.Clamp(index, 0, BombCount - 1) + 0.5f) / (float)BombCount / Settings.planeSpeed;
		}

		public static Vector3 PlanePosition(Vector3 center, Vector3 forward, float radius, float height, float elapsed)
		{
			float num = Mathf.Clamp(elapsed, 0f, Duration(radius));
			float num2 = ((num < ApproachSeconds) ? (num * Settings.planeSpeed * Mathf.Max(1f, Settings.approachSpeedMultiplier) - Settings.approachLeadDistance) : ((num - ApproachSeconds) * Settings.planeSpeed));
			return center + Vector3.up * (Mathf.Max(0f, height) + Settings.planeHeightOffset) + forward * (num2 - DropPathLength(radius) * 0.5f);
		}

		public static Vector3 DropPosition(Vector3 center, Vector3 forward, float radius, float height, int index)
		{
			return PlanePosition(center, forward, radius, height, DropTime(index, radius)) + Vector3.Cross(Vector3.up, forward) * LateralOffset(index, radius);
		}

		public static Vector3 PresentationPlanePosition(Vector3 center, Vector3 forward, float radius, float height, float elapsed)
		{
			Vector3 vector = PlanePosition(center, forward, radius, height, elapsed);
			float num = Mathf.Clamp01(1f - elapsed / 0.8f);
			float num2 = Mathf.Clamp01(1f - (Duration(radius) - elapsed) / 0.8f);
			return vector + forward * (num2 * num2 * num2 - num * num * num) * 600f;
		}

		public static float CruiseSpeed(float elapsed)
		{
			if (!(elapsed < ApproachSeconds))
			{
				return Settings.planeSpeed;
			}
			return Settings.planeSpeed * Mathf.Max(1f, Settings.approachSpeedMultiplier);
		}

		public static Vector3 EarlyDeparturePosition(Vector3 center, Vector3 forward, float radius, float height, float leftAtElapsed, float sinceLeaving)
		{
			float elapsed = Mathf.Clamp(float.IsFinite(leftAtElapsed) ? leftAtElapsed : 0f, 0f, Duration(radius));
			float num = Mathf.Max(0f, float.IsFinite(sinceLeaving) ? sinceLeaving : 0f);
			float num2 = Mathf.Clamp01(num / 0.8f);
			return PresentationPlanePosition(center, forward, radius, height, elapsed) + forward * (CruiseSpeed(elapsed) * num + num2 * num2 * num2 * 600f);
		}

		public static float EarlyDepartureFlash(float sinceLeaving)
		{
			if (!(sinceLeaving < 0f) && !(sinceLeaving >= 0.8f))
			{
				return Mathf.Clamp01(1f - Mathf.Abs(0.8f - sinceLeaving - 0.65f) / 0.25f);
			}
			return 0f;
		}

		public static bool EarlyDepartureComplete(float sinceLeaving)
		{
			return sinceLeaving >= 0.8f;
		}

		public static float WarpFlash(float radius, float elapsed)
		{
			if (elapsed < 0f || elapsed >= Duration(radius))
			{
				return 0f;
			}
			float a = 1f - Mathf.Abs(elapsed - 0.65f) / 0.25f;
			float b = 1f - Mathf.Abs(Duration(radius) - elapsed - 0.65f) / 0.25f;
			return Mathf.Clamp01(Mathf.Max(a, b));
		}

		public static Vector3 DropPosition(Vector3 center, Vector3 forward, float radius, float height, int index, uint seed)
		{
			if (!Settings.randomizeDrops)
			{
				return DropPosition(center, forward, radius, height, index);
			}
			Vector3 vector = PlanePosition(center, forward, radius, height, DropTime(index, radius));
			float num = HalfLateralWidth(radius);
			float num2 = DropPathLength(radius) / (float)Mathf.Max(1, BombCount);
			float num3 = (Random01(seed, index, 2654435769u) * 2f - 1f) * num;
			float num4 = (Random01(seed, index, 2246822507u) * 2f - 1f) * num2 * Settings.forwardScatter;
			return vector + Vector3.Cross(Vector3.up, forward) * num3 + forward * num4;
		}

		internal static float Random01(uint seed, int index, uint salt)
		{
			uint num = (seed * 668265263) ^ (uint)(index * 374761393) ^ salt;
			uint num2 = (num ^ (num >> 15)) * 739982445;
			uint num3 = (num2 ^ (num2 >> 12)) * 695872825;
			return (float)((num3 ^ (num3 >> 15)) & 0xFFFFFF) / 16777216f;
		}

		private static float DropPathLength(float radius)
		{
			return Radius(radius) * 2f * Settings.pathCoverage;
		}

		private static float HalfLateralWidth(float radius)
		{
			return Mathf.Max(0.5f, (float)(Mathf.Max(1, Settings.lateralLanes) - 1) * 0.5f) * Mathf.Min(Settings.maximumLateralSpread, Radius(radius) * Settings.lateralSpreadPerRadius);
		}

		private static float LateralOffset(int index, float radius)
		{
			int num = Mathf.Max(1, Settings.lateralLanes);
			return ((float)(index % num) - (float)(num - 1) * 0.5f) * Mathf.Min(Settings.maximumLateralSpread, Radius(radius) * Settings.lateralSpreadPerRadius);
		}
	}
}
