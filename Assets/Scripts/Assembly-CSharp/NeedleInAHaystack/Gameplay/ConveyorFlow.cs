using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class ConveyorFlow
	{
		public const float BaseSpeed = 2.45f;

		public const float LateralCenteringStrength = 4f;

		public const float MaximumLateralCenteringSpeed = 1.5f;

		private const float MergeStemDepth = -0.9f;

		private const float MergeMainDepth = -0.1f;

		private const float MergeStemHalfWidth = 0.55f;

		internal static int CrewBeltLevel;

		public const float CrewBeltStep = 0.1f;

		internal static Func<HayInventoryWorldItem, int> RoyaleBeltLevel;

		public static float Speed(HayInventoryWorldItem belt)
		{
			return 2.45f * SpeedMultiplier(belt);
		}

		public static float CrewBeltMultiplier(int level)
		{
			return 1f + 0.1f * (float)Mathf.Clamp(level, 0, StatUpgradeCatalog.Maximum(43));
		}

		public static float SpeedMultiplier(HayInventoryWorldItem belt)
		{
			return Mathf.Max(MachineUpgradeBalance.SpeedMultiplier((belt != null) ? belt.UpgradeLevel : 0), CrewBeltMultiplier((RoyaleBeltLevel != null) ? RoyaleBeltLevel(belt) : CrewBeltLevel));
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			CrewBeltLevel = 0;
			RoyaleBeltLevel = null;
		}

		public static bool IsDeck(HayInventoryWorldItem item)
		{
			if (item != null && item.ToolActive)
			{
				HayTool tool = item.Tool;
				if (tool != HayTool.Conveyor && tool != HayTool.ConveyorTJunction && tool != HayTool.Joiner)
				{
					return FactoryCatalog.IsMachine(item.Tool);
				}
				return true;
			}
			return false;
		}

		public static void Sample(HayInventoryWorldItem belt, Collider surface, Rigidbody body, Vector3 position, ConveyorFlowMemory memory, out Vector3 direction, out Vector3 up, out Vector3 correction, out bool hold)
		{
			hold = false;
			correction = Vector3.zero;
			Transform transform = belt.transform;
			direction = transform.forward;
			up = transform.up;
			ConveyorCornerFlowSegment component = null;
			if (surface != null)
			{
				surface.TryGetComponent<ConveyorCornerFlowSegment>(out component);
			}
			if (component != null)
			{
				component.SamplePath(position, out direction, out up);
			}
			if (BeltLiftDirection.IsDown(belt))
			{
				direction = -direction;
			}
			if (memory.FilterOwner != belt)
			{
				memory.FilterOwner = null;
			}
			if (memory.JoinerOwner != belt)
			{
				memory.JoinerOwner = null;
			}
			Vector3 vector = Vector3.zero;
			if (belt.Tool == HayTool.Splitter)
			{
				if (memory.SplitterOwner != belt)
				{
					if (!belt.TryGetComponent<YConveyorRouting>(out var component2))
					{
						component2 = belt.gameObject.AddComponent<YConveyorRouting>();
					}
					memory.SplitterSide = component2.Select(belt, position);
					memory.SplitterOwner = belt;
				}
				YConveyorPath.Sample(transform.InverseTransformPoint(position), memory.SplitterSide, out var direction2, out var offset);
				direction = transform.TransformDirection(direction2);
				vector = transform.TransformDirection(offset);
			}
			else if (belt.Tool == HayTool.Joiner)
			{
				Vector3 local = transform.InverseTransformPoint(position);
				if (memory.JoinerOwner != belt)
				{
					memory.JoinerOwner = belt;
					memory.JoinerSide = ((!(local.x < 0f)) ? 1 : (-1));
				}
				JoinerConveyorPath.Sample(local, memory.JoinerSide, out var direction3, out var offset2);
				direction = transform.TransformDirection(direction3);
				vector = transform.TransformDirection(offset2);
				if (!belt.TryGetComponent<JoinerRouting>(out var component3))
				{
					component3 = belt.gameObject.AddComponent<JoinerRouting>();
				}
				if (!component3.MayAdvance(body, memory.JoinerSide, local))
				{
					hold = true;
				}
			}
			else if (belt.Tool == HayTool.FilterConveyor)
			{
				if (memory.FilterOwner != belt)
				{
					memory.FilterOwner = belt;
					memory.FilterDiverted = FilterConveyorPolicy.Matches(body, belt.MachineState);
				}
				FilterConveyorPolicy.Sample(transform.InverseTransformPoint(position), memory.FilterDiverted, out var direction4, out var offset3);
				direction = transform.TransformDirection(direction4);
				vector = transform.TransformDirection(offset3);
			}
			else if (belt.Tool == HayTool.ConveyorTJunction)
			{
				Vector3 vector2 = transform.InverseTransformPoint(position);
				if (memory.MergeOwner != belt)
				{
					memory.MergeOwner = belt;
					memory.MergingFromStem = vector2.z < -0.1f && Mathf.Abs(vector2.x) < 0.55f;
				}
				if (vector2.z < -0.9f)
				{
					memory.MergingFromStem = true;
				}
				else if (vector2.z > -0.1f)
				{
					memory.MergingFromStem = false;
				}
				float num = (memory.MergingFromStem ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.9f, -0.1f, vector2.z)) : 1f);
				direction = transform.TransformDirection(Vector3.Slerp(Vector3.forward, Vector3.right, num).normalized);
				vector = (memory.MergingFromStem ? (transform.right * ((0f - vector2.x) * (1f - num)) + transform.forward * ((0f - vector2.z) * num)) : (transform.forward * (0f - vector2.z)));
				memory.SplitterOwner = null;
			}
			else
			{
				memory.SplitterOwner = null;
				memory.JoinerOwner = null;
				memory.MergeOwner = null;
			}
			if (component != null)
			{
				correction += Vector3.ClampMagnitude(component.LateralOffset(position, direction, up) * 4f, 1.5f);
			}
			else if (belt.Tool == HayTool.Conveyor)
			{
				float t = Mathf.InverseLerp(-2.9f, 2.9f, transform.InverseTransformPoint(position).z);
				Vector3 vector3 = belt.ConveyorSurface(t);
				Vector3 normalized = Vector3.Cross(up, direction).normalized;
				correction += Vector3.ClampMagnitude(normalized * Vector3.Dot(vector3 - position, normalized) * 4f, 1.5f);
			}
			HayTool tool = belt.Tool;
			if (tool == HayTool.BalePress || tool == HayTool.HayPackager)
			{
				float num2 = Vector3.Dot(transform.position - position, transform.right);
				correction += transform.right * Mathf.Clamp(num2 * 4f, -1.5f, 1.5f);
			}
			tool = belt.Tool;
			if (tool == HayTool.Splitter || tool == HayTool.Joiner || tool == HayTool.ConveyorTJunction || tool == HayTool.FilterConveyor)
			{
				correction += Vector3.ClampMagnitude(vector * 4f, 1.5f);
			}
		}
	}
}
