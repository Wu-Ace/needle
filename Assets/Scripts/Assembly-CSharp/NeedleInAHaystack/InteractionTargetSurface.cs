using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class InteractionTargetSurface
	{
		internal static bool Ignore(Collider collider, HandheldItem item, ulong actorClientId = ulong.MaxValue)
		{
			if (item is HayPiecePickup hayPiecePickup && (!hayPiecePickup.CanTargetForHandPickup || hayPiecePickup.IsRegrabBlockedFor(actorClientId)))
			{
				return true;
			}
			if (collider.isTrigger)
			{
				if (!(collider.GetComponent<HayBalerDepositZone>() != null))
				{
					if (item is HayInventoryWorldItem { Tool: HayTool.Shredder } hayInventoryWorldItem)
					{
						return hayInventoryWorldItem.ToolActive;
					}
					return false;
				}
				return true;
			}
			return false;
		}
	}
}
