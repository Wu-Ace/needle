using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class MachineRemakeView : MonoBehaviour
	{
		private sealed class Link
		{
			public Transform Joint;

			public Transform Next;

			public Transform Pivot;

			public Quaternion Offset;

			public float Length;
		}

		private sealed class Follow
		{
			public Transform Source;

			public Transform Target;

			public Quaternion Offset;

			public Vector3 RestScale;

			public Vector3 SourceRestScale;

			public bool Position;

			public bool Scale;
		}

		private sealed class Delta
		{
			public Transform Source;

			public Transform Target;

			public Vector3 SourceRest;

			public Vector3 TargetRest;

			public Quaternion SourceRestRotation;

			public Quaternion TargetRestRotation;
		}

		internal readonly List<Renderer> Hidden = new List<Renderer>();

		internal readonly HashSet<Collider> Retired = new HashSet<Collider>();

		private readonly Dictionary<string, Transform> terminals = new Dictionary<string, Transform>();

		private GameObject terminalModel;

		private readonly List<(Transform node, Vector3 position, Vector3 scale, bool active)> platformRest = new List<(Transform, Vector3, Vector3, bool)>();

		private HayTool tool;

		private Transform droneBody;

		private bool droneAttached;

		private Transform clutcherGrip;

		private Transform clutcherPiston;

		private Transform remadeGrip;

		private Transform remadePiston;

		private Transform roller0;

		private Transform roller1;

		private HayInventoryWorldItem machine;

		private float rollerSpeed;

		private bool placedMachine;

		private readonly List<Link> links = new List<Link>();

		private readonly List<Follow> follows = new List<Follow>();

		private Transform turret;

		private Transform shoulderJoint;

		private Quaternion turretOffset;

		private bool armBound;

		private readonly List<Delta> deltas = new List<Delta>();

		private Transform splitterGate;

		private Vector3 splitterGateRest;

		private Quaternion splitterGateRestRotation;

		private float splitterGateAngle;

		private bool vacuumAttached;

		private Delta pressRodDelta;

		private Transform[] pressRods;

		private Vector3[] pressRodTops;

		private Transform pumpBeam;

		private Transform pumpPitman;

		private Transform pumpBridle;

		private Transform pumpCrankPin;

		private Vector3 pumpBearing;

		private Vector3 pumpEqualizer;

		private Vector3 pumpCrankPinRest;

		private Vector3 pumpHanger;

		private Vector3 pumpPitmanRest;

		private Vector3 pumpBridleRest;

		private Quaternion pumpBeamRestRotation;

		private Quaternion pumpPitmanRestRotation;

		private Quaternion pumpBridleRestRotation;

		private float pumpPitmanLength;

		private float pumpBranch;

		private Transform sorterFlap;

		private Quaternion sorterFlapRest;

		private float sorterFlapOpenAngle;

		private float sorterFlapAngle;

		private bool sorterFlapOpensForPortOne;

		private bool armGripBound;

		private Transform armWrist;

		private float clawBindWristScale = 1f;

		private Transform clawLeft;

		private Transform clawRight;

		private Transform tipLeft;

		private Transform tipRight;

		private Vector3 clawLeftRest;

		private Vector3 clawRightRest;

		private Vector3 clawAxisLocal;

		private float clawRestGap;

		private float tipClosedGap;

		private Quaternion clawLeftRestRotation;

		private Quaternion clawRightRestRotation;

		private Vector3 clawLeftHinge;

		private Vector3 clawRightHinge;

		private Vector3 clawHingeAxisLocal;

		private float clawLength;

		private AutomationArmRig clawRig;

		private static readonly string[] ClutcherJawNames = new string[3] { "Jaw0", "Jaw1", "Jaw2" };

		internal GameObject Model { get; private set; }

		internal bool Placed { get; private set; }

		internal Vector3 PlatformRestPosition { get; private set; }

		internal Vector3 PlatformRestScale { get; private set; } = Vector3.one;

		internal Transform FindTerminal(string name)
		{
			if (Model == null)
			{
				return null;
			}
			if (terminalModel != Model)
			{
				terminals.Clear();
				terminalModel = Model;
			}
			if (terminals.TryGetValue(name, out var value))
			{
				return value;
			}
			Transform transform = null;
			Transform[] componentsInChildren = Model.GetComponentsInChildren<Transform>(includeInactive: true);
			foreach (Transform transform2 in componentsInChildren)
			{
				if (transform2.name == name)
				{
					transform = transform2;
					break;
				}
			}
			terminals[name] = transform;
			return transform;
		}

		internal void Configure(HayTool machineTool, GameObject model, bool placed)
		{
			tool = machineTool;
			Model = model;
			Placed = placed;
			if (machineTool == HayTool.Platform)
			{
				PlatformRestPosition = model.transform.localPosition;
				PlatformRestScale = model.transform.localScale;
				foreach (Transform item in model.transform)
				{
					platformRest.Add((item, item.localPosition, item.localScale, item.gameObject.activeSelf));
				}
			}
			droneBody = Find(model.transform, "DroneBody");
			remadeGrip = Find(model.transform, "Grip");
			remadePiston = Find(model.transform, "Piston");
			roller0 = Find(model.transform, "Roller0");
			roller1 = Find(model.transform, "Roller1");
			placedMachine = placed;
			if (machineTool == HayTool.BalePress)
			{
				AddDelta("Press head", "PressPlate");
				if (deltas.Count > 0 && deltas[deltas.Count - 1].Target != null && deltas[deltas.Count - 1].Target.name == "PressPlate")
				{
					BindPressRods(deltas[deltas.Count - 1], "COL_Ram", "COL_Ram1");
				}
			}
			if (machineTool == HayTool.HayMolder)
			{
				AddDelta("Press head", "Head");
				Delta delta = ((deltas.Count > 0) ? deltas[deltas.Count - 1] : null);
				if (delta != null && delta.Target != null && delta.Target.name == "Head")
				{
					float num = ((base.transform.lossyScale.x > 0f) ? (Model.transform.lossyScale.magnitude / base.transform.lossyScale.magnitude) : 1f);
					BindPressRodsAt(delta, 0.09f * num, delta.TargetRest + new Vector3(-0.32f, 0.02f, 0f) * num, delta.TargetRest + new Vector3(0.32f, 0.02f, 0f) * num);
				}
			}
			if (machineTool == HayTool.Sorter)
			{
				BindSorterFlap();
			}
			if (machineTool == HayTool.OilPump)
			{
				AddDelta("Crank", "Crank");
				BindPumpJack();
			}
			if (machineTool == HayTool.Sprinkler)
			{
				AddDelta("Sprinkler head", "Head");
				BindSprinklerNozzles();
			}
			if (machineTool == HayTool.Splitter)
			{
				splitterGate = Find(model.transform, "GateFlap");
				if (splitterGate != null)
				{
					splitterGateRest = base.transform.InverseTransformPoint(splitterGate.position);
					splitterGateRestRotation = Quaternion.Inverse(base.transform.rotation) * splitterGate.rotation;
				}
			}
		}

		private void AddDelta(string source, string target)
		{
			Transform transform = base.transform.Find(source);
			Transform transform2 = Find(Model.transform, target);
			if (!(transform == null) && !(transform2 == null))
			{
				deltas.Add(new Delta
				{
					Source = transform,
					Target = transform2,
					SourceRest = transform.localPosition,
					SourceRestRotation = transform.localRotation,
					TargetRest = base.transform.InverseTransformPoint(transform2.position),
					TargetRestRotation = Quaternion.Inverse(base.transform.rotation) * transform2.rotation
				});
			}
		}

		private void BindPressRods(Delta plate, params string[] rams)
		{
			List<Transform> list = new List<Transform>();
			List<Vector3> list2 = new List<Vector3>();
			Material sharedMaterial = MachineRemakes.SlotMaterial("Trim", Color.white);
			foreach (string text in rams)
			{
				Transform transform = Find(Model.transform, text);
				if (transform == null)
				{
					continue;
				}
				Bounds bounds;
				if (transform.TryGetComponent<Renderer>(out var component))
				{
					bounds = component.bounds;
				}
				else
				{
					if (!transform.TryGetComponent<Collider>(out var component2))
					{
						continue;
					}
					bounds = component2.bounds;
				}
				GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
				gameObject.name = "Press ram rod";
				Object.Destroy(gameObject.GetComponent<Collider>());
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				gameObject.GetComponent<Renderer>().sharedMaterial = sharedMaterial;
				float num = Mathf.Min(bounds.size.x, bounds.size.z) * 0.7f;
				gameObject.transform.localScale = new Vector3(num, 0.001f, num);
				gameObject.SetActive(value: false);
				list.Add(gameObject.transform);
				list2.Add(base.transform.InverseTransformPoint(bounds.center - Vector3.up * bounds.extents.y));
			}
			if (list.Count != 0)
			{
				pressRodDelta = plate;
				pressRods = list.ToArray();
				pressRodTops = list2.ToArray();
			}
		}

		private void BindPressRodsAt(Delta plate, float width, params Vector3[] tops)
		{
			Material sharedMaterial = MachineRemakes.SlotMaterial("Trim", Color.white);
			Transform[] array = new Transform[tops.Length];
			for (int i = 0; i < tops.Length; i++)
			{
				GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
				gameObject.name = "Press ram rod";
				Object.Destroy(gameObject.GetComponent<Collider>());
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				gameObject.GetComponent<Renderer>().sharedMaterial = sharedMaterial;
				gameObject.transform.localScale = new Vector3(width, 0.001f, width);
				gameObject.SetActive(value: false);
				array[i] = gameObject.transform;
			}
			pressRodDelta = plate;
			pressRods = array;
			pressRodTops = tops;
		}

		private void ExtendPressRods()
		{
			if (pressRods == null || pressRodDelta?.Source == null)
			{
				return;
			}
			float num = pressRodDelta.SourceRest.y - pressRodDelta.Source.localPosition.y;
			bool flag = num > 0.005f;
			for (int i = 0; i < pressRods.Length; i++)
			{
				Transform transform = pressRods[i];
				if (!(transform == null))
				{
					if (transform.gameObject.activeSelf != flag)
					{
						transform.gameObject.SetActive(flag);
					}
					if (flag)
					{
						Vector3 localScale = transform.localScale;
						localScale.y = num * 0.5f;
						transform.localScale = localScale;
						transform.localPosition = pressRodTops[i] - Vector3.up * (num * 0.5f);
					}
				}
			}
		}

		private void FollowDeltas()
		{
			foreach (Delta delta in deltas)
			{
				if (!(delta.Source == null) && !(delta.Target == null))
				{
					Vector3 vector = delta.Source.localPosition - delta.SourceRest;
					Quaternion quaternion = delta.Source.localRotation * Quaternion.Inverse(delta.SourceRestRotation);
					delta.Target.SetPositionAndRotation(base.transform.TransformPoint(delta.TargetRest + vector), base.transform.rotation * quaternion * delta.TargetRestRotation);
				}
			}
		}

		private void BindPumpJack()
		{
			pumpBeam = Find(Model.transform, "WalkingBeam");
			pumpPitman = Find(Model.transform, "Pitman");
			pumpBridle = Find(Model.transform, "Bridle");
			pumpCrankPin = Find(Model.transform, "CrankPin");
			Transform transform = Find(Model.transform, "EqualizerPin");
			Transform transform2 = Find(Model.transform, "BridleHanger");
			if (pumpBeam == null || pumpPitman == null || pumpBridle == null || pumpCrankPin == null || transform == null || transform2 == null)
			{
				pumpBeam = null;
				return;
			}
			pumpBearing = base.transform.InverseTransformPoint(pumpBeam.position);
			pumpEqualizer = base.transform.InverseTransformPoint(transform.position);
			pumpCrankPinRest = base.transform.InverseTransformPoint(pumpCrankPin.position);
			pumpHanger = base.transform.InverseTransformPoint(transform2.position);
			pumpPitmanRest = base.transform.InverseTransformPoint(pumpPitman.position);
			pumpBridleRest = base.transform.InverseTransformPoint(pumpBridle.position);
			Quaternion quaternion = Quaternion.Inverse(base.transform.rotation);
			pumpBeamRestRotation = quaternion * pumpBeam.rotation;
			pumpPitmanRestRotation = quaternion * pumpPitman.rotation;
			pumpBridleRestRotation = quaternion * pumpBridle.rotation;
			pumpPitmanLength = (pumpCrankPinRest - pumpEqualizer).magnitude;
			float num = Mathf.DeltaAngle(PlaneAngle(pumpCrankPinRest - pumpBearing), PlaneAngle(pumpEqualizer - pumpBearing));
			pumpBranch = ((num >= 0f) ? 1f : (-1f));
		}

		private void BindSprinklerNozzles()
		{
			Transform transform = base.transform.Find("Sprinkler head");
			if (transform == null)
			{
				return;
			}
			int num = 0;
			foreach (Transform item in transform)
			{
				if (!(item.name != "Nozzle"))
				{
					Transform transform3 = Find(Model.transform, "Nozzle" + num++);
					if (transform3 != null)
					{
						item.position = transform3.position;
					}
				}
			}
		}

		private static float PlaneAngle(Vector3 direction)
		{
			return Mathf.Atan2(direction.z, direction.y) * 57.29578f;
		}

		private void WorkPumpJack()
		{
			if (!(pumpCrankPin == null))
			{
				Vector3 vector = base.transform.InverseTransformPoint(pumpCrankPin.position);
				Vector3 vector2 = pumpEqualizer - pumpBearing;
				Vector3 direction = vector - pumpBearing;
				Vector2 vector3 = new Vector2(vector2.y, vector2.z);
				Vector2 vector4 = new Vector2(direction.y, direction.z);
				if (!(vector3.sqrMagnitude < 1E-06f) && !(vector4.sqrMagnitude < 1E-06f))
				{
					float value = (vector3.sqrMagnitude + vector4.sqrMagnitude - pumpPitmanLength * pumpPitmanLength) / (2f * vector3.magnitude * vector4.magnitude);
					Quaternion quaternion = Quaternion.AngleAxis(Mathf.DeltaAngle(0f, PlaneAngle(direction) - PlaneAngle(vector2) + pumpBranch * Mathf.Acos(Mathf.Clamp(value, -1f, 1f)) * 57.29578f), Vector3.right);
					pumpBeam.SetPositionAndRotation(base.transform.TransformPoint(pumpBearing), base.transform.rotation * quaternion * pumpBeamRestRotation);
					Vector3 vector5 = pumpBearing + quaternion * vector2;
					Quaternion quaternion2 = Quaternion.AngleAxis(Mathf.DeltaAngle(PlaneAngle(pumpCrankPinRest - pumpEqualizer), PlaneAngle(vector - vector5)), Vector3.right);
					pumpPitman.SetPositionAndRotation(base.transform.TransformPoint(vector5 + quaternion2 * (pumpPitmanRest - pumpEqualizer)), base.transform.rotation * quaternion2 * pumpPitmanRestRotation);
					float num = (pumpBearing + quaternion * (pumpHanger - pumpBearing)).y - pumpHanger.y;
					pumpBridle.SetPositionAndRotation(base.transform.TransformPoint(pumpBridleRest + Vector3.up * num), base.transform.rotation * pumpBridleRestRotation);
				}
			}
		}

		private void BindSorterFlap()
		{
			sorterFlap = Find(Model.transform, "Flipper");
			Transform transform = Find(Model.transform, "FlipperTip");
			Transform transform2 = Find(Model.transform, "FlipperOpenTip");
			if (sorterFlap == null || transform == null || transform2 == null)
			{
				sorterFlap = null;
				return;
			}
			Vector3 up = base.transform.up;
			Vector3 vector = Vector3.ProjectOnPlane(transform.position - sorterFlap.position, up);
			Vector3 to = Vector3.ProjectOnPlane(transform2.position - sorterFlap.position, up);
			sorterFlapOpenAngle = Vector3.SignedAngle(vector, to, up);
			sorterFlapRest = Quaternion.Inverse(base.transform.rotation) * sorterFlap.rotation;
			sorterFlapOpensForPortOne = base.transform.InverseTransformPoint(sorterFlap.position).x < 0f;
		}

		private void SwingSorterFlap()
		{
			if (sorterFlap == null)
			{
				return;
			}
			if (placedMachine && machine == null)
			{
				machine = GetComponentInParent<HayInventoryWorldItem>();
			}
			float target = 0f;
			if (machine != null && machine.IsSpawned)
			{
				byte phase = machine.PresentedAutomation(out var _).Phase;
				target = ((phase == (sorterFlapOpensForPortOne ? 1 : 2)) ? sorterFlapOpenAngle : 0f);
				if (phase != 1 && phase != 2)
				{
					target = ((sorterFlapAngle == sorterFlapOpenAngle) ? sorterFlapOpenAngle : 0f);
				}
			}
			sorterFlapAngle = Mathf.MoveTowards(sorterFlapAngle, target, 360f * Time.deltaTime);
			sorterFlap.rotation = Quaternion.AngleAxis(sorterFlapAngle, base.transform.up) * base.transform.rotation * sorterFlapRest;
		}

		private void SwingSplitterGate()
		{
			if (splitterGate == null)
			{
				return;
			}
			if (placedMachine && machine == null)
			{
				machine = GetComponentInParent<HayInventoryWorldItem>();
			}
			if (machine != null && machine.IsSpawned)
			{
				AutomationFlightState automationFlightState = machine.PresentedAutomation(out var _);
				byte phase = automationFlightState.Phase;
				if (phase == 1 || phase == 2)
				{
					splitterGateAngle = Mathf.MoveTowards(splitterGateAngle, (automationFlightState.Phase == 1) ? (-28f) : 28f, 240f * Time.deltaTime);
				}
			}
			splitterGate.SetPositionAndRotation(base.transform.TransformPoint(splitterGateRest), Quaternion.AngleAxis(splitterGateAngle, base.transform.up) * base.transform.rotation * splitterGateRestRotation);
		}

		private void AttachVacuum()
		{
			if (!vacuumAttached && placedMachine)
			{
				Transform transform = base.transform.Find("Model");
				if (!(transform == null))
				{
					Model.transform.SetParent(transform, worldPositionStays: true);
					vacuumAttached = true;
				}
			}
		}

		private void SpinRollers()
		{
			if (placedMachine && machine == null)
			{
				machine = GetComponentInParent<HayInventoryWorldItem>();
			}
			bool flag = machine != null && machine.ToolActive && machine.HasPower;
			rollerSpeed = Mathf.MoveTowards(rollerSpeed, flag ? 420f : 0f, 600f * Time.deltaTime);
			if (!(rollerSpeed <= 0f))
			{
				float num = rollerSpeed * Time.deltaTime;
				if (roller0 != null)
				{
					roller0.Rotate(num, 0f, 0f, Space.Self);
				}
				if (roller1 != null)
				{
					roller1.Rotate(0f - num, 0f, 0f, Space.Self);
				}
			}
		}

		private void BindArm()
		{
			armBound = true;
			shoulderJoint = Joint("joint1_");
			Transform transform = Joint("joint2_");
			Transform transform2 = Joint("joint3_");
			turret = Find(Model.transform, "Turret");
			Transform transform3 = Find(Model.transform, "UpperArm");
			Transform transform4 = Find(Model.transform, "Forearm");
			Transform transform5 = Find(Model.transform, "Wrist");
			if (turret != null && shoulderJoint != null)
			{
				turretOffset = Quaternion.Inverse(Yaw(shoulderJoint)) * turret.rotation;
			}
			Vector3? end = ((transform4 != null) ? new Vector3?(transform4.position) : ((Vector3?)null));
			Vector3? end2 = ((transform5 != null) ? new Vector3?(transform5.position) : ((Vector3?)null));
			Transform[] array = new Transform[3] { transform3, transform4, transform5 };
			foreach (Transform transform6 in array)
			{
				if (transform6 != null)
				{
					transform6.SetParent(Model.transform, worldPositionStays: true);
				}
			}
			AddLink(shoulderJoint, transform, transform3, end);
			AddLink(transform, transform2, transform4, end2);
			Add(transform2, transform5, position: true);
			armWrist = transform2;
			BindClaws(Joint("joint5_"), Joint("joint7_"), transform5);
			void Add(Transform source, Transform part, bool position, bool scale = false)
			{
				if (!(source == null) && !(part == null))
				{
					follows.Add(new Follow
					{
						Source = source,
						Target = part,
						Offset = Quaternion.Inverse(source.rotation) * part.rotation,
						RestScale = part.localScale,
						SourceRestScale = source.lossyScale,
						Position = position,
						Scale = scale
					});
				}
			}
			void AddLink(Transform joint, Transform next, Transform part, Vector3? vector)
			{
				if (!(joint == null) && !(next == null) && !(part == null) && vector.HasValue)
				{
					Vector3 forward = vector.Value - part.position;
					if (!(forward.sqrMagnitude < 0.0001f))
					{
						Transform transform7 = new GameObject(part.name + " link").transform;
						transform7.SetParent(Model.transform, worldPositionStays: false);
						transform7.SetPositionAndRotation(part.position, Quaternion.LookRotation(forward, part.up));
						part.SetParent(transform7, worldPositionStays: true);
						links.Add(new Link
						{
							Joint = joint,
							Next = next,
							Pivot = transform7,
							Length = forward.magnitude,
							Offset = Quaternion.Inverse(joint.rotation) * transform7.rotation
						});
					}
				}
			}
			Transform Joint(string prefix)
			{
				Transform[] componentsInChildren = GetComponentsInChildren<Transform>(includeInactive: true);
				foreach (Transform transform7 in componentsInChildren)
				{
					if (transform7.name.StartsWith(prefix) && !transform7.IsChildOf(Model.transform))
					{
						return transform7;
					}
				}
				return null;
			}
		}

		private static Quaternion Yaw(Transform joint)
		{
			Vector3 forward = Vector3.ProjectOnPlane(joint.forward, Vector3.up);
			if (!(forward.sqrMagnitude > 0.0001f))
			{
				return Quaternion.identity;
			}
			return Quaternion.LookRotation(forward, Vector3.up);
		}

		private void BindClaws(Transform leftTip, Transform rightTip, Transform hand)
		{
			clawLeft = Find(Model.transform, "ClawLeft");
			clawRight = Find(Model.transform, "ClawRight");
			tipLeft = leftTip;
			tipRight = rightTip;
			if (clawLeft == null || clawRight == null || hand == null || clawLeft.parent != clawRight.parent)
			{
				clawLeft = (clawRight = null);
				return;
			}
			Bounds bounds = Of(clawLeft);
			Bounds bounds2 = Of(clawRight);
			Vector3 vector = bounds.center - bounds2.center;
			if (vector.sqrMagnitude < 0.0001f)
			{
				clawLeft = (clawRight = null);
				return;
			}
			vector.Normalize();
			float num = Extent(clawLeft, bounds.center, vector, furthest: false) + Vector3.Dot(bounds.center, vector);
			float num2 = Extent(clawRight, bounds2.center, vector, furthest: true) + Vector3.Dot(bounds2.center, vector);
			clawRestGap = num - num2;
			clawAxisLocal = clawLeft.parent.InverseTransformDirection(vector);
			clawLeftRest = clawLeft.localPosition;
			clawRightRest = clawRight.localPosition;
			clawLeftRestRotation = clawLeft.localRotation;
			clawRightRestRotation = clawRight.localRotation;
			Vector3 along = (bounds.center + bounds2.center) * 0.5f - hand.position;
			along -= vector * Vector3.Dot(along, vector);
			if (along.sqrMagnitude < 0.0001f)
			{
				along = -hand.up;
			}
			along.Normalize();
			Transform parent = clawLeft.parent;
			clawLeftHinge = parent.InverseTransformPoint(Hinge(clawLeft, bounds));
			clawRightHinge = parent.InverseTransformPoint(Hinge(clawRight, bounds2));
			clawLength = Mathf.Max(0.05f, Extent(clawLeft, bounds.center, along, furthest: true) - Extent(clawLeft, bounds.center, along, furthest: false));
			clawHingeAxisLocal = parent.InverseTransformDirection(Vector3.Cross(along, vector)).normalized;
			tipClosedGap = Vector3.Distance(tipLeft.position, tipRight.position);
			clawBindWristScale = ((armWrist != null) ? Mathf.Max(0.0001f, armWrist.lossyScale.x) : 1f);
			Vector3 Hinge(Transform claw, Bounds bounds3)
			{
				return bounds3.center + along * Extent(claw, bounds3.center, along, furthest: false);
			}
			static Bounds Of(Transform claw)
			{
				List<Renderer> list = new List<Renderer>(claw.GetComponentsInChildren<Renderer>());
				list.RemoveAll((Renderer renderer) => renderer.name.StartsWith("COL_"));
				Bounds result = ((list.Count > 0) ? list[0].bounds : new Bounds(claw.position, Vector3.zero));
				foreach (Renderer item in list)
				{
					result.Encapsulate(item.bounds);
				}
				return result;
			}
		}

		private static float Extent(Transform part, Vector3 origin, Vector3 direction, bool furthest)
		{
			float num = (furthest ? float.NegativeInfinity : float.PositiveInfinity);
			MeshFilter[] componentsInChildren = part.GetComponentsInChildren<MeshFilter>();
			foreach (MeshFilter meshFilter in componentsInChildren)
			{
				if (!(meshFilter.sharedMesh == null) && !meshFilter.name.StartsWith("COL_") && meshFilter.sharedMesh.isReadable)
				{
					Vector3[] vertices = meshFilter.sharedMesh.vertices;
					foreach (Vector3 position in vertices)
					{
						float b = Vector3.Dot(meshFilter.transform.TransformPoint(position) - origin, direction);
						num = (furthest ? Mathf.Max(num, b) : Mathf.Min(num, b));
					}
				}
			}
			if (!float.IsInfinity(num))
			{
				return num;
			}
			return 0f;
		}

		private void FollowClaws()
		{
			if (!(clawLeft == null) && !(tipLeft == null) && !(tipRight == null))
			{
				if ((object)clawRig == null)
				{
					clawRig = GetComponentInParent<AutomationArmRig>();
				}
				float num = ((armWrist != null) ? (Mathf.Max(0.0001f, armWrist.lossyScale.x) / clawBindWristScale) : 1f);
				float num2 = ((clawRig != null) ? clawRig.CargoWidth : 0.625f) + 0.02f + Mathf.Max(0f, Vector3.Distance(tipLeft.position, tipRight.position) / num - tipClosedGap);
				float num3 = Mathf.Clamp(Mathf.Atan2(x: clawLength * num, y: (num2 - clawRestGap) * 0.5f) * 57.29578f, -25f, 45f);
				Swing(clawLeft, clawLeftRest, clawLeftRestRotation, clawLeftHinge, num3);
				Swing(clawRight, clawRightRest, clawRightRestRotation, clawRightHinge, 0f - num3);
			}
			void Swing(Transform claw, Vector3 restPosition, Quaternion restRotation, Vector3 hinge, float degrees)
			{
				Quaternion quaternion = Quaternion.AngleAxis(degrees, clawHingeAxisLocal);
				claw.localRotation = quaternion * restRotation;
				claw.localPosition = hinge + quaternion * (restPosition - hinge);
			}
		}

		private void BindArmGrip()
		{
			armGripBound = true;
			AutomationArmRig componentInParent = GetComponentInParent<AutomationArmRig>();
			Transform transform = Find(Model.transform, "ClawLeft");
			Transform transform2 = Find(Model.transform, "ClawRight");
			Transform transform3 = Find(Model.transform, "Wrist");
			if (componentInParent == null || !componentInParent.Ready || transform == null || transform2 == null || transform3 == null)
			{
				return;
			}
			Vector3 wrist = componentInParent.Wrist;
			Vector3 vector = (Centroid(transform) + Centroid(transform2)) * 0.5f;
			Vector3 vector2 = vector - wrist;
			if (!(vector2.sqrMagnitude < 0.0001f))
			{
				vector2.Normalize();
				float num = Mathf.Max(Extent(transform, wrist, vector2, furthest: true), Extent(transform2, wrist, vector2, furthest: true));
				float num2 = PalmExtent(transform3, transform, transform2, wrist, vector2);
				if (!(num - num2 < 0.05f))
				{
					Vector3 vector3 = vector - (wrist + vector2 * Vector3.Dot(vector - wrist, vector2));
					componentInParent.SetClawGrip(wrist + vector3 + vector2 * num2, wrist + vector3 + vector2 * num);
				}
			}
		}

		private static Vector3 Centroid(Transform part)
		{
			Vector3 zero = Vector3.zero;
			int num = 0;
			MeshFilter[] componentsInChildren = part.GetComponentsInChildren<MeshFilter>();
			foreach (MeshFilter meshFilter in componentsInChildren)
			{
				if (!(meshFilter.sharedMesh == null) && meshFilter.sharedMesh.isReadable && !meshFilter.name.StartsWith("COL_"))
				{
					Vector3[] vertices = meshFilter.sharedMesh.vertices;
					foreach (Vector3 position in vertices)
					{
						zero += meshFilter.transform.TransformPoint(position);
						num++;
					}
				}
			}
			if (num <= 0)
			{
				return part.position;
			}
			return zero / num;
		}

		private static float PalmExtent(Transform hand, Transform left, Transform right, Vector3 wrist, Vector3 direction)
		{
			float num = float.NegativeInfinity;
			MeshFilter[] componentsInChildren = hand.GetComponentsInChildren<MeshFilter>();
			foreach (MeshFilter meshFilter in componentsInChildren)
			{
				if (!(meshFilter.sharedMesh == null) && meshFilter.sharedMesh.isReadable && !meshFilter.name.StartsWith("COL_") && !meshFilter.transform.IsChildOf(left) && !meshFilter.transform.IsChildOf(right))
				{
					Vector3[] vertices = meshFilter.sharedMesh.vertices;
					foreach (Vector3 position in vertices)
					{
						num = Mathf.Max(num, Vector3.Dot(meshFilter.transform.TransformPoint(position) - wrist, direction));
					}
				}
			}
			if (!float.IsInfinity(num))
			{
				return num;
			}
			return 0f;
		}

		private void FollowArm()
		{
			if (!armBound)
			{
				BindArm();
			}
			if (turret != null && shoulderJoint != null)
			{
				turret.rotation = Yaw(shoulderJoint) * turretOffset;
			}
			foreach (Link link in links)
			{
				if (!(link.Joint == null) && !(link.Next == null) && !(link.Pivot == null))
				{
					Vector3 toDirection = link.Next.position - link.Joint.position;
					if (!(toDirection.sqrMagnitude < 0.0001f))
					{
						Quaternion quaternion = link.Joint.rotation * link.Offset;
						quaternion = Quaternion.FromToRotation(quaternion * Vector3.forward, toDirection) * quaternion;
						link.Pivot.SetPositionAndRotation(link.Joint.position, quaternion);
						link.Pivot.localScale = new Vector3(1f, 1f, toDirection.magnitude / link.Length);
					}
				}
			}
			foreach (Follow follow in follows)
			{
				if (!(follow.Source == null) && !(follow.Target == null))
				{
					if (follow.Position)
					{
						follow.Target.position = follow.Source.position;
					}
					follow.Target.rotation = follow.Source.rotation * follow.Offset;
					if (follow.Scale && follow.SourceRestScale.x > 0.0001f)
					{
						follow.Target.localScale = follow.RestScale * (follow.Source.lossyScale.x / follow.SourceRestScale.x);
					}
				}
			}
			FollowClaws();
			if (!armGripBound && placedMachine)
			{
				BindArmGrip();
			}
		}

		internal bool IsRetired(Collider collider)
		{
			return Retired.Contains(collider);
		}

		internal void RestorePlatformRest()
		{
			Model.transform.localPosition = PlatformRestPosition;
			Model.transform.localScale = PlatformRestScale;
			foreach (var item in platformRest)
			{
				if (!(item.node == null))
				{
					item.node.localPosition = item.position;
					item.node.localScale = item.scale;
					item.node.gameObject.SetActive(item.active);
				}
			}
		}

		private void LateUpdate()
		{
			if (Model == null)
			{
				return;
			}
			foreach (Renderer item in Hidden)
			{
				if (item != null && item.enabled)
				{
					item.enabled = false;
				}
			}
			if (tool == HayTool.Drone && !droneAttached && droneBody != null)
			{
				Transform transform = Find((base.transform.parent != null) ? base.transform.parent : base.transform, "Flight");
				if (transform != null)
				{
					droneBody.SetParent(transform, worldPositionStays: true);
					droneAttached = true;
				}
			}
			if (tool == HayTool.RobotArm)
			{
				FollowArm();
			}
			if (tool == HayTool.Shredder)
			{
				SpinRollers();
			}
			if (tool == HayTool.RobotVacuum)
			{
				AttachVacuum();
			}
			if (tool == HayTool.Splitter)
			{
				SwingSplitterGate();
			}
			if (tool == HayTool.Sorter)
			{
				SwingSorterFlap();
			}
			if (deltas.Count > 0)
			{
				FollowDeltas();
			}
			if (pumpBeam != null)
			{
				WorkPumpJack();
			}
			if (pressRods != null)
			{
				ExtendPressRods();
			}
			if (tool != HayTool.Clutcher)
			{
				return;
			}
			if ((object)clutcherGrip == null)
			{
				clutcherGrip = base.transform.Find("Grip");
			}
			if ((object)clutcherPiston == null)
			{
				clutcherPiston = base.transform.Find("Piston");
			}
			if (clutcherGrip != null && remadeGrip != null)
			{
				remadeGrip.SetPositionAndRotation(clutcherGrip.position, clutcherGrip.rotation);
				for (int i = 0; i < 3; i++)
				{
					Transform transform2 = clutcherGrip.Find(ClutcherJawNames[i]);
					Transform transform3 = remadeGrip.Find(ClutcherJawNames[i]);
					if (transform2 != null && transform3 != null)
					{
						transform3.localPosition = transform2.localPosition;
					}
				}
			}
			if (clutcherPiston != null && remadePiston != null)
			{
				remadePiston.SetPositionAndRotation(clutcherPiston.position, clutcherPiston.rotation);
				remadePiston.localScale = clutcherPiston.localScale;
			}
		}

		private void OnDestroy()
		{
			if (droneAttached && droneBody != null)
			{
				Object.Destroy(droneBody.gameObject);
			}
		}

		private static Transform Find(Transform root, string name)
		{
			Transform[] componentsInChildren = root.GetComponentsInChildren<Transform>(includeInactive: true);
			foreach (Transform transform in componentsInChildren)
			{
				if (transform.name == name)
				{
					return transform;
				}
			}
			return null;
		}
	}
}
