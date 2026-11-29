using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class SkinInventoryDocument
	{
		public int version = 1;

		public string account;

		public List<SkinReward> rewards = new List<SkinReward>();

		public List<SkinSelection> selections = new List<SkinSelection>();

		public SkinLoadout Loadout
		{
			get
			{
				SkinLoadout result = default;
				foreach (SkinSelection selection in selections)
				{
					SkinReward skinReward = rewards.Find((SkinReward r) => r.receipt == selection.receipt);
					if (skinReward != null)
					{
						result.Set((SkinTarget)selection.target, skinReward.style);
					}
				}
				return result;
			}
		}

		public bool Validate(string expectedAccount)
		{
			if (version != 1 || account != expectedAccount || rewards == null || selections == null || rewards.Count > 20000 || selections.Count > 12)
			{
				return false;
			}
			HashSet<string> hashSet = new HashSet<string>(StringComparer.Ordinal);
			foreach (SkinReward reward in rewards)
			{
				if (reward == null || !reward.IsValid || !hashSet.Add(reward.receipt))
				{
					return false;
				}
			}
			HashSet<int> hashSet2 = new HashSet<int>();
			foreach (SkinSelection selection in selections)
			{
				if (selection == null || selection.target < 0 || selection.target >= 12 || selection.changedAt < 0 || !hashSet2.Add(selection.target) || (!string.IsNullOrEmpty(selection.receipt) && !rewards.Any((SkinReward r) => r.receipt == selection.receipt)))
				{
					return false;
				}
			}
			return true;
		}

		public SkinInventoryDocument Copy()
		{
			return JsonUtility.FromJson<SkinInventoryDocument>(JsonUtility.ToJson(this));
		}

		public static SkinInventoryDocument Merge(SkinInventoryDocument a, SkinInventoryDocument b)
		{
			if (a == null || b == null || !a.Validate(a.account) || !b.Validate(a.account))
			{
				throw new ArgumentException("Incompatible skin inventories.");
			}
			SkinInventoryDocument skinInventoryDocument = a.Copy();
			foreach (SkinReward reward in b.rewards)
			{
				SkinReward skinReward = skinInventoryDocument.rewards.Find((SkinReward r) => r.receipt == reward.receipt);
				if (skinReward != null && (skinReward.style != reward.style || skinReward.target != reward.target))
				{
					throw new ArgumentException("Conflicting skin receipt.");
				}
				if (skinReward == null)
				{
					skinInventoryDocument.rewards.Add(reward);
				}
			}
			foreach (SkinSelection selection in b.selections)
			{
				SkinSelection skinSelection = skinInventoryDocument.selections.Find((SkinSelection s) => s.target == selection.target);
				if (skinSelection == null)
				{
					skinInventoryDocument.selections.Add(selection);
				}
				else if (selection.changedAt > skinSelection.changedAt || (selection.changedAt == skinSelection.changedAt && string.CompareOrdinal(selection.receipt, skinSelection.receipt) > 0))
				{
					skinSelection.receipt = selection.receipt;
					skinSelection.changedAt = selection.changedAt;
				}
			}
			skinInventoryDocument.rewards.Sort((SkinReward x, SkinReward y) => string.CompareOrdinal(x.receipt, y.receipt));
			skinInventoryDocument.selections.Sort((SkinSelection x, SkinSelection y) => x.target.CompareTo(y.target));
			return skinInventoryDocument;
		}

		public static void SaveAtomic(string path, SkinInventoryDocument document)
		{
			if (!document.Validate(document.account))
			{
				throw new InvalidDataException("Invalid skin inventory.");
			}
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			string text = path + ".tmp";
			using (FileStream fileStream = new FileStream(text, FileMode.Create, FileAccess.Write, FileShare.None))
			{
				byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(document));
				fileStream.Write(bytes, 0, bytes.Length);
				fileStream.Flush(flushToDisk: true);
			}
			if (File.Exists(path))
			{
				File.Replace(text, path, path + ".bak");
			}
			else
			{
				File.Move(text, path);
			}
		}
	}
}
