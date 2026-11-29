using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(Collider))]
	public sealed class HayBalerDepositZone : MonoBehaviour
	{
		[SerializeField]
		private HayBalerStationMarker station;

		private readonly Dictionary<int, float> acceptedPickupUntil = new Dictionary<int, float>(64);

		private readonly List<int> expiredPickupIds = new List<int>(32);

		private readonly Dictionary<int, (PigNpcItem pig, HayPiecePickup hay, HandheldItem item)> colliderKinds = new Dictionary<int, (PigNpcItem, HayPiecePickup, HandheldItem)>(128);

		private static readonly Collider[] RestingLoads = new Collider[64];

		private bool hadPower;

		private (PigNpcItem pig, HayPiecePickup hay, HandheldItem item) Classify(Collider other)
		{
			int instanceID = other.GetInstanceID();
			if (colliderKinds.TryGetValue(instanceID, out (PigNpcItem, HayPiecePickup, HandheldItem) value))
			{
				return value;
			}
			if (colliderKinds.Count > 512)
			{
				colliderKinds.Clear();
			}
			value = (other.GetComponentInParent<PigNpcItem>(), other.GetComponentInParent<HayPiecePickup>(), other.GetComponentInParent<HandheldItem>());
			colliderKinds[instanceID] = value;
			return value;
		}

		public void Configure(HayBalerStationMarker configuredStation)
		{
			station = configuredStation;
		}

		private void Reset()
		{
			Collider component = GetComponent<Collider>();
			if (component != null)
			{
				component.isTrigger = true;
			}
		}

		private void OnTriggerEnter(Collider other)
		{
			TryDeposit(other);
		}

		private void OnTriggerStay(Collider other)
		{
			TryDeposit(other);
		}

		private void FixedUpdate()
		{
			bool flag = station != null && station.HasPower;
			if (flag && !hadPower && HaystackDirector.ForWorldComponent(station, server: true) != null)
			{
				WakeRestingLoadsServer();
			}
			hadPower = flag;
		}

		private void WakeRestingLoadsServer()
		{
			if (!TryGetComponent<BoxCollider>(out var component) || !component.enabled)
			{
				return;
			}
			Transform transform = component.transform;
			Vector3 lossyScale = transform.lossyScale;
			Vector3 halfExtents = new Vector3(Mathf.Abs(component.size.x * lossyScale.x), Mathf.Abs(component.size.y * lossyScale.y), Mathf.Abs(component.size.z * lossyScale.z)) * 0.5f;
			int num = Physics.OverlapBoxNonAlloc(transform.TransformPoint(component.center), halfExtents, RestingLoads, transform.rotation, -1, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < num; i++)
			{
				Rigidbody rigidbody = ((RestingLoads[i] != null) ? RestingLoads[i].attachedRigidbody : null);
				RestingLoads[i] = null;
				if (rigidbody != null && !rigidbody.isKinematic && rigidbody.IsSleeping())
				{
					rigidbody.WakeUp();
				}
			}
		}

		private void OnTriggerExit(Collider other)
		{
			if (!(other == null))
			{
				(PigNpcItem, HayPiecePickup, HandheldItem) tuple = Classify(other);
				if (tuple.Item2 != null)
				{
					acceptedPickupUntil.Remove(tuple.Item2.GetInstanceID());
				}
				if (tuple.Item1 != null)
				{
					acceptedPickupUntil.Remove(tuple.Item1.GetInstanceID());
				}
				colliderKinds.Remove(other.GetInstanceID());
			}
		}

		private void TryDeposit(Collider other)
		{
			if (station == null || other == null || !station.HasPower)
			{
				return;
			}
			(PigNpcItem, HayPiecePickup, HandheldItem) tuple = Classify(other);
			var (pigNpcItem, _, _) = tuple;
			if (pigNpcItem != null)
			{
				TryDepositPig(pigNpcItem);
				return;
			}
			HayPiecePickup item = tuple.Item2;
			if (item == null)
			{
				HandheldItem item2 = tuple.Item3;
				if (!(item2 == null) && item2.IsWorldPickup && !item2.IsHeld && !(item2 is HayInventoryWorldItem { ToolActive: not false }))
				{
					HaystackDirector haystackDirector = HaystackDirector.ForWorldComponent(station, server: true);
					if (haystackDirector != null)
					{
						haystackDirector.TryRecycleItemServer(station, item2);
					}
				}
			}
			else
			{
				if (item.IsHeld)
				{
					return;
				}
				int instanceID = item.GetInstanceID();
				float unscaledTime = Time.unscaledTime;
				if (acceptedPickupUntil.TryGetValue(instanceID, out var value) && unscaledTime < value)
				{
					return;
				}
				acceptedPickupUntil[instanceID] = unscaledTime + 2f;
				PruneExpired(unscaledTime);
				Vector3 position = item.transform.position;
				HaystackDirector haystackDirector2 = HaystackDirector.ForWorldComponent(station, server: true);
				if (haystackDirector2 == null)
				{
					if (!RoyaleRefusesLocally(station))
					{
						station.PlayIntakeAccepted(position);
					}
				}
				else if (haystackDirector2.TryDepositHayPieceServer(station, item))
				{
					station.PlayIntakeAccepted(position);
				}
				else
				{
					acceptedPickupUntil.Remove(instanceID);
				}
			}
		}

		private static bool RoyaleRefusesLocally(Component station)
		{
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if (activeLocalDirector != null && activeLocalDirector.NetworkManager != null)
			{
				return !activeLocalDirector.RoyaleMayUse(activeLocalDirector.NetworkManager.LocalClientId, station);
			}
			return false;
		}

		private void TryDepositPig(PigNpcItem pig)
		{
			if (pig == null || pig.IsHeld || pig.InventoryStowed || pig.IsBeingShredded)
			{
				return;
			}
			int instanceID = pig.GetInstanceID();
			float unscaledTime = Time.unscaledTime;
			if (acceptedPickupUntil.TryGetValue(instanceID, out var value) && unscaledTime < value)
			{
				return;
			}
			acceptedPickupUntil[instanceID] = unscaledTime + 2f;
			PruneExpired(unscaledTime);
			Vector3 position = pig.transform.position;
			HaystackDirector haystackDirector = HaystackDirector.ForWorldComponent(station, server: true);
			if (haystackDirector == null)
			{
				if (!RoyaleRefusesLocally(station))
				{
					station.PlayIntakeAccepted(position);
				}
			}
			else if (haystackDirector.TryDepositPigServer(station, pig))
			{
				station.PlayIntakeAccepted(position);
			}
			else
			{
				acceptedPickupUntil.Remove(instanceID);
			}
		}

		private void PruneExpired(float now)
		{
			if (acceptedPickupUntil.Count <= 256)
			{
				return;
			}
			expiredPickupIds.Clear();
			foreach (KeyValuePair<int, float> item in acceptedPickupUntil)
			{
				if (item.Value <= now)
				{
					expiredPickupIds.Add(item.Key);
				}
			}
			for (int i = 0; i < expiredPickupIds.Count; i++)
			{
				acceptedPickupUntil.Remove(expiredPickupIds[i]);
			}
		}
	}
}
