using UnityEngine;
using UnityEngine.Localization.Tables;

namespace NeedleInAHaystack
{
	public sealed class GameLocalizationLanguage : ScriptableObject
	{
		public const string ResourceFolder = "Localization/Languages/";

		public string code;

		public StringTable table;
	}
}
