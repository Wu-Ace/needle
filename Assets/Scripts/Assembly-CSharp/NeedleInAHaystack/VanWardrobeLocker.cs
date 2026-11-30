using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class VanWardrobeLocker : MonoBehaviour
	{
		[SerializeField]
		[Min(0.5f)]
		private float interactRange = 5f;

		private static readonly RaycastHit[] AimHits = new RaycastHit[16];

		private static readonly List<VanWardrobeLocker> All = new List<VanWardrobeLocker>();

		private static PhysicsPlayerController localUser;

		public static bool IsLocalOpen { get; private set; }

		public static event Action LocalOpenChanged;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStaticState()
		{
			All.Clear();
			IsLocalOpen = false;
			localUser = null;
			LocalOpenChanged = null;
		}

		private void Awake()
		{
            gameObject.SetActive(false); Destroy(gameObject);
		}

		private void OnDestroy()
		{
			All.Remove(this);
			CloseLocal();
		}

		private void Update()
		{
			if (IsLocalOpen && (localUser == null || !localUser.IsSpawned))
			{
				CloseLocal();
			}
		}

		public static void CloseLocal()
		{
			if (IsLocalOpen)
			{
				IsLocalOpen = false;
				if (localUser != null && localUser.IsOwner)
				{
					localUser.SetMenuInputMode(active: false);
				}
				localUser = null;
				LocalOpenChanged?.Invoke();
			}
		}

		public static bool TryHandleAimedLockerOwner(PhysicsPlayerController player)
		{
			if (FindAimedLockerOwner(player) == null)
			{
				return false;
			}
			return OpenLocal(player);
		}

		public static bool OpenLocal(PhysicsPlayerController player)
		{
            return false;
		}

		public static VanWardrobeLocker FindAimedLockerOwner(PhysicsPlayerController player)
		{
            return null;
		}
	}
}

