using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class FirstNeedleAudio
	{
		internal const string AngelLoopResource = "Audio/Needle/AngelLoop";

		internal const string EquipStingResource = "Audio/Needle/FirstNeedleEquip";

		private const string PickedUpKey = "NeedleFirstNeedlePickedUp";

		private const string EquippedKey = "NeedleFirstNeedleEquipped";

		private static int pickedUp = -1;

		private static int equipped = -1;

		private static AudioClip angelLoop;

		private static AudioClip equipSting;

		internal static bool HasPickedUpNeedle
		{
			get
			{
				if (pickedUp < 0)
				{
					pickedUp = global::RecoveryPrefs.GetInt("NeedleFirstNeedlePickedUp", 0);
				}
				return pickedUp == 1;
			}
		}

		private static bool HasEquippedNeedle
		{
			get
			{
				if (equipped < 0)
				{
					equipped = global::RecoveryPrefs.GetInt("NeedleFirstNeedleEquipped", 0);
				}
				return equipped == 1;
			}
		}

		internal static AudioClip AngelLoop
		{
			get
			{
				if (!(angelLoop != null))
				{
					return angelLoop = Resources.Load<AudioClip>("Audio/Needle/AngelLoop");
				}
				return angelLoop;
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			pickedUp = (equipped = -1);
			angelLoop = (equipSting = null);
		}

		internal static void NotePickedUp()
		{
			if (!HasPickedUpNeedle)
			{
				pickedUp = 1;
				global::RecoveryPrefs.SetInt("NeedleFirstNeedlePickedUp", 1);
				global::RecoveryPrefs.Save();
			}
		}

		internal static void NoteEquipped()
		{
			NotePickedUp();
			if (!HasEquippedNeedle)
			{
				equipped = 1;
				global::RecoveryPrefs.SetInt("NeedleFirstNeedleEquipped", 1);
				global::RecoveryPrefs.Save();
				if (equipSting == null)
				{
					equipSting = Resources.Load<AudioClip>("Audio/Needle/FirstNeedleEquip");
				}
				if (equipSting != null)
				{
					AuthoredClipSfx.PlayLocal(equipSting, 0.9f);
				}
			}
		}
	}
}
