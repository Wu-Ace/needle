using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class CampfireRadioSpawner : MonoBehaviour
	{
		[SerializeField]
		private Transform spawnAnchor;

		[SerializeField]
		private GameObject editorPreview;

		[SerializeField]
		[Min(0.25f)]
		private float retryInterval = 1f;

		private NetworkObject spawnedRadio;

		private float nextEnsureAt;

		private bool warnedMissingPrefab;

		public Transform SpawnAnchor => spawnAnchor;

		private void Awake()
		{
			if (editorPreview != null)
			{
				editorPreview.SetActive(value: false);
			}
		}

		public void Configure(Transform configuredSpawnAnchor)
		{
			spawnAnchor = configuredSpawnAnchor;
		}

		private void OnValidate()
		{
			retryInterval = Mathf.Max(0.25f, retryInterval);
		}

		private void Update()
		{
			if ((spawnedRadio != null && spawnedRadio.IsSpawned) || Time.unscaledTime < nextEnsureAt)
			{
				return;
			}
			nextEnsureAt = Time.unscaledTime + retryInterval;
			NetworkManager singleton = NetworkManager.Singleton;
			if (spawnAnchor == null || singleton == null || !singleton.IsListening || !singleton.IsServer || singleton.NetworkConfig?.Prefabs == null)
			{
				return;
			}
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			if (activeServerDirector != null && activeServerDirector.HasTrackedRadioServer())
			{
				return;
			}
			GameObject gameObject = ResolveRegisteredRadioPrefab(singleton);
			if (gameObject == null)
			{
				if (!warnedMissingPrefab)
				{
					warnedMissingPrefab = true;
					Debug.LogWarning("[CampfireRadioSpawner] No registered RadioItem prefab is available.", this);
				}
				return;
			}
			spawnedRadio = RuntimeNetworkSpawner.SpawnServer(gameObject, spawnAnchor.position, spawnAnchor.rotation, (GameObject instance) =>
			{
				if (instance.TryGetComponent<RadioItem>(out var component))
				{
					component.PreparePowerServer(powered: true);
				}
			});
			if (spawnedRadio != null)
			{
				warnedMissingPrefab = false;
				NetworkPoseSnap.SnapIfPresent(spawnedRadio.gameObject);
			}
		}

		private static GameObject ResolveRegisteredRadioPrefab(NetworkManager manager)
		{
			foreach (NetworkPrefab prefab in manager.NetworkConfig.Prefabs.Prefabs)
			{
				GameObject gameObject = prefab?.Prefab;
				if (gameObject != null && gameObject.GetComponent<RadioItem>() != null)
				{
					return gameObject;
				}
			}
			return null;
		}
	}
}
