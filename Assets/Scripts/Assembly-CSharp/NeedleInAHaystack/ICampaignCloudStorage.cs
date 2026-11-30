using System.Threading.Tasks;

namespace NeedleInAHaystack
{
	public interface ICampaignCloudStorage
	{
		bool Available { get; }

		byte[] Read();

		Task<bool> WriteAsync(byte[] bytes);

		bool WriteOnShutdown(byte[] bytes);
	}
}
