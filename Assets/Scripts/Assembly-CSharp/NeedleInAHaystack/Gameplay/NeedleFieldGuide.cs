using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class NeedleFieldGuide
	{
		[Serializable]
		private sealed class Album
		{
			public List<int> types = new List<int>();
			public List<string> finds = new List<string>();
		}

		private const string SaveKey = "Recovery.NeedleFieldGuide.v1";
		private readonly Album album = LoadAlbum();

		private readonly Dictionary<int, int> quantities = new Dictionary<int, int>();

		private static Album LoadAlbum()
		{
			string json = RecoveryIsolation.PlayerRelease
				? RecoveryPrefs.GetString(SaveKey, "{}")
				: PlayerPrefs.GetString(SaveKey, "{}");
			return JsonUtility.FromJson<Album>(json) ?? new Album();
		}
		internal int LatestType { get; private set; } = -1;
        internal int Count => quantities.Count;
		internal bool Contains(int type) => quantities.ContainsKey(type);
		internal int Quantity(int type) => quantities.TryGetValue(type, out int count) ? count : 0;

		internal NeedleFieldGuide()
		{
			album.types ??= new List<int>();
			album.finds ??= new List<string>();
			foreach (int type in album.types) quantities[type] = Quantity(type) + 1;
		}

        internal int FindRecordedType(int seed, int generation, bool freePlay, int logical)
        {
            int index = album.finds.IndexOf(seed + "/" + generation + "/" + freePlay + "/" + logical);
            return index >= 0 && index < album.types.Count ? album.types[index] : -1;
        }
		internal int SelectType(int seed, int generation, bool freePlay, int logical, int preferred)
		{
			int total = NeedleTypeCatalog.Count;
            int existing = FindRecordedType(seed, generation, freePlay, logical);
            if (existing >= 0 && existing < total) return existing;
            if (Count >= total) return -1;
			int type = preferred;
			if (type < 0 || type >= total || album.types.Contains(type))
			{
				int start = (int)((uint)(seed ^ logical ^ generation) % (uint)total);
				type = start;
				while (album.types.Contains(type)) type = (type + 1) % total;
			}
			return type;
		}

        internal int ChooseFarmType(int seed, int generation, int slot, int slots, out bool isNew)
        {
            string prefix = seed + "/" + generation + "/False/";
            int recorded = album.finds.IndexOf(prefix + (int.MaxValue - slot));
            if (recorded >= 0)
            {
                int saved = album.types[recorded];
                isNew = album.types.IndexOf(saved) == recorded;
                return saved;
            }

            bool firstRound = album.finds.Count == 0 || album.finds[0] == prefix + int.MaxValue;
            var random = new System.Random(unchecked(seed * 397 ^ generation));
            int quota = firstRound ? slots : random.Next(1, Math.Min(7, slots) + 1);
            // Shuffle new finds across pickup positions reproducibly after a reload.
            bool newSlot = false;
            for (int i = 0; i <= slot; i++)
            {
                newSlot = random.Next(slots - i) < quota;
                if (newSlot) quota--;
            }
            isNew = Count < NeedleTypeCatalog.Count && (newSlot || Count == 0);
            var pool = new List<int>();
            for (int type = 0; type < NeedleTypeCatalog.Count; type++)
                if (Contains(type) != isNew) pool.Add(type);
            return pool[random.Next(pool.Count)];
        }

		internal void Record(int seed, int generation, bool freePlay, int logical, int type)
		{
			if(type < 0 || type >= NeedleTypeCatalog.Count) return;
			LatestType = type;
			string id = seed + "/" + generation + "/" + freePlay + "/" + logical;
			if(album.finds.Contains(id)) return;
            quantities[type] = Quantity(type) + 1;
            album.types.Add(type);
			album.finds.Add(id);
			string json = JsonUtility.ToJson(album);
			if (RecoveryIsolation.PlayerRelease)
			{
				RecoveryPrefs.SetString(SaveKey, json);
				RecoveryPrefs.Save();
			}
			else
			{
				PlayerPrefs.SetString(SaveKey, json);
				PlayerPrefs.Save();
			}
		}
	}
}

