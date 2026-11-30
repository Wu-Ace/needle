using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class PlaneFlybyPackagePolicy
	{
		public const double MinimumDropSeconds = 60.0;

		public const double MaximumDropSeconds = 1800.0;

		public const double PlaneLeadSeconds = 7.5;

		public const double PlaneTailSeconds = 7.5;

		public const double ParachuteDescentSeconds = 10.0;

		public const float ParachuteSpan = 4.25f;

		public const double ParachuteFadeSeconds = 1.1;

		public const float MinimumLandingRadius01 = 0.72f;

		public const float MaximumLandingRadius01 = 0.84f;

		public static bool LatchVanDoorsOpened(bool alreadyOpened, VanDeparturePhase phase)
		{
			if (!alreadyOpened)
			{
				if (phase != VanDeparturePhase.ParkedLocked)
				{
					return phase == VanDeparturePhase.ReadyToDepart;
				}
				return true;
			}
			return true;
		}

		public static PlaneFlybyPackagePlan Resolve(int layoutSeed)
		{
			uint num = Mix((uint)(layoutSeed ^ 0x504C414E));
			uint value = Mix(num ^ 0x54494D45);
			uint value2 = Mix(num ^ 0x4C414E44);
			uint value3 = Mix(num ^ 0x52414449);
			uint value4 = Mix(num ^ 0x524F5554);
			uint num2 = Mix(num ^ 0x43415247);
			uint findId = 0xE0000000u | (Mix(num ^ 0x44524F50) & 0xFFFFFFF);
			return new PlaneFlybyPackagePlan(60.0 + (double)Unit(value) * 1740.0, Unit(value2) * MathF.PI * 2f, Mathf.Lerp(0.72f, 0.84f, Unit(value3)), Unit(value4) * MathF.PI * 2f, (PlaneFlybyPayloadKind)(num2 % 7), findId);
		}

		public static Vector2 ResolveLandingOffset(PlaneFlybyPackagePlan plan, float fenceRadius)
		{
			float num = Mathf.Max(20f, fenceRadius) * Mathf.Clamp(plan.LandingRadius01, 0.72f, 0.84f);
			return new Vector2(Mathf.Cos(plan.LandingAngleRadians), Mathf.Sin(plan.LandingAngleRadians)) * num;
		}

		public static Vector2 ResolveRouteDirection(PlaneFlybyPackagePlan plan)
		{
			return new Vector2(Mathf.Cos(plan.RouteAngleRadians), Mathf.Sin(plan.RouteAngleRadians)).normalized;
		}

		public static BuriedFindType ResolveFindType(PlaneFlybyPayloadKind payload, out int variantStage)
		{
			variantStage = ((payload == PlaneFlybyPayloadKind.PigPlush) ? 32 : 0);
			return payload switch
			{
				PlaneFlybyPayloadKind.BeeNest => BuriedFindType.BeeNest, 
				PlaneFlybyPayloadKind.WrappedPackage => BuriedFindType.WrappedPackage, 
				PlaneFlybyPayloadKind.GardenGnome => BuriedFindType.GardenGnome, 
				PlaneFlybyPayloadKind.BowlingBall => BuriedFindType.BowlingBall, 
				PlaneFlybyPayloadKind.Plunger => BuriedFindType.Plunger, 
				PlaneFlybyPayloadKind.Nail => BuriedFindType.Nail, 
				PlaneFlybyPayloadKind.PigPlush => BuriedFindType.WrappedPackage, 
				_ => BuriedFindType.WrappedPackage, 
			};
		}

		private static float Unit(uint value)
		{
			return (float)value / 4.2949673E+09f;
		}

		private static uint Mix(uint value)
		{
			value ^= value >> 16;
			value *= 2146121005;
			value ^= value >> 15;
			value *= 2221713035u;
			value ^= value >> 16;
			return value;
		}
	}
}
