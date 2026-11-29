using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(PhysicsPlayerController), typeof(AudioSource))]
	public sealed class NetworkPlayerSfx : NetworkBehaviour
	{
		private sealed class NonRepeatingClipBag
		{
			private AudioClip[] sourceBank;

			private AudioClip[] order = Array.Empty<AudioClip>();

			private int cursor;

			private AudioClip lastPlayed;

			private uint randomState;

			public NonRepeatingClipBag(uint seed)
			{
				randomState = ((seed != 0) ? seed : 2654435769u);
			}

			public AudioClip Next(AudioClip[] bank)
			{
				if (sourceBank != bank)
				{
					Rebuild(bank);
				}
				if (order.Length == 0)
				{
					return null;
				}
				if (cursor >= order.Length)
				{
					Shuffle();
				}
				return lastPlayed = order[cursor++];
			}

			private void Rebuild(AudioClip[] bank)
			{
				sourceBank = bank;
				int num = ((bank != null) ? Mathf.Min(bank.Length, 256) : 0);
				int num2 = 0;
				for (int i = 0; i < num; i++)
				{
					if (bank[i] != null)
					{
						num2++;
					}
				}
				order = ((num2 > 0) ? new AudioClip[num2] : Array.Empty<AudioClip>());
				int num3 = 0;
				for (int j = 0; j < num; j++)
				{
					if (bank[j] != null)
					{
						order[num3++] = bank[j];
					}
				}
				cursor = order.Length;
				Shuffle();
			}

			private void Shuffle()
			{
				for (int num = order.Length - 1; num > 0; num--)
				{
					int num2 = NextInt(num + 1);
					ref AudioClip reference = ref order[num];
					ref AudioClip reference2 = ref order[num2];
					AudioClip audioClip = order[num2];
					AudioClip audioClip2 = order[num];
					reference = audioClip;
					reference2 = audioClip2;
				}
				if (order.Length > 1 && order[0] == lastPlayed)
				{
					int num3 = 1 + NextInt(order.Length - 1);
					ref AudioClip reference = ref order[0];
					ref AudioClip reference3 = ref order[num3];
					AudioClip audioClip2 = order[num3];
					AudioClip audioClip = order[0];
					reference = audioClip2;
					reference3 = audioClip;
				}
				cursor = 0;
			}

			private int NextInt(int exclusiveMaximum)
			{
				randomState ^= randomState << 13;
				randomState ^= randomState >> 17;
				randomState ^= randomState << 5;
				if (exclusiveMaximum <= 1)
				{
					return 0;
				}
				return (int)(randomState % (uint)exclusiveMaximum);
			}
		}

		[Header("References")]
		[SerializeField]
		private GameplaySfxLibrary library;

		[SerializeField]
		private PhysicsPlayerController player;

		[SerializeField]
		private AudioSource spatialSource;

		[Tooltip("Dedicated 3D emitter placed at the planted sole. Created at runtime when omitted.")]
		[SerializeField]
		private AudioSource footstepSource;

		[Tooltip("Second sole emitter used when both feet land together.")]
		[SerializeField]
		private AudioSource secondaryFootstepSource;

		[Header("Footstep cadence")]
		[SerializeField]
		[Min(0.1f)]
		private float minimumStepSpeed = 0.65f;

		[SerializeField]
		[Min(0.1f)]
		private float walkStepDistance = 2.05f;

		[SerializeField]
		[Min(0.1f)]
		private float sprintStepDistance = 1.62f;

		[SerializeField]
		[Min(0.1f)]
		private float crouchStepDistance = 1.35f;

		[Tooltip("Rejects landing/plant overlaps and keeps fast gait animation from producing a distracting wall of footsteps.")]
		[SerializeField]
		[Min(0.02f)]
		private float minimumProceduralStepInterval = 0.3f;

		[Tooltip("Audible cadence while walking. Longer than the raw animation plant cadence so walking stays unhurried.")]
		[SerializeField]
		[Min(0.1f)]
		private float walkProceduralStepInterval = 0.62f;

		[Tooltip("Audible cadence while sprinting. Faster than walking, but still rejects every overly-fast plant.")]
		[SerializeField]
		[Min(0.1f)]
		private float sprintProceduralStepInterval = 0.4f;

		[SerializeField]
		[Min(0.1f)]
		private float crouchProceduralStepInterval = 0.74f;

		[Header("Mix")]
		[SerializeField]
		[Range(0f, 1f)]
		private float localFootstepVolume = 0.1f;

		[SerializeField]
		[Range(0f, 1f)]
		private float remoteFootstepVolume = 0.12f;

		[SerializeField]
		[Range(0f, 1f)]
		private float grabVolume = 0.9f;

		[SerializeField]
		[Range(0f, 1f)]
		private float releaseVolume = 0.82f;

		[SerializeField]
		[Range(0f, 1f)]
		private float shovelEquipVolume = 0.82f;

		[SerializeField]
		[Range(0f, 1f)]
		private float inventoryEquipVolume = 0.64f;

		[SerializeField]
		[Range(0f, 1f)]
		private float inventoryUnequipVolume = 0.58f;

		[Tooltip("Non-owner listeners beyond this range use the resonant far-step bank.")]
		[SerializeField]
		[Min(0.1f)]
		private float farFootstepDistance = 9f;

		[SerializeField]
		[Min(0.01f)]
		private float minimumAudibleDistance = 1.8f;

		[SerializeField]
		[Min(0.1f)]
		private float maximumAudibleDistance = 28f;

		private float serverStepProgress;

		private Vector3 lastFootstepPosition;

		private bool hasLastFootstepPosition;

		private uint serverGrabSequence;

		private uint serverReleaseSequence;

		private uint localInventoryUnequipSequence;

		private float lastProceduralFootstepAt = float.NegativeInfinity;

		private CapsuleCollider playerCapsule;

		private ProceduralCrewLocomotion locomotion;

		private ProceduralCrewLocomotion subscribedLocomotion;

		private NonRepeatingClipBag naturalFootstepBag;

		private NonRepeatingClipBag hardFootstepBag;

		private NonRepeatingClipBag waterFootstepBag;

		private const string FootstepSourceName = "Footstep Audio Origin";

		private const string SecondaryFootstepSourceName = "Footstep Audio Origin Secondary";

		private const float FootstepGroundProbeLift = 0.32f;

		private const float FootstepGroundProbeDistance = 0.9f;

		private const float FootstepSurfaceLift = 0.025f;

		private const float SoftFootstepVolumeMultiplier = 1.375f;

		private static readonly RaycastHit[] FootstepGroundHits = new RaycastHit[8];

		private static AudioListener cachedLocalListener;

		private static Camera cachedLocalViewCamera;

		private HayTool lastObservedEquippedTool;

		private bool hasObservedEquippedTool;

		private long serverObservedNeedle = -1L;

		private bool serverObservedNeedlePrimed;

		private static AudioClip[] pillsEquip;

		private static AudioClip[] bombLauncherEquip;

		private static AudioClip[] laserEquipAddon;

		private static AudioClip[] takingPill;

		private static AudioClip[] basketballEquip;

		private int itemClipSequence;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetSharedViewpoint()
		{
			cachedLocalListener = null;
			cachedLocalViewCamera = null;
		}

		private void Reset()
		{
			ResolveReferences();
		}

		private void Awake()
		{
			ResolveReferences();
			GameplayEventSfx.RegisterLibrary(library);
			ConfigureSource();
			SubscribeToProceduralFootPlants();
		}

		private void OnEnable()
		{
			if (Application.isPlaying)
			{
				ResolveReferences();
				SubscribeToProceduralFootPlants();
			}
		}

		private void OnDisable()
		{
			UnsubscribeFromProceduralFootPlants();
		}

		private void OnValidate()
		{
			minimumStepSpeed = Mathf.Max(0.1f, minimumStepSpeed);
			walkStepDistance = Mathf.Max(0.1f, walkStepDistance);
			sprintStepDistance = Mathf.Max(0.1f, sprintStepDistance);
			crouchStepDistance = Mathf.Max(0.1f, crouchStepDistance);
			minimumProceduralStepInterval = Mathf.Max(0.02f, minimumProceduralStepInterval);
			walkProceduralStepInterval = Mathf.Max(minimumProceduralStepInterval, walkProceduralStepInterval);
			sprintProceduralStepInterval = Mathf.Clamp(sprintProceduralStepInterval, minimumProceduralStepInterval, walkProceduralStepInterval);
			crouchProceduralStepInterval = Mathf.Max(walkProceduralStepInterval, crouchProceduralStepInterval);
			farFootstepDistance = Mathf.Max(0.1f, farFootstepDistance);
			maximumAudibleDistance = Mathf.Max(minimumAudibleDistance, maximumAudibleDistance);
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			ResolveReferences();
			GameplayEventSfx.RegisterLibrary(library);
			ConfigureSource();
			SubscribeToProceduralFootPlants();
			if (base.IsServer)
			{
				serverStepProgress = 0f;
			}
			lastProceduralFootstepAt = float.NegativeInfinity;
			hasObservedEquippedTool = false;
			serverObservedNeedlePrimed = false;
		}

		public override void OnNetworkDespawn()
		{
			hasObservedEquippedTool = false;
			serverObservedNeedlePrimed = false;
			UnsubscribeFromProceduralFootPlants();
			base.OnNetworkDespawn();
		}

		private void Update()
		{
			TickEquippedToolAudio();
			TickNewNeedleEquipServer();
		}

		private void TickNewNeedleEquipServer()
		{
			if (!base.IsSpawned || !base.IsServer || player == null)
			{
				return;
			}
			HaystackDirector haystackDirector = HaystackDirector.ForClient(player.OwnerClientId, server: true);
			if (haystackDirector == null || !haystackDirector.IsSpawned)
			{
				serverObservedNeedlePrimed = false;
				return;
			}
			bool flag = haystackDirector.TryGetEquippedNeedleIdentityServer(player.OwnerClientId, out var logical, out var generation);
			long num = (flag ? (((long)generation << 32) | (uint)logical) : (-1));
			if (!serverObservedNeedlePrimed || num != serverObservedNeedle)
			{
				bool silent = !serverObservedNeedlePrimed;
				serverObservedNeedlePrimed = true;
				serverObservedNeedle = num;
				if (flag)
				{
					NeedleEquippedOwnerRpc(haystackDirector.LayoutSeed, generation, logical, silent);
				}
			}
		}

		[Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
		private void NeedleEquippedOwnerRpc(int layoutSeed, int generation, int logical, bool silent)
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
				FastBufferWriter bufferWriter = __beginSendRpc(2088260989u, rpcParams, attributeParams, SendTo.Owner, RpcDelivery.Reliable);
				BytePacker.WriteValueBitPacked(bufferWriter, layoutSeed);
				BytePacker.WriteValueBitPacked(bufferWriter, generation);
				BytePacker.WriteValueBitPacked(bufferWriter, logical);
				bufferWriter.WriteValueSafe(in silent, default(FastBufferWriter.ForPrimitives));
				__endSendRpc(ref bufferWriter, 2088260989u, rpcParams, attributeParams, SendTo.Owner, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (base.IsOwner && NewNeedleEquipCue.TryMarkFirstEquip(NewNeedleEquipCue.Identity(layoutSeed, generation, logical)) && !silent)
				{
					AuthoredClipSfx.PlayLocal(NewNeedleEquipCue.Clip, 0.8f);
				}
			}
		}

		public void TickServerFootsteps(bool grounded, bool hasMovementInput, bool crouched, bool sprinting, bool beingCarried)
		{
			if (!base.IsSpawned || !base.IsServer || player == null || player.Body == null)
			{
				return;
			}
			if (locomotion != null && locomotion.isActiveAndEnabled)
			{
				serverStepProgress = 0f;
				return;
			}
			if (((!grounded || !hasMovementInput) | beingCarried) || library == null || !library.HasFootstepClips)
			{
				serverStepProgress = 0f;
				return;
			}
			Vector3 vector;
			if (player.Body.isKinematic)
			{
				Vector3 position = player.transform.position;
				vector = (hasLastFootstepPosition ? Vector3.ProjectOnPlane((position - lastFootstepPosition) / Mathf.Max(0.0001f, Time.fixedDeltaTime), Vector3.up) : Vector3.zero);
				lastFootstepPosition = position;
				hasLastFootstepPosition = true;
			}
			else
			{
				vector = Vector3.ProjectOnPlane(player.Body.linearVelocity, Vector3.up);
				lastFootstepPosition = player.transform.position;
				hasLastFootstepPosition = true;
			}
			float magnitude = vector.magnitude;
			if (!IsFinite(magnitude) || magnitude < minimumStepSpeed)
			{
				serverStepProgress = 0f;
				return;
			}
			float num = (crouched ? crouchStepDistance : (sprinting ? sprintStepDistance : walkStepDistance));
			serverStepProgress += magnitude * Time.fixedDeltaTime;
			if (!(serverStepProgress < num))
			{
				serverStepProgress %= num;
				FootstepSurface surface = ClassifyServerFootstepSurface();
				byte variant = NextShuffledFootstepVariant(surface, crouched);
				PlayFootstepClientRpc(variant, crouched, (byte)surface);
			}
		}

		public void ResetFootstepCadenceServer()
		{
			if (base.IsServer)
			{
				serverStepProgress = 0f;
			}
		}

		public void PlayGrabServer(HandSide hand)
		{
			if (base.IsSpawned && base.IsServer && !(library == null) && library.HasGrabClips)
			{
				byte variant = (byte)(serverGrabSequence++ + ((hand == HandSide.Right) ? 1u : 0u));
				PlayGrabClientRpc(variant);
			}
		}

		public void PlayReleaseServer(HandSide hand)
		{
			if (base.IsSpawned && base.IsServer && !(library == null) && library.HasReleaseClips)
			{
				byte variant = (byte)(serverReleaseSequence++ + ((hand == HandSide.Right) ? 1u : 0u));
				PlayReleaseClientRpc(variant);
			}
		}

		[ClientRpc(Delivery = RpcDelivery.Unreliable)]
		private void PlayFootstepClientRpc(byte variant, bool crouched, byte surface)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				ClientRpcParams clientRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendClientRpc(3253527436u, clientRpcParams, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in variant, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in crouched, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in surface, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 3253527436u, clientRpcParams, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute || (!networkManager.IsClient && !networkManager.IsHost))
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			if (!(library == null) && (!(locomotion != null) || !locomotion.isActiveAndEnabled))
			{
				FootstepSurface surface2 = (FootstepSurface)surface;
				AudioClip clip = ((!base.IsOwner && IsBeyondFarFootstepDistance()) ? library.GetRemoteFootstep(surface2, crouched, variant) : library.GetLocalFootstep(surface2, crouched, variant));
				Vector3 vector = ResolveFallbackFootPosition();
				EnsureFootstepSource();
				PositionFootstepSource(footstepSource, vector);
				if (footstepSource != null)
				{
					footstepSource.pitch = OilFootstepPitch(surface2, vector);
				}
				GameplaySfxPlayback.PlayOneShot((footstepSource != null) ? footstepSource : spatialSource, clip, ResolveFootstepVolume(surface2));
				FootstepDust.Emit(vector, Vector3.up, surface2, crouched);
			}
		}

		private void HandleProceduralFootPlant(HandSide side, Vector3 animatedFootPosition)
		{
			PlayProceduralFootstep(side, animatedFootPosition);
		}

		private void HandleProceduralLanding(Vector3 leftFootPosition, Vector3 rightFootPosition)
		{
			if (TryBeginProceduralContact(gaitPlant: false))
			{
				Vector3 vector = ResolveFootstepContact(leftFootPosition, out var surfaceCollider, out var surfaceNormal);
				Vector3 vector2 = ResolveFootstepContact(rightFootPosition, out var surfaceCollider2, out var surfaceNormal2);
				FootstepSurface footstepSurface = ClassifyFootstepAt(vector, surfaceCollider);
				FootstepSurface rightSurface = ClassifyFootstepAt(vector2, surfaceCollider2);
				bool isCrouched = player.IsCrouched;
				Vector3 soundPosition = Vector3.Lerp(vector, vector2, 0.5f);
				PlayProceduralFootstepAudio(HandSide.Left, soundPosition, footstepSurface, isCrouched);
				FootstepDust.EmitLanding(vector, surfaceNormal, footstepSurface, vector2, surfaceNormal2, rightSurface, isCrouched);
			}
		}

		private void PlayProceduralFootstep(HandSide side, Vector3 animatedFootPosition)
		{
			if (TryBeginProceduralContact(gaitPlant: true))
			{
				Vector3 vector = ResolveFootstepContact(animatedFootPosition, out var surfaceCollider, out var surfaceNormal);
				FootstepSurface surface = ClassifyFootstepAt(vector, surfaceCollider);
				bool isCrouched = player.IsCrouched;
				PlayProceduralFootstepAudio(side, vector, surface, isCrouched);
				FootstepDust.Emit(vector, surfaceNormal, surface, isCrouched);
			}
		}

		private bool TryBeginProceduralContact(bool gaitPlant)
		{
			if (!base.IsSpawned || library == null || player == null)
			{
				return false;
			}
			float unscaledTime = Time.unscaledTime;
			float num = minimumProceduralStepInterval;
			if (gaitPlant)
			{
				float magnitude = player.ReplicatedAnimationMove.magnitude;
				num = (player.IsCrouched ? crouchProceduralStepInterval : ((magnitude >= 0.82f) ? sprintProceduralStepInterval : walkProceduralStepInterval));
			}
			if (unscaledTime - lastProceduralFootstepAt < num)
			{
				return false;
			}
			lastProceduralFootstepAt = unscaledTime;
			return true;
		}

		private void PlayProceduralFootstepAudio(HandSide side, Vector3 soundPosition, FootstepSurface surface, bool crouched)
		{
			bool remoteAndFar = !base.IsOwner && IsBeyondFarFootstepDistance();
			AudioClip[] footstepBank = library.GetFootstepBank(surface, crouched, remoteAndFar);
			AudioClip audioClip = ((NonRepeatingClipBag)(surface switch
			{
				FootstepSurface.Grass => naturalFootstepBag, 
				FootstepSurface.Water => waterFootstepBag, 
				_ => hardFootstepBag, 
			}))?.Next(footstepBank);
			if (!(audioClip == null))
			{
				EnsureFootstepSource();
				AudioSource audioSource = ((side == HandSide.Left) ? footstepSource : secondaryFootstepSource);
				PositionFootstepSource(audioSource, soundPosition);
				if (audioSource != null)
				{
					audioSource.pitch = OilFootstepPitch(surface, soundPosition);
				}
				GameplaySfxPlayback.PlayOneShot((audioSource != null) ? audioSource : spatialSource, audioClip, ResolveFootstepVolume(surface));
			}
		}

		[ClientRpc]
		private void PlayGrabClientRpc(byte variant)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				ClientRpcParams clientRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendClientRpc(3638766048u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in variant, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 3638766048u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				float num = ((library != null) ? library.GetEventVolumeScale(GameplaySfxEvent.ItemPickup, variant) : 1f);
				GameplaySfxPlayback.PlayOneShot(spatialSource, library?.GetGrab(variant), grabVolume * num);
			}
		}

		[ClientRpc]
		private void PlayReleaseClientRpc(byte variant)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				ClientRpcParams clientRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendClientRpc(1599174131u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in variant, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 1599174131u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				GameplaySfxPlayback.PlayOneShot(spatialSource, library?.GetRelease(variant), releaseVolume);
			}
		}

		private void TickEquippedToolAudio()
		{
			if (!base.IsSpawned || player == null)
			{
				hasObservedEquippedTool = false;
				return;
			}
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if (activeLocalDirector == null)
			{
				hasObservedEquippedTool = false;
				return;
			}
			HayTool equippedTool = activeLocalDirector.GetEquippedTool(player.OwnerClientId);
			if (!hasObservedEquippedTool)
			{
				lastObservedEquippedTool = equippedTool;
				hasObservedEquippedTool = true;
			}
			else if (equippedTool != lastObservedEquippedTool)
			{
				HayTool hayTool = lastObservedEquippedTool;
				lastObservedEquippedTool = equippedTool;
				if (hayTool != HayTool.Hands)
				{
					PlayInventoryUnequip(hayTool);
				}
				if (equippedTool != HayTool.Hands)
				{
					PlayInventoryEquip(equippedTool);
				}
			}
		}

		private void PlayInventoryEquip(HayTool equipped)
		{
			if (equipped == HayTool.Tutorial || AutomationBalance.IsBlueprint(equipped) || equipped == HayTool.Conveyor || equipped == HayTool.Shredder)
			{
				GameplayEventSfx.PlayAttached(GameplaySfxEvent.GuideEquip, player.transform, 1f, inventoryEquipVolume);
				return;
			}
			switch (equipped)
			{
			case HayTool.Plunger:
				GameplayEventSfx.PlayAttached(GameplaySfxEvent.PlungerEquip, player.transform, 1f, 0.68f);
				return;
			case HayTool.UnlabeledPills:
				if (PlayItemClip(pillsEquip ?? (pillsEquip = LoadItemBank("PillsEquip1", "PillsEquip2")), inventoryEquipVolume))
				{
					return;
				}
				break;
			}
			if ((equipped != HayTool.Basketball || !PlayItemClip(basketballEquip ?? (basketballEquip = LoadItemBank("BasketballEquip")), inventoryEquipVolume)) && (equipped != HayTool.Bazooka || !PlayItemClip(bombLauncherEquip ?? (bombLauncherEquip = LoadItemBank("BombLauncherEquip")), inventoryEquipVolume)))
			{
				if (equipped == HayTool.Laser)
				{
					PlayItemClip(laserEquipAddon ?? (laserEquipAddon = LoadItemBank("LaserEquipAddon")), inventoryEquipVolume);
				}
				GameplayEventSfx.PlayAttached(GameplaySfxEvent.ItemPickup, player.transform, 1f, inventoryEquipVolume);
			}
		}

		private static AudioClip[] LoadItemBank(params string[] names)
		{
			List<AudioClip> list = new List<AudioClip>(names.Length);
			foreach (string text in names)
			{
				AudioClip audioClip = Resources.Load<AudioClip>("Audio/Items/" + text);
				if (audioClip != null)
				{
					list.Add(audioClip);
				}
			}
			return list.ToArray();
		}

		private bool PlayItemClip(AudioClip[] bank, float volume)
		{
			if (bank == null || bank.Length == 0 || spatialSource == null)
			{
				return false;
			}
			GameplaySfxPlayback.PlayOneShot(spatialSource, bank[itemClipSequence++ % bank.Length], volume);
			return true;
		}

		internal void PlayPillTaken()
		{
			PlayItemClip(takingPill ?? (takingPill = LoadItemBank("TakingPill")), 1f);
		}

		private void PlayInventoryUnequip(HayTool previouslyEquipped)
		{
			if (previouslyEquipped != HayTool.Tutorial && !AutomationBalance.IsBlueprint(previouslyEquipped))
			{
				switch (previouslyEquipped)
				{
				case HayTool.Conveyor:
				case HayTool.Shredder:
					break;
				case HayTool.Plunger:
					GameplayEventSfx.PlayAttached(GameplaySfxEvent.PlungerDrop, player.transform, 1f, 0.62f);
					break;
				default:
				{
					byte variant = (byte)(localInventoryUnequipSequence++ & 0xFF);
					GameplaySfxPlayback.PlayOneShot(spatialSource, library?.GetRelease(variant), inventoryUnequipVolume);
					break;
				}
				}
			}
		}

		private FootstepSurface ClassifyServerFootstepSurface()
		{
			return ClassifyFootstepAt(ResolveFallbackFootPosition(), (player != null) ? player.GroundedOn : null);
		}

		internal static FootstepSurface ClassifyFootstepAt(Vector3 position, Collider surfaceCollider)
		{
			if (!DuckLake.ContainsFootContact(position) && !OilPatchView.ContainsFootContact(position))
			{
				return ClassifyFootstepSurface(surfaceCollider);
			}
			return FootstepSurface.Water;
		}

		internal static float OilFootstepPitch(FootstepSurface surface, Vector3 position)
		{
			if (surface != FootstepSurface.Water || !OilPatchView.ContainsFootContact(position))
			{
				return 1f;
			}
			return 0.65f;
		}

		private static FootstepSurface ClassifyFootstepSurface(Collider surfaceCollider)
		{
			return FootstepDust.ClassifySurface(surfaceCollider);
		}

		private float ResolveFootstepVolume(FootstepSurface surface)
		{
			float num = (base.IsOwner ? localFootstepVolume : remoteFootstepVolume);
			return Mathf.Clamp01((surface == FootstepSurface.Grass || surface == FootstepSurface.Water) ? (num * 1.375f) : num);
		}

		private byte NextShuffledFootstepVariant(FootstepSurface surface, bool crouched)
		{
			EnsureShuffleBags();
			AudioClip[] array = ((library != null) ? library.GetFootstepBank(surface, crouched, remoteAndFar: false) : Array.Empty<AudioClip>());
			AudioClip audioClip = ((NonRepeatingClipBag)(surface switch
			{
				FootstepSurface.Grass => naturalFootstepBag, 
				FootstepSurface.Water => waterFootstepBag, 
				_ => hardFootstepBag, 
			}))?.Next(array);
			int num = Mathf.Min(array.Length, 256);
			for (int i = 0; i < num; i++)
			{
				if (array[i] == audioClip)
				{
					return (byte)i;
				}
			}
			return 0;
		}

		private void ResolveReferences()
		{
			if (player == null)
			{
				player = GetComponent<PhysicsPlayerController>();
			}
			if (spatialSource == null)
			{
				spatialSource = GetComponent<AudioSource>();
			}
			if (playerCapsule == null)
			{
				playerCapsule = GetComponent<CapsuleCollider>();
			}
			if (locomotion == null)
			{
				locomotion = GetComponent<ProceduralCrewLocomotion>();
			}
			if (Application.isPlaying && GetComponent<RagdollImpactAudio>() == null)
			{
				base.gameObject.AddComponent<RagdollImpactAudio>();
			}
			EnsureFootstepSource();
			EnsureShuffleBags();
		}

		private void ConfigureSource()
		{
			GameplaySfxPlayback.ConfigureSpatialSource(spatialSource, minimumAudibleDistance, maximumAudibleDistance);
			GameplaySfxPlayback.ConfigureSpatialSource(footstepSource, minimumAudibleDistance, maximumAudibleDistance);
			GameplaySfxPlayback.ConfigureSpatialSource(secondaryFootstepSource, minimumAudibleDistance, maximumAudibleDistance);
		}

		private void EnsureFootstepSource()
		{
			if (footstepSource == spatialSource)
			{
				footstepSource = null;
			}
			if (footstepSource == null)
			{
				Transform transform = base.transform.Find("Footstep Audio Origin");
				if (transform != null)
				{
					footstepSource = transform.GetComponent<AudioSource>();
				}
			}
			if (footstepSource == null && Application.isPlaying)
			{
				GameObject gameObject = new GameObject("Footstep Audio Origin");
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				footstepSource = gameObject.AddComponent<AudioSource>();
			}
			if (secondaryFootstepSource == spatialSource || secondaryFootstepSource == footstepSource)
			{
				secondaryFootstepSource = null;
			}
			if (secondaryFootstepSource == null)
			{
				Transform transform2 = base.transform.Find("Footstep Audio Origin Secondary");
				if (transform2 != null)
				{
					secondaryFootstepSource = transform2.GetComponent<AudioSource>();
				}
			}
			if (secondaryFootstepSource == null && Application.isPlaying)
			{
				GameObject gameObject2 = new GameObject("Footstep Audio Origin Secondary");
				gameObject2.transform.SetParent(base.transform, worldPositionStays: false);
				secondaryFootstepSource = gameObject2.AddComponent<AudioSource>();
			}
			if (footstepSource != null && spatialSource != null)
			{
				footstepSource.outputAudioMixerGroup = spatialSource.outputAudioMixerGroup;
				footstepSource.priority = spatialSource.priority;
			}
			if (secondaryFootstepSource != null && spatialSource != null)
			{
				secondaryFootstepSource.outputAudioMixerGroup = spatialSource.outputAudioMixerGroup;
				secondaryFootstepSource.priority = spatialSource.priority;
			}
		}

		private void EnsureShuffleBags()
		{
			if (naturalFootstepBag == null || hardFootstepBag == null || waterFootstepBag == null)
			{
				uint instanceID = (uint)GetInstanceID();
				if (naturalFootstepBag == null)
				{
					naturalFootstepBag = new NonRepeatingClipBag(instanceID ^ 0xA341316Cu);
				}
				if (hardFootstepBag == null)
				{
					hardFootstepBag = new NonRepeatingClipBag(instanceID ^ 0xC8013EA4u);
				}
				if (waterFootstepBag == null)
				{
					waterFootstepBag = new NonRepeatingClipBag(instanceID ^ 0xAD90777Du);
				}
			}
		}

		private void SubscribeToProceduralFootPlants()
		{
			if (Application.isPlaying && !(subscribedLocomotion == locomotion))
			{
				UnsubscribeFromProceduralFootPlants();
				if (!(locomotion == null))
				{
					locomotion.FootPlanted += HandleProceduralFootPlant;
					locomotion.Landed += HandleProceduralLanding;
					subscribedLocomotion = locomotion;
				}
			}
		}

		private void UnsubscribeFromProceduralFootPlants()
		{
			if (!(subscribedLocomotion == null))
			{
				subscribedLocomotion.FootPlanted -= HandleProceduralFootPlant;
				subscribedLocomotion.Landed -= HandleProceduralLanding;
				subscribedLocomotion = null;
			}
		}

		private Vector3 ResolveFootstepContact(Vector3 animatedFootPosition, out Collider surfaceCollider, out Vector3 surfaceNormal)
		{
			int num = Physics.RaycastNonAlloc(animatedFootPosition + Vector3.up * 0.32f, Vector3.down, FootstepGroundHits, 0.9f, -1, QueryTriggerInteraction.Ignore);
			float num2 = float.PositiveInfinity;
			Vector3 vector = Vector3.zero;
			Vector3 vector2 = Vector3.up;
			surfaceCollider = null;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = FootstepGroundHits[i];
				if (!(raycastHit.collider == null) && !raycastHit.collider.transform.IsChildOf(base.transform) && !(raycastHit.distance >= num2))
				{
					num2 = raycastHit.distance;
					vector = raycastHit.point;
					vector2 = raycastHit.normal;
					surfaceCollider = raycastHit.collider;
				}
			}
			if (surfaceCollider != null)
			{
				surfaceNormal = ((vector2.sqrMagnitude > 0.0001f) ? vector2.normalized : Vector3.up);
				return vector + Vector3.up * 0.025f;
			}
			surfaceCollider = ((player != null) ? player.GroundedOn : null);
			surfaceNormal = Vector3.up;
			return ResolveFallbackFootPosition();
		}

		private Vector3 ResolveFallbackFootPosition()
		{
			if (playerCapsule != null && playerCapsule.enabled)
			{
				Bounds bounds = playerCapsule.bounds;
				return new Vector3(bounds.center.x, bounds.min.y + 0.025f, bounds.center.z);
			}
			return ((player != null) ? player.transform.position : base.transform.position) + Vector3.up * 0.025f;
		}

		private void PositionFootstepSource(AudioSource source, Vector3 worldPosition)
		{
			EnsureFootstepSource();
			if (source != null)
			{
				source.transform.position = worldPosition;
			}
		}

		private bool IsBeyondFarFootstepDistance()
		{
			Vector3 position = base.transform.position;
			if (!TryResolveLocalAudioViewpoint(out var position2))
			{
				return false;
			}
			return (position2 - position).sqrMagnitude >= farFootstepDistance * farFootstepDistance;
		}

		private static bool TryResolveLocalAudioViewpoint(out Vector3 position)
		{
			if (cachedLocalListener != null && cachedLocalListener.isActiveAndEnabled)
			{
				position = cachedLocalListener.transform.position;
				return true;
			}
			cachedLocalListener = null;
			NetworkManager singleton = NetworkManager.Singleton;
			NetworkObject networkObject = ((singleton != null && singleton.LocalClient != null) ? singleton.LocalClient.PlayerObject : null);
			if (networkObject != null && networkObject.TryGetComponent<PhysicsPlayerController>(out var component) && component.ViewCamera != null)
			{
				cachedLocalViewCamera = component.ViewCamera;
				cachedLocalListener = cachedLocalViewCamera.GetComponent<AudioListener>();
				if (cachedLocalListener != null && cachedLocalListener.isActiveAndEnabled)
				{
					position = cachedLocalListener.transform.position;
					return true;
				}
			}
			Camera main = Camera.main;
			if (main != null && main.isActiveAndEnabled)
			{
				cachedLocalViewCamera = main;
				cachedLocalListener = main.GetComponent<AudioListener>();
				position = main.transform.position;
				return true;
			}
			if (cachedLocalViewCamera == null || !cachedLocalViewCamera.isActiveAndEnabled)
			{
				cachedLocalViewCamera = UnityEngine.Object.FindFirstObjectByType<Camera>(FindObjectsInactive.Exclude);
			}
			if (cachedLocalViewCamera != null && cachedLocalViewCamera.isActiveAndEnabled)
			{
				cachedLocalListener = cachedLocalViewCamera.GetComponent<AudioListener>();
				position = cachedLocalViewCamera.transform.position;
				return true;
			}
			position = default;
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

		protected override void __initializeVariables()
		{
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(2088260989u, __rpc_handler_2088260989, "NeedleEquippedOwnerRpc", RpcInvokePermission.Server);
			__registerRpc(3253527436u, __rpc_handler_3253527436, "PlayFootstepClientRpc", RpcInvokePermission.Server);
			__registerRpc(3638766048u, __rpc_handler_3638766048, "PlayGrabClientRpc", RpcInvokePermission.Server);
			__registerRpc(1599174131u, __rpc_handler_1599174131, "PlayReleaseClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_2088260989(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				ByteUnpacker.ReadValueBitPacked(reader, out int value);
				ByteUnpacker.ReadValueBitPacked(reader, out int value2);
				ByteUnpacker.ReadValueBitPacked(reader, out int value3);
				reader.ReadValueSafe(out bool value4, default(FastBufferWriter.ForPrimitives));
				((NetworkPlayerSfx)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((NetworkPlayerSfx)target).NeedleEquippedOwnerRpc(value, value2, value3, value4);
				((NetworkPlayerSfx)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3253527436(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out byte value, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out bool value2, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out byte value3, default(FastBufferWriter.ForPrimitives));
				((NetworkPlayerSfx)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((NetworkPlayerSfx)target).PlayFootstepClientRpc(value, value2, value3);
				((NetworkPlayerSfx)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3638766048(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out byte value, default(FastBufferWriter.ForPrimitives));
				((NetworkPlayerSfx)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((NetworkPlayerSfx)target).PlayGrabClientRpc(value);
				((NetworkPlayerSfx)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1599174131(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out byte value, default(FastBufferWriter.ForPrimitives));
				((NetworkPlayerSfx)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((NetworkPlayerSfx)target).PlayReleaseClientRpc(value);
				((NetworkPlayerSfx)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "NetworkPlayerSfx";
		}
	}
}
