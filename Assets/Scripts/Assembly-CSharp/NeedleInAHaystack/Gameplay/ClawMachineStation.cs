using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject))]
	public sealed class ClawMachineStation : NetworkBehaviour
	{
		private const ulong Nobody = ulong.MaxValue;

		private static readonly List<ClawMachineStation> Active = new List<ClawMachineStation>();

		private static readonly RaycastHit[] AimHits = new RaycastHit[32];

		[Header("Authored rig")]
		[SerializeField]
		private Rigidbody clawBody;

		[SerializeField]
		private Transform[] fingers;

		[SerializeField]
		private Transform joystick;

		[SerializeField]
		private Transform button;

		[SerializeField]
		private Transform leftHandGrip;

		[SerializeField]
		private Transform rightHandGrip;

		[SerializeField]
		private Transform operatorPosition;

		[SerializeField]
		private Collider interactionCollider;

		[SerializeField]
		private LineRenderer cable;

		[SerializeField]
		private Transform carriage;

		[SerializeField]
		private ClawMachinePrize[] prizes;

		[Header("Cabinet travel, in station coordinates")]
		[SerializeField]
		private Vector2 gridMinimum = new Vector2(-0.43f, -0.42f);

		[SerializeField]
		private Vector2 gridMaximum = new Vector2(0.43f, 0.43f);

		[SerializeField]
		private Vector3 dropPoint = new Vector3(0.41f, 2.34f, -0.4f);

		[SerializeField]
		private Bounds collectionBounds = new Bounds(new Vector3(0.4f, 0.78f, -0.41f), new Vector3(0.49f, 0.4f, 0.44f));

		[SerializeField]
		private float travelHeight = 2.34f;

		[SerializeField]
		private float lowestHeight = 1.34f;

		[SerializeField]
		private float moveSpeed = 0.38f;

		[SerializeField]
		private float liftSpeed = 0.36f;

		[Header("Grip difficulty")]
		[Tooltip("Base slip odds before aim quality, ordered Common, Rare, Legendary, Exclusive.")]
		[SerializeField]
		private Vector4 slipChance = new Vector4(0.2f, 0.42f, 0.66f, 0.84f);

		[SerializeField]
		private float gripSpring = 350f;

		[SerializeField]
		private float gripDamper = 18f;

		[SerializeField]
		private float maximumGripOffset = 0.2f;

		private readonly NetworkVariable<ulong> operatorId = new NetworkVariable<ulong>(ulong.MaxValue);

		private readonly NetworkVariable<ClawMachinePhase> phase = new NetworkVariable<ClawMachinePhase>(ClawMachinePhase.Idle);

		private readonly NetworkVariable<Vector3> clawPosition = new NetworkVariable<Vector3>();

		private readonly NetworkVariable<float> gripClosure = new NetworkVariable<float>(0f);

		private readonly NetworkVariable<Vector2> stickInput = new NetworkVariable<Vector2>();

		private readonly NetworkVariable<int> wonPrize = new NetworkVariable<int>(-1);

		private readonly NetworkVariable<bool> slipped = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<uint> controlSession = new NetworkVariable<uint>(0u);

		private readonly NetworkVariable<bool> paidCredit = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<int> networkStockGeneration = new NetworkVariable<int>(0);

		private NetworkList<ClawPrizePose> prizePoses;

		private int stockGeneration;

		private int presentedStockGeneration = -1;

		private Vector3[] homePositions;

		private Quaternion[] homeRotations;

		private bool[] collectedPrizes;

		private Quaternion[] fingerRotations;

		private Collider[] fingerColliders;

		private Quaternion joystickRotation;

		private Vector3 buttonPosition;

		private float carriageHeight;

		private Vector3 cableClawAnchor;

		private Vector2 serverInput;

		private float lastCommandAt;

		private float nextCommandAt;

		private float nextPoseAt;

		private float phaseElapsed;

		private float carryElapsed;

		private float slipAt = float.PositiveInfinity;

		private uint commandSequence;

		private uint receivedSequence;

		private uint attemptSequence;

		private ulong attemptPlayer = ulong.MaxValue;

		private int caughtPrize = -1;

		private SpringJoint grip;

		private PhysicsPlayerController serverPlayer;

		private bool wasLocalOperator;

		private float enteredAt;

		private bool awardIssued;

		private Vector3 exitPosition;

		private bool initialized;

		private ClawJoystickSoundGate joystickSoundGate;

		private ClawMovementAudio movementAudio;

		private ClawMachineMusic musicAudio;

		internal const float AimFollowSpeedFactor = 1.6f;

		internal const float MaximumDropAimCorrection = 0.3f;

		private Vector3 predictedClaw;

		private Vector2 predictedStick;

		private bool predictingAim;

		private bool dropRequested;

		private float dropRequestedAt;

		private float predictedButtonUntil = float.NegativeInfinity;

		private Vector2 operatorAimTarget;

		private bool hasOperatorAimTarget;

		internal static readonly Vector3 MrTidyHome = new Vector3(0.02f, 2.2f, -0.04f);

		internal const float MrTidyPrizeSize = 0.3f;

		private int mrTidyIndex = -1;

		internal const float MrTidyTouchDistance = 0.09f;

		internal const float MrTidyReachScale = 1.7f;

		private static readonly Collider[] IntruderHits = new Collider[32];

		private Vector3? mrTidyClosingCenter;

		private bool duckFingerContactIgnored;

		internal const float ChuteRimHeight = 1.635f;

		internal const float PlushTouchDistance = 0.05f;

		private float nextPrizeSqueakAt;

		public ulong OperatorClientId => operatorId.Value;

		public bool HasOperator => operatorId.Value != ulong.MaxValue;

		public ClawMachinePhase Phase => phase.Value;

		public bool CanAim => Phase == ClawMachinePhase.Aiming;

		internal bool CanInsertPayment
		{
			get
			{
				if (!HasOperator)
				{
					if (Phase != ClawMachinePhase.Idle)
					{
						return Phase == ClawMachinePhase.Result;
					}
					return true;
				}
				return false;
			}
		}

		public bool HasPaidCredit => paidCredit.Value;

		public bool HasPrizes
		{
			get
			{
				if (collectedPrizes != null)
				{
					return Array.IndexOf(collectedPrizes, value: false) >= 0;
				}
				return false;
			}
		}

		public string EntryPrompt
		{
			get
			{
				if (!HasPaidCredit)
				{
					return "Insert rare hay";
				}
				return "Use controls";
			}
		}

		private int StockGeneration
		{
			get
			{
				if (!base.IsSpawned || base.IsServer)
				{
					return stockGeneration;
				}
				return networkStockGeneration.Value;
			}
		}

		private Vector2 PresentedStick
		{
			get
			{
				if (!predictingAim)
				{
					return stickInput.Value;
				}
				return predictedStick;
			}
		}

		private string SavePath
		{
			get
			{
				string text = base.name;
				Transform parent = base.transform.parent;
				while (parent != null)
				{
					text = parent.name + "/" + text;
					parent = parent.parent;
				}
				return text;
			}
		}

		public event Action<ulong, ClawPrizeRarity, uint> PrizeWonServer;

		private void Awake()
		{
			prizePoses = new NetworkList<ClawPrizePose>();
			CacheRig();
			if (GetComponent<ClawMachineNightLook>() == null)
			{
				base.gameObject.AddComponent<ClawMachineNightLook>();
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
			movementAudio?.Stop();
			musicAudio?.Stop();
		}

		internal bool IsMrTidyPrize(int index)
		{
			return index == mrTidyIndex;
		}

		private float GripReach(int index)
		{
			return maximumGripOffset * (IsMrTidyPrize(index) ? 1.7f : 1.15f);
		}

		internal static bool IsCashPrizeSlot(int index, int generation)
		{
			return ((index + generation) & 1) == 1;
		}

		internal bool IsCashPrize(int index)
		{
			if (FullGameFeatures.Enabled && prizes != null && (uint)index < (uint)prizes.Length && !IsMrTidyPrize(index))
			{
				return IsCashPrizeSlot(index, StockGeneration);
			}
			return false;
		}

		private void SetStockGenerationServer(int value)
		{
			stockGeneration = Mathf.Max(0, value);
			if (base.IsSpawned && base.IsServer)
			{
				networkStockGeneration.Value = stockGeneration;
			}
		}

		private void ApplyCashPrizeAppearance()
		{
			int num = StockGeneration;
			if (presentedStockGeneration == num)
			{
				return;
			}
			presentedStockGeneration = num;
			for (int i = 0; i < prizes.Length; i++)
			{
				if (!IsMrTidyPrize(i) && !(prizes[i]?.body == null))
				{
					ClawPrizeAppearance componentInChildren = prizes[i].body.GetComponentInChildren<ClawPrizeAppearance>(includeInactive: true);
					if (componentInChildren != null)
					{
						componentInChildren.Configure(prizes[i].rarity, IsCashPrize(i));
					}
				}
			}
		}

		private void AddMrTidyPrize()
		{
			if (!FullGameFeatures.Enabled || prizes == null || prizes.Length == 0 || prizes[0]?.body == null)
			{
				return;
			}
			GameObject obj = prizes[0].body.gameObject;
			GameObject gameObject = UnityEngine.Object.Instantiate(obj, obj.transform.parent);
			gameObject.name = "Mr. Tidy Prize";
			gameObject.transform.SetPositionAndRotation(base.transform.TransformPoint(MrTidyHome), base.transform.rotation);
			Renderer[] componentsInChildren = gameObject.GetComponentsInChildren<Renderer>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].enabled = false;
			}
			Collider[] components = gameObject.GetComponents<Collider>();
			for (int i = 0; i < components.Length; i++)
			{
				UnityEngine.Object.DestroyImmediate(components[i]);
			}
			ClawPrizeAppearance component = gameObject.GetComponent<ClawPrizeAppearance>();
			if (component != null)
			{
				UnityEngine.Object.DestroyImmediate(component);
			}
			GameObject gameObject2 = DuckPileAssets.CreatePickupVisual(goose: false);
			BoxCollider boxCollider = gameObject.AddComponent<BoxCollider>();
			if (gameObject2 != null)
			{
				gameObject2.name = "Mr. Tidy Model";
				gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
				Bounds bounds = default;
				bool flag = false;
				MeshFilter[] componentsInChildren2 = gameObject2.GetComponentsInChildren<MeshFilter>(includeInactive: true);
				foreach (MeshFilter meshFilter in componentsInChildren2)
				{
					if (meshFilter.sharedMesh == null)
					{
						continue;
					}
					Bounds bounds2 = meshFilter.sharedMesh.bounds;
					for (int j = 0; j < 8; j++)
					{
						Vector3 position = bounds2.center + Vector3.Scale(bounds2.extents, new Vector3(((j & 1) != 0) ? 1 : (-1), ((j & 2) != 0) ? 1 : (-1), ((j & 4) != 0) ? 1 : (-1)));
						position = gameObject.transform.InverseTransformPoint(meshFilter.transform.TransformPoint(position));
						if (!flag)
						{
							bounds = new Bounds(position, Vector3.zero);
							flag = true;
						}
						else
						{
							bounds.Encapsulate(position);
						}
					}
				}
				if (flag && bounds.size.sqrMagnitude > 1E-06f)
				{
					float num = 0.3f / Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
					gameObject2.transform.localScale *= num;
					gameObject2.transform.localPosition -= bounds.center * num;
					boxCollider.size = bounds.size * num;
					boxCollider.center = Vector3.zero;
				}
			}
			List<ClawMachinePrize> list = new List<ClawMachinePrize>(prizes)
			{
				new ClawMachinePrize
				{
					body = gameObject.GetComponent<Rigidbody>(),
					collider = boxCollider,
					rarity = ClawPrizeRarity.Common
				}
			};
			mrTidyIndex = list.Count - 1;
			prizes = list.ToArray();
		}

		private void CacheRig()
		{
			if (initialized || clawBody == null || prizes == null || fingers == null)
			{
				return;
			}
			initialized = true;
			AddMrTidyPrize();
			homePositions = new Vector3[prizes.Length];
			homeRotations = new Quaternion[prizes.Length];
			collectedPrizes = new bool[prizes.Length];
			for (int i = 0; i < prizes.Length; i++)
			{
				homePositions[i] = base.transform.InverseTransformPoint(prizes[i].body.position);
				homeRotations[i] = Quaternion.Inverse(base.transform.rotation) * prizes[i].body.rotation;
			}
			fingerRotations = new Quaternion[fingers.Length];
			fingerColliders = new Collider[fingers.Length];
			for (int j = 0; j < fingers.Length; j++)
			{
				fingerRotations[j] = fingers[j].localRotation;
				fingerColliders[j] = fingers[j].GetComponentInChildren<Collider>();
			}
			joystickRotation = joystick.localRotation;
			buttonPosition = button.localPosition;
			carriageHeight = ((carriage != null) ? carriage.localPosition.y : (travelHeight + 0.38f));
			Transform transform = clawBody.transform.Find("Original Hub");
			cableClawAnchor = Vector3.zero;
			if (transform != null)
			{
				bool flag = false;
				Bounds bounds = default;
				Renderer[] componentsInChildren = transform.GetComponentsInChildren<Renderer>(includeInactive: true);
				foreach (Renderer renderer in componentsInChildren)
				{
					Matrix4x4 matrix4x = clawBody.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
					Bounds localBounds = renderer.localBounds;
					for (int l = 0; l < 8; l++)
					{
						Vector3 vector = matrix4x.MultiplyPoint3x4(localBounds.center + Vector3.Scale(localBounds.extents, new Vector3(((l & 1) != 0) ? 1 : (-1), ((l & 2) != 0) ? 1 : (-1), ((l & 4) != 0) ? 1 : (-1))));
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
				if (flag)
				{
					cableClawAnchor = new Vector3(bounds.center.x, bounds.max.y - 0.005f, bounds.center.z);
				}
			}
			if (cable != null)
			{
				LineRenderer lineRenderer = cable;
				float startWidth = (cable.endWidth = 0.02f);
				lineRenderer.startWidth = startWidth;
			}
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			CacheRig();
			NetworkVariable<ulong> networkVariable = operatorId;
			networkVariable.OnValueChanged = (NetworkVariable<ulong>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<ulong>.OnValueChangedDelegate(OnOperatorChanged));
			ClawMachinePrize[] array = prizes;
			foreach (ClawMachinePrize clawMachinePrize in array)
			{
				clawMachinePrize.body.isKinematic = !base.IsServer;
				if (base.IsServer)
				{
					(clawMachinePrize.body.GetComponent<ClawPrizeImpactSfx>() ?? clawMachinePrize.body.gameObject.AddComponent<ClawPrizeImpactSfx>()).Initialize(this);
				}
			}
			clawBody.isKinematic = true;
			if (base.IsServer)
			{
				clawPosition.Value = new Vector3(0f, travelHeight, 0f);
				phase.Value = ClawMachinePhase.Idle;
				networkStockGeneration.Value = stockGeneration;
				prizePoses.Clear();
				for (int j = 0; j < prizes.Length; j++)
				{
					prizePoses.Add(ReadPrizePose(j));
				}
			}
			ApplyPresentation(immediate: true);
			joystickSoundGate.Reset(stickInput.Value);
			if (base.IsClient)
			{
				movementAudio = new ClawMovementAudio(clawBody.transform, clawPosition.Value, gripClosure.Value);
				musicAudio = new ClawMachineMusic(base.transform);
			}
		}

		public override void OnNetworkDespawn()
		{
			movementAudio?.Dispose();
			movementAudio = null;
			musicAudio?.Dispose();
			musicAudio = null;
			if (base.IsServer)
			{
				ExitServer();
			}
			NetworkVariable<ulong> networkVariable = operatorId;
			networkVariable.OnValueChanged = (NetworkVariable<ulong>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<ulong>.OnValueChangedDelegate(OnOperatorChanged));
			ReleaseGrip();
			base.OnNetworkDespawn();
		}

		public override void OnDestroy()
		{
			Active.Remove(this);
			prizePoses?.Dispose();
			base.OnDestroy();
		}

		private void Update()
		{
			if (!base.IsSpawned || !initialized)
			{
				movementAudio?.Stop();
				musicAudio?.Stop();
				return;
			}
			bool flag = HasOperator && base.NetworkManager.LocalClientId == OperatorClientId;
			if (!flag || !CanAim)
			{
				predictingAim = false;
				dropRequested = false;
			}
			if (flag && !wasLocalOperator)
			{
				enteredAt = Time.unscaledTime;
			}
			wasLocalOperator = flag;
			if (flag && TryPlayer(OperatorClientId, out var player) && player.AcceptMachineInput)
			{
				TickOperatorInput();
			}
			ApplyPresentation(immediate: false);
			movementAudio?.Tick(predictingAim ? predictedClaw : clawPosition.Value, gripClosure.Value, (Phase == ClawMachinePhase.Aiming || Phase == ClawMachinePhase.Returning) && Time.timeScale > 0f, Time.unscaledTime, Time.unscaledDeltaTime);
			if (base.IsClient && joystickSoundGate.TryMove(CanAim ? PresentedStick : Vector2.zero, Time.unscaledTime))
			{
				GameplayEventSfx.PlayWorld(GameplaySfxEvent.ClawJoystickMove, joystick.position);
			}
			musicAudio?.Tick(HasPaidCredit || (Phase != ClawMachinePhase.Idle && Phase != ClawMachinePhase.Result), Time.unscaledDeltaTime);
		}

		private void TickOperatorInput()
		{
			Keyboard current = Keyboard.current;
			LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
			bool num;
			if (!(instance != null))
			{
				if (current == null)
				{
					goto IL_005b;
				}
				num = current.eKey.wasPressedThisFrame;
			}
			else
			{
				num = instance.WasBindingPressedThisFrame(GameBindingAction.Interact);
			}
			if (num && Time.unscaledTime - enteredAt > 0.35f)
			{
				predictingAim = false;
				ExitRpc();
				return;
			}
			goto IL_005b;
			IL_005b:
			Vector2 vector = Vector2.ClampMagnitude((instance != null) ? instance.ReadMovementVector() : ReadKeys(current), 1f);
			if (dropRequested && Time.unscaledTime - dropRequestedAt > 1.5f)
			{
				dropRequested = false;
			}
			if (CanAim && !dropRequested)
			{
				if (!predictingAim)
				{
					predictedClaw = clawPosition.Value;
					predictingAim = true;
				}
				predictedClaw = StepAim(predictedClaw, vector, moveSpeed, Time.deltaTime, travelHeight, gridMinimum, gridMaximum);
				predictedStick = vector;
				if (base.IsServer)
				{
					operatorAimTarget = new Vector2(predictedClaw.x, predictedClaw.z);
					hasOperatorAimTarget = true;
				}
			}
			else
			{
				predictedStick = Vector2.zero;
			}
			if (Time.unscaledTime >= nextCommandAt)
			{
				nextCommandAt = Time.unscaledTime + 0.05f;
				ControlsRpc(predictingAim ? predictedStick : vector, predictedClaw, predictingAim, ++commandSequence, controlSession.Value);
			}
			bool num2;
			if (!(instance != null))
			{
				if (current == null)
				{
					return;
				}
				num2 = current.spaceKey.wasPressedThisFrame;
			}
			else
			{
				num2 = instance.WasBindingPressedThisFrame(GameBindingAction.Jump);
			}
			if (num2 && CanAim && !dropRequested)
			{
				if (HasPaidCredit)
				{
					dropRequested = true;
					dropRequestedAt = Time.unscaledTime;
					predictedStick = Vector2.zero;
					predictedButtonUntil = Time.unscaledTime + 0.3f;
					GameplayEventSfx.PlayWorld(GameplaySfxEvent.ClawButtonPress, (button != null) ? button.position : base.transform.position);
				}
				DropRpc(predictedClaw, predictingAim, controlSession.Value);
			}
		}

		internal static Vector3 StepAim(Vector3 claw, Vector2 input, float speed, float deltaTime, float height, Vector2 minimum, Vector2 maximum)
		{
			Vector2 vector = ClampGrid(new Vector2(claw.x, claw.z) + Vector2.ClampMagnitude(input, 1f) * speed * deltaTime, minimum, maximum);
			return new Vector3(vector.x, height, vector.y);
		}

		private void FixedUpdate()
		{
			if (base.IsSpawned && base.IsServer && initialized)
			{
				if (HasOperator && (!TryPlayer(OperatorClientId, out serverPlayer) || serverPlayer.IsCollapsed))
				{
					ExitServer();
				}
				if (Time.unscaledTime - lastCommandAt > 0.3f)
				{
					serverInput = Vector2.zero;
				}
				AdvanceMechanism(Time.fixedDeltaTime);
				IgnoreIntrudersServer();
				RefillStockIfLow();
				if (Time.unscaledTime >= nextPoseAt)
				{
					nextPoseAt = Time.unscaledTime + 1f / 15f;
					PublishPrizePoses();
				}
			}
		}

		private void IgnoreIntrudersServer()
		{
			if (prizes == null)
			{
				return;
			}
			Vector3 halfExtents = Vector3.Scale(new Vector3(0.62f, 0.62f, 0.62f), base.transform.lossyScale);
			int num = Physics.OverlapBoxNonAlloc(base.transform.TransformPoint(0f, 1.8f, 0f), halfExtents, IntruderHits, base.transform.rotation, -1, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < num; i++)
			{
				Collider collider = IntruderHits[i];
				IntruderHits[i] = null;
				if (collider == null || collider.transform.IsChildOf(base.transform))
				{
					continue;
				}
				if (collider.GetComponentInParent<PhysicsPlayerController>() == null)
				{
					HandheldItem componentInParent = collider.GetComponentInParent<HandheldItem>();
					if ((object)componentInParent == null || !componentInParent.IsHeld)
					{
						continue;
					}
				}
				ClawMachinePrize[] array = prizes;
				foreach (ClawMachinePrize clawMachinePrize in array)
				{
					if (clawMachinePrize?.collider != null)
					{
						Physics.IgnoreCollision(clawMachinePrize.collider, collider, ignore: true);
					}
				}
			}
		}

		private void PublishPrizePoses()
		{
			for (int i = 0; i < prizes.Length; i++)
			{
				ClawPrizePose clawPrizePose = ReadPrizePose(i);
				if (i < prizePoses.Count)
				{
					prizePoses[i] = clawPrizePose;
				}
				else
				{
					prizePoses.Add(clawPrizePose);
				}
			}
		}

		private void AdvanceMechanism(float deltaTime)
		{
			phaseElapsed += deltaTime;
			Vector3 vector = clawPosition.Value;
			switch (Phase)
			{
			case ClawMachinePhase.Aiming:
			{
				Vector2 vector2 = new Vector2(vector.x, vector.z);
				Vector2 vector3 = (hasOperatorAimTarget ? Vector2.MoveTowards(vector2, ClampGrid(operatorAimTarget, gridMinimum, gridMaximum), moveSpeed * 1.6f * deltaTime) : ClampGrid(vector2 + serverInput * moveSpeed * deltaTime, gridMinimum, gridMaximum));
				vector = new Vector3(vector3.x, travelHeight, vector3.y);
				stickInput.Value = serverInput;
				break;
			}
			case ClawMachinePhase.Lowering:
				vector.y = Mathf.MoveTowards(vector.y, lowestHeight, liftSpeed * deltaTime);
				if (vector.y <= lowestHeight + 0.002f || (phaseElapsed > 0.25f && TouchingPrizeBelow(vector)))
				{
					SetPhase(ClawMachinePhase.Closing);
				}
				break;
			case ClawMachinePhase.Closing:
				gripClosure.Value = Mathf.Clamp01(phaseElapsed / 0.85f);
				if (phaseElapsed >= 0.95f)
				{
					TryGrip();
					SetPhase(ClawMachinePhase.Lifting);
				}
				break;
			case ClawMachinePhase.Lifting:
				vector.y = Mathf.MoveTowards(vector.y, travelHeight, liftSpeed * deltaTime);
				UpdateGrip(deltaTime);
				if (vector.y >= travelHeight - 0.002f)
				{
					SetPhase(ClawMachinePhase.Returning);
				}
				break;
			case ClawMachinePhase.Returning:
				vector = Vector3.MoveTowards(vector, dropPoint, moveSpeed * 0.8f * deltaTime);
				UpdateGrip(deltaTime);
				if ((vector - dropPoint).sqrMagnitude < 1E-05f)
				{
					ReleaseGrip();
					SetPhase(ClawMachinePhase.Releasing);
				}
				break;
			case ClawMachinePhase.Releasing:
				gripClosure.Value = 1f - Mathf.Clamp01(phaseElapsed / 0.6f);
				if (phaseElapsed >= 0.6f)
				{
					SetPhase(ClawMachinePhase.Result);
					ExitServer();
				}
				break;
			case ClawMachinePhase.Result:
				if (phaseElapsed > 3f)
				{
					wonPrize.Value = -1;
					ExitServer();
					SetPhase(ClawMachinePhase.Idle);
				}
				break;
			}
			if (Phase != ClawMachinePhase.Aiming)
			{
				stickInput.Value = Vector2.zero;
			}
			clawPosition.Value = vector;
			clawBody.MovePosition(base.transform.TransformPoint(vector));
			ApplyFingers();
			CheckCollection();
		}

		private void SetPhase(ClawMachinePhase value)
		{
			phase.Value = value;
			phaseElapsed = 0f;
			if ((value == ClawMachinePhase.Result || value == ClawMachinePhase.Idle || value == ClawMachinePhase.Lowering) && mrTidyIndex >= 0)
			{
				SetDuckFingerContact(prizes[mrTidyIndex].collider, enabled: true);
			}
			if (value != ClawMachinePhase.Aiming)
			{
				hasOperatorAimTarget = false;
			}
			if (value == ClawMachinePhase.Closing && mrTidyIndex >= 0 && clawBody != null)
			{
				mrTidyClosingCenter = prizes[mrTidyIndex].body.worldCenterOfMass;
			}
		}

		private void SetDuckFingerContact(Collider duck, bool enabled)
		{
			if (duck == null || fingerColliders == null || duckFingerContactIgnored == !enabled)
			{
				return;
			}
			duckFingerContactIgnored = !enabled;
			Collider[] array = fingerColliders;
			foreach (Collider collider in array)
			{
				if (collider != null)
				{
					Physics.IgnoreCollision(collider, duck, !enabled);
				}
			}
		}

		private bool TouchingPrizeBelow(Vector3 local)
		{
			Vector3 vector = base.transform.TransformPoint(local + Vector3.down * 0.1f);
			ClawMachinePrize[] array = prizes;
			foreach (ClawMachinePrize clawMachinePrize in array)
			{
				if (clawMachinePrize.body.gameObject.activeSelf && (clawMachinePrize.collider.ClosestPoint(vector) - vector).sqrMagnitude < 0.002025f)
				{
					return true;
				}
			}
			return false;
		}

		private void TryGrip()
		{
			caughtPrize = -1;
			Vector3 vector = clawBody.position - clawBody.transform.up * 0.28f;
			float num = float.PositiveInfinity;
			for (int i = 0; i < prizes.Length; i++)
			{
				Vector3 worldCenterOfMass = prizes[i].body.worldCenterOfMass;
				if (collectedPrizes[i])
				{
					continue;
				}
				float num2 = Vector3.Distance(worldCenterOfMass, vector);
				if (num2 >= num || num2 >= GripReach(i))
				{
					continue;
				}
				int num3 = 0;
				float num4 = (IsMrTidyPrize(i) ? 0.09f : 0.05f) * 1.15f;
				Collider[] array = fingerColliders;
				foreach (Collider collider in array)
				{
					if (!(collider == null))
					{
						Vector3 vector2 = collider.ClosestPoint(worldCenterOfMass);
						if (Vector3.Distance(prizes[i].collider.ClosestPoint(vector2), vector2) < num4)
						{
							num3++;
						}
					}
				}
				if (num3 >= (IsMrTidyPrize(i) ? 1 : 2))
				{
					num = num2;
					caughtPrize = i;
				}
			}
			if (caughtPrize < 0)
			{
				return;
			}
			ClawMachinePrize clawMachinePrize = prizes[caughtPrize];
			bool flag = IsMrTidyPrize(caughtPrize);
			float num5 = ResolveGripAlignment(vector, (flag && mrTidyClosingCenter.HasValue) ? mrTidyClosingCenter.Value : clawMachinePrize.body.worldCenterOfMass, clawBody.transform.up, GripReach(caughtPrize));
			mrTidyClosingCenter = null;
			if (UnityEngine.Random.value >= ResolveGripSuccessChance(num5))
			{
				caughtPrize = -1;
				return;
			}
			if (flag)
			{
				SetDuckFingerContact(clawMachinePrize.collider, enabled: false);
			}
			grip = clawMachinePrize.body.gameObject.AddComponent<SpringJoint>();
			grip.connectedBody = clawBody;
			grip.autoConfigureConnectedAnchor = false;
			grip.anchor = clawMachinePrize.body.centerOfMass;
			grip.connectedAnchor = clawBody.transform.InverseTransformPoint(flag ? vector : clawMachinePrize.body.worldCenterOfMass);
			grip.spring = gripSpring * Mathf.Lerp(0.65f, 1.2f, num5);
			grip.damper = gripDamper * Mathf.Lerp(0.8f, 1.2f, num5);
			grip.minDistance = 0f;
			grip.maxDistance = 0.015f;
			grip.tolerance = 0.002f;
			grip.breakForce = float.PositiveInfinity;
			grip.enableCollision = false;
			carryElapsed = 0f;
			slipAt = float.PositiveInfinity;
		}

		private void UpdateGrip(float deltaTime)
		{
			if (caughtPrize >= 0)
			{
				carryElapsed += deltaTime;
				if (grip == null || carryElapsed >= slipAt || Vector3.Distance(prizes[caughtPrize].body.worldCenterOfMass, clawBody.position) > 0.48f)
				{
					ReleaseGrip();
					slipped.Value = true;
					gripClosure.Value = 0.62f;
				}
			}
		}

		private void ReleaseGrip()
		{
			if (grip != null)
			{
				grip.spring = 0f;
				grip.damper = 0f;
				UnityEngine.Object.Destroy(grip);
			}
			grip = null;
			caughtPrize = -1;
		}

		private void CheckCollection()
		{
			for (int i = 0; i < prizes.Length; i++)
			{
				Vector3 point = base.transform.InverseTransformPoint(prizes[i].body.worldCenterOfMass);
				if (collectedPrizes[i])
				{
					continue;
				}
				bool flag = ChuteColumn(collectionBounds).Contains(point);
				if (flag && !awardIssued && attemptPlayer != ulong.MaxValue && (Phase == ClawMachinePhase.Releasing || Phase == ClawMachinePhase.Result))
				{
					if (base.IsSpawned)
					{
						if (!HaystackDirector.TryFindActiveForScene(base.gameObject.scene, out var director))
						{
							continue;
						}
						Pose pose = new Pose(base.transform.TransformPoint(new Vector3(collectionBounds.center.x, 1.03f, -0.91f)), prizes[i].body.rotation);
						if ((IsMrTidyPrize(i) ? BuriedFindRuntimeCoordinator.SpawnMrTidyServer(director, pose) : BuriedFindRuntimeCoordinator.SpawnClawPrizeServer(director, prizes[i].rarity, pose, IsCashPrize(i))) == null)
						{
							continue;
						}
						director.RecordContractClawPrizeServer();
					}
					awardIssued = true;
					wonPrize.Value = i;
					if (base.IsSpawned && HaystackDirector.TryFindActiveForScene(base.gameObject.scene, out var director2))
					{
						director2.AwardAchievementServer(attemptPlayer, NeedleAchievement.WinClawPrize);
						if (IsMrTidyPrize(i))
						{
							director2.AwardAchievementServer(attemptPlayer, NeedleAchievement.MrTidy);
						}
						if (prizes[i].rarity == ClawPrizeRarity.Rare && !IsMrTidyPrize(i))
						{
							director2.AwardAchievementServer(attemptPlayer, NeedleAchievement.FindLapis);
						}
					}
					RetirePrize(i);
					if (base.IsSpawned && HaystackDirector.TryFindActiveForScene(base.gameObject.scene, out var director3))
					{
						director3.NotifyClawStockChangedServer();
					}
					PrizeWonServer?.Invoke(attemptPlayer, prizes[i].rarity, attemptSequence);
				}
				if (i != wonPrize.Value && (point.y < 0.45f || Mathf.Abs(point.x) > 0.82f || Mathf.Abs(point.z) > 0.82f || (flag && (Phase == ClawMachinePhase.Idle || Phase == ClawMachinePhase.Aiming))))
				{
					ResetPrize(i);
				}
			}
		}

		internal static Bounds ChuteColumn(Bounds collection)
		{
			Vector3 min = collection.min - new Vector3(0.04f, 0f, 0.06f);
			Vector3 max = collection.max + new Vector3(0.04f, 0f, 0.06f);
			max.y = Mathf.Max(max.y, 1.985f);
			Bounds result = default;
			result.SetMinMax(min, max);
			return result;
		}

		internal static bool NeedsStockRefill(int remaining, int capacity)
		{
			if (capacity > 0)
			{
				return remaining * 2 < capacity;
			}
			return false;
		}

		private void RefillStockIfLow()
		{
			if (caughtPrize >= 0 || (Phase != ClawMachinePhase.Idle && Phase != ClawMachinePhase.Aiming))
			{
				return;
			}
			int num = 0;
			int num2 = 0;
			for (int i = 0; i < prizes.Length; i++)
			{
				if (!IsMrTidyPrize(i))
				{
					num2++;
					if (!collectedPrizes[i])
					{
						num++;
					}
				}
			}
			if (!NeedsStockRefill(num, num2))
			{
				return;
			}
			for (int j = 0; j < prizes.Length; j++)
			{
				if (!IsMrTidyPrize(j) || !collectedPrizes[j])
				{
					collectedPrizes[j] = false;
					prizes[j].body.gameObject.SetActive(value: true);
					ResetPrize(j);
					if (j < prizePoses.Count)
					{
						prizePoses[j] = ReadPrizePose(j);
					}
				}
			}
			SetStockGenerationServer((stockGeneration + 1) & 0x3FFFFFFF);
			if (HaystackDirector.TryFindActiveForScene(base.gameObject.scene, out var director))
			{
				director.NotifyClawStockChangedServer();
			}
		}

		private void ResetPrize(int index)
		{
			if (!collectedPrizes[index])
			{
				Rigidbody body = prizes[index].body;
				body.position = base.transform.TransformPoint(homePositions[index] + Vector3.up * 0.12f);
				body.rotation = base.transform.rotation * homeRotations[index];
				body.linearVelocity = Vector3.zero;
				body.angularVelocity = Vector3.zero;
				body.WakeUp();
			}
		}

		private ClawPrizePose ReadPrizePose(int i)
		{
			return new ClawPrizePose
			{
				position = base.transform.InverseTransformPoint(prizes[i].body.position),
				rotation = Quaternion.Inverse(base.transform.rotation) * prizes[i].body.rotation,
				collected = collectedPrizes[i]
			};
		}

		private void RetirePrize(int index)
		{
			if (!collectedPrizes[index])
			{
				if (caughtPrize == index)
				{
					ReleaseGrip();
				}
				collectedPrizes[index] = true;
				prizes[index].body.gameObject.SetActive(value: false);
				if (base.IsSpawned && base.IsServer && index < prizePoses.Count)
				{
					prizePoses[index] = ReadPrizePose(index);
				}
			}
		}

		internal static void ResetStockForScene(Scene scene)
		{
			foreach (ClawMachineStation item in Active)
			{
				if (item == null || item.gameObject.scene != scene || !item.initialized)
				{
					continue;
				}
				item.SetStockGenerationServer(0);
				for (int i = 0; i < item.collectedPrizes.Length; i++)
				{
					if (item.collectedPrizes[i])
					{
						item.collectedPrizes[i] = false;
						item.prizes[i].body.gameObject.SetActive(value: true);
						item.ResetPrize(i);
						if (item.IsServer && item.IsSpawned && i < item.prizePoses.Count)
						{
							item.prizePoses[i] = item.ReadPrizePose(i);
						}
					}
				}
			}
		}

		internal static List<ClawMachineSaveData> CaptureForScene(Scene scene)
		{
			List<ClawMachineSaveData> list = new List<ClawMachineSaveData>();
			foreach (ClawMachineStation item in Active)
			{
				if (item == null || item.gameObject.scene != scene || !item.initialized)
				{
					continue;
				}
				List<int> list2 = new List<int>();
				for (int i = 0; i < item.collectedPrizes.Length; i++)
				{
					if (item.collectedPrizes[i])
					{
						list2.Add(i);
					}
				}
				list.Add(new ClawMachineSaveData
				{
					hierarchyPath = item.SavePath,
					collectedPrizeIndices = list2.ToArray(),
					stockGeneration = item.stockGeneration
				});
			}
			return list;
		}

		internal static void RestoreForScene(Scene scene, List<ClawMachineSaveData> saved)
		{
			if (saved == null)
			{
				return;
			}
			foreach (ClawMachineStation item in Active)
			{
				if (item == null || item.gameObject.scene != scene)
				{
					continue;
				}
				item.CacheRig();
				if (!item.initialized)
				{
					continue;
				}
				foreach (ClawMachineSaveData item2 in saved)
				{
					if (item2 == null || item2.hierarchyPath != item.SavePath || item2.collectedPrizeIndices == null)
					{
						continue;
					}
					item.SetStockGenerationServer(item2.stockGeneration);
					int[] collectedPrizeIndices = item2.collectedPrizeIndices;
					foreach (int num in collectedPrizeIndices)
					{
						if ((uint)num < (uint)item.prizes.Length)
						{
							item.RetirePrize(num);
						}
					}
				}
			}
		}

		private void ApplyPresentation(bool immediate)
		{
			if (!base.IsServer)
			{
				float num = (immediate ? 1f : (1f - Mathf.Exp(-18f * Time.deltaTime)));
				clawBody.position = (predictingAim ? base.transform.TransformPoint(predictedClaw) : Vector3.Lerp(clawBody.position, base.transform.TransformPoint(clawPosition.Value), num));
				for (int i = 0; i < prizes.Length && i < prizePoses.Count; i++)
				{
					bool flag = collectedPrizes[i] && !prizePoses[i].collected;
					collectedPrizes[i] = prizePoses[i].collected;
					if (prizes[i].body.gameObject.activeSelf == collectedPrizes[i])
					{
						prizes[i].body.gameObject.SetActive(!collectedPrizes[i]);
					}
					if (!collectedPrizes[i])
					{
						prizes[i].body.position = Vector3.Lerp(prizes[i].body.position, base.transform.TransformPoint(prizePoses[i].position), flag ? 1f : num);
						prizes[i].body.rotation = Quaternion.Slerp(prizes[i].body.rotation, base.transform.rotation * prizePoses[i].rotation, flag ? 1f : num);
					}
				}
				ApplyFingers();
			}
			ApplyCashPrizeAppearance();
			Vector2 presentedStick = PresentedStick;
			joystick.localRotation = joystickRotation * Quaternion.Euler(presentedStick.y * 18f, 0f, (0f - presentedStick.x) * 18f);
			bool flag2 = Phase == ClawMachinePhase.Lowering || Time.unscaledTime < predictedButtonUntil;
			button.localPosition = buttonPosition + Vector3.down * (flag2 ? 0.018f : 0f);
			UpdateCable();
		}

		private void LateUpdate()
		{
			if (base.IsSpawned && initialized)
			{
				UpdateCable();
			}
		}

		private void UpdateCable()
		{
			Vector3 position = clawBody.transform.TransformPoint(cableClawAnchor);
			Vector3 vector = base.transform.InverseTransformPoint(position);
			Vector3 vector2 = new Vector3(vector.x, carriageHeight, vector.z);
			if (carriage != null)
			{
				carriage.localPosition = vector2;
			}
			if (!(cable == null))
			{
				cable.SetPosition(0, base.transform.TransformPoint(vector2));
				cable.SetPosition(1, position);
			}
		}

		private void ApplyFingers()
		{
			for (int i = 0; i < fingers.Length; i++)
			{
				fingers[i].localRotation = fingerRotations[i] * Quaternion.Euler(Mathf.Lerp(-8f, 22f, gripClosure.Value), 0f, 0f);
			}
		}

		public static float ResolveSlipChance(ClawPrizeRarity rarity, Vector4 chances)
		{
			return Mathf.Clamp01(chances[Mathf.Clamp((int)rarity, 0, 3)]);
		}

		internal static float ResolveGripAlignment(Vector3 claw, Vector3 prize, Vector3 up, float reach)
		{
			float magnitude = Vector3.ProjectOnPlane(prize - claw, up).magnitude;
			return Mathf.SmoothStep(0f, 1f, 1f - Mathf.Clamp01(magnitude / Mathf.Max(0.001f, reach)));
		}

		internal static float ResolveGripSuccessChance(float alignment)
		{
			float num = Mathf.InverseLerp(0.6f, 0.8f, alignment);
			return 0.95f * num * num;
		}

		internal static float ResolveAlignedSlipChance(ClawPrizeRarity rarity, Vector4 chances, float alignment)
		{
			return Mathf.Clamp01(ResolveSlipChance(rarity, chances) * Mathf.Lerp(1.2f, 0.18f, Mathf.Clamp01(alignment)));
		}

		public static Vector2 ClampGrid(Vector2 value, Vector2 minimum, Vector2 maximum)
		{
			return new Vector2(Mathf.Clamp(value.x, minimum.x, maximum.x), Mathf.Clamp(value.y, minimum.y, maximum.y));
		}

		public static bool AcceptsPayment(HayRarity rarity)
		{
			if (rarity != HayRarity.Gold && rarity != HayRarity.Lapis)
			{
				return rarity == HayRarity.Diamond;
			}
			return true;
		}

		internal static bool CanAcceptPayment(HayPiecePickup piece)
		{
			if (piece != null && piece.IsHeld && !piece.IsNeedle && !piece.IsPackaged)
			{
				return AcceptsPayment(piece.Rarity);
			}
			return false;
		}

		internal void PlayPrizeImpactServer(Vector3 position)
		{
			if (base.IsServer && base.IsSpawned && !(Time.time < nextPrizeSqueakAt))
			{
				nextPrizeSqueakAt = Time.time + 0.12f;
				PlayPrizeImpactRpc(position);
			}
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
		private void PlayPrizeImpactRpc(Vector3 position)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Server
				};
				RpcParams rpcParams = default;
				FastBufferWriter bufferWriter = __beginSendRpc(1970163487u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in position);
				__endSendRpc(ref bufferWriter, 1970163487u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				GameplayEventSfx.PlayWorld(GameplaySfxEvent.DuckHandling, position);
			}
		}

		public static ClawMachineStation ForPlayer(PhysicsPlayerController player)
		{
			if (player == null || !player.IsSpawned)
			{
				return null;
			}
			for (int i = 0; i < Active.Count; i++)
			{
				if (Active[i] != null && Active[i].IsSpawned && Active[i].OperatorClientId == player.OwnerClientId)
				{
					return Active[i];
				}
			}
			return null;
		}

		public static bool IsPlayerOperating(PhysicsPlayerController player)
		{
			return ForPlayer(player) != null;
		}

		public static bool TryGetHandGoal(PhysicsPlayerController player, HandSide side, out Pose pose)
		{
			ClawMachineStation clawMachineStation = ForPlayer(player);
			Transform transform = ((!(clawMachineStation != null)) ? null : ((side == HandSide.Left) ? clawMachineStation.leftHandGrip : clawMachineStation.rightHandGrip));
			pose = ((transform != null) ? new Pose(transform.position, transform.rotation) : Pose.identity);
			return transform != null;
		}

		private static bool IsOwnCollider(Collider collider, PhysicsPlayerController player)
		{
			if (collider.transform.IsChildOf(player.transform))
			{
				return true;
			}
			HandheldItem componentInParent = collider.GetComponentInParent<HandheldItem>();
			if (componentInParent != null && componentInParent.IsHeld)
			{
				return componentInParent.HolderClientId == player.OwnerClientId;
			}
			return false;
		}

		public static ClawMachineStation FindAimedOwner(PhysicsPlayerController player)
		{
			if (player == null || !player.AcceptGameplayInput || player.ViewCamera == null)
			{
				return null;
			}
			int num = Physics.RaycastNonAlloc(player.ViewCamera.transform.position, player.ViewCamera.transform.forward, AimHits, 3.5f, -1, QueryTriggerInteraction.Ignore);
			float num2 = float.PositiveInfinity;
			Collider collider = null;
			for (int i = 0; i < num; i++)
			{
				if (!IsOwnCollider(AimHits[i].collider, player) && AimHits[i].distance < num2)
				{
					num2 = AimHits[i].distance;
					collider = AimHits[i].collider;
				}
			}
			ClawMachineStation clawMachineStation = ((collider != null) ? collider.GetComponentInParent<ClawMachineStation>() : null);
			if (!(clawMachineStation != null) || !clawMachineStation.IsSpawned || !clawMachineStation.HasPrizes)
			{
				return null;
			}
			return clawMachineStation;
		}

		public static bool TryHandleAimedOwner(PhysicsPlayerController player)
		{
			ClawMachineStation clawMachineStation = FindAimedOwner(player);
			if (clawMachineStation == null)
			{
				return false;
			}
			clawMachineStation.EnterRpc();
			return true;
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void EnterRpc(RpcParams rpc = default(RpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcParams rpcParams = rpc;
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Everyone
				};
				FastBufferWriter bufferWriter = __beginSendRpc(4052941103u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				__endSendRpc(ref bufferWriter, 4052941103u, rpc, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			ulong senderClientId = rpc.Receive.SenderClientId;
			if (!HasPrizes || !CanInsertPayment || !TryPlayer(senderClientId, out var player) || player.IsCollapsed || player.IsDeveloperSpectator || player.IsOperatingVehicle || IsPlayerOperating(player) || interactionCollider == null || !interactionCollider.enabled || !HaystackDirector.IsWithinTrustedReach(player.ServerEyePosition, player.transform.position, interactionCollider.bounds, 3.5f))
			{
				return;
			}
			TwoHandGrabController component = player.GetComponent<TwoHandGrabController>();
			HumanCraneController component2 = player.GetComponent<HumanCraneController>();
			if (component == null || component.IsBeingCarriedServer || component.IsCarryingPlayerServer || (component2 != null && (component2.IsMounted || component2.HasMountedRider)))
			{
				return;
			}
			HaystackDirector haystackDirector = HaystackDirector.ForClient(senderClientId, server: true);
			if (haystackDirector == null || haystackDirector.gameObject.scene != base.gameObject.scene)
			{
				return;
			}
			if (!paidCredit.Value)
			{
				HandheldItemController component3 = player.GetComponent<HandheldItemController>();
				HayPiecePickup hayPiecePickup = ((component3 != null) ? (component3.GetHeldItem(HandSide.Right) as HayPiecePickup) : null);
				if (!CanAcceptPayment(hayPiecePickup))
				{
					hayPiecePickup = ((component3 != null) ? (component3.GetHeldItem(HandSide.Left) as HayPiecePickup) : null);
				}
				if (haystackDirector.TryConsumeClawPaymentServer(this, hayPiecePickup, senderClientId))
				{
					paidCredit.Value = true;
					PlayControlSoundRpc(GameplaySfxEvent.ClawCoinInsert, ulong.MaxValue);
				}
			}
			else if (Phase == ClawMachinePhase.Idle && haystackDirector.TryUnequipHotbarForWorldCarryServer(player))
			{
				component.ForceReleaseAllServer();
				player.GetComponent<HandheldItemController>()?.ForceReleaseAllServer(restoreSpawnPose: false);
				serverPlayer = player;
				exitPosition = player.Body.position;
				controlSession.Value++;
				operatorId.Value = senderClientId;
				receivedSequence = 0u;
				lastCommandAt = Time.unscaledTime;
				serverInput = Vector2.zero;
				hasOperatorAimTarget = false;
				player.ServerCommandSeatState(seated: true, operatorPosition.position, operatorPosition.eulerAngles.y);
				SetPhase(ClawMachinePhase.Aiming);
			}
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void ExitRpc(RpcParams rpc = default(RpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcParams rpcParams = rpc;
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Everyone
				};
				FastBufferWriter bufferWriter = __beginSendRpc(1622487207u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				__endSendRpc(ref bufferWriter, 1622487207u, rpc, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (rpc.Receive.SenderClientId == OperatorClientId)
				{
					ExitServer();
				}
			}
		}

		private void ExitServer()
		{
			if (HasOperator && TryPlayer(OperatorClientId, out var player))
			{
				player.ServerCommandSeatState(seated: false, exitPosition, player.ReplicatedViewYaw);
			}
			serverPlayer = null;
			operatorId.Value = ulong.MaxValue;
			serverInput = Vector2.zero;
			hasOperatorAimTarget = false;
			if (Phase == ClawMachinePhase.Aiming)
			{
				SetPhase(ClawMachinePhase.Idle);
			}
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
		private void ControlsRpc(Vector2 input, Vector3 aim, bool hasAim, uint sequence, uint session, RpcParams rpc = default(RpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcParams rpcParams = rpc;
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Everyone,
					Delivery = RpcDelivery.Unreliable
				};
				FastBufferWriter bufferWriter = __beginSendRpc(3328067591u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in input);
				bufferWriter.WriteValueSafe(in aim);
				bufferWriter.WriteValueSafe(in hasAim, default(FastBufferWriter.ForPrimitives));
				BytePacker.WriteValueBitPacked(bufferWriter, sequence);
				BytePacker.WriteValueBitPacked(bufferWriter, session);
				__endSendRpc(ref bufferWriter, 3328067591u, rpc, attributeParams, SendTo.Server, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			if (session == controlSession.Value && rpc.Receive.SenderClientId == OperatorClientId && (int)(sequence - receivedSequence) > 0 && float.IsFinite(input.x) && float.IsFinite(input.y))
			{
				receivedSequence = sequence;
				serverInput = Vector2.ClampMagnitude(input, 1f);
				lastCommandAt = Time.unscaledTime;
				if (hasAim && Phase == ClawMachinePhase.Aiming && float.IsFinite(aim.x) && float.IsFinite(aim.z))
				{
					operatorAimTarget = ClampGrid(new Vector2(aim.x, aim.z), gridMinimum, gridMaximum);
					hasOperatorAimTarget = true;
				}
			}
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void DropRpc(Vector3 aim, bool hasAim, uint session, RpcParams rpc = default(RpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcParams rpcParams = rpc;
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Everyone
				};
				FastBufferWriter bufferWriter = __beginSendRpc(3980493374u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in aim);
				bufferWriter.WriteValueSafe(in hasAim, default(FastBufferWriter.ForPrimitives));
				BytePacker.WriteValueBitPacked(bufferWriter, session);
				__endSendRpc(ref bufferWriter, 3980493374u, rpc, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			if (rpc.Receive.SenderClientId == OperatorClientId && session == controlSession.Value && CanAim && paidCredit.Value)
			{
				paidCredit.Value = false;
				if (hasAim && float.IsFinite(aim.x) && float.IsFinite(aim.z))
				{
					Vector3 value = clawPosition.Value;
					Vector2 current = new Vector2(value.x, value.z);
					Vector2 target = ClampGrid(new Vector2(aim.x, aim.z), gridMinimum, gridMaximum);
					Vector2 vector = Vector2.MoveTowards(current, target, 0.3f);
					clawPosition.Value = new Vector3(vector.x, travelHeight, vector.y);
					clawBody.MovePosition(base.transform.TransformPoint(clawPosition.Value));
				}
				PlayControlSoundRpc(GameplaySfxEvent.ClawButtonPress, rpc.Receive.SenderClientId);
				attemptSequence++;
				attemptPlayer = OperatorClientId;
				awardIssued = false;
				wonPrize.Value = -1;
				slipped.Value = false;
				serverInput = Vector2.zero;
				SetPhase(ClawMachinePhase.Lowering);
			}
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
		private void PlayControlSoundRpc(GameplaySfxEvent sound, ulong predictedBy = ulong.MaxValue)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Server
				};
				RpcParams rpcParams = default;
				FastBufferWriter bufferWriter = __beginSendRpc(2010271988u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in sound, default(FastBufferWriter.ForEnums));
				BytePacker.WriteValueBitPacked(bufferWriter, predictedBy);
				__endSendRpc(ref bufferWriter, 2010271988u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if ((sound == GameplaySfxEvent.ClawCoinInsert || sound == GameplaySfxEvent.ClawButtonPress) && (predictedBy == ulong.MaxValue || !(base.NetworkManager != null) || predictedBy != base.NetworkManager.LocalClientId))
				{
					Vector3 worldPosition = ((button != null) ? button.position : base.transform.position);
					GameplayEventSfx.PlayWorld(sound, worldPosition);
				}
			}
		}

		private void OnOperatorChanged(ulong previous, ulong current)
		{
			if (current == base.NetworkManager.LocalClientId)
			{
				enteredAt = Time.unscaledTime;
				nextCommandAt = 0f;
				commandSequence = 0u;
			}
		}

		private bool TryPlayer(ulong id, out PhysicsPlayerController player)
		{
			NetworkObject networkObject = ((base.NetworkManager != null && base.NetworkManager.SpawnManager != null) ? base.NetworkManager.SpawnManager.GetPlayerNetworkObject(id) : null);
			player = ((networkObject != null) ? networkObject.GetComponent<PhysicsPlayerController>() : null);
			if (player != null)
			{
				return player.IsSpawned;
			}
			return false;
		}

		private static Vector2 ReadKeys(Keyboard k)
		{
			if (k != null)
			{
				return Vector2.ClampMagnitude(new Vector2((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0), (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0)), 1f);
			}
			return Vector2.zero;
		}

		protected override void __initializeVariables()
		{
			if (operatorId == null)
			{
				throw new Exception("ClawMachineStation.operatorId cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			operatorId.Initialize(this);
			__nameNetworkVariable(operatorId, "operatorId");
			NetworkVariableFields.Add(operatorId);
			if (phase == null)
			{
				throw new Exception("ClawMachineStation.phase cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			phase.Initialize(this);
			__nameNetworkVariable(phase, "phase");
			NetworkVariableFields.Add(phase);
			if (clawPosition == null)
			{
				throw new Exception("ClawMachineStation.clawPosition cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			clawPosition.Initialize(this);
			__nameNetworkVariable(clawPosition, "clawPosition");
			NetworkVariableFields.Add(clawPosition);
			if (gripClosure == null)
			{
				throw new Exception("ClawMachineStation.gripClosure cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			gripClosure.Initialize(this);
			__nameNetworkVariable(gripClosure, "gripClosure");
			NetworkVariableFields.Add(gripClosure);
			if (stickInput == null)
			{
				throw new Exception("ClawMachineStation.stickInput cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			stickInput.Initialize(this);
			__nameNetworkVariable(stickInput, "stickInput");
			NetworkVariableFields.Add(stickInput);
			if (wonPrize == null)
			{
				throw new Exception("ClawMachineStation.wonPrize cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			wonPrize.Initialize(this);
			__nameNetworkVariable(wonPrize, "wonPrize");
			NetworkVariableFields.Add(wonPrize);
			if (slipped == null)
			{
				throw new Exception("ClawMachineStation.slipped cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			slipped.Initialize(this);
			__nameNetworkVariable(slipped, "slipped");
			NetworkVariableFields.Add(slipped);
			if (controlSession == null)
			{
				throw new Exception("ClawMachineStation.controlSession cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			controlSession.Initialize(this);
			__nameNetworkVariable(controlSession, "controlSession");
			NetworkVariableFields.Add(controlSession);
			if (paidCredit == null)
			{
				throw new Exception("ClawMachineStation.paidCredit cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			paidCredit.Initialize(this);
			__nameNetworkVariable(paidCredit, "paidCredit");
			NetworkVariableFields.Add(paidCredit);
			if (networkStockGeneration == null)
			{
				throw new Exception("ClawMachineStation.networkStockGeneration cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkStockGeneration.Initialize(this);
			__nameNetworkVariable(networkStockGeneration, "networkStockGeneration");
			NetworkVariableFields.Add(networkStockGeneration);
			if (prizePoses == null)
			{
				throw new Exception("ClawMachineStation.prizePoses cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			prizePoses.Initialize(this);
			__nameNetworkVariable(prizePoses, "prizePoses");
			NetworkVariableFields.Add(prizePoses);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(1970163487u, __rpc_handler_1970163487, "PlayPrizeImpactRpc", RpcInvokePermission.Server);
			__registerRpc(4052941103u, __rpc_handler_4052941103, "EnterRpc", RpcInvokePermission.Everyone);
			__registerRpc(1622487207u, __rpc_handler_1622487207, "ExitRpc", RpcInvokePermission.Everyone);
			__registerRpc(3328067591u, __rpc_handler_3328067591, "ControlsRpc", RpcInvokePermission.Everyone);
			__registerRpc(3980493374u, __rpc_handler_3980493374, "DropRpc", RpcInvokePermission.Everyone);
			__registerRpc(2010271988u, __rpc_handler_2010271988, "PlayControlSoundRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_1970163487(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				((ClawMachineStation)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((ClawMachineStation)target).PlayPrizeImpactRpc(value);
				((ClawMachineStation)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_4052941103(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				RpcParams ext = rpcParams.Ext;
				((ClawMachineStation)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((ClawMachineStation)target).EnterRpc(ext);
				((ClawMachineStation)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1622487207(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				RpcParams ext = rpcParams.Ext;
				((ClawMachineStation)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((ClawMachineStation)target).ExitRpc(ext);
				((ClawMachineStation)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3328067591(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector2 value);
				reader.ReadValueSafe(out Vector3 value2);
				reader.ReadValueSafe(out bool value3, default(FastBufferWriter.ForPrimitives));
				ByteUnpacker.ReadValueBitPacked(reader, out uint value4);
				ByteUnpacker.ReadValueBitPacked(reader, out uint value5);
				RpcParams ext = rpcParams.Ext;
				((ClawMachineStation)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((ClawMachineStation)target).ControlsRpc(value, value2, value3, value4, value5, ext);
				((ClawMachineStation)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3980493374(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				reader.ReadValueSafe(out bool value2, default(FastBufferWriter.ForPrimitives));
				ByteUnpacker.ReadValueBitPacked(reader, out uint value3);
				RpcParams ext = rpcParams.Ext;
				((ClawMachineStation)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((ClawMachineStation)target).DropRpc(value, value2, value3, ext);
				((ClawMachineStation)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2010271988(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out GameplaySfxEvent value, default(FastBufferWriter.ForEnums));
				ByteUnpacker.ReadValueBitPacked(reader, out ulong value2);
				((ClawMachineStation)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((ClawMachineStation)target).PlayControlSoundRpc(value, value2);
				((ClawMachineStation)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "ClawMachineStation";
		}
	}
}
