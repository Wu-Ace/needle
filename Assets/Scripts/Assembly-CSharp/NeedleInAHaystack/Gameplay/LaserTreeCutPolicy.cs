using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class LaserTreeCutPolicy
	{
		internal const int BurnTicks = 4;

		internal const double BurnGapSeconds = 0.25;

		internal const float ReachSlack = 0.6f;

		internal const float MinimumCutHeight = 0.35f;

		internal const float FadeStartSeconds = 4f;

		internal const float LifetimeSeconds = 5.2f;

		internal const int MaximumSavedCuts = 4096;

		internal const float TrunkTopCutShare = 0.9f;

		internal const float AimAllowancePerMetre = 0.01f;

		internal const float MaximumAimAllowance = 0.5f;

		internal const float CrownHitShare = 0.7f;

		internal static int Key(Vector3 world)
		{
			return Key(Mathf.RoundToInt(world.x * 10f), Mathf.RoundToInt(world.z * 10f));
		}

		internal static int Key(int decimetresX, int decimetresZ)
		{
			return (Mathf.Clamp(decimetresX, -32768, 32767) << 16) | (Mathf.Clamp(decimetresZ, -32768, 32767) & 0xFFFF);
		}

		internal static bool TryIntersectTrunk(Ray ray, float maxDistance, Vector3 basePosition, float radius, float trunkTop, out float distance, out float height)
		{
			distance = 0f;
			height = 0f;
			Vector3 direction = ray.direction;
			if (direction.sqrMagnitude < 1E-08f || radius <= 0f || maxDistance <= 0f)
			{
				return false;
			}
			direction.Normalize();
			float num = ray.origin.x - basePosition.x;
			float num2 = ray.origin.z - basePosition.z;
			float num3 = direction.x * direction.x + direction.z * direction.z;
			float num4 = num * num + num2 * num2 - radius * radius;
			float num5 = 0f;
			float num6 = maxDistance;
			if (num3 < 1E-08f)
			{
				if (num4 > 0f)
				{
					return false;
				}
			}
			else
			{
				float num7 = 2f * (num * direction.x + num2 * direction.z);
				float num8 = num7 * num7 - 4f * num3 * num4;
				if (num8 < 0f)
				{
					return false;
				}
				float num9 = Mathf.Sqrt(num8);
				num5 = Mathf.Max(num5, (0f - num7 - num9) / (2f * num3));
				num6 = Mathf.Min(num6, (0f - num7 + num9) / (2f * num3));
			}
			float num10 = basePosition.y - 0.25f;
			float num11 = basePosition.y + Mathf.Max(0f, trunkTop);
			if (Mathf.Abs(direction.y) < 1E-06f)
			{
				if (ray.origin.y < num10 || ray.origin.y > num11)
				{
					return false;
				}
			}
			else
			{
				float a = (num10 - ray.origin.y) / direction.y;
				float b = (num11 - ray.origin.y) / direction.y;
				num5 = Mathf.Max(num5, Mathf.Min(a, b));
				num6 = Mathf.Min(num6, Mathf.Max(a, b));
			}
			if (num5 > num6)
			{
				return false;
			}
			distance = num5;
			height = ray.origin.y + direction.y * num5 - basePosition.y;
			return true;
		}

		internal static float ClampCutHeight(float height, float trunkTop)
		{
			return Mathf.Clamp(height, 0.35f, Mathf.Max(0.35f, trunkTop * 0.9f));
		}

		internal static float AimAllowance(float distance)
		{
			return Mathf.Clamp(distance * 0.01f, 0f, 0.5f);
		}

		internal static bool TryIntersectTree(Ray ray, float maxDistance, Vector3 trunkFoot, float trunkRadius, float trunkTop, float crownRadius, float crownBottom, float treeHeight, out float distance, out float height)
		{
			float num = AimAllowance(new Vector2(trunkFoot.x - ray.origin.x, trunkFoot.z - ray.origin.z).magnitude);
			bool flag = TryIntersectTrunk(ray, maxDistance, trunkFoot, trunkRadius + num, trunkTop, out distance, out height);
			float num2 = crownRadius * 0.7f;
			if (num2 <= trunkRadius || treeHeight <= Mathf.Max(trunkTop, crownBottom))
			{
				return flag;
			}
			float num3 = Mathf.Max(trunkTop, crownBottom);
			if (!TryIntersectTrunk(ray, maxDistance, trunkFoot + Vector3.up * num3, num2 + num, treeHeight - num3, out var distance2, out var height2))
			{
				return flag;
			}
			if (flag && distance <= distance2)
			{
				return true;
			}
			distance = distance2;
			height = height2 + num3;
			return true;
		}

		internal static int NextBurnTicks(int heldTree, int heldTicks, int tree)
		{
			if (tree != heldTree)
			{
				return 1;
			}
			return heldTicks + 1;
		}

		internal static float FallYaw(Vector3 beamDirection, Vector3 shooter, Vector3 tree)
		{
			Vector3 vector = new Vector3(beamDirection.x, 0f, beamDirection.z);
			if (vector.sqrMagnitude < 0.04f * Mathf.Max(1E-06f, beamDirection.sqrMagnitude))
			{
				vector = new Vector3(tree.x - shooter.x, 0f, tree.z - shooter.z);
			}
			if (vector.sqrMagnitude < 1E-06f)
			{
				vector = Vector3.forward;
			}
			return Mathf.Atan2(vector.x, vector.z) * 57.29578f;
		}

		internal static Vector3 FallDirection(float yaw)
		{
			return new Vector3(Mathf.Sin(yaw * (MathF.PI / 180f)), 0f, Mathf.Cos(yaw * (MathF.PI / 180f)));
		}

		internal static float FallSeconds(float length)
		{
			return Mathf.Clamp(1.1f + length * 0.05f, 1.2f, 2.2f);
		}

		internal static float RestAngle(float hingeHeight, float crownGroundHeight, float length)
		{
			return Mathf.Acos(Mathf.Clamp((crownGroundHeight - hingeHeight) / Mathf.Max(1f, length), -0.4f, 0.4f)) * 57.29578f;
		}

		internal static float FallAngle(float age, float fallSeconds, float restAngle)
		{
			if (age <= 0f)
			{
				return 0f;
			}
			if (age < fallSeconds)
			{
				return restAngle * Mathf.Pow(age / fallSeconds, 2.2f);
			}
			float num = (age - fallSeconds) / 0.45f;
			if (num >= 1f)
			{
				return restAngle;
			}
			return restAngle - 6f * Mathf.Abs(Mathf.Sin(num * MathF.PI)) * Mathf.Exp(-3f * num);
		}

		internal static float FadeScale(float age)
		{
			return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 5.2f, age));
		}

		internal static float EmberGlow(float age)
		{
			return 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / 1.8f));
		}

		internal static List<int> SanitizeSaved(IReadOnlyList<int> saved)
		{
			List<int> list = new List<int>();
			if (saved == null)
			{
				return list;
			}
			HashSet<int> hashSet = new HashSet<int>();
			for (int i = 0; i < saved.Count; i++)
			{
				if (list.Count >= 4096)
				{
					break;
				}
				if (hashSet.Add(saved[i]))
				{
					list.Add(saved[i]);
				}
			}
			return list;
		}
	}
}
