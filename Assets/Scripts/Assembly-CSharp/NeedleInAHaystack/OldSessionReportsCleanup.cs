using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class OldSessionReportsCleanup
	{
		internal const string FolderName = "SessionReports";

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Run()
		{
			if (!Application.isEditor)
			{
				string folder = Path.Combine(global::RecoveryIsolation.PersistentDataPath, "SessionReports");
				Task.Run(() => Delete(folder));
			}
		}

		internal static bool Delete(string folder)
		{
			try
			{
				if (!Directory.Exists(folder))
				{
					return false;
				}
				Directory.Delete(folder, recursive: true);
				return true;
			}
			catch (IOException)
			{
				return false;
			}
			catch (UnauthorizedAccessException)
			{
				return false;
			}
		}
	}
}
