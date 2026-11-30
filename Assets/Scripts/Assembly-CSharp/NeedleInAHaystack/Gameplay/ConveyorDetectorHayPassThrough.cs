using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class ConveyorDetectorHayPassThrough : MonoBehaviour
	{
		private const float ScanInterval = 0.12f;

		private HayInventoryWorldItem gate;

		private Collider[] frame;

		private Collider[] nearby = new Collider[128];

		private readonly List<(Collider frame, Collider hay)> ignored = new List<(Collider, Collider)>();

		private readonly HashSet<(int frame, int hay)> ignoredKeys = new HashSet<(int, int)>();

		private float nextScan;

		internal bool PassAnyCargo;

		internal void Configure(HayInventoryWorldItem owner, GameObject visual)
		{
			ConfigureColliders(owner, visual.GetComponentsInChildren<Collider>(includeInactive: true));
		}

		internal void ConfigureColliders(HayInventoryWorldItem owner, Collider[] colliders)
		{
			RestorePairs();
			gate = owner;
			frame = colliders;
			base.enabled = true;
			nextScan = Time.fixedTime + Random.value * 0.12f;
			Scan();
		}

		private void FixedUpdate()
		{
			if (gate == null)
			{
				base.enabled = false;
			}
			else if (!(Time.fixedTime < nextScan))
			{
				nextScan = Time.fixedTime + 0.12f;
				Scan();
			}
		}

		private void Scan()
		{
			if (frame == null)
			{
				return;
			}
			int num;
			while ((num = Physics.OverlapBoxNonAlloc(base.transform.position + Vector3.up, new Vector3(2.8f, 3f, 2.8f), nearby, base.transform.rotation, -1, QueryTriggerInteraction.Ignore)) == nearby.Length && nearby.Length < 4096)
			{
				nearby = new Collider[nearby.Length * 2];
			}
			for (int i = 0; i < num; i++)
			{
				ProtectHay(nearby[i]);
			}
			for (int num2 = ignored.Count - 1; num2 >= 0; num2--)
			{
				(Collider, Collider) pair = ignored[num2];
				if (pair.Item1 == null || pair.Item2 == null)
				{
					ignoredKeys.Remove(Key(pair));
					ignored.RemoveAt(num2);
				}
				else
				{
					Bounds bounds = pair.Item1.bounds;
					bounds.Expand(7f);
					if (!bounds.Intersects(pair.Item2.bounds))
					{
						Physics.IgnoreCollision(pair.Item1, pair.Item2, ignore: false);
						ignoredKeys.Remove(Key(pair));
						ignored.RemoveAt(num2);
					}
				}
			}
		}

		internal void ProtectHay(Collider collider)
		{
			if (collider == null || frame == null)
			{
				return;
			}
			if (collider.GetComponentInParent<HayPiecePickup>() == null)
			{
				Rigidbody attachedRigidbody = collider.attachedRigidbody;
				if (attachedRigidbody == null || attachedRigidbody.isKinematic || !IsLooseCargo(collider))
				{
					return;
				}
			}
			bool flag = false;
			Collider[] array = frame;
			foreach (Collider collider2 in array)
			{
				if (!(collider2 == null) && !(collider2 == collider) && !collider2.isTrigger && collider2.enabled && ignoredKeys.Add((collider2.GetInstanceID(), collider.GetInstanceID())))
				{
					if (!Physics.GetIgnoreCollision(collider2, collider))
					{
						Physics.IgnoreCollision(collider2, collider, ignore: true);
					}
					ignored.Add((collider2, collider));
					flag = true;
				}
			}
			if (flag)
			{
				Rigidbody attachedRigidbody2 = collider.attachedRigidbody;
				if ((object)attachedRigidbody2 != null && !attachedRigidbody2.isKinematic && attachedRigidbody2.IsSleeping())
				{
					attachedRigidbody2.WakeUp();
				}
			}
		}

		private static (int, int) Key((Collider frame, Collider hay) pair)
		{
			return (((object)pair.frame != null) ? pair.frame.GetInstanceID() : 0, ((object)pair.hay != null) ? pair.hay.GetInstanceID() : 0);
		}

		private bool IsLooseCargo(Collider collider)
		{
			if (!PassAnyCargo || collider.GetComponentInParent<PhysicsPlayerController>() != null)
			{
				return false;
			}
			HandheldItem componentInParent = collider.GetComponentInParent<HandheldItem>();
			if (componentInParent != null)
			{
				return !(componentInParent is HayInventoryWorldItem hayInventoryWorldItem) || !hayInventoryWorldItem.ToolActive;
			}
			return false;
		}

		private void RestorePairs()
		{
			foreach (var item in ignored)
			{
				if (item.frame != null && item.hay != null)
				{
					Physics.IgnoreCollision(item.frame, item.hay, ignore: false);
				}
			}
			ignored.Clear();
			ignoredKeys.Clear();
		}

		private void OnDisable()
		{
			RestorePairs();
		}

		private void OnDestroy()
		{
			RestorePairs();
		}
	}
}
