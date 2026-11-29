using UnityEngine;

namespace NeedleInAHaystack
{
	public readonly struct CampaignVanProductView
	{
		public string ProductId { get; }

		public string DisplayName { get; }

		public string Description { get; }

		public string ImageKey { get; }

		public VanProductDeliveryMode DeliveryMode { get; }

		public VanProductSizeClass SizeClass { get; }

		public int Price { get; }

		public int Available { get; }

		public int OwnedUnclaimed { get; }

		public int CartQuantity { get; }

		public int CartLineTotal { get; }

		public bool PersistentUnlock { get; }

		public bool AlreadyOwned { get; }

		public bool CanAfford { get; }

		public CampaignVanProductView(string productId, string displayName, string description, string imageKey, VanProductDeliveryMode deliveryMode, VanProductSizeClass sizeClass, int price, int available, int ownedUnclaimed, int cartQuantity, bool persistentUnlock, bool alreadyOwned, bool canAfford)
		{
			ProductId = productId;
			DisplayName = displayName;
			Description = description ?? string.Empty;
			ImageKey = (string.IsNullOrWhiteSpace(imageKey) ? "placeholder" : imageKey);
			DeliveryMode = deliveryMode;
			SizeClass = sizeClass;
			Price = price;
			Available = available;
			OwnedUnclaimed = Mathf.Max(0, ownedUnclaimed);
			CartQuantity = Mathf.Max(0, cartQuantity);
			int num = Mathf.Max(0, CartQuantity - OwnedUnclaimed);
			CartLineTotal = ((price > 0 && num > 0) ? ((int)Mathf.Min(2.1474836E+09f, (long)price * (long)num)) : 0);
			PersistentUnlock = persistentUnlock;
			AlreadyOwned = alreadyOwned;
			CanAfford = canAfford;
		}

		public CampaignVanProductView(string productId, string displayName, int price, int available, int ownedUnclaimed, bool persistentUnlock, bool alreadyOwned, bool canAfford)
			: this(productId, displayName, string.Empty, "placeholder", VanProductDeliveryMode.Automatic, VanProductSizeClass.Small, price, available, ownedUnclaimed, 0, persistentUnlock, alreadyOwned, canAfford)
		{
		}
	}
}
