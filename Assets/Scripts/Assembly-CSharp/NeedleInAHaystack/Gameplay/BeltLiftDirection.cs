using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class BeltLiftDirection
	{
		public const byte Up = 0;

		public const byte Down = 1;

		private static readonly int ScrollSpeed = Shader.PropertyToID("_ScrollSpeed");

		private static MaterialPropertyBlock beltBlock;

		public static byte Normalize(int state)
		{
			if (state != 1)
			{
				return 0;
			}
			return 1;
		}

		public static bool IsDown(HayInventoryWorldItem lift)
		{
			if (lift != null && lift.Tool == HayTool.BeltLift)
			{
				return lift.MachineState == 1;
			}
			return false;
		}

		public static int IntakePort(bool down)
		{
			if (!down)
			{
				return 0;
			}
			return 1;
		}

		public static int OutletPort(bool down)
		{
			if (!down)
			{
				return 1;
			}
			return 0;
		}

		internal static void PresentBelt(GameObject visual, bool down)
		{
			if (visual == null)
			{
				return;
			}
			if (beltBlock == null)
			{
				beltBlock = new MaterialPropertyBlock();
			}
			Renderer[] componentsInChildren = visual.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				Material[] sharedMaterials = renderer.sharedMaterials;
				for (int j = 0; j < sharedMaterials.Length; j++)
				{
					Material material = sharedMaterials[j];
					if (!(material == null) && material.HasProperty(ScrollSpeed) && (down || renderer.HasPropertyBlock()))
					{
						renderer.GetPropertyBlock(beltBlock, j);
						float num = Mathf.Abs(material.GetFloat(ScrollSpeed));
						beltBlock.SetFloat(ScrollSpeed, down ? (0f - num) : num);
						renderer.SetPropertyBlock(beltBlock, j);
					}
				}
			}
		}
	}
}
