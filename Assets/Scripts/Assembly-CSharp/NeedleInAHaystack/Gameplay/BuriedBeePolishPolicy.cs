using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class BuriedBeePolishPolicy
	{
		public const int MaximumScoutBees = 3;

		public const int MaximumSwarmBees = 18;

		public const float RevealStartScale = 0.85f;

		public static float ResolveRevealScale(float normalizedTime)
		{
			float num = Mathf.Clamp01(normalizedTime);
			float t = 1f - Mathf.Pow(1f - num, 3f);
			return Mathf.LerpUnclamped(0.85f, 1f, t);
		}

		public static float ResolveWarningClarity(float surroundingDensity01, float proximity01)
		{
			return Mathf.Clamp01((1f - Mathf.Clamp01(surroundingDensity01)) * 0.78f + Mathf.Clamp01(proximity01) * 0.22f);
		}

		public static int ResolveScoutCount(float clarity01)
		{
			if (clarity01 >= 0.72f)
			{
				return 3;
			}
			if (!(clarity01 >= 0.48f))
			{
				return 0;
			}
			return 2;
		}

		public static int ResolveReducedScoutCount(float clarity01, bool reducedParticles)
		{
			int num = ResolveScoutCount(clarity01);
			if (!reducedParticles)
			{
				return num;
			}
			return Mathf.CeilToInt((float)num * 0.5f);
		}

		public static int ResolveSwarmParticleCap(int authoredMaximum)
		{
			return Mathf.Clamp(authoredMaximum, 1, 18);
		}

		public static int ResolveReducedSwarmParticleCap(int authoredMaximum, bool reducedParticles)
		{
			int num = ResolveSwarmParticleCap(authoredMaximum);
			if (!reducedParticles)
			{
				return num;
			}
			return Mathf.Max(1, Mathf.CeilToInt((float)num * 0.5f));
		}

		public static float ResolveHitEdgeOpacity(float elapsedSeconds, float lifetimeSeconds)
		{
			float num = Mathf.Max(0.01f, lifetimeSeconds);
			float num2 = Mathf.Clamp01(elapsedSeconds / num);
			float num3 = Mathf.Clamp01(num2 / 0.12f);
			float num4 = 1f - Mathf.Clamp01((num2 - 0.24f) / 0.76f);
			return Mathf.Clamp01(num3 * num4);
		}
	}
}
