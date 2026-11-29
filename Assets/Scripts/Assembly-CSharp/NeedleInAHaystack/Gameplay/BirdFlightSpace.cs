using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class BirdFlightSpace
	{
		private const float CellSize = 24f;

		internal const float Clearance = 1f;

		private readonly Dictionary<Vector2Int, List<Bounds>> cells = new Dictionary<Vector2Int, List<Bounds>>();

		private readonly Dictionary<GameObject, Bounds> prefabBounds = new Dictionary<GameObject, Bounds>();

		private readonly Dictionary<ProceduralNatureRenderer, object> sources = new Dictionary<ProceduralNatureRenderer, object>();

		private readonly HaystackDirector director;

		private readonly Terrain[] terrains;

		private ProceduralNatureRenderer[] renderers;

		internal WildlifePlayArea PlayArea { get; private set; }

		internal int ObstacleCount { get; private set; }

		internal BirdFlightSpace(HaystackDirector owner, Terrain[] terrainTiles)
		{
			director = owner;
			terrains = terrainTiles;
			PlayArea = WildlifePlayArea.Capture(owner.DomeCenterWorld, 70f);
			renderers = Object.FindObjectsByType<ProceduralNatureRenderer>(FindObjectsSortMode.None);
			Refresh();
		}

		internal void Refresh()
		{
			if (!PlayArea.HasFence)
			{
				PlayArea = WildlifePlayArea.Capture(director.DomeCenterWorld, 70f);
			}
			bool flag = sources.Count == 0;
			ProceduralNatureRenderer[] array = renderers;
			foreach (ProceduralNatureRenderer proceduralNatureRenderer in array)
			{
				if (proceduralNatureRenderer != null && !proceduralNatureRenderer.RepresentsGrass && (!sources.TryGetValue(proceduralNatureRenderer, out var value) || value != proceduralNatureRenderer.CurrentPlacements))
				{
					flag = true;
				}
			}
			if (!flag)
			{
				return;
			}
			cells.Clear();
			sources.Clear();
			ObstacleCount = 0;
			array = renderers;
			foreach (ProceduralNatureRenderer proceduralNatureRenderer2 in array)
			{
				if (proceduralNatureRenderer2 == null || !proceduralNatureRenderer2.isActiveAndEnabled || proceduralNatureRenderer2.RepresentsGrass)
				{
					continue;
				}
				IReadOnlyList<ProceduralNaturePlacement> currentPlacements = proceduralNatureRenderer2.CurrentPlacements;
				IReadOnlyList<GameObject> currentPrefabs = proceduralNatureRenderer2.CurrentPrefabs;
				sources[proceduralNatureRenderer2] = currentPlacements;
				if (currentPlacements == null || currentPrefabs == null)
				{
					continue;
				}
				foreach (ProceduralNaturePlacement item in currentPlacements)
				{
					if (item.PrefabIndex < 0 || item.PrefabIndex >= currentPrefabs.Count)
					{
						continue;
					}
					GameObject gameObject = currentPrefabs[item.PrefabIndex];
					if (gameObject == null)
					{
						continue;
					}
					if (!prefabBounds.TryGetValue(gameObject, out var value2))
					{
						bool flag2 = false;
						value2 = default;
						Renderer[] componentsInChildren = gameObject.GetComponentsInChildren<Renderer>(includeInactive: true);
						foreach (Renderer renderer in componentsInChildren)
						{
							Bounds bounds = TransformBounds(renderer.localBounds, gameObject.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix);
							if (!flag2)
							{
								value2 = bounds;
								flag2 = true;
							}
							else
							{
								value2.Encapsulate(bounds);
							}
						}
						prefabBounds[gameObject] = value2;
					}
					Bounds bounds2 = TransformBounds(value2, Matrix4x4.TRS(item.Position, item.Rotation, item.Scale));
					if (!(bounds2.size.y < 0.8f))
					{
						AddObstacle(bounds2);
					}
				}
			}
		}

		internal static Bounds TransformBounds(Bounds local, Matrix4x4 matrix)
		{
			Vector3 vector = matrix.MultiplyVector(Vector3.right * local.extents.x);
			Vector3 vector2 = matrix.MultiplyVector(Vector3.up * local.extents.y);
			Vector3 vector3 = matrix.MultiplyVector(Vector3.forward * local.extents.z);
			return new Bounds(size: new Vector3(Mathf.Abs(vector.x) + Mathf.Abs(vector2.x) + Mathf.Abs(vector3.x), Mathf.Abs(vector.y) + Mathf.Abs(vector2.y) + Mathf.Abs(vector3.y), Mathf.Abs(vector.z) + Mathf.Abs(vector2.z) + Mathf.Abs(vector3.z)) * 2f, center: matrix.MultiplyPoint3x4(local.center));
		}

		private void AddObstacle(Bounds bounds)
		{
			ObstacleCount++;
			Vector2Int vector2Int = Cell(bounds.min);
			Vector2Int vector2Int2 = Cell(bounds.max);
			for (int i = vector2Int.x; i <= vector2Int2.x; i++)
			{
				for (int j = vector2Int.y; j <= vector2Int2.y; j++)
				{
					Vector2Int key = new Vector2Int(i, j);
					if (!cells.TryGetValue(key, out var value))
					{
						cells.Add(key, value = new List<Bounds>());
					}
					value.Add(bounds);
				}
			}
		}

		private static Vector2Int Cell(Vector3 point)
		{
			return new Vector2Int(Mathf.FloorToInt(point.x / 24f), Mathf.FloorToInt(point.z / 24f));
		}

		internal bool IntersectsVegetation(Bounds volume)
		{
			Vector2Int vector2Int = Cell(volume.min);
			Vector2Int vector2Int2 = Cell(volume.max);
			for (int i = vector2Int.x; i <= vector2Int2.x; i++)
			{
				for (int j = vector2Int.y; j <= vector2Int2.y; j++)
				{
					if (!cells.TryGetValue(new Vector2Int(i, j), out var value))
					{
						continue;
					}
					foreach (Bounds item in value)
					{
						if (item.Intersects(volume))
						{
							return true;
						}
					}
				}
			}
			return false;
		}

		internal float Ground(Vector3 point)
		{
			return BirdRoaming.GroundHeight(terrains, point, director.DomeCenterWorld.y);
		}

		internal float CruiseAltitude(Vector3 point, Vector3 ahead, float variation)
		{
			float a = Mathf.Max(Ground(point), Ground(ahead)) + 10f;
			Vector3 point2 = Vector3.Min(point, ahead) - Vector3.one * 14f;
			Vector3 point3 = Vector3.Max(point, ahead) + Vector3.one * 14f;
			Vector2Int vector2Int = Cell(point2);
			Vector2Int vector2Int2 = Cell(point3);
			for (int i = vector2Int.x; i <= vector2Int2.x; i++)
			{
				for (int j = vector2Int.y; j <= vector2Int2.y; j++)
				{
					if (!cells.TryGetValue(new Vector2Int(i, j), out var value))
					{
						continue;
					}
					foreach (Bounds item in value)
					{
						if (item.max.x >= point2.x && item.min.x <= point3.x && item.max.z >= point2.z && item.min.z <= point3.z)
						{
							a = Mathf.Max(a, item.max.y + 2.5f);
						}
					}
				}
			}
			return Mathf.Max(a, director.DomeCenterWorld.y + director.DomeHeight + 3f) + variation;
		}

		internal bool Clear(Vector3 from, Vector3 to, float radius = 1f, bool escaping = false)
		{
			if (IntersectsDome(from, to, director.DomeCenterWorld, director.DomeRadius, director.DomeHeight, radius))
			{
				Vector3 b = new Vector3(1f / (director.DomeRadius + radius), 1f / (director.DomeHeight + radius), 1f / (director.DomeRadius + radius));
				float sqrMagnitude = Vector3.Scale(from - director.DomeCenterWorld, b).sqrMagnitude;
				float sqrMagnitude2 = Vector3.Scale(to - director.DomeCenterWorld, b).sqrMagnitude;
				if (!escaping || sqrMagnitude > 1f || sqrMagnitude2 <= sqrMagnitude)
				{
					return false;
				}
			}
			Vector3 vector = to - from;
			float magnitude = vector.magnitude;
			Ray ray = new Ray(from, (magnitude > 1E-05f) ? (vector / magnitude) : Vector3.up);
			Vector2Int vector2Int = Cell(Vector3.Min(from, to) - Vector3.one * radius);
			Vector2Int vector2Int2 = Cell(Vector3.Max(from, to) + Vector3.one * radius);
			for (int i = vector2Int.x; i <= vector2Int2.x; i++)
			{
				for (int j = vector2Int.y; j <= vector2Int2.y; j++)
				{
					if (!cells.TryGetValue(new Vector2Int(i, j), out var value))
					{
						continue;
					}
					foreach (Bounds item in value)
					{
						if (!escaping || !IsLeavingBounds(item, from, to, radius))
						{
							Bounds bounds = item;
							bounds.Expand(radius * 2f);
							if (bounds.Contains(from) || (bounds.IntersectRay(ray, out var distance) && distance <= magnitude))
							{
								return false;
							}
						}
					}
				}
			}
			return true;
		}

		internal static bool IsLeavingBounds(Bounds bounds, Vector3 from, Vector3 to, float radius)
		{
			bounds.Expand(radius * 2f);
			if (!bounds.Contains(from))
			{
				return false;
			}
			if (bounds.Contains(to))
			{
				return InteriorDepth(bounds, to) < InteriorDepth(bounds, from) - 0.0001f;
			}
			return true;
		}

		private static float InteriorDepth(Bounds bounds, Vector3 point)
		{
			Vector3 vector = point - bounds.min;
			Vector3 vector2 = bounds.max - point;
			return Mathf.Min(Mathf.Min(vector.x, vector2.x), Mathf.Min(Mathf.Min(vector.y, vector2.y), Mathf.Min(vector.z, vector2.z)));
		}

		internal static bool IntersectsDome(Vector3 from, Vector3 to, Vector3 center, float radius, float height, float clearance)
		{
			Vector3 b = new Vector3(1f / (radius + clearance), 1f / (height + clearance), 1f / (radius + clearance));
			Vector3 vector = Vector3.Scale(from - center, b);
			Vector3 vector2 = Vector3.Scale(to - from, b);
			float num = ((vector2.sqrMagnitude > 1E-05f) ? Mathf.Clamp01((0f - Vector3.Dot(vector, vector2)) / vector2.sqrMagnitude) : 0f);
			return (vector + vector2 * num).sqrMagnitude <= 1f;
		}

		internal bool IsDropColumn(Vector3 point)
		{
			if (!PlayArea.Contains(point, 8f))
			{
				return false;
			}
			Terrain[] array = terrains;
			foreach (Terrain terrain in array)
			{
				if (terrain == null || terrain.terrainData == null)
				{
					continue;
				}
				Vector3 vector = point - terrain.transform.position;
				Vector3 size = terrain.terrainData.size;
				if (!(vector.x < 0f) && !(vector.z < 0f) && !(vector.x > size.x) && !(vector.z > size.z))
				{
					if (!(terrain.terrainData.GetInterpolatedNormal(vector.x / size.x, vector.z / size.z).y < 0.8f))
					{
						break;
					}
					return false;
				}
			}
			if (Vector3.ProjectOnPlane(point - director.DomeCenterWorld, Vector3.up).sqrMagnitude < Mathf.Pow(director.DomeRadius + 4f, 2f))
			{
				return false;
			}
			Vector3 vector2 = new Vector3(point.x, Ground(point) + 0.7f, point.z);
			return Clear(vector2, vector2 + Vector3.up * 60f);
		}
	}
}
