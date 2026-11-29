using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class GrassFootprintRegistry
	{
		private static readonly HashSet<Behaviour> ActiveMembers = new HashSet<Behaviour>();

		public static IReadOnlyCollection<Behaviour> Active => ActiveMembers;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			ActiveMembers.Clear();
		}

		public static void Register(Behaviour member)
		{
			if (member != null && member.isActiveAndEnabled)
			{
				ActiveMembers.Add(member);
			}
		}

		public static void Unregister(Behaviour member)
		{
			if (member != null)
			{
				ActiveMembers.Remove(member);
			}
		}
	}
}
