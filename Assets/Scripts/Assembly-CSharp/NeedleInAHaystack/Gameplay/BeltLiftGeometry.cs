using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class BeltLiftGeometry : MonoBehaviour
	{
		internal const float IntakeTop = 0.44f;

		internal const string RampName = "Lift belt";

		internal const float RampColliderThickness = 0.05f;

		private readonly Dictionary<Transform, (Vector3 Position, Quaternion Rotation, Vector3 Scale)> rest = new Dictionary<Transform, (Vector3, Quaternion, Vector3)>();

		private readonly List<Transform> children = new List<Transform>();

		private float applied = -1f;

		private static readonly Vector2 CasingTopLow = new Vector2(-0.85f, 0.5f);

		private static readonly Vector2 CasingTopHigh = new Vector2(0.3f, 1.9f);

		internal float Rise { get; private set; } = 2f;

		internal static BeltLiftGeometry Ensure(GameObject visual, bool solid)
		{
			BeltLiftGeometry beltLiftGeometry = visual.GetComponent<BeltLiftGeometry>();
			if (beltLiftGeometry == null)
			{
				beltLiftGeometry = visual.AddComponent<BeltLiftGeometry>();
			}
			return beltLiftGeometry;
		}

		internal void Apply(float rise)
		{
			rise = BeltLiftSpan.Encode(rise).y;
			Rise = rise;
			bool flag = false;
			children.Clear();
			foreach (Transform item in base.transform)
			{
				children.Add(item);
			}
			foreach (Transform child in children)
			{
				if (!rest.ContainsKey(child))
				{
					rest[child] = (child.localPosition, child.localRotation, child.localScale);
					flag = true;
				}
			}
			if (!flag && Mathf.Approximately(applied, rise))
			{
				return;
			}
			applied = rise;
			float num = rise / 2f;
			foreach (KeyValuePair<Transform, (Vector3, Quaternion, Vector3)> item2 in rest)
			{
				Transform key = item2.Key;
				if (key == null)
				{
					continue;
				}
				var (vector, quaternion, vector2) = item2.Value;
				if (key.name == "Lift belt")
				{
					PoseRamp(key, rise, vector2);
					continue;
				}
				if (!IsLiftBody(key))
				{
					key.localPosition = vector + Vector3.up * (rise - 2f);
					continue;
				}
				key.localPosition = new Vector3(vector.x, 0.44f + (vector.y - 0.44f) * num, vector.z);
				Vector3 vector3 = Quaternion.Inverse(quaternion) * Vector3.up;
				int num2 = ((!(Mathf.Abs(vector3.x) > 0.999f)) ? ((Mathf.Abs(vector3.y) > 0.999f) ? 1 : ((Mathf.Abs(vector3.z) > 0.999f) ? 2 : (-1))) : 0);
				Vector3 localScale = vector2;
				if (num2 >= 0)
				{
					localScale[num2] *= num;
					key.localRotation = quaternion;
				}
				else
				{
					Vector3 vector4 = quaternion * Vector3.forward;
					Vector3 vector5 = new Vector3(vector4.x, vector4.y * num, vector4.z);
					key.localRotation = Quaternion.LookRotation(vector5.normalized, Vector3.up);
					localScale.z *= vector5.magnitude;
				}
				key.localScale = localScale;
			}
		}

		internal static void RampPose(float rise, float thickness, out Vector3 position, out Quaternion rotation, out float length)
		{
			Vector3 vector = new Vector3(0f, 0.44f, -1.5f);
			Vector3 vector2 = new Vector3(0f, 0.44f + BeltLiftSpan.Encode(rise).y, 1.5f);
			rotation = Quaternion.LookRotation(vector2 - vector, Vector3.up);
			length = Vector3.Distance(vector, vector2);
			position = (vector + vector2) * 0.5f - rotation * Vector3.up * (thickness * 0.5f);
		}

		private static void PoseRamp(Transform ramp, float rise, Vector3 restScale)
		{
			RampPose(rise, restScale.y, out var position, out var rotation, out var length);
			ramp.localPosition = position;
			ramp.localRotation = rotation;
			ramp.localScale = new Vector3(restScale.x, restScale.y, length);
			if (ramp.TryGetComponent<BoxCollider>(out var component))
			{
				float num = Mathf.Clamp01(0.05f / Mathf.Max(0.0001f, restScale.y));
				component.size = new Vector3(1f, num, 1f);
				component.center = new Vector3(0f, 0.5f - num * 0.5f, 0f);
			}
		}

		internal static void ShowDirection(GameObject preview, float rise, bool down)
		{
			if (!(preview == null))
			{
				if (!preview.TryGetComponent<ConveyorGhostFeedback>(out var component))
				{
					component = preview.AddComponent<ConveyorGhostFeedback>();
					component.Initialize(ConveyorBeltVisualFactory.ResolveCornerGhostMaterial(valid: true));
				}
				DirectionPath(rise, preview.transform.Find("Remade model") != null, out var low, out var high);
				if (down)
				{
					component.SetPath(high, low);
				}
				else
				{
					component.SetPath(low, high);
				}
				component.RefreshVisuals();
			}
		}

		internal static void DirectionPath(float rise, bool remade, out Vector3 low, out Vector3 high)
		{
			rise = BeltLiftSpan.Encode(rise).y;
			if (remade)
			{
				float num = rise / 2f;
				low = new Vector3(0f, 0.44f + CasingTopLow.y * num, CasingTopLow.x);
				high = new Vector3(0f, 0.44f + CasingTopHigh.y * num, CasingTopHigh.x);
			}
			else
			{
				low = Vector3.Lerp(new Vector3(0f, 0.44f, -1.5f), new Vector3(0f, 0.44f + rise, 1.5f), 0.12f);
				high = Vector3.Lerp(new Vector3(0f, 0.44f, -1.5f), new Vector3(0f, 0.44f + rise, 1.5f), 0.88f);
			}
		}

		private static bool IsLiftBody(Transform part)
		{
			if (!(part.name == "Remade model"))
			{
				return part.name.StartsWith("Lift ", StringComparison.Ordinal);
			}
			return true;
		}
	}
}
