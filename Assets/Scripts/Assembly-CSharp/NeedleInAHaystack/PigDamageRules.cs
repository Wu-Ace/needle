using UnityEngine;

namespace NeedleInAHaystack
{
	public static class PigDamageRules
	{
		public const byte MaximumHealth = 20;

		public const byte RockDamage = 8;

		public const byte GenericDamage = 3;

		public static byte ResolveDamage(ThrownDamageKind kind)
		{
			if (kind != ThrownDamageKind.Rock)
			{
				return 3;
			}
			return 8;
		}

		public static byte Apply(byte currentHealth, ThrownDamageKind kind)
		{
			return (byte)Mathf.Clamp(currentHealth - ResolveDamage(kind), 0, 20);
		}
	}
}
