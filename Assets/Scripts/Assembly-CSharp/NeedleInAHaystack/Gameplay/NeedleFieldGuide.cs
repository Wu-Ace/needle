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

		private static Album LoadAlbum()
		{
			string json = RecoveryIsolation.PlayerRelease
				? RecoveryPrefs.GetString(SaveKey, "{}")
				: PlayerPrefs.GetString(SaveKey, "{}");
			return JsonUtility.FromJson<Album>(json) ?? new Album();
		}
		internal int LatestType { get; private set; } = -1;
        internal int Count => album.types.Count;
		internal bool Contains(int type) => album.types.Contains(type);

		internal NeedleFieldGuide()
		{
			album.types ??= new List<int>();
			album.finds ??= new List<string>();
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
            if (album.types.Count >= total) return -1;
			int type = preferred;
			if (type < 0 || type >= total || album.types.Contains(type))
			{
				int start = (int)((uint)(seed ^ logical ^ generation) % (uint)total);
				type = start;
				while (album.types.Contains(type)) type = (type + 1) % total;
			}
			return type;
		}

		internal void Record(int seed, int generation, bool freePlay, int logical, int type)
		{
			if(type < 0 || type >= NeedleTypeCatalog.Count) return;
			LatestType = type;
			string id = seed + "/" + generation + "/" + freePlay + "/" + logical;
			if(album.finds.Contains(id) || album.types.Contains(type)) return;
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

