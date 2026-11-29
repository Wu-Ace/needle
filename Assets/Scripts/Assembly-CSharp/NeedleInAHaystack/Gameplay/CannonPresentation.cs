using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class CannonPresentation : MonoBehaviour
	{
		public static readonly List<CannonPresentation> Active = new List<CannonPresentation>();

		private Transform barrelPivot;

		private Collider[] payloadColliders;

		private bool[] colliderStates;

		private NetworkObject payload;

		private readonly List<(Collider player, Collider cannon, bool ignored)> seatedCollisionPairs = new List<(Collider, Collider, bool)>();

		public double NextFireAt;

		public HayInventoryWorldItem Item { get; private set; }

		public void Configure(HayInventoryWorldItem item)
		{
			Item = item;
			if (GetComponent<CannonOccupantVisual>() == null)
			{
				base.gameObject.AddComponent<CannonOccupantVisual>();
			}
			GameObject gameObject = new GameObject("Cannon elevation pivot");
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			gameObject.transform.position = CannonPolicy.Pivot(item.transform);
			barrelPivot = gameObject.transform;
			Transform[] componentsInChildren = GetComponentsInChildren<Transform>(includeInactive: true);
			foreach (Transform transform in componentsInChildren)
			{
				if (transform.name == "Player Cannon Barrel")
				{
					transform.SetParent(barrelPivot, worldPositionStays: true);
				}
			}
			MeshFilter[] componentsInChildren2 = GetComponentsInChildren<MeshFilter>(includeInactive: true);
			foreach (MeshFilter meshFilter in componentsInChildren2)
			{
				if (meshFilter.sharedMesh != null && meshFilter.GetComponent<Collider>() == null)
				{
					meshFilter.gameObject.AddComponent<MeshCollider>().sharedMesh = meshFilter.sharedMesh;
				}
			}
		}

		private void OnEnable()
		{
			if (!Active.Contains(this))
			{
				Active.Add(this);
			}
		}

		private void OnDisable()
		{
			Active.Remove(this);
			RestorePayload();
			if (Item != null && Item.IsSpawned && Item.IsServer && Item.NetworkManager != null && !Item.NetworkManager.ShutdownInProgress)
			{
				HaystackDirector.ActiveServerDirector?.ReleaseCannonServer(Item, fire: false);
			}
		}

		private void LateUpdate()
		{
			if (Item == null || !Item.IsSpawned)
			{
				return;
			}
			if (barrelPivot != null)
			{
				barrelPivot.localRotation = Quaternion.Euler(0f - CannonPolicy.Pitch(Item.MachineState), 0f, 0f);
			}
			AutomationFlightState automation = Item.Automation;
			NetworkObject value = null;
			if (automation.Phase != 0 && Item.NetworkManager != null && Item.NetworkManager.SpawnManager != null && !Item.NetworkManager.ShutdownInProgress)
			{
				Item.NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(automation.CargoNetworkId, out value);
			}
			if (value != null && value.GetComponent<CannonLaunchClearance>() != null)
			{
				value = null;
			}
			if (value != null && automation.Phase == 1 && value.TryGetComponent<PhysicsPlayerController>(out var component) && component.IsOwner)
			{
				component.GetComponent<TwoHandGrabController>()?.ShowInteractionFeedback(GameLocalization.Text("E  Fire cannon    G  Exit"), 0.12f);
			}
			if (value == payload)
			{
				return;
			}
			RestorePayload();
			payload = value;
			if (payload == null)
			{
				return;
			}
			if (automation.Phase == 2)
			{
				payloadColliders = payload.GetComponentsInChildren<Collider>(includeInactive: true);
				colliderStates = new bool[payloadColliders.Length];
				for (int i = 0; i < payloadColliders.Length; i++)
				{
					colliderStates[i] = payloadColliders[i].enabled;
					payloadColliders[i].enabled = false;
				}
			}
			else
			{
				IgnorePlayerCollision();
			}
		}

		private void FixedUpdate()
		{
			if (Item != null && Item.IsSpawned && Item.IsServer)
			{
				HaystackDirector.ActiveServerDirector?.TickCannonServer(Item);
				HaystackDirector.ActiveServerDirector?.TickCannonSupportServer(Item);
			}
		}

		private void IgnorePlayerCollision()
		{
			if (payload == null || Item == null)
			{
				return;
			}
			Collider[] componentsInChildren = payload.GetComponentsInChildren<Collider>(includeInactive: true);
			foreach (Collider collider in componentsInChildren)
			{
				Collider[] componentsInChildren2 = Item.GetComponentsInChildren<Collider>(includeInactive: true);
				foreach (Collider collider2 in componentsInChildren2)
				{
					if (collider != null && collider2 != null)
					{
						seatedCollisionPairs.Add((collider, collider2, Physics.GetIgnoreCollision(collider, collider2)));
						Physics.IgnoreCollision(collider, collider2, ignore: true);
					}
				}
			}
		}

		internal void RestorePayload()
		{
			if (payloadColliders != null)
			{
				for (int i = 0; i < payloadColliders.Length; i++)
				{
					if (payloadColliders[i] != null)
					{
						payloadColliders[i].enabled = colliderStates[i];
					}
				}
			}
			foreach (var seatedCollisionPair in seatedCollisionPairs)
			{
				if (seatedCollisionPair.player != null && seatedCollisionPair.cannon != null)
				{
					Physics.IgnoreCollision(seatedCollisionPair.player, seatedCollisionPair.cannon, seatedCollisionPair.ignored);
				}
			}
			seatedCollisionPairs.Clear();
			payloadColliders = null;
			colliderStates = null;
			payload = null;
		}
	}
}
