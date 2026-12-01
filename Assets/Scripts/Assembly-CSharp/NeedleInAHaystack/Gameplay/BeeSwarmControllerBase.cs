using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[RequireComponent(typeof(NetworkObject))]
	public class BeeSwarmControllerBase : NetworkBehaviour, ILivingExplosionReceiver, IAnimalToolTarget
	{
		private static readonly List<BeeSwarmControllerBase> activeSwarms = new List<BeeSwarmControllerBase>();

		private static readonly RaycastHit[] suctionHits = new RaycastHit[64];

		private const float MaximumChaseSpeed = 4.6f;

		private const double NoDamageRetreatDelaySeconds = 10.0;

		private const double RetreatFlightSeconds = 3.2;

		private const float RetreatFlightSpeed = 8.5f;

		[SerializeField]
		[Min(1f)]
		private float lifetimeSeconds = 7f;

		[SerializeField]
		[Min(0.1f)]
		private float chaseSpeed = 5.2f;

		[SerializeField]
		[Min(0.1f)]
		private float retargetInterval = 0.4f;

		[SerializeField]
		[Min(0.1f)]
		private float damagePulseInterval = 0.7f;

		[SerializeField]
		[Min(0f)]
		private float damagePerPulse = 20f;

		[SerializeField]
		[Min(0f)]
		private float damageRadius = 1.15f;

		[SerializeField]
		private ParticleSystem beeParticles;

		private readonly NetworkVariable<ulong> targetClientId = new NetworkVariable<ulong>(ulong.MaxValue);

		private readonly NetworkVariable<double> networkFadeAt = new NetworkVariable<double>(0.0);

		private readonly NetworkVariable<double> networkDespawnAt = new NetworkVariable<double>(0.0);

		private readonly NetworkVariable<double> networkPanicUntil = new NetworkVariable<double>(0.0);

		private readonly NetworkVariable<bool> networkRetreating = new NetworkVariable<bool>(value: false);

		private double despawnAt;

		private double lastDamageAt;

		private Vector3 retreatDirection;

		private float nextRetargetAt;

		private float nextDamageAt;

		private float nextPanicPresentationAt;

		private float nextLocalPanicRefreshAt;

		private ulong cachedPanicClientId = ulong.MaxValue;

		private ProceduralCrewLocomotion cachedPanicCrew;

		private const int DensityMultiplier = 9;
        private int authoredBeeParticleCap;

		private int toolStrikeHealth = 8;

		private Rigidbody toolStrikeBody;

		private double toolStrikePhysicsUntil;

		private ParticleSystem.Particle[] beeFadeParticles = Array.Empty<ParticleSystem.Particle>();

		private bool sentByChat;
        private bool presentedSting;

		bool ILivingExplosionReceiver.IsAliveForExplosion => base.IsSpawned;

		bool IAnimalToolTarget.CanReceiveToolStrike => toolStrikeHealth > 0;

		public static event Action<PlayerVitals, float, Vector3, bool> DamageRequestedServer;

		internal static bool WithinVacuumVolume(Ray ray, Vector3 point, float range, float radius)
		{
			Vector3 vector = point - ray.origin;
			float num = Vector3.Dot(vector, ray.direction);
			if (num >= 0f && num <= range)
			{
				return (vector - ray.direction * num).sqrMagnitude <= radius * radius;
			}
			return false;
		}

		internal static void VacuumServer(PhysicsPlayerController player, Ray ray, float range, float radius)
		{
			for (int num = activeSwarms.Count - 1; num >= 0; num--)
			{
				BeeSwarmControllerBase beeSwarmControllerBase = activeSwarms[num];
				if (!(beeSwarmControllerBase == null) && beeSwarmControllerBase.IsServer && beeSwarmControllerBase.IsSpawned && !(beeSwarmControllerBase.gameObject.scene != player.gameObject.scene) && WithinVacuumVolume(ray, beeSwarmControllerBase.transform.position, range, radius))
				{
					Vector3 vector = beeSwarmControllerBase.transform.position - ray.origin;
					int num2 = Physics.RaycastNonAlloc(ray.origin, vector.normalized, suctionHits, vector.magnitude, -1, QueryTriggerInteraction.Ignore);
					bool flag = num2 == suctionHits.Length;
					for (int i = 0; i < num2; i++)
					{
						if (flag)
						{
							break;
						}
						Transform transform = suctionHits[i].transform;
						flag = !transform.IsChildOf(player.transform) && !transform.IsChildOf(beeSwarmControllerBase.transform);
					}
					if (!flag)
					{
						beeSwarmControllerBase.toolStrikeHealth = 0;
						beeSwarmControllerBase.networkPanicUntil.Value = 0.0;
						RuntimeNetworkSpawner.DespawnServer(beeSwarmControllerBase.NetworkObject);
					}
				}
			}
		}

		internal void MarkSentByChatServer()
		{
            if (sentByChat) return;
			sentByChat = true;
            RecoveryGiftPanel.BindGiftSwarm(transform);
            if (beeParticles)
            {
                var main = beeParticles.main;
                main.startSizeMultiplier *= 2f;
            }
		}

		public void BeginServer()
		{
			if (base.IsServer)
			{
				despawnAt = (lastDamageAt = base.NetworkManager.ServerTime.Time) + (sentByChat ? 3.0 : Mathf.Max(lifetimeSeconds, 30f));
				networkDespawnAt.Value = despawnAt;
				networkFadeAt.Value = despawnAt - 0.45;
				networkPanicUntil.Value = 0.0;
				networkRetreating.Value = false;
				RetargetServer();
			}
		}

		bool IAnimalToolTarget.ReceiveToolStrikeServer(HayTool tool, Vector3 point, Vector3 direction, Vector3 origin)
		{
			if (!base.IsSpawned || !base.IsServer || toolStrikeHealth <= 0 || !AnimalToolCombat.IsWeapon(tool))
			{
				return false;
			}
			toolStrikeHealth = Mathf.Max(0, toolStrikeHealth - AnimalToolCombat.Damage(tool));
			if (toolStrikeBody == null && !TryGetComponent<Rigidbody>(out toolStrikeBody))
			{
				toolStrikeBody = base.gameObject.AddComponent<Rigidbody>();
			}
			toolStrikeBody.isKinematic = false;
			toolStrikeBody.useGravity = false;
			toolStrikeBody.linearDamping = 3f;
			toolStrikeBody.AddForce(AnimalToolCombat.Impulse(tool, direction), ForceMode.VelocityChange);
			toolStrikePhysicsUntil = Time.timeAsDouble + 0.45;
			nextDamageAt = Time.unscaledTime + 0.6f;
			PlayToolStrikeFeedbackRpc(point, toolStrikeHealth == 0);
			return true;
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server, Delivery = RpcDelivery.Unreliable)]
		private void PlayToolStrikeFeedbackRpc(Vector3 point, bool lethal)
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
				FastBufferWriter bufferWriter = __beginSendRpc(3711995849u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in point);
				bufferWriter.WriteValueSafe(in lethal, default(FastBufferWriter.ForPrimitives));
				__endSendRpc(ref bufferWriter, 3711995849u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				GameplayVfxRouter.PlayWildlifeDamage(base.transform, point, lethal);
			}
		}

		void ILivingExplosionReceiver.ReceiveExplosionServer(Vector3 origin)
		{
			if (base.IsServer && base.IsSpawned)
			{
				RuntimeNetworkSpawner.DespawnServer(base.NetworkObject);
			}
		}

		public override void OnNetworkSpawn()
		{
			if (!activeSwarms.Contains(this))
			{
				activeSwarms.Add(this);
			}
			LivingExplosionDamage.Register(this);
			base.OnNetworkSpawn();
			RecoveryGiftSound.Play("bee-flight", transform.position, transform, .53f);
            if(RecoveryGiftPanel.OriginalGift=="BeeSwarm")RecoveryGiftPanel.OriginalSender.Model=transform;
			if (beeParticles != null)
			{
				ParticleSystem.MainModule main = beeParticles.main;
				authoredBeeParticleCap = main.maxParticles;
				beeFadeParticles = new ParticleSystem.Particle[Mathf.Max(1, authoredBeeParticleCap)];
				var emission = beeParticles.emission;
                emission.rateOverTimeMultiplier *= DensityMultiplier;
                main.maxParticles = DensityMultiplier * BuriedBeePolishPolicy.ResolveReducedSwarmParticleCap(authoredBeeParticleCap, GameplayVfxRouter.ReducedParticles);
				beeParticles.Play(withChildren: true);
			}
			if (base.IsServer && despawnAt <= 0.0)
			{
				BeginServer();
			}
		}

		public override void OnNetworkDespawn()
		{
			activeSwarms.Remove(this);
            if (sentByChat && IsServer) RecoveryGiftPanel.FinishNativeActor(transform, "despawned");
			LivingExplosionDamage.Unregister(this);
			BuriedBeeBuzzPresentation.Release(ResolveBuzzSourceId());
			cachedPanicCrew = null;
			cachedPanicClientId = ulong.MaxValue;
			base.OnNetworkDespawn();
		}

		private void FixedUpdate()
		{
			if (!base.IsSpawned || !base.IsServer)
			{
				return;
			}
			if (!sentByChat && NeedleGameMode.IsFreePlayScene(this))
			{
				RuntimeNetworkSpawner.DespawnServer(base.NetworkObject);
				return;
			}
			double time = base.NetworkManager.ServerTime.Time;
			if (time >= despawnAt)
			{
				RuntimeNetworkSpawner.DespawnServer(base.NetworkObject);
				return;
			}
			if (toolStrikeBody != null && !toolStrikeBody.isKinematic)
			{
				if (Time.timeAsDouble < toolStrikePhysicsUntil)
				{
					return;
				}
				toolStrikeBody.linearVelocity = Vector3.zero;
				toolStrikeBody.isKinematic = true;
				if (toolStrikeHealth <= 0)
				{
					RuntimeNetworkSpawner.DespawnServer(base.NetworkObject);
					return;
				}
			}
			if (networkRetreating.Value)
			{
				Vector3 vector = new Vector3(Mathf.Sin(Time.time * 9.1f), Mathf.Sin(Time.time * 12.7f) * 0.35f, Mathf.Cos(Time.time * 8.4f)) * 0.35f;
				base.transform.position += (retreatDirection * 8.5f + vector) * Time.fixedDeltaTime;
				return;
			}
			if (time - lastDamageAt >= 10.0)
			{
				BeginRetreatServer(time);
				return;
			}
			bool flag = TryGetEligibleTarget(out var client);
			if (!flag || Time.unscaledTime >= nextRetargetAt)
			{
				RetargetServer();
				flag = TryGetEligibleTarget(out client);
			}
			if (!flag)
			{
				BeginRetreatServer(time);
				return;
			}
			if (Time.unscaledTime >= nextPanicPresentationAt)
			{
				nextPanicPresentationAt = Time.unscaledTime + 0.24f;
				networkPanicUntil.Value = base.NetworkManager.ServerTime.Time + 0.42;
			}
			Vector3 vector2 = client.PlayerObject.transform.position + Vector3.up * 1.1f;
			base.transform.position = Vector3.MoveTowards(base.transform.position, vector2, Mathf.Min(chaseSpeed * 1.06f, 4.6f) * Time.fixedDeltaTime);
			base.transform.position += new Vector3(Mathf.Sin(Time.time * 8.3f), Mathf.Sin(Time.time * 11.1f) * 0.4f, Mathf.Cos(Time.time * 7.7f)) * (0.25f * Time.fixedDeltaTime);
			if (!(Time.unscaledTime < nextDamageAt) && !((vector2 - base.transform.position).sqrMagnitude > damageRadius * damageRadius))
			{
				nextDamageAt = Time.unscaledTime + damagePulseInterval;
				PlayerVitals component = client.PlayerObject.GetComponent<PlayerVitals>();
				if (component != null)
				{
					DamageRequestedServer?.Invoke(component, damagePerPulse * 1.2f, base.transform.position, sentByChat);
					if (client.ClientId == NetworkManager.LocalClientId && IsHost)
                    {
                        RecoveryGiftSound.Play("bee-sting", vector2, volume: .48f);
                        if(!presentedSting){presentedSting=true; RecoveryToonFingerPose.StingPlayer(client.PlayerObject.gameObject,(float)(networkDespawnAt.Value-NetworkManager.ServerTime.Time));}
                    }
                    lastDamageAt = time;
					BeeHitClientRpc(targetClientId.Value, vector2);
				}
			}
		}

		private void BeginRetreatServer(double now)
		{
			Vector3 vector = base.transform.forward;
			if (base.NetworkManager.ConnectedClients.TryGetValue(targetClientId.Value, out var value) && value.PlayerObject != null)
			{
				vector = base.transform.position - value.PlayerObject.transform.position;
			}
			vector = Vector3.ProjectOnPlane(vector, Vector3.up);
			if (vector.sqrMagnitude < 0.01f)
			{
				vector = Vector3.right;
			}
			retreatDirection = (vector.normalized + Vector3.up * 0.48f).normalized;
			networkRetreating.Value = true;
			targetClientId.Value = ulong.MaxValue;
			networkPanicUntil.Value = 0.0;
			despawnAt = now + 3.2;
			networkDespawnAt.Value = despawnAt;
			networkFadeAt.Value = despawnAt - 0.45;
		}

		private void Update()
		{
			if (!base.IsSpawned || base.NetworkManager == null)
			{
				return;
			}
			double time = base.NetworkManager.ServerTime.Time;
			float num = ((networkFadeAt.Value <= 0.0 || networkDespawnAt.Value <= networkFadeAt.Value) ? 1f : Mathf.Clamp01((float)((networkDespawnAt.Value - time) / (networkDespawnAt.Value - networkFadeAt.Value))));
			BuriedBeeBuzzPresentation.Refresh(ResolveBuzzSourceId(), base.transform.position, num, allowScouts: false);
			RefreshReplicatedPanicPresentation();
			if (!(beeParticles == null) && !(networkFadeAt.Value <= 0.0))
			{
				bool reducedParticles = GameplayVfxRouter.ReducedParticles;
				ParticleSystem.MainModule main = beeParticles.main;
				int num2 = DensityMultiplier * BuriedBeePolishPolicy.ResolveReducedSwarmParticleCap(Mathf.Max(1, authoredBeeParticleCap), reducedParticles);
				if (main.maxParticles != num2)
				{
					main.maxParticles = num2;
				}
				ParticleSystem.EmissionModule emission = beeParticles.emission;
				emission.rateOverTimeMultiplier = DensityMultiplier * 22f * num * (reducedParticles ? 0.45f : 1f);
				if (beeFadeParticles == null || beeFadeParticles.Length < main.maxParticles)
				{
					beeFadeParticles = new ParticleSystem.Particle[Mathf.Max(1, main.maxParticles)];
				}
				int particles = beeParticles.GetParticles(beeFadeParticles);
                var view = sentByChat ? Camera.main : null;
                Vector3 across = view ? view.transform.right : Vector3.right;
                Vector3 heading = Vector3.Cross(across,Vector3.up).normalized;
                float span = view ? Mathf.Clamp(view.aspect,1f,2.4f) * 2.45f : 4.4f;
                var space = main.simulationSpace == ParticleSystemSimulationSpace.Custom ? main.customSimulationSpace : beeParticles.transform;
				byte a = (byte)Mathf.RoundToInt(num * 255f);
				for (int i = 0; i < particles; i++)
				{
                    if (sentByChat)
                    {
                        uint seed = beeFadeParticles[i].randomSeed;
                        float phase = (seed % 1021) * .006154f;
                        float clock = (float)time * (1.4f + (seed % 7) * .14f);
                        Vector3 world = transform.position + across * (Mathf.Sin(clock + phase) * span)
                            + Vector3.up * (Mathf.Sin(clock * 1.21f + phase * 3f) * 2.5f + .5f)
                            + heading * (Mathf.Cos(clock + phase) * 1.1f);
                        beeFadeParticles[i].position = main.simulationSpace == ParticleSystemSimulationSpace.World || !space ? world : space.InverseTransformPoint(world);
                    }
					Color32 startColor = beeFadeParticles[i].startColor;
					startColor.a = a;
					beeFadeParticles[i].startColor = startColor;
				}
				if (particles > 0)
				{
					beeParticles.SetParticles(beeFadeParticles, particles);
				}
				if (num <= 0.02f && beeParticles.isEmitting)
				{
					beeParticles.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmitting);
				}
			}
		}

		private void RefreshReplicatedPanicPresentation()
		{
			if (!(base.NetworkManager == null) && targetClientId.Value != ulong.MaxValue && !(networkPanicUntil.Value <= base.NetworkManager.ServerTime.Time) && !(Time.unscaledTime < nextLocalPanicRefreshAt))
			{
				nextLocalPanicRefreshAt = Time.unscaledTime + 0.14f;
				ProceduralCrewLocomotion proceduralCrewLocomotion = ResolveCrew(targetClientId.Value);
				if (!(proceduralCrewLocomotion == null))
				{
					proceduralCrewLocomotion.TriggerBeePanicPresentation(0.34f);
					BeePanicGesturePresentation.Ensure(proceduralCrewLocomotion)?.RefreshPanic(0.34f);
				}
			}
		}

		[ClientRpc]
		private void BeeHitClientRpc(ulong clientId, Vector3 hitPosition)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(2876952670u, clientRpcParams, RpcDelivery.Reliable);
				BytePacker.WriteValueBitPacked(bufferWriter, clientId);
				bufferWriter.WriteValueSafe(in hitPosition);
				__endSendClientRpc(ref bufferWriter, 2876952670u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (clientId == networkManager.LocalClientId && !networkManager.IsHost)
                {
                    RecoveryGiftSound.Play("bee-sting", hitPosition, volume: .48f);
                    if(!presentedSting){presentedSting=true; RecoveryToonFingerPose.StingPlayer(networkManager.LocalClient.PlayerObject?.gameObject,(float)(networkDespawnAt.Value-NetworkManager.ServerTime.Time));}
                }
                ProceduralCrewLocomotion proceduralCrewLocomotion = ResolveCrew(clientId);
				if (!(proceduralCrewLocomotion == null))
				{
					BuriedBeeBuzzPresentation.Surge(ResolveBuzzSourceId(), hitPosition);
					GameplayVfxRouter.Play(GameplayVfxEvent.ContactPuff, hitPosition, Vector3.up, 0.72f);
					BeePanicGesturePresentation.Ensure(proceduralCrewLocomotion)?.TriggerHit();

				}
			}
		}

		private ProceduralCrewLocomotion ResolveCrew(ulong clientId)
		{
			if (cachedPanicCrew != null && cachedPanicClientId == clientId)
			{
				if (!IsEligibleBeeTarget(cachedPanicCrew.GetComponent<PlayerVitals>()))
				{
					return null;
				}
				return cachedPanicCrew;
			}
			cachedPanicClientId = clientId;
			cachedPanicCrew = null;
			ProceduralCrewLocomotion[] array = UnityEngine.Object.FindObjectsByType<ProceduralCrewLocomotion>(FindObjectsSortMode.None);
			foreach (ProceduralCrewLocomotion proceduralCrewLocomotion in array)
			{
				NetworkObject networkObject = ((proceduralCrewLocomotion != null) ? proceduralCrewLocomotion.GetComponent<NetworkObject>() : null);
				if (!(networkObject == null) && networkObject.OwnerClientId == clientId && IsEligibleBeeTarget(networkObject.GetComponent<PlayerVitals>()))
				{
					cachedPanicCrew = proceduralCrewLocomotion;
					break;
				}
			}
			return cachedPanicCrew;
		}

		private uint ResolveBuzzSourceId()
		{
			return (uint)(int.MinValue | (int)(base.NetworkObjectId & 0x7FFFFFFF));
		}

		private static bool IsEligibleBeeTarget(PlayerVitals vitals)
		{
			if (vitals == null || !vitals.IsSpawned || vitals.IsDead || vitals.IsDowned)
			{
				return false;
			}
			PhysicsPlayerController component = vitals.GetComponent<PhysicsPlayerController>();
			if (component != null)
			{
				return !component.IsDeveloperSpectator;
			}
			return false;
		}

		private bool TryGetEligibleTarget(out NetworkClient client)
		{
			if (base.NetworkManager.ConnectedClients.TryGetValue(targetClientId.Value, out client) && client.PlayerObject != null)
			{
				return IsEligibleBeeTarget(client.PlayerObject.GetComponent<PlayerVitals>());
			}
			return false;
		}

		private void RetargetServer()
		{
			nextRetargetAt = Time.unscaledTime + retargetInterval;
			ulong num = ulong.MaxValue;
			float num2 = float.PositiveInfinity;
			foreach (NetworkClient connectedClients in base.NetworkManager.ConnectedClientsList)
			{
				if (!(connectedClients?.PlayerObject == null) && IsEligibleBeeTarget(connectedClients.PlayerObject.GetComponent<PlayerVitals>()))
				{
					float sqrMagnitude = (connectedClients.PlayerObject.transform.position - base.transform.position).sqrMagnitude;
					if (!(sqrMagnitude >= num2))
					{
						num2 = sqrMagnitude;
						num = connectedClients.ClientId;
					}
				}
			}
			if (num != targetClientId.Value)
			{
				networkPanicUntil.Value = 0.0;
			}
			targetClientId.Value = num;
		}

		protected override void __initializeVariables()
		{
			if (targetClientId == null)
			{
				throw new Exception("BeeSwarmControllerBase.targetClientId cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			targetClientId.Initialize(this);
			__nameNetworkVariable(targetClientId, "targetClientId");
			NetworkVariableFields.Add(targetClientId);
			if (networkFadeAt == null)
			{
				throw new Exception("BeeSwarmControllerBase.networkFadeAt cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkFadeAt.Initialize(this);
			__nameNetworkVariable(networkFadeAt, "networkFadeAt");
			NetworkVariableFields.Add(networkFadeAt);
			if (networkDespawnAt == null)
			{
				throw new Exception("BeeSwarmControllerBase.networkDespawnAt cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkDespawnAt.Initialize(this);
			__nameNetworkVariable(networkDespawnAt, "networkDespawnAt");
			NetworkVariableFields.Add(networkDespawnAt);
			if (networkPanicUntil == null)
			{
				throw new Exception("BeeSwarmControllerBase.networkPanicUntil cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkPanicUntil.Initialize(this);
			__nameNetworkVariable(networkPanicUntil, "networkPanicUntil");
			NetworkVariableFields.Add(networkPanicUntil);
			if (networkRetreating == null)
			{
				throw new Exception("BeeSwarmControllerBase.networkRetreating cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkRetreating.Initialize(this);
			__nameNetworkVariable(networkRetreating, "networkRetreating");
			NetworkVariableFields.Add(networkRetreating);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(3711995849u, __rpc_handler_3711995849, "PlayToolStrikeFeedbackRpc", RpcInvokePermission.Server);
			__registerRpc(2876952670u, __rpc_handler_2876952670, "BeeHitClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_3711995849(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				reader.ReadValueSafe(out bool value2, default(FastBufferWriter.ForPrimitives));
				((BeeSwarmControllerBase)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((BeeSwarmControllerBase)target).PlayToolStrikeFeedbackRpc(value, value2);
				((BeeSwarmControllerBase)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2876952670(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				ByteUnpacker.ReadValueBitPacked(reader, out ulong value);
				reader.ReadValueSafe(out Vector3 value2);
				((BeeSwarmControllerBase)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((BeeSwarmControllerBase)target).BeeHitClientRpc(value, value2);
				((BeeSwarmControllerBase)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "BeeSwarmControllerBase";
		}
	}
}
