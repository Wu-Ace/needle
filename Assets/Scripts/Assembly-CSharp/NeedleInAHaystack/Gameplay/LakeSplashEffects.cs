using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class LakeSplashEffects : MonoBehaviour
	{
		private sealed class Contact
		{
			public Rigidbody Body;

			public Collider[] Colliders;

			public PhysicsPlayerController Player;

			public HandheldItem Item;

			public Vector3 Previous;

			public float Bottom;

			public float Travel;

			public float NextSplash;

			public bool Wet;

			public bool Left;

			public int Seen;
		}

		private sealed class Burst
		{
			public GameObject Root;

			public ParticleSystem[] Systems;

			public float Until;
		}

		[SerializeField]
		private GameObject splashPrefab;

		[SerializeField]
		[Range(0.2f, 2f)]
		private float footstepDistance = 0.9f;

		[SerializeField]
		[Range(8f, 48f)]
		private int maximumActiveSplashes = 24;

		private DuckLake lake;

		private float nextScan;

		private Collider[] overlaps = new Collider[256];

		private readonly Dictionary<int, Contact> contacts = new Dictionary<int, Contact>();

		private readonly HashSet<int> seen = new HashSet<int>();

		private readonly List<int> stale = new List<int>();

		private readonly List<Burst> bursts = new List<Burst>();

		private int frame;

		private void Awake()
		{
			lake = GetComponent<DuckLake>();
			if (splashPrefab == null)
			{
				splashPrefab = global::RecoveryArt.LoadModel("VFX/Water/Lake Splash");
			}
		}

		private void Update()
		{
			if (lake == null || splashPrefab == null || Time.time < nextScan)
			{
				return;
			}
			nextScan = Time.time + 0.05f;
			frame++;
			seen.Clear();
			Vector3 lossyScale = base.transform.lossyScale;
			Vector3 halfExtents = new Vector3(lake.Radii.x * Mathf.Abs(lossyScale.x) * 1.12f, 3f, lake.Radii.y * Mathf.Abs(lossyScale.z) * 1.12f);
			int num = Physics.OverlapBoxNonAlloc(base.transform.position, halfExtents, overlaps, base.transform.rotation, -1, QueryTriggerInteraction.Ignore);
			if (num == overlaps.Length && overlaps.Length < 2048)
			{
				Array.Resize(ref overlaps, overlaps.Length * 2);
				num = Physics.OverlapBoxNonAlloc(base.transform.position, halfExtents, overlaps, base.transform.rotation, -1, QueryTriggerInteraction.Ignore);
			}
			for (int i = 0; i < num; i++)
			{
				Collider collider = overlaps[i];
				overlaps[i] = null;
				Rigidbody rigidbody = ((collider != null) ? collider.attachedRigidbody : null);
				if (rigidbody == null || !seen.Add(rigidbody.GetInstanceID()))
				{
					continue;
				}
				int instanceID = rigidbody.GetInstanceID();
				if (!contacts.TryGetValue(instanceID, out var value))
				{
					if (contacts.Count >= 1024)
					{
						continue;
					}
					value = new Contact
					{
						Body = rigidbody,
						Colliders = rigidbody.GetComponentsInChildren<Collider>(),
						Player = rigidbody.GetComponent<PhysicsPlayerController>(),
						Item = rigidbody.GetComponent<HandheldItem>(),
						Previous = rigidbody.position,
						Bottom = float.PositiveInfinity
					};
					contacts.Add(instanceID, value);
				}
				value.Seen = frame;
				TickContact(value);
			}
			if (frame % 40 == 0)
			{
				stale.Clear();
				foreach (KeyValuePair<int, Contact> contact in contacts)
				{
					if (contact.Value.Body == null || contact.Value.Seen < frame - 40)
					{
						stale.Add(contact.Key);
					}
				}
				foreach (int item in stale)
				{
					contacts.Remove(item);
				}
			}
			foreach (Burst burst in bursts)
			{
				if (burst.Root.activeSelf && Time.time >= burst.Until)
				{
					burst.Root.SetActive(value: false);
				}
			}
		}

		internal static bool TouchesWater(Vector3 local, Vector2 radii, float bottom, float top)
		{
			if (DuckLake.Footprint(new Vector2(local.x, local.z), radii) < 0.98f && bottom <= 0.09f)
			{
				return top >= -0.12f;
			}
			return false;
		}

		private void TickContact(Contact contact)
		{
			Vector3 position = contact.Body.position;
			float y = base.transform.position.y;
			float num = float.PositiveInfinity;
			float num2 = float.NegativeInfinity;
			Collider[] colliders = contact.Colliders;
			foreach (Collider collider in colliders)
			{
				if (!(collider == null) && collider.enabled && !collider.isTrigger && collider.gameObject.activeInHierarchy && !(collider.attachedRigidbody != contact.Body))
				{
					num = Mathf.Min(num, collider.bounds.min.y);
					num2 = Mathf.Max(num2, collider.bounds.max.y);
				}
			}
			Vector3 local = base.transform.InverseTransformPoint(position);
			bool flag = float.IsFinite(contact.Bottom) && contact.Bottom > y + 0.02f && num <= y + 0.09f && DuckLake.Footprint(new Vector2(local.x, local.z), lake.Radii) < 0.98f;
			bool flag2 = (TouchesWater(local, lake.Radii, num - y, num2 - y) | flag) && (contact.Item == null || !contact.Item.IsHeld);
			Vector3 vector = position - contact.Previous;
			float magnitude = new Vector2(vector.x, vector.z).magnitude;
			bool flag3 = magnitude > 0.015f && magnitude < 2f;
			if (flag2 && Time.time >= contact.NextSplash)
			{
				bool flag4 = !contact.Wet && (flag3 || vector.y < -0.04f || contact.Body.linearVelocity.y < -0.8f);
				if ((contact.Player != null) & flag3)
				{
					contact.Travel += magnitude;
				}
				bool flag5 = contact.Player != null && !contact.Player.IsCollapsed && contact.Travel >= footstepDistance;
				if (flag4 | flag5)
				{
					Vector3 surfacePosition = new Vector3(position.x, y + 0.025f, position.z);
					if (flag5)
					{
						contact.Left = !contact.Left;
						surfacePosition += contact.Player.transform.right * (contact.Left ? (-0.14f) : 0.14f);
					}
					float num3 = Mathf.Max(0f, (0f - vector.y) / 0.05f);
					float strength = ((contact.Player != null && !flag4) ? 0.55f : Mathf.Clamp(0.65f + num3 * 0.1f, 0.65f, 1.65f));
					EmitSplash(surfacePosition, strength);
					contact.NextSplash = Time.time + ((contact.Player != null) ? 0.2f : 0.35f);
					contact.Travel = 0f;
				}
			}
			if (!flag2)
			{
				contact.Travel = 0f;
			}
			contact.Wet = flag2;
			contact.Bottom = num;
			contact.Previous = position;
		}

		public void EmitSplash(Vector3 surfacePosition, float strength = 1f)
		{
			if (splashPrefab == null || !base.isActiveAndEnabled)
			{
				return;
			}
			Burst burst = null;
			foreach (Burst burst2 in bursts)
			{
				if (!burst2.Root.activeSelf || burst2.Until <= Time.time)
				{
					burst = burst2;
					break;
				}
			}
			if (burst == null)
			{
				if (bursts.Count >= maximumActiveSplashes)
				{
					return;
				}
				GameObject gameObject = UnityEngine.Object.Instantiate(splashPrefab, base.transform);
				gameObject.name = "Lake splash (pooled)";
				burst = new Burst
				{
					Root = gameObject,
					Systems = gameObject.GetComponentsInChildren<ParticleSystem>(includeInactive: true)
				};
				bursts.Add(burst);
			}
			burst.Root.SetActive(value: true);
			burst.Root.transform.SetPositionAndRotation(surfacePosition, Quaternion.Euler(0f, UnityEngine.Random.Range(0, 360), 0f));
			burst.Root.transform.localScale = Vector3.one * Mathf.Clamp(strength, 0.3f, 1.8f);
			ParticleSystem[] systems = burst.Systems;
			foreach (ParticleSystem obj in systems)
			{
				obj.Stop(withChildren: false, ParticleSystemStopBehavior.StopEmittingAndClear);
				obj.Simulate(0.001f, withChildren: false, restart: true, fixedTimeStep: false);
				obj.Play(withChildren: false);
			}
			burst.Until = Time.time + 1.7f;
		}

		private void OnDisable()
		{
			contacts.Clear();
			foreach (Burst burst in bursts)
			{
				if (burst.Root != null)
				{
					burst.Root.SetActive(value: false);
				}
			}
		}
	}
}
