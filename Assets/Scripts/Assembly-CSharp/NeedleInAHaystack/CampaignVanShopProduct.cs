using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	[Serializable]
	public struct CampaignVanShopProduct
	{
		[SerializeField]
		private string productId;

		[SerializeField]
		private string displayName;

		[SerializeField]
		[TextArea]
		private string description;

		[SerializeField]
		private string imageKey;

		[SerializeField]
		[Min(0f)]
		private int price;

		[SerializeField]
		private bool persistentUnlock;

		[SerializeField]
		private VanProductDeliveryMode deliveryMode;

		[SerializeField]
		private VanProductSizeClass sizeClass;

		public string ProductId => productId;

		public string DisplayName
		{
			get
			{
				if (!string.IsNullOrWhiteSpace(displayName))
				{
					return displayName;
				}
				return productId;
			}
		}

		public string Description => description?.Trim() ?? string.Empty;

		public string ImageKey
		{
			get
			{
				if (!string.IsNullOrWhiteSpace(imageKey))
				{
					return imageKey.Trim();
				}
				return "placeholder";
			}
		}

		public int Price => Mathf.Max(0, price);

		public bool PersistentUnlock => persistentUnlock;

		public VanProductDeliveryMode DeliveryMode => deliveryMode;

		public VanProductSizeClass SizeClass => sizeClass;

		public CampaignVanShopProduct(string id, string name, int itemPrice, bool isPersistentUnlock = false)
		{
			productId = id?.Trim() ?? string.Empty;
			displayName = name?.Trim() ?? string.Empty;
			description = string.Empty;
			imageKey = "placeholder";
			price = Mathf.Max(0, itemPrice);
			persistentUnlock = isPersistentUnlock;
			deliveryMode = VanProductDeliveryMode.Automatic;
			sizeClass = VanProductSizeClass.Small;
		}

		public CampaignVanShopProduct(string id, string name, string productDescription, string productImageKey, int itemPrice, bool isPersistentUnlock, VanProductDeliveryMode productDeliveryMode, VanProductSizeClass productSizeClass)
		{
			productId = id?.Trim() ?? string.Empty;
			displayName = name?.Trim() ?? string.Empty;
			description = productDescription?.Trim() ?? string.Empty;
			imageKey = (string.IsNullOrWhiteSpace(productImageKey) ? "placeholder" : productImageKey.Trim());
			price = Mathf.Max(0, itemPrice);
			persistentUnlock = isPersistentUnlock;
			deliveryMode = productDeliveryMode;
			sizeClass = productSizeClass;
		}
	}
}
