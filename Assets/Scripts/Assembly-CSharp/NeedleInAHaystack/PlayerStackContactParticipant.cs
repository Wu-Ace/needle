using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class PlayerStackContactParticipant : MonoBehaviour
	{
		[SerializeField]
		private Collider[] contactColliders = Array.Empty<Collider>();

		[SerializeField]
		private bool discoverChildColliders = true;

		private readonly List<Collider> registeredColliders = new List<Collider>(4);

		private void Reset()
		{
			DiscoverColliders();
		}

		private void OnEnable()
		{
			RegisterColliders();
		}

		private void OnDisable()
		{
			for (int i = 0; i < registeredColliders.Count; i++)
			{
				StackContactIsolation.UnregisterPlayer(registeredColliders[i]);
			}
			registeredColliders.Clear();
		}

		public static PlayerStackContactParticipant Ensure(GameObject playerRoot)
		{
			if (playerRoot == null)
			{
				return null;
			}
			PlayerStackContactParticipant component = playerRoot.GetComponent<PlayerStackContactParticipant>();
			if (!(component != null))
			{
				return playerRoot.AddComponent<PlayerStackContactParticipant>();
			}
			return component;
		}

		private void RegisterColliders()
		{
			registeredColliders.Clear();
			if (contactColliders == null || contactColliders.Length == 0)
			{
				DiscoverColliders();
			}
			for (int i = 0; i < contactColliders.Length; i++)
			{
				Collider collider = contactColliders[i];
				if (!(collider == null) && !collider.isTrigger && !registeredColliders.Contains(collider))
				{
					registeredColliders.Add(collider);
					StackContactIsolation.RegisterPlayer(collider);
				}
			}
		}

		private void DiscoverColliders()
		{
			contactColliders = (discoverChildColliders ? GetComponentsInChildren<Collider>(includeInactive: true) : GetComponents<Collider>());
		}
	}
}
