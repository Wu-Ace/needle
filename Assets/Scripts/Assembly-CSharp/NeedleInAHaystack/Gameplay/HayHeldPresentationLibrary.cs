using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[CreateAssetMenu(fileName = "HeldItemPoseLibrary", menuName = "Needle in a Haystack/Held Item Pose Library")]
	public sealed class HayHeldPresentationLibrary : ScriptableObject
	{
		[SerializeField]
		private List<HayHeldPresentationEntry> entries = new List<HayHeldPresentationEntry>();

		public IReadOnlyList<HayHeldPresentationEntry> Entries => entries;

		public static HayHeldItemKind PoseKind(HayHeldItemKind item)
		{
			return item switch
			{
				HayHeldItemKind.Goose => HayHeldItemKind.Duck, 
				HayHeldItemKind.PileNeedle => HayHeldItemKind.Needle, 
				HayHeldItemKind.HayPiece => HayHeldItemKind.LooseHay, 
				_ => item, 
			};
		}

		public bool TryGet(HayHeldItemKind item, out HayHeldPresentationProfile profile)
		{
			HayHeldPresentationEntry hayHeldPresentationEntry = Find(item);
			if (hayHeldPresentationEntry == null)
			{
				profile = default;
				return false;
			}
			profile = hayHeldPresentationEntry.ToProfile();
			return true;
		}

		public HayHeldPresentationEntry GetOrCreate(HayHeldItemKind item)
		{
			item = PoseKind(item);
			HayHeldPresentationEntry hayHeldPresentationEntry = Find(item);
			if (hayHeldPresentationEntry != null)
			{
				return hayHeldPresentationEntry;
			}
			HayHeldPresentationEntry hayHeldPresentationEntry2 = new HayHeldPresentationEntry
			{
				item = item
			};
			hayHeldPresentationEntry2.CopyFrom(((item == HayHeldItemKind.HayCluster || item == HayHeldItemKind.HayCube) && TryGet(HayHeldItemKind.LooseHay, out var profile)) ? profile : HayHeldPresentationProfiles.BuiltInForKind(item));
			entries.Add(hayHeldPresentationEntry2);
			return hayHeldPresentationEntry2;
		}

		public void ResetItem(HayHeldItemKind item)
		{
			GetOrCreate(item).CopyFrom(HayHeldPresentationProfiles.BuiltInForKind(item));
		}

		public void ResetItemView(HayHeldItemKind item, bool firstPerson)
		{
			GetOrCreate(item).CopyViewFrom(HayHeldPresentationProfiles.BuiltInForKind(item), firstPerson);
		}

		public void ResetAllToBuiltIns()
		{
			entries.Clear();
			Array values = Enum.GetValues(typeof(HayHeldItemKind));
			for (int i = 0; i < values.Length; i++)
			{
				HayHeldItemKind item = (HayHeldItemKind)values.GetValue(i);
				GetOrCreate(item);
			}
		}

		private HayHeldPresentationEntry Find(HayHeldItemKind item)
		{
			item = PoseKind(item);
			for (int i = 0; i < entries.Count; i++)
			{
				HayHeldPresentationEntry hayHeldPresentationEntry = entries[i];
				if (hayHeldPresentationEntry != null && hayHeldPresentationEntry.item == item)
				{
					return hayHeldPresentationEntry;
				}
			}
			return null;
		}

		private void OnValidate()
		{
			HashSet<HayHeldItemKind> hashSet = new HashSet<HayHeldItemKind>();
			for (int num = entries.Count - 1; num >= 0; num--)
			{
				HayHeldPresentationEntry hayHeldPresentationEntry = entries[num];
				if (hayHeldPresentationEntry == null || !hashSet.Add(hayHeldPresentationEntry.item))
				{
					entries.RemoveAt(num);
				}
				else
				{
					hayHeldPresentationEntry.firstPersonScale = Mathf.Max(0.01f, hayHeldPresentationEntry.firstPersonScale);
					hayHeldPresentationEntry.thirdPersonScale = Mathf.Max(0.01f, hayHeldPresentationEntry.thirdPersonScale);
					hayHeldPresentationEntry.NormalizeAddedFields();
				}
			}
			HayHeldPresentationProfiles.ReloadOverrides();
		}
	}
}
