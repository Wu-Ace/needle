using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	[CreateAssetMenu(fileName = "GameplayPrefabCatalog", menuName = "Needle in a Haystack/Gameplay Prefab Catalog")]
	public sealed class GameplayPrefabCatalog : ScriptableObject
	{
		[Serializable]
		public struct ItemEntry
		{
			[SerializeField]
			private string id;

			[SerializeField]
			private string displayName;

			[SerializeField]
			private GameObject prefab;

			public string Id => id;

			public string DisplayName => displayName;

			public GameObject Prefab => prefab;

			public ItemEntry(string id, string displayName, GameObject prefab)
			{
				this.id = id ?? string.Empty;
				this.displayName = displayName ?? string.Empty;
				this.prefab = prefab;
			}
		}

		[Header("Vehicles and delivery")]
		[SerializeField]
		private GameObject crewVanPrefab;

		[SerializeField]
		private GameObject constructionCranePrefab;

		[SerializeField]
		private GameObject supplyPlanePrefab;

		[Header("Tower difficulty variants")]
		[SerializeField]
		private GameObject[] towerPrefabs = Array.Empty<GameObject>();

		[Header("Purchasable furniture, crates and tools")]
		[SerializeField]
		private ItemEntry[] itemPrefabs = Array.Empty<ItemEntry>();

		public GameObject CrewVanPrefab => crewVanPrefab;

		public GameObject ConstructionCranePrefab => constructionCranePrefab;

		public GameObject SupplyPlanePrefab => supplyPlanePrefab;

		public IReadOnlyList<GameObject> TowerPrefabs => towerPrefabs;

		public IReadOnlyList<ItemEntry> ItemPrefabs => itemPrefabs;

		public bool TryGetItem(string id, out GameObject prefab)
		{
			for (int i = 0; i < itemPrefabs.Length; i++)
			{
				if (string.Equals(itemPrefabs[i].Id, id, StringComparison.Ordinal))
				{
					prefab = itemPrefabs[i].Prefab;
					return prefab != null;
				}
			}
			prefab = null;
			return false;
		}

		public void Configure(GameObject crewVan, GameObject constructionCrane, GameObject supplyPlane, GameObject[] towers, ItemEntry[] items)
		{
			crewVanPrefab = crewVan;
			constructionCranePrefab = constructionCrane;
			supplyPlanePrefab = supplyPlane;
			towerPrefabs = towers ?? Array.Empty<GameObject>();
			itemPrefabs = items ?? Array.Empty<ItemEntry>();
		}
	}
}
