namespace NeedleInAHaystack
{
	public interface ICampaignSaveStore
	{
		CampaignSaveData Load();

		void Save(CampaignSaveData data);

		void Delete();
	}
}
