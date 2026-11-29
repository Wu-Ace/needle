using System;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class CampaignPurchasedStockSaveData
	{
		public string stockId = string.Empty;

		public int count;

		internal CampaignPurchasedStockSaveData CloneManaged()
		{
			return (CampaignPurchasedStockSaveData)MemberwiseClone();
		}
	}
}
