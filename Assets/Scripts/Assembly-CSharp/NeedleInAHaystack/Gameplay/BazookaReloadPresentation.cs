using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class BazookaReloadPresentation : MonoBehaviour
	{
		public const float ReloadSeconds = 2f;

		private static readonly Dictionary<ulong, double> ReadyAt = new Dictionary<ulong, double>();

		private Transform rocket;

		private ulong clientId;

		private bool bound;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetSession()
		{
			ReadyAt.Clear();
		}

		public static void RecordShot(ulong id, double readyAt)
		{
			ReadyAt[id] = readyAt;
		}

		public void Bind(ulong id)
		{
			clientId = id;
			bound = true;
		}

		private void Awake()
		{
			Transform[] componentsInChildren = GetComponentsInChildren<Transform>(includeInactive: true);
			foreach (Transform transform in componentsInChildren)
			{
				if (transform.name == "Loaded rocket")
				{
					rocket = transform;
					break;
				}
			}
		}

		private void LateUpdate()
		{
			if (rocket == null || !bound)
			{
				return;
			}
			NetworkManager singleton = NetworkManager.Singleton;
			double num = ((singleton != null && singleton.IsListening) ? singleton.ServerTime.Time : Time.unscaledTimeAsDouble);
			int num2;
			if (ReadyAt.TryGetValue(clientId, out var value))
			{
				num2 = ((num >= value) ? 1 : 0);
				if (num2 == 0)
				{
					goto IL_0077;
				}
			}
			else
			{
				num2 = 1;
			}
			ReadyAt.Remove(clientId);
			goto IL_0077;
			IL_0077:
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			bool flag = num2 != 0 && (activeLocalDirector == null || !activeLocalDirector.IsSpawned || activeLocalDirector.LauncherHasAmmo(clientId));
			if (rocket.gameObject.activeSelf != flag)
			{
				rocket.gameObject.SetActive(flag);
			}
		}
	}
}
