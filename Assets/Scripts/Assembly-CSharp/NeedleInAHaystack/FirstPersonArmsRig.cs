using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(130)]
	[DisallowMultipleComponent]
	public sealed class FirstPersonArmsRig : MonoBehaviour
	{
		private struct ArmChain
		{
			public Transform Upper;

			public Transform Lower;

			public Transform Hand;

			public float UpperLength;

			public float LowerLength;

			public Quaternion UpperOffset;

			public Quaternion LowerOffset;

			public Quaternion HandOffset;
			public Vector3 HandScale;

			public bool Valid;
		}

		private struct HandMotion
		{
			public bool WheelbarrowReachLocked;

			public Vector3 LocalPosition;

			public Vector3 LocalVelocity;

			public Vector3 LastGoalLocal;

			public Quaternion LocalTilt;

			public Quaternion GripLockLocal;

			public Quaternion GripObjectRotationSmoothed;

			public bool GripLocked;

			public float GrabBlend;

			public float PointBlend;

			public float FoldClearance;

			public float WrapBlend;

			public Vector3 WrapHintLocal;

			public bool WrapLatched;

			public Transform WrapLatchObject;

			public Vector3 WrapLatchPoint;

			public Vector3 WrapLatchNormal;

			public float WrapNextProbeAt;

			public int WrapMissCount;

			public float Seed;

			public float SwayScale;

			public float GaitPhase;

			public bool Primed;
		}

		[Header("References")]
		[Tooltip("Authored transform under the first-person camera the arms hang from. Move or rotate it in the prefab to place the arms.")]
		[SerializeField]
		private Transform anchor;

		[Header("Pose")]
		[Tooltip("Where the midpoint between the two shoulders sits relative to the anchor. Keep z negative so the shoulders and the open sleeve ends stay behind the camera; only forearms and mitts belong in frame.")]
		[SerializeField]
		private Vector3 chestSeat = new Vector3(0f, -0.3f, -0.24f);

		[Tooltip("Resting mitt position relative to the anchor; x mirrors per hand. Keep z well positive so the arms reach out horizontally instead of climbing the frame, and inside reach or the elbows lock straight.")]
		[SerializeField]
		private Vector3 handRest = new Vector3(0.7f, -0.34f, 0.4f);

		[Tooltip("Rest-pose roll around the forearm so the mitts ride thumbs-up; blends out while gripping.")]
		[SerializeField]
		[Range(0f, 120f)]
		private float thumbsUpRollDegrees = 90f;

		[Tooltip("Resting mitt tilt in view space as pitch/yaw/roll degrees; yaw and roll mirror per hand.")]
		[SerializeField]
		private Vector3 mittTilt = new Vector3(18f, -8f, 10f);

		[Tooltip("Uniform scale of the whole viewmodel; shrinks the mitts without touching the third-person character.")]
		[SerializeField]
		[Range(0.4f, 1.5f)]
		private float viewmodelScale = 1.28f;

		[Header("Motion")]
		[Tooltip("Gait cycles per second at full speed; the walk bob follows this rhythm.")]
		[SerializeField]
		[Min(0.1f)]
		private float stepFrequency = 1.7f;

		[SerializeField]
		[Min(0f)]
		private float bobAmplitude = 0.024f;

		[Tooltip("How hard camera turns shove the mitts off center before they swing back.")]
		[SerializeField]
		[Min(0f)]
		private float swayAmount = 0.05f;

		[Tooltip("Hand spring frequency in Hz; lower is lazier, higher is snappier.")]
		[SerializeField]
		[Range(1f, 12f)]
		private float springFrequency = 4.5f;

		[Tooltip("1 settles dead; below 1 overshoots a little, which reads as loose muscle instead of a servo.")]
		[SerializeField]
		[Range(0.4f, 1.2f)]
		private float springDamping = 0.85f;

		[Tooltip("Radius of the slow idle drift each mitt wanders through on its own seed.")]
		[SerializeField]
		[Min(0f)]
		private float wanderAmount = 0.012f;

		[SerializeField]
		[Min(0.01f)]
		private float wanderSpeed = 0.35f;

		[SerializeField]
		[Min(0f)]
		private float breathAmount = 0.0075f;

		[Tooltip("Breaths per second.")]
		[SerializeField]
		[Min(0.01f)]
		private float breathRate = 0.24f;

		[Tooltip("How far the mitts bank into a fast camera turn, in degrees.")]
		[SerializeField]
		[Min(0f)]
		private float turnBankDegrees = 7f;

		[Tooltip("Downward mitt velocity kick per metre-per-second of landing speed.")]
		[SerializeField]
		[Min(0f)]
		private float landResponse = 0.05f;

		[Header("Reach")]
		[Tooltip("How far past its rest length an arm may stretch so the mitt lands on a grip.")]
		[SerializeField]
		[Min(1f)]
		private float maxStretch = 6f;

		[Tooltip("Radius of the quick tremble layered onto a held point, per playtest: an outstretched pointing arm should visibly jiggle, not hover like a laser. Scaled by player motion - near still while idle, strong while moving or whipping the camera.")]
		[SerializeField]
		[Min(0f)]
		private float pointJiggleAmount = 0.022f;

		private NetworkObject networkObject;

		private PhysicsPlayerController player;

		private ProceduralCrewLocomotion locomotion;

		private TwoHandGrabController hands;

		private HandheldItemController handheldItems;

		private Transform viewmodelMount;

		private int viewmodelLayer = -1;

		private bool viewmodelHiddenExternally;

		private SkinnedMeshRenderer viewmodelRenderer;

		private SkinnedMeshRenderer viewmodelSourceRenderer;

		private ArmChain leftArm;

		private ArmChain rightArm;

		private HandMotion leftHand;

		private HandMotion rightHand;

		private float nextBuildAttemptTime;

		private float gaitPhase;

		private float gaitLevel;

		private Vector3 swayOffset;

		private Vector3 swayVelocity;

		private Transform heldItemPoseRoot;

		private Transform heldItemFeelRoot;

		private HeldItemFeelPresentation heldItemFeelPresentation;

		private float heldItemVerticalOffset;

		private float heldItemVerticalVelocity;

		private float heldVerticalLag;

		private int heldPresentationToken;

		private bool reducedMotionWasActive;

		private bool readingGuide;

		private bool suppressNextEquipCue;

		private float suppressNextEquipUntil;

		private float yawRateSmoothed;

		private float pitchRateSmoothed;

		private float previousYaw;

		private float previousPitch;

		private float fallSpeed;

		private bool wasGrounded;

		private bool motionPrimed;

		private float pointMotionSmoothed;

		private readonly List<Transform> viewmodelPieces = new List<Transform>();

		private Vector3 viewmodelBodyRestPosition;

		private Quaternion viewmodelBodyRestRotation = Quaternion.identity;

		private static readonly RaycastHit[] EngagedGoalHits = new RaycastHit[16];

		public float ViewmodelScale => viewmodelScale;

		public float ActionBlend(bool left) => left ? Mathf.Max(leftHand.PointBlend,leftHand.GrabBlend) : Mathf.Max(rightHand.PointBlend,rightHand.GrabBlend);
        internal Transform LassoMount => viewmodelMount;
        internal Transform LassoWrist(bool left) => left ? leftArm.Hand : rightArm.Hand;
        public Renderer ViewmodelRenderer => viewmodelRenderer;

		internal bool IsReadingGuide
		{
			get
			{
				if (base.isActiveAndEnabled)
				{
					return readingGuide;
				}
				return false;
			}
		}

		public void SetViewmodelHidden(bool hidden)
		{
			viewmodelHiddenExternally = hidden;
			if (viewmodelMount != null)
			{
				viewmodelMount.gameObject.SetActive(!hidden);
			}
		}

		public bool TryGetHeldItemPoseRoot(out Transform poseRoot)
		{
			poseRoot = null;
			if (!Application.isPlaying || !base.isActiveAndEnabled || anchor == null || player == null || player.ViewCamera == null || !player.ViewCamera.enabled || player.IsRagdollActive || networkObject == null || !networkObject.IsSpawned || !networkObject.IsOwner)
			{
				return false;
			}
			EnsureHeldItemPresentationRoots(player.ViewCamera.transform);
			poseRoot = heldItemFeelRoot;
			return poseRoot != null;
		}

		private void EnsureHeldItemPresentationRoots(Transform camera)
		{
			if (!(camera == null))
			{
				if (heldItemPoseRoot == null)
				{
					GameObject gameObject = new GameObject("First Person Held Item Pose")
					{
						hideFlags = HideFlags.DontSave
					};
					heldItemPoseRoot = gameObject.transform;
					heldItemPoseRoot.SetParent(camera, worldPositionStays: false);
				}
				else if (heldItemPoseRoot.parent != camera)
				{
					heldItemFeelPresentation?.RestoreNeutral();
					heldItemPoseRoot.localPosition = Vector3.zero;
					heldItemPoseRoot.localRotation = Quaternion.identity;
					heldItemPoseRoot.localScale = Vector3.one;
					heldItemPoseRoot.SetParent(camera, worldPositionStays: false);
					heldPresentationToken = 0;
				}
				if (heldItemFeelRoot == null)
				{
					GameObject gameObject2 = new GameObject("First Person Feel Visual Offset")
					{
						hideFlags = HideFlags.DontSave
					};
					heldItemFeelRoot = gameObject2.transform;
					heldItemFeelRoot.SetParent(heldItemPoseRoot, worldPositionStays: false);
					heldPresentationToken = 0;
				}
				else if (heldItemFeelRoot.parent != heldItemPoseRoot)
				{
					heldItemFeelPresentation?.RestoreNeutral();
					heldItemFeelRoot.localPosition = Vector3.zero;
					heldItemFeelRoot.localRotation = Quaternion.identity;
					heldItemFeelRoot.localScale = Vector3.one;
					heldItemFeelRoot.SetParent(heldItemPoseRoot, worldPositionStays: false);
					heldPresentationToken = 0;
				}
				heldItemFeelPresentation = heldItemFeelRoot.GetComponent<HeldItemFeelPresentation>();
				if (heldItemFeelPresentation == null)
				{
					heldItemFeelPresentation = heldItemFeelRoot.gameObject.AddComponent<HeldItemFeelPresentation>();
				}
				heldItemFeelPresentation.Configure();
			}
		}

		private void Awake()
		{
			networkObject = GetComponentInParent<NetworkObject>();
			player = GetComponentInParent<PhysicsPlayerController>();
			locomotion = GetComponentInParent<ProceduralCrewLocomotion>();
			hands = GetComponentInParent<TwoHandGrabController>();
			handheldItems = GetComponentInParent<HandheldItemController>();
			leftHand = NewHandMotion(12.9f, 0.92f, 0f);
			rightHand = NewHandMotion(47.3f, 1.08f, 2.4f);
		}

		private void OnDisable()
		{
			ResetHeldItemPoseRoot();
		}

		private static HandMotion NewHandMotion(float seed, float swayScale, float gaitPhase)
		{
			return new HandMotion
			{
				Seed = seed,
				SwayScale = swayScale,
				GaitPhase = gaitPhase,
				LocalTilt = Quaternion.identity,
				FoldClearance = 1f
			};
		}

		private void LateUpdate()
		{
			if (!(networkObject != null) || !networkObject.IsSpawned || !networkObject.IsOwner || !(player != null) || !(player.ViewCamera != null) || !player.ViewCamera.enabled || !(anchor != null) || player.IsRagdollActive || player.IsOnRescueRope)
			{
				motionPrimed = false;
				ResetHeldItemPoseRoot();
				if (viewmodelRenderer != null && viewmodelRenderer.enabled)
				{
					viewmodelRenderer.enabled = false;
				}
				return;
			}
			if (viewmodelRenderer == null)
			{
				if (Time.unscaledTime < nextBuildAttemptTime)
				{
					return;
				}
				nextBuildAttemptTime = Time.unscaledTime + 1f;
				BuildViewmodel();
				if (viewmodelRenderer == null)
				{
					return;
				}
			}
			if (!viewmodelRenderer.enabled)
			{
				viewmodelRenderer.enabled = true;
			}
			if (viewmodelSourceRenderer != null && viewmodelRenderer.sharedMesh == viewmodelSourceRenderer.sharedMesh && viewmodelRenderer.sharedMaterial != viewmodelSourceRenderer.sharedMaterial)
			{
				viewmodelRenderer.sharedMaterials = viewmodelSourceRenderer.sharedMaterials;
			}
			ApplyViewmodelDepth();
			if (viewmodelMount != null)
			{
				HayHeldPresentationProfile rescueRope = HayHeldPresentationProfiles.RescueRope;
				Quaternion quaternion = (player.IsOnRescueRope ? Quaternion.Euler(rescueRope.OwnerBodyEuler) : Quaternion.identity);
				viewmodelMount.localPosition = quaternion * viewmodelBodyRestPosition + (player.IsOnRescueRope ? rescueRope.OwnerBodyPosition : Vector3.zero);
				viewmodelMount.localRotation = quaternion * viewmodelBodyRestRotation;
			}
			Drive();
            if (RecoveryStreamerShrink.ActiveZoom > 1f && leftArm.Hand && rightArm.Hand)
            {
                var camera = player.ViewCamera;
                float depth = (camera.WorldToViewportPoint(leftArm.Hand.position).z
                    + camera.WorldToViewportPoint(rightArm.Hand.position).z) * .5f;
                viewmodelMount.position += camera.transform.forward * Mathf.Max(0f, depth) * (RecoveryStreamerShrink.ActiveZoom - 1f);
            }
            if (viewmodelRenderer.sharedMesh.GetBlendShapeIndex("Bee sting") == 0)
            {
                float swelling = viewmodelRenderer.GetBlendShapeWeight(0) * .01f;
                if (swelling > 0f)
                {
                    FrameSwollenHand(leftArm.Hand, -.045f, swelling*(1f-ActionBlend(true)));
                    FrameSwollenHand(rightArm.Hand, 1.045f, swelling*(1f-ActionBlend(false)));
                }
            }
		}

		private void FrameSwollenHand(Transform hand, float screenX, float swelling)
        {
            var camera = player.ViewCamera;
            float depth = Mathf.Max(camera.nearClipPlane * 3f, camera.WorldToViewportPoint(hand.position).z * 2.7f);
            var seat = camera.ViewportToWorldPoint(new Vector3(screenX, .10f, depth));
            hand.position = Vector3.Lerp(hand.position, seat, swelling);
        }
private bool IsCarryingSomething()
		{
			if (handheldItems != null && (handheldItems.HasAnyHeldItem || handheldItems.HasPresentedHandItem(HandSide.Left) || handheldItems.HasPresentedHandItem(HandSide.Right)))
			{
				return true;
			}
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if (activeLocalDirector != null && player != null && activeLocalDirector.HasEquippedInventoryItem(player.OwnerClientId))
			{
				return true;
			}
			if (hands == null)
			{
				return false;
			}
			if (hands.TryGetVisualTarget(HandSide.Left, out var worldPoint, out var holding) & holding)
			{
				return true;
			}
			bool holding2;
			return hands.TryGetVisualTarget(HandSide.Right, out worldPoint, out holding2) & holding2;
		}

		private int ResolveHeldPresentationToken()
		{
			int num = 17;
			bool flag = false;
			if (handheldItems != null)
			{
				int num2 = handheldItems.PresentedHandItemToken(HandSide.Left);
				int num3 = handheldItems.PresentedHandItemToken(HandSide.Right);
				if (num2 != 0)
				{
					num = num * 31 + num2;
					flag = true;
				}
				if (num3 != 0)
				{
					num = num * 31 + num3;
					flag = true;
				}
			}
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if (activeLocalDirector != null && player != null && activeLocalDirector.HasEquippedInventoryItem(player.OwnerClientId))
			{
				num = num * 31 + (int)activeLocalDirector.GetEquippedTool(player.OwnerClientId) + 1;
				flag = true;
			}
			if (!flag)
			{
				return 0;
			}
			return num;
		}

		public void PlayHeldCollectionFeel(float intensity = 1f)
		{
			if (TryGetHeldItemPoseRoot(out var _))
			{
				suppressNextEquipCue = true;
				suppressNextEquipUntil = Time.unscaledTime + 0.35f;
				heldItemFeelPresentation?.PlayCollection(intensity);
			}
		}

		public void PlayHeldHarvestAnticipation(HayTool tool, float intensity = 1f)
		{
			if (TryGetHeldItemPoseRoot(out var _))
			{
				heldItemFeelPresentation?.PlayHarvestAnticipation(tool, intensity);
			}
		}

		public void PlayHeldMagnetToggle()
		{
			if (TryGetHeldItemPoseRoot(out var _))
			{
				heldItemFeelPresentation?.PlayMagnetToggle();
			}
		}

		public void PlayHeldHarvestContact(HayTool tool, float intensity = 1f)
		{
			if (TryGetHeldItemPoseRoot(out var _))
			{
				suppressNextEquipCue = true;
				suppressNextEquipUntil = Time.unscaledTime + 0.35f;
				heldItemFeelPresentation?.PlayHarvestContact(tool, intensity);
			}
		}

		public void PlayHeldHarvestUnload(HayTool tool, float intensity = 1f)
		{
			if (TryGetHeldItemPoseRoot(out var _))
			{
				heldItemFeelPresentation?.PlayHarvestUnload(tool, intensity);
			}
		}

		private void ApplyViewmodelDepth()
		{
			if (viewmodelMount == null || viewmodelLayer < 0)
			{
				return;
			}
			viewmodelMount.GetComponentsInChildren(includeInactive: true, viewmodelPieces);
			foreach (Transform viewmodelPiece in viewmodelPieces)
			{
				if (viewmodelPiece.gameObject.layer != viewmodelLayer)
				{
					viewmodelPiece.gameObject.layer = viewmodelLayer;
				}
			}
			viewmodelPieces.Clear();
		}

		private void BuildViewmodel()
		{
			SkinnedMeshRenderer skinnedMeshRenderer = FindSourceRenderer();
			Animator componentInChildren = GetComponentInChildren<Animator>(includeInactive: true);
			if (skinnedMeshRenderer == null || skinnedMeshRenderer.sharedMesh == null || componentInChildren == null || anchor == null)
			{
				Debug.LogWarning("FirstPersonArmsRig could not build the viewmodel: missing arms mesh, animator or anchor. The owner will see no first-person arms.", this);
				return;
			}
			if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-bee-copy-check") >= 0)
                RecoveryCharacterArt.Replace(skinnedMeshRenderer);
            Transform transform = FindCommonSkeletonRoot(skinnedMeshRenderer);
			if (transform == null)
			{
				return;
			}
			GameObject gameObject = new GameObject("First Person Arms");
			gameObject.transform.SetParent(anchor, worldPositionStays: false);
			gameObject.transform.localScale = Vector3.one * viewmodelScale;
			Transform transform2 = UnityEngine.Object.Instantiate(transform.gameObject, gameObject.transform, worldPositionStays: false).transform;
			transform2.name = transform.name;
			MonoBehaviour[] componentsInChildren = transform2.GetComponentsInChildren<MonoBehaviour>(includeInactive: true);
			foreach (MonoBehaviour obj in componentsInChildren)
			{
				obj.enabled = false;
				UnityEngine.Object.DestroyImmediate(obj);
			}
			Joint[] componentsInChildren2 = transform2.GetComponentsInChildren<Joint>(includeInactive: true);
			for (int i = 0; i < componentsInChildren2.Length; i++)
			{
				UnityEngine.Object.Destroy(componentsInChildren2[i]);
			}
			Component[] componentsInChildren3 = transform2.GetComponentsInChildren<Component>(includeInactive: true);
			foreach (Component component in componentsInChildren3)
			{
				if (!(component is Transform) && !(component is Joint) && !(component is MonoBehaviour))
				{
					UnityEngine.Object.Destroy(component);
				}
			}
			Transform[] componentsInChildren4 = transform.GetComponentsInChildren<Transform>(includeInactive: true);
			Transform[] componentsInChildren5 = transform2.GetComponentsInChildren<Transform>(includeInactive: true);
			Dictionary<Transform, Transform> dictionary = new Dictionary<Transform, Transform>(componentsInChildren4.Length);
			int num = Mathf.Min(componentsInChildren4.Length, componentsInChildren5.Length);
			for (int j = 0; j < num; j++)
			{
				dictionary[componentsInChildren4[j]] = componentsInChildren5[j];
			}
			Transform[] bones = skinnedMeshRenderer.bones;
			Transform[] array = new Transform[bones.Length];
			for (int k = 0; k < bones.Length; k++)
			{
				if (bones[k] == null || !dictionary.TryGetValue(bones[k], out array[k]))
				{
					Debug.LogWarning("FirstPersonArmsRig: an arms bone had no clone; aborting build.", this);
					UnityEngine.Object.Destroy(gameObject);
					return;
				}
			}
			GameObject gameObject2 = new GameObject("Arms Mesh");
			gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
			viewmodelSourceRenderer = skinnedMeshRenderer;
			viewmodelRenderer = gameObject2.AddComponent<SkinnedMeshRenderer>();
			viewmodelRenderer.sharedMesh = skinnedMeshRenderer.sharedMesh;
			viewmodelRenderer.sharedMaterials = skinnedMeshRenderer.sharedMaterials;
			viewmodelRenderer.bones = array;
			viewmodelRenderer.rootBone = ((skinnedMeshRenderer.rootBone != null && dictionary.TryGetValue(skinnedMeshRenderer.rootBone, out var value)) ? value : transform2);
			viewmodelRenderer.updateWhenOffscreen = false;
			viewmodelRenderer.localBounds = new Bounds(Vector3.zero, Vector3.one * 6f);
			viewmodelRenderer.shadowCastingMode = ShadowCastingMode.Off;
			viewmodelRenderer.enabled = false;
			SeatBindPose(viewmodelRenderer, gameObject.transform);
			leftArm = CaptureChain(componentInChildren, dictionary, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
			rightArm = CaptureChain(componentInChildren, dictionary, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
			if (!leftArm.Valid || !rightArm.Valid)
			{
				Debug.LogWarning("FirstPersonArmsRig: arm chains did not resolve; aborting build.", this);
				UnityEngine.Object.Destroy(gameObject);
				viewmodelRenderer = null;
				return;
			}
			Vector3 vector = (leftArm.Upper.position + rightArm.Upper.position) * 0.5f;
			gameObject.transform.position += anchor.TransformPoint(chestSeat) - vector;
			var sourcePose = skinnedMeshRenderer.GetComponent<RecoveryToonFingerPose>();
            if (sourcePose && viewmodelRenderer.sharedMesh.GetBlendShapeIndex("Bee sting") >= 0)
                gameObject2.AddComponent<RecoveryToonFingerPose>().BindViewCopy(this, sourcePose, dictionary);
            viewmodelMount = gameObject.transform;
			viewmodelBodyRestPosition = viewmodelMount.localPosition;
			viewmodelBodyRestRotation = viewmodelMount.localRotation;
			viewmodelMount.gameObject.SetActive(!viewmodelHiddenExternally);
			viewmodelLayer = LayerMask.NameToLayer("OwnerFirstPerson");
			if (viewmodelLayer >= 0 && player.ViewCamera != null)
			{
				player.ViewCamera.cullingMask |= 1 << viewmodelLayer;
			}
			ApplyViewmodelDepth();
			AlignShoulderToRest(leftArm.Upper, -1f);
			AlignShoulderToRest(rightArm.Upper, 1f);
		}

		private void AlignShoulderToRest(Transform upper, float sideSign)
		{
			if (!(upper == null))
			{
				Vector3 vector = anchor.InverseTransformPoint(upper.position);
				upper.position += anchor.right * (sideSign * handRest.x - vector.x);
			}
		}

		private static void SeatBindPose(SkinnedMeshRenderer viewmodel, Transform mount)
		{
			Matrix4x4[] bindposes = viewmodel.sharedMesh.bindposes;
			Transform[] bones = viewmodel.bones;
			int num = Mathf.Min(bones.Length, bindposes.Length);
			List<int> list = new List<int>(num);
			for (int i = 0; i < num; i++)
			{
				if (bones[i] != null)
				{
					list.Add(i);
				}
			}
			list.Sort((int left, int right) => HierarchyDepth(bones[left]).CompareTo(HierarchyDepth(bones[right])));
			for (int num2 = 0; num2 < list.Count; num2++)
			{
				int num3 = list[num2];
				Matrix4x4 matrix4x = mount.localToWorldMatrix * bindposes[num3].inverse;
				bones[num3].SetPositionAndRotation(matrix4x.GetPosition(), matrix4x.rotation);
			}
		}

		private ArmChain CaptureChain(Animator animator, Dictionary<Transform, Transform> map, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand)
		{
			ArmChain result = default;
			Transform boneTransform = animator.GetBoneTransform(upper);
			Transform boneTransform2 = animator.GetBoneTransform(lower);
			Transform boneTransform3 = animator.GetBoneTransform(hand);
			if (boneTransform == null || boneTransform2 == null || boneTransform3 == null || !map.TryGetValue(boneTransform, out result.Upper) || !map.TryGetValue(boneTransform2, out result.Lower) || !map.TryGetValue(boneTransform3, out result.Hand))
			{
				return result;
			}
			result.UpperLength = Vector3.Distance(result.Upper.position, result.Lower.position);
			result.LowerLength = Vector3.Distance(result.Lower.position, result.Hand.position);
			if (result.UpperLength <= 0.0001f || result.LowerLength <= 0.0001f)
			{
				return result;
			}
			Vector3 normalized = (result.Lower.position - result.Upper.position).normalized;
			Vector3 normalized2 = (result.Hand.position - result.Lower.position).normalized;
			Quaternion rotation = Quaternion.LookRotation(normalized, anchor.up);
			Quaternion rotation2 = Quaternion.LookRotation(normalized2, anchor.up);
			result.UpperOffset = Quaternion.Inverse(rotation) * result.Upper.rotation;
			result.LowerOffset = Quaternion.Inverse(rotation2) * result.Lower.rotation;
			result.HandOffset = Quaternion.Inverse(rotation2) * result.Hand.rotation;
			result.HandScale = result.Hand.localScale;
			result.Valid = true;
			return result;
		}

		private void Drive()
		{
			float num = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.05f);
			float time = Time.time;
			float num2 = Mathf.Clamp01(player.ReplicatedAnimationMove.magnitude);
			bool isGrounded = player.IsGrounded;
			float num3 = ((player.Body != null && !player.Body.isKinematic) ? player.Body.linearVelocity.y : 0f);
			if (!motionPrimed)
			{
				motionPrimed = true;
				previousYaw = player.OwnerYaw;
				previousPitch = player.OwnerPitch;
				wasGrounded = isGrounded;
				fallSpeed = 0f;
				swayOffset = Vector3.zero;
				swayVelocity = Vector3.zero;
				heldItemVerticalOffset = 0f;
				heldItemVerticalVelocity = 0f;
				heldVerticalLag = 0f;
				yawRateSmoothed = 0f;
				leftHand.Primed = false;
				rightHand.Primed = false;
			}
			if (!IsFinite(swayOffset) || !IsFinite(swayVelocity))
			{
				swayOffset = Vector3.zero;
				swayVelocity = Vector3.zero;
			}
			float target = (isGrounded ? num2 : 0f);
			gaitLevel = Mathf.MoveTowards(gaitLevel, target, num * 3.5f);
			if (gaitLevel > 0.01f)
			{
				gaitPhase += num * stepFrequency * MathF.PI * 2f * Mathf.Lerp(0.7f, 1.35f, num2);
				if (gaitPhase > MathF.PI * 512f)
				{
					gaitPhase -= MathF.PI * 512f;
				}
			}
			float num4 = gaitLevel * gaitLevel * (3f - 2f * gaitLevel);
			float num5 = Mathf.DeltaAngle(previousYaw, player.OwnerYaw);
			float num6 = Mathf.DeltaAngle(previousPitch, player.OwnerPitch);
			previousYaw = player.OwnerYaw;
			previousPitch = player.OwnerPitch;
			swayVelocity += new Vector3(0f - num5, num6 * 1.7f, 0f) * (swayAmount * 0.125f);
			float num7 = MathF.PI * 6f;
			swayVelocity += (-swayOffset * (num7 * num7) - 2f * num7 * 0.55f * swayVelocity) * num;
			swayOffset += swayVelocity * num;
			swayOffset = Vector3.ClampMagnitude(swayOffset, 0.09f);
			yawRateSmoothed = Mathf.Lerp(yawRateSmoothed, num5 / num, 1f - Mathf.Exp(-8f * num));
			pitchRateSmoothed = Mathf.Lerp(pitchRateSmoothed, num6 / num, 1f - Mathf.Exp(-8f * num));
			float b = Mathf.Clamp01(num2 * 0.45f + Mathf.Abs(yawRateSmoothed) / 160f + Mathf.Abs(pitchRateSmoothed) / 160f + (isGrounded ? 0f : 0.5f));
			pointMotionSmoothed = Mathf.Lerp(pointMotionSmoothed, b, 1f - Mathf.Exp(-6f * num));
			if (!isGrounded)
			{
				fallSpeed = Mathf.Max(fallSpeed, 0f - num3);
			}
			float num8 = 0f;
			if (isGrounded && !wasGrounded)
			{
				num8 = Mathf.Min(fallSpeed, 9f) * landResponse;
				fallSpeed = 0f;
			}
			wasGrounded = isGrounded;
			float target2 = FirstPersonHeldItemSwayPolicy.ResolveVerticalLagTarget(isGrounded, num3);
			heldVerticalLag = FirstPersonHeldItemSwayPolicy.SmoothVerticalLag(heldVerticalLag, target2, num);
			float verticalLag = heldVerticalLag;
			float breathGate = 1f - num4 * 0.65f;
			UpdateHeldItemPoseRoot(time, num, num4, verticalLag, num8);
			UpdateArm(ref leftArm, ref leftHand, -1f, HandSide.Left, time, num, num4, breathGate, verticalLag, num8 * 0.9f, isGrounded);
			UpdateArm(ref rightArm, ref rightHand, 1f, HandSide.Right, time, num, num4, breathGate, verticalLag, num8 * 1.1f, isGrounded);
		}

		private void UpdateHeldItemPoseRoot(float time, float deltaTime, float gaitEase, float verticalLag, float landKick)
		{
			if (player == null || player.ViewCamera == null)
			{
				return;
			}
			EnsureHeldItemPresentationRoots(player.ViewCamera.transform);
			if (heldItemPoseRoot == null || heldItemFeelRoot == null)
			{
				return;
			}
			int num = ResolveHeldPresentationToken();
			bool flag = num != 0;
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			HayTool hayTool = ((activeLocalDirector != null) ? activeLocalDirector.GetEquippedTool(player.OwnerClientId) : HayTool.Hands);
			readingGuide = flag && hayTool == HayTool.Tutorial;
			if (num != heldPresentationToken)
			{
				if ((!flag || !suppressNextEquipCue || !(Time.unscaledTime <= suppressNextEquipUntil)) && (heldItemFeelPresentation == null || !heldItemFeelPresentation.PlayedCueThisFrame))
				{
					heldItemFeelPresentation?.RestoreNeutral();
					if (flag && !readingGuide)
					{
						heldItemFeelPresentation?.PlayEquip();
					}
				}
				if (flag)
				{
					suppressNextEquipCue = false;
				}
				heldPresentationToken = num;
			}
			if (suppressNextEquipCue && Time.unscaledTime > suppressNextEquipUntil)
			{
				suppressNextEquipCue = false;
			}
			if (readingGuide || GameplayPresentationSettings.ReducedMotion || !flag)
			{
				heldItemVerticalOffset = 0f;
				heldItemVerticalVelocity = 0f;
				heldItemPoseRoot.localPosition = Vector3.zero;
				heldItemPoseRoot.localRotation = Quaternion.identity;
				if (readingGuide || (GameplayPresentationSettings.ReducedMotion && !reducedMotionWasActive))
				{
					heldItemFeelPresentation?.RestoreNeutral();
				}
				reducedMotionWasActive = GameplayPresentationSettings.ReducedMotion;
				return;
			}
			reducedMotionWasActive = false;
			heldItemVerticalVelocity -= landKick * 0.18f;
			heldItemVerticalVelocity += ((0f - heldItemVerticalOffset) * 68f - heldItemVerticalVelocity * 13f) * deltaTime;
			heldItemVerticalOffset += heldItemVerticalVelocity * deltaTime;
			heldItemVerticalOffset = Mathf.Clamp(heldItemVerticalOffset, -0.075f, 0.035f);
			float f = gaitPhase + rightHand.GaitPhase;
			float num2 = FirstPersonHeldItemSwayPolicy.ResolveStepPulse(f);
			Vector3 vector = new Vector3(Mathf.Sin(f) * bobAmplitude * 0.45f * gaitEase, (0f - num2) * bobAmplitude * 0.36f * gaitEase, (0f - num2) * bobAmplitude * 0.3f * gaitEase);
			Vector3 vector2 = Vector3.zero;
			Vector3 euler = Vector3.zero;
			if (ChargedThrowAudioPresentation.TryGetActiveCharge01(out var charge))
			{
				vector2 = ChargedThrowFirstPersonShakePolicy.ResolvePositionOffset(time, charge);
				euler = ChargedThrowFirstPersonShakePolicy.ResolveRotationOffset(time, charge);
			}
			Vector3 position = swayOffset + vector + vector2 + Vector3.up * (verticalLag + heldItemVerticalOffset);
			Quaternion quaternion = Quaternion.Euler((0f - swayOffset.y) * 42f, swayOffset.x * 34f, Mathf.Sin(f) * 0.8f * gaitEase - swayOffset.x * 26f);
			FirstPersonHeldItemSwayPolicy.ApplyHeldMotion(heldItemPoseRoot, hayTool, position, quaternion * Quaternion.Euler(euler), deltaTime);
		}

		private void ResetHeldItemPoseRoot()
		{
			if (heldItemPoseRoot != null)
			{
				heldItemPoseRoot.localPosition = Vector3.zero;
				heldItemPoseRoot.localRotation = Quaternion.identity;
				heldItemPoseRoot.localScale = Vector3.one;
			}
			heldItemFeelPresentation?.RestoreNeutral();
			heldItemVerticalOffset = 0f;
			heldItemVerticalVelocity = 0f;
			heldVerticalLag = 0f;
			heldPresentationToken = 0;
			reducedMotionWasActive = false;
			readingGuide = false;
			suppressNextEquipCue = false;
			suppressNextEquipUntil = 0f;
		}

		private void UpdateArm(ref ArmChain chain, ref HandMotion hand, float sideSign, HandSide side, float time, float deltaTime, float gaitEase, float breathGate, float verticalLag, float landKick, bool grounded)
		{
			if (!chain.Valid)
			{
				return;
			}
			float num = gaitPhase + hand.GaitPhase;
			Vector3 vector = new Vector3(sideSign * handRest.x, handRest.y, handRest.z);
			vector.y += Mathf.Sin(num * 2f) * bobAmplitude * gaitEase;
			vector.x += sideSign * Mathf.Sin(num) * bobAmplitude * 0.45f * gaitEase;
			vector.z += Mathf.Cos(num * 2f + 0.6f) * bobAmplitude * 0.3f * gaitEase;
			vector.y += Mathf.Sin(time * breathRate * MathF.PI * 2f + hand.Seed) * breathAmount * breathGate;
			float num2 = 1f - gaitEase * 0.5f;
			vector += new Vector3(Mathf.PerlinNoise(hand.Seed, time * wanderSpeed) - 0.5f, Mathf.PerlinNoise(hand.Seed + 11.3f, time * wanderSpeed * 0.83f) - 0.5f, (Mathf.PerlinNoise(hand.Seed + 23.7f, time * wanderSpeed * 0.61f) - 0.5f) * 0.6f) * (2f * wanderAmount * num2);
			vector += swayOffset * hand.SwayScale;
			vector.y += verticalLag;
			if (!grounded)
			{
				vector.y += 0.02f;
				vector.x += sideSign * 0.015f;
			}
			bool flag = hands != null && hands.IsOwnerPointing(side);
			hand.PointBlend = Mathf.MoveTowards(hand.PointBlend, flag ? 1f : 0f, deltaTime * (flag ? 6f : 5f));
			float num3 = hand.PointBlend * hand.PointBlend * (3f - 2f * hand.PointBlend);
			if (num3 > 0.001f)
			{
				float num4 = chain.UpperLength + chain.LowerLength;
				Vector3 position = new Vector3(sideSign * 0.4f, -0.1f, num4 * 1.35f);
				position += swayOffset * (hand.SwayScale * 1.15f);
				position.y += Mathf.Sin(time * breathRate * MathF.PI * 2f + hand.Seed) * breathAmount * 0.6f;
				position.y += Mathf.Sin(num * 2f) * bobAmplitude * gaitEase;
				position.x += sideSign * Mathf.Sin(num) * bobAmplitude * 0.45f * gaitEase;
				position.z += Mathf.Cos(num * 2f + 0.6f) * bobAmplitude * 0.3f * gaitEase;
				position += new Vector3(Mathf.PerlinNoise(hand.Seed + 41.2f, time * 2.7f) - 0.5f, Mathf.PerlinNoise(hand.Seed + 53.8f, time * 3.1f) - 0.5f, (Mathf.PerlinNoise(hand.Seed + 67.4f, time * 2.3f) - 0.5f) * 0.5f) * (2f * pointJiggleAmount * Mathf.Lerp(0.2f, 0.5f, pointMotionSmoothed));
				Vector3 goalWorld = anchor.TransformPoint(position);
				goalWorld = ClampEngagedGoal(anchor.position, goalWorld, null);
				position = anchor.InverseTransformPoint(goalWorld);
				vector = Vector3.Lerp(vector, position, num3);
			}
			float num5 = Mathf.Max(hand.GrabBlend, hand.PointBlend);
			float b = 1f;
			if (num5 < 0.999f)
			{
				Vector3 position2 = anchor.position;
				Vector3 vector2 = anchor.TransformPoint(vector) - position2;
				float magnitude = vector2.magnitude;
				if (magnitude > 0.05f && Physics.SphereCast(position2, 0.07f, vector2 / magnitude, out var hitInfo, magnitude + 0.04f, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore) && !hitInfo.collider.transform.IsChildOf(base.transform.root))
				{
					b = Mathf.Clamp01((hitInfo.distance - 0.05f) / magnitude);
				}
			}
			hand.FoldClearance = Mathf.Lerp(hand.FoldClearance, b, 1f - Mathf.Exp(-9f * deltaTime));
			if (hand.FoldClearance < 0.999f)
			{
				vector = Vector3.Lerp(Vector3.Lerp(new Vector3(vector.x * 0.5f, vector.y - 0.06f, 0.12f), vector, hand.FoldClearance), vector, num5);
			}
			Vector3 position3 = Vector3.zero;
			Quaternion wristOffset = Quaternion.identity;
			bool heldItemGoal = false;
			Quaternion itemFrame = Quaternion.identity;
			bool hasItemFrame = false;
			bool wristUsesItemLocalOrientation = false;
			bool flag2 = locomotion != null && locomotion.TryGetViewmodelHandGoal(side, out position3, out wristOffset, out heldItemGoal, out itemFrame, out hasItemFrame, out wristUsesItemLocalOrientation);
			if (flag2 && !IsFinite(position3))
			{
				flag2 = false;
			}
			hand.GrabBlend = ((heldItemGoal & flag2) ? 1f : Mathf.MoveTowards(hand.GrabBlend, flag2 ? 1f : 0f, deltaTime * (flag2 ? 7f : 5f)));
			float num6 = hand.GrabBlend * hand.GrabBlend * (3f - 2f * hand.GrabBlend);
			if (flag2)
			{
				Vector3 vector3 = position3 - chain.Upper.position;
				float num7 = locomotion.PalmCenterOffset * viewmodelScale;
				if (vector3.sqrMagnitude > 1E-06f && num7 > 0f)
				{
					position3 -= vector3.normalized * num7;
				}
				Vector3 vector4 = anchor.InverseTransformPoint(position3);
				hand.LastGoalLocal = (heldItemGoal ? vector4 : ((hand.GrabBlend > 0.001f) ? Vector3.Lerp(hand.LastGoalLocal, vector4, 1f - Mathf.Exp(-25f * deltaTime)) : vector4));
			}
			if (num6 > 0.001f)
			{
				vector = Vector3.Lerp(vector, hand.LastGoalLocal, num6);
			}
			num6 = Mathf.Max(num6, num3);
			if (!hand.Primed)
			{
				hand.Primed = true;
				hand.LocalPosition = vector;
				hand.LocalVelocity = Vector3.zero;
				hand.LocalTilt = Quaternion.identity;
				hand.WrapBlend = 0f;
				hand.WrapLatched = false;
				hand.WrapLatchObject = null;
			}
			float num8 = Mathf.Lerp(springFrequency, springFrequency * 1.8f, num6) * 2f * MathF.PI;
			int num9 = Mathf.Clamp(Mathf.CeilToInt(num8 * deltaTime / 0.4f), 1, 8);
			float num10 = deltaTime / (float)num9;
			if (heldItemGoal & flag2)
			{
				hand.LocalPosition = vector;
				hand.LocalVelocity = Vector3.zero;
			}
			else
			{
				hand.LocalVelocity += Vector3.down * landKick;
				for (int i = 0; i < num9; i++)
				{
					hand.LocalVelocity += ((vector - hand.LocalPosition) * (num8 * num8) - 2f * num8 * springDamping * hand.LocalVelocity) * num10;
					hand.LocalPosition += hand.LocalVelocity * num10;
				}
			}
			if (!IsFinite(hand.LocalPosition) || !IsFinite(hand.LocalVelocity))
			{
				hand.Primed = false;
				return;
			}
			Vector3 vector5 = hand.LocalPosition - vector;
			if (vector5.sqrMagnitude > 0.09f)
			{
				hand.LocalPosition = vector + vector5.normalized * 0.3f;
			}
			var sweep = player.GetComponent<RecoveryRapidSweep>();
			bool left = side == HandSide.Left;
			Vector3 originalPosition = hand.LocalPosition;
			float sweepRoll = 0f;
			if (sweep && !readingGuide && !flag2)
				sweep.ApplyPose(left, originalPosition, out hand.LocalPosition, out sweepRoll);
			float strike = readingGuide ? 0f : RecoveryHayCourier.StrikePose(player, side);
			hand.LocalPosition += new Vector3(-sideSign * .19f, .13f, .45f) * strike;
			HayPullFeel.ArmPose(player.ViewCamera, left, out var hayPullOffset, out float hayPullSize, out float hayPullRoll);
			if (!readingGuide)
			{
				hand.LocalPosition += hayPullOffset;
			}
			chain.Hand.localScale = chain.HandScale * (readingGuide ? 1f : hayPullSize);
#if UNITY_EDITOR
            if (!readingGuide && !flag2 && EquipmentFieldTrial.TryGetGrip(player, left, out Vector3 trialGrip))
                hand.LocalPosition = anchor.InverseTransformPoint(trialGrip);
#endif
			SolveArm(ref chain, ref hand, sideSign, side, time, deltaTime, gaitEase, num, num6);
			if (!readingGuide && hayPullRoll != 0f)
				chain.Hand.rotation = Quaternion.AngleAxis(hayPullRoll, anchor.right) * chain.Hand.rotation;
			if (strike > 0f)
				chain.Hand.rotation = Quaternion.AngleAxis(-sideSign * 32f * strike, anchor.forward) * chain.Hand.rotation;
			hand.LocalPosition = originalPosition;
			if (sweep && sweep.isActiveAndEnabled)
			{
				chain.Hand.rotation = Quaternion.AngleAxis(sweepRoll, anchor.forward) * chain.Hand.rotation;
			}
			if (flag2)
			{
				Quaternion quaternion = Quaternion.Slerp(Quaternion.identity, wristOffset, num6);
				Vector3 normalized = (chain.Hand.position - chain.Lower.position).normalized;
				chain.Hand.rotation = ((!(heldItemGoal & hasItemFrame) || !(normalized.sqrMagnitude > 0.0001f)) ? (chain.Hand.rotation * quaternion) : (wristUsesItemLocalOrientation ? HayHeldPresentationMath.ResolveItemLocalHandRotation(itemFrame, quaternion) : HayHeldPresentationMath.ResolvePoseLabHandRotation(normalized, anchor.rotation, itemFrame, side == HandSide.Left, quaternion)));
			}
		}

		private Vector3 ClampEngagedGoal(Vector3 origin, Vector3 goalWorld, Transform gripRoot)
		{
			Vector3 vector = goalWorld - origin;
			float magnitude = vector.magnitude;
			if (magnitude < 0.08f)
			{
				return goalWorld;
			}
			Vector3 vector2 = vector / magnitude;
			int num = Physics.SphereCastNonAlloc(origin, 0.05f, vector2, EngagedGoalHits, magnitude - 0.01f, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore);
			int num2 = -1;
			bool flag = false;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = EngagedGoalHits[i];
				if (!(raycastHit.collider == null) && !(raycastHit.distance <= 0.001f))
				{
					bool flag2 = gripRoot != null && (raycastHit.collider.transform == gripRoot || raycastHit.collider.transform.IsChildOf(gripRoot));
					if ((flag2 || !(raycastHit.collider.transform.root == base.transform.root)) && (num2 < 0 || raycastHit.distance < EngagedGoalHits[num2].distance))
					{
						num2 = i;
						flag = flag2;
					}
				}
			}
			if (num2 < 0)
			{
				return goalWorld;
			}
			RaycastHit raycastHit2 = EngagedGoalHits[num2];
			if (flag)
			{
				float num3 = ((locomotion != null) ? Mathf.Max(0.015f, locomotion.PalmCenterOffset * viewmodelScale) : 0.02f);
				return raycastHit2.point + raycastHit2.normal * num3;
			}
			return origin + vector2 * Mathf.Max(0.06f, raycastHit2.distance - 0.02f);
		}

		private bool TryProbeArmWrap(Vector3 shoulder, Vector3 handWorld, Transform gripRoot, out Vector3 wrapPoint, out Vector3 wrapNormal)
		{
			wrapPoint = Vector3.zero;
			wrapNormal = Vector3.zero;
			Vector3 vector = handWorld - shoulder;
			float magnitude = vector.magnitude;
			if (magnitude < 0.16f)
			{
				return false;
			}
			Vector3 direction = vector / magnitude;
			int num = Physics.SphereCastNonAlloc(shoulder, 0.045f, direction, EngagedGoalHits, magnitude - 0.12f, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore);
			int num2 = -1;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = EngagedGoalHits[i];
				if (!(raycastHit.collider == null) && !(raycastHit.distance <= 0.001f) && (!(raycastHit.collider.transform != gripRoot) || raycastHit.collider.transform.IsChildOf(gripRoot)) && (num2 < 0 || raycastHit.distance < EngagedGoalHits[num2].distance))
				{
					num2 = i;
				}
			}
			if (num2 < 0)
			{
				return false;
			}
			wrapPoint = EngagedGoalHits[num2].point;
			wrapNormal = EngagedGoalHits[num2].normal;
			return true;
		}

		private void SolveArm(ref ArmChain chain, ref HandMotion hand, float sideSign, HandSide side, float time, float deltaTime, float gaitEase, float phase, float grab)
		{
			if (readingGuide)
			{
				time = 0f;
				gaitEase = 0f;
				phase = 0f;
				hand.LocalTilt = Quaternion.identity;
			}
			Vector3 position = chain.Upper.position;
			Vector3 vector = anchor.TransformPoint(hand.LocalPosition);
			Vector3 vector2 = vector - position;
			if (vector2.sqrMagnitude < 1E-06f)
			{
				return;
			}
			float magnitude = vector2.magnitude;
			float num = chain.UpperLength + chain.LowerLength;
			Transform gripObject = null;
			Vector3 normal = Vector3.zero;
			bool flag = false;
			bool flag2 = hands != null && hands.TryGetOwnerGripObject(side, out gripObject);
			Vector3 point;
			if (flag2)
			{
				flag = hands.TryGetOwnerGripContact(side, out point, out normal);
			}
			else if (hands != null && hands.TryGetOwnerHeldItemContact(side, out point, out normal, out gripObject))
			{
				flag2 = true;
				flag = true;
			}
			int num2;
			if (hands != null)
			{
				num2 = (hands.IsPushingWheelbarrowPresentation(side) ? 1 : 0);
				if (num2 != 0)
				{
					goto IL_0121;
				}
			}
			else
			{
				num2 = 0;
			}
			if (player != null && player.IsOnRescueRope)
			{
				goto IL_0121;
			}
			if (grab < 0.001f)
			{
				hand.WheelbarrowReachLocked = false;
			}
			goto IL_013a;
			IL_0121:
			hand.WheelbarrowReachLocked = true;
			goto IL_013a;
			IL_013a:
			int num3;
			if ((num2 == 0 && grab > 0.35f) & flag2)
			{
				num3 = ((gripObject != null) ? 1 : 0);
				if (num3 != 0 && (!hand.WrapLatched || !(hand.WrapLatchObject != gripObject)))
				{
					goto IL_0187;
				}
			}
			else
			{
				num3 = 0;
			}
			hand.WrapLatched = false;
			hand.WrapLatchObject = null;
			hand.WrapMissCount = 0;
			goto IL_0187;
			IL_0187:
			if (num3 != 0 && time >= hand.WrapNextProbeAt)
			{
				hand.WrapNextProbeAt = time + 0.3f;
				if (TryProbeArmWrap(position, vector, gripObject, out var wrapPoint, out var wrapNormal))
				{
					hand.WrapMissCount = 0;
					Vector3 vector3 = gripObject.InverseTransformPoint(wrapPoint);
					if (!hand.WrapLatched || (vector3 - hand.WrapLatchPoint).sqrMagnitude > 0.122499995f)
					{
						hand.WrapLatchObject = gripObject;
						hand.WrapLatchPoint = vector3;
						hand.WrapLatchNormal = gripObject.InverseTransformDirection(wrapNormal);
					}
					hand.WrapLatched = true;
				}
				else if (hand.WrapLatched && ++hand.WrapMissCount >= 2)
				{
					hand.WrapLatched = false;
					hand.WrapLatchObject = null;
					hand.WrapMissCount = 0;
				}
			}
			if (hand.WrapLatched && hand.WrapLatchObject != null)
			{
				Vector3 position2 = hand.WrapLatchObject.TransformPoint(hand.WrapLatchPoint) + hand.WrapLatchObject.TransformDirection(hand.WrapLatchNormal) * 0.11f;
				Vector3 vector4 = anchor.InverseTransformPoint(position2);
				hand.WrapHintLocal = ((hand.WrapBlend > 0.02f) ? Vector3.Lerp(hand.WrapHintLocal, vector4, 1f - Mathf.Exp(-20f * deltaTime)) : vector4);
			}
			hand.WrapBlend = Mathf.Lerp(hand.WrapBlend, hand.WrapLatched ? 1f : 0f, 1f - Mathf.Exp(-10f * deltaTime));
			float num4 = ((hand.WrapBlend > 0.02f) ? hand.WrapBlend : 0f);
			float num5 = magnitude;
			if (num4 > 0f)
			{
				Vector3 vector5 = anchor.TransformPoint(hand.WrapHintLocal);
				float num6 = Vector3.Distance(position, vector5) + Vector3.Distance(vector5, vector);
				num5 = Mathf.Lerp(magnitude, Mathf.Max(magnitude, num6 * 1.03f), num4);
			}
			float num7 = (hand.WheelbarrowReachLocked ? 1f : Mathf.Clamp(num5 / num, 1f, maxStretch));
			float num8 = chain.UpperLength * num7;
			float num9 = chain.LowerLength * num7;
			float num10 = Mathf.Clamp(magnitude, Mathf.Abs(num8 - num9) + 0.001f, (num8 + num9) * 0.999f);
			Vector3 vector6 = vector2 / magnitude;
			vector = position + vector6 * num10;
			Vector3 direction = new Vector3(sideSign * (1f + (Mathf.PerlinNoise(hand.Seed + 5.1f, time * 0.3f) - 0.5f) * 0.3f), -0.55f + (Mathf.PerlinNoise(hand.Seed + 9.4f, time * 0.27f) - 0.5f) * 0.25f, -0.35f);
			Vector3 vector7 = Vector3.ProjectOnPlane(anchor.TransformDirection(direction), vector6);
			if (vector7.sqrMagnitude < 1E-06f)
			{
				vector7 = Vector3.ProjectOnPlane(-anchor.up, vector6);
			}
			vector7.Normalize();
			if (num4 > 0f)
			{
				Vector3 vector8 = anchor.TransformPoint(hand.WrapHintLocal) - position;
				Vector3 vector9 = vector8 - vector6 * Vector3.Dot(vector8, vector6);
				if (vector9.sqrMagnitude > 1E-06f)
				{
					vector7 = Vector3.Slerp(vector7, vector9.normalized, num4).normalized;
				}
			}
			float num11 = Mathf.Clamp((num8 * num8 + num10 * num10 - num9 * num9) / (2f * num8 * num10), -1f, 1f);
			Vector3 normalized = (position + vector6 * (num8 * num11) + vector7 * (num8 * Mathf.Sqrt(Mathf.Max(0f, 1f - num11 * num11))) - position).normalized;
			chain.Upper.rotation = Quaternion.LookRotation(normalized, anchor.up) * chain.UpperOffset;
			chain.Lower.position = position + normalized * num8;
			Vector3 normalized2 = (vector - chain.Lower.position).normalized;
			chain.Lower.rotation = Quaternion.LookRotation(normalized2, anchor.up) * chain.LowerOffset;
			chain.Hand.position = chain.Lower.position + normalized2 * num9;
			float num12 = Mathf.Clamp((0f - yawRateSmoothed) * 0.03f, 0f - turnBankDegrees, turnBankDegrees);
			float num13 = Mathf.Clamp((0f - pitchRateSmoothed) * 0.045f, -9f, 9f);
			float x = mittTilt.x + num13 + Mathf.Sin(phase * 2f + 1.3f) * 4f * gaitEase + (Mathf.PerlinNoise(hand.Seed + 31.9f, time * 0.5f) - 0.5f) * 6f;
			float y = sideSign * mittTilt.y;
			float z = sideSign * mittTilt.z + num12 * hand.SwayScale;
			Quaternion b = Quaternion.Slerp(Quaternion.Euler(x, y, z), Quaternion.identity, grab);
			hand.LocalTilt = Quaternion.Slerp(hand.LocalTilt, b, 1f - Mathf.Exp(-10f * deltaTime));
			Quaternion quaternion = Quaternion.AngleAxis((0f - sideSign) * thumbsUpRollDegrees * (1f - grab), normalized2);
			chain.Hand.rotation = anchor.rotation * hand.LocalTilt * Quaternion.Inverse(anchor.rotation) * (quaternion * Quaternion.LookRotation(normalized2, anchor.up) * chain.HandOffset);
			if (((grab > 0.6f) & flag2) && gripObject != null)
			{
				float t = Mathf.Clamp01((grab - 0.6f) / 0.4f);
				if (!hand.GripLocked)
				{
					if (flag && IsFinite(normal))
					{
						Vector3 vector10 = Vector3.ProjectOnPlane(normalized2, normal);
						if (vector10.sqrMagnitude > 0.0001f)
						{
							chain.Hand.rotation = Quaternion.LookRotation(vector10.normalized, normal) * chain.HandOffset;
							chain.Hand.position += normal * 0.015f;
						}
					}
					hand.GripLockLocal = Quaternion.Inverse(gripObject.rotation) * chain.Hand.rotation;
					hand.GripObjectRotationSmoothed = gripObject.rotation;
					hand.GripLocked = true;
				}
				else
				{
					hand.GripObjectRotationSmoothed = Quaternion.Slerp(hand.GripObjectRotationSmoothed, gripObject.rotation, 1f - Mathf.Exp(-25f * deltaTime));
					chain.Hand.rotation = Quaternion.Slerp(chain.Hand.rotation, hand.GripObjectRotationSmoothed * hand.GripLockLocal, t);
				}
			}
			else
			{
				hand.GripLocked = false;
			}
		}

		private static int HierarchyDepth(Transform transform)
		{
			int num = 0;
			while (transform.parent != null)
			{
				num++;
				transform = transform.parent;
			}
			return num;
		}

		private SkinnedMeshRenderer FindSourceRenderer()
		{
			SkinnedMeshRenderer[] componentsInChildren = GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				if (componentsInChildren[i] != null && componentsInChildren[i].gameObject.name == "Crew Arms")
				{
					return componentsInChildren[i];
				}
			}
			return null;
		}

		private static bool IsFinite(Vector3 value)
		{
			if (!float.IsNaN(value.x) && !float.IsInfinity(value.x) && !float.IsNaN(value.y) && !float.IsInfinity(value.y) && !float.IsNaN(value.z))
			{
				return !float.IsInfinity(value.z);
			}
			return false;
		}

		private static Transform FindCommonSkeletonRoot(SkinnedMeshRenderer source)
		{
			Transform transform = ((source.rootBone != null) ? source.rootBone : null);
			Transform[] bones = source.bones;
			for (int i = 0; i < bones.Length; i++)
			{
				if (!(transform != null))
				{
					break;
				}
				Transform transform2 = bones[i];
				if (!(transform2 == null))
				{
					while (transform != null && !(transform2 == transform) && !transform2.IsChildOf(transform))
					{
						transform = transform.parent;
					}
				}
			}
			return transform;
		}
	}
}
