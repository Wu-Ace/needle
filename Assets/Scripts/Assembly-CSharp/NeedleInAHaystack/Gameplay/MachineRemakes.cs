using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	internal static class MachineRemakes
	{
		private const string ClassicPreferenceKey = "dev-machine-models-classic";

		private const string ResourceRoot = "MachineRemakes/";

		internal const string ModelName = "Remade model";

		internal const string ProxyPrefix = "COL_";

		private static readonly Dictionary<HayTool, GameObject> sources = new Dictionary<HayTool, GameObject>();

		private static readonly Dictionary<string, Material> palette = new Dictionary<string, Material>();

		private static readonly HashSet<HayTool> Remade = new HashSet<HayTool>
		{
			HayTool.BalePress,
			HayTool.BeltLift,
			HayTool.Clutcher,
			HayTool.ConveyorDetector,
			HayTool.ConveyorTJunction,
			HayTool.Drone,
			HayTool.Fence,
			HayTool.FilterConveyor,
			HayTool.Generator,
			HayTool.HayPackager,
			HayTool.Hopper,
			HayTool.Joiner,
			HayTool.Platform,
			HayTool.PowerPole,
			HayTool.RobotArm,
			HayTool.RobotVacuum,
			HayTool.Sorter,
			HayTool.Splitter,
			HayTool.StorageSilo,
			HayTool.Shredder,
			HayTool.WaterPump,
			HayTool.Composter,
			HayTool.HorizontalPipe,
			HayTool.VerticalPipe,
			HayTool.PipeJunction,
			HayTool.HayMixer,
			HayTool.HayMolder,
			HayTool.OilPump,
			HayTool.LootLocker,
			HayTool.Sprinkler,
			HayTool.BlueprintShelf
		};

		internal const string PlatformTileName = "Remade platform tile";

		private const float PlatformLegHeight = 2.975f;

		private const float LaneHalfWidth = 0.5f;

		private const float LaneClearance = 0.72f;

		private const float LaneFloor = 0.04f;

		internal static int Revision { get; private set; }

		internal static bool Enabled
		{
			get
			{
				return global::RecoveryPrefs.GetInt("dev-machine-models-classic", 0) == 0;
			}
			set
			{
				global::RecoveryPrefs.SetInt("dev-machine-models-classic", (!value) ? 1 : 0);
				global::RecoveryPrefs.Save();
				Revision++;
				HayInventoryWorldItem[] array = Object.FindObjectsByType<HayInventoryWorldItem>(FindObjectsSortMode.None);
				foreach (HayInventoryWorldItem hayInventoryWorldItem in array)
				{
					if (hayInventoryWorldItem != null && hayInventoryWorldItem.ToolActive && Supports(hayInventoryWorldItem.Tool))
					{
						hayInventoryWorldItem.RebuildAutomationVisual();
					}
				}
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			sources.Clear();
			palette.Clear();
			Revision = 0;
		}

		internal static bool Supports(HayTool tool)
		{
			if (Remade.Contains(tool))
			{
				return Source(tool) != null;
			}
			return false;
		}

		private static GameObject Source(HayTool tool)
		{
			if (!sources.TryGetValue(tool, out var value))
			{
				value = (sources[tool] = global::RecoveryArt.LoadModel("MachineRemakes/" + ((tool == HayTool.Shredder) ? "HayShredder" : tool.ToString())));
			}
			return value;
		}

		internal static bool Dress(HayTool tool, GameObject visual, bool placed)
		{
			if (visual == null || !Enabled)
			{
				return false;
			}
			if (tool == HayTool.Ladder)
			{
				Restyle(visual);
				return true;
			}
			if (!Remade.Contains(tool))
			{
				return false;
			}
			GameObject gameObject = Source(tool);
			if (gameObject == null)
			{
				return false;
			}
			MachineRemakeView machineRemakeView = visual.GetComponent<MachineRemakeView>() ?? visual.AddComponent<MachineRemakeView>();
			Renderer[] componentsInChildren = visual.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				if (renderer.enabled && !IsCargoOrUi(renderer) && !KeepsOriginalPart(tool, renderer))
				{
					machineRemakeView.Hidden.Add(renderer);
				}
			}
			bool flag = TryBounds(machineRemakeView.Hidden, out var bounds);
			foreach (Renderer item in machineRemakeView.Hidden)
			{
				item.enabled = false;
			}
			GameObject gameObject2 = Object.Instantiate(gameObject, visual.transform, worldPositionStays: false);
			gameObject2.name = "Remade model";
			if ((tool == HayTool.RobotArm) & flag)
			{
				FitTo(gameObject2, bounds);
			}
			ApplyPalette(gameObject2);
			bool hasDeck = false;
			Collider[] componentsInChildren2 = visual.GetComponentsInChildren<Collider>(includeInactive: true);
			foreach (Collider collider in componentsInChildren2)
			{
				if (!collider.isTrigger && !collider.transform.IsChildOf(gameObject2.transform) && IsFunctional(collider))
				{
					hasDeck = true;
				}
			}
			List<Collider> list = new List<Collider>();
			int num = BuildProxies(gameObject2, placed, tool, visual.transform, hasDeck, list);
			if (list.Count > 0)
			{
				HayInventoryWorldItem componentInParent = visual.GetComponentInParent<HayInventoryWorldItem>();
				if (componentInParent != null)
				{
					ConveyorDetectorHayPassThrough conveyorDetectorHayPassThrough = visual.AddComponent<ConveyorDetectorHayPassThrough>();
					conveyorDetectorHayPassThrough.PassAnyCargo = true;
					conveyorDetectorHayPassThrough.ConfigureColliders(componentInParent, list.ToArray());
				}
				else
				{
					foreach (Collider item2 in list)
					{
						item2.enabled = false;
						num--;
					}
				}
			}
			if (placed && num > 0)
			{
				componentsInChildren2 = visual.GetComponentsInChildren<Collider>(includeInactive: true);
				foreach (Collider collider2 in componentsInChildren2)
				{
					if (!collider2.isTrigger && !collider2.transform.IsChildOf(gameObject2.transform) && !IsFunctional(collider2) && !KeepsOriginalPart(tool, collider2.transform))
					{
						collider2.enabled = false;
						machineRemakeView.Retired.Add(collider2);
					}
				}
			}
			machineRemakeView.Configure(tool, gameObject2, placed);
			if (placed)
			{
				MachineLampGlow.Attach(visual, gameObject2, tool);
			}
			if (tool == HayTool.Platform)
			{
				visual.GetComponent<PlatformDimensions>()?.Relayout();
			}
			return true;
		}

		internal static bool IsRemadePart(Transform node)
		{
			while (node != null)
			{
				if (node.name == "Remade model" || node.name == "Remade platform tile")
				{
					return true;
				}
				node = node.parent;
			}
			return false;
		}

		internal static void LayoutPlatform(Transform visual, Vector3 size, int tiles, IEnumerable<GameObject> originalTiles)
		{
			MachineRemakeView machineRemakeView = ((visual != null) ? visual.GetComponent<MachineRemakeView>() : null);
			if (machineRemakeView == null || machineRemakeView.Model == null)
			{
				return;
			}
			foreach (GameObject originalTile in originalTiles)
			{
				if (originalTile == null)
				{
					continue;
				}
				Renderer[] componentsInChildren = originalTile.GetComponentsInChildren<Renderer>(includeInactive: true);
				foreach (Renderer renderer in componentsInChildren)
				{
					if (!IsCargoOrUi(renderer))
					{
						renderer.enabled = false;
						machineRemakeView.Hidden.Add(renderer);
					}
				}
				if (!machineRemakeView.Placed)
				{
					continue;
				}
				Collider[] componentsInChildren2 = originalTile.GetComponentsInChildren<Collider>(includeInactive: true);
				foreach (Collider collider in componentsInChildren2)
				{
					if (!collider.isTrigger)
					{
						collider.enabled = false;
						machineRemakeView.Retired.Add(collider);
					}
				}
			}
			machineRemakeView.Hidden.RemoveAll((Renderer renderer2) => renderer2 == null);
			machineRemakeView.Retired.RemoveWhere((Collider collider2) => collider2 == null);
			for (int num = visual.childCount - 1; num >= 0; num--)
			{
				GameObject gameObject = visual.GetChild(num).gameObject;
				if (!(gameObject.name != "Remade platform tile"))
				{
					gameObject.SetActive(value: false);
					if (Application.isPlaying)
					{
						Object.Destroy(gameObject);
					}
					else
					{
						Object.DestroyImmediate(gameObject);
					}
				}
			}
			Transform transform = machineRemakeView.Model.transform;
			machineRemakeView.RestorePlatformRest();
			float rise = size.y - PlatformDimensions.Default.y;
			if (tiles <= 0)
			{
				ScaleAlong(transform, visual, Vector3.right, size.x / PlatformDimensions.Default.x);
				ScaleAlong(transform, visual, Vector3.forward, size.z / PlatformDimensions.Default.z);
				PosePlatformTile(visual, transform, rise, keepLeft: true, keepRight: true);
				return;
			}
			float num2 = (float)(-(tiles - 1)) * PlatformDimensions.Default.x * 0.5f;
			List<Transform> list = new List<Transform>();
			for (int num3 = 1; num3 < tiles; num3++)
			{
				Transform transform2 = Object.Instantiate(transform.gameObject, visual, worldPositionStays: false).transform;
				transform2.name = "Remade platform tile";
				list.Add(transform2);
			}
			for (int num4 = 0; num4 < tiles; num4++)
			{
				Transform transform3 = ((num4 == 0) ? transform : list[num4 - 1]);
				transform3.localPosition = machineRemakeView.PlatformRestPosition + Vector3.right * (num2 + (float)num4 * PlatformDimensions.Default.x);
				PosePlatformTile(visual, transform3, rise, num4 == 0, num4 == tiles - 1);
			}
		}

		private static void PosePlatformTile(Transform visual, Transform root, float rise, bool keepLeft, bool keepRight)
		{
			Vector3 vector = visual.TransformVector(Vector3.up);
			foreach (Transform item in root)
			{
				string name = item.name;
				bool flag = name.StartsWith("Legs") || name.StartsWith("COL_Leg");
				if (name.StartsWith("Legs") || name.StartsWith("Feet") || name.StartsWith("Side") || name.StartsWith("COL_Leg") || name.StartsWith("COL_Lip") || name.StartsWith("COL_Beam"))
				{
					float num = SideOf(visual, root, item);
					if (num != 0f)
					{
						item.gameObject.SetActive((num < 0f) ? keepLeft : keepRight);
					}
				}
				if (!name.StartsWith("Feet"))
				{
					if (flag)
					{
						float num2 = Bottom(visual, item);
						ScaleAlong(item, visual, Vector3.up, Mathf.Max(0.1f, (2.975f + rise) / 2.975f));
						item.position += visual.TransformVector(Vector3.up * (num2 - Bottom(visual, item)));
					}
					else
					{
						item.localPosition += root.InverseTransformVector(vector * rise);
					}
				}
			}
		}

		private static void ScaleAlong(Transform node, Transform visual, Vector3 visualAxis, float factor)
		{
			Vector3 vector = node.InverseTransformVector(visual.TransformVector(visualAxis));
			vector = new Vector3(Mathf.Abs(vector.x), Mathf.Abs(vector.y), Mathf.Abs(vector.z));
			int index = ((!(vector.x > vector.y)) ? ((vector.y > vector.z) ? 1 : 2) : ((!(vector.x > vector.z)) ? 2 : 0));
			Vector3 localScale = node.localScale;
			localScale[index] *= factor;
			node.localScale = localScale;
		}

		private static float Bottom(Transform visual, Transform node)
		{
			MeshFilter component = node.GetComponent<MeshFilter>();
			if (component == null || component.sharedMesh == null)
			{
				return visual.InverseTransformPoint(node.position).y;
			}
			Bounds bounds = component.sharedMesh.bounds;
			float num = float.PositiveInfinity;
			for (int i = 0; i < 8; i++)
			{
				Vector3 position = bounds.center + Vector3.Scale(bounds.extents, new Vector3(((i & 1) != 0) ? 1 : (-1), ((i & 2) != 0) ? 1 : (-1), ((i & 4) != 0) ? 1 : (-1)));
				num = Mathf.Min(num, visual.InverseTransformPoint(node.TransformPoint(position)).y);
			}
			return num;
		}

		private static float SideOf(Transform visual, Transform root, Transform node)
		{
			MeshFilter component = node.GetComponent<MeshFilter>();
			if (component == null || component.sharedMesh == null)
			{
				return 0f;
			}
			Vector3 vector = visual.InverseTransformPoint(node.TransformPoint(component.sharedMesh.bounds.center)) - visual.InverseTransformPoint(root.position);
			if (!(Mathf.Abs(vector.x) > 1.5f))
			{
				return 0f;
			}
			return Mathf.Sign(vector.x);
		}

		private static void FitTo(GameObject model, Bounds original)
		{
			List<Renderer> list = new List<Renderer>(model.GetComponentsInChildren<Renderer>());
			list.RemoveAll((Renderer part) => part.name.StartsWith("COL_"));
			if (TryBounds(list, out var bounds) && !(bounds.size.y < 0.01f))
			{
				model.transform.localScale *= original.size.y / bounds.size.y;
				TryBounds(list, out bounds);
				model.transform.position += new Vector3(original.center.x - bounds.center.x, original.min.y - bounds.min.y, original.center.z - bounds.center.z);
			}
		}

		private static bool TryBounds(List<Renderer> renderers, out Bounds bounds)
		{
			bounds = default;
			bool flag = false;
			foreach (Renderer renderer in renderers)
			{
				if (!(renderer == null) && !(renderer is ParticleSystemRenderer))
				{
					if (!flag)
					{
						bounds = renderer.bounds;
						flag = true;
					}
					else
					{
						bounds.Encapsulate(renderer.bounds);
					}
				}
			}
			return flag;
		}

		private static bool IsFunctional(Collider collider)
		{
			string name = collider.name;
			if (!name.Contains("Deck") && !name.Contains("Belt") && !name.Contains("Surface") && !name.Contains("Intake") && !name.Contains("Side rail") && !(name == "Press head") && !(name == "Diverter"))
			{
				if (collider.sharedMaterial != null)
				{
					return collider.sharedMaterial == ConveyorContinuousDeck.DeckMaterial;
				}
				return false;
			}
			return true;
		}

		private static int BuildProxies(GameObject model, bool placed, HayTool tool, Transform frame, bool hasDeck, List<Collider> passThrough)
		{
			int num = 0;
			List<Bounds> lanes = (placed ? CargoLanes(tool) : null);
			Transform[] componentsInChildren = model.GetComponentsInChildren<Transform>(includeInactive: true);
			foreach (Transform transform in componentsInChildren)
			{
				if (!transform.name.StartsWith("COL_"))
				{
					continue;
				}
				Renderer component = transform.GetComponent<Renderer>();
				MeshFilter component2 = transform.GetComponent<MeshFilter>();
				if (component != null)
				{
					component.enabled = false;
					if (Application.isPlaying)
					{
						Object.Destroy(component);
					}
					else
					{
						Object.DestroyImmediate(component);
					}
				}
				if (!placed || component2 == null || component2.sharedMesh == null || !WantsProxy(transform, model.transform, tool, hasDeck, lanes, frame, component2.sharedMesh.bounds, out var inLane))
				{
					continue;
				}
				if (tool == HayTool.RobotArm || (!Application.isEditor && !component2.sharedMesh.isReadable))
				{
					BoxCollider boxCollider = transform.gameObject.AddComponent<BoxCollider>();
					boxCollider.center = component2.sharedMesh.bounds.center;
					boxCollider.size = component2.sharedMesh.bounds.size;
					if (inLane)
					{
						passThrough.Add(boxCollider);
					}
					num++;
				}
				else
				{
					MeshCollider meshCollider = transform.gameObject.AddComponent<MeshCollider>();
					meshCollider.sharedMesh = component2.sharedMesh;
					meshCollider.convex = true;
					if (inLane)
					{
						passThrough.Add(meshCollider);
					}
					num++;
				}
			}
			return num;
		}

		private static bool WantsProxy(Transform node, Transform model, HayTool tool, bool hasDeck, List<Bounds> lanes, Transform frame, Bounds mesh, out bool inLane)
		{
			inLane = false;
			string text = node.name.Substring("COL_".Length);
			if (text.StartsWith("Deck") || text.StartsWith("InclineFloor"))
			{
				return !hasDeck;
			}
			if (tool == HayTool.Platform && text.StartsWith("Lip"))
			{
				return false;
			}
			switch (tool)
			{
			case HayTool.BalePress:
				return false;
			case HayTool.Shredder:
				if (text.StartsWith("Tray"))
				{
					return false;
				}
				break;
			}
			if (node.parent != model && tool != HayTool.RobotArm && tool != HayTool.RobotVacuum && tool != HayTool.Drone)
			{
				return false;
			}
			if (lanes == null)
			{
				return true;
			}
			Bounds bounds = LocalBounds(node, frame, mesh);
			foreach (Bounds lane in lanes)
			{
				if (lane.Intersects(bounds))
				{
					inLane = true;
					break;
				}
			}
			return true;
		}

		private static Bounds LocalBounds(Transform node, Transform frame, Bounds mesh)
		{
			Matrix4x4 matrix4x = frame.worldToLocalMatrix * node.localToWorldMatrix;
			Bounds result = new Bounds(matrix4x.MultiplyPoint3x4(mesh.center), Vector3.zero);
			for (int i = 0; i < 8; i++)
			{
				result.Encapsulate(matrix4x.MultiplyPoint3x4(mesh.center + Vector3.Scale(mesh.extents, new Vector3(((i & 1) != 0) ? 1 : (-1), ((i & 2) != 0) ? 1 : (-1), ((i & 4) != 0) ? 1 : (-1)))));
			}
			return result;
		}

		private static List<Bounds> CargoLanes(HayTool tool)
		{
			if (!FactoryCatalog.IsMachine(tool) && tool != HayTool.ConveyorTJunction && tool != HayTool.Joiner && tool != HayTool.ConveyorDetector)
			{
				return null;
			}
			int num = FactoryCatalog.PortCount(tool);
			List<Bounds> lanes = new List<Bounds>();
			float deck = 0.44f;
			if (num == 2)
			{
				Path(Surface(FactoryCatalog.Port(tool, 0)), Surface(FactoryCatalog.Port(tool, 1)));
			}
			else
			{
				Vector3 to = Surface(new Vector3(0f, FactoryCatalog.Port(tool, 0).y, 0f));
				for (int i = 0; i < num; i++)
				{
					Path(Surface(FactoryCatalog.Port(tool, i)), to);
				}
			}
			return lanes;
			void Path(Vector3 from, Vector3 b)
			{
				int num2 = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, b) / 0.25f));
				for (int j = 0; j <= num2; j++)
				{
					Vector3 vector = Vector3.Lerp(from, b, (float)j / (float)num2);
					lanes.Add(new Bounds(vector + Vector3.up * 0.4f, new Vector3(1f, 0.72f, 1f)));
				}
			}
			Vector3 Surface(Vector3 port)
			{
				return new Vector3(port.x, Mathf.Max(port.y + deck, deck), port.z);
			}
		}

		private static void Restyle(GameObject visual)
		{
			Renderer[] componentsInChildren = visual.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				if (!IsCargoOrUi(renderer))
				{
					Material[] sharedMaterials = renderer.sharedMaterials;
					for (int j = 0; j < sharedMaterials.Length; j++)
					{
						sharedMaterials[j] = SlotMaterial(renderer.name.Contains("Rung") ? "Trim" : "Body", Color.white);
					}
					renderer.sharedMaterials = sharedMaterials;
				}
			}
		}

		private static bool KeepsOriginalPart(HayTool tool, Renderer renderer)
		{
			return KeepsOriginalPart(tool, renderer.transform);
		}

		private static bool KeepsOriginalPart(HayTool tool, Transform part)
		{
			string text = tool switch
			{
				HayTool.RobotVacuum => "Dock", 
				HayTool.BlueprintShelf => "Blueprint places", 
				_ => null, 
			};
			if (text == null)
			{
				return false;
			}
			Transform transform = part;
			while (transform != null)
			{
				if (transform.name == text)
				{
					return true;
				}
				transform = transform.parent;
			}
			return false;
		}

		private static bool IsCargoOrUi(Renderer renderer)
		{
			Transform transform = renderer.transform;
			while (transform != null)
			{
				string name = transform.name;
				if (name.StartsWith("Carried") || name.Contains("Label") || name.Contains("Outline") || name.Contains("warning") || name.Contains("Warning") || name == "Remade model")
				{
					return true;
				}
				transform = transform.parent;
			}
			if (!(renderer is ParticleSystemRenderer) && !(renderer is LineRenderer) && !(renderer is TrailRenderer) && !(renderer is SpriteRenderer))
			{
				return renderer.GetComponent<TMP_Text>() != null;
			}
			return true;
		}

		internal static void ApplyPalette(GameObject model)
		{
			Renderer[] componentsInChildren = model.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				if (renderer.name.StartsWith("COL_"))
				{
					continue;
				}
				Material[] sharedMaterials = renderer.sharedMaterials;
				for (int j = 0; j < sharedMaterials.Length; j++)
				{
					if (sharedMaterials[j] != null)
					{
						sharedMaterials[j] = SlotMaterial(Slot(sharedMaterials[j].name), Tint(sharedMaterials[j]));
					}
				}
				renderer.sharedMaterials = sharedMaterials;
				renderer.shadowCastingMode = ShadowCastingMode.On;
			}
		}

		private static string Slot(string name)
		{
			if (!name.Contains("Belt"))
			{
				if (!name.Contains("Working"))
				{
					if (!name.Contains("Trim"))
					{
						if (!name.Contains("Accent"))
						{
							return "Body";
						}
						return "Accent";
					}
					return "Trim";
				}
				return "Working";
			}
			return "Belt";
		}

		internal static Material SlotMaterial(string slot, Color accent)
		{
			if (global::RecoveryArt.Ready) return global::RecoveryArt.MachineMaterial(slot, accent);
			string key = ((slot == "Accent") ? ("Accent:" + ColorUtility.ToHtmlStringRGB(accent)) : slot);
			if (palette.TryGetValue(key, out var value) && value != null)
			{
				return value;
			}
			Material material = slot switch
			{
				"Working" => global::RecoveryArt.LoadMaterial("MachineRemakes/Materials/MachineWorking") ?? global::RecoveryArt.LoadMaterial("NeedleInAHaystack/Materials/PropTexturePass/Shredder_Hay_Shredder_Industrial_Black_Textured"), 
				"Trim" => global::RecoveryArt.LoadMaterial("MachineRemakes/Materials/MachineTrim") ?? global::RecoveryArt.LoadMaterial("NeedleInAHaystack/Materials/PropTexturePass/ConveyorRailTextured"), 
				"Belt" => global::RecoveryArt.LoadMaterial("NeedleInAHaystack/Materials/ConveyorBeltAnimated"), 
				_ => global::RecoveryArt.LoadMaterial("MachineRemakes/Materials/MachineBody") ?? global::RecoveryArt.LoadMaterial("NeedleInAHaystack/Materials/PropTexturePass/Shredder_Hay_Shredder_Industrial_Yellow_Textured"), 
			};
			if (slot == "Accent" && material != null)
			{
				material = new Material(material)
				{
					name = "Remade accent",
					hideFlags = HideFlags.DontSave
				};
				material.SetColor("_BaseColor", accent);
			}
			palette[key] = material;
			return material;
		}

		private static Color Tint(Material material)
		{
			if (!material.HasProperty("_BaseColor"))
			{
				if (!material.HasProperty("_Color"))
				{
					return Color.white;
				}
				return material.color;
			}
			return material.GetColor("_BaseColor");
		}

		internal static bool TryGetTerminal(Transform machine, string name, out Vector3 point)
		{
			point = default;
			MachineRemakeView machineRemakeView = ((machine != null) ? machine.GetComponentInChildren<MachineRemakeView>() : null);
			if (machineRemakeView == null || machineRemakeView.Model == null)
			{
				return false;
			}
			Transform transform = machineRemakeView.FindTerminal(name);
			if (transform == null)
			{
				return false;
			}
			point = transform.position;
			return true;
		}
	}
}
