using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class OilSprinklerPolicy
	{
		public enum Fluid : byte
		{
			None = 0,
			Water = 1,
			Oil = 2,
			Mixed = 3
		}

		public delegate bool PatchGround(Vector3 point, float radius, out float height);

		public const float Boost = 1.25f;

		public const int BoostPercent = 25;

		public const float Radius = 11f;

		public const float HeadHeight = 0.45f;

		public static readonly Vector3 PumpSize = new Vector3(1.4f, 3.3f, 3.2f);

		public static readonly Vector3 SprinklerSize = new Vector3(1f, 0.8f, 1f);

		public const float PumpOutletZ = 1.6f;

		public const float LegacySprinklerInletZ = 0.6f;

		public const int PatchCount = 6;

		public const float PatchMinRadius = 2.3f;

		public const float PatchMaxRadius = 2.9f;

		public const float FenceInsetMin = 6f;

		public const float FenceInsetMax = 12f;

		public const float PatchSpacing = 16f;

		public const float PumpPatchTolerance = 0.75f;

		public const float PumpSnapReach = 1.5f;

		private const int AttemptsPerPatch = 64;

		public const float OutlineMaximum = 1.19f;

		public const float LipInner = 0.86f;

		public const float LipCrest = 1.06f;

		public const float LipOuter = 1.34f;

		public const float SoakWidth = 1.1f;

		public const float GrassMargin = 0.45f;

		public const float GrassFeather = 0.5f;

		public const float StepPitch = 0.65f;

		public static bool Boosts(HayTool tool)
		{
			if (!AutomationBalance.IsHarvester(tool))
			{
				if (tool != HayTool.Generator)
				{
					return tool == HayTool.BalePress;
				}
				return true;
			}
			return true;
		}

		public static Vector3 Head(Vector3 pivot, Quaternion rotation)
		{
			return pivot + rotation * (Vector3.up * 0.45f);
		}

		public static float BoostAt(Vector3 machine, IReadOnlyList<Vector3> heads)
		{
			return BoostWithin(machine, heads, 11f, 1.25f);
		}

		public static float BoostWithin(Vector3 machine, IReadOnlyList<Vector3> heads, float radius, float boost)
		{
			if (heads == null)
			{
				return 1f;
			}
			for (int i = 0; i < heads.Count; i++)
			{
				if ((heads[i] - machine).sqrMagnitude <= radius * radius)
				{
					return boost;
				}
			}
			return 1f;
		}

		public static bool AcceptsPipeEnd(Vector3 direction)
		{
			return direction.y > -0.5f;
		}

		public static Pose AttachmentPose(Vector3 end, Vector3 direction, Quaternion pipeRotation)
		{
			Vector3 vector = ((direction.sqrMagnitude > 1E-06f) ? direction.normalized : Vector3.up);
			Vector3 vector2 = Vector3.ProjectOnPlane((Mathf.Abs(vector.y) > 0.9f) ? (pipeRotation * Vector3.forward) : Vector3.up, vector);
			if (vector2.sqrMagnitude < 0.0001f)
			{
				vector2 = Vector3.ProjectOnPlane(Vector3.forward, vector);
			}
			if (vector2.sqrMagnitude < 0.0001f)
			{
				vector2 = Vector3.ProjectOnPlane(Vector3.right, vector);
			}
			return new Pose(end, Quaternion.LookRotation(vector2.normalized, vector));
		}

		public static void LegacyInlet(Pose pose, out Vector3 position, out Vector3 direction)
		{
			position = pose.position + pose.rotation * new Vector3(0f, 0.35f, -0.6f);
			direction = pose.rotation * Vector3.back;
		}

		public static Fluid SourceFluid(HayTool tool)
		{
			return tool switch
			{
				HayTool.OilPump => Fluid.Oil, 
				HayTool.WaterPump => Fluid.Water, 
				_ => Fluid.None, 
			};
		}

		public static Fluid Combine(Fluid a, Fluid b)
		{
			if (a != b && b != Fluid.None)
			{
				if (a != Fluid.None)
				{
					return Fluid.Mixed;
				}
				return b;
			}
			return a;
		}

		public static Fluid[] NetworkFluids(IReadOnlyList<WaterNetwork.Piece> pieces, int[] components)
		{
			Dictionary<int, Fluid> dictionary = new Dictionary<int, Fluid>();
			for (int i = 0; i < pieces.Count; i++)
			{
				Fluid fluid = SourceFluid(pieces[i].Tool);
				if (fluid != Fluid.None)
				{
					dictionary[components[i]] = Combine(dictionary.TryGetValue(components[i], out var value) ? value : Fluid.None, fluid);
				}
			}
			Fluid[] array = new Fluid[pieces.Count];
			for (int j = 0; j < pieces.Count; j++)
			{
				array[j] = (dictionary.TryGetValue(components[j], out var value2) ? value2 : Fluid.None);
			}
			return array;
		}

		public static bool WouldMix(IReadOnlyList<WaterNetwork.Piece> pieces, WaterNetwork.Piece candidate)
		{
			Fluid num = SourceFluid(candidate.Tool);
			bool flag = num == Fluid.Water;
			bool flag2 = num == Fluid.Oil;
			for (int i = 0; i < pieces.Count; i++)
			{
				if (flag & flag2)
				{
					break;
				}
				Fluid fluid = SourceFluid(pieces[i].Tool);
				flag |= fluid == Fluid.Water;
				flag2 |= fluid == Fluid.Oil;
			}
			if (!flag || !flag2)
			{
				return false;
			}
			List<WaterNetwork.Piece> list = new List<WaterNetwork.Piece>(pieces.Count + 1);
			for (int j = 0; j < pieces.Count; j++)
			{
				list.Add(pieces[j]);
			}
			list.Add(candidate);
			int[] array = WaterNetwork.Components(list);
			int num2 = array[list.Count - 1];
			Fluid fluid2 = Fluid.None;
			for (int k = 0; k < list.Count; k++)
			{
				if (array[k] == num2)
				{
					fluid2 = Combine(fluid2, SourceFluid(list[k].Tool));
				}
			}
			return fluid2 == Fluid.Mixed;
		}

		public static List<Vector4> GeneratePatches(int seed, Func<float, float, Vector3> boundaryPoint, PatchGround ground, int count = 6)
		{
			List<Vector4> list = new List<Vector4>(count);
			if (boundaryPoint == null || ground == null || count <= 0)
			{
				return list;
			}
			System.Random random = new System.Random((seed * 486187739) ^ 0x4F494C);
			float num = (float)(random.NextDouble() * Math.PI * 2.0);
			float num2 = MathF.PI * 2f / (float)count;
			for (int i = 0; i < count; i++)
			{
				for (int j = 0; j < 64; j++)
				{
					float num3 = (float)random.NextDouble() - 0.5f;
					float num4 = Mathf.Lerp(6f, 12f, (float)random.NextDouble());
					float num5 = Mathf.Lerp(2.3f, 2.9f, (float)random.NextDouble());
					float arg = num + num2 * ((float)i + num3 * Mathf.Lerp(0.6f, 1.6f, (float)j / 64f));
					Vector3 point = boundaryPoint(arg, num4 + num5);
					if (!float.IsFinite(point.x) || !float.IsFinite(point.z) || !ground(point, num5, out var height) || !float.IsFinite(height))
					{
						continue;
					}
					bool flag = true;
					foreach (Vector4 item in list)
					{
						if (Horizontal(item, point) < 256f)
						{
							flag = false;
							break;
						}
					}
					if (flag)
					{
						list.Add(new Vector4(point.x, height, point.z, num5));
						break;
					}
				}
			}
			return list;
		}

		private static float Horizontal(Vector4 patch, Vector3 point)
		{
			float num = patch.x - point.x;
			float num2 = patch.z - point.z;
			return num * num + num2 * num2;
		}

		public static int PatchAt(IReadOnlyList<Vector4> patches, Vector3 point, float reach)
		{
			int result = -1;
			float num = float.PositiveInfinity;
			if (patches == null)
			{
				return result;
			}
			for (int i = 0; i < patches.Count; i++)
			{
				Vector4 patch = patches[i];
				float num2 = Horizontal(patch, point);
				float num3 = patch.w + Mathf.Max(0f, reach);
				if (!(num2 > num3 * num3) && !(Mathf.Abs(point.y - patch.y) > 3f) && !(num2 >= num))
				{
					result = i;
					num = num2;
				}
			}
			return result;
		}

		public static bool PumpOnPatch(IReadOnlyList<Vector4> patches, Vector3 pumpPivot)
		{
			if (patches == null)
			{
				return false;
			}
			for (int i = 0; i < patches.Count; i++)
			{
				if (Horizontal(patches[i], pumpPivot) <= 0.5625f && Mathf.Abs(pumpPivot.y - patches[i].y) <= 1.5f)
				{
					return true;
				}
			}
			return false;
		}

		public static float Outline(Vector4 patch, float angle)
		{
			int num = (Mathf.RoundToInt(patch.x * 7f) * 73856093) ^ (Mathf.RoundToInt(patch.z * 7f) * 19349663);
			float num2 = (float)(num & 0x3FF) / 1023f * MathF.PI * 2f;
			float num3 = (float)((num >> 10) & 0x3FF) / 1023f * MathF.PI * 2f;
			return 1f + 0.12f * Mathf.Sin(3f * angle + num2) + 0.07f * Mathf.Sin(5f * angle + num3);
		}

		public static float PoolRadius(Vector4 patch, float angle)
		{
			return patch.w * Outline(patch, angle);
		}

		public static float GrassClearRadius(Vector4 patch)
		{
			return patch.w * 1.19f * 1.34f + 0.45f;
		}

		public static bool InPool(Vector4 patch, Vector3 point)
		{
			float num = point.x - patch.x;
			float num2 = point.z - patch.z;
			if (Mathf.Abs(point.y - patch.y) > 1f)
			{
				return false;
			}
			float num3 = num * num + num2 * num2;
			float num4 = patch.w * 1.19f;
			if (num3 > num4 * num4)
			{
				return false;
			}
			float num5 = PoolRadius(patch, Mathf.Atan2(num, num2));
			return num3 <= num5 * num5;
		}

		public static bool InAnyPool(IReadOnlyList<Vector4> patches, Vector3 point)
		{
			if (patches == null)
			{
				return false;
			}
			for (int i = 0; i < patches.Count; i++)
			{
				if (InPool(patches[i], point))
				{
					return true;
				}
			}
			return false;
		}
	}
}
