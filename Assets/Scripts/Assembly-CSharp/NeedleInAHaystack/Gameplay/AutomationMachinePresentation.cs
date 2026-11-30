using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	[DefaultExecutionOrder(-600)]
	public sealed class AutomationMachinePresentation : MonoBehaviour
	{
		private HayInventoryWorldItem machine;

		private Transform model;

		private Transform flight;

		private Transform[] rotors;

		private Transform[] remadeRotors;

		private Renderer[] remadeRotorRenderers;

		private float nextRotorSearch;

		private float rotorSpeed;

		private const float RotorSpinDistance = 45f;

		private const float RotorSpeed = 1260f;

		private const float RotorIdleSpeed = 540f;

		private AudioSource flightAudio;

		private Rigidbody flightBody;

		private GameObject cargoVisual;

		private GameObject singleCargoVisual;

		private MeshRenderer singleCargoRenderer;

		private MeshFilter singleCargoFilter;

		private MaterialPropertyBlock singleCargoProperties;

		private byte lastCargoAppearance = byte.MaxValue;

		private bool carriesHandful;

		private const float HandfulGripWidth = 0.3f;

		private const float DroneHandfulScale = 1.9f;

		private const float DroneHandfulDrop = 0.2f;

		private float DroneGripOffset = 0.34f;

		private Vector3 droneModelRestScale;

		public Vector3 RiderVelocity { get; private set; }

		public AutomationArmRig Arm { get; private set; }

		public Vector3 GripPosition
		{
			get
			{
				if (machine.Tool != HayTool.Drone)
				{
					return Arm.Grip;
				}
				return flight.position - Vector3.up * DroneGripOffset;
			}
		}

		public void Configure(HayInventoryWorldItem owner)
		{
			if (owner.Tool == HayTool.RobotArm)
			{
				base.gameObject.AddComponent<MachineActionAudio>().Configure(owner);
			}
			machine = owner;
			model = base.transform.Find("Model");
			if (model == null)
			{
				return;
			}
			if (owner.Tool == HayTool.Drone)
			{
				droneModelRestScale = model.localScale;
				flight = new GameObject("Flight").transform;
				flight.SetParent(base.transform, worldPositionStays: false);
				model.SetParent(flight, worldPositionStays: true);
				flight.position = machine.transform.position + Vector3.up * (0.48f + DroneGripOffset);
				flightBody = flight.gameObject.AddComponent<Rigidbody>();
				flightBody.isKinematic = true;
				flightBody.useGravity = false;
				flightBody.interpolation = RigidbodyInterpolation.Interpolate;
				flightBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
				BoxCollider boxCollider = AddDroneCollision(model, flight);
				flight.gameObject.AddComponent<DroneCargoPassThrough>();
				if (boxCollider != null)
				{
					DroneGripOffset = Mathf.Max(DroneGripOffset, 0.3475f - boxCollider.center.y + boxCollider.size.y * 0.5f);
				}
				flight.position = machine.transform.position + Vector3.up * (0.48f + DroneGripOffset);
				flightAudio = flight.gameObject.AddComponent<AudioSource>();
				GameplaySfxPlayback.ConfigureSpatialLoopSource(flightAudio, 2f, 28f);
				flightAudio.clip = global::RecoveryAudio.Resolve(Resources.Load<AudioClip>("Audio/September2026/DroneLoop"));
				flightAudio.volume = 0f;
			}
			else
			{
				Animator[] componentsInChildren = model.GetComponentsInChildren<Animator>();
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					componentsInChildren[i].enabled = false;
				}
				Arm = base.gameObject.AddComponent<AutomationArmRig>();
				Arm.Configure(model);
				if (GetComponent<MachineRemakeView>() == null)
				{
					AddModelCollisions(model);
				}
				if (Arm.Ready && Arm.AnimatedJoints.Count > 0)
				{
					RigidRenderMerge.TryMergeByAnchors(model, Arm.AnimatedJoints, owner.Tool.ToString());
				}
			}
			carriesHandful = HaystackDirector.CarriesHandfuls(owner.Tool);
			cargoVisual = (carriesHandful ? HayPiecePickup.CreateHandfulVisual(base.transform) : HayPiecePickup.CreateChunkVisual(base.transform));
			cargoVisual.name = (carriesHandful ? "Carried hay handful" : "Carried hay cube");
			if (carriesHandful && owner.Tool == HayTool.Drone)
			{
				cargoVisual.transform.localScale = Vector3.one * 1.9f;
			}
			cargoVisual.SetActive(value: false);
			singleCargoVisual = new GameObject("Carried individual hay");
			singleCargoVisual.transform.SetParent(base.transform, worldPositionStays: false);
			singleCargoFilter = singleCargoVisual.AddComponent<MeshFilter>();
			singleCargoRenderer = singleCargoVisual.AddComponent<MeshRenderer>();
			singleCargoProperties = new MaterialPropertyBlock();
			singleCargoVisual.SetActive(value: false);
			List<Transform> list = new List<Transform>();
			Transform[] componentsInChildren2 = model.GetComponentsInChildren<Transform>();
			foreach (Transform transform in componentsInChildren2)
			{
				if (transform.name.Contains("_Prop"))
				{
					list.Add(transform);
				}
			}
			rotors = list.ToArray();
			if (owner.Tool != HayTool.Drone)
			{
				return;
			}
			RigidRenderMerge.TryMerge(model, IsRotorPart, "Drone");
			componentsInChildren2 = rotors;
			for (int i = 0; i < componentsInChildren2.Length; i++)
			{
				Renderer[] componentsInChildren3 = componentsInChildren2[i].GetComponentsInChildren<Renderer>();
				for (int j = 0; j < componentsInChildren3.Length; j++)
				{
					componentsInChildren3[j].shadowCastingMode = ShadowCastingMode.Off;
				}
			}
		}

		private void SpinRotors(bool parked)
		{
			if (remadeRotors == null && Time.unscaledTime >= nextRotorSearch)
			{
				nextRotorSearch = Time.unscaledTime + 1f;
				List<Transform> list = new List<Transform>(4);
				Transform[] componentsInChildren = flight.GetComponentsInChildren<Transform>();
				foreach (Transform transform in componentsInChildren)
				{
					if (transform.name.StartsWith("Rotor", StringComparison.Ordinal) && transform.parent != null && transform.parent.name == "DroneBody")
					{
						list.Add(transform);
					}
				}
				if (list.Count > 0)
				{
					remadeRotors = list.ToArray();
					remadeRotorRenderers = new Renderer[remadeRotors.Length];
					for (int j = 0; j < remadeRotors.Length; j++)
					{
						remadeRotorRenderers[j] = remadeRotors[j].GetComponent<Renderer>();
					}
				}
			}
			rotorSpeed = Mathf.MoveTowards(rotorSpeed, parked ? 540f : 1260f, Time.deltaTime * 900f);
			if (remadeRotors == null)
			{
				Transform[] componentsInChildren = rotors;
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					componentsInChildren[i].Rotate(Vector3.up, Time.deltaTime * rotorSpeed, Space.Self);
				}
				return;
			}
			Camera main = Camera.main;
			if (main == null || (main.transform.position - flight.position).sqrMagnitude > 2025f)
			{
				return;
			}
			bool flag = false;
			Renderer[] array = remadeRotorRenderers;
			foreach (Renderer renderer in array)
			{
				if (renderer != null && renderer.isVisible)
				{
					flag = true;
					break;
				}
			}
			if (!flag)
			{
				return;
			}
			float num = Time.deltaTime * rotorSpeed;
			for (int k = 0; k < remadeRotors.Length; k++)
			{
				if (remadeRotors[k] != null)
				{
					remadeRotors[k].Rotate(Vector3.forward, ((k & 1) == 0) ? num : (0f - num), Space.Self);
				}
			}
		}

		private bool IsRotorPart(Transform part)
		{
			Transform transform = part;
			while (transform != null && transform != model)
			{
				if (transform.name.Contains("_Prop"))
				{
					return true;
				}
				transform = transform.parent;
			}
			return false;
		}

		public static Vector3 DronePosition(AutomationFlightState state, double now, float unusedFlightHeight)
		{
			return AutomationMotion.DronePosition(state, AutomationMotion.Progress(state, now));
		}

		private static BoxCollider AddDroneCollision(Transform root, Transform flight)
		{
			Bounds bounds = new Bounds(Vector3.zero, Vector3.zero);
			bool flag = false;
			MeshFilter[] componentsInChildren = root.GetComponentsInChildren<MeshFilter>();
			foreach (MeshFilter meshFilter in componentsInChildren)
			{
				if (meshFilter.sharedMesh == null)
				{
					continue;
				}
				bool flag2 = false;
				Transform parent = meshFilter.transform;
				while (parent != root && parent != null)
				{
					if (parent.name.Contains("_Prop"))
					{
						flag2 = true;
						break;
					}
					parent = parent.parent;
				}
				if (flag2)
				{
					continue;
				}
				Matrix4x4 matrix4x = flight.worldToLocalMatrix * meshFilter.transform.localToWorldMatrix;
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
			if (!flag)
			{
				return null;
			}
			BoxCollider boxCollider = flight.gameObject.AddComponent<BoxCollider>();
			boxCollider.center = bounds.center;
			boxCollider.size = new Vector3(Mathf.Max(0.1f, bounds.size.x), Mathf.Max(0.1f, bounds.size.y), Mathf.Max(0.1f, bounds.size.z));
			return boxCollider;
		}

		private static void AddModelCollisions(Transform root)
		{
			MeshFilter[] componentsInChildren = root.GetComponentsInChildren<MeshFilter>();
			foreach (MeshFilter meshFilter in componentsInChildren)
			{
				if (!(meshFilter.sharedMesh == null) && !(meshFilter.GetComponent<Collider>() != null) && !meshFilter.name.Contains("_Prop"))
				{
					MeshCollider meshCollider = meshFilter.gameObject.AddComponent<MeshCollider>();
					meshCollider.sharedMesh = meshFilter.sharedMesh;
					meshCollider.convex = true;
				}
			}
		}

		private void FixedUpdate()
		{
			if (!(machine == null) && machine.IsSpawned && !(flightBody == null))
			{
				AutomationFlightState state = machine.PresentedAutomation(out var renderTime);
				Vector3 vector = ((state.Phase == 0) ? (machine.transform.position + Vector3.up * 0.48f) : DronePosition(state, renderTime, 0f));
				Vector3 vector2 = vector + Vector3.up * DroneGripOffset;
				Vector3 vector3 = ((state.Phase == 0) ? vector : DronePosition(state, renderTime - (double)Time.fixedDeltaTime, 0f));
				Vector3 vector4 = (vector - vector3) / Time.fixedDeltaTime;
				bool flag = (vector2 - flightBody.position).magnitude > vector4.magnitude * Time.fixedDeltaTime + 0.15f;
				RiderVelocity = (((state.Phase == 5) | flag) ? Vector3.zero : vector4);
				flightBody.detectCollisions = state.Phase != 5;
				if (flag)
				{
					flightBody.position = vector2;
				}
				else
				{
					flightBody.MovePosition(vector2);
				}
				double num = renderTime;
				float num2 = AutomationMotion.Progress(state, num);
				Vector3 forward = Vector3.ProjectOnPlane(state.To - state.From, Vector3.up);
				Quaternion quaternion = ((forward.sqrMagnitude > 0.01f) ? Quaternion.LookRotation(forward) : machine.transform.rotation);
				float x = ((state.Phase == 3 || num2 > 0.9f) ? 0f : (Mathf.Sin(num2 * MathF.PI) * 5f));
				Quaternion rotation = ((state.Phase == 5) ? Quaternion.Euler(num2 * 540f, num2 * 900f, num2 * 420f) : Quaternion.Slerp(flightBody.rotation, quaternion * Quaternion.Euler(x, 0f, Mathf.Sin((float)num * 1.7f) * 1.4f), 1f - Mathf.Exp(-6f * Time.fixedDeltaTime)));
				flightBody.MoveRotation(rotation);
			}
		}

		private void LateUpdate()
		{
			if (machine == null || model == null || !machine.IsSpawned)
			{
				return;
			}
			if (Arm != null)
			{
				Arm.SetReachLevel(HaystackDirector.ForWorldTool(machine.DropId, machine.IsServer)?.HarvesterReachLevelOf(machine) ?? 1);
			}
			AutomationFlightState state = machine.PresentedAutomation(out var renderTime);
			float num = AutomationMotion.Progress(state, renderTime);
			bool flag = machine.StoredHay > 0;
			if (machine.Tool == HayTool.Drone)
			{
				Vector3 a = ((state.Phase == 0) ? (machine.transform.position + Vector3.up * (0.48f + DroneGripOffset)) : (AutomationMotion.DronePosition(state, num) + Vector3.up * DroneGripOffset));
				bool flag2 = state.Phase == 0 || ((state.Phase == 3 || state.Phase == 4 || state.Phase == 8) && Vector3.Distance(a, machine.transform.position + Vector3.up * (0.48f + DroneGripOffset)) < 0.1f);
				if (flightAudio != null)
				{
					float target = GameplaySfxPlayback.ResolveSfxVolume((flag2 ? 0.16f : 0.68f) * 1.18f);
					flightAudio.volume = Mathf.MoveTowards(flightAudio.volume, target, Time.unscaledDeltaTime * 0.8f);
					if (flightAudio.clip != null && !flightAudio.isPlaying)
					{
						flightAudio.Play();
					}
				}
				SpinRotors(flag2);
				if (state.Phase == 5)
				{
					model.localScale = droneModelRestScale * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 1f, num)));
				}
			}
			else if (Arm != null && Arm.Ready)
			{
				if (lastCargoAppearance != machine.AutomationCargoAppearance)
				{
					Arm.FitCargo((machine.AutomationCargoAppearance != 0) ? 0.05f : (carriesHandful ? 0.3f : 0.625f));
					if (machine.AutomationCargoAppearance == 0)
					{
						lastCargoAppearance = 0;
					}
				}
				if (state.Phase == 0)
				{
					Arm.ReturnToRest(1f - Mathf.Exp(-9f * Time.deltaTime));
					if (flag)
					{
						Arm.SetClosed(1f);
					}
				}
				else
				{
					Arm.Solve(AutomationMotion.ArmPosition(state, num));
					Arm.SetClosed(flag ? 1f : ((state.Phase == 1) ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f, 1f, num)) : 0f));
				}
			}
			byte automationCargoAppearance = machine.AutomationCargoAppearance;
			bool flag3 = automationCargoAppearance != 0;
			cargoVisual.SetActive(flag && !flag3);
			singleCargoVisual.SetActive(flag & flag3);
			Quaternion quaternion = ((Arm != null && Arm.Ready) ? Arm.CargoRotation : Quaternion.identity);
			if (flag)
			{
				cargoVisual.transform.SetPositionAndRotation((carriesHandful && machine.Tool == HayTool.Drone) ? (GripPosition - Vector3.up * 0.2f) : GripPosition, (carriesHandful && machine.Tool == HayTool.Drone) ? flight.rotation : quaternion);
			}
			if (flag & flag3)
			{
				if (lastCargoAppearance != automationCargoAppearance)
				{
					bool flag4 = automationCargoAppearance == 4;
					bool flag5 = flag4 && (NeedleStackLook.ObjectiveIsHay || HayKindCatalog.Presented);
					singleCargoFilter.sharedMesh = (flag5 ? NeedleStackLook.HayPieceMesh : (flag4 ? HayStrandVisualResources.NeedlePlaceholder : HayStrandVisualResources.UnitStraw));
					singleCargoRenderer.sharedMaterial = (flag4 ? HayStrandVisualResources.NeedleMaterial : HayStrandVisualResources.HayMaterial);
					Color value = (flag5 ? NeedleStackLook.HayGold : (flag4 ? new Color(0.56f, 0.58f, 0.61f) : HayRarityResolver.GetColor((HayRarity)automationCargoAppearance)));
					singleCargoProperties.SetColor("_BaseColor", value);
					singleCargoProperties.SetColor("_Color", value);
					singleCargoProperties.SetFloat("_Metallic", flag5 ? 0f : (flag4 ? 0.85f : 0.42f));
					singleCargoProperties.SetFloat("_Smoothness", 0.82f);
					singleCargoRenderer.SetPropertyBlock(singleCargoProperties);
					lastCargoAppearance = automationCargoAppearance;
				}
				singleCargoVisual.transform.SetPositionAndRotation(GripPosition, (Arm != null) ? quaternion : machine.transform.rotation);
				singleCargoVisual.transform.localScale = ((automationCargoAppearance == 4) ? HayStrandVisualResources.NeedleDecoyWorldScale : machine.AutomationCargoScale);
			}
		}
	}
}
