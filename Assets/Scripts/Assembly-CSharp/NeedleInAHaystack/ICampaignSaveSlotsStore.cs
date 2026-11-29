namespace NeedleInAHaystack
{
	public interface ICampaignSaveSlotsStore
	{
		CampaignSaveSlotsData Load();

		void Save(CampaignSaveSlotsData data);

		void Delete();
	}
}
