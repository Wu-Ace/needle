using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class RagdollImpactDamagePolicy
	{
		internal static int ResolveDamage(float normalSpeed, float impulse, float minimumNormalSpeed, float fullDamageNormalSpeed, float minimumImpulse, int minimumDamage, int maximumDamage, float damageCurve)
		{
			if (!float.IsFinite(normalSpeed) || !float.IsFinite(impulse) || normalSpeed < Mathf.Max(0f, minimumNormalSpeed) || impulse < Mathf.Max(0f, minimumImpulse) || maximumDamage <= 0)
			{
				return 0;
			}
			int num = Mathf.Clamp(minimumDamage, 1, maximumDamage);
			float num2 = Mathf.Max(0.01f, fullDamageNormalSpeed - minimumNormalSpeed);
			float f = Mathf.Clamp01((normalSpeed - minimumNormalSpeed) / num2);
			f = Mathf.Pow(f, Mathf.Max(1f, damageCurve));
			return Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(num, maximumDamage, f)), 1, maximumDamage);
		}
	}
}
