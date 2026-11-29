using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class AssetCreditCatalog
	{
		public string collectionUrl;

		public string verifiedUtc;

		public int collectionCount;

		public AssetCredit[] entries;

		public static AssetCreditCatalog Load()
		{
			return JsonUtility.FromJson<AssetCreditCatalog>(Resources.Load<TextAsset>("SketchfabCredits").text);
		}
	}
}
