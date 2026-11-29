using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class NeedleStackContactHazard : MonoBehaviour
	{
		private const float ContactSkin = 0.035f;

		private const float ProbeSeconds = 0.08f;

		private Collider[] overlaps = new Collider[32];

		private PlayerVitals vitals;

		private PhysicsPlayerController player;

		private CapsuleCollider capsule;

		private float nextProbe;

		private float nextDamage;

		private float nextGrabPrick;

		private System.Random grabRandom;

		public int ContactsApplied { get; private set; }

		public int LooseContactsApplied { get; private set; }

		public int LastDamage { get; private set; }

		public int GrabRolls { get; private set; }

		public int GrabPricks { get; private set; }

		private void Awake()
		{
			vitals = GetComponent<PlayerVitals>();
			player = GetComponent<PhysicsPlayerController>();
			capsule = GetComponent<CapsuleCollider>();
		}

		public static bool CanDamage(bool needleStack, HayRunPhase phase, bool server, bool dead, bool downed, float now, float nextAllowed)
		{
			if (((needleStack && phase != HayRunPhase.Victory) & server) && !dead && !downed)
			{
				return now >= nextAllowed;
			}
			return false;
		}

		private bool CanDamageNow(HaystackDirector director)
		{
			if (director != null && vitals != null && player != null && player.IsSpawned && !player.IsCollapsed && !player.IsDeveloperSpectator)
			{
				return CanDamage(director.IsNeedleStack, director.Phase, player.IsServer, vitals.IsDead, vitals.IsDowned, Time.time, nextDamage);
			}
			return false;
		}

		private void FixedUpdate()
		{
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			if (Time.time < nextProbe || capsule == null || !capsule.enabled || !CanDamageNow(activeServerDirector))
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
					Vector3 point = vector + vector2 * (num + 0.035f);
					if (activeServerDirector.IsNeedleStackOccupiedAt(point))
					{
						ApplyContact(activeServerDirector, point, -vector2);
						return;
					}
				}
			}
			for (int k = -1; k <= 1; k += 2)
			{
				Vector3 point2 = bounds.center + Vector3.up * ((float)k * (bounds.extents.y + 0.035f));
				if (activeServerDirector.IsNeedleStackOccupiedAt(point2))
				{
					ApplyContact(activeServerDirector, point2, Vector3.down * k);
					return;
				}
			}
			int num3;
			while (true)
			{
				num3 = Physics.OverlapCapsuleNonAlloc(bounds.center + Vector3.up * num2, bounds.center - Vector3.up * num2, num + 0.035f, overlaps, -1, QueryTriggerInteraction.Ignore);
				if (num3 < overlaps.Length || overlaps.Length >= 4096)
				{
					break;
				}
				Array.Resize(ref overlaps, overlaps.Length * 2);
			}
			for (int l = 0; l < num3; l++)
			{
				Collider collider = overlaps[l];
				if (!(collider == null) && !collider.transform.IsChildOf(base.transform) && IsLooseNeedles(collider.GetComponentInParent<HayPiecePickup>()))
				{
					Vector3 vector3 = collider.ClosestPoint(bounds.center);
					ApplyContact(activeServerDirector, vector3, ((bounds.center - vector3).sqrMagnitude > 0.0001f) ? (bounds.center - vector3).normalized : (-base.transform.forward), loose: true);
					break;
				}
			}
		}

		internal void RollGrabPrickServer(HaystackDirector director, Vector3 contact)
		{
			if (director == null || vitals == null || player == null || !player.IsSpawned || player.IsCollapsed || !CanDamage(director.IsNeedleStack, director.Phase, player.IsServer, vitals.IsDead, vitals.IsDowned, Time.time, nextGrabPrick))
			{
				return;
			}
			if (grabRandom == null)
			{
				grabRandom = new System.Random((int)player.NetworkObjectId * 7919 + Environment.TickCount);
			}
			GrabRolls++;
			int gloveUpgradeLevel = director.GloveUpgradeLevel;
			if (NeedleStackRules.GrabPricks(grabRandom.NextDouble(), gloveUpgradeLevel))
			{
				int num = ApplyScratch(NeedleStackRules.GrabPrickDamage(gloveUpgradeLevel), contact);
				if (num > 0)
				{
					nextGrabPrick = Time.time + 3f;
					GrabPricks++;
					LastDamage = num;
				}
			}
		}

		private int ApplyScratch(int damage, Vector3 point)
		{
			int num = NeedleStackRules.FlooredPrick(damage, vitals.Health, vitals.EffectiveMaxHealth);
			if (num <= 0)
			{
				return 0;
			}
			return vitals.ApplyDamageServer(num, point);
		}

		internal static bool IsLooseNeedles(HayPiecePickup pickup)
		{
			if (pickup != null && pickup.IsSpawned && pickup.IsWorldPickup && !pickup.IsHeld && !pickup.IsNeedle && !pickup.IsHayBale && !pickup.IsFinishedProduct && !pickup.IsSecuredAsCargo)
			{
				return !pickup.IsCarriedByBird;
			}
			return false;
		}

		private void ApplyContact(HaystackDirector director, Vector3 point, Vector3 outward, bool loose = false)
		{
			nextDamage = Time.time + 0.8f;
			int gloveUpgradeLevel = director.GloveUpgradeLevel;
			int num = (loose ? ApplyScratch(NeedleStackRules.GrabPrickDamage(gloveUpgradeLevel), point) : vitals.ApplyDamageServer(NeedleStackRules.ContactDamage(gloveUpgradeLevel), point));
			if (num > 0)
			{
				ContactsApplied++;
				if (loose)
				{
					LooseContactsApplied++;
				}
				LastDamage = num;
				Vector3 vector = Vector3.ProjectOnPlane(outward, Vector3.up);
				if (vector.sqrMagnitude < 0.001f)
				{
					vector = Vector3.ProjectOnPlane(base.transform.position - director.DomeCenterWorld, Vector3.up);
				}
				if (vector.sqrMagnitude < 0.001f)
				{
					vector = -base.transform.forward;
				}
				float num2 = (loose ? NeedleStackRules.LooseKnockbackScale(gloveUpgradeLevel) : NeedleStackRules.KnockbackScale(gloveUpgradeLevel));
				player.ServerCommandImpulse(vector.normalized * (6f * num2) + Vector3.up * (2.2f * num2));
			}
		}
	}
}
