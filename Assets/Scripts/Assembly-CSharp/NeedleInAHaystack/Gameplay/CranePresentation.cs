using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class CranePresentation : MonoBehaviour
	{
		[SerializeField]
		private float mastBottom = 0.35f;

		[SerializeField]
		private float mastSegmentLength = 27.4f;

		[SerializeField]
		private float naturalMastTop = 27f;

		[SerializeField]
		private float naturalJibLength = 26f;

		private HayInventoryWorldItem crane;

		private Transform mast;

		private Transform segmentTemplate;

		private Transform turret;

		private Transform jib;

		private Transform trolley;

		private Transform hook;

		private Transform grab;

		private Transform jawA;

		private Transform jawB;

		private Transform block;

		private Transform band;

		private BoxCollider mastCollider;

		private LineRenderer cable;

		private GameObject chunk;

		private readonly List<Transform> segments = new List<Transform>();

		private float segmentScaleY = 1f;

		private int shownHeight = -1;

		private int shownReach = -1;

		private int shownHaul = -1;

		private Vector3 jibScale = Vector3.one;

		private Vector3 grabScale = Vector3.one;

		private float presentedClosure;

		private Vector3 presentedPose;

		private bool posePrimed;

		private AudioSource motor;

		private Vector3 lastPose;

		private MaterialPropertyBlock bandBlock;

		private uint bandColourFor = uint.MaxValue;

		private bool driving;

		private Vector3 drivenPose;

		private float drivenSince;

		private float nextSendAt;

		private float frozenUntil;

		private float nextFloorAt;

		private float drivenFloor = float.PositiveInfinity;

		private bool sentClosed;

		private PhysicsPlayerController hiddenOperator;

		private readonly List<Renderer> hiddenRenderers = new List<Renderer>();

		private readonly List<bool> hiddenStates = new List<bool>();

		internal static readonly List<CranePresentation> Active = new List<CranePresentation>();

		internal HayInventoryWorldItem Crane => crane;

		internal Vector3 PresentedPose => presentedPose;

		private static HaystackDirector Director
		{
			get
			{
				if (!(HaystackDirector.ActiveLocalDirector != null))
				{
					return HaystackDirector.ActiveServerDirector;
				}
				return HaystackDirector.ActiveLocalDirector;
			}
		}

		public void ConfigureMeasurements(float bottom, float segment, float top, float jibLength)
		{
			mastBottom = bottom;
			mastSegmentLength = Mathf.Max(1f, segment);
			naturalMastTop = top;
			naturalJibLength = Mathf.Max(1f, jibLength);
		}

		private void Awake()
		{
			Bind();
		}

		internal static void PreparePreview(GameObject ghost, GameObject range, Material material)
		{
			HaystackDirector director = Director;
			int haul = ((director != null) ? director.CraneGrabLevel : 0);
			int reach = ((director != null) ? director.CraneReachLevel : 0);
			int height = ((director != null) ? director.CraneHeightLevel : 0);
			CranePresentation cranePresentation = ((ghost != null) ? ghost.GetComponentInChildren<CranePresentation>(includeInactive: true) : null);
			if (cranePresentation != null)
			{
				if (cranePresentation.mast == null)
				{
					cranePresentation.Bind();
				}
				cranePresentation.ApplyLevels(haul, reach, height);
				cranePresentation.ApplyPose(CranePolicy.DefaultPose(haul), height);
				cranePresentation.ApplyGrab(0f, haul);
			}
			if (range == null)
			{
				return;
			}
			(float, float)[] array = new (float, float)[3]
			{
				(CranePolicy.Reach(reach), 0.25f),
				(CranePolicy.Reach(reach), CranePolicy.HookHeight(height)),
				(4f, 0.25f)
			};
			for (int i = 0; i < array.Length; i++)
			{
				(float, float) tuple = array[i];
				float item = tuple.Item1;
				float item2 = tuple.Item2;
				GameObject obj = new GameObject("Crane reach");
				obj.transform.SetParent(range.transform, worldPositionStays: false);
				LineRenderer lineRenderer = obj.AddComponent<LineRenderer>();
				lineRenderer.sharedMaterial = material;
				lineRenderer.useWorldSpace = false;
				lineRenderer.loop = true;
				lineRenderer.positionCount = 64;
				float startWidth = (lineRenderer.endWidth = 0.12f);
				lineRenderer.startWidth = startWidth;
				for (int j = 0; j < 64; j++)
				{
					float f = (float)j * MathF.PI * 2f / 64f;
					lineRenderer.SetPosition(j, new Vector3(Mathf.Cos(f) * item, item2, Mathf.Sin(f) * item));
				}
			}
		}

		private void OnEnable()
		{
			if (!Active.Contains(this))
			{
				Active.Add(this);
			}
		}

		private void OnDisable()
		{
			Active.Remove(this);
			RestoreOperatorBody();
			if (motor != null)
			{
				motor.Stop();
			}
			driving = false;
		}

		private void Bind()
		{
			mast = base.transform.Find("Mast");
			segmentTemplate = ((mast != null) ? mast.Find("Segment") : null);
			turret = base.transform.Find("Turret");
			jib = ((turret != null) ? turret.Find("Jib") : null);
			trolley = ((turret != null) ? turret.Find("Trolley") : null);
			band = ((turret != null) ? turret.Find("Cab/Band") : null);
			hook = base.transform.Find("Hook");
			block = ((hook != null) ? hook.Find("Block") : null);
			grab = ((hook != null) ? hook.Find("Grab") : null);
			jawA = ((grab != null) ? grab.Find("JawA") : null);
			jawB = ((grab != null) ? grab.Find("JawB") : null);
			cable = base.transform.Find("Cable")?.GetComponent<LineRenderer>();
			mastCollider = base.transform.Find("Colliders/Mast")?.GetComponent<BoxCollider>();
			if (segmentTemplate != null && segments.Count == 0)
			{
				segments.Add(segmentTemplate);
				segmentScaleY = segmentTemplate.localScale.y;
			}
			if (jib != null)
			{
				jibScale = jib.localScale;
			}
			if (grab != null)
			{
				grabScale = grab.localScale;
			}
		}

		private void Start()
		{
			crane = GetComponentInParent<HayInventoryWorldItem>();
			if (grab != null && chunk == null)
			{
				bool flag = HaystackDirector.CarriesHandfuls(HayTool.Crane);
				chunk = (flag ? HayPiecePickup.CreateHandfulVisual(grab) : HayPiecePickup.CreateChunkVisual(grab));
				chunk.name = "Chunk";
				Collider[] componentsInChildren = chunk.GetComponentsInChildren<Collider>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					UnityEngine.Object.Destroy(componentsInChildren[i]);
				}
				chunk.SetActive(value: false);
			}
			if (crane != null && !Application.isBatchMode)
			{
				motor = base.gameObject.AddComponent<AudioSource>();
				GameplaySfxPlayback.ConfigureSpatialLoopSource(motor, 1f, 40f);
				motor.clip = global::RecoveryAudio.Resolve(Resources.Load<AudioClip>("Audio/ClawMachine/Movement/ClawMovingLoop"));
				motor.pitch = 0.55f;
			}
		}

		private void Update()
		{
			if (crane == null || !crane.IsSpawned)
			{
				driving = false;
				return;
			}
			HaystackDirector director = Director;
			PhysicsPlayerController physicsPlayerController = LocalPlayer();
			if (!(director != null) || !(physicsPlayerController != null) || HaystackDirector.CraneOperatedBy(physicsPlayerController.OwnerClientId) != crane.DropId)
			{
				if (driving)
				{
					driving = false;
				}
				return;
			}
			int craneGrabLevel = director.CraneGrabLevel;
			int craneSpeedLevel = director.CraneSpeedLevel;
			int craneReachLevel = director.CraneReachLevel;
			int craneHeightLevel = director.CraneHeightLevel;
			if (!driving)
			{
				driving = true;
				drivenSince = Time.unscaledTime;
				drivenPose = CranePolicy.NormalizePose(ReplicatedPose(), craneGrabLevel, craneReachLevel, craneHeightLevel);
				sentClosed = crane.Automation.Lift > 0.5f;
				drivenFloor = float.PositiveInfinity;
			}
			Quaternion frame = CranePolicy.Frame(crane.transform);
			bool acceptMachineInput = physicsPlayerController.AcceptMachineInput;
			LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
			Keyboard current = Keyboard.current;
			Mouse current2 = Mouse.current;
			if (acceptMachineInput && Time.unscaledTime - drivenSince > 0.35f && Pressed(instance, GameBindingAction.Interact, current?.eKey))
			{
				director.RequestCraneExitOwner();
				return;
			}
			if (acceptMachineInput && Pressed(instance, GameBindingAction.Configure, current?.fKey) && director.CraneAutomationBought)
			{
				director.RequestCraneAutomationOwner(crane.DropId, !crane.CraneAutomatic);
			}
			bool hasPower = crane.HasPower;
			bool flag = false;
			bool flag2 = false;
			if ((acceptMachineInput & hasPower) && (flag || Pressed(instance, GameBindingAction.LeftGrab, current2?.leftButton)) && !sentClosed)
			{
				sentClosed = true;
				frozenUntil = Time.unscaledTime + CranePolicy.GrabSeconds(CranePolicy.SpeedMultiplier(craneSpeedLevel)) * 0.6f;
				director.RequestCraneGrabOwner(crane.DropId, close: true);
			}
			else if ((acceptMachineInput & hasPower) && (flag2 || Pressed(instance, GameBindingAction.RightGrab, current2?.rightButton)) && sentClosed)
			{
				sentClosed = false;
				director.RequestCraneGrabOwner(crane.DropId, close: false);
			}
			if (Time.unscaledTime > frozenUntil + 0.4f)
			{
				sentClosed = crane.Automation.Lift > 0.5f;
			}
			Vector3 input = Vector3.zero;
			if ((acceptMachineInput & hasPower) && Time.unscaledTime >= frozenUntil)
			{
				Vector2 vector = ((instance != null) ? instance.ReadMovementVector() : FallbackMove(current));
				float z = (Held(instance, GameBindingAction.Jump, current?.spaceKey) ? 1f : 0f) - (Held(instance, GameBindingAction.Crouch, current?.leftCtrlKey) ? 1f : 0f);
				input = new Vector3(vector.x, vector.y, z);
			}
			Vector3 vector2 = CranePolicy.TrolleyPoint(crane.transform.position, frame, drivenPose, craneHeightLevel);
			if (Time.unscaledTime >= nextFloorAt)
			{
				nextFloorAt = Time.unscaledTime + 0.1f;
				drivenFloor = HaystackDirector.CraneFloorDrop(crane, vector2, craneHeightLevel, director.PhysicsHay);
			}
			Vector3 vector3 = CranePolicy.StepDriven(drivenPose, input, Time.deltaTime, craneGrabLevel, craneSpeedLevel, craneReachLevel, craneHeightLevel, float.PositiveInfinity);
			float num = Mathf.Max(drivenFloor, drivenPose.z);
			if (vector3.z > num)
			{
				vector3.z = Mathf.Max(CranePolicy.MinDrop(craneGrabLevel), num);
			}
			drivenPose = vector3;
			AutomationFlightState automation = crane.Automation;
			if (automation.Phase == 21 && drivenPose.z > automation.To.z + 0.5f && Time.unscaledTime - drivenSince > 1f)
			{
				drivenPose.z = Mathf.MoveTowards(drivenPose.z, automation.To.z, 4.5f * Time.deltaTime);
			}
			if (Time.unscaledTime >= nextSendAt)
			{
				nextSendAt = Time.unscaledTime + 0.05f;
				director.SubmitCranePoseOwner(crane.DropId, drivenPose);
			}
			Pose pose = CranePolicy.Seat(crane.transform.position, frame, drivenPose.x, craneHeightLevel);
			physicsPlayerController.OwnerHoldSeatPose(pose.position, pose.rotation.eulerAngles.y);
		}

		private static PhysicsPlayerController LocalPlayer()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			NetworkObject networkObject = ((singleton != null && singleton.LocalClient != null) ? singleton.LocalClient.PlayerObject : null);
			if (!(networkObject != null))
			{
				return null;
			}
			return networkObject.GetComponent<PhysicsPlayerController>();
		}

		private static Vector2 FallbackMove(Keyboard keyboard)
		{
			if (keyboard == null)
			{
				return Vector2.zero;
			}
			return Vector2.ClampMagnitude(new Vector2((keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f), (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f)), 1f);
		}

		private static bool Held(LocalPauseSettingsService settings, GameBindingAction action, ButtonControl fallback)
		{
			if (!(settings != null))
			{
				return fallback?.isPressed ?? false;
			}
			return settings.IsBindingPressed(action);
		}

		private static bool Pressed(LocalPauseSettingsService settings, GameBindingAction action, ButtonControl fallback)
		{
			if (!(settings != null))
			{
				return fallback?.wasPressedThisFrame ?? false;
			}
			return settings.WasBindingPressedThisFrame(action);
		}

		private Vector3 ReplicatedPose()
		{
			if (crane == null)
			{
				return CranePolicy.DefaultPose(Director?.CraneGrabLevel ?? 0);
			}
			AutomationFlightState state = crane.PresentedAutomation(out var renderTime);
			AutomationFlightState automation = crane.Automation;
			if (automation.Phase == 21)
			{
				return automation.To;
			}
			if (!CranePolicy.IsCranePhase(state.Phase))
			{
				return crane.CraneRestPose;
			}
			return CranePolicy.PoseAt(in state, renderTime);
		}

		private void LateUpdate()
		{
			HaystackDirector director = Director;
			int haul = ((director != null) ? director.CraneGrabLevel : 0);
			int reach = ((director != null) ? director.CraneReachLevel : 0);
			int height = ((director != null) ? director.CraneHeightLevel : 0);
			if (crane != null)
			{
				base.transform.rotation = CranePolicy.Frame(crane.transform);
			}
			ApplyLevels(haul, reach, height);
			Vector3 pose = (driving ? drivenPose : ReplicatedPose());
			pose = CranePolicy.NormalizePose(pose, haul, reach, height);
			if (!posePrimed || driving || Mathf.Abs(Mathf.DeltaAngle(presentedPose.x, pose.x)) > 40f || Mathf.Abs(presentedPose.y - pose.y) > 6f || Mathf.Abs(presentedPose.z - pose.z) > 8f)
			{
				presentedPose = pose;
			}
			else
			{
				presentedPose = CranePolicy.Lerp(presentedPose, pose, 1f - Mathf.Exp(-20f * Time.deltaTime));
			}
			posePrimed = true;
			ApplyPose(presentedPose, height);
			float target = ((crane != null) ? ClosureNow() : 0f);
			presentedClosure = Mathf.MoveTowards(presentedClosure, target, Time.deltaTime / Mathf.Max(0.2f, 0.88000005f));
			ApplyGrab(presentedClosure, haul);
			ApplyBand();
			UpdateOperatorBody();
			UpdateMotor(pose);
		}

		private float ClosureNow()
		{
			AutomationFlightState state = crane.PresentedAutomation(out var renderTime);
			AutomationFlightState automation = crane.Automation;
			if (automation.Phase == 21)
			{
				return Mathf.Clamp01(automation.Lift);
			}
			if (!CranePolicy.IsCranePhase(state.Phase))
			{
				if (crane.StoredHay <= 0)
				{
					return 0f;
				}
				return 1f;
			}
			return CranePolicy.ClosureAt(in state, renderTime);
		}

		private void ApplyLevels(int haul, int reach, int height)
		{
			if (height != shownHeight && mast != null && segmentTemplate != null && turret != null)
			{
				shownHeight = height;
				float num = CranePolicy.HookHeight(height) - 3.2f;
				float num2 = Mathf.Max(1f, num - mastBottom);
				int num3 = Mathf.Max(1, Mathf.CeilToInt(num2 / (mastSegmentLength * 1.2f)));
				while (segments.Count < num3)
				{
					Transform transform = UnityEngine.Object.Instantiate(segmentTemplate.gameObject, mast, worldPositionStays: false).transform;
					transform.name = "Segment " + segments.Count;
					segments.Add(transform);
				}
				float num4 = num2 / (float)num3;
				for (int i = 0; i < segments.Count; i++)
				{
					bool flag = i < num3;
					segments[i].gameObject.SetActive(flag);
					if (flag)
					{
						Vector3 localPosition = segmentTemplate.localPosition;
						segments[i].localPosition = new Vector3(localPosition.x, mastBottom + num4 * (float)i, localPosition.z);
						Vector3 localScale = segmentTemplate.localScale;
						segments[i].localScale = new Vector3(localScale.x, segmentScaleY * num4 / mastSegmentLength, localScale.z);
					}
				}
				turret.localPosition = new Vector3(turret.localPosition.x, num, turret.localPosition.z);
				if (mastCollider != null)
				{
					mastCollider.center = new Vector3(0f, (mastBottom + num) * 0.5f, 0f);
					mastCollider.size = new Vector3(mastCollider.size.x, Mathf.Max(1f, num - mastBottom), mastCollider.size.z);
				}
			}
			if (reach != shownReach && jib != null)
			{
				shownReach = reach;
				float num5 = CranePolicy.Reach(reach) + 1.5f;
				jib.localScale = new Vector3(jibScale.x, jibScale.y, jibScale.z * num5 / naturalJibLength);
			}
			if (haul != shownHaul && grab != null)
			{
				shownHaul = haul;
				float num6 = CranePolicy.GrabRadius(haul) / CranePolicy.GrabRadius(0);
				grab.localScale = grabScale * num6;
			}
		}

		private void ApplyPose(Vector3 pose, int height)
		{
			if (turret != null)
			{
				turret.localRotation = Quaternion.Euler(0f, pose.x, 0f);
			}
			if (trolley != null)
			{
				trolley.localPosition = new Vector3(0f, 3.2f, pose.y);
			}
			if (!(hook == null))
			{
				Vector3 position = base.transform.position;
				Quaternion rotation = base.transform.rotation;
				Vector3 vector = CranePolicy.TrolleyPoint(position, rotation, pose, height);
				Vector3 vector2 = vector - Vector3.up * pose.z;
				hook.SetPositionAndRotation(vector2, rotation * Quaternion.Euler(0f, pose.x, 0f));
				if (cable != null)
				{
					cable.positionCount = 2;
					cable.SetPosition(0, vector);
					cable.SetPosition(1, (block != null) ? (block.position + Vector3.up * 0.25f) : (vector2 + Vector3.up * 3f));
				}
			}
		}

		private void ApplyGrab(float closure, int haul)
		{
			float num = Mathf.Lerp(42f, 0f, closure);
			if (jawA != null)
			{
				jawA.localRotation = Quaternion.Euler(num, 0f, 0f);
			}
			if (jawB != null)
			{
				jawB.localRotation = Quaternion.Euler(0f - num, 0f, 0f);
			}
			if (!(chunk == null))
			{
				bool flag = crane != null && crane.StoredHay > 0 && closure > 0.5f;
				if (chunk.activeSelf != flag)
				{
					chunk.SetActive(flag);
				}
				if (flag)
				{
					float f = Mathf.Clamp01((float)crane.StoredHay / (float)CranePolicy.GrabPieces(haul));
					chunk.transform.localPosition = new Vector3(0f, 0.45f, 0f);
					chunk.transform.localScale = Vector3.one * Mathf.Lerp(1.2f, 2.6f, Mathf.Sqrt(f));
				}
			}
		}

		private void ApplyBand()
		{
			if (!(band == null) && !(crane == null) && bandColourFor != crane.DropId)
			{
				bandColourFor = crane.DropId;
				if (bandBlock == null)
				{
					bandBlock = new MaterialPropertyBlock();
				}
				Color value = CranePolicy.LinkColor(crane.DropId);
				Renderer[] componentsInChildren = band.GetComponentsInChildren<Renderer>(includeInactive: true);
				foreach (Renderer obj in componentsInChildren)
				{
					obj.GetPropertyBlock(bandBlock);
					bandBlock.SetColor("_BaseColor", value);
					bandBlock.SetColor("_Color", value);
					obj.SetPropertyBlock(bandBlock);
				}
			}
		}

		private void UpdateMotor(Vector3 pose)
		{
			if (!(motor == null))
			{
				bool flag = (pose - lastPose).sqrMagnitude > 2E-05f;
				lastPose = pose;
				GameplaySfxPlayback.ApplyLoopVolume(motor, flag ? 0.28f : 0f);
				if (flag && !motor.isPlaying && motor.clip != null)
				{
					motor.Play();
				}
				else if (!flag && motor.isPlaying)
				{
					motor.Stop();
				}
			}
		}

		private void UpdateOperatorBody()
		{
			PhysicsPlayerController physicsPlayerController = null;
			if (crane != null && crane.IsSpawned && HaystackDirector.TryGetCraneOperator(crane.DropId, out var client))
			{
				NetworkManager singleton = NetworkManager.Singleton;
				NetworkObject networkObject = ((singleton != null && singleton.SpawnManager != null) ? singleton.SpawnManager.GetPlayerNetworkObject(client) : null);
				physicsPlayerController = ((networkObject != null) ? networkObject.GetComponent<PhysicsPlayerController>() : null);
			}
			if (physicsPlayerController == hiddenOperator)
			{
				return;
			}
			RestoreOperatorBody();
			if (physicsPlayerController == null)
			{
				return;
			}
			hiddenOperator = physicsPlayerController;
			physicsPlayerController.GetComponentsInChildren(includeInactive: true, hiddenRenderers);
			hiddenStates.Clear();
			for (int i = 0; i < hiddenRenderers.Count; i++)
			{
				hiddenStates.Add(hiddenRenderers[i] != null && hiddenRenderers[i].enabled);
				if (hiddenRenderers[i] != null)
				{
					hiddenRenderers[i].enabled = false;
				}
			}
		}

		private void RestoreOperatorBody()
		{
			if (hiddenOperator == null)
			{
				return;
			}
			for (int i = 0; i < hiddenRenderers.Count && i < hiddenStates.Count; i++)
			{
				if (hiddenRenderers[i] != null)
				{
					hiddenRenderers[i].enabled = hiddenStates[i];
				}
			}
			hiddenRenderers.Clear();
			hiddenStates.Clear();
			hiddenOperator = null;
		}
	}
}
