using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class NeedlePileContactHazard : MonoBehaviour
	{
		public const int ContactDamage = 15;

		public const float ContactCooldown = 0.8f;

		private const float ContactSkin = 0.035f;

		private Collider[] overlaps = new Collider[32];

		private CapsuleCollider contactProbe;

		private PlayerVitals vitals;

		private PhysicsPlayerController player;

		private CapsuleCollider capsule;

		private float nextProbe;

		private float nextDamage;

		private void Awake()
		{
			vitals = GetComponent<PlayerVitals>();
			player = GetComponent<PhysicsPlayerController>();
			capsule = GetComponent<CapsuleCollider>();
		}

		public static bool CanDamage(SearchPileMode mode, HayRunPhase phase, bool server, bool dead, bool downed, float now, float nextAllowed)
		{
			if (((mode == SearchPileMode.HayInNeedles && phase != HayRunPhase.Victory) & server) && !dead && !downed)
			{
				return now >= nextAllowed;
			}
			return false;
		}

		private bool CanDamageNow(HaystackDirector director)
		{
			if (director != null && vitals != null && player != null && player.IsSpawned)
			{
				return CanDamage(director.PileMode, director.Phase, player.IsServer, vitals.IsDead, vitals.IsDowned, Time.time, nextDamage);
			}
			return false;
		}

		private void OnCollisionEnter(Collision collision)
		{
			HandleCollision(collision);
		}

		private void OnCollisionStay(Collision collision)
		{
			HandleCollision(collision);
		}

		private void HandleCollision(Collision collision)
		{
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if (!CanDamageNow(activeLocalDirector))
			{
				return;
			}
			HayPiecePickup componentInParent = collision.collider.GetComponentInParent<HayPiecePickup>();
			for (int i = 0; i < collision.contactCount; i++)
			{
				ContactPoint contact = collision.GetContact(i);
				if (IsLooseNeedle(componentInParent) || activeLocalDirector.IsDangerousNeedleContact(collision.collider, contact.point, contact.normal))
				{
					ApplyContact(contact.point, contact.normal);
					break;
				}
			}
		}

		private static bool IsLooseNeedle(HayPiecePickup pickup)
		{
			if (pickup != null && pickup.IsSpawned && pickup.IsWorldPickup && !pickup.IsNeedle)
			{
				return !pickup.IsHeld;
			}
			return false;
		}

		private void FixedUpdate()
		{
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if (Time.time < nextProbe || !CanDamageNow(activeLocalDirector) || capsule == null || !capsule.enabled)
			{
				return;
			}
			nextProbe = Time.time + 0.08f;
			Bounds bounds = capsule.bounds;
			float num = Mathf.Min(bounds.extents.x, bounds.extents.z);
			float num2 = Mathf.Max(0f, bounds.extents.y - num);
			for (int i = -1; i <= 1; i++)
			{
				Vector3 vector = bounds.center + Vector3.up * (num2 * (float)i);
				for (int j = 0; j < 8; j++)
				{
					float f = (float)j * MathF.PI * 0.25f;
					Vector3 vector2 = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f));
					Vector3 vector3 = vector + vector2 * (num + 0.035f);
					if (activeLocalDirector.IsNeedlePileOccupiedAt(vector3))
					{
						ApplyContact(vector3, -vector2);
						return;
					}
				}
			}
			for (int k = -1; k <= 1; k += 2)
			{
				Vector3 vector4 = bounds.center + Vector3.up * ((float)k * (bounds.extents.y + 0.035f));
				if (activeLocalDirector.IsNeedlePileOccupiedAt(vector4))
				{
					ApplyContact(vector4, Vector3.down * k);
					return;
				}
			}
			int num3;
			while (true)
			{
				num3 = Physics.OverlapCapsuleNonAlloc(bounds.center + Vector3.up * num2, bounds.center - Vector3.up * num2, num + 0.035f, overlaps, -1, QueryTriggerInteraction.Ignore);
				if (num3 < overlaps.Length || overlaps.Length >= 8192)
				{
					break;
				}
				Array.Resize(ref overlaps, overlaps.Length * 2);
			}
			for (int l = 0; l < num3; l++)
			{
				Collider collider = overlaps[l];
				if (!(collider == null) && !collider.transform.IsChildOf(base.transform) && TryGetSurfaceContact(collider, bounds, out var point, out var outward) && (IsLooseNeedle(collider.GetComponentInParent<HayPiecePickup>()) || activeLocalDirector.IsDangerousNeedleContact(collider, point, outward)))
				{
					ApplyContact(point, outward);
					break;
				}
			}
		}

		internal bool TryGetSurfaceContact(Collider other, Bounds playerBounds, out Vector3 point, out Vector3 outward)
		{
			point = (outward = Vector3.zero);
			if (other == null || !other.enabled || !other.gameObject.activeInHierarchy)
			{
				return false;
			}
			if (contactProbe == null)
			{
				GameObject gameObject = new GameObject("Needle contact query")
				{
					hideFlags = HideFlags.HideAndDontSave
				};
				contactProbe = gameObject.AddComponent<CapsuleCollider>();
				contactProbe.enabled = false;
				contactProbe.isTrigger = true;
			}
			float num = Mathf.Min(playerBounds.extents.x, playerBounds.extents.z);
			float num2 = Mathf.Max(0f, playerBounds.extents.y - num);
			contactProbe.radius = num + 0.035f;
			contactProbe.height = (num2 + contactProbe.radius) * 2f;
			contactProbe.center = Vector3.zero;
			contactProbe.enabled = true;
			try
			{
				if (!Physics.ComputePenetration(contactProbe, playerBounds.center, Quaternion.identity, other, other.transform.position, other.transform.rotation, out outward, out var distance))
				{
					return false;
				}
				Vector3 vector = ((Mathf.Abs(outward.y) > 0.001f) ? (Vector3.down * (Mathf.Sign(outward.y) * num2)) : Vector3.zero);
				point = playerBounds.center + vector - outward * (contactProbe.radius - distance);
				return true;
			}
			finally
			{
				contactProbe.enabled = false;
			}
		}

		private void OnDestroy()
		{
			if (!(contactProbe == null))
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(contactProbe.gameObject);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(contactProbe.gameObject);
				}
			}
		}

		private void ApplyContact(Vector3 point, Vector3 outward)
		{
			nextDamage = Time.time + 0.8f;
			if (vitals.ApplyDamageServer(15, point) > 0)
			{
				Vector3 vector = Vector3.ProjectOnPlane(outward, Vector3.up);
				if (vector.sqrMagnitude < 0.001f)
				{
					vector = Vector3.ProjectOnPlane(base.transform.position - HaystackDirector.ActiveLocalDirector.DomeCenterWorld, Vector3.up);
				}
				if (vector.sqrMagnitude < 0.001f)
				{
					vector = -base.transform.forward;
				}
				player.ServerCommandImpulse(vector.normalized * 6f + Vector3.up * 2.2f);
			}
		}
	}
}
