using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class WildlifePlayArea
	{
		private readonly List<Plane> walls = new List<Plane>();

		internal Vector3 Center { get; private set; }

		internal float Radius { get; private set; }

		internal float FarthestWallDistance { get; private set; }

		internal bool HasFence => walls.Count >= 3;

		internal static WildlifePlayArea Capture(Vector3 fallbackCenter, float fallbackRadius)
		{
			GameObject gameObject = GameObject.Find("Play Area Fence");
			return FromWalls((gameObject != null) ? gameObject.GetComponentsInChildren<BoxCollider>(includeInactive: true) : Array.Empty<BoxCollider>(), fallbackCenter, fallbackRadius);
		}

		internal static WildlifePlayArea FromWalls(BoxCollider[] colliders, Vector3 fallbackCenter, float fallbackRadius)
		{
			WildlifePlayArea wildlifePlayArea = new WildlifePlayArea
			{
				Center = fallbackCenter,
				Radius = fallbackRadius
			};
			Vector3 zero = Vector3.zero;
			int num = 0;
			BoxCollider[] array = colliders;
			foreach (BoxCollider boxCollider in array)
			{
				if (boxCollider != null && boxCollider.name.Contains("Fence Safety Wall"))
				{
					zero += boxCollider.transform.TransformPoint(boxCollider.center);
					num++;
				}
			}
			if (num < 3)
			{
				return wildlifePlayArea;
			}
			wildlifePlayArea.Center = zero / num;
			wildlifePlayArea.Radius = float.PositiveInfinity;
			array = colliders;
			foreach (BoxCollider boxCollider2 in array)
			{
				if (!(boxCollider2 == null) && boxCollider2.name.Contains("Fence Safety Wall"))
				{
					Vector3 vector = boxCollider2.transform.TransformPoint(boxCollider2.center);
					Vector3 vector2 = boxCollider2.transform.TransformVector(boxCollider2.size * 0.5f);
					wildlifePlayArea.FarthestWallDistance = Mathf.Max(wildlifePlayArea.FarthestWallDistance, Vector3.ProjectOnPlane(vector - fallbackCenter, Vector3.up).magnitude + Vector3.ProjectOnPlane(vector2, Vector3.up).magnitude);
					Vector3 vector3 = Vector3.ProjectOnPlane(boxCollider2.transform.forward, Vector3.up).normalized;
					if (Vector3.Dot(vector3, wildlifePlayArea.Center - vector) < 0f)
					{
						vector3 = -vector3;
					}
					Vector3 vector4 = boxCollider2.size * 0.5f;
					float num2 = Mathf.Abs(Vector3.Dot(vector3, boxCollider2.transform.TransformVector(Vector3.right * vector4.x))) + Mathf.Abs(Vector3.Dot(vector3, boxCollider2.transform.TransformVector(Vector3.up * vector4.y))) + Mathf.Abs(Vector3.Dot(vector3, boxCollider2.transform.TransformVector(Vector3.forward * vector4.z)));
					Plane item = new Plane(vector3, vector + vector3 * num2);
					wildlifePlayArea.walls.Add(item);
					wildlifePlayArea.Radius = Mathf.Min(wildlifePlayArea.Radius, item.GetDistanceToPoint(wildlifePlayArea.Center));
				}
			}
			wildlifePlayArea.Radius = Mathf.Max(0f, wildlifePlayArea.Radius);
			return wildlifePlayArea;
		}

		internal bool Contains(Vector3 point, float inset)
		{
			if (!HasFence)
			{
				return false;
			}
			foreach (Plane wall in walls)
			{
				if (wall.GetDistanceToPoint(point) < inset)
				{
					return false;
				}
			}
			return true;
		}

		internal Vector3 NearestInside(Vector3 point, float inset)
		{
			if (!HasFence)
			{
				return point;
			}
			for (int i = 0; i < 4; i++)
			{
				bool flag = false;
				foreach (Plane wall in walls)
				{
					float distanceToPoint = wall.GetDistanceToPoint(point);
					if (!(distanceToPoint >= inset))
					{
						Vector3 normalized = Vector3.ProjectOnPlane(wall.normal, Vector3.up).normalized;
						if (!(normalized.sqrMagnitude < 0.5f))
						{
							point += normalized * (inset - distanceToPoint);
							flag = true;
						}
					}
				}
				if (!flag)
				{
					break;
				}
			}
			if (!Contains(point, inset * 0.5f))
			{
				return Clamp(point, inset);
			}
			return point;
		}

		internal Vector3 Clamp(Vector3 point, float inset)
		{
			Vector3 vector = Vector3.ProjectOnPlane(point - Center, Vector3.up);
			Vector3 result = Center + Vector3.ClampMagnitude(vector, Mathf.Max(0f, Radius - inset));
			result.y = point.y;
			return result;
		}

		internal Vector3 PointNearBoundary(float angle, float inset)
		{
			Vector3 vector = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
			float num = float.PositiveInfinity;
			foreach (Plane wall in walls)
			{
				float num2 = 0f - Vector3.Dot(wall.normal, vector);
				if (num2 > 0.0001f)
				{
					num = Mathf.Min(num, Mathf.Max(0f, wall.GetDistanceToPoint(Center) - inset) / num2);
				}
			}
			return Center + vector * (float.IsFinite(num) ? num : 0f);
		}
	}
}
