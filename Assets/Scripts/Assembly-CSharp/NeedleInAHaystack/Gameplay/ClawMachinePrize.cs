using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[Serializable]
	public sealed class ClawMachinePrize
	{
		public Rigidbody body;

		public Collider collider;

		public ClawPrizeRarity rarity;
	}
}
