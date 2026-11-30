using System;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class AssetCredit
	{
		public string id;

		public string title;

		public string author;

		public string displayAuthor;

		public string authorUrl;

		public string sourceUrl;

		public string license;

		public string licenseUrl;

		public string notice;

		public bool adapted;
	}
}
