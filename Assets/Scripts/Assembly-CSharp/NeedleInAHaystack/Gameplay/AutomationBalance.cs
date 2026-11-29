using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class AutomationBalance
	{
		public const int MaxLevel = 5;

		public const int MaxHaulLevel = 8;

		public const int MaxSpeedLevel = 8;

		public const int MaxReachLevel = 6;

		public const int MaxDroneSpeedLevel = 6;

		public const float CargoCubeEdge = 0.625f;

		public const float DroneHomeGripHeight = 0.48f;

		public const float DetectorWidth = 1.18f;

		public const float RobotArmScale = 1.75f;

		public const float PlatformDeckHeight = 3.025f;

		public const float LadderHeightScale = 0.7836788f;

		public const float PhysicsBiteVolumePerCubedRadius = 5.24f;

		public const float PhysicsBiteSlack = 1.5f;

		public const float PhysicsBiteMaximumRadius = 4f;

		public const int PhysicsBiteMaximumPieces = 6000;

		public const int PhysicsDroneBites = 10;

		public const float ClutcherArmReachBoost = 1.2f;

		public const float ClutcherReach = 3.6f;

		public static int PurchasableMaxLevel
		{
			get
			{
				if (!NeedleMapPolicy.FullGameOptions)
				{
					return 3;
				}
				return 5;
			}
		}

		public static float PhysicsDroneReach => 9f;

		public static bool IsHarvester(HayTool tool)
		{
			if (tool != HayTool.Drone && tool != HayTool.RobotArm && tool != HayTool.RobotVacuum && tool != HayTool.Clutcher)
			{
				return tool == HayTool.Crane;
			}
			return true;
		}

		public static bool IsBlueprint(HayTool tool)
		{
			if (tool != HayTool.Cannon && !IsHarvester(tool) && tool != HayTool.ConveyorDetector && tool != HayTool.Ladder && !FactoryCatalog.IsFactoryItem(tool))
			{
				return CranePolicy.IsMarker(tool);
			}
			return true;
		}

		public static string Name(HayTool tool)
		{
			return HayToolNames.DisplayName(tool);
		}

		public static string Resource(HayTool tool)
		{
			if (tool != HayTool.Cannon && tool != HayTool.Cannonball && tool != HayTool.Clutcher && tool != HayTool.FilterConveyor)
			{
				return "Automation/" + tool;
			}
			return "FullGameTools/" + tool.ToString() + " Visual";
		}

		public static int Capacity(HayTool tool, int level)
		{
			if (tool != HayTool.Crane)
			{
				return BaseCapacity(tool, level, FullGameFeatures.Enabled) * AutomationProgressionBalance.CapacityMultiplier(tool, FullGameFeatures.Enabled);
			}
			return CranePolicy.GrabPieces(level - 1);
		}

		private static int BaseCapacity(HayTool tool, int level, bool fullGame)
		{
			if (fullGame && tool == HayTool.RobotArm)
			{
				return FullGameEconomy.RobotArmBaseCapacity(level);
			}
			int result;
			if (tool == HayTool.Clutcher)
			{
				result = 700 + 450 * (Mathf.Clamp(level, 1, 8) - 1);
			}
			else
			{
				int num;
				if (tool == HayTool.RobotVacuum)
				{
					num = Mathf.Clamp(level, 1, 8) switch
					{
						1 => 1800, 
						2 => 3000, 
						3 => 4800, 
						4 => 6500, 
						5 => 8500, 
						6 => 10000, 
						7 => 11500, 
						_ => 13000, 
					};
				}
				else
				{
					int num2 = ((tool != HayTool.Drone) ? (Mathf.Clamp(level, 1, 5) switch
					{
						1 => 350, 
						2 => 550, 
						3 => 850, 
						4 => 1200, 
						_ => 1600, 
					}) : (Mathf.Clamp(level, 1, 8) switch
					{
						1 => 1500, 
						2 => 2500, 
						3 => 3600, 
						4 => 5000, 
						5 => 6500, 
						6 => 8000, 
						7 => 9500, 
						_ => 11000, 
					}));
					num = num2;
				}
				result = num;
			}
			return result;
		}

		public static float Speed(int level)
		{
			return (5f + 2f * (float)Mathf.Clamp(level, 1, 5)) * Beyond(level, 6, 1.1f) * (FullGameFeatures.Enabled ? 2f : 1f);
		}

		private static float Beyond(int level, int maximum, float step)
		{
			return Mathf.Pow(step, Mathf.Max(0, Mathf.Clamp(level, 1, maximum) - 5));
		}

		public static float HarvestScale(HayTool tool, int level)
		{
			return Mathf.Pow((float)Capacity(tool, level) / ((tool == HayTool.Drone) ? 1500f : 350f), 1f / 3f);
		}

		public static float HarvestRadius(HayTool tool, int level)
		{
			return ((tool == HayTool.Drone) ? 0.95f : 0.6f) * HarvestScale(tool, level);
		}

		public static float HarvestDepth(HayTool tool, int level)
		{
			return HarvestScale(tool, level);
		}

		public static (float radius, float depth) PhysicsBite(int room, float piecesPerCubicMetre, float radius, float depth)
		{
			if (room <= 0 || piecesPerCubicMetre <= 0f || float.IsNaN(piecesPerCubicMetre))
			{
				return (radius: radius, depth: depth);
			}
			float num = Mathf.Clamp(Mathf.Pow((float)room * 1.5f / piecesPerCubicMetre / 5.24f, 1f / 3f), radius, Mathf.Max(radius, 4f));
			return (radius: num, depth: Mathf.Max(depth, num));
		}

		public static float RobotVacuumSpeed(int level)
		{
			return (2.4f + 0.9f * (float)(Mathf.Clamp(level, 1, 5) - 1)) * Beyond(level, 8, 1.1f);
		}

		public static float ArmSpeed(int level)
		{
			return 1.2f * (1f + 0.3f * (float)(Mathf.Clamp(level, 1, 5) - 1)) * Beyond(level, 8, 1.15f);
		}

		public static float RobotArmMotionMultiplier(int level)
		{
			if (!FullGameFeatures.Enabled)
			{
				return 1f;
			}
			return Mathf.Clamp(level, 1, 5) switch
			{
				1 => 1f, 
				2 => 1.1f, 
				3 => 1.2f, 
				4 => 1.5f, 
				_ => 2f, 
			};
		}

		public static float RobotArmSpeed(int level)
		{
			return ArmSpeed(level) * RobotArmMotionMultiplier(level);
		}

		public static float ArmTravelDuration(float distance, int level)
		{
			return Mathf.Max(1.3f, Mathf.Max(0f, distance) / 1.25f + 0.45f) / ArmSpeed(level);
		}

		public static float ReachMultiplier(int level)
		{
			return 1f + 0.2f * (float)(Mathf.Clamp(level, 1, 6) - 1);
		}

		public static float Reach(HayTool tool, int level = 1)
		{
			if (tool != HayTool.Crane)
			{
				return tool switch
				{
					HayTool.RobotVacuum => 14f, 
					HayTool.Drone => 12f, 
					HayTool.Clutcher => 3.6f, 
					_ => 8.190001f, 
				} * ReachMultiplier(level);
			}
			return CranePolicy.Reach(level - 1);
		}

		internal static void ScalePlacedModel(HayTool tool, Transform visual)
		{
			switch (tool)
			{
			case HayTool.Drone:
			case HayTool.RobotVacuum:
			{
				Transform transform2 = visual.Find("Dock");
				if (!(transform2 != null))
				{
					break;
				}
				Bounds bounds = default;
				bool flag = false;
				MeshFilter[] componentsInChildren = transform2.GetComponentsInChildren<MeshFilter>(includeInactive: true);
				foreach (MeshFilter meshFilter in componentsInChildren)
				{
					if (meshFilter.sharedMesh == null)
					{
						continue;
					}
					Matrix4x4 matrix4x = visual.worldToLocalMatrix * meshFilter.transform.localToWorldMatrix;
					Bounds bounds2 = meshFilter.sharedMesh.bounds;
					for (int j = 0; j < 8; j++)
					{
						Vector3 vector = matrix4x.MultiplyPoint3x4(bounds2.center + Vector3.Scale(bounds2.extents, new Vector3(((j & 1) != 0) ? 1 : (-1), ((j & 2) != 0) ? 1 : (-1), ((j & 4) != 0) ? 1 : (-1))));
						if (!flag)
						{
							bounds = new Bounds(vector, Vector3.zero);
							flag = true;
						}
						else
						{
							bounds.Encapsulate(vector);
						}
					}
				}
				if (flag && bounds.size.y > 0.001f)
				{
					float num = 0.015f / bounds.size.y;
					Vector3 localScale = transform2.localScale;
					localScale.y *= num;
					transform2.localScale = localScale;
					Vector3 localPosition = transform2.localPosition;
					localPosition.y = 0.02f - (bounds.max.y - localPosition.y) * num;
					transform2.localPosition = localPosition;
				}
				Collider[] componentsInChildren2 = transform2.GetComponentsInChildren<Collider>(includeInactive: true);
				for (int i = 0; i < componentsInChildren2.Length; i++)
				{
					componentsInChildren2[i].isTrigger = true;
				}
				break;
			}
			case HayTool.Ladder:
			{
				Vector3 localScale2 = visual.localScale;
				localScale2.y *= 0.7836788f;
				visual.localScale = localScale2;
				break;
			}
			case HayTool.RobotArm:
			{
				Transform transform = visual.Find("Model");
				if (transform != null)
				{
					transform.localPosition *= 1.75f;
					transform.localScale *= 1.75f;
				}
				break;
			}
			}
		}

		public static int UpgradePrice(HayTool tool, int level, int crew)
		{
			if (!IsHarvester(tool) || level >= PurchasableMaxLevel)
			{
				return 0;
			}
			if (FullGameEconomy.Active)
			{
				return FullGameEconomy.Price(FullGameEconomy.MachineUpgradePrice(tool, level), crew, FullGameEconomy.SharedCrewMultiplier(FullGameEconomy.CrewFactor));
			}
			int num = tool switch
			{
				HayTool.RobotVacuum => (level <= 1) ? 14000 : 32000, 
				HayTool.Drone => (level <= 1) ? 30000 : 60000, 
				HayTool.Clutcher => (level <= 1) ? 6000 : 14000, 
				_ => (level <= 1) ? 10000 : 25000, 
			};
			if (level > 2)
			{
				num *= 1 << level - 2;
			}
			return NeedleHaystackPlayerScale.ScaleCrewUpgradePrice(num * 2, crew);
		}

		public static Vector3 PlacementSize(HayTool tool)
		{
			if (tool != HayTool.Crane)
			{
				if (!CranePolicy.IsMarker(tool))
				{
					switch (tool)
					{
					default:
						if (!FactoryCatalog.IsFactoryItem(tool))
						{
							return tool switch
							{
								HayTool.Ladder => new Vector3(4.08f, 3.0563476f, 1.5f), 
								HayTool.RobotVacuum => new Vector3(1.1f, 0.45f, 1.1f), 
								HayTool.RobotArm => new Vector3(1.5f, 2.65f, 1.5f) * 1.75f, 
								HayTool.Drone => new Vector3(1.5f, 0.65f, 1.5f), 
								_ => new Vector3(1.18f, 1.18f, 0.65f), 
							};
						}
						return FactoryCatalog.Size(tool);
					case HayTool.Cannon:
						return new Vector3(1.6f, 1.7f, 2.5f);
					case HayTool.Clutcher:
						return new Vector3(1.8f, 1.7f, 3.1f);
					}
				}
				return CranePolicy.MarkerPlacementSize;
			}
			return CranePolicy.PlacementSize;
		}
	}
}
