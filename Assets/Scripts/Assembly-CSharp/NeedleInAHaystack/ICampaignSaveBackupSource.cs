using System;

namespace NeedleInAHaystack
{
	public interface ICampaignSaveBackupSource
	{
		string BackupFolder { get; }

		bool TryGetRestoredBackup(out string path, out DateTime utc);

		string BackupBeforeRewrite(string reason);
	}
}
