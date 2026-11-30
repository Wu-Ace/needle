using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class PlayerSpawnPoint : MonoBehaviour
	{
		[SerializeField]
		[Min(0f)]
		private int index;

		public int Index => index;

		public void Configure(int spawnIndex)
		{
			index = Mathf.Max(0, spawnIndex);
		}

		public static bool TryGetPose(ulong clientId, out Pose pose)
		{
			return TryGetPose(clientId, default, out pose);
		}

		public static bool TryGetPose(ulong clientId, Scene scene, out Pose pose)
		{
			PlayerSpawnPoint[] array = UnityEngine.Object.FindObjectsByType<PlayerSpawnPoint>(FindObjectsSortMode.None);
			if (scene.IsValid())
			{
				array = Array.FindAll(array, (PlayerSpawnPoint point) => point.gameObject.scene == scene);
			}
			if (array.Length == 0)
			{
				pose = default;
				return false;
			}
			Array.Sort(array, (PlayerSpawnPoint left, PlayerSpawnPoint right) => left.index.CompareTo(right.index));
			NetworkManager singleton = NetworkManager.Singleton;
			IReadOnlyList<ulong> connectedClientIds = ((singleton != null && singleton.IsListening) ? singleton.ConnectedClientsIds : null);
			int num = ResolveSpawnSlot(clientId, connectedClientIds, array.Length);
			PlayerSpawnPoint playerSpawnPoint = array[num];
			if (playerSpawnPoint.gameObject.scene.name == "NeedleInAHaystack")
            {
                var director = Gameplay.HaystackDirector.ActiveLocalDirector ?? Gameplay.HaystackDirector.ActiveServerDirector;
                if (!director) director = UnityEngine.Object.FindFirstObjectByType<Gameplay.HaystackDirector>();
                if (director && director.gameObject.scene == playerSpawnPoint.gameObject.scene && director.DomeRadius > 1f)
                {
                    Vector3 center = director.DomeCenterWorld;
                    Vector3 point = center + Vector3.forward * (director.DomeRadius * 1.06f + 11f) + Vector3.right * (num * 1.4f);
                    foreach (var hit in Physics.RaycastAll(point + Vector3.up * 50f, Vector3.down, 100f, -1, QueryTriggerInteraction.Ignore))
                        if (hit.collider is TerrainCollider) { point.y = hit.point.y; break; }
                    pose = new Pose(point + Vector3.up * .12f, Quaternion.LookRotation(Vector3.ProjectOnPlane(center - point, Vector3.up)));
                    return true;
                }
            }
            pose = new Pose(playerSpawnPoint.transform.position, playerSpawnPoint.transform.rotation);
			return true;
		}

		public static int ResolveSpawnSlot(ulong clientId, IReadOnlyList<ulong> connectedClientIds, int spawnCount)
		{
			if (spawnCount <= 0)
			{
				throw new ArgumentOutOfRangeException("spawnCount");
			}
			if (connectedClientIds != null)
			{
				int num = 0;
				bool flag = false;
				for (int i = 0; i < connectedClientIds.Count; i++)
				{
					ulong num2 = connectedClientIds[i];
					if (num2 < clientId)
					{
						num++;
					}
					else if (num2 == clientId)
					{
						flag = true;
					}
				}
				if (flag)
				{
					return num % spawnCount;
				}
			}
			return (int)(clientId % (ulong)spawnCount);
		}
	}
}
