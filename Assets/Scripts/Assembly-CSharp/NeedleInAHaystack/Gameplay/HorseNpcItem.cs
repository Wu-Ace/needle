using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(Rigidbody))]
	public sealed class HorseNpcItem : NetworkBehaviour, IThrownDamageReceiver, ILivingExplosionReceiver, IAnimalToolTarget
	{
		private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

		private static readonly int ColorId = Shader.PropertyToID("_Color");

		private static readonly Color HurtTint = new Color(1f, 0.025f, 0.018f, 1f);

		private static readonly Color CorpseTint = new Color(0.96f, 0.018f, 0.012f, 1f);

		private const float HurtFlashSeconds = 0.28f;

		private const float HurtFlashStrength = 0.9f;

		private const float CorpseTintStrength = 0.94f;

		private const float ToppleRollDegrees = 84f;

		private const float CorpseSinkDepth = 0.3f;

		private readonly NetworkVariable<byte> networkHealth = new NetworkVariable<byte>(40);

		private readonly NetworkVariable<bool> networkDead = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<double> networkDeathStartedAt = new NetworkVariable<double>(-1.0);

		private readonly Dictionary<int, uint> acceptedThrowSequenceBySource = new Dictionary<int, uint>(8);

		private bool damageFleeing;

		private float damageFleeUntil = float.NegativeInfinity;

		private float damageFleeBias;

		private float nextRespawnAttemptAt;

		private Vector3 damageSource;

		private readonly List<(Renderer renderer, int slot, int property, Color color)> hurtTargets = new List<(Renderer, int, int, Color)>(16);

		private readonly List<WildlifeDeathPresentation.FadingMaterial> deathFadingMaterials = new List<WildlifeDeathPresentation.FadingMaterial>(12);

		private MaterialPropertyBlock hurtBlock;

		private Coroutine hurtFlash;

		private Coroutine deathPresentation;

		private float nextHurtVoiceAt;

		private static readonly List<PhysicsPlayerController> TramplePlayers = new List<PhysicsPlayerController>(8);

		private static readonly RaycastHit[] TrampleLineHits = new RaycastHit[16];

		private static readonly Dictionary<ulong, float> TrampledAtByClient = new Dictionary<ulong, float>(8);

		private bool trampleSampled;

		private Vector3 trampleLastPosition;

		private Vector3 trampleVelocity;

		private float trampleFront = float.NaN;

		private static readonly List<HorseNpcItem> SpawnedHorses = new List<HorseNpcItem>(4);

		private static readonly RaycastHit[] AimHits = new RaycastHit[24];

		private const int MaximumGroundHits = 12;

		private const int MaximumObstacleHits = 16;

		private const float GravityAcceleration = 22f;

		private const float MaximumStepDown = 1.6f;

		private const float GroundSnapBelow = 0.35f;

		[Header("References")]
		[SerializeField]
		private Rigidbody body;

		[SerializeField]
		private Transform visualRoot;

		[SerializeField]
		private Transform proceduralVisual;

		[SerializeField]
		private GameObject saddleVisual;

		[SerializeField]
		private BoxCollider bodyCollider;

		[Header("Anatomy (root space, authored by HorseNpcAuthoring)")]
		[SerializeField]
		private Vector3 saddleLocal = new Vector3(0f, 1.8f, 0.05f);

		[SerializeField]
		private Vector3 mouthLocal = new Vector3(0f, 1.49f, 1.64f);

		[SerializeField]
		[Min(0.1f)]
		private float stirrupHalfWidth = 0.42f;

		[SerializeField]
		[Min(0.1f)]
		private float stirrupDrop = 0.64f;

		[Header("Ground")]
		[SerializeField]
		[Min(0.05f)]
		private float stepHeight = 0.4f;

		[SerializeField]
		[Range(0.3f, 0.99f)]
		private float minimumWalkableNormalY = 0.62f;

		[Header("Roaming")]
		[SerializeField]
		[Min(4f)]
		private float homeRadius = 34f;

		[SerializeField]
		[Min(0.1f)]
		private float roamSpeed = 1.45f;

		[SerializeField]
		[Min(0f)]
		private float minimumPauseSeconds = 1.2f;

		[SerializeField]
		[Min(0f)]
		private float maximumPauseSeconds = 4f;

		[SerializeField]
		[Min(2f)]
		private float minimumGrazingInterval = 14f;

		[SerializeField]
		[Min(2f)]
		private float maximumGrazingInterval = 26f;

		[SerializeField]
		[Min(1f)]
		private float minimumGrazingDuration = 4f;

		[SerializeField]
		[Min(1f)]
		private float maximumGrazingDuration = 7f;

		private readonly NetworkVariable<bool> networkTamed = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<ulong> networkRiderClientId = new NetworkVariable<ulong>(ulong.MaxValue);

		private readonly NetworkVariable<double> networkGrazingStartedAt = new NetworkVariable<double>(-1.0);

		private readonly NetworkVariable<float> networkGrazingDuration = new NetworkVariable<float>(0f);

		private readonly NetworkVariable<float> networkGrazingDepth = new NetworkVariable<float>(0f);

		private readonly RaycastHit[] groundHits = new RaycastHit[12];

		private readonly RaycastHit[] obstacleHits = new RaycastHit[16];

		private Collider[] ownColliders = Array.Empty<Collider>();

		private bool prepared;

		private bool preparedFromSave;

		private bool preparedTamed;

		private Vector3 preparedHome;

		private int preparedSeed;

		private bool serverPrimed;

		private System.Random serverRandom;

		private Vector3 homePosition;

		private WildlifePlayArea roamingPlayArea;

		private float serverYaw;

		private float serverSpeed;

		private float serverVerticalSpeed;

		private Vector3 serverGoal;

		private float pauseUntil;

		private float nextGrazingAt;

		private float nextNeighAt;

		private float lastSnortAt = float.NegativeInfinity;

		private float lastMountNeighAt = float.NegativeInfinity;

		private bool grazingWhileWalking;

		private float goalBlockedSince = float.NegativeInfinity;

		private float avoidYaw;

		private float avoidUntil = float.NegativeInfinity;

		private float diversionSign = 1f;

		private bool fleeingTornado;

		private float fleeBias;

		private CarrotFindItem carrotTarget;

		private float nextCarrotScanAt;

		private bool mealBout;

		private bool mealCanReach;

		private bool strolling;

		private Vector3 mealCenter;

		private int mealBitesLeft;

		private float mealAimYaw;

		private float mealReachableAt;

		private float nextBoutAt;

		private float nextBoutCheckAt;

		private float nextBiteAt;

		private float nextReachProbeAt;

		private float nextLooseHayScanAt;

		private float nextLooseBiteAt;

		private Vector2 rideMove;

		private float rideViewYaw;

		private bool rideGallop;

		private float lastRideInputAt = float.NegativeInfinity;

		private float mountedAt;

		private bool riderSeatConfirmed;

		private Vector3 lastSeenRiddenPosition;

		private float riddenMovedAt;

		private bool localRideActive;

		private bool ownerRidePrimed;

		private float localRideStartedAt;

		private float ownerRequestPendingUntil;

		private HorseMotionRig motionRig;

		private Transform riderFrame;

		private AudioSource hoofSource;

		private float lastHoofAt = float.NegativeInfinity;

		private float localVoiceUntil;

		private float pendingWhinnyAt = -1f;

		private CapsuleCollider hiddenRiderCapsule;

		private bool hiddenRiderCapsuleWasEnabled;

		internal const float RiderCameraBounce = 0.7f;

		public bool IsDead
		{
			get
			{
				if (base.IsSpawned)
				{
					return networkDead.Value;
				}
				return false;
			}
		}

		public byte Health => networkHealth.Value;

		bool ILivingExplosionReceiver.IsAliveForExplosion => !networkDead.Value;

		bool IAnimalToolTarget.CanReceiveToolStrike
		{
			get
			{
				if (base.IsSpawned)
				{
					return !networkDead.Value;
				}
				return false;
			}
		}

		public bool IsTamed
		{
			get
			{
				if (base.IsSpawned)
				{
					return networkTamed.Value;
				}
				return false;
			}
		}

		public bool HasRider
		{
			get
			{
				if (base.IsSpawned)
				{
					return networkRiderClientId.Value != ulong.MaxValue;
				}
				return false;
			}
		}

		public ulong RiderClientId
		{
			get
			{
				if (!base.IsSpawned)
				{
					return ulong.MaxValue;
				}
				return networkRiderClientId.Value;
			}
		}

		internal Vector3 PayoutAnchorWorld => base.transform.position + Vector3.up * (saddleLocal.y + 0.55f);

		private Matrix4x4 RiderFrameWorld
		{
			get
			{
				if (!(riderFrame != null))
				{
					return base.transform.localToWorldMatrix;
				}
				return riderFrame.localToWorldMatrix;
			}
		}

		private Vector3 SaddleWorld => RiderFrameWorld.MultiplyPoint3x4(saddleLocal);

		private Vector3 SeatRootWorld => (RiderFrameWorld * HorseRidingPose.Current.RiderRootInHorse).GetPosition();

		private Vector3 SteadySeatRootWorld => (base.transform.localToWorldMatrix * HorseRidingPose.Current.RiderRootInHorse).GetPosition();

		private Vector3 MouthWorld => base.transform.TransformPoint(new Vector3(mouthLocal.x, mouthLocal.y * 0.9f, (bodyCollider != null) ? (bodyCollider.center.z + bodyCollider.size.z * 0.5f - 0.1f) : (mouthLocal.z * 0.55f)));

		private Vector3 MealBiteDirection => Quaternion.Euler(0f, mealAimYaw, 0f) * MouthDirection(mealCenter);

		private void SpawnHealth()
		{
			LivingExplosionDamage.Register(this);
			NetworkVariable<byte> networkVariable = networkHealth;
			networkVariable.OnValueChanged = (NetworkVariable<byte>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<byte>.OnValueChangedDelegate(HandleHealthChanged));
			NetworkVariable<bool> networkVariable2 = networkDead;
			networkVariable2.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable2.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleDeadChanged));
			if (networkDead.Value)
			{
				BeginDeathPresentation();
			}
			if (base.IsServer)
			{
				networkHealth.Value = 40;
				networkDeathStartedAt.Value = -1.0;
				networkDead.Value = false;
				acceptedThrowSequenceBySource.Clear();
				damageFleeing = false;
				damageFleeUntil = float.NegativeInfinity;
				nextRespawnAttemptAt = 0f;
			}
		}

		private void DespawnHealth()
		{
			LivingExplosionDamage.Unregister(this);
			NetworkVariable<byte> networkVariable = networkHealth;
			networkVariable.OnValueChanged = (NetworkVariable<byte>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<byte>.OnValueChangedDelegate(HandleHealthChanged));
			NetworkVariable<bool> networkVariable2 = networkDead;
			networkVariable2.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable2.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleDeadChanged));
			if (hurtFlash != null)
			{
				StopCoroutine(hurtFlash);
			}
			hurtFlash = null;
			ClearHurtTint();
			if (deathPresentation != null)
			{
				StopCoroutine(deathPresentation);
			}
			deathPresentation = null;
		}

		private void ReleaseDeathPresentation()
		{
			WildlifeDeathPresentation.ReleaseFadingMaterials(deathFadingMaterials);
		}

		void ILivingExplosionReceiver.ReceiveExplosionServer(Vector3 origin)
		{
			if (base.IsSpawned && base.IsServer && !networkDead.Value)
			{
				networkHealth.Value = 0;
				PlayHorseHurtRpc(base.transform.position + Vector3.up * 1.1f, lethal: true);
				EnterDeadStateServer();
			}
		}

		bool IAnimalToolTarget.ReceiveToolStrikeServer(HayTool tool, Vector3 point, Vector3 direction, Vector3 origin)
		{
			if (AnimalToolCombat.IsWeapon(tool))
			{
				return ApplyDamageServer(AnimalToolCombat.Damage(tool), point, origin);
			}
			return false;
		}

		public bool TryApplyThrownDamageServer(in ThrownDamageHit hit)
		{
			if (!base.IsSpawned || !base.IsServer || networkDead.Value || !hit.IsValid || hit.RelativeSpeed < 1.25f)
			{
				return false;
			}
			int instanceID = hit.Source.GetInstanceID();
			if (acceptedThrowSequenceBySource.TryGetValue(instanceID, out var value) && value == hit.ThrowSequence)
			{
				return false;
			}
			acceptedThrowSequenceBySource[instanceID] = hit.ThrowSequence;
			return ApplyDamageServer(HorseDamageRules.ResolveThrownDamage(hit.Kind), hit.Point, hit.Origin);
		}

		internal bool TryApplySnakeBiteDamageServer(int damage, Vector3 biteOrigin)
		{
			return ApplyDamageServer(damage, base.transform.position + Vector3.up * 0.7f, biteOrigin);
		}

		private void OnCollisionEnter(Collision collision)
		{
			if (!base.IsServer || !base.IsSpawned || networkDead.Value || collision == null || collision.collider == null || collision.rigidbody == null)
			{
				return;
			}
			IThrownDamageSource componentInParent = collision.collider.GetComponentInParent<IThrownDamageSource>();
			if (componentInParent != null)
			{
				Vector3 point = ((collision.contactCount > 0) ? collision.GetContact(0).point : collision.collider.bounds.center);
				if (componentInParent.TryCreateThrownDamageHitServer(collision.relativeVelocity.magnitude, point, out var hit))
				{
					TryApplyThrownDamageServer(in hit);
				}
			}
		}

		private bool ApplyDamageServer(int damage, Vector3 point, Vector3 origin)
		{
			if (!base.IsSpawned || !base.IsServer || networkDead.Value || damage <= 0)
			{
				return false;
			}
			byte b = HorseDamageRules.Apply(networkHealth.Value, damage);
			if (b == networkHealth.Value)
			{
				return false;
			}
			networkHealth.Value = b;
			PlayHorseHurtRpc(point, b == 0);
			if (b == 0)
			{
				EnterDeadStateServer();
			}
			else
			{
				BeginDamageReactionServer(origin);
			}
			return true;
		}

		private void BeginDamageReactionServer(Vector3 origin)
		{
			float unscaledTime = Time.unscaledTime;
			CancelGrazingServer();
			EndHaystackBoutServer(unscaledTime, finished: false);
			if (HorseDamageRules.FleesWhenHurt(networkTamed.Value, networkRiderClientId.Value != ulong.MaxValue))
			{
				damageSource = origin;
				damageFleeUntil = unscaledTime + 5.5f;
				damageFleeing = true;
				damageFleeBias = ((serverRandom != null) ? Mathf.Lerp(-14f, 14f, (float)serverRandom.NextDouble()) : 0f);
			}
		}

		private bool TryResolveDamageFleeYawServer(out float yaw)
		{
			yaw = serverYaw;
			if (!damageFleeing)
			{
				return false;
			}
			float unscaledTime = Time.unscaledTime;
			if (unscaledTime >= damageFleeUntil)
			{
				damageFleeing = false;
				ChooseWanderingGoalServer();
				pauseUntil = unscaledTime + 1.5f;
				return false;
			}
			Vector3 direction = PigNpcNavigationPolicy.ResolveFleeHeading(body.position, damageSource, Quaternion.Euler(0f, serverYaw, 0f) * Vector3.forward, damageFleeBias);
			yaw = ((unscaledTime < avoidUntil) ? avoidYaw : YawOf(direction, serverYaw));
			return true;
		}

		private void EnterDeadStateServer()
		{
			if (!networkDead.Value)
			{
				if (networkRiderClientId.Value != ulong.MaxValue)
				{
					TryResolvePlayer(networkRiderClientId.Value, out var player);
					DismountServer(player);
				}
				CancelGrazingServer();
				EndHaystackBoutServer(Time.unscaledTime, finished: false);
				damageFleeing = false;
				serverSpeed = 0f;
				nextRespawnAttemptAt = 0f;
				networkDeathStartedAt.Value = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
				networkDead.Value = true;
			}
		}

		private void TickDeadServer(float now)
		{
			if (!(now < nextRespawnAttemptAt) && !(ResolveDeathElapsedSeconds() < 4.8f))
			{
				nextRespawnAttemptAt = now + 2f;
				HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
				if (activeServerDirector != null)
				{
					HorsePopulationRuntime.RespawnAfterDeathServer(this, activeServerDirector);
				}
			}
		}

		private float ResolveDeathElapsedSeconds()
		{
			if (!networkDead.Value || networkDeathStartedAt.Value < 0.0)
			{
				return 0f;
			}
			double num = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
			return Mathf.Max(0f, (float)(num - networkDeathStartedAt.Value));
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server, Delivery = RpcDelivery.Unreliable)]
		private void PlayHorseHurtRpc(Vector3 point, bool lethal)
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
					InvokePermission = RpcInvokePermission.Server,
					Delivery = RpcDelivery.Unreliable
				};
				RpcParams rpcParams = default;
				FastBufferWriter bufferWriter = __beginSendRpc(1209060601u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in point);
				bufferWriter.WriteValueSafe(in lethal, default(FastBufferWriter.ForPrimitives));
				__endSendRpc(ref bufferWriter, 1209060601u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				GameplayVfxRouter.PlayWildlifeDamage(base.transform, point, lethal);
				if (!lethal && !(Time.unscaledTime < nextHurtVoiceAt))
				{
					nextHurtVoiceAt = Time.unscaledTime + 1.1f;
					PlayHorseCryLocal(death: false);
				}
			}
		}

		private void PlayHorseCryLocal(bool death)
		{
			AudioClip audioClip = AuthoredClipSfx.Pick(death ? HorseAudio.Whinnies : HorseAudio.Neighs);
			if (!(audioClip == null))
			{
				float num = (death ? 0.78f : UnityEngine.Random.Range(1.04f, 1.14f));
				float volume = (death ? 0.62f : 0.85f);
				AuthoredClipSfx.PlayAttached(audioClip, base.transform, volume, num, 2f, 36f);
				localVoiceUntil = Mathf.Max(localVoiceUntil, Time.unscaledTime + audioClip.length / num);
			}
		}

		private void HandleHealthChanged(byte previous, byte current)
		{
			if (current < previous && !networkDead.Value && base.isActiveAndEnabled)
			{
				if (hurtFlash != null)
				{
					StopCoroutine(hurtFlash);
				}
				hurtFlash = StartCoroutine(PlayHurtFlash());
			}
		}

		private void HandleDeadChanged(bool previous, bool current)
		{
			if (!(!current | previous))
			{
				GameplayVfxRouter.Play(GameplayVfxEvent.PigDeathBurst, base.transform.position + Vector3.up * 1.1f, Vector3.up, 1.5f);
				PlayHorseCryLocal(death: true);
				BeginDeathPresentation();
			}
		}

		private IEnumerator PlayHurtFlash()
		{
			PrepareHurtTargets();
			float startedAt = Time.unscaledTime;
			while (!networkDead.Value)
			{
				float num = (Time.unscaledTime - startedAt) / 0.28f;
				if (num >= 1f)
				{
					break;
				}
				ApplyHurtTint(0.9f * (1f - Mathf.SmoothStep(0f, 1f, num)));
				yield return null;
			}
			ClearHurtTint();
			hurtFlash = null;
		}

		private void PrepareHurtTargets()
		{
			ClearHurtTint();
			Renderer[] array = CollectBodyRenderers();
			foreach (Renderer renderer in array)
			{
				Material[] sharedMaterials = renderer.sharedMaterials;
				for (int j = 0; j < sharedMaterials.Length; j++)
				{
					Material material = sharedMaterials[j];
					if (!(material == null))
					{
						int num = (material.HasProperty(BaseColorId) ? BaseColorId : (material.HasProperty(ColorId) ? ColorId : (-1)));
						if (num >= 0)
						{
							hurtTargets.Add((renderer, j, num, material.GetColor(num)));
						}
					}
				}
			}
		}

		private void ApplyHurtTint(float strength)
		{
			if (hurtBlock == null)
			{
				hurtBlock = new MaterialPropertyBlock();
			}
			foreach (var hurtTarget in hurtTargets)
			{
				if (!(hurtTarget.renderer == null))
				{
					Color b = new Color(HurtTint.r, HurtTint.g, HurtTint.b, hurtTarget.color.a);
					hurtTarget.renderer.GetPropertyBlock(hurtBlock, hurtTarget.slot);
					hurtBlock.SetColor(hurtTarget.property, Color.Lerp(hurtTarget.color, b, strength));
					hurtTarget.renderer.SetPropertyBlock(hurtBlock, hurtTarget.slot);
					hurtBlock.Clear();
				}
			}
		}

		private void ClearHurtTint()
		{
			foreach (var hurtTarget in hurtTargets)
			{
				if (hurtTarget.renderer != null)
				{
					hurtTarget.renderer.SetPropertyBlock(null, hurtTarget.slot);
				}
			}
			hurtTargets.Clear();
		}

		private void BeginDeathPresentation()
		{
			Collider[] array = ownColliders;
			foreach (Collider collider in array)
			{
				if (collider != null && !collider.isTrigger)
				{
					collider.enabled = false;
				}
			}
			if (hurtFlash != null)
			{
				StopCoroutine(hurtFlash);
			}
			hurtFlash = null;
			ClearHurtTint();
			if (deathPresentation == null && base.isActiveAndEnabled)
			{
				deathPresentation = StartCoroutine(PlayDeathPresentation());
			}
		}

		private IEnumerator PlayDeathPresentation()
		{
			Renderer[] renderers = CollectBodyRenderers();
			WildlifeDeathPresentation.PrepareFadingMaterials(renderers, deathFadingMaterials);
			Transform root = visualRoot;
			Vector3 restPosition = ((root != null) ? root.localPosition : Vector3.zero);
			Quaternion restRotation = ((root != null) ? root.localRotation : Quaternion.identity);
			float side = (((base.NetworkObjectId & 1) == 0L) ? 1f : (-1f));
			float halfWidth = ((bodyCollider != null) ? (bodyCollider.size.x * 0.5f) : 0.35f);
			while (true)
			{
				float elapsedSeconds = ResolveDeathElapsedSeconds();
				float num = WildlifeDeathPresentation.ResolveFade01(elapsedSeconds, 4.8f, 1f);
				WildlifeDeathPresentation.ApplyTintAndFade(deathFadingMaterials, CorpseTint, 0.94f, num);
				if (root != null)
				{
					float num2 = HorseDamageRules.ResolveTopple01(elapsedSeconds) * 84f;
					root.localRotation = restRotation * Quaternion.Euler(0f, 0f, num2 * side);
					root.localPosition = restPosition + Vector3.up * (halfWidth * Mathf.Sin(num2 * (MathF.PI / 180f)) - 0.3f * Mathf.SmoothStep(0f, 1f, num));
				}
				if (num >= 1f)
				{
					break;
				}
				yield return null;
			}
			Renderer[] array = renderers;
			foreach (Renderer renderer in array)
			{
				if (renderer != null)
				{
					renderer.enabled = false;
				}
			}
			deathPresentation = null;
		}

		private Renderer[] CollectBodyRenderers()
		{
			Renderer[] array = ((visualRoot != null) ? visualRoot : base.transform).GetComponentsInChildren<Renderer>(includeInactive: true);
			int num = 0;
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i] != null && array[i].enabled)
				{
					array[num++] = array[i];
				}
			}
			if (num < array.Length)
			{
				Array.Resize(ref array, num);
			}
			return array;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetTrampleRegistry()
		{
			TrampledAtByClient.Clear();
		}

		private void TickTrampleServer(float dt, float now)
		{
			if (!base.IsServer || bodyCollider == null)
			{
				return;
			}
			Vector3 position;
			Quaternion quaternion;
			float num;
			if (base.IsOwner)
			{
				trampleSampled = false;
				position = body.position;
				quaternion = Quaternion.Euler(0f, serverYaw, 0f);
				num = serverSpeed;
			}
			else
			{
				position = base.transform.position;
				quaternion = Quaternion.Euler(0f, base.transform.eulerAngles.y, 0f);
				trampleVelocity = (trampleSampled ? HorseTramplePolicy.SmoothVelocity(trampleVelocity, position - trampleLastPosition, dt) : Vector3.zero);
				trampleSampled = true;
				trampleLastPosition = position;
				num = Vector3.Dot(trampleVelocity, quaternion * Vector3.forward);
			}
			if (!HorseTramplePolicy.IsFastEnough(num))
			{
				return;
			}
			Vector3 lossyScale = base.transform.lossyScale;
			Vector3 vector = Vector3.Scale(bodyCollider.center, lossyScale);
			Vector3 vector2 = Vector3.Scale(bodyCollider.size * 0.5f, new Vector3(Mathf.Abs(lossyScale.x), Mathf.Abs(lossyScale.y), Mathf.Abs(lossyScale.z)));
			float num2 = ResolveTrampleFront(vector.z + vector2.z);
			float reach = HorseTramplePolicy.ResolveReach(num);
			Quaternion quaternion2 = Quaternion.Inverse(quaternion);
			ulong value = networkRiderClientId.Value;
			PhysicsPlayerController.CopySpawnedPlayers(TramplePlayers);
			for (int i = 0; i < TramplePlayers.Count; i++)
			{
				PhysicsPlayerController physicsPlayerController = TramplePlayers[i];
				if (physicsPlayerController == null || physicsPlayerController.gameObject.scene != base.gameObject.scene)
				{
					continue;
				}
				CapsuleCollider component = physicsPlayerController.GetComponent<CapsuleCollider>();
				PlayerVitals component2 = physicsPlayerController.GetComponent<PlayerVitals>();
				if (component == null || !component.enabled || component2 == null || !component2.IsSpawned)
				{
					continue;
				}
				ulong ownerClientId = physicsPlayerController.OwnerClientId;
				bool isDown = component2.IsDowned || component2.IsDead || physicsPlayerController.IsCollapsed;
				bool isUnavailable = physicsPlayerController.IsBodyHeldKinematic || physicsPlayerController.IsExternallyDriven || physicsPlayerController.IsDeveloperSpectator || physicsPlayerController.IsAdminFlying || physicsPlayerController.IsOnRescueRope || FindRiddenBy(ownerClientId) != null;
				float lastTrampledAt = (TrampledAtByClient.TryGetValue(ownerClientId, out var value2) ? value2 : float.NegativeInfinity);
				if (HorseTramplePolicy.MayTrample(num, ownerClientId == value, isDown, isUnavailable, now, lastTrampledAt))
				{
					Transform transform = component.transform;
					Vector3 lossyScale2 = transform.lossyScale;
					float num3 = component.radius * Mathf.Max(Mathf.Abs(lossyScale2.x), Mathf.Abs(lossyScale2.z));
					float num4 = Mathf.Max(num3, component.height * 0.5f * Mathf.Abs(lossyScale2.y));
					Vector3 axis = quaternion2 * (transform.TransformPoint(component.center) - position);
					if (HorseTramplePolicy.IsInPath(axis, num3, axis.y - num4, axis.y + num4, vector, vector2, num2, reach) && HasClearTrampleLineServer(physicsPlayerController, position, quaternion, vector, vector2, axis, num4 - num3))
					{
						TrampleServer(physicsPlayerController, component2, position, quaternion, vector, vector2, Mathf.Min(num2, axis.z), axis, num, now);
					}
				}
			}
			TramplePlayers.Clear();
		}

		private float ResolveTrampleFront(float boxFront)
		{
			if (float.IsFinite(trampleFront))
			{
				return Mathf.Max(boxFront, trampleFront);
			}
			float num = boxFront;
			Matrix4x4 inverse = Matrix4x4.TRS(base.transform.position, Quaternion.Euler(0f, base.transform.eulerAngles.y, 0f), Vector3.one).inverse;
			Collider[] array = ownColliders;
			foreach (Collider collider in array)
			{
				if (collider == null || !collider.enabled || collider.isTrigger)
				{
					continue;
				}
				Matrix4x4 matrix4x = inverse * collider.transform.localToWorldMatrix;
				Vector3 lossyScale = collider.transform.lossyScale;
				if (!(collider is BoxCollider boxCollider))
				{
					if (!(collider is CapsuleCollider capsuleCollider))
					{
						if (collider is SphereCollider sphereCollider)
						{
							num = Mathf.Max(num, matrix4x.MultiplyPoint3x4(sphereCollider.center).z + sphereCollider.radius * Mathf.Max(Mathf.Abs(lossyScale.x), Mathf.Abs(lossyScale.y), Mathf.Abs(lossyScale.z)));
						}
					}
					else
					{
						Vector3 vector = ((capsuleCollider.direction == 0) ? Vector3.right : ((capsuleCollider.direction == 1) ? Vector3.up : Vector3.forward)) * Mathf.Max(0f, capsuleCollider.height * 0.5f - capsuleCollider.radius);
						float num2 = capsuleCollider.radius * Mathf.Max(Mathf.Abs(lossyScale.x), Mathf.Abs(lossyScale.y), Mathf.Abs(lossyScale.z));
						num = Mathf.Max(num, matrix4x.MultiplyPoint3x4(capsuleCollider.center + vector).z + num2);
						num = Mathf.Max(num, matrix4x.MultiplyPoint3x4(capsuleCollider.center - vector).z + num2);
					}
				}
				else
				{
					for (int j = 0; j < 8; j++)
					{
						Vector3 b = new Vector3(((j & 1) == 0) ? (-0.5f) : 0.5f, ((j & 2) == 0) ? (-0.5f) : 0.5f, ((j & 4) == 0) ? (-0.5f) : 0.5f);
						num = Mathf.Max(num, matrix4x.MultiplyPoint3x4(boxCollider.center + Vector3.Scale(boxCollider.size, b)).z);
					}
				}
			}
			trampleFront = num;
			return num;
		}

		private bool HasClearTrampleLineServer(PhysicsPlayerController player, Vector3 origin, Quaternion heading, Vector3 center, Vector3 half, Vector3 axis, float axisHalfLength)
		{
			Vector3 vector = new Vector3(center.x, center.y + half.y * 0.25f, center.z + half.z * 0.5f);
			Vector3 vector2 = new Vector3(axis.x, Mathf.Clamp(vector.y, axis.y - axisHalfLength, axis.y + axisHalfLength), axis.z);
			Vector3 origin2 = origin + heading * vector;
			Vector3 vector3 = heading * (vector2 - vector);
			float magnitude = vector3.magnitude;
			if (magnitude < 0.01f)
			{
				return true;
			}
			int num = Physics.RaycastNonAlloc(origin2, vector3 / magnitude, TrampleLineHits, magnitude, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore);
			for (int i = 0; i < num; i++)
			{
				Collider collider = TrampleLineHits[i].collider;
				if (!(collider == null) && !collider.transform.IsChildOf(player.transform) && IsHardObstacleServer(collider, TrampleLineHits[i].normal))
				{
					return false;
				}
			}
			return true;
		}

		private void TrampleServer(PhysicsPlayerController player, PlayerVitals vitals, Vector3 origin, Quaternion heading, Vector3 center, Vector3 half, float hitZ, Vector3 axis, float speed, float now)
		{
			ulong ownerClientId = player.OwnerClientId;
			TrampledAtByClient[ownerClientId] = now;
			Vector3 vector = origin + heading * new Vector3(Mathf.Clamp(axis.x, center.x - half.x, center.x + half.x), center.y + half.y * 0.25f, hitZ);
			int num;
			using (RoyaleHarm.By(networkRiderClientId.Value))
			{
				num = vitals.ApplyDamageServer(100, vector);
			}
			if (num > 0 && vitals.IsDowned)
			{
				player.ServerCommandRagdollLaunch(HorseTramplePolicy.ResolveKnockback(heading * Vector3.forward, axis.x - center.x, speed), 10f);
				bool flag = networkRiderClientId.Value != ulong.MaxValue;
				Debug.Log(string.Format("[HorseTrample] horse {0} ({1}) at {2:0.0} m/s knocked out client {3}", base.NetworkObjectId, flag ? "ridden" : "wild", speed, ownerClientId));
				HorseTrampledRpc(vector, ownerClientId);
			}
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
		private void HorseTrampledRpc(Vector3 contact, ulong victimClientId)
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
				FastBufferWriter bufferWriter = __beginSendRpc(91541028u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in contact);
				BytePacker.WriteValueBitPacked(bufferWriter, victimClientId);
				__endSendRpc(ref bufferWriter, 91541028u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			GameplayEventSfx.PlayWorld(GameplaySfxEvent.BodyImpact, contact, 0.84f, 1.2f);
			PlayVoiceLocal(1, -1, rustle: false);
			if (!(base.NetworkManager == null) && base.NetworkManager.LocalClientId == victimClientId)
			{
				if (!base.IsServer)
				{
					Debug.Log($"[HorseTrample] trampled by horse {base.NetworkObjectId}");
				}
				UnityEngine.Object.FindFirstObjectByType<ProductionCanvasView>(FindObjectsInactive.Include)?.SetNeedleDeathNote(GameLocalization.Text("Trampled by a horse!"), 6f);
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetRegistry()
		{
			SpawnedHorses.Clear();
		}

		internal void ConfigureBeforeSpawnServer(Vector3 home, int seed, bool tamed, bool fromSave)
		{
			if (base.IsSpawned)
			{
				throw new InvalidOperationException("The horse population must configure a horse before spawning it.");
			}
			preparedHome = home;
			preparedSeed = seed;
			preparedTamed = tamed;
			preparedFromSave = fromSave;
			prepared = true;
		}

		internal NeedleHorseSaveData CaptureSaveServer()
		{
			Vector3 position = base.transform.position;
			bool flag = HorseSavePolicy.IsFinite(position);
			bool value = networkDead.Value;
			Vector3 vector = (serverPrimed ? homePosition : position);
			float y = base.transform.eulerAngles.y;
			return new NeedleHorseSaveData
			{
				position = (flag ? position : Vector3.zero),
				yaw = (float.IsFinite(y) ? y : 0f),
				home = (HorseSavePolicy.IsFinite(vector) ? vector : (flag ? position : Vector3.zero)),
				tamed = (networkTamed.Value && !value),
				respawn = (!flag | value)
			};
		}

		internal static void CopySpawnedHorses(List<HorseNpcItem> destination)
		{
			if (destination == null)
			{
				return;
			}
			destination.Clear();
			foreach (HorseNpcItem spawnedHorse in SpawnedHorses)
			{
				if (spawnedHorse != null && spawnedHorse.IsSpawned)
				{
					destination.Add(spawnedHorse);
				}
			}
		}

		internal static HorseNpcItem FindRiddenBy(ulong clientId)
		{
			if (clientId == ulong.MaxValue)
			{
				return null;
			}
			foreach (HorseNpcItem spawnedHorse in SpawnedHorses)
			{
				if (spawnedHorse != null && spawnedHorse.IsSpawned && spawnedHorse.networkRiderClientId.Value == clientId)
				{
					return spawnedHorse;
				}
			}
			return null;
		}

		public static bool IsPlayerRiding(PhysicsPlayerController player)
		{
			if (player != null && player.IsSpawned)
			{
				return FindRiddenBy(player.OwnerClientId) != null;
			}
			return false;
		}

		internal static bool TryGetRiderFrame(PhysicsPlayerController player, out Matrix4x4 frame)
		{
			HorseNpcItem horseNpcItem = ((player != null && player.IsSpawned) ? FindRiddenBy(player.OwnerClientId) : null);
			frame = ((horseNpcItem != null) ? horseNpcItem.RiderFrameWorld : Matrix4x4.identity);
			return horseNpcItem != null;
		}

		private void Awake()
		{
			ResolveReferences();
			NetworkTransform component = GetComponent<NetworkTransform>();
			if (component != null)
			{
				component.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
			}
			ownColliders = GetComponentsInChildren<Collider>(includeInactive: true);
			motionRig = HorseMotionRig.Create(proceduralVisual, base.transform);
			if (motionRig != null)
			{
				riderFrame = new GameObject("Horse rider frame").transform;
				riderFrame.SetParent(motionRig.BodyJoint, worldPositionStays: false);
				riderFrame.SetPositionAndRotation(base.transform.position, base.transform.rotation);
			}
			if (saddleVisual != null && motionRig != null)
			{
				saddleVisual.transform.SetParent(motionRig.BodyJoint, worldPositionStays: true);
			}
			if (motionRig != null)
			{
				motionRig.HoofPlanted += HandleHoofPlanted;
			}
		}

		private void ResolveReferences()
		{
			if (body == null)
			{
				body = GetComponent<Rigidbody>();
			}
			if (bodyCollider == null)
			{
				bodyCollider = GetComponent<BoxCollider>();
			}
			if (visualRoot == null)
			{
				visualRoot = base.transform.Find("VisualRoot");
			}
			if (proceduralVisual == null && visualRoot != null && visualRoot.childCount > 0)
			{
				proceduralVisual = visualRoot.GetChild(0);
			}
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			AlphaUnreliableDeltas.Apply(this);
			if (!SpawnedHorses.Contains(this))
			{
				SpawnedHorses.Add(this);
			}
			NetworkVariable<bool> networkVariable = networkTamed;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleTamedChanged));
			NetworkVariable<ulong> networkVariable2 = networkRiderClientId;
			networkVariable2.OnValueChanged = (NetworkVariable<ulong>.OnValueChangedDelegate)Delegate.Combine(networkVariable2.OnValueChanged, new NetworkVariable<ulong>.OnValueChangedDelegate(HandleRiderChanged));
			ApplySaddlePresentation(networkTamed.Value);
			SpawnHealth();
			if (body != null)
			{
				body.isKinematic = true;
				body.useGravity = false;
				body.interpolation = (base.IsServer ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None);
			}
			if (!base.IsServer)
			{
				return;
			}
			base.NetworkObject.DontDestroyWithOwner = true;
			homePosition = (prepared ? preparedHome : base.transform.position);
			roamingPlayArea = WildlifePlayArea.Capture(homePosition, 70f);
			serverRandom = new System.Random(prepared ? preparedSeed : ((int)base.NetworkObjectId * 486187739));
			diversionSign = ((serverRandom.NextDouble() < 0.5) ? (-1f) : 1f);
			networkTamed.Value = prepared && preparedTamed;
			ApplySaddlePresentation(networkTamed.Value);
			networkRiderClientId.Value = ulong.MaxValue;
			networkGrazingStartedAt.Value = -1.0;
			serverYaw = base.transform.eulerAngles.y;
			serverSpeed = 0f;
			serverVerticalSpeed = 0f;
			float unscaledTime = Time.unscaledTime;
			nextGrazingAt = unscaledTime + Mathf.Lerp(minimumGrazingInterval, maximumGrazingInterval, (float)serverRandom.NextDouble());
			nextBoutAt = unscaledTime + 2f + (float)serverRandom.NextDouble() * 4f;
			nextNeighAt = unscaledTime + 15f + (float)serverRandom.NextDouble() * 40f;
			pauseUntil = unscaledTime + 0.5f;
			Vector3 position = base.transform.position;
			if (body != null)
			{
				if (TrySampleGroundServer(position, position.y, out var ground, out var _) && (!preparedFromSave || position.y < ground))
				{
					position.y = ground;
				}
				base.transform.position = position;
				body.position = position;
			}
			ChooseWanderingGoalServer();
			serverPrimed = true;
		}

		public override void OnNetworkDespawn()
		{
			if (base.IsServer && networkRiderClientId.Value != ulong.MaxValue && TryResolvePlayer(networkRiderClientId.Value, out var player))
			{
				player.ServerCommandSeatState(seated: false, ResolveDismountPositionServer(player), player.ReplicatedViewYaw);
			}
			RestoreRiderCapsule();
			NetworkVariable<bool> networkVariable = networkTamed;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleTamedChanged));
			NetworkVariable<ulong> networkVariable2 = networkRiderClientId;
			networkVariable2.OnValueChanged = (NetworkVariable<ulong>.OnValueChangedDelegate)Delegate.Remove(networkVariable2.OnValueChanged, new NetworkVariable<ulong>.OnValueChangedDelegate(HandleRiderChanged));
			DespawnHealth();
			SpawnedHorses.Remove(this);
			localRideActive = false;
			base.OnNetworkDespawn();
		}

		public override void OnDestroy()
		{
			SpawnedHorses.Remove(this);
			RestoreRiderCapsule();
			ReleaseDeathPresentation();
			base.OnDestroy();
		}

		public override void OnGainedOwnership()
		{
			base.OnGainedOwnership();
			if (base.IsOwner)
			{
				serverYaw = base.transform.eulerAngles.y;
				serverSpeed = 0f;
				serverVerticalSpeed = 0f;
				if (body != null)
				{
					body.position = base.transform.position;
					body.rotation = Quaternion.Euler(0f, serverYaw, 0f);
					body.interpolation = RigidbodyInterpolation.Interpolate;
				}
				if (!base.IsServer)
				{
					roamingPlayArea = WildlifePlayArea.Capture(base.transform.position, 70f);
					ownerRidePrimed = true;
				}
			}
		}

		public override void OnLostOwnership()
		{
			base.OnLostOwnership();
			ownerRidePrimed = false;
			if (body != null)
			{
				body.interpolation = RigidbodyInterpolation.None;
			}
		}

		private void HandleTamedChanged(bool previous, bool current)
		{
			ApplySaddlePresentation(current);
		}

		private void HandleRiderChanged(ulong previous, ulong current)
		{
			RestoreRiderCapsule();
			ownerRequestPendingUntil = 0f;
		}

		private void ApplySaddlePresentation(bool tamed)
		{
			if (saddleVisual != null && saddleVisual.activeSelf != tamed)
			{
				saddleVisual.SetActive(tamed);
			}
		}

		public static bool TryDismountOwner(PhysicsPlayerController player)
		{
			if (player == null || !player.IsOwner)
			{
				return false;
			}
			HorseNpcItem horseNpcItem = FindRiddenBy(player.OwnerClientId);
			if (horseNpcItem == null)
			{
				return false;
			}
			if (Time.unscaledTime >= horseNpcItem.ownerRequestPendingUntil)
			{
				horseNpcItem.ownerRequestPendingUntil = Time.unscaledTime + 0.5f;
				horseNpcItem.RequestDismountServerRpc();
			}
			return true;
		}

		public static bool TryHandleAimedOwner(PhysicsPlayerController player)
		{
			HorseNpcItem horseNpcItem = FindAimedOwner(player);
			if (horseNpcItem == null)
			{
				return false;
			}
			if (Time.unscaledTime < horseNpcItem.ownerRequestPendingUntil)
			{
				return true;
			}
			if (!horseNpcItem.IsTamed)
			{
				if (!LocalHoldsCarrot(player))
				{
					GameplayEventSfx.PlayUiDenied();
					return true;
				}
				horseNpcItem.ownerRequestPendingUntil = Time.unscaledTime + 0.5f;
				horseNpcItem.PlayEatLocal();
				horseNpcItem.RequestTameServerRpc();
				return true;
			}
			if (horseNpcItem.HasRider)
			{
				GameplayEventSfx.PlayUiDenied();
				return true;
			}
			horseNpcItem.ownerRequestPendingUntil = Time.unscaledTime + 0.75f;
			horseNpcItem.RequestMountServerRpc();
			return true;
		}

		public static bool LocalHoldsCarrot(PhysicsPlayerController player)
		{
			if (FullGameFeatures.Enabled && player != null && player.IsOwner && HaystackDirector.ActiveLocalDirector != null)
			{
				return HaystackDirector.ActiveLocalDirector.GetEquippedTool(player.OwnerClientId) == HayTool.Carrot;
			}
			return false;
		}

		public static HorseNpcItem FindAimedOwner(PhysicsPlayerController player)
		{
			if (player == null || !player.IsOwner || !player.AcceptGameplayInput || player.ViewCamera == null || SpawnedHorses.Count == 0 || IsPlayerRiding(player))
			{
				return null;
			}
			Transform transform = player.ViewCamera.transform;
			int num = Physics.RaycastNonAlloc(transform.position, transform.forward, AimHits, 3.6f, -1, QueryTriggerInteraction.Ignore);
			float num2 = float.PositiveInfinity;
			HorseNpcItem horseNpcItem = null;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = AimHits[i];
				if (!(raycastHit.collider == null) && !raycastHit.collider.transform.IsChildOf(player.transform) && !(raycastHit.distance >= num2))
				{
					num2 = raycastHit.distance;
					horseNpcItem = raycastHit.collider.GetComponentInParent<HorseNpcItem>();
				}
			}
			if (!(horseNpcItem != null) || !horseNpcItem.IsSpawned || horseNpcItem.IsDead)
			{
				return null;
			}
			return horseNpcItem;
		}

		private void Update()
		{
			if (!base.IsSpawned || base.NetworkManager == null)
			{
				return;
			}
			ulong value = networkRiderClientId.Value;
			if (value == ulong.MaxValue || base.NetworkManager.LocalClientId != value)
			{
				localRideActive = false;
				rideMove = Vector2.zero;
				return;
			}
			PhysicsPlayerController physicsPlayerController = ((base.NetworkManager.LocalClient?.PlayerObject != null) ? base.NetworkManager.LocalClient.PlayerObject.GetComponent<PhysicsPlayerController>() : null);
			if (!(physicsPlayerController == null))
			{
				if (!localRideActive)
				{
					localRideActive = true;
					localRideStartedAt = Time.unscaledTime;
				}
				LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
				Keyboard current = Keyboard.current;
				bool acceptGameplayInput = physicsPlayerController.AcceptGameplayInput;
				Vector2 vector = ((!acceptGameplayInput) ? Vector2.zero : ((instance != null) ? instance.ReadMovementVector() : ReadFallbackMovement(current)));
				bool flag = acceptGameplayInput && IsPressed(instance, GameBindingAction.Sprint, current?.leftShiftKey);
				if (acceptGameplayInput && Time.unscaledTime - localRideStartedAt > 0.35f && WasPressed(instance, GameBindingAction.Jump, current?.spaceKey) && Time.unscaledTime >= ownerRequestPendingUntil)
				{
					ownerRequestPendingUntil = Time.unscaledTime + 0.5f;
					RequestDismountServerRpc();
				}
				rideMove = Vector2.ClampMagnitude(vector, 1f);
				rideViewYaw = Mathf.Repeat(physicsPlayerController.OwnerYaw, 360f);
				rideGallop = flag;
				lastRideInputAt = Time.unscaledTime;
			}
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestTameServerRpc(RpcParams rpcParams = default(RpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcParams rpcParams2 = rpcParams;
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Everyone
				};
				FastBufferWriter bufferWriter = __beginSendRpc(950886617u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				__endSendRpc(ref bufferWriter, 950886617u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				ulong senderClientId = rpcParams.Receive.SenderClientId;
				HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
				if (base.IsServer && base.IsSpawned && !networkTamed.Value && !networkDead.Value && !(activeServerDirector == null) && activeServerDirector.TryFeedCarrotToHorseServer(senderClientId, this))
				{
					networkTamed.Value = true;
					ApplySaddlePresentation(tamed: true);
					ChooseWanderingGoalServer();
					BeginGrazingServer(2.8f, 36f, keepWalking: false);
					PlayEatSoundServer(senderClientId, fed: true);
					HorseTamedRpc();
				}
			}
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestMountServerRpc(RpcParams rpcParams = default(RpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcParams rpcParams2 = rpcParams;
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Everyone
				};
				FastBufferWriter bufferWriter = __beginSendRpc(2683788124u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				__endSendRpc(ref bufferWriter, 2683788124u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				TryMountServer(rpcParams.Receive.SenderClientId);
			}
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestDismountServerRpc(RpcParams rpcParams = default(RpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcParams rpcParams2 = rpcParams;
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Everyone
				};
				FastBufferWriter bufferWriter = __beginSendRpc(3380006351u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				__endSendRpc(ref bufferWriter, 3380006351u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				ulong senderClientId = rpcParams.Receive.SenderClientId;
				if (base.IsServer && networkRiderClientId.Value == senderClientId)
				{
					TryResolvePlayer(senderClientId, out var player);
					DismountServer(player);
				}
			}
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
		private void HorseTamedRpc()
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
				FastBufferWriter bufferWriter = __beginSendRpc(2573114318u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
				__endSendRpc(ref bufferWriter, 2573114318u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				UnityEngine.Object.FindFirstObjectByType<ProductionCanvasView>()?.ShowGameplayNotice(GameLocalization.Text("Horse tamed! Anyone can ride it now."), MinimalUiIcons.Get("Unlock"));
				pendingWhinnyAt = Time.unscaledTime + 0.55f;
			}
		}

		private void PlayEatSoundServer(ulong predictingClient = ulong.MaxValue, bool fed = false)
		{
			float unscaledTime = Time.unscaledTime;
			bool flag = fed || HorseAudio.IsDue(unscaledTime, lastSnortAt, 4f);
			if (flag)
			{
				lastSnortAt = unscaledTime;
			}
			PlayHorseVoiceRpc((byte)(flag ? 1 : 0), (byte)serverRandom.Next(0, 3), rustle: true, predictingClient);
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server, Delivery = RpcDelivery.Unreliable)]
		private void PlayHorseVoiceRpc(byte kind, byte variant, bool rustle, ulong predictingClient = ulong.MaxValue)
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
					InvokePermission = RpcInvokePermission.Server,
					Delivery = RpcDelivery.Unreliable
				};
				RpcParams rpcParams = default;
				FastBufferWriter bufferWriter = __beginSendRpc(3420102818u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in kind, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in variant, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in rustle, default(FastBufferWriter.ForPrimitives));
				BytePacker.WriteValueBitPacked(bufferWriter, predictingClient);
				__endSendRpc(ref bufferWriter, 3420102818u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (!(base.NetworkManager != null) || base.NetworkManager.LocalClientId != predictingClient)
				{
					PlayVoiceLocal(kind, variant, rustle);
				}
			}
		}

		private void PlayEatLocal()
		{
			PlayVoiceLocal(1, -1, rustle: true);
		}

		private void PlayVoiceLocal(byte kind, int variant, bool rustle)
		{
			if (rustle)
			{
				GameplayEventSfx.PlayAttached(GameplaySfxEvent.HayBalePickup, base.transform, 0.92f, 0.4f);
			}
			if (kind == 0)
			{
				return;
			}
			float unscaledTime = Time.unscaledTime;
			if (kind != 2 || !(unscaledTime < localVoiceUntil))
			{
				AudioClip audioClip = HorseAudio.ResolveClip(kind, variant);
				if (!(audioClip == null))
				{
					float num = ((kind == 1) ? UnityEngine.Random.Range(0.95f, 1.05f) : 1f);
					AuthoredClipSfx.PlayAttached(audioClip, base.transform, HorseAudio.ResolveVoiceVolume(kind), num, 2f, 36f);
					localVoiceUntil = Mathf.Max(localVoiceUntil, unscaledTime + Mathf.Max(audioClip.length / num, 2.5f));
				}
			}
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server, Delivery = RpcDelivery.Unreliable)]
		private void PlayMountSoundRpc(bool neigh, byte variant)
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
					InvokePermission = RpcInvokePermission.Server,
					Delivery = RpcDelivery.Unreliable
				};
				RpcParams rpcParams = default;
				FastBufferWriter bufferWriter = __beginSendRpc(2418457923u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in neigh, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in variant, default(FastBufferWriter.ForPrimitives));
				__endSendRpc(ref bufferWriter, 2418457923u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				GameplayEventSfx.PlayAttached(GameplaySfxEvent.PlayerStackMount, base.transform, 0.9f, 0.72f);
				if (neigh)
				{
					PlayVoiceLocal(2, variant, rustle: false);
				}
			}
		}

		private void HandleHoofPlanted(RaycastHit contact, float speed)
		{
			float unscaledTime = Time.unscaledTime;
			if (HorseAudio.IsDue(unscaledTime, lastHoofAt, 0.03f))
			{
				bool flag = OilPatchView.ContainsFootContact(contact.point);
				AudioClip[] array = ((!flag) ? null : GameplayEventSfx.Library?.GetFootstepBank(FootstepSurface.Water, crouched: false, remoteAndFar: false));
				AudioClip audioClip = AuthoredClipSfx.Pick((array != null && array.Length != 0) ? array : HorseAudio.HoofSteps);
				AudioSource audioSource = EnsureHoofSource();
				if (!(audioClip == null) && !(audioSource == null))
				{
					lastHoofAt = unscaledTime;
					audioSource.transform.position = contact.point + Vector3.up * 0.05f;
					audioSource.pitch = HorseAudio.ResolveHoofPitch(UnityEngine.Random.value) * (flag ? 0.65f : 1f);
					GameplaySfxPlayback.PlayOneShot(audioSource, audioClip, HorseAudio.ResolveHoofVolume(speed));
				}
			}
		}

		private AudioSource EnsureHoofSource()
		{
			if (hoofSource != null)
			{
				return hoofSource;
			}
			GameObject gameObject = new GameObject("Hoof audio");
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			hoofSource = gameObject.AddComponent<AudioSource>();
			GameplaySfxPlayback.ConfigureSpatialSource(hoofSource, 1.2f, 24f);
			GameplaySfxLibrary gameplaySfxLibrary = GameplaySfxLibrary.ResolveActiveLibrary();
			if (gameplaySfxLibrary != null)
			{
				hoofSource.outputAudioMixerGroup = gameplaySfxLibrary.WorldOutput;
			}
			return hoofSource;
		}

		private bool TryMountServer(ulong sender)
		{
			if (!base.IsServer || !base.IsSpawned || body == null || networkDead.Value || !HorseTamingPolicy.CanMount(networkTamed.Value, networkRiderClientId.Value, FindRiddenBy(sender) != null) || !TryResolvePlayer(sender, out var player) || player.Body == null || player.IsCollapsed || player.IsDeveloperSpectator || player.IsExternallyDriven || player.IsBodyHeldKinematic || player.IsOperatingVehicle || ClawMachineStation.IsPlayerOperating(player) || player.IsOnRescueRope || !IsWithinReachServer(player.transform.position, 4.4f))
			{
				return false;
			}
			HumanCraneController component = player.GetComponent<HumanCraneController>();
			TwoHandGrabController component2 = player.GetComponent<TwoHandGrabController>();
			if ((component != null && (component.IsMounted || component.HasMountedRider)) || (component2 != null && (component2.IsBeingCarriedServer || component2.IsCarryingPlayerServer)))
			{
				return false;
			}
			component2?.ForceReleaseAllServer();
			CancelGrazingServer();
			EndHaystackBoutServer(Time.unscaledTime, finished: false);
			networkRiderClientId.Value = sender;
			mountedAt = Time.unscaledTime;
			riderSeatConfirmed = false;
			lastRideInputAt = float.NegativeInfinity;
			rideMove = Vector2.zero;
			rideGallop = false;
			if (sender != 0L)
			{
				lastSeenRiddenPosition = base.transform.position;
				riddenMovedAt = float.NegativeInfinity;
				base.NetworkObject.ChangeOwnership(sender);
			}
			player.ServerCommandSeatState(seated: true, SeatRootWorld, player.ReplicatedViewYaw);
			float unscaledTime = Time.unscaledTime;
			bool flag = HorseAudio.IsDue(unscaledTime, lastMountNeighAt, 20f) && serverRandom.NextDouble() < 0.5;
			if (flag)
			{
				lastMountNeighAt = unscaledTime;
			}
			PlayMountSoundRpc(flag, (byte)serverRandom.Next(0, 2));
			return true;
		}

		internal static void DismountRiderServer(PhysicsPlayerController rider)
		{
			if (!(rider == null) && rider.IsServer)
			{
				HorseNpcItem horseNpcItem = FindRiddenBy(rider.OwnerClientId);
				if (horseNpcItem != null)
				{
					horseNpcItem.DismountServer(rider);
				}
			}
		}

		private void DismountServer(PhysicsPlayerController rider)
		{
			if (base.IsServer && networkRiderClientId.Value != ulong.MaxValue)
			{
				networkRiderClientId.Value = ulong.MaxValue;
				rideMove = Vector2.zero;
				rideGallop = false;
				if (!base.NetworkObject.IsOwnedByServer)
				{
					base.NetworkObject.RemoveOwnership();
				}
				if (rider != null && rider.IsSpawned)
				{
					rider.ServerCommandSeatState(seated: false, ResolveDismountPositionServer(rider), rider.ReplicatedViewYaw);
				}
				ChooseWanderingGoalServer();
				pauseUntil = Time.unscaledTime + 2f;
			}
		}

		private bool IsRiderStillValidServer(PhysicsPlayerController rider)
		{
			if (rider == null || !rider.IsSpawned || rider.IsCollapsed || rider.IsDeveloperSpectator)
			{
				return false;
			}
			bool isBodyHeldKinematic = rider.IsBodyHeldKinematic;
			if (isBodyHeldKinematic)
			{
				riderSeatConfirmed = true;
			}
			if (!riderSeatConfirmed)
			{
				return Time.unscaledTime - mountedAt <= 15f;
			}
			return isBodyHeldKinematic;
		}

		private Vector3 ResolveDismountPositionServer(PhysicsPlayerController rider)
		{
			Vector3 right = base.transform.right;
			Vector3 forward = base.transform.forward;
			Span<Vector3> span = stackalloc Vector3[5];
			span[0] = -right * 1.15f;
			span[1] = right * 1.15f;
			span[2] = -forward * 2f;
			span[3] = forward * 2.4f;
			span[4] = -right * 1.8f - forward * 1f;
			Collider[] array = new Collider[16];
			for (int i = 0; i < span.Length; i++)
			{
				if (!Physics.Raycast(base.transform.position + span[i] + Vector3.up * 2.5f, Vector3.down, out var hitInfo, 6f, -1, QueryTriggerInteraction.Ignore) || hitInfo.collider == null || hitInfo.collider.transform.IsChildOf(base.transform) || (rider != null && hitInfo.collider.transform.IsChildOf(rider.transform)))
				{
					continue;
				}
				Vector3 point = hitInfo.point + Vector3.up * 0.48f;
				Vector3 point2 = hitInfo.point + Vector3.up * 1.68f;
				int num = Physics.OverlapCapsuleNonAlloc(point, point2, 0.399f, array, -1, QueryTriggerInteraction.Ignore);
				bool flag = false;
				for (int j = 0; j < num; j++)
				{
					if (flag)
					{
						break;
					}
					Collider collider = array[j];
					flag = collider != null && !collider.transform.IsChildOf(base.transform) && (rider == null || !collider.transform.IsChildOf(rider.transform));
				}
				if (!flag)
				{
					return hitInfo.point + Vector3.up * 0.05f;
				}
			}
			return SaddleWorld + Vector3.up * 0.4f;
		}

		internal bool IsWithinReachServer(Vector3 point, float range)
		{
			float num = float.PositiveInfinity;
			Collider[] array = ownColliders;
			foreach (Collider collider in array)
			{
				if (!(collider == null) && collider.enabled && !collider.isTrigger)
				{
					num = Mathf.Min(num, (collider.ClosestPointOnBounds(point) - point).sqrMagnitude);
				}
			}
			if (!float.IsFinite(num))
			{
				num = (base.transform.position - point).sqrMagnitude;
			}
			return num <= range * range;
		}

		private void FixedUpdate()
		{
			if (!base.IsSpawned || body == null)
			{
				return;
			}
			float fixedDeltaTime = Time.fixedDeltaTime;
			float unscaledTime = Time.unscaledTime;
			if (!base.IsServer)
			{
				if (base.IsOwner && ownerRidePrimed && networkRiderClientId.Value == base.NetworkManager.LocalClientId)
				{
					TickRideMotion(fixedDeltaTime, unscaledTime);
				}
			}
			else
			{
				if (!serverPrimed)
				{
					return;
				}
				if (networkDead.Value)
				{
					TickDeadServer(unscaledTime);
					return;
				}
				TickTrampleServer(fixedDeltaTime, unscaledTime);
				if (unscaledTime >= nextNeighAt)
				{
					if (HorseAudio.MayNeighWhileIdle(serverSpeed, IsGrazingServer()))
					{
						nextNeighAt = unscaledTime + HorseAudio.ResolveIdleNeighDelay(serverRandom.NextDouble());
						PlayHorseVoiceRpc(2, (byte)serverRandom.Next(0, 2), rustle: false, ulong.MaxValue);
					}
					else
					{
						nextNeighAt = unscaledTime + 3f + (float)serverRandom.NextDouble() * 5f;
					}
				}
				if (networkRiderClientId.Value != ulong.MaxValue)
				{
					TickRiddenServer(fixedDeltaTime, unscaledTime);
				}
				else
				{
					TickWildServer(fixedDeltaTime, unscaledTime);
				}
			}
		}

		private void TickRiddenServer(float dt, float now)
		{
			TryResolvePlayer(networkRiderClientId.Value, out var player);
			if (!IsRiderStillValidServer(player))
			{
				DismountServer(player);
				MoveServer(serverYaw, 0f, dt, steerAroundObstacles: false);
				return;
			}
			bool flag;
			if (base.IsOwner)
			{
				flag = TickRideMotion(dt, now) || Mathf.Abs(serverSpeed) >= 0.05f;
			}
			else
			{
				Vector3 position = base.transform.position;
				if (Vector3.ProjectOnPlane(position - lastSeenRiddenPosition, Vector3.up).sqrMagnitude > 0.0004f)
				{
					riddenMovedAt = now;
				}
				lastSeenRiddenPosition = position;
				serverYaw = base.transform.eulerAngles.y;
				flag = now - riddenMovedAt < 0.5f;
			}
			if (flag)
			{
				CancelGrazingServer();
				EndHaystackBoutServer(now, finished: false);
			}
			else if (mealBout || TryBeginHaystackBoutServer(now))
			{
				TickHaystackBoutServer(dt, now, mayTurn: false);
			}
		}

		private bool TickRideMotion(float dt, float now)
		{
			bool flag = now - lastRideInputAt <= 0.45f;
			bool flag2 = HorseRidePolicy.TryResolveDesiredHeading(flag ? rideMove : Vector2.zero, rideViewYaw, serverYaw, out var targetYaw, out var throttle);
			float num = (flag2 ? HorseRidePolicy.ResolveTargetSpeed(throttle, flag && rideGallop) : 0f);
			num *= SoulOrbPolicy.RiderMovement(HaystackDirector.ForWorldComponent(this, base.IsServer), RiderClientId);
			MoveServer(flag2 ? targetYaw : serverYaw, num, dt, steerAroundObstacles: false);
			return flag2;
		}

		private void TickWildServer(float dt, float now)
		{
			bool flag = HorseTamingPolicy.MayRoam(networkTamed.Value, ridden: false);
			if (flag && (TryResolveTornadoFleeYawServer(out var yaw) || TryResolveDamageFleeYawServer(out yaw)))
			{
				CancelGrazingServer();
				EndHaystackBoutServer(now, finished: false);
				MoveServer(yaw, 6.5f, dt, steerAroundObstacles: true);
				return;
			}
			bool flag2 = IsGrazingServer();
			TryEatLooseHayServer(now);
			if (flag && TryFollowHeldCarrotServer(dt, now))
			{
				return;
			}
			if (flag2 && !grazingWhileWalking)
			{
				MoveServer(serverYaw, 0f, dt, steerAroundObstacles: false);
				return;
			}
			if (mealBout || TryBeginHaystackBoutServer(now))
			{
				TickHaystackBoutServer(dt, now, mayTurn: true);
				return;
			}
			if (now >= nextGrazingAt && Mathf.Abs(serverSpeed) < 0.6f)
			{
				BeginGrazingServer(Mathf.Lerp(minimumGrazingDuration, Mathf.Max(minimumGrazingDuration, maximumGrazingDuration), (float)serverRandom.NextDouble()), 62f, keepWalking: false);
				return;
			}
			if (!flag || now < pauseUntil)
			{
				MoveServer(serverYaw, 0f, dt, steerAroundObstacles: false);
				return;
			}
			Vector3 direction = Vector3.ProjectOnPlane(serverGoal - body.position, Vector3.up);
			if (direction.sqrMagnitude < 1.44f)
			{
				pauseUntil = now + Mathf.Lerp(minimumPauseSeconds, maximumPauseSeconds, (float)serverRandom.NextDouble());
				if (strolling)
				{
					pauseUntil = Mathf.Max(pauseUntil, nextBoutAt);
				}
				ChooseWanderingGoalServer();
				MoveServer(serverYaw, 0f, dt, steerAroundObstacles: false);
				return;
			}
			float targetYaw = ((now < avoidUntil) ? avoidYaw : YawOf(direction, serverYaw));
			if (MoveServer(targetYaw, roamSpeed, dt, steerAroundObstacles: true))
			{
				if (!float.IsFinite(goalBlockedSince))
				{
					goalBlockedSince = now;
				}
				else if (now - goalBlockedSince > 3f)
				{
					goalBlockedSince = float.NegativeInfinity;
					ChooseWanderingGoalServer();
				}
			}
			else
			{
				goalBlockedSince = float.NegativeInfinity;
			}
		}

		private bool MoveServer(float targetYaw, float targetSpeed, float dt, bool steerAroundObstacles)
		{
			float maxDelta = HorseRidePolicy.ResolveTurnRate(serverSpeed) * dt;
			serverYaw = Mathf.Repeat(Mathf.MoveTowardsAngle(serverYaw, targetYaw, maxDelta), 360f);
			float headingErrorDegrees = Mathf.DeltaAngle(serverYaw, targetYaw);
			float target = ((targetSpeed > 0f) ? (targetSpeed * HorseRidePolicy.ResolveAlignmentScale(headingErrorDegrees)) : targetSpeed);
			serverSpeed = HorseRidePolicy.ApproachSpeed(serverSpeed, target, dt);
			Vector3 position = body.position;
			bool result = false;
			float num = serverSpeed * dt;
			if (Mathf.Abs(num) > 0.0001f)
			{
				Vector3 vector = Quaternion.Euler(0f, serverYaw, 0f) * Vector3.forward;
				Vector3 vector2 = vector * num;
				if (TryResolveStepServer(position, vector2, out var next, out var normal))
				{
					position = next;
				}
				else
				{
					Vector3 vector3 = Vector3.ProjectOnPlane(normal, Vector3.up);
					Vector3 step = ((vector3.sqrMagnitude > 0.001f) ? Vector3.ProjectOnPlane(vector2, vector3.normalized) : Vector3.zero);
					if (step.sqrMagnitude > vector2.sqrMagnitude * 0.04f && TryResolveStepServer(position, step, out next, out var _))
					{
						position = next;
						serverSpeed *= Mathf.Lerp(1f, step.magnitude / Mathf.Max(0.0001f, vector2.magnitude), 0.25f);
					}
					else
					{
						result = true;
						serverSpeed = 0f;
						if (steerAroundObstacles)
						{
							TryChooseAvoidanceServer(vector);
						}
					}
				}
			}
			position = ApplyGroundServer(position, dt);
			body.MovePosition(position);
			body.MoveRotation(Quaternion.Euler(0f, serverYaw, 0f));
			return result;
		}

		private void TryChooseAvoidanceServer(Vector3 heading)
		{
			float unscaledTime = Time.unscaledTime;
			if (unscaledTime < avoidUntil)
			{
				return;
			}
			for (int i = 1; i <= 8; i++)
			{
				Vector3 vector = PigNpcNavigationPolicy.ResolveAlternateHeading(heading, i, 35f, diversionSign);
				if (!(vector.sqrMagnitude < 0.001f) && TryResolveStepServer(body.position, vector * 0.9f, out var _, out var _))
				{
					avoidYaw = YawOf(vector, serverYaw);
					avoidUntil = unscaledTime + 1.4f;
					return;
				}
			}
			diversionSign = 0f - diversionSign;
		}

		private bool TryResolveStepServer(Vector3 position, Vector3 step, out Vector3 next, out Vector3 normal)
		{
			next = position + step;
			normal = Vector3.zero;
			if (roamingPlayArea != null && roamingPlayArea.HasFence && !roamingPlayArea.Contains(next, 1.5f))
			{
				Vector3 normalized = Vector3.ProjectOnPlane(roamingPlayArea.Center - position, Vector3.up).normalized;
				if (roamingPlayArea.Contains(position, 1.5f) || Vector3.Dot(step, normalized) <= 0f)
				{
					normal = normalized;
					return false;
				}
			}
			if (TrySweepObstacleServer(position, step, out normal))
			{
				return false;
			}
			if (!TrySampleGroundServer(next, position.y, out var ground, out var groundNormal) || ground < position.y - 1.6f)
			{
				normal = -step.normalized;
				return false;
			}
			if (ground > position.y + 0.05f && groundNormal.y < minimumWalkableNormalY)
			{
				normal = groundNormal;
				return false;
			}
			return true;
		}

		private bool TrySweepObstacleServer(Vector3 position, Vector3 step, out Vector3 normal)
		{
			normal = Vector3.zero;
			if (bodyCollider == null)
			{
				return false;
			}
			float magnitude = step.magnitude;
			if (magnitude < 1E-05f)
			{
				return false;
			}
			Vector3 vector = step / magnitude;
			Quaternion quaternion = Quaternion.Euler(0f, serverYaw, 0f);
			Vector3 center = position + quaternion * Vector3.Scale(bodyCollider.center, base.transform.lossyScale);
			Vector3 halfExtents = Vector3.Scale(bodyCollider.size * 0.5f, base.transform.lossyScale) * 0.96f;
			int num = Physics.BoxCastNonAlloc(center, halfExtents, vector, obstacleHits, quaternion, magnitude + 0.05f, -1, QueryTriggerInteraction.Ignore);
			float num2 = float.PositiveInfinity;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = obstacleHits[i];
				if (!IsHardObstacleServer(raycastHit.collider, raycastHit.normal))
				{
					continue;
				}
				if (raycastHit.distance <= 0.0001f)
				{
					if ((!Physics.ComputePenetration(bodyCollider, position, quaternion, raycastHit.collider, raycastHit.collider.transform.position, raycastHit.collider.transform.rotation, out var direction, out var _) || !(Vector3.Dot(Vector3.ProjectOnPlane(direction, Vector3.up), vector) > -0.1f)) && num2 > 0f)
					{
						num2 = 0f;
						normal = -vector;
					}
				}
				else if (!(raycastHit.distance >= num2))
				{
					num2 = raycastHit.distance;
					normal = raycastHit.normal;
				}
			}
			return float.IsFinite(num2);
		}

		private bool IsHardObstacleServer(Collider collider, Vector3 surfaceNormal)
		{
			if (collider == null || collider.isTrigger || collider.transform.IsChildOf(base.transform) || collider is TerrainCollider)
			{
				return false;
			}
			PhysicsPlayerController componentInParent = collider.GetComponentInParent<PhysicsPlayerController>();
			if (componentInParent != null)
			{
				return componentInParent.OwnerClientId != networkRiderClientId.Value;
			}
			if (collider.GetComponentInParent<HayPiecePickup>() != null)
			{
				return false;
			}
			if (collider.GetComponentInParent<HayExcavationCollider>() != null || collider.GetComponentInParent<PhysicsHayCollider>() != null)
			{
				return true;
			}
			Rigidbody attachedRigidbody = collider.attachedRigidbody;
			if (attachedRigidbody != null)
			{
				return (attachedRigidbody.isKinematic && (base.IsServer || !(collider.GetComponentInParent<HandheldItem>() != null))) || !(attachedRigidbody.mass < 25f) || !(collider.GetComponentInParent<PigNpcItem>() == null) || !(collider.GetComponentInParent<HorseNpcItem>() == null);
			}
			return surfaceNormal.y <= 0.55f;
		}

		private Vector3 ApplyGroundServer(Vector3 position, float dt)
		{
			bool flag = TrySampleGroundServer(position, position.y, out var ground, out var _);
			if (flag && ground >= position.y - 0.35f)
			{
				position.y = ground;
				serverVerticalSpeed = 0f;
				return position;
			}
			serverVerticalSpeed = Mathf.Max(-40f, serverVerticalSpeed - 22f * dt);
			position.y += serverVerticalSpeed * dt;
			if (flag && position.y <= ground)
			{
				position.y = ground;
				serverVerticalSpeed = 0f;
			}
			return position;
		}

		private bool TrySampleGroundServer(Vector3 point, float currentY, out float ground, out Vector3 groundNormal)
		{
			ground = currentY;
			groundNormal = Vector3.up;
			float num = stepHeight + 0.1f;
			int num2 = Physics.RaycastNonAlloc(new Vector3(point.x, currentY + num, point.z), Vector3.down, groundHits, num + 8f, -1, QueryTriggerInteraction.Ignore);
			float num3 = float.PositiveInfinity;
			for (int i = 0; i < num2; i++)
			{
				RaycastHit raycastHit = groundHits[i];
				if (!(raycastHit.collider == null) && !raycastHit.collider.transform.IsChildOf(base.transform) && !(raycastHit.normal.y <= 0.05f) && !(raycastHit.distance >= num3) && PigNpcItem.IsStableWalkingSupport(raycastHit.collider))
				{
					num3 = raycastHit.distance;
					ground = raycastHit.point.y;
					groundNormal = raycastHit.normal;
				}
			}
			return float.IsFinite(num3);
		}

		private bool TryResolveTornadoFleeYawServer(out float yaw)
		{
			yaw = serverYaw;
			TornadoAgent activeServerTornado = TornadoAgent.ActiveServerTornado;
			if (activeServerTornado == null || !activeServerTornado.isActiveAndEnabled || !activeServerTornado.IsSpawned)
			{
				fleeingTornado = false;
				return false;
			}
			if (!PigNpcNavigationPolicy.ShouldFleeTornado(Vector3.ProjectOnPlane(body.position - activeServerTornado.transform.position, Vector3.up).magnitude, activeServerTornado.InfluenceRadius, fleeingTornado))
			{
				fleeingTornado = false;
				return false;
			}
			if (!fleeingTornado)
			{
				fleeingTornado = true;
				fleeBias = Mathf.Lerp(-18f, 18f, (float)serverRandom.NextDouble());
			}
			Vector3 direction = PigNpcNavigationPolicy.ResolveFleeHeading(body.position, activeServerTornado.transform.position, Quaternion.Euler(0f, serverYaw, 0f) * Vector3.forward, fleeBias);
			yaw = ((Time.unscaledTime < avoidUntil) ? avoidYaw : YawOf(direction, serverYaw));
			return true;
		}

		private bool TryFollowHeldCarrotServer(float dt, float now)
		{
			if (!CarrotFindItem.TryFindLure(body.position, ref carrotTarget, ref nextCarrotScanAt, out var point, out var carried) || !carried)
			{
				return false;
			}
			Vector3 direction = Vector3.ProjectOnPlane(point - body.position, Vector3.up);
			float magnitude = direction.magnitude;
			EndHaystackBoutServer(now, finished: false);
			float targetYaw = ((now < avoidUntil) ? avoidYaw : YawOf(direction, serverYaw));
			if (magnitude < 3.2f)
			{
				MoveServer(targetYaw, 0f, dt, steerAroundObstacles: false);
			}
			else
			{
				MoveServer(targetYaw, (magnitude > 7f) ? 3.4f : roamSpeed, dt, steerAroundObstacles: true);
			}
			return true;
		}

		private void ChooseWanderingGoalServer()
		{
			strolling = false;
			if (!HorseTamingPolicy.MayRoam(networkTamed.Value, ridden: false))
			{
				serverGoal = ((body != null) ? body.position : base.transform.position);
				goalBlockedSince = float.NegativeInfinity;
			}
			else if (serverRandom != null)
			{
				float f = (float)serverRandom.NextDouble() * MathF.PI * 2f;
				float num = Mathf.Lerp(Mathf.Min(4f, homeRadius), homeRadius, (float)serverRandom.NextDouble());
				Vector3 point = homePosition + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * num;
				if (roamingPlayArea != null && roamingPlayArea.HasFence)
				{
					point = roamingPlayArea.Clamp(point, 5f);
				}
				serverGoal = point;
				goalBlockedSince = float.NegativeInfinity;
			}
		}

		private void BeginGrazingServer(float duration, float depth, bool keepWalking)
		{
			if (IsGrazingServer())
			{
				if (keepWalking)
				{
					grazingWhileWalking = true;
				}
			}
			else
			{
				grazingWhileWalking = keepWalking;
				networkGrazingDuration.Value = Mathf.Max(1f, duration);
				networkGrazingDepth.Value = Mathf.Clamp(depth, 0f, 70f);
				networkGrazingStartedAt.Value = base.NetworkManager.ServerTime.Time;
				nextGrazingAt = Time.unscaledTime + duration + Mathf.Lerp(minimumGrazingInterval, Mathf.Max(minimumGrazingInterval, maximumGrazingInterval), (float)serverRandom.NextDouble());
			}
		}

		private void CancelGrazingServer()
		{
			grazingWhileWalking = false;
			if (!(networkGrazingStartedAt.Value < 0.0))
			{
				networkGrazingStartedAt.Value = -1.0;
			}
		}

		private bool IsGrazingServer()
		{
			if (base.NetworkManager != null)
			{
				return PigGrazingMotion.IsPlaying(networkGrazingStartedAt.Value, networkGrazingDuration.Value, base.NetworkManager.ServerTime.Time);
			}
			return false;
		}

		private Vector3 MouthDirection(Vector3 pileCenter)
		{
			Vector3 vector = Vector3.ProjectOnPlane(pileCenter - base.transform.position, Vector3.up);
			if (vector.sqrMagnitude < 0.0001f)
			{
				vector = base.transform.forward;
			}
			return (vector.normalized + Vector3.down * 0.35f).normalized;
		}

		private bool TryBeginHaystackBoutServer(float now)
		{
			if (mealBout)
			{
				return true;
			}
			if (now < nextBoutAt || now < nextBoutCheckAt)
			{
				return false;
			}
			nextBoutCheckAt = now + 1f;
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			if (activeServerDirector == null || !activeServerDirector.TryGetNearestHayPileServer(body.position, out var center, out var radius) || !HorseHaystackPolicy.IsBesidePile(Vector3.ProjectOnPlane(center - body.position, Vector3.up).magnitude, radius))
			{
				return false;
			}
			mealBout = true;
			mealCanReach = false;
			mealCenter = center;
			mealAimYaw = 0f;
			mealBitesLeft = HorseHaystackPolicy.ResolveBoutBites(serverRandom.NextDouble());
			mealReachableAt = now;
			nextReachProbeAt = 0f;
			return true;
		}

		private void TickHaystackBoutServer(float dt, float now, bool mayTurn)
		{
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			float num = YawOf(mealCenter - body.position, serverYaw);
			if (mayTurn)
			{
				MoveServer(num, 0f, dt, steerAroundObstacles: false);
			}
			if (activeServerDirector == null)
			{
				EndHaystackBoutServer(now, finished: false);
				return;
			}
			int num2;
			if (mayTurn)
			{
				num2 = ((Mathf.Abs(Mathf.DeltaAngle(serverYaw, num)) < 25f) ? 1 : 0);
				if (num2 == 0)
				{
					goto IL_00ba;
				}
			}
			else
			{
				num2 = 1;
			}
			if (now >= nextReachProbeAt)
			{
				nextReachProbeAt = now + 0.45f;
				mealCanReach = activeServerDirector.CanHorseReachHayServer(this, MouthWorld, MealBiteDirection);
				if (!mealCanReach)
				{
					mealAimYaw = HorseHaystackPolicy.ResolveAimYaw(serverRandom.NextDouble());
				}
			}
			goto IL_00ba;
			IL_00ba:
			if (num2 != 0 && mealCanReach)
			{
				mealReachableAt = now;
				if (TryBiteHaystackServer(activeServerDirector, MealBiteDirection, now) && --mealBitesLeft <= 0)
				{
					EndHaystackBoutServer(now, finished: true);
					return;
				}
			}
			if (HorseHaystackPolicy.ShouldAbandonBout(now, mealReachableAt))
			{
				EndHaystackBoutServer(now, finished: false);
			}
		}

		private void EndHaystackBoutServer(float now, bool finished)
		{
			if (!mealBout)
			{
				return;
			}
			mealBout = false;
			mealCanReach = false;
			if (!finished || serverRandom == null)
			{
				nextBoutAt = Mathf.Max(nextBoutAt, now + 8f);
				return;
			}
			nextBoutAt = now + HorseHaystackPolicy.ResolveRestSeconds(serverRandom.NextDouble());
			switch (HorseHaystackPolicy.ResolveRest(HorseTamingPolicy.MayRoam(networkTamed.Value, networkRiderClientId.Value != ulong.MaxValue), serverRandom.NextDouble()))
			{
			case HorseHaystackPolicy.Rest.WanderOff:
				nextBoutAt = now + HorseHaystackPolicy.ResolveWanderOffSeconds(serverRandom.NextDouble());
				ChooseWanderingGoalServer();
				pauseUntil = now + 1f;
				break;
			case HorseHaystackPolicy.Rest.Stroll:
				ChooseStrollGoalServer();
				pauseUntil = now + 0.5f;
				break;
			default:
				pauseUntil = Mathf.Max(pauseUntil, nextBoutAt);
				break;
			}
		}

		private void ChooseStrollGoalServer()
		{
			Vector3 position = body.position;
			Vector3 vector = Vector3.ProjectOnPlane(position - mealCenter, Vector3.up);
			vector = ((vector.sqrMagnitude > 0.0001f) ? vector.normalized : (-base.transform.forward));
			Vector3 normalized = (Vector3.Cross(Vector3.up, vector) * ((serverRandom.NextDouble() < 0.5) ? (-1f) : 1f) + vector * Mathf.Lerp(-0.1f, 0.45f, (float)serverRandom.NextDouble())).normalized;
			Vector3 point = position + normalized * HorseHaystackPolicy.ResolveStrollDistance(serverRandom.NextDouble());
			if (roamingPlayArea != null && roamingPlayArea.HasFence)
			{
				point = roamingPlayArea.Clamp(point, 5f);
			}
			serverGoal = point;
			goalBlockedSince = float.NegativeInfinity;
			strolling = true;
		}

		private bool TryBiteHaystackServer(HaystackDirector director, Vector3 direction, float now)
		{
			if (now < nextBiteAt || IsGrazingServer())
			{
				return false;
			}
			nextBiteAt = now + 4.2f;
			if (director.HorseEatFromHaystackServer(this, MouthWorld, direction) <= 0)
			{
				mealCanReach = false;
				return false;
			}
			BeginGrazingServer(2.8f, 36f, keepWalking: false);
			PlayEatSoundServer(ulong.MaxValue);
			return true;
		}

		private void TryEatLooseHayServer(float now)
		{
			if (now < nextLooseHayScanAt || now < nextLooseBiteAt)
			{
				return;
			}
			nextLooseHayScanAt = now + 0.35f;
			Vector3 vector = base.transform.TransformPoint(new Vector3(0f, 0.3f, mouthLocal.z * 0.9f));
			HayPiecePickup hayPiecePickup = null;
			float num = 1.21f;
			IReadOnlyList<HayPiecePickup> snapshot = PigHayTargetIndex.GetSnapshot();
			for (int i = 0; i < snapshot.Count; i++)
			{
				HayPiecePickup hayPiecePickup2 = snapshot[i];
				if (!(hayPiecePickup2 == null) && hayPiecePickup2.IsSpawned && hayPiecePickup2.IsWorldPickup && !hayPiecePickup2.IsHeld && !hayPiecePickup2.IsNeedle && !hayPiecePickup2.IsRare && !hayPiecePickup2.IsSecuredAsCargo && !hayPiecePickup2.IsCarriedByBird && !(hayPiecePickup2.gameObject.scene != base.gameObject.scene))
				{
					float sqrMagnitude = (hayPiecePickup2.transform.position - vector).sqrMagnitude;
					if (!(sqrMagnitude >= num))
					{
						num = sqrMagnitude;
						hayPiecePickup = hayPiecePickup2;
					}
				}
			}
			if (!(hayPiecePickup == null) && !(hayPiecePickup.SourceDirector == null) && hayPiecePickup.SourceDirector.TryConsumeWorldHayForHorseServer(this, hayPiecePickup))
			{
				nextLooseBiteAt = now + 1.4f;
				BeginGrazingServer(2.2f, 62f, keepWalking: true);
				PlayEatSoundServer(ulong.MaxValue);
			}
		}

		internal void RecoverLostHorseServer(Vector3 position)
		{
			if (base.IsServer && base.IsSpawned && !(body == null) && !networkDead.Value)
			{
				if (networkRiderClientId.Value != ulong.MaxValue)
				{
					TryResolvePlayer(networkRiderClientId.Value, out var player);
					DismountServer(player);
				}
				CancelGrazingServer();
				EndHaystackBoutServer(Time.unscaledTime, finished: false);
				homePosition = position;
				serverSpeed = 0f;
				serverVerticalSpeed = 0f;
				base.transform.position = position;
				body.position = position;
				ChooseWanderingGoalServer();
				NetworkTransform component = GetComponent<NetworkTransform>();
				if (component != null && component.IsSpawned)
				{
					component.Teleport(position, base.transform.rotation, base.transform.localScale);
				}
			}
		}

		private void LateUpdate()
		{
			if (base.IsSpawned && !(base.NetworkManager == null))
			{
				double value = networkGrazingStartedAt.Value;
				float headPitch = HorseGaitMotion.HeadPitch((value >= 0.0) ? ((float)(base.NetworkManager.ServerTime.Time - value)) : (-1f), networkGrazingDuration.Value, networkGrazingDepth.Value);
				if (!IsDead)
				{
					motionRig?.Update(headPitch, Time.deltaTime);
				}
				if (pendingWhinnyAt >= 0f && Time.unscaledTime >= pendingWhinnyAt)
				{
					pendingWhinnyAt = -1f;
					PlayVoiceLocal(3, 0, rustle: false);
				}
				UpdateRiderPresentation();
			}
		}

		private void UpdateRiderPresentation()
		{
			ulong value = networkRiderClientId.Value;
			if (value == ulong.MaxValue || !TryResolvePlayer(value, out var player))
			{
				RestoreRiderCapsule();
				return;
			}
			Vector3 seatRootWorld = SeatRootWorld;
			if (player.IsOwner)
			{
				Rigidbody rigidbody = player.Body;
				if (!(rigidbody == null) && rigidbody.isKinematic)
				{
					LocalGameSettings localGameSettings = LocalPauseSettingsService.Instance?.EffectiveSettings;
					float t = ((localGameSettings != null && (!localGameSettings.screenShake || localGameSettings.reducedMotion)) ? 0f : 0.7f);
					Vector3 position = (rigidbody.position = Vector3.LerpUnclamped(SteadySeatRootWorld, seatRootWorld, t));
					player.transform.position = position;
				}
			}
			else
			{
				HideRiderCapsule(player);
				player.transform.position = seatRootWorld;
			}
		}

		private void HideRiderCapsule(PhysicsPlayerController rider)
		{
			CapsuleCollider component = rider.GetComponent<CapsuleCollider>();
			if (!(component == null) && !(component == hiddenRiderCapsule))
			{
				RestoreRiderCapsule();
				hiddenRiderCapsule = component;
				hiddenRiderCapsuleWasEnabled = component.enabled;
				component.enabled = false;
			}
		}

		private void RestoreRiderCapsule()
		{
			if (hiddenRiderCapsule != null)
			{
				hiddenRiderCapsule.enabled = hiddenRiderCapsuleWasEnabled;
			}
			hiddenRiderCapsule = null;
		}

		private bool TryResolvePlayer(ulong clientId, out PhysicsPlayerController player)
		{
			player = null;
			if (clientId == ulong.MaxValue || base.NetworkManager == null || base.NetworkManager.SpawnManager == null)
			{
				return false;
			}
			NetworkObject playerNetworkObject = base.NetworkManager.SpawnManager.GetPlayerNetworkObject(clientId);
			player = ((playerNetworkObject != null) ? playerNetworkObject.GetComponent<PhysicsPlayerController>() : null);
			if (player != null)
			{
				return player.IsSpawned;
			}
			return false;
		}

		private static float YawOf(Vector3 direction, float fallback)
		{
			direction = Vector3.ProjectOnPlane(direction, Vector3.up);
			if (direction.sqrMagnitude < 0.0001f)
			{
				return fallback;
			}
			return Mathf.Repeat(Mathf.Atan2(direction.x, direction.z) * 57.29578f, 360f);
		}

		private static float Axis(bool negative, bool positive)
		{
			return (positive ? 1f : 0f) - (negative ? 1f : 0f);
		}

		private static Vector2 ReadFallbackMovement(Keyboard keyboard)
		{
			if (keyboard == null)
			{
				return Vector2.zero;
			}
			return Vector2.ClampMagnitude(new Vector2(Axis(keyboard.aKey.isPressed, keyboard.dKey.isPressed), Axis(keyboard.sKey.isPressed, keyboard.wKey.isPressed)), 1f);
		}

		private static bool IsPressed(LocalPauseSettingsService settings, GameBindingAction action, ButtonControl fallback)
		{
			if (!(settings != null))
			{
				return fallback?.isPressed ?? false;
			}
			return settings.IsBindingPressed(action);
		}

		private static bool WasPressed(LocalPauseSettingsService settings, GameBindingAction action, ButtonControl fallback)
		{
			if (!(settings != null))
			{
				return fallback?.wasPressedThisFrame ?? false;
			}
			return settings.WasBindingPressedThisFrame(action);
		}

		bool IThrownDamageReceiver.TryApplyThrownDamageServer(in ThrownDamageHit hit)
		{
			return TryApplyThrownDamageServer(in hit);
		}

		protected override void __initializeVariables()
		{
			if (networkHealth == null)
			{
				throw new Exception("HorseNpcItem.networkHealth cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkHealth.Initialize(this);
			__nameNetworkVariable(networkHealth, "networkHealth");
			NetworkVariableFields.Add(networkHealth);
			if (networkDead == null)
			{
				throw new Exception("HorseNpcItem.networkDead cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkDead.Initialize(this);
			__nameNetworkVariable(networkDead, "networkDead");
			NetworkVariableFields.Add(networkDead);
			if (networkDeathStartedAt == null)
			{
				throw new Exception("HorseNpcItem.networkDeathStartedAt cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkDeathStartedAt.Initialize(this);
			__nameNetworkVariable(networkDeathStartedAt, "networkDeathStartedAt");
			NetworkVariableFields.Add(networkDeathStartedAt);
			if (networkTamed == null)
			{
				throw new Exception("HorseNpcItem.networkTamed cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkTamed.Initialize(this);
			__nameNetworkVariable(networkTamed, "networkTamed");
			NetworkVariableFields.Add(networkTamed);
			if (networkRiderClientId == null)
			{
				throw new Exception("HorseNpcItem.networkRiderClientId cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkRiderClientId.Initialize(this);
			__nameNetworkVariable(networkRiderClientId, "networkRiderClientId");
			NetworkVariableFields.Add(networkRiderClientId);
			if (networkGrazingStartedAt == null)
			{
				throw new Exception("HorseNpcItem.networkGrazingStartedAt cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkGrazingStartedAt.Initialize(this);
			__nameNetworkVariable(networkGrazingStartedAt, "networkGrazingStartedAt");
			NetworkVariableFields.Add(networkGrazingStartedAt);
			if (networkGrazingDuration == null)
			{
				throw new Exception("HorseNpcItem.networkGrazingDuration cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkGrazingDuration.Initialize(this);
			__nameNetworkVariable(networkGrazingDuration, "networkGrazingDuration");
			NetworkVariableFields.Add(networkGrazingDuration);
			if (networkGrazingDepth == null)
			{
				throw new Exception("HorseNpcItem.networkGrazingDepth cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkGrazingDepth.Initialize(this);
			__nameNetworkVariable(networkGrazingDepth, "networkGrazingDepth");
			NetworkVariableFields.Add(networkGrazingDepth);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(1209060601u, __rpc_handler_1209060601, "PlayHorseHurtRpc", RpcInvokePermission.Server);
			__registerRpc(91541028u, __rpc_handler_91541028, "HorseTrampledRpc", RpcInvokePermission.Server);
			__registerRpc(950886617u, __rpc_handler_950886617, "RequestTameServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(2683788124u, __rpc_handler_2683788124, "RequestMountServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(3380006351u, __rpc_handler_3380006351, "RequestDismountServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(2573114318u, __rpc_handler_2573114318, "HorseTamedRpc", RpcInvokePermission.Server);
			__registerRpc(3420102818u, __rpc_handler_3420102818, "PlayHorseVoiceRpc", RpcInvokePermission.Server);
			__registerRpc(2418457923u, __rpc_handler_2418457923, "PlayMountSoundRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_1209060601(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				reader.ReadValueSafe(out bool value2, default(FastBufferWriter.ForPrimitives));
				((HorseNpcItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((HorseNpcItem)target).PlayHorseHurtRpc(value, value2);
				((HorseNpcItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_91541028(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				ByteUnpacker.ReadValueBitPacked(reader, out ulong value2);
				((HorseNpcItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((HorseNpcItem)target).HorseTrampledRpc(value, value2);
				((HorseNpcItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_950886617(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				RpcParams ext = rpcParams.Ext;
				((HorseNpcItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((HorseNpcItem)target).RequestTameServerRpc(ext);
				((HorseNpcItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2683788124(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				RpcParams ext = rpcParams.Ext;
				((HorseNpcItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((HorseNpcItem)target).RequestMountServerRpc(ext);
				((HorseNpcItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3380006351(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				RpcParams ext = rpcParams.Ext;
				((HorseNpcItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((HorseNpcItem)target).RequestDismountServerRpc(ext);
				((HorseNpcItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2573114318(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				((HorseNpcItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((HorseNpcItem)target).HorseTamedRpc();
				((HorseNpcItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3420102818(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out byte value, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out byte value2, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out bool value3, default(FastBufferWriter.ForPrimitives));
				ByteUnpacker.ReadValueBitPacked(reader, out ulong value4);
				((HorseNpcItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((HorseNpcItem)target).PlayHorseVoiceRpc(value, value2, value3, value4);
				((HorseNpcItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2418457923(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out bool value, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out byte value2, default(FastBufferWriter.ForPrimitives));
				((HorseNpcItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((HorseNpcItem)target).PlayMountSoundRpc(value, value2);
				((HorseNpcItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "HorseNpcItem";
		}
	}
}
