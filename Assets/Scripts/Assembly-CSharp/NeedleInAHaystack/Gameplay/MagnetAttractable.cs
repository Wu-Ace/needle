using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class MagnetAttractable : MonoBehaviour
	{
		[SerializeField]
		private MagnetAttractionOverride attraction;

		public MagnetAttractionOverride Attraction
		{
			get
			{
				return attraction;
			}
			set
			{
				attraction = value;
			}
		}

		public bool Resolve(Rigidbody body)
		{
			return attraction switch
			{
				MagnetAttractionOverride.Always => true, 
				MagnetAttractionOverride.Never => false, 
				_ => IsAutomaticallyMagnetic(body), 
			};
		}

		public static bool IsAutomaticallyMagnetic(Rigidbody body)
		{
			if (body == null || body.GetComponentInParent<PhysicsPlayerController>() != null)
			{
				return false;
			}
			HayPiecePickup component = body.GetComponent<HayPiecePickup>();
			if (component != null)
			{
				return IsMagneticHay(component.IsSecuredAsCargo, component.IsHeld, component.IsBundle, component.IsNeedle, component.Rarity);
			}
			if (body.GetComponent<HayBucket>() != null)
			{
				return false;
			}
			if (body.TryGetComponent<HandheldItem>(out var component2) && (component2.IsHeld || !component2.IsAvailableAsHandheld))
			{
				return false;
			}
			if (body.GetComponent<NailFindItem>() != null)
			{
				return true;
			}
			HayInventoryWorldItem component3 = body.GetComponent<HayInventoryWorldItem>();
			if (component3 != null)
			{
				if (component3.Tool != HayTool.Needle && component3.Tool != HayTool.Pitchfork && component3.Tool != HayTool.Shovel && component3.Tool != HayTool.Blower && component3.Tool != HayTool.Vacuum && component3.Tool != HayTool.MetalDetector && component3.Tool != HayTool.Magnet)
				{
					return component3.Tool == HayTool.Conveyor;
				}
				return true;
			}
			if (body.GetComponent<HayWheelbarrowVehicle>() != null || body.GetComponent<RadioItem>() != null)
			{
				return true;
			}
			Renderer[] componentsInChildren = body.GetComponentsInChildren<Renderer>(includeInactive: false);
			foreach (Renderer renderer in componentsInChildren)
			{
				if (ContainsMetalToken(renderer.name))
				{
					return true;
				}
				Material[] sharedMaterials = renderer.sharedMaterials;
				foreach (Material material in sharedMaterials)
				{
					if (material != null && ContainsMetalToken(material.name))
					{
						return true;
					}
				}
			}
			return ContainsMetalToken(body.name);
		}

		internal static bool IsMagneticHay(bool securedAsCargo, bool held, bool bundle, bool needle, HayRarity rarity)
		{
			if (!securedAsCargo && !held)
			{
				if (!needle)
				{
					return rarity == HayRarity.Gold;
				}
				return true;
			}
			return false;
		}

		private static bool ContainsMetalToken(string value)
		{
			if (string.IsNullOrWhiteSpace(value))
			{
				return false;
			}
			if (value.IndexOf("metal", StringComparison.OrdinalIgnoreCase) < 0 && value.IndexOf("steel", StringComparison.OrdinalIgnoreCase) < 0 && value.IndexOf("iron", StringComparison.OrdinalIgnoreCase) < 0 && value.IndexOf("aluminium", StringComparison.OrdinalIgnoreCase) < 0 && value.IndexOf("aluminum", StringComparison.OrdinalIgnoreCase) < 0 && value.IndexOf("chrome", StringComparison.OrdinalIgnoreCase) < 0 && value.IndexOf("magnet", StringComparison.OrdinalIgnoreCase) < 0 && value.IndexOf("blade", StringComparison.OrdinalIgnoreCase) < 0)
			{
				return value.IndexOf("tine", StringComparison.OrdinalIgnoreCase) >= 0;
			}
			return true;
		}
	}
}
