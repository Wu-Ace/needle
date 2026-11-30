using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[DefaultExecutionOrder(5000)]
	[RequireComponent(typeof(ProximityVoiceChat), typeof(PhysicsPlayerController))]
	public sealed class CrewDigitalFace : MonoBehaviour
	{
		public const float DefaultNearestPlayerRefreshSeconds = 0.2f;

		public const float DefaultMaximumEyeOffset = 1f;

		public const float DefaultEyeSharpness = 12f;

		public const float DefaultHorizontalEyeResponse = 2.6f;

		public const float DefaultVerticalEyeResponse = 2.2f;

		public const float DefaultMouthNoiseFloor = 0.0035f;

		public const float DefaultFullMouthRms = 0.034f;

		public const float DefaultMouthOpenSharpness = 24f;

		public const float DefaultMouthCloseSharpness = 10f;

		[Header("References")]
		[SerializeField]
		private Renderer bodyRenderer;

		[SerializeField]
		private ProximityVoiceChat voiceChat;

		[SerializeField]
		private PhysicsPlayerController player;

		[Header("Eye tracking")]
		[SerializeField]
		[Min(0.05f)]
		private float nearestPlayerRefreshSeconds = 0.2f;

		[SerializeField]
		[Range(0f, 1f)]
		private float maximumEyeOffset = 1f;

		[SerializeField]
		[Min(1f)]
		private float eyeSharpness = 12f;

		[SerializeField]
		[Range(0.5f, 5f)]
		private float horizontalEyeResponse = 2.6f;

		[SerializeField]
		[Range(0.5f, 5f)]
		private float verticalEyeResponse = 2.2f;

		[Header("Voice mouth")]
		[SerializeField]
		[Range(0f, 0.1f)]
		private float mouthNoiseFloor = 0.0035f;

		[SerializeField]
		[Range(0.01f, 0.5f)]
		private float fullMouthRms = 0.034f;

		[SerializeField]
		[Min(1f)]
		private float mouthOpenSharpness = 24f;

		[SerializeField]
		[Min(1f)]
		private float mouthCloseSharpness = 10f;

		private static readonly int FaceEnabledId = Shader.PropertyToID("_CrewFaceEnabled");

		private static readonly int FaceEyeOffsetId = Shader.PropertyToID("_CrewFaceEyeOffset");

		private static readonly int FaceEyeScaleId = Shader.PropertyToID("_CrewFaceEyeScale");

		private static readonly int FaceMouthOpenId = Shader.PropertyToID("_CrewFaceMouthOpen");

		private static readonly int FaceSpeakingId = Shader.PropertyToID("_CrewFaceSpeaking");

		private static readonly int FaceExpressionVisibleId = Shader.PropertyToID("_CrewFaceExpressionVisible");

		private MaterialPropertyBlock propertyBlock;

		private PhysicsPlayerController nearestPlayer;

		private readonly List<PhysicsPlayerController> nearbyPlayers = new List<PhysicsPlayerController>(6);

		private float nextNearestPlayerRefresh;

		private Vector2 eyeOffset;

		private float mouthOpen;

		private bool talkingMouthVisible;

		private float speakingHeldUntil;

		private SteppedSpeechMouth speechMouth;

		private float eyeScale = 1f;

		public Vector2 CurrentEyeOffset => eyeOffset;

		public float CurrentEyeScale => eyeScale;

		public float CurrentMouthOpen => mouthOpen;

		public bool IsSpeaking => talkingMouthVisible;

		private void Awake()
		{
			if (voiceChat == null)
			{
				voiceChat = GetComponent<ProximityVoiceChat>();
			}
			if (player == null)
			{
				player = GetComponent<PhysicsPlayerController>();
			}
			if (bodyRenderer == null)
			{
				bodyRenderer = FindBodyRenderer();
			}
			propertyBlock = new MaterialPropertyBlock();
			ApplyFaceProperties();
		}

		private void OnValidate()
		{
			nearestPlayerRefreshSeconds = Mathf.Max(0.05f, nearestPlayerRefreshSeconds);
			maximumEyeOffset = Mathf.Clamp01(maximumEyeOffset);
			eyeSharpness = Mathf.Max(1f, eyeSharpness);
			horizontalEyeResponse = Mathf.Clamp(horizontalEyeResponse, 0.5f, 5f);
			verticalEyeResponse = Mathf.Clamp(verticalEyeResponse, 0.5f, 5f);
			mouthNoiseFloor = Mathf.Clamp(mouthNoiseFloor, 0f, 0.1f);
			fullMouthRms = Mathf.Max(mouthNoiseFloor + 0.001f, fullMouthRms);
			mouthOpenSharpness = Mathf.Max(1f, mouthOpenSharpness);
			mouthCloseSharpness = Mathf.Max(1f, mouthCloseSharpness);
		}

		private void LateUpdate()
		{
			if (bodyRenderer == null)
			{
				bodyRenderer = FindBodyRenderer();
				if (bodyRenderer == null)
				{
					return;
				}
			}
			if (Time.unscaledTime >= nextNearestPlayerRefresh)
			{
				nextNearestPlayerRefresh = Time.unscaledTime + nearestPlayerRefreshSeconds;
				nearestPlayer = FindNearestOtherPlayer();
			}
			Vector2 b = CalculateTargetEyeOffset(nearestPlayer);
			float t = 1f - Mathf.Exp((0f - eyeSharpness) * Time.unscaledDeltaTime);
			eyeOffset = Vector2.Lerp(eyeOffset, b, t);
			float amplitude = CalculateMouthTarget((voiceChat != null) ? voiceChat.InstantPresentationVoiceLevel : 0f, mouthNoiseFloor, fullMouthRms);
			if (voiceChat != null && (voiceChat.IsTransmitting || voiceChat.IsReceiving || voiceChat.IsSpeakingForPresentation))
			{
				speakingHeldUntil = Time.unscaledTime + 0.16f;
			}
			talkingMouthVisible = Time.unscaledTime < speakingHeldUntil;
			mouthOpen = speechMouth.Sample(amplitude, talkingMouthVisible, Time.unscaledTime);
			bool flag = SoulOrbPolicy.IsHeldInHand(HaystackDirector.ActiveLocalDirector, player);
			eyeScale = Mathf.MoveTowards(eyeScale, flag ? 1.6f : 1f, Time.unscaledDeltaTime * 4f);
			ApplyFaceProperties();
		}

		private void OnDisable()
		{
			eyeOffset = Vector2.zero;
			eyeScale = 1f;
			mouthOpen = 0f;
			talkingMouthVisible = false;
			speakingHeldUntil = 0f;
			speechMouth = default;
			ApplyFaceProperties();
		}

		private PhysicsPlayerController FindNearestOtherPlayer()
		{
			PhysicsPlayerController.CopySpawnedPlayers(nearbyPlayers);
			PhysicsPlayerController result = null;
			float num = float.PositiveInfinity;
			Vector3 position = base.transform.position;
			for (int i = 0; i < nearbyPlayers.Count; i++)
			{
				PhysicsPlayerController physicsPlayerController = nearbyPlayers[i];
				if (!(physicsPlayerController == null) && !(physicsPlayerController == player) && physicsPlayerController.isActiveAndEnabled)
				{
					float sqrMagnitude = (physicsPlayerController.transform.position - position).sqrMagnitude;
					if (!(sqrMagnitude >= num))
					{
						result = physicsPlayerController;
						num = sqrMagnitude;
					}
				}
			}
			return result;
		}

		private Vector2 CalculateTargetEyeOffset(PhysicsPlayerController target)
		{
			if (target == null)
			{
				return Vector2.zero;
			}
			Vector3 vector = ((player != null && player.CameraPivot != null) ? player.CameraPivot.position : (base.transform.position + Vector3.up * 1.75f));
			Vector3 vector2 = ((target.CameraPivot != null) ? target.CameraPivot.position : (target.transform.position + Vector3.up * 1.75f));
			return CalculateEyeTarget(base.transform.InverseTransformDirection(vector2 - vector), maximumEyeOffset, horizontalEyeResponse, verticalEyeResponse);
		}

		internal static Vector2 CalculateEyeTarget(Vector3 localDirection, float maximumOffset, float horizontalResponse, float verticalResponse)
		{
			float num = Mathf.Max(0.65f, Mathf.Abs(localDirection.z));
			return Vector2.ClampMagnitude(new Vector2(localDirection.x / num * horizontalResponse, localDirection.y / num * verticalResponse), Mathf.Clamp01(maximumOffset));
		}

		internal static float CalculateMouthTarget(float voiceRms, float noiseFloor, float fullRms)
		{
			return Mathf.Sqrt(Mathf.Clamp01(Mathf.InverseLerp(noiseFloor, Mathf.Max(noiseFloor + 0.001f, fullRms), Mathf.Max(0f, voiceRms))));
		}

		private void ApplyFaceProperties()
		{
			if (!(bodyRenderer == null))
			{
				if (propertyBlock == null)
				{
					propertyBlock = new MaterialPropertyBlock();
				}
				propertyBlock.Clear();
				bodyRenderer.GetPropertyBlock(propertyBlock);
				propertyBlock.SetFloat(FaceEnabledId, 1f);
				propertyBlock.SetVector(FaceEyeOffsetId, new Vector4(eyeOffset.x, eyeOffset.y, 0f, 0f));
				propertyBlock.SetFloat(FaceEyeScaleId, eyeScale);
				propertyBlock.SetFloat(FaceMouthOpenId, mouthOpen);
				propertyBlock.SetFloat(FaceSpeakingId, talkingMouthVisible ? 1f : 0f);
				propertyBlock.SetFloat(FaceExpressionVisibleId, talkingMouthVisible ? 0f : 1f);
				bodyRenderer.SetPropertyBlock(propertyBlock);
			}
		}

		private Renderer FindBodyRenderer()
		{
			SkinnedMeshRenderer[] componentsInChildren = GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				if (componentsInChildren[i] != null && componentsInChildren[i].gameObject.name == "Crew Body")
				{
					return componentsInChildren[i];
				}
			}
			return null;
		}
	}
}
