using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(140)]
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(PhysicsPlayerController), typeof(TwoHandGrabController))]
	public sealed class FirstPersonHandVisuals : NetworkBehaviour, IHandIkGoalSource
	{
		private sealed class ArmRig
		{
			public GameObject Hand;

			public GameObject Arm;

			public bool IsValid
			{
				get
				{
					if (Hand != null)
					{
						return Arm != null;
					}
					return false;
				}
			}
		}

		private struct HandGoal
		{
			public Vector3 Position;

			public Quaternion Rotation;

			public bool Valid;
		}

		private struct ReplicatedHandPose : INetworkSerializable
		{
			public Vector3 LeftHand;

			public Vector3 RightHand;

			public Vector3 LeftShoulder;

			public Vector3 RightShoulder;

			public byte HoldingFlags;

			public bool LeftHolding => (HoldingFlags & 1) != 0;

			public bool RightHolding => (HoldingFlags & 2) != 0;

			public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
			{
				SerializeHalf(serializer, ref LeftHand);
				SerializeHalf(serializer, ref RightHand);
				SerializeHalf(serializer, ref LeftShoulder);
				SerializeHalf(serializer, ref RightShoulder);
				serializer.SerializeValue(ref HoldingFlags);
			}

			private static void SerializeHalf<T>(BufferSerializer<T> serializer, ref Vector3 value) where T : IReaderWriter
			{
				ushort value2 = Mathf.FloatToHalf(value.x);
				ushort value3 = Mathf.FloatToHalf(value.y);
				ushort value4 = Mathf.FloatToHalf(value.z);
				serializer.SerializeValue(ref value2, default(FastBufferWriter.ForPrimitives));
				serializer.SerializeValue(ref value3, default(FastBufferWriter.ForPrimitives));
				serializer.SerializeValue(ref value4, default(FastBufferWriter.ForPrimitives));
				if (serializer.IsReader)
				{
					value = new Vector3(Mathf.HalfToFloat(value2), Mathf.HalfToFloat(value3), Mathf.HalfToFloat(value4));
				}
			}

			public bool IsFinite()
			{
				if (IsFiniteVector(LeftHand) && IsFiniteVector(RightHand) && IsFiniteVector(LeftShoulder))
				{
					return IsFiniteVector(RightShoulder);
				}
				return false;
			}
		}

		private const byte LeftHoldingFlag = 1;

		private const byte RightHoldingFlag = 2;

		private static readonly Color ReferenceArmColor = new Color(0.6f, 0.01f, 0.015f, 1f);

		private static readonly Color ReferenceArmEmission = new Color(0.025f, 0f, 0.001f, 1f);

		private readonly RaycastHit[] freeHandObstructionHits = new RaycastHit[16];

		[Header("Presentation")]
		[Tooltip("Optional material cloned for every player's left arm.")]
		[SerializeField]
		private Material leftMaterialTemplate;

		[Tooltip("Optional material cloned for every player's right arm.")]
		[SerializeField]
		private Material rightMaterialTemplate;

		[SerializeField]
		[Min(1f)]
		private float followSharpness = 25f;

		[SerializeField]
		[Min(0.01f)]
		private float freeHandDistance = 0.82f;

		[SerializeField]
		[Min(0f)]
		private float freeHandSeparation = 0.65f;

		[SerializeField]
		private float freeHandHeight = -0.67f;

		[SerializeField]
		[Min(0.02f)]
		private float armRadius = 0.052f;

		[SerializeField]
		[Min(0.04f)]
		private float handRadius = 0.105f;

		[SerializeField]
		[Min(0f)]
		private float shoulderSeparation = 1.05f;

		[SerializeField]
		private float shoulderHeight = -0.68f;

		[SerializeField]
		private float shoulderDistance = 0.1f;

		[Header("Free-hand world clearance")]
		[Tooltip("Idle hands retract before their volume intersects nearby world geometry. Held hands always remain exactly on their authored grip point.")]
		[SerializeField]
		[Min(0.01f)]
		private float freeHandCollisionRadius = 0.09f;

		[SerializeField]
		[Min(0f)]
		private float freeHandSurfacePadding = 0.025f;

		[SerializeField]
		private LayerMask freeHandObstructionLayers = -1;

		[Header("Remote pose replication")]
		[SerializeField]
		[Range(10f, 60f)]
		private float poseSendRate = 30f;

		private const int FreeHandTailPackets = 3;

		private const float FreeHandKeepaliveSeconds = 1f;

		private const float RoyaleHeldPoseRateScale = 0.5f;

		[SerializeField]
		[Min(1f)]
		private float remoteFollowSharpness = 20f;

		[SerializeField]
		[Min(1f)]
		private float maximumReplicatedPoseDistance = 8f;

		private PhysicsPlayerController player;

		private TwoHandGrabController hands;

		private GameObject visualRoot;

		private ArmRig leftRig;

		private ArmRig rightRig;

		private Material leftMaterial;

		private Material rightMaterial;

		private ReplicatedHandPose remotePose;

		private float nextPoseSendTime;

		private int freeHandPacketsSent = 3;

		private float lastPoseSentAt = float.NegativeInfinity;

		private readonly List<ulong> poseRelayTargets = new List<ulong>(8);

		private uint ownerPoseSequence;

		private uint lastServerPoseSequence;

		private uint lastRemotePoseSequence;

		private bool hasRemotePose;

		private bool remotePoseApplied;

		private bool usesCharacterRig;

		private HandGoal leftGoal;

		private HandGoal rightGoal;

		private int solvedGoalFrame = -1;

		public bool VisualsReady
		{
			get
			{
				if (leftRig != null && leftRig.IsValid && rightRig != null)
				{
					return rightRig.IsValid;
				}
				return false;
			}
		}

		private void Awake()
		{
			player = GetComponent<PhysicsPlayerController>();
			hands = GetComponent<TwoHandGrabController>();
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			ProceduralCrewLocomotion component = GetComponent<ProceduralCrewLocomotion>();
			usesCharacterRig = component != null && component.enabled;
			EnsureVisuals();
		}

		public override void OnNetworkDespawn()
		{
			DestroyVisuals();
			hasRemotePose = false;
			remotePoseApplied = false;
			base.OnNetworkDespawn();
		}

		public override void OnDestroy()
		{
			DestroyVisuals();
			base.OnDestroy();
		}

		private void LateUpdate()
		{
			if (!base.IsSpawned || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
			{
				return;
			}
			EnsureVisuals();
			if (usesCharacterRig)
			{
				if (base.IsOwner)
				{
					UpdateOwnerPose();
				}
				SolveHandGoals();
			}
			else
			{
				if (!VisualsReady)
				{
					return;
				}
				visualRoot.SetActive(!base.IsOwner || (player != null && player.ViewCamera != null && player.ViewCamera.enabled));
				if (visualRoot.activeSelf)
				{
					if (base.IsOwner)
					{
						UpdateOwnerPose();
					}
					else
					{
						UpdateRemotePose();
					}
				}
			}
		}

		private void EnsureVisuals()
		{
			if (!usesCharacterRig && !VisualsReady && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
			{
				DestroyVisuals();
				leftMaterial = CreateMaterial(leftMaterialTemplate, ReferenceArmColor);
				rightMaterial = CreateMaterial(rightMaterialTemplate, ReferenceArmColor);
				if (!(leftMaterial == null) && !(rightMaterial == null))
				{
					visualRoot = new GameObject(base.IsOwner ? "Local Gameplay Arms" : "Remote Gameplay Arms");
					visualRoot.transform.SetParent(base.transform, worldPositionStays: false);
					visualRoot.layer = base.gameObject.layer;
					leftRig = CreateArmRig("Left", leftMaterial);
					rightRig = CreateArmRig("Right", rightMaterial);
					SnapToFreePose(HandSide.Left, leftRig);
					SnapToFreePose(HandSide.Right, rightRig);
				}
			}
		}

		private void UpdateOwnerPose()
		{
			if (player == null || player.ViewCamera == null || hands == null)
			{
				return;
			}
			UpdateOwnerHand(HandSide.Left, leftRig, out var target, out var shoulder, out var holding);
			UpdateOwnerHand(HandSide.Right, rightRig, out var target2, out var shoulder2, out var holding2);
			if (!(Time.unscaledTime < nextPoseSendTime))
			{
				float num = Mathf.Max(1f, poseSendRate) * (RoyaleNetworkDiet.Active ? 0.5f : 1f);
				nextPoseSendTime = Time.unscaledTime + 1f / num;
				if (ShouldSendPose(!usesCharacterRig | holding | holding2, ref freeHandPacketsSent, Time.unscaledTime - lastPoseSentAt))
				{
					lastPoseSentAt = Time.unscaledTime;
					SubmitHandPoseServerRpc(new ReplicatedHandPose
					{
						LeftHand = base.transform.InverseTransformPoint(target),
						RightHand = base.transform.InverseTransformPoint(target2),
						LeftShoulder = base.transform.InverseTransformPoint(shoulder),
						RightShoulder = base.transform.InverseTransformPoint(shoulder2),
						HoldingFlags = (byte)((holding ? 1 : 0) | (holding2 ? 2 : 0))
					}, ++ownerPoseSequence);
				}
			}
		}

		internal static bool ShouldSendPose(bool streamed, ref int freeHandPacketsSent, float secondsSinceLastSend)
		{
			if (streamed)
			{
				freeHandPacketsSent = 0;
				return true;
			}
			if (freeHandPacketsSent < 3)
			{
				freeHandPacketsSent++;
				return true;
			}
			return secondsSinceLastSend >= 1f;
		}

		private Vector3 RemotePoint(Vector3 rootRelative)
		{
			return base.transform.TransformPoint(rootRelative);
		}

		private void UpdateOwnerHand(HandSide side, ArmRig rig, out Vector3 target, out Vector3 shoulder, out bool holding)
		{
			target = GetFreePose(side);
			holding = false;
			if (hands.TryGetVisualTarget(side, out var worldPoint, out var holding2) & holding2)
			{
				target = worldPoint;
				holding = true;
			}
			else
			{
				target = RetractFreeHandTarget(target);
			}
			float t = (holding ? 1f : GetExponentialBlend(followSharpness));
			shoulder = GetShoulderPose(side);
			if (rig != null)
			{
				Vector3 hand = Vector3.Lerp(rig.Hand.transform.position, target, t);
				PoseRig(rig, shoulder, hand, holding);
			}
		}

		private void UpdateRemotePose()
		{
			if (!hasRemotePose)
			{
				SnapToFreePose(HandSide.Left, leftRig);
				SnapToFreePose(HandSide.Right, rightRig);
				return;
			}
			float blend = ((!remotePoseApplied) ? 1f : GetExponentialBlend(remoteFollowSharpness));
			UpdateRemoteHand(HandSide.Left, leftRig, RemotePoint(remotePose.LeftHand), RemotePoint(remotePose.LeftShoulder), remotePose.LeftHolding, blend);
			UpdateRemoteHand(HandSide.Right, rightRig, RemotePoint(remotePose.RightHand), RemotePoint(remotePose.RightShoulder), remotePose.RightHolding, blend);
			remotePoseApplied = true;
		}

		private void UpdateRemoteHand(HandSide side, ArmRig rig, Vector3 handTarget, Vector3 shoulderTarget, bool holding, float blend)
		{
			Vector3 worldPoint = default;
			bool holding2 = default;
			if ((holding && hands != null && hands.TryGetVisualTarget(side, out worldPoint, out holding2)) & holding2)
			{
				handTarget = worldPoint;
				blend = 1f;
			}
			Vector3 hand = Vector3.Lerp(rig.Hand.transform.position, handTarget, blend);
			Vector3 shoulder = Vector3.Lerp(GetCurrentShoulder(rig), shoulderTarget, blend);
			PoseRig(rig, shoulder, hand, holding);
		}

		public bool TryGetHandIkGoal(HandSide hand, out Pose goal)
		{
			if (!base.IsSpawned)
			{
				goal = Pose.identity;
				return false;
			}
			SolveHandGoals();
			HandGoal handGoal = ((hand == HandSide.Left) ? leftGoal : rightGoal);
			if (!handGoal.Valid)
			{
				goal = Pose.identity;
				return false;
			}
			goal = new Pose(handGoal.Position, handGoal.Rotation);
			return true;
		}

		private void SolveHandGoals()
		{
			int frameCount = Time.frameCount;
			if (solvedGoalFrame != frameCount)
			{
				solvedGoalFrame = frameCount;
				SolveHandGoal(HandSide.Left, ref leftGoal);
				SolveHandGoal(HandSide.Right, ref rightGoal);
			}
		}

		private void SolveHandGoal(HandSide side, ref HandGoal goal)
		{
			Vector3 target;
			bool exact;
			if (ClawMachineStation.TryGetHandGoal(player, side, out var pose))
			{
				goal.Position = pose.position;
				goal.Rotation = pose.rotation;
				goal.Valid = true;
			}
			else if (!TryResolveHandTarget(side, out target, out exact))
			{
				goal.Valid = false;
			}
			else
			{
				goal.Position = ((exact || !goal.Valid) ? target : Vector3.Lerp(goal.Position, target, GetExponentialBlend(remoteFollowSharpness)));
				goal.Rotation = (TryResolveShoulderAnchor(side, out var anchor) ? GetHandRotation(anchor, goal.Position) : base.transform.rotation);
				goal.Valid = true;
			}
		}

		private bool TryResolveHandTarget(HandSide side, out Vector3 target, out bool exact)
		{
			Vector3 worldPoint = default;
			bool holding = default;
			if ((hands != null && hands.TryGetVisualTarget(side, out worldPoint, out holding)) & holding)
			{
				target = worldPoint;
				exact = true;
				return true;
			}
			if (!base.IsOwner && hasRemotePose && ((side == HandSide.Left) ? remotePose.LeftHolding : remotePose.RightHolding))
			{
				target = RemotePoint((side == HandSide.Left) ? remotePose.LeftHand : remotePose.RightHand);
				exact = false;
				return true;
			}
			target = Vector3.zero;
			exact = false;
			return false;
		}

		private bool TryResolveShoulderAnchor(HandSide side, out Vector3 anchor)
		{
			if (base.IsOwner)
			{
				if (player != null && player.ViewCamera != null)
				{
					anchor = GetShoulderPose(side);
					return true;
				}
			}
			else if (hasRemotePose)
			{
				anchor = RemotePoint((side == HandSide.Left) ? remotePose.LeftShoulder : remotePose.RightShoulder);
				return true;
			}
			anchor = Vector3.zero;
			return false;
		}

		[ServerRpc(Delivery = RpcDelivery.Unreliable)]
		private void SubmitHandPoseServerRpc(ReplicatedHandPose pose, uint sequence)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				if (base.OwnerClientId != networkManager.LocalClientId)
				{
					if (networkManager.LogLevel <= LogLevel.Normal)
					{
						Debug.LogError("Only the owner can invoke a ServerRpc that requires ownership!");
					}
					return;
				}
				ServerRpcParams serverRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendServerRpc(3573969800u, serverRpcParams, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in pose, default(FastBufferWriter.ForNetworkSerializable));
				BytePacker.WriteValueBitPacked(bufferWriter, sequence);
				__endSendServerRpc(ref bufferWriter, 3573969800u, serverRpcParams, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute || (!networkManager.IsServer && !networkManager.IsHost))
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			if (!IsNewerSequence(sequence, lastServerPoseSequence) || !pose.IsFinite() || !IsPoseWithinDistance(pose, Vector3.zero, maximumReplicatedPoseDistance))
			{
				return;
			}
			lastServerPoseSequence = sequence;
			if (!RoyaleNetworkDiet.Active)
			{
				ReplicateHandPoseClientRpc(pose, sequence);
				return;
			}
			RoyaleNetworkDiet.CollectClientsInRange(base.NetworkManager, base.OwnerClientId, base.transform.position, 40f, poseRelayTargets);
			if (poseRelayTargets.Count != 0)
			{
				ReplicateHandPoseClientRpc(pose, sequence, new ClientRpcParams
				{
					Send = new ClientRpcSendParams
					{
						TargetClientIds = poseRelayTargets
					}
				});
			}
		}

		[ClientRpc(Delivery = RpcDelivery.Unreliable)]
		private void ReplicateHandPoseClientRpc(ReplicatedHandPose pose, uint sequence, ClientRpcParams clientRpcParams = default(ClientRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendClientRpc(3434289111u, clientRpcParams, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in pose, default(FastBufferWriter.ForNetworkSerializable));
				BytePacker.WriteValueBitPacked(bufferWriter, sequence);
				__endSendClientRpc(ref bufferWriter, 3434289111u, clientRpcParams, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (!base.IsOwner && IsNewerSequence(sequence, lastRemotePoseSequence) && pose.IsFinite())
				{
					lastRemotePoseSequence = sequence;
					remotePose = pose;
					hasRemotePose = true;
				}
			}
		}

		private Vector3 GetFreePose(HandSide side)
		{
			Transform transform = player.ViewCamera.transform;
			float num = ((side == HandSide.Left) ? (-1f) : 1f);
			return transform.position + transform.rotation * new Vector3(num * freeHandSeparation, freeHandHeight, freeHandDistance);
		}

		private Vector3 GetShoulderPose(HandSide side)
		{
			Transform transform = player.ViewCamera.transform;
			float num = ((side == HandSide.Left) ? (-1f) : 1f);
			return transform.position + transform.rotation * new Vector3(num * shoulderSeparation, shoulderHeight, shoulderDistance);
		}

		private void SnapToFreePose(HandSide side, ArmRig rig)
		{
			if (rig != null && rig.IsValid && !(player == null) && !(player.ViewCamera == null))
			{
				PoseRig(rig, GetShoulderPose(side), GetFreePose(side), holding: false);
			}
		}

		private void PoseRig(ArmRig rig, Vector3 shoulder, Vector3 hand, bool holding)
		{
			PoseArm(rig.Arm, shoulder, hand, armRadius);
			rig.Hand.transform.SetPositionAndRotation(hand, GetHandRotation(shoulder, hand));
			float num = handRadius * 2f * (holding ? 1.06f : 1f);
			rig.Hand.transform.localScale = Vector3.one * num;
		}

		private Quaternion GetHandRotation(Vector3 shoulder, Vector3 hand)
		{
			Vector3 vector = hand - shoulder;
			return Quaternion.LookRotation((vector.sqrMagnitude > 0.0001f) ? vector.normalized : base.transform.forward, (player != null && player.ViewCamera != null) ? player.ViewCamera.transform.up : base.transform.up);
		}

		private ArmRig CreateArmRig(string sideName, Material material)
		{
			return new ArmRig
			{
				Arm = CreateMeshPiece(sideName + " Arm", PrimitiveType.Cylinder, material),
				Hand = CreateMeshPiece(sideName + " Hand", PrimitiveType.Sphere, material)
			};
		}

		private GameObject CreateMeshPiece(string pieceName, PrimitiveType primitive, Material material)
		{
			GameObject obj = GameObject.CreatePrimitive(primitive);
			obj.name = pieceName;
			obj.transform.SetParent(visualRoot.transform, worldPositionStays: false);
			obj.layer = base.gameObject.layer;
			Collider component = obj.GetComponent<Collider>();
			if (component != null)
			{
				Object.Destroy(component);
			}
			Renderer component2 = obj.GetComponent<Renderer>();
			component2.sharedMaterial = material;
			component2.shadowCastingMode = ((!base.IsOwner) ? ShadowCastingMode.On : ShadowCastingMode.Off);
			component2.receiveShadows = true;
			component2.enabled = true;
			return obj;
		}

		private Vector3 RetractFreeHandTarget(Vector3 desiredTarget)
		{
			if (!base.IsOwner || player == null || player.ViewCamera == null)
			{
				return desiredTarget;
			}
			Vector3 position = player.ViewCamera.transform.position;
			Vector3 vector = desiredTarget - position;
			float magnitude = vector.magnitude;
			if (magnitude < 0.001f)
			{
				return desiredTarget;
			}
			int num = Physics.SphereCastNonAlloc(position, freeHandCollisionRadius, vector / magnitude, freeHandObstructionHits, magnitude, freeHandObstructionLayers, QueryTriggerInteraction.Ignore);
			if (num >= freeHandObstructionHits.Length)
			{
				return position;
			}
			float num2 = float.PositiveInfinity;
			for (int i = 0; i < num; i++)
			{
				Transform transform = freeHandObstructionHits[i].transform;
				if (!(transform == null) && !(transform == base.transform) && !transform.IsChildOf(base.transform))
				{
					num2 = Mathf.Min(num2, freeHandObstructionHits[i].distance);
				}
			}
			if (!float.IsPositiveInfinity(num2))
			{
				return ClampFreeHandTarget(position, desiredTarget, num2, freeHandSurfacePadding);
			}
			return desiredTarget;
		}

		private static Vector3 ClampFreeHandTarget(Vector3 origin, Vector3 desiredTarget, float hitDistance, float padding)
		{
			Vector3 vector = desiredTarget - origin;
			float magnitude = vector.magnitude;
			if (magnitude < 0.0001f)
			{
				return origin;
			}
			float b = Mathf.Max(0f, hitDistance - Mathf.Max(0f, padding));
			return origin + vector / magnitude * Mathf.Min(magnitude, b);
		}

		private static void PoseArm(GameObject piece, Vector3 start, Vector3 end, float radius)
		{
			Vector3 vector = end - start;
			float num = Mathf.Max(radius * 2.1f, vector.magnitude);
			piece.transform.position = (start + end) * 0.5f;
			piece.transform.rotation = ((vector.sqrMagnitude > 0.0001f) ? Quaternion.FromToRotation(Vector3.up, vector.normalized) : Quaternion.identity);
			piece.transform.localScale = new Vector3(radius * 2f, num * 0.5f, radius * 2f);
		}

		private static Vector3 GetCurrentShoulder(ArmRig rig)
		{
			Vector3 up = rig.Arm.transform.up;
			float y = rig.Arm.transform.lossyScale.y;
			return rig.Arm.transform.position - up * y;
		}

		private static Material CreateMaterial(Material template, Color fallbackColor)
		{
			if (template != null)
			{
				Material material = new Material(template)
				{
					name = template.name + " (Reference Red Arms)"
				};
				if (material.HasProperty("_BaseColor"))
				{
					material.SetColor("_BaseColor", fallbackColor);
				}
				else if (material.HasProperty("_Color"))
				{
					material.color = fallbackColor;
				}
				if (material.HasProperty("_EmissionColor"))
				{
					material.SetColor("_EmissionColor", ReferenceArmEmission);
					material.EnableKeyword("_EMISSION");
				}
				if (material.HasProperty("_Metallic"))
				{
					material.SetFloat("_Metallic", 0f);
				}
				if (material.HasProperty("_Smoothness"))
				{
					material.SetFloat("_Smoothness", 0.24f);
				}
				return material;
			}
			Shader shader = Shader.Find("Universal Render Pipeline/Lit");
			if (shader == null)
			{
				shader = Shader.Find("Universal Render Pipeline/Unlit");
			}
			if (shader == null)
			{
				shader = Shader.Find("Unlit/Color");
			}
			if (shader == null)
			{
				return null;
			}
			Material material2 = new Material(shader)
			{
				color = fallbackColor
			};
			if (material2.HasProperty("_BaseColor"))
			{
				material2.SetColor("_BaseColor", fallbackColor);
			}
			if (material2.HasProperty("_EmissionColor"))
			{
				material2.SetColor("_EmissionColor", ReferenceArmEmission);
				material2.EnableKeyword("_EMISSION");
			}
			if (material2.HasProperty("_Metallic"))
			{
				material2.SetFloat("_Metallic", 0f);
			}
			if (material2.HasProperty("_Smoothness"))
			{
				material2.SetFloat("_Smoothness", 0.24f);
			}
			return material2;
		}

		private float GetExponentialBlend(float sharpness)
		{
			return 1f - Mathf.Exp((0f - sharpness) * Time.unscaledDeltaTime);
		}

		private static bool IsPoseWithinDistance(ReplicatedHandPose pose, Vector3 origin, float maximumDistance)
		{
			float num = maximumDistance * maximumDistance;
			if ((pose.LeftHand - origin).sqrMagnitude <= num && (pose.RightHand - origin).sqrMagnitude <= num && (pose.LeftShoulder - origin).sqrMagnitude <= num)
			{
				return (pose.RightShoulder - origin).sqrMagnitude <= num;
			}
			return false;
		}

		private static bool IsFiniteVector(Vector3 value)
		{
			if (IsFinite(value.x) && IsFinite(value.y))
			{
				return IsFinite(value.z);
			}
			return false;
		}

		private static bool IsFinite(float value)
		{
			if (!float.IsNaN(value))
			{
				return !float.IsInfinity(value);
			}
			return false;
		}

		private static bool IsNewerSequence(uint incoming, uint previous)
		{
			return (int)(incoming - previous) > 0;
		}

		private void DestroyVisuals()
		{
			if (visualRoot != null)
			{
				Object.Destroy(visualRoot);
			}
			if (leftMaterial != null)
			{
				Object.Destroy(leftMaterial);
			}
			if (rightMaterial != null)
			{
				Object.Destroy(rightMaterial);
			}
			visualRoot = null;
			leftRig = null;
			rightRig = null;
			leftMaterial = null;
			rightMaterial = null;
		}

		protected override void __initializeVariables()
		{
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(3573969800u, __rpc_handler_3573969800, "SubmitHandPoseServerRpc", RpcInvokePermission.Owner);
			__registerRpc(3434289111u, __rpc_handler_3434289111, "ReplicateHandPoseClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_3573969800(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				return;
			}
			if (rpcParams.Server.Receive.SenderClientId != target.OwnerClientId)
			{
				if (networkManager.LogLevel <= LogLevel.Normal)
				{
					Debug.LogError("Only the owner can invoke a ServerRpc that requires ownership!");
				}
			}
			else
			{
				reader.ReadValueSafe(out ReplicatedHandPose value, default(FastBufferWriter.ForNetworkSerializable));
				ByteUnpacker.ReadValueBitPacked(reader, out uint value2);
				((FirstPersonHandVisuals)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((FirstPersonHandVisuals)target).SubmitHandPoseServerRpc(value, value2);
				((FirstPersonHandVisuals)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3434289111(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out ReplicatedHandPose value, default(FastBufferWriter.ForNetworkSerializable));
				ByteUnpacker.ReadValueBitPacked(reader, out uint value2);
				ClientRpcParams client = rpcParams.Client;
				((FirstPersonHandVisuals)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((FirstPersonHandVisuals)target).ReplicateHandPoseClientRpc(value, value2, client);
				((FirstPersonHandVisuals)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "FirstPersonHandVisuals";
		}
	}
}
