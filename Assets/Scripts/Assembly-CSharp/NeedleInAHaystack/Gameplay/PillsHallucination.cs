using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class PillsHallucination : MonoBehaviour
	{
		private sealed class Falling
		{
			public GameObject Root;

			public Vector3 Velocity;

			public float GroundY;

			public bool Landed;

			public Quaternion LandedRotation;

			public float Length;
		}

		private const int MaximumNeedles = 30;

		private const float StartsAt = 0.5f;

		private const float SlowestInterval = 3f;

		private const float FastestInterval = 0.3f;

		private const float Gravity = 16f;

		private const float NeedleScale = 4.4f;

		private const float StreamerRainStartsAt = 0.8f;

		private const float ReachDistance = 4.5f;

		private const float AimRadius = 0.45f;

		private readonly List<Falling> needles = new List<Falling>();

		private HaystackDirector director;

		private float nextSpawn;

		private bool seenNeedleRain;

		private bool wasActive;

		internal void Configure(HaystackDirector source)
		{
			director = source;
		}

		private void Update()
		{
			PhysicsPlayerController physicsPlayerController = LocalPlayer();
			float num = ((director != null && director.IsSpawned && director.NetworkManager != null) ? director.PillEffectProgress(director.NetworkManager.LocalClientId) : (-1f));
			bool pillTrip = num >= 0.5f && num < 1f;
			float num2 = ((director != null) ? director.StreamerNeedleRainProgress : (-1f));
			float num3 = ((num2 >= 0f) ? Mathf.Max(num, Mathf.Lerp(0.8f, 0.995f, num2)) : num);
			if (!(num3 >= 0.5f) || !(num3 < 1f) || !(physicsPlayerController != null) || physicsPlayerController.IsCollapsed || RoyaleSession.IsActive)
			{
				if (wasActive || needles.Count > 0)
				{
					PoofAll();
				}
				wasActive = false;
				return;
			}
			wasActive = true;
			float t = Mathf.InverseLerp(0.5f, 1f, num3);
			int num4 = Mathf.RoundToInt(Mathf.Lerp(3f, 30f, t));
			if (Time.time >= nextSpawn && needles.Count < num4)
			{
				nextSpawn = Time.time + Mathf.Lerp(3f, 0.3f, t) * UnityEngine.Random.Range(0.6f, 1.4f);
				Spawn(physicsPlayerController.transform.position, pillTrip);
			}
			Animate();
			if (physicsPlayerController.WasInteractOrGrabPressedOwner() && physicsPlayerController.ViewCamera != null)
			{
				TryPoofAimed(physicsPlayerController.ViewCamera.transform);
			}
		}

		private static PhysicsPlayerController LocalPlayer()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			NetworkObject networkObject = ((singleton != null && singleton.LocalClient != null) ? singleton.LocalClient.PlayerObject : null);
			if (!(networkObject != null))
			{
				return null;
			}
			return networkObject.GetComponent<PhysicsPlayerController>();
		}

		private void Spawn(Vector3 around, bool pillTrip)
		{
			if (!seenNeedleRain & pillTrip)
			{
				seenNeedleRain = true;
				SteamAchievementService.FindOrCreate()?.Unlock(NeedleAchievement.SeeingThings);
			}
			float f = UnityEngine.Random.Range(0f, MathF.PI * 2f);
			float num = UnityEngine.Random.Range(3f, 16f);
			if (Physics.Raycast(around + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * num + Vector3.up * 40f, Vector3.down, out var hitInfo, 80f, -1, QueryTriggerInteraction.Ignore))
			{
				GameObject gameObject = HayInventoryWorldItem.CreateObjectiveModelVisual(goose: false);
				gameObject.name = "Pill hallucination needle";
				Collider[] componentsInChildren = gameObject.GetComponentsInChildren<Collider>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					UnityEngine.Object.Destroy(componentsInChildren[i]);
				}
				gameObject.transform.localScale = Vector3.one * 4.4f;
				Quaternion quaternion = Quaternion.Euler(UnityEngine.Random.Range(-18f, 18f), UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(-18f, 18f)) * Quaternion.Euler(90f, 0f, 0f);
				gameObject.transform.SetPositionAndRotation(hitInfo.point + Vector3.up * UnityEngine.Random.Range(14f, 24f), quaternion);
				float length = EstimateLength(gameObject);
				needles.Add(new Falling
				{
					Root = gameObject,
					GroundY = hitInfo.point.y,
					Velocity = Vector3.down * UnityEngine.Random.Range(1f, 4f),
					LandedRotation = quaternion,
					Length = length
				});
			}
		}

		private static float EstimateLength(GameObject root)
		{
			Renderer[] componentsInChildren = root.GetComponentsInChildren<Renderer>();
			if (componentsInChildren.Length == 0)
			{
				return 1f;
			}
			Bounds bounds = componentsInChildren[0].bounds;
			Renderer[] array = componentsInChildren;
			foreach (Renderer renderer in array)
			{
				bounds.Encapsulate(renderer.bounds);
			}
			return Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
		}

		private void Animate()
		{
			float deltaTime = Time.deltaTime;
			for (int num = needles.Count - 1; num >= 0; num--)
			{
				Falling falling = needles[num];
				if (falling.Root == null)
				{
					needles.RemoveAt(num);
				}
				else if (!falling.Landed)
				{
					falling.Velocity += Vector3.down * 16f * deltaTime;
					Vector3 position = falling.Root.transform.position + falling.Velocity * deltaTime;
					if (position.y - falling.Length * 0.5f <= falling.GroundY - falling.Length * 0.3f)
					{
						position.y = falling.GroundY + falling.Length * 0.2f;
						falling.Landed = true;
					}
					falling.Root.transform.position = position;
				}
			}
		}

		private void TryPoofAimed(Transform eye)
		{
			Ray ray = new Ray(eye.position, eye.forward);
			Falling falling = null;
			float num = float.PositiveInfinity;
			foreach (Falling needle in needles)
			{
				if (!(needle.Root == null))
				{
					Vector3 position = needle.Root.transform.position;
					Vector3 vector = needle.Root.transform.forward * (needle.Length * 0.5f);
					Vector3 vector2 = ClosestOnSegment(position - vector, position + vector, ray);
					float num2 = Vector3.Dot(vector2 - ray.origin, ray.direction);
					if (!(num2 < 0f) && !(num2 > 4.5f) && !(Vector3.Distance(ray.origin + ray.direction * num2, vector2) > 0.45f) && !(num2 >= num))
					{
						falling = needle;
						num = num2;
					}
				}
			}
			if (falling != null)
			{
				Poof(falling);
				needles.Remove(falling);
			}
		}

		private static Vector3 ClosestOnSegment(Vector3 a, Vector3 b, Ray ray)
		{
			Vector3 result = a;
			float num = float.PositiveInfinity;
			for (int i = 0; i <= 16; i++)
			{
				Vector3 vector = Vector3.Lerp(a, b, (float)i / 16f);
				float num2 = Mathf.Max(0f, Vector3.Dot(vector - ray.origin, ray.direction));
				float sqrMagnitude = (ray.origin + ray.direction * num2 - vector).sqrMagnitude;
				if (sqrMagnitude < num)
				{
					num = sqrMagnitude;
					result = vector;
				}
			}
			return result;
		}

		private void PoofAll()
		{
			foreach (Falling needle in needles)
			{
				Poof(needle);
			}
			needles.Clear();
		}

		private static void Poof(Falling needle)
		{
			if (needle?.Root == null)
			{
				return;
			}
			GameObject gameObject = global::RecoveryArt.LoadModel("VFX/Special/GnomeRelocationSmoke");
			if (gameObject != null)
			{
				GameObject obj = UnityEngine.Object.Instantiate(gameObject);
				AuthoredParticleBurst component = obj.GetComponent<AuthoredParticleBurst>();
				if (component != null)
				{
					component.Play(needle.Root.transform.position, Vector3.up, Mathf.Max(0.6f, needle.Length * 0.6f), 1f);
				}
				UnityEngine.Object.Destroy(obj, 3f);
			}
			UnityEngine.Object.Destroy(needle.Root);
		}

		private void OnDestroy()
		{
			PoofAll();
		}
	}
}
