using System;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(Rigidbody), typeof(AudioSource))]
	public sealed class NetworkGrabbableImpactSfx : NetworkBehaviour
	{
		[Header("References")]
		[SerializeField]
		private GameplaySfxLibrary library;

		[SerializeField]
		private Rigidbody body;

		[SerializeField]
		private GrabbableBody grabbable;

		[SerializeField]
		private AudioSource spatialSource;

		[SerializeField]
		private ImpactSoundMaterial impactMaterial;

		[Header("Impact response")]
		[SerializeField]
		[Min(0.01f)]
		private float minimumImpactSpeed = 1.35f;

		[SerializeField]
		[Min(0.01f)]
		private float strongImpactSpeed = 4.25f;

		[SerializeField]
		[Min(0.01f)]
		private float fullVolumeImpactSpeed = 7.5f;

		[SerializeField]
		[Min(0.01f)]
		private float impactCooldown = 0.14f;

		[SerializeField]
		[Min(0f)]
		private float spawnAndResetSuppression = 0.4f;

		[Tooltip("After two bodies separate, they must remain apart this long before that pair can create another impact. Suppresses stacked-body contact chatter.")]
		[SerializeField]
		[Min(0.01f)]
		private float contactRearmDelay = 0.65f;

		[Tooltip("A pair already touching may sound again only after settling below Quiet Speed, then receiving at least this much fresh normal-relative velocity.")]
		[SerializeField]
		[Min(0.01f)]
		private float meaningfulRenewedImpactSpeed = 2.2f;

		[SerializeField]
		[Min(0f)]
		private float contactQuietSpeed = 0.18f;

		[SerializeField]
		[Min(0.01f)]
		private float contactQuietRearmSeconds = 0.16f;

		[Header("Scrape response")]
		[Tooltip("Sliding slower than this along a contact raises no drag dust.")]
		[SerializeField]
		[Min(0.01f)]
		private float minimumScrapeSpeed = 0.7f;

		[SerializeField]
		[Min(0.01f)]
		private float fullScrapeSpeed = 5f;

		[SerializeField]
		[Min(0.02f)]
		private float scrapeInterval = 0.16f;

		[Header("Mix")]
		[SerializeField]
		[Range(0f, 1f)]
		private float minimumImpactVolume = 0.42f;

		[SerializeField]
		[Range(0f, 1f)]
		private float maximumImpactVolume = 0.92f;

		[SerializeField]
		[Range(0.1f, 3f)]
		private float minimumImpactPitch = 0.88f;

		[SerializeField]
		[Range(0.1f, 3f)]
		private float maximumImpactPitch = 1.08f;

		[SerializeField]
		[Min(0.01f)]
		private float minimumAudibleDistance = 1.2f;

		[SerializeField]
		[Min(0.1f)]
		private float maximumAudibleDistance = 24f;

		private double nextImpactTime;

		private double nextScrapeTime;

		private double suppressImpactsUntil;

		private uint serverImpactSequence;

		private bool subscribedToReset;

		private HayPiecePickup hayPickup;

		private readonly ImpactContactEpisodeGate contactEpisodes = new ImpactContactEpisodeGate();

		private readonly AudioShuffleBag impactBag = new AudioShuffleBag(2841391575u);

		private bool SilentImpossibleNeedle
		{
			get
			{
				HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
				if ((object)activeLocalDirector != null && activeLocalDirector.IsImpossible)
				{
					if (!(hayPickup != null) || !hayPickup.IsNeedle)
					{
						if (TryGetComponent<HayInventoryWorldItem>(out var component))
						{
							return component.Tool == HayTool.Needle;
						}
						return false;
					}
					return true;
				}
				return false;
			}
		}

		private void Reset()
		{
			ResolveReferences();
		}

		private void Awake()
		{
			ResolveReferences();
			ConfigureSource();
		}

		private void OnEnable()
		{
			ResolveReferences();
			SubscribeToReset();
		}

		private void OnDisable()
		{
			UnsubscribeFromReset();
			contactEpisodes.Clear();
		}

		private void OnValidate()
		{
			minimumImpactSpeed = Mathf.Max(0.01f, minimumImpactSpeed);
			strongImpactSpeed = Mathf.Max(minimumImpactSpeed, strongImpactSpeed);
			fullVolumeImpactSpeed = Mathf.Max(strongImpactSpeed, fullVolumeImpactSpeed);
			impactCooldown = Mathf.Max(0.01f, impactCooldown);
			spawnAndResetSuppression = Mathf.Max(0f, spawnAndResetSuppression);
			contactRearmDelay = Mathf.Max(0.01f, contactRearmDelay);
			meaningfulRenewedImpactSpeed = Mathf.Max(minimumImpactSpeed, meaningfulRenewedImpactSpeed);
			contactQuietSpeed = Mathf.Clamp(contactQuietSpeed, 0f, meaningfulRenewedImpactSpeed);
			contactQuietRearmSeconds = Mathf.Max(0.01f, contactQuietRearmSeconds);
			minimumScrapeSpeed = Mathf.Max(0.01f, minimumScrapeSpeed);
			fullScrapeSpeed = Mathf.Max(minimumScrapeSpeed, fullScrapeSpeed);
			scrapeInterval = Mathf.Max(0.02f, scrapeInterval);
			maximumImpactVolume = Mathf.Max(minimumImpactVolume, maximumImpactVolume);
			minimumImpactPitch = Mathf.Clamp(minimumImpactPitch, 0.1f, 3f);
			maximumImpactPitch = Mathf.Clamp(maximumImpactPitch, minimumImpactPitch, 3f);
			maximumAudibleDistance = Mathf.Max(minimumAudibleDistance, maximumAudibleDistance);
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			ResolveReferences();
			ConfigureSource();
			SubscribeToReset();
			if (base.IsServer)
			{
				nextImpactTime = 0.0;
				SuppressImpacts();
			}
		}

		public override void OnNetworkDespawn()
		{
			UnsubscribeFromReset();
			base.OnNetworkDespawn();
		}

		private void OnCollisionEnter(Collision collision)
		{
			if (SilentImpossibleNeedle || !base.IsSpawned || !base.IsServer || body == null || body.isKinematic || library == null || !library.HasImpactClips || collision == null)
			{
				return;
			}
			NetworkGrabbableImpactSfx componentInParent = collision.collider.GetComponentInParent<NetworkGrabbableImpactSfx>();
			if (!(componentInParent != null) || !(componentInParent != this) || !componentInParent.IsSpawned || base.NetworkObjectId <= componentInParent.NetworkObjectId)
			{
				float num = ResolveImpactSpeed(collision);
				double timeAsDouble = Time.timeAsDouble;
				ulong contactKey = ResolveContactKey(collision, componentInParent);
				bool num2 = contactEpisodes.TryBeginContact(contactKey, timeAsDouble, num, minimumImpactSpeed, meaningfulRenewedImpactSpeed, contactQuietSpeed, contactQuietRearmSeconds);
				contactEpisodes.Prune(timeAsDouble, 30.0);
				if (num2 && IsFinite(num) && !(timeAsDouble < nextImpactTime) && !(timeAsDouble < suppressImpactsUntil))
				{
					BroadcastImpactServer(collision, num, timeAsDouble);
				}
			}
		}

		private void OnCollisionExit(Collision collision)
		{
			if (base.IsSpawned && base.IsServer && collision != null)
			{
				NetworkGrabbableImpactSfx componentInParent = collision.collider.GetComponentInParent<NetworkGrabbableImpactSfx>();
				if (!(componentInParent != null) || !(componentInParent != this) || !componentInParent.IsSpawned || base.NetworkObjectId <= componentInParent.NetworkObjectId)
				{
					double timeAsDouble = Time.timeAsDouble;
					contactEpisodes.NoteSeparation(ResolveContactKey(collision, componentInParent), timeAsDouble, contactRearmDelay);
					contactEpisodes.Prune(timeAsDouble, 30.0);
				}
			}
		}

		private void OnCollisionStay(Collision collision)
		{
			if (SilentImpossibleNeedle || !base.IsSpawned || !base.IsServer || body == null || body.isKinematic || collision == null || collision.contactCount == 0)
			{
				return;
			}
			NetworkGrabbableImpactSfx componentInParent = collision.collider.GetComponentInParent<NetworkGrabbableImpactSfx>();
			if (componentInParent != null && componentInParent != this && componentInParent.IsSpawned && base.NetworkObjectId > componentInParent.NetworkObjectId)
			{
				return;
			}
			ContactPoint contact = collision.GetContact(0);
			double timeAsDouble = Time.timeAsDouble;
			ulong contactKey = ResolveContactKey(collision, componentInParent);
			float num = ResolveImpactSpeed(collision);
			if (contactEpisodes.TryContinueContact(contactKey, timeAsDouble, num, meaningfulRenewedImpactSpeed, contactQuietSpeed, contactQuietRearmSeconds) && IsFinite(num) && timeAsDouble >= nextImpactTime && timeAsDouble >= suppressImpactsUntil)
			{
				BroadcastImpactServer(collision, num, timeAsDouble);
			}
			if (!(hayPickup != null))
			{
				Vector3 vector = Vector3.ProjectOnPlane(collision.relativeVelocity, contact.normal);
				float magnitude = vector.magnitude;
				if (IsFinite(magnitude) && !(magnitude < minimumScrapeSpeed) && !(timeAsDouble < nextScrapeTime) && !(timeAsDouble < suppressImpactsUntil))
				{
					nextScrapeTime = timeAsDouble + (double)scrapeInterval;
					byte quantizedStrength = (byte)Mathf.RoundToInt(Mathf.InverseLerp(minimumScrapeSpeed, fullScrapeSpeed, magnitude) * 255f);
					ScrapeClientRpc(contact.point, vector / Mathf.Max(0.0001f, magnitude), quantizedStrength);
				}
			}
		}

		[ClientRpc(Delivery = RpcDelivery.Unreliable)]
		private void PlayImpactClientRpc(bool strong, bool metalOnMetal, byte variant, byte quantizedStrength, Vector3 contactPoint, bool duckImpact, bool paperImpact)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(2415937783u, clientRpcParams, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in strong, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in metalOnMetal, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in variant, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in quantizedStrength, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in contactPoint);
				bufferWriter.WriteValueSafe(in duckImpact, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in paperImpact, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 2415937783u, clientRpcParams, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute || (!networkManager.IsClient && !networkManager.IsHost))
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			if (SilentImpossibleNeedle)
			{
				return;
			}
			float num = (float)(int)quantizedStrength / 255f;
			if (paperImpact)
			{
				GameplayEventSfx.PlayWorld(GameplaySfxEvent.GuideDrop, contactPoint, Mathf.Lerp(0.97f, 1.03f, num), Mathf.Lerp(0.35f, 0.8f, num));
				return;
			}
			if (duckImpact)
			{
				GameplayEventSfx.PlayWorld(GameplaySfxEvent.DuckImpact, contactPoint, Mathf.Lerp(0.96f, 1.04f, num), Mathf.Lerp(0.65f, 1f, num));
				return;
			}
			float num2 = Mathf.Lerp(minimumImpactVolume, maximumImpactVolume, num);
			if (spatialSource != null)
			{
				spatialSource.pitch = Mathf.Lerp(minimumImpactPitch, maximumImpactPitch, num);
			}
			ImpactSoundMaterial impactSoundMaterial = ResolveImpactMaterial();
			GameplaySfxEvent? gameplaySfxEvent = (metalOnMetal ? new GameplaySfxEvent?(GameplaySfxEvent.MetalOnMetalImpact) : ((impactSoundMaterial == ImpactSoundMaterial.Metal) ? new GameplaySfxEvent?(ResolveMetalDropEvent()) : ((GameplaySfxEvent?)null)));
			AudioClip[] array = ((!(library != null)) ? null : (gameplaySfxEvent.HasValue ? library.GetEventBank(gameplaySfxEvent.Value) : library.GetImpactBank(impactSoundMaterial, strong)));
			AudioClip audioClip = impactBag.Next(array);
			int variant2 = ((array != null && audioClip != null) ? Array.IndexOf(array, audioClip) : variant);
			float num3 = ((library == null) ? 1f : (gameplaySfxEvent.HasValue ? library.GetEventVolumeScale(gameplaySfxEvent.Value, variant2) : library.GetImpactVolumeScale(impactSoundMaterial, variant2)));
			GameplaySfxPlayback.PlayOneShot(spatialSource, audioClip, num2 * num3);
			if (hayPickup == null)
			{
				ImpactDust.EmitImpact(contactPoint, num);
			}
		}

		[ClientRpc(Delivery = RpcDelivery.Unreliable)]
		private void ScrapeClientRpc(Vector3 contactPoint, Vector3 slideDirection, byte quantizedStrength)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(23123645u, clientRpcParams, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in contactPoint);
				bufferWriter.WriteValueSafe(in slideDirection);
				bufferWriter.WriteValueSafe(in quantizedStrength, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 23123645u, clientRpcParams, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (!(hayPickup != null))
				{
					ImpactDust.EmitScrape(contactPoint, slideDirection, (float)(int)quantizedStrength / 255f);
				}
			}
		}

		private void ResolveReferences()
		{
			if (body == null)
			{
				body = GetComponent<Rigidbody>();
			}
			if (grabbable == null)
			{
				grabbable = GetComponent<GrabbableBody>();
			}
			if (spatialSource == null)
			{
				spatialSource = GetComponent<AudioSource>();
			}
			if (hayPickup == null)
			{
				hayPickup = GetComponent<HayPiecePickup>();
			}
		}

		private ImpactSoundMaterial ResolveImpactMaterial()
		{
			if (impactMaterial != ImpactSoundMaterial.Auto)
			{
				return impactMaterial;
			}
			if (GetComponent<HayPiecePickup>() != null)
			{
				return ImpactSoundMaterial.Hay;
			}
			if (GetComponent<HayBucket>() != null)
			{
				return ImpactSoundMaterial.Wood;
			}
			if (GetComponent<HayWheelbarrowVehicle>() != null)
			{
				return ImpactSoundMaterial.Metal;
			}
			HayInventoryWorldItem component = GetComponent<HayInventoryWorldItem>();
			if (component != null)
			{
				if (component.Tool == HayTool.Conveyor && !component.ToolActive)
				{
					return ImpactSoundMaterial.Generic;
				}
				if (component.Tool != HayTool.Pitchfork && component.Tool != HayTool.Radio)
				{
					return ImpactSoundMaterial.Metal;
				}
				return ImpactSoundMaterial.Wood;
			}
			string text = base.name.ToLowerInvariant();
			if (text.Contains("hay") || text.Contains("wood") || text.Contains("crate") || text.Contains("radio") || text.Contains("bucket"))
			{
				return ImpactSoundMaterial.Wood;
			}
			if (text.Contains("metal") || text.Contains("wheelbarrow") || text.Contains("shovel") || text.Contains("detector") || text.Contains("vacuum") || text.Contains("pitchfork"))
			{
				return ImpactSoundMaterial.Metal;
			}
			return ImpactSoundMaterial.Generic;
		}

		private GameplaySfxEvent ResolveMetalDropEvent()
		{
			string text = base.name.ToLowerInvariant();
			if (text.Contains("needle") || text.Contains("nail") || text.Contains("small metal") || (body != null && body.mass <= 0.25f))
			{
				return GameplaySfxEvent.SmallMetalItemDrop;
			}
			return GameplaySfxEvent.MetalItemDrop;
		}

		private void ConfigureSource()
		{
			GameplaySfxPlayback.ConfigureSpatialSource(spatialSource, minimumAudibleDistance, maximumAudibleDistance);
		}

		private void SubscribeToReset()
		{
			if (!subscribedToReset && !(grabbable == null))
			{
				grabbable.ResetPerformed += HandleBodyReset;
				subscribedToReset = true;
			}
		}

		private void UnsubscribeFromReset()
		{
			if (subscribedToReset)
			{
				if (grabbable != null)
				{
					grabbable.ResetPerformed -= HandleBodyReset;
				}
				subscribedToReset = false;
			}
		}

		private void HandleBodyReset()
		{
			if (base.IsServer)
			{
				contactEpisodes.Clear();
				SuppressImpacts();
			}
		}

		internal void PrepareIntentionalDropServer(float settleSeconds = 0.08f)
		{
			if (base.IsServer)
			{
				nextImpactTime = Math.Min(val2: suppressImpactsUntil = Time.timeAsDouble + (double)Mathf.Max(0f, settleSeconds), val1: nextImpactTime);
				contactEpisodes.Clear();
			}
		}

		private void SuppressImpacts()
		{
			double val = Time.timeAsDouble + (double)spawnAndResetSuppression;
			suppressImpactsUntil = Math.Max(suppressImpactsUntil, val);
			nextImpactTime = Math.Max(nextImpactTime, suppressImpactsUntil);
			nextScrapeTime = Math.Max(nextScrapeTime, suppressImpactsUntil);
		}

		private static bool IsFinite(float value)
		{
			if (!float.IsNaN(value))
			{
				return !float.IsInfinity(value);
			}
			return false;
		}

		private void BroadcastImpactServer(Collision collision, float impactSpeed, double now)
		{
			nextImpactTime = now + (double)impactCooldown;
			bool strong = impactSpeed >= strongImpactSpeed;
			byte quantizedStrength = (byte)Mathf.RoundToInt(Mathf.InverseLerp(minimumImpactSpeed, fullVolumeImpactSpeed, Mathf.Min(impactSpeed, fullVolumeImpactSpeed)) * 255f);
			byte variant = (byte)serverImpactSequence++;
			Vector3 contactPoint = ((collision.contactCount > 0) ? collision.GetContact(0).point : base.transform.position);
			NetworkGrabbableImpactSfx networkGrabbableImpactSfx = ((collision.collider != null) ? collision.collider.GetComponentInParent<NetworkGrabbableImpactSfx>() : null);
			bool metalOnMetal = ResolveImpactMaterial() == ImpactSoundMaterial.Metal && networkGrabbableImpactSfx != null && networkGrabbableImpactSfx.ResolveImpactMaterial() == ImpactSoundMaterial.Metal;
			PlayImpactClientRpc(strong, metalOnMetal, variant, quantizedStrength, contactPoint, SearchPileModes.ActiveMode == SearchPileMode.GooseInDucks && (GetComponent<HayPiecePickup>() != null || collision.collider.GetComponentInParent<HayPiecePickup>() != null), IsGuideContact(this) || IsGuideContact(collision.collider));
		}

		private static bool IsGuideContact(Component contact)
		{
			HayInventoryWorldItem hayInventoryWorldItem = ((contact != null) ? contact.GetComponentInParent<HayInventoryWorldItem>() : null);
			if (hayInventoryWorldItem != null)
			{
				if (hayInventoryWorldItem.Tool != HayTool.Tutorial)
				{
					if (!hayInventoryWorldItem.ToolActive)
					{
						if (!AutomationBalance.IsBlueprint(hayInventoryWorldItem.Tool))
						{
							HayTool tool = hayInventoryWorldItem.Tool;
							return tool == HayTool.Conveyor || tool == HayTool.Shredder;
						}
						return true;
					}
					return false;
				}
				return true;
			}
			return false;
		}

		private static float ResolveImpactSpeed(Collision collision)
		{
			if (collision == null)
			{
				return 0f;
			}
			Vector3 relativeVelocity = collision.relativeVelocity;
			if (collision.contactCount <= 0)
			{
				return relativeVelocity.magnitude;
			}
			float num = 0f;
			for (int i = 0; i < collision.contactCount; i++)
			{
				float b = Mathf.Abs(Vector3.Dot(relativeVelocity, collision.GetContact(i).normal));
				num = Mathf.Max(num, b);
			}
			return num;
		}

		private static ulong ResolveContactKey(Collision collision, NetworkGrabbableImpactSfx otherImpactSfx)
		{
			if (otherImpactSfx != null && otherImpactSfx.IsSpawned)
			{
				return otherImpactSfx.NetworkObjectId;
			}
			UnityEngine.Object obj = ((collision != null && collision.rigidbody != null) ? ((Component)collision.rigidbody) : ((Component)(collision?.collider)));
			return (ulong)(long.MinValue | (uint)((obj != null) ? obj.GetInstanceID() : 0));
		}

		protected override void __initializeVariables()
		{
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(2415937783u, __rpc_handler_2415937783, "PlayImpactClientRpc", RpcInvokePermission.Server);
			__registerRpc(23123645u, __rpc_handler_23123645, "ScrapeClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_2415937783(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out bool value, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out bool value2, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out byte value3, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out byte value4, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out Vector3 value5);
				reader.ReadValueSafe(out bool value6, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out bool value7, default(FastBufferWriter.ForPrimitives));
				((NetworkGrabbableImpactSfx)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((NetworkGrabbableImpactSfx)target).PlayImpactClientRpc(value, value2, value3, value4, value5, value6, value7);
				((NetworkGrabbableImpactSfx)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_23123645(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				reader.ReadValueSafe(out Vector3 value2);
				reader.ReadValueSafe(out byte value3, default(FastBufferWriter.ForPrimitives));
				((NetworkGrabbableImpactSfx)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((NetworkGrabbableImpactSfx)target).ScrapeClientRpc(value, value2, value3);
				((NetworkGrabbableImpactSfx)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "NetworkGrabbableImpactSfx";
		}
	}
}
