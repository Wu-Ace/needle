using System;
using System.Collections.Generic;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class CampaignSaveSlotsData
	{
		public const int CurrentFormatVersion = 5;

		public const int SlotCount = 50;

		public int formatVersion = 5;

		public long transactionRevision;

		public int lastSkyPalette;
        public int selectedSlotIndex = -1;

		public List<CampaignSaveData> slots = new List<CampaignSaveData>();

		internal CampaignSaveSlotsData ShallowCopy()
		{
			return (CampaignSaveSlotsData)MemberwiseClone();
		}

		internal CampaignSaveSlotsData CloneManaged()
		{
			CampaignSaveSlotsData campaignSaveSlotsData = (CampaignSaveSlotsData)MemberwiseClone();
			campaignSaveSlotsData.slots = new List<CampaignSaveData>(slots?.Count ?? 0);
			if (slots != null)
			{
				for (int i = 0; i < slots.Count; i++)
				{
					campaignSaveSlotsData.slots.Add(slots[i]?.CloneManaged());
				}
			}
			return campaignSaveSlotsData;
		}
	}
}
