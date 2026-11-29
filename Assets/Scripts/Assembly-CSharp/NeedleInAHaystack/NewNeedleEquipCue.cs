using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class NewNeedleEquipCue
	{
		internal const string ClipName = "NewNeedleFirstEquipped";

		internal const float Volume = 0.8f;

		internal const string PrefsKey = "NeedleInAHaystack.SeenEquippedNeedles";

		internal const int MaximumRemembered = 512;

		private const char Separator = '|';

		private static readonly HashSet<string> seen = new HashSet<string>();

		private static readonly List<string> order = new List<string>();

		private static bool loaded;

		private static AudioClip[] bank;

		internal static AudioClip Clip => AuthoredClipSfx.Pick(bank ?? (bank = AuthoredClipSfx.Bank("Audio/Items", "NewNeedleFirstEquipped")));

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			seen.Clear();
			order.Clear();
			loaded = false;
			bank = null;
		}

		internal static string Identity(int layoutSeed, int generation, int logical)
		{
			return layoutSeed + ":" + generation + ":" + logical;
		}

		internal static bool RecordEquip(HashSet<string> known, List<string> history, string identity, int capacity)
		{
			if (known == null || history == null || string.IsNullOrEmpty(identity) || identity.IndexOf('|') >= 0 || !known.Add(identity))
			{
				return false;
			}
			history.Add(identity);
			int num = history.Count - Mathf.Max(1, capacity);
			for (int i = 0; i < num; i++)
			{
				known.Remove(history[i]);
			}
			if (num > 0)
			{
				history.RemoveRange(0, num);
			}
			return true;
		}

		internal static string Serialize(List<string> history)
		{
			return string.Join('|'.ToString(), history);
		}

		internal static void Parse(string stored, HashSet<string> known, List<string> history)
		{
			if (!string.IsNullOrEmpty(stored))
			{
				string[] array = stored.Split('|');
				foreach (string identity in array)
				{
					RecordEquip(known, history, identity, 512);
				}
			}
		}

		internal static bool TryMarkFirstEquip(string identity)
		{
			if (!loaded)
			{
				loaded = true;
				try
				{
					Parse(global::RecoveryPrefs.GetString("NeedleInAHaystack.SeenEquippedNeedles", string.Empty), seen, order);
				}
				catch (Exception ex)
				{
					Debug.LogWarning("[Audio] Seen-needle list unreadable: " + ex.Message);
				}
			}
			if (!RecordEquip(seen, order, identity, 512))
			{
				return false;
			}
			try
			{
				global::RecoveryPrefs.SetString("NeedleInAHaystack.SeenEquippedNeedles", Serialize(order));
				global::RecoveryPrefs.Save();
			}
			catch (Exception ex2)
			{
				Debug.LogWarning("[Audio] Seen-needle list not saved: " + ex2.Message);
			}
			return true;
		}
	}
}
