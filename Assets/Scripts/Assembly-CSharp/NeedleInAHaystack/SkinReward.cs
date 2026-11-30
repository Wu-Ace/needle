using System;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class SkinReward
	{
		public string receipt;

		public int target;

		public uint style;

		public bool IsValid
		{
			get
			{
				if (Guid.TryParseExact(receipt, "N", out var _) && target >= 0 && target < 12 && style != 0 && SkinCatalog.IsValidStyle(style))
				{
					return MatchesDraw();
				}
				return false;
			}
		}

		private bool MatchesDraw()
		{
			SkinReward skinReward = SkinCatalog.Generate(receipt, SkinCatalog.Rarity(style));
			if (skinReward.target == target)
			{
				return skinReward.style == style;
			}
			return false;
		}
	}
}
