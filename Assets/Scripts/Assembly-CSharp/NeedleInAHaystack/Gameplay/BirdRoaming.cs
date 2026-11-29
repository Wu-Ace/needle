using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack.Gameplay
{
	internal static class BirdRoaming
	{
		internal const float CruiseFlapSpeed = 7.5f;

		internal const float SwoopFlapSpeed = 10.5f;

		internal const float MinimumCruiseHeight = 6f;

		internal const float MaximumCruiseHeight = 9f;

		internal static Vector3 TakeoffDirection(Vector3 heading, Vector3 fallback)
		{
			Vector3 vector = Vector3.ProjectOnPlane(heading, Vector3.up);
			if (vector.sqrMagnitude < 0.0001f)
			{
				vector = Vector3.ProjectOnPlane(fallback, Vector3.up);
			}
			if (vector.sqrMagnitude < 0.0001f)
			{
				vector = Vector3.forward;
			}
			return (vector.normalized + Vector3.up * 0.8f).normalized;
		}

		internal static bool IsPlayerBoundary(Collider collider)
		{
			if (collider != null)
			{
				if (!(collider.name == "Fence Safety Wall"))
				{
					return collider.name.StartsWith("Edge Wall", StringComparison.Ordinal);
				}
				return true;
			}
			return false;
		}

		internal static float GroundHeight(Terrain[] terrains, Vector3 position, float fallback)
		{
			foreach (Terrain terrain in terrains)
			{
				if (!(terrain == null) && !(terrain.terrainData == null))
				{
					Vector3 vector = position - terrain.transform.position;
					Vector3 size = terrain.terrainData.size;
					if (!(vector.x < 0f) && !(vector.z < 0f) && !(vector.x > size.x) && !(vector.z > size.z))
					{
						return terrain.transform.position.y + terrain.SampleHeight(position);
					}
				}
			}
			return fallback;
		}

		internal static Vector3 CruiseDirection(Vector3 direction, Vector3 fallback)
		{
			Vector3 vector = Vector3.ProjectOnPlane(direction, Vector3.up);
			if (vector.sqrMagnitude < 0.0001f)
			{
				vector = Vector3.ProjectOnPlane(fallback, Vector3.up);
			}
			if (vector.sqrMagnitude < 0.0001f)
			{
				vector = Vector3.forward;
			}
			float num = Mathf.Clamp(direction.normalized.y, -0.4226f, 0.4226f);
			return vector.normalized * Mathf.Sqrt(1f - num * num) + Vector3.up * num;
		}

		internal static Bounds MapBounds(Scene scene, Vector3 fallbackCenter)
		{
			Bounds result = new Bounds(fallbackCenter, new Vector3(224f, 0f, 224f));
			bool flag = false;
			Terrain[] activeTerrains = Terrain.activeTerrains;
			foreach (Terrain terrain in activeTerrains)
			{
				if (!(terrain == null) && !(terrain.terrainData == null) && !(terrain.gameObject.scene != scene))
				{
					Bounds bounds = terrain.terrainData.bounds;
					bounds.center += terrain.transform.position;
					if (!flag)
					{
						result = bounds;
						flag = true;
					}
					else
					{
						result.Encapsulate(bounds);
					}
				}
			}
			return result;
		}

		internal static Vector3 RandomPoint(Bounds bounds, System.Random random)
		{
			float num = Mathf.Min(12f, Mathf.Min(bounds.size.x, bounds.size.z) * 0.08f);
			return new Vector3(Mathf.Lerp(bounds.min.x + num, bounds.max.x - num, (float)random.NextDouble()), bounds.min.y + Mathf.Lerp(6f, 9f, (float)random.NextDouble()), Mathf.Lerp(bounds.min.z + num, bounds.max.z - num, (float)random.NextDouble()));
		}

		internal static Vector3 NextDestination(Bounds bounds, Vector3 position, Vector3 heading, System.Random random)
		{
			float b = Mathf.Min(75f, Mathf.Min(bounds.size.x, bounds.size.z) * 0.25f);
			Vector3 result = RandomPoint(bounds, random);
			float num = float.NegativeInfinity;
			Vector3 normalized = Vector3.ProjectOnPlane(heading, Vector3.up).normalized;
			for (int i = 0; i < 12; i++)
			{
				Vector3 vector = RandomPoint(bounds, random);
				Vector3 vector2 = Vector3.ProjectOnPlane(vector - position, Vector3.up);
				float num2 = Mathf.Min(vector2.magnitude / Mathf.Max(1f, b), 1f) * 2f + Vector3.Dot(normalized, vector2.normalized) + (float)random.NextDouble() * 1.5f;
				if (!(num2 <= num))
				{
					result = vector;
					num = num2;
				}
			}
			return result;
		}
	}
}
