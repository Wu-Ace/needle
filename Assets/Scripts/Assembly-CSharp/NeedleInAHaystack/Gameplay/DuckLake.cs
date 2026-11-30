using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class DuckLake : MonoBehaviour
	{
		[SerializeField]
		private Vector2 radii = new Vector2(8f, 11f);

		private readonly Dictionary<uint, GameObject> floats = new Dictionary<uint, GameObject>();

		private readonly HashSet<uint> live = new HashSet<uint>();

		private readonly List<uint> expired = new List<uint>();

		private readonly Stack<GameObject> pool = new Stack<GameObject>();

		private MaterialPropertyBlock appearance;

		private HaystackDirector director;

		private static readonly List<DuckLake> activeLakes = new List<DuckLake>();

		public Vector2 Radii => radii;

		private void OnEnable()
		{
			if (!activeLakes.Contains(this))
			{
				activeLakes.Add(this);
			}
		}

		internal static bool IsSubmergedGround(Vector3 ground)
		{
			foreach (DuckLake activeLake in activeLakes)
			{
				if (!(activeLake == null) && activeLake.isActiveAndEnabled)
				{
					Vector3 vector = activeLake.transform.InverseTransformPoint(ground);
					if (vector.y <= 0.09f && Footprint(new Vector2(vector.x, vector.z), activeLake.radii) < 1.05f)
					{
						return true;
					}
				}
			}
			return false;
		}

		internal static bool ContainsFootContact(Vector3 worldPosition)
		{
			foreach (DuckLake activeLake in activeLakes)
			{
				if (!(activeLake == null) && activeLake.isActiveAndEnabled)
				{
					Vector3 vector = activeLake.transform.InverseTransformPoint(worldPosition);
					if (vector.y >= -2f && vector.y <= 0.09f && Footprint(new Vector2(vector.x, vector.z), activeLake.radii) < 0.98f)
					{
						return true;
					}
				}
			}
			return false;
		}

		private void Awake()
		{
			appearance = new MaterialPropertyBlock();
			if (GetComponent<LakeSplashEffects>() == null)
			{
				base.gameObject.AddComponent<LakeSplashEffects>();
			}
		}

		public static float ShoreRadius(float angle)
		{
			return 1f + 0.10f * Mathf.Sin(angle * 2f + 0.8f) + 0.045f * Mathf.Cos(angle * 7f + 0.3f);
		}

		public static float Footprint(Vector2 offset, Vector2 radius)
		{
			Vector2 vector = new Vector2(offset.x / Mathf.Max(0.1f, radius.x), offset.y / Mathf.Max(0.1f, radius.y));
			return vector.magnitude / ShoreRadius(Mathf.Atan2(vector.y, vector.x));
		}

		public static int Credits(int units, int unitValue, long currentCash)
		{
			return CrewCashPolicy.Room(currentCash, (long)Math.Max(0, units) * (long)Math.Max(0, unitValue));
		}

		public bool ContainsDuck(Vector3 worldPosition)
		{
			Vector3 vector = base.transform.InverseTransformPoint(worldPosition);
			if (vector.y >= -0.65f && vector.y <= 0.25f)
			{
				return Footprint(new Vector2(vector.x, vector.z), radii) < 0.91f;
			}
			return false;
		}

		public Vector3 SurfacePoint(Vector3 worldPosition)
		{
			Vector3 position = base.transform.InverseTransformPoint(worldPosition);
			float num = Footprint(new Vector2(position.x, position.z), radii);
			if (num > 0.85f)
			{
				position.x *= 0.85f / num;
				position.z *= 0.85f / num;
			}
			position.y = 0.005f;
			return base.transform.TransformPoint(position);
		}

		private void LateUpdate()
		{
			if (director == null)
			{
				director = HaystackDirector.ActiveLocalDirector;
			}
			if (director == null || !director.IsSpawned || !director.IsDuckLevel || director.gameObject.scene != base.gameObject.scene)
			{
				RecycleAll();
				return;
			}
			live.Clear();
			double lakeTime = director.LakeTime;
			foreach (DuckLakeFloat lakeDuck in director.LakeDucks)
			{
				if (lakeDuck.ExpiresAt <= lakeTime)
				{
					continue;
				}
				live.Add(lakeDuck.Id);
				if (!floats.TryGetValue(lakeDuck.Id, out var value))
				{
					value = ((pool.Count > 0) ? pool.Pop() : DuckPileAssets.CreateVisual(goose: false));
					if (value == null)
					{
						continue;
					}
					value.transform.SetParent(base.transform, worldPositionStays: true);
					value.name = "Floating duck";
					Renderer[] componentsInChildren = value.GetComponentsInChildren<Renderer>();
					foreach (Renderer obj in componentsInChildren)
					{
						obj.shadowCastingMode = ShadowCastingMode.On;
						appearance.Clear();
						appearance.SetFloat("_Goose", 0f);
						appearance.SetFloat("_Rarity", (int)lakeDuck.Rarity);
						obj.SetPropertyBlock(appearance);
					}
					value.SetActive(value: true);
					floats.Add(lakeDuck.Id, value);
				}
				float num = (float)(18.0 - (lakeDuck.ExpiresAt - lakeTime));
				float num2 = (float)lakeDuck.Id * 1.31f;
				Vector3 vector = new Vector3(Mathf.Sin(num * 0.12f + num2), 0f, Mathf.Cos(num * 0.1f + num2)) * 0.38f;
				Vector3 vector2 = SurfacePoint(lakeDuck.Position + vector);
				Quaternion quaternion = Quaternion.Euler(Mathf.Sin(num * 1.4f + num2) * 2f, lakeDuck.Yaw + Mathf.Sin(num * 0.21f + num2) * 12f, Mathf.Cos(num * 1.1f + num2) * 2f);
				float num3 = lakeDuck.Size * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)(lakeDuck.ExpiresAt - lakeTime)));
				value.transform.SetPositionAndRotation(vector2 + Vector3.up * (Mathf.Sin(num * 1.8f + num2) * 0.025f - 0.035f) - quaternion * Vector3.forward * (num3 * 0.5f), quaternion);
				value.transform.localScale = Vector3.one * num3;
			}
			expired.Clear();
			foreach (KeyValuePair<uint, GameObject> @float in floats)
			{
				if (!live.Contains(@float.Key))
				{
					expired.Add(@float.Key);
				}
			}
			foreach (uint item in expired)
			{
				GameObject gameObject = floats[item];
				gameObject.SetActive(value: false);
				pool.Push(gameObject);
				floats.Remove(item);
			}
		}

		private void RecycleAll()
		{
			foreach (GameObject value in floats.Values)
			{
				if (value != null)
				{
					value.SetActive(value: false);
					pool.Push(value);
				}
			}
			floats.Clear();
		}

		private void OnDisable()
		{
			activeLakes.Remove(this);
			RecycleAll();
		}
	}
}

