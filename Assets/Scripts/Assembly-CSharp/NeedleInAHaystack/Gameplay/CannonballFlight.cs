using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class CannonballFlight : MonoBehaviour
	{
		private HaystackDirector director;

		private HayInventoryWorldItem item;

		private Transform cannon;

		private Rigidbody body;

		private Collider[] shapes;

		private bool[] shapeEnabled;

		private Vector3 velocity;

		private Vector3 lastCarve;

		private float age;

		private float carveElapsed;

		private bool flying;

		private readonly RaycastHit[] hits = new RaycastHit[64];

		private readonly Collider[] overlaps = new Collider[32];

		internal bool Flying => flying;

		internal void Begin(HaystackDirector source, Transform launcher, Vector3 launchVelocity)
		{
			if (flying)
			{
				Finish(impact: false);
			}
			director = source;
			cannon = launcher;
			body = GetComponent<Rigidbody>();
			item = GetComponent<HayInventoryWorldItem>();
			if (!(source == null) && source.IsServer && !(body == null) && !(item == null))
			{
				shapes = GetComponentsInChildren<Collider>(includeInactive: true);
				shapeEnabled = new bool[shapes.Length];
				for (int i = 0; i < shapes.Length; i++)
				{
					shapeEnabled[i] = shapes[i].enabled;
					shapes[i].enabled = false;
				}
				velocity = launchVelocity;
				age = (carveElapsed = 0f);
				lastCarve = base.transform.position;
				flying = true;
				base.enabled = true;
				body.isKinematic = true;
			}
		}

		private bool IsObstacle(Collider collider)
		{
			if (collider != null && !collider.transform.IsChildOf(base.transform) && (!(age < 0.15f) || !(cannon != null) || !collider.transform.IsChildOf(cannon)))
			{
				if (director != null)
				{
					return !director.IsProceduralHayCollider(collider);
				}
				return true;
			}
			return false;
		}

		internal bool TryImpact(Vector3 origin, Vector3 direction, float distance, out float nearest)
		{
			nearest = distance;
			int num = Physics.OverlapSphereNonAlloc(origin, 0.26f, overlaps, -1, QueryTriggerInteraction.Ignore);
			Collider[] array = ((num == overlaps.Length) ? Physics.OverlapSphere(origin, 0.26f, -1, QueryTriggerInteraction.Ignore) : overlaps);
			if (array != overlaps)
			{
				num = array.Length;
			}
			for (int i = 0; i < num; i++)
			{
				if (IsObstacle(array[i]))
				{
					nearest = 0f;
					return true;
				}
			}
			num = Physics.SphereCastNonAlloc(origin, 0.26f, direction, hits, distance, -1, QueryTriggerInteraction.Ignore);
			RaycastHit[] array2 = ((num == hits.Length) ? Physics.SphereCastAll(origin, 0.26f, direction, distance, -1, QueryTriggerInteraction.Ignore) : hits);
			if (array2 != hits)
			{
				num = array2.Length;
			}
			bool result = false;
			for (int j = 0; j < num; j++)
			{
				if (IsObstacle(array2[j].collider) && array2[j].distance <= nearest)
				{
					nearest = array2[j].distance;
					result = true;
				}
			}
			return result;
		}

		private void FixedUpdate()
		{
			if (!flying)
			{
				return;
			}
			if (director == null || !director.IsSpawned || !director.IsServer || item == null || !item.IsSpawned || !item.IsWorldPickup || director.IsPileResetting || director.RescueActive || director.IsVictory)
			{
				Finish(impact: false);
				return;
			}
			float fixedDeltaTime = Time.fixedDeltaTime;
			age += fixedDeltaTime;
			carveElapsed += fixedDeltaTime;
			velocity += Physics.gravity * fixedDeltaTime;
			if (director.UsesPhysicsPile && director.PhysicsHayCovers(base.transform.position, 0.26f))
			{
				director.DentPhysicsHayServer(base.transform.position, velocity, CannonPolicy.DentRadius(1.6f, velocity.magnitude));
				Finish(impact: true);
				return;
			}
			Vector3 vector = velocity * fixedDeltaTime;
			float magnitude = vector.magnitude;
			if (magnitude <= 0.0001f)
			{
				return;
			}
			if (director.UsesPhysicsPile && director.TryPhysicsHayHit(new Ray(base.transform.position, vector / magnitude), magnitude + 0.26f, out var point))
			{
				Vector3 position = point - vector / magnitude * 0.26f;
				body.position = position;
				base.transform.position = position;
				director.DentPhysicsHayServer(point, velocity, CannonPolicy.DentRadius(1.6f, velocity.magnitude));
				Finish(impact: true);
				return;
			}
			bool flag = TryImpact(base.transform.position, vector / magnitude, magnitude, out var nearest);
			Vector3 vector2 = base.transform.position + vector / magnitude * nearest;
			if (((carveElapsed >= 0.08f) | flag) || age >= 12f)
			{
				Vector3 vector3 = vector2 - lastCarve;
				if (!director.UsesPhysicsPile)
				{
					if (vector3.sqrMagnitude > 0.0001f)
					{
						director.RemoveHayCapsuleServer(lastCarve, vector2, 1.1f, ulong.MaxValue);
					}
					if (flag)
					{
						director.RemoveHaySphereServer(vector2, 1.8f, ulong.MaxValue);
					}
				}
				lastCarve = vector2;
				carveElapsed = 0f;
			}
			body.position = vector2;
			base.transform.position = vector2;
			if (flag || age >= 12f)
			{
				Finish(flag);
			}
		}

		private void Finish(bool impact)
		{
			if (!flying)
			{
				return;
			}
			flying = false;
			for (int i = 0; i < shapes.Length; i++)
			{
				if (shapes[i] != null)
				{
					shapes[i].enabled = shapeEnabled[i];
				}
			}
			if (body != null)
			{
				body.isKinematic = false;
				body.useGravity = true;
				body.linearVelocity = (impact ? (-velocity.normalized * 2f) : velocity);
				body.WakeUp();
			}
			base.enabled = false;
		}

		private void OnDisable()
		{
			Finish(impact: false);
		}
	}
}
