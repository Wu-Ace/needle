using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class CannonRagdollHayImpact : MonoBehaviour
	{
		private const int MaximumShapes = 16;

		private readonly Vector3[] starts = new Vector3[16];

		private readonly Vector3[] ends = new Vector3[16];

		private readonly float[] radii = new float[16];

		private readonly RaycastHit[] hits = new RaycastHit[32];

		private CrewRagdoll ragdoll;

		private Collider[] payloadShapes;

		private PhysicsPlayerController player;

		private HaystackDirector director;

		private Vector3 previous;

		private float expires;

		private int count;

		private int next;

		private bool impacted;

		private bool primed;

		private readonly HashSet<PhysicsPlayerController> struck = new HashSet<PhysicsPlayerController>();

		private readonly RaycastHit[] bodyHits = new RaycastHit[16];

		private Vector3 strikePrevious;

		private bool strikePrimed;

		private const float DentLead = 0.6f;

		internal void Begin(HaystackDirector source)
		{
			director = source;
			ragdoll = GetComponent<CrewRagdoll>();
			player = GetComponent<PhysicsPlayerController>();
			impacted = false;
			primed = ragdoll == null;
			count = (next = 0);
			expires = Time.time + ((ragdoll != null) ? 30f : 6f);
			struck.Clear();
			strikePrimed = false;
			previous = ((ragdoll != null && ragdoll.HipsAnchor != null) ? ragdoll.HipsAnchor.position : base.transform.position);
			payloadShapes = ((ragdoll == null) ? GetComponentsInChildren<Collider>(includeInactive: true) : null);
			base.enabled = director != null && director.IsServer;
		}

		private void FixedUpdate()
		{
			if (!base.enabled)
			{
				return;
			}
			StrikeCrewInPath();
			if (impacted)
			{
				return;
			}
			if (director == null || !director.IsSpawned || !director.IsServer || director.IsPileResetting || director.IsVictory || director.RescueActive || Time.time > expires)
			{
				base.enabled = false;
				return;
			}
			if (ragdoll != null && (!ragdoll.IsRagdolling || ragdoll.HipsAnchor == null))
			{
				if (primed)
				{
					base.enabled = false;
				}
				return;
			}
			Vector3 vector = ((ragdoll != null) ? ragdoll.HipsAnchor.position : base.transform.position);
			Vector3 vector2 = vector - previous;
			if (!primed)
			{
				previous = vector;
				primed = true;
				return;
			}
			float magnitude = vector2.magnitude;
			if (director.UsesPhysicsPile)
			{
				DentOnHay(previous, vector2, magnitude);
				previous = vector;
				return;
			}
			if (magnitude > 0.001f)
			{
				Vector3 vector3 = vector2 / magnitude;
				int num = Physics.SphereCastNonAlloc(previous, 0.3f, vector3, hits, magnitude + 0.2f, -1, QueryTriggerInteraction.Ignore);
				float num2 = float.PositiveInfinity;
				RaycastHit raycastHit = default;
				for (int i = 0; i < num; i++)
				{
					if (!hits[i].collider.transform.IsChildOf(base.transform) && !(hits[i].distance >= num2))
					{
						num2 = hits[i].distance;
						raycastHit = hits[i];
					}
				}
				if (num < hits.Length && raycastHit.collider != null && director.IsProceduralHayCollider(raycastHit.collider))
				{
					Vector3 offset = previous + vector3 * (raycastHit.distance + 0.85f) - vector;
					CaptureImprint(offset);
				}
			}
			previous = vector;
		}

		private void DentOnHay(Vector3 previousPoint, Vector3 travel, float distance)
		{
			float num = distance / Mathf.Max(0.0001f, Time.fixedDeltaTime);
			if (!(distance <= 0.001f) && !(num < 6f))
			{
				Vector3 direction = travel / distance;
				if (director.TryPhysicsHayHit(new Ray(previousPoint, direction), distance + 0.6f, out var point))
				{
					director.DentPhysicsHayServer(point, travel, CannonPolicy.DentRadius(1.1f, num));
					impacted = true;
				}
			}
		}

		private void StrikeCrewInPath()
		{
			if (player == null || ragdoll == null || !ragdoll.IsRagdolling || ragdoll.HipsAnchor == null || director == null || !director.IsServer || Time.time > expires)
			{
				return;
			}
			Vector3 position = ragdoll.HipsAnchor.position;
			Vector3 vector = (strikePrimed ? ((position - strikePrevious) / Mathf.Max(0.0001f, Time.fixedDeltaTime)) : Vector3.zero);
			strikePrevious = position;
			strikePrimed = true;
			if (vector.sqrMagnitude < 16f)
			{
				return;
			}
			float maxDistance = vector.magnitude * Time.fixedDeltaTime + 0.3f;
			int num = Physics.SphereCastNonAlloc(position - vector.normalized * 0.3f, 0.45f, vector.normalized, bodyHits, maxDistance, -1, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < num; i++)
			{
				PhysicsPlayerController componentInParent = bodyHits[i].collider.GetComponentInParent<PhysicsPlayerController>();
				if (!(componentInParent == null) && !(componentInParent == player) && componentInParent.IsSpawned && !struck.Contains(componentInParent) && componentInParent.TryGetComponent<PlayerVitals>(out var component))
				{
					struck.Add(componentInParent);
					component.TryCannonBodyStrikeServer(vector * 0.6f + Vector3.up * 2f);
				}
			}
		}

		private void OnCollisionEnter(Collision collision)
		{
			ReportCollision(collision);
		}

		internal void ReportCollision(Collision collision)
		{
			if (!base.enabled || impacted || director == null || !director.IsServer || Time.time > expires || collision.contactCount == 0 || !director.IsProceduralHayCollider(collision.collider))
			{
				return;
			}
			if (director.UsesPhysicsPile)
			{
				float magnitude = collision.relativeVelocity.magnitude;
				if (!(magnitude < 6f))
				{
					ContactPoint contact = collision.GetContact(0);
					director.DentPhysicsHayServer(contact.point, -contact.normal, CannonPolicy.DentRadius(1.1f, magnitude));
					impacted = true;
				}
			}
			else
			{
				CaptureImprint(-collision.GetContact(0).normal * 0.55f);
			}
		}

		private void CaptureImprint(Vector3 offset)
		{
			if (ragdoll != null)
			{
				count = ragdoll.CopyHayImpactCapsules(starts, ends, radii, offset);
			}
			else if (payloadShapes != null)
			{
				Collider[] array = payloadShapes;
				foreach (Collider collider in array)
				{
					if (!(collider == null) && collider.enabled && !collider.isTrigger && count < 16)
					{
						ColliderCapsule(collider, out starts[count], out ends[count], out radii[count]);
						starts[count] += offset;
						ends[count] += offset;
						count++;
					}
				}
			}
			impacted = true;
			if (count == 0)
			{
				base.enabled = false;
			}
		}

		private void Update()
		{
			if (!impacted || count == 0)
			{
				return;
			}
			if (director == null || !director.IsSpawned || !director.IsServer || director.IsPileResetting || director.IsVictory || director.RescueActive)
			{
				count = 0;
				base.enabled = false;
				return;
			}
			director.RemoveHayCapsuleServer(starts[next], ends[next], radii[next], (player != null) ? player.OwnerClientId : ulong.MaxValue);
			if (++next == count)
			{
				count = 0;
				base.enabled = false;
			}
		}

		internal static void ColliderCapsule(Collider shape, out Vector3 a, out Vector3 b, out float radius)
		{
			Transform transform = shape.transform;
			if (shape is CapsuleCollider capsuleCollider)
			{
				Vector3 direction = ((capsuleCollider.direction == 0) ? Vector3.right : ((capsuleCollider.direction == 1) ? Vector3.up : Vector3.forward));
				Vector3 lossyScale = transform.lossyScale;
				float num = Mathf.Abs(lossyScale[capsuleCollider.direction]);
				float num2 = Mathf.Max(Mathf.Abs(lossyScale[(capsuleCollider.direction + 1) % 3]), Mathf.Abs(lossyScale[(capsuleCollider.direction + 2) % 3]));
				radius = Mathf.Max(0.1f, capsuleCollider.radius * num2);
				Vector3 vector = transform.TransformPoint(capsuleCollider.center);
				Vector3 vector2 = transform.TransformDirection(direction) * Mathf.Max(0f, capsuleCollider.height * num * 0.5f - radius);
				a = vector - vector2;
				b = vector + vector2;
				return;
			}
			Bounds bounds = shape.bounds;
			radius = Mathf.Max(0.1f, Mathf.Min(bounds.extents.x, Mathf.Min(bounds.extents.y, bounds.extents.z)));
			int index = ((!(bounds.extents.x > bounds.extents.y)) ? 1 : 0);
			if (bounds.extents.z > bounds.extents[index])
			{
				index = 2;
			}
			Vector3 zero = Vector3.zero;
			zero[index] = Mathf.Max(0f, bounds.extents[index] - radius);
			a = bounds.center - zero;
			b = bounds.center + zero;
		}
	}
}
