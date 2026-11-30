using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class FilterConveyorPolicy
	{
		public static string Name(int filter)
		{
			return filter switch
			{
				2 => "Metal", 
				1 => "Rare hay", 
				_ => "Needles", 
			};
		}

		internal static bool Matches(Rigidbody body, byte filter)
		{
			switch (filter)
			{
			case 2:
				return HaystackDirector.ShouldStopConveyorCargo(body);
			case 0:
				return HaystackDirector.ContainsConveyorNeedle(body);
			default:
			{
				if (body == null || !body.TryGetComponent<HayPiecePickup>(out var component))
				{
					return false;
				}
				if (!component.IsNeedle && component.Rarity != HayRarity.Common)
				{
					return true;
				}
				if (component.SourceDirector != null)
				{
					return component.ContainsMatchingLogicalStrandServer(component.SourceDirector.IsFilterRareHay);
				}
				return false;
			}
			}
		}

		public static void Sample(Vector3 local, bool diverted, out Vector3 direction, out Vector3 offset)
		{
			if (!diverted || local.x < -0.6f)
			{
				direction = Vector3.right;
				offset = Vector3.back * local.z;
				return;
			}
			if (local.z < -0.6f)
			{
				direction = Vector3.back;
				offset = Vector3.left * local.x;
				return;
			}
			Vector3 vector = new Vector3(-0.6f, local.y, -0.6f);
			float f = Mathf.Clamp(Mathf.Atan2(local.z - vector.z, local.x - vector.x), 0f, MathF.PI / 2f);
			Vector3 vector2 = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f));
			direction = new Vector3(vector2.z, 0f, 0f - vector2.x);
			offset = vector + vector2 * 0.6f - local;
		}

		public static GameObject CreateVisual()
		{
			GameObject gameObject = ConveyorBeltVisualFactory.CreateTJunctionVisual();
			gameObject.name = "Filter conveyor";
			Transform transform = gameObject.transform.Find("Stem Moving Belt");
			if (transform != null)
			{
				transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
			}
			return gameObject;
		}
	}
}
