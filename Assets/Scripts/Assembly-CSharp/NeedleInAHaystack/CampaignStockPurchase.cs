using System;

namespace NeedleInAHaystack
{
	public readonly struct CampaignStockPurchase
	{
		public string StockId { get; }

		public int Count { get; }

		public int UnitPrice { get; }

		public CampaignStockPurchase(string stockId, int count, int unitPrice)
		{
			StockId = stockId?.Trim() ?? string.Empty;
			Count = Math.Max(0, count);
			UnitPrice = Math.Max(0, unitPrice);
		}
	}
}
