using UnityEngine;

namespace NeedleInAHaystack
{
	public static class SnakeDamageRules
	{
		public const byte MaximumHealth = 20;

		public const byte RockDamage = 5;

		public const byte GenericDamage = 1;

		public static byte ResolveDamage(ThrownDamageKind kind)
		{
			if (kind != ThrownDamageKind.Rock)
			{
				return 1;
			}
			return 5;
		}

		public static byte Apply(byte currentHealth, ThrownDamageKind kind)
		{
			return (byte)Mathf.Clamp(currentHealth - ResolveDamage(kind), 0, MaximumHealth);
		}
	}
}
