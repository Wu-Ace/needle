using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class RoyaleHarm
	{
		private struct Harm
		{
			public ulong Attacker;

			public double At;
		}

		public readonly struct Scope : IDisposable
		{
			private readonly bool owns;

			internal Scope(bool owns)
			{
				this.owns = owns;
			}

			public void Dispose()
			{
				if (owns)
				{
					depth = 0;
					current = ulong.MaxValue;
				}
			}
		}

		private static readonly Dictionary<ulong, Harm> Recent = new Dictionary<ulong, Harm>();

		private static ulong current = ulong.MaxValue;

		private static int depth;

		public static ulong Current
		{
			get
			{
				if (depth <= 0)
				{
					return ulong.MaxValue;
				}
				return current;
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			Recent.Clear();
			current = ulong.MaxValue;
			depth = 0;
		}

		public static Scope By(ulong attacker)
		{
			if (!RoyaleSession.IsActive || attacker == ulong.MaxValue || depth > 0)
			{
				return default;
			}
			current = attacker;
			depth = 1;
			return new Scope(owns: true);
		}

		public static void Note(ulong victim, ulong attacker, double now)
		{
			if (RoyaleSession.IsActive && attacker != ulong.MaxValue && victim != attacker)
			{
				Recent[victim] = new Harm
				{
					Attacker = attacker,
					At = now
				};
			}
		}

		public static bool TryGetLast(ulong victim, out ulong attacker, out double at)
		{
			if (Recent.TryGetValue(victim, out var value))
			{
				attacker = value.Attacker;
				at = value.At;
				return true;
			}
			attacker = ulong.MaxValue;
			at = 0.0;
			return false;
		}

		public static void Forget(ulong victim)
		{
			Recent.Remove(victim);
		}

		public static void Clear()
		{
			Recent.Clear();
		}
	}
}
