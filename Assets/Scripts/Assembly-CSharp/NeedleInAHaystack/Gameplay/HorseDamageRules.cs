using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class HorseDamageRules
	{
		internal const byte MaximumHealth = 40;

		internal const float MinimumImpactSpeed = 1.25f;

		internal const float FleeSeconds = 5.5f;

		internal const float DeathPresentationSeconds = 4.8f;

		internal const float DeathFadeSeconds = 1f;

		internal const float ToppleSeconds = 0.75f;

		internal const float RespawnRetrySeconds = 2f;

		internal static int ResolveThrownDamage(ThrownDamageKind kind)
		{
			return PigDamageRules.ResolveDamage(kind);
		}

		internal static byte Apply(byte health, int damage)
		{
			return (byte)Mathf.Clamp(health - Mathf.Max(0, damage), 0, 40);
		}

		internal static bool FleesWhenHurt(bool tamed, bool ridden)
		{
			return HorseTamingPolicy.MayRoam(tamed, ridden);
		}

		internal static float ResolveTopple01(float elapsedSeconds)
		{
			float num = Mathf.Clamp01(elapsedSeconds / 0.75f);
			return num * num;
		}
	}
}
