using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class CannonLaunchClearance : MonoBehaviour
	{
		private readonly List<(Collider body, Collider cannon, bool ignored)> pairs = new List<(Collider, Collider, bool)>();

		private float until;

		internal void Begin(Transform cannon)
		{
			Restore();
			Collider[] componentsInChildren = GetComponentsInChildren<Collider>(includeInactive: true);
			foreach (Collider collider in componentsInChildren)
			{
				Collider[] componentsInChildren2 = cannon.GetComponentsInChildren<Collider>(includeInactive: true);
				foreach (Collider collider2 in componentsInChildren2)
				{
					pairs.Add((collider, collider2, Physics.GetIgnoreCollision(collider, collider2)));
				}
			}
			until = Time.time + 0.4f;
			FixedUpdate();
		}

		private void FixedUpdate()
		{
			if (Time.time >= until)
			{
				Restore();
				Object.Destroy(this);
				return;
			}
			foreach (var pair in pairs)
			{
				if (pair.body != null && pair.cannon != null)
				{
					Physics.IgnoreCollision(pair.body, pair.cannon, ignore: true);
				}
			}
		}

		private void Restore()
		{
			foreach (var pair in pairs)
			{
				if (pair.body != null && pair.cannon != null)
				{
					Physics.IgnoreCollision(pair.body, pair.cannon, pair.ignored);
				}
			}
			pairs.Clear();
		}

		private void OnDisable()
		{
			Restore();
		}
	}
}
