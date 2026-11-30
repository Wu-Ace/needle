using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class AirstrikeRemoteFindItem : ChargedBuriedFindItem
	{
		private static readonly HashSet<AirstrikeRemoteFindItem> spawned = new HashSet<AirstrikeRemoteFindItem>();

		private readonly NetworkVariable<double> startedAt = new NetworkVariable<double>(-1.0);

		private readonly NetworkVariable<Vector3> routeForward = new NetworkVariable<Vector3>(Vector3.forward);

		private readonly NetworkVariable<Vector3> routeCenter = new NetworkVariable<Vector3>(Vector3.zero);

		private readonly NetworkVariable<float> routeRadius = new NetworkVariable<float>(20f);

		private readonly NetworkVariable<float> routeHeight = new NetworkVariable<float>(20f);

		private int nextBomb;
        private WildlifePlayArea giftArea;

		private double nextCheckpoint;

		private ulong initiator = ulong.MaxValue;

		private AirstrikeFlyby flyby;
        private RecoveryViewerGifts.Sender giftSender;

		private AirstrikeScore score;

		private bool scoreStarted;

		private readonly NetworkVariable<double> finalBombDroppedAt = new NetworkVariable<double>(-1.0);

		private bool sentByChat;
		// The embedded gift plugin launches a transient remote; native chat uses a purchased ID.
		private bool IsGift => sentByChat || base.FindId >= 4026531840u
			|| (base.FindId >= 3489660928u && base.FindId < 3758096384u);
		private readonly List<BombFindItem> giftBombs = new List<BombFindItem>();
        internal BombFindItem LeadingGiftBomb => giftBombs.Count != 0 ? giftBombs[0] : null;
		private double giftEffectsFinishedAt = -1.0;
		private AirstrikeGiftCamera giftCamera;

		
		internal bool ShowingDeparture => IsGift && finalBombDroppedAt.Value >= 0.0;
        private float FilmLead => IsGift ? AirstrikeIntro.RouteDelay : 0f;
        internal float ExpectedDuration => FilmLead + AirstrikePolicy.Duration(routeRadius.Value) - (IsGift ? AirstrikePolicy.GiftApproachAdvance : 0f);
		internal float ExpectedFirstDrop => ScheduledDropTime(0);

		private float ScheduledDropTime(int index) => FilmLead + AirstrikePolicy.DropTime(index, routeRadius.Value)
			- (IsGift ? AirstrikePolicy.GiftApproachAdvance : 0f);
		internal bool HasDropped => firstBombDropped.Value;
		private readonly NetworkVariable<bool> firstBombDropped = new NetworkVariable<bool>();


		internal static bool AnyActive
		{
			get
			{
				foreach (AirstrikeRemoteFindItem item in spawned)
				{
					if (item != null && item.IsSpawned && item.VariantStage == 1)
					{
						return true;
					}
				}
				return false;
			}
		}

		internal bool HasPendingPresentation
		{
			get
			{
				if (base.VariantStage != 1)
				{
					if (base.VariantStage == 2 && base.NetworkManager != null && startedAt.Value >= 0.0)
					{
						return base.NetworkManager.ServerTime.Time - startedAt.Value < (double)AirstrikeScore.TrackDuration;
					}
					return false;
				}
				return true;
			}
		}

		internal static bool AnyPendingPresentation
		{
			get
			{
				foreach (AirstrikeRemoteFindItem item in spawned)
				{
					if (item != null && item.IsSpawned && item.HasPendingPresentation)
					{
						return true;
					}
				}
				return false;
			}
		}

		internal float RouteYaw => Quaternion.LookRotation(routeForward.Value).eulerAngles.y;

		private Vector3 RouteCenter => routeCenter.Value;

		public override string DisplayName => GameLocalization.Text("DO NOT PRESS");

		public override bool IsAvailableAsHandheld => base.IsAvailableAsHandheld;

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			spawned.Add(this);
			if (base.IsServer && base.FindId >= 3489660928u && base.FindId < 3758096384u)
			{
				sentByChat = true;
			}
		}

		public override void OnNetworkDespawn()
		{
			spawned.Remove(this);
			if (giftCamera != null) giftCamera.EndStrike(base.VariantStage == 2);
			if (score != null)
			{
				score.Cancel();
			}
			ReleaseFlyby();
			base.OnNetworkDespawn();
		}

		internal void MarkSentByChatServer()
		{
			sentByChat = true;
		}

		internal bool BeginAirstrikeServer(PhysicsPlayerController player, bool fromChat = false)
		{
			if (!base.IsServer || !base.IsSpawned || base.VariantStage != 0 || base.SourceDirector == null || !FullGameToolPolicy.Allows(HayTool.AirstrikeRemote))
			{
				return false;
			}
			if ((fromChat ? base.SourceDirector.ChatAirstrikeBlocked : base.SourceDirector.AirstrikeEventBlocked) || AnyActive)
			{
				return false;
			}
			Vector3 value = Vector3.ProjectOnPlane(player.ServerViewRotation * Vector3.forward, Vector3.up).normalized;
			if (value.sqrMagnitude < 0.5f)
			{
				value = Vector3.forward;
			}
			routeForward.Value = value;
			initiator = player.OwnerClientId;
			routeRadius.Value = AirstrikePolicy.Radius(base.SourceDirector.DomeRadius);
			routeHeight.Value = base.SourceDirector.DomeHeight;
			// Start the plane immediately, including legacy gift routes that omit fromChat.
			giftSender=RecoveryGiftPanel.OriginalSender;
            StartServer(0f, 0);
			return true;
		}

		internal void RestoreAirstrikeServer(float elapsed, int bombIndex, float radius, float height, float? savedYaw = null)
		{
			if (base.IsServer && !(base.SourceDirector == null))
			{
				routeForward.Value = (savedYaw.HasValue ? (Quaternion.Euler(0f, savedYaw.Value, 0f) * Vector3.forward) : base.transform.forward);
				routeRadius.Value = AirstrikePolicy.Radius((radius > 0f) ? radius : base.SourceDirector.DomeRadius);
				routeHeight.Value = ((height > 0f) ? height : base.SourceDirector.DomeHeight);
				StartServer(elapsed, bombIndex);
			}
		}

		private void StartServer(float elapsed, int bombIndex)
		{
			float max = ExpectedDuration;
			elapsed = (float.IsFinite(elapsed) ? Mathf.Clamp(elapsed, 0f - AirstrikePolicy.ActivationDelaySeconds, max) : 0f);
			nextBomb = Mathf.Clamp(bombIndex, 0, AirstrikePolicy.BombCount);
			firstBombDropped.Value = nextBomb > 0;
			routeCenter.Value = base.SourceDirector.DomeCenterWorld;
			SetVariantStageServer(1);
			startedAt.Value = base.NetworkManager.ServerTime.Time - (double)elapsed;
			finalBombDroppedAt.Value = ((nextBomb >= AirstrikePolicy.BombCount) ? base.NetworkManager.ServerTime.Time : (-1.0));
			FlushPersistenceServer();
			base.SourceDirector.PersistAirstrikeServer(base.FindId, active: true, Mathf.Max(0f, elapsed), nextBomb, routeRadius.Value, routeHeight.Value);
		}

		internal void FinishAirstrikeServer(bool cancelled = false)
		{
			if (base.IsServer && (base.VariantStage == 1 || (cancelled && base.VariantStage == 2)))
			{
				base.SourceDirector?.PersistAirstrikeServer(base.FindId, active: false, 0f, nextBomb, routeRadius.Value, routeHeight.Value);
				SetVariantStageServer(cancelled ? 3 : 2);
				if (giftCamera != null) giftCamera.EndStrike(!cancelled);
				FlushPersistenceServer();
			}
		}

		protected override void OnServerFixedUpdate()
		{
			base.OnServerFixedUpdate();
			if (sentByChat && base.VariantStage >= 2 && !HasPendingPresentation)
			{
				ReportStateServer(BuriedFindLifecycle.Consumed, base.VariantStage, 0uL);
				RuntimeNetworkSpawner.DespawnServer(base.NetworkObject);
				return;
			}
			if (base.VariantStage != 1 || base.SourceDirector == null)
			{
				return;
			}
			double time = base.NetworkManager.ServerTime.Time;
			float num = (float)(time - startedAt.Value);
			int previousBomb = nextBomb;
			if (nextBomb < AirstrikePolicy.BombCount && num >= ScheduledDropTime(nextBomb))
			{
				Vector3 position = AirstrikePolicy.DropPosition(RouteCenter, routeForward.Value, routeRadius.Value, routeHeight.Value, nextBomb, base.FindId);
				if (IsGift)
                {
                    giftArea ??= WildlifePlayArea.Capture(RouteCenter, routeRadius.Value + 45f);
                    float angle = nextBomb * 2.399963f + AirstrikePolicy.Random01(base.FindId, 0, 6571u) * Mathf.PI * 2f;
                    var edge = giftArea.HasFence ? giftArea.PointNearBoundary(angle, 0f)
                        : giftArea.Center + new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * giftArea.Radius;
                    // Interleave rings so each wave reaches both the interior and the perimeter.
                    float ring = (nextBomb * 7 % 13 + .5f) / 13f;
                    var impact = Vector3.Lerp(giftArea.Center, edge, Mathf.Sqrt(ring));
                    position = new Vector3(impact.x, position.y, impact.z);
                }
                BombFindItem bombFindItem = BuriedFindRuntimeCoordinator.SpawnPurchasedExplosiveServer(base.SourceDirector, BuriedFindType.Bomb, new Pose(position, Quaternion.identity), out var _) as BombFindItem;
				if (bombFindItem != null)
				{
					bombFindItem.GiftSender=giftSender;
                    bombFindItem.BeginAirstrikeDropServer(initiator, IsGift);
					firstBombDropped.Value = true;
					if (IsGift)
                    {
                        giftBombs.Add(bombFindItem);
                        if (giftSender != null)
                        {
                            giftSender.Models ??= new List<Transform>();
                            giftSender.Models.Add(bombFindItem.transform);
                        }
                    }
					nextBomb++;
					if (!IsGift && nextBomb == AirstrikePolicy.BombCount)
					{
						finalBombDroppedAt.Value = time;
					}
				}
				else
				{
					if (num < ScheduledDropTime(nextBomb) + 1f)
					{
						return;
					}
					Debug.LogWarning($"[Airstrike] Bomb {nextBomb} could not spawn and was skipped.");
					nextBomb++;
					if (!IsGift && nextBomb == AirstrikePolicy.BombCount)
					{
						finalBombDroppedAt.Value = time;
					}
				}
			}
			if (nextBomb != previousBomb || time >= nextCheckpoint)
			{
				nextCheckpoint = time + 0.25;
				base.SourceDirector.PersistAirstrikeServer(base.FindId, active: true, Mathf.Max(0f, num), nextBomb, routeRadius.Value, routeHeight.Value);
			}
			if (IsGift && nextBomb >= AirstrikePolicy.BombCount && giftEffectsFinishedAt < 0.0)
			{
				giftBombs.RemoveAll(bomb => bomb == null || !bomb.IsSpawned);
				if (giftBombs.Count == 0)
				{

					// Give the last impact smoke time to dissipate.
					finalBombDroppedAt.Value = time;
                    giftEffectsFinishedAt = time + Math.Max(2.0, ExplosionFlashPresentation.GiftBlastLifetime + 0.15);
				}
			}
			bool finished = IsGift
				? num >= ExpectedDuration && giftEffectsFinishedAt >= 0.0 && time >= giftEffectsFinishedAt
				: num >= AirstrikePolicy.Duration(routeRadius.Value) && nextBomb >= AirstrikePolicy.BombCount
					&& finalBombDroppedAt.Value >= 0.0 && time >= finalBombDroppedAt.Value + 2.0;
			if (finished)
			{

				base.SourceDirector.PersistAirstrikeServer(base.FindId, active: false, num, nextBomb, routeRadius.Value, routeHeight.Value);
				FinishAirstrikeServer();
			}
		}

		protected override void UpdateItemPresentation()
		{
			base.UpdateItemPresentation();
			if (base.VariantStage != 1 || base.NetworkManager == null || startedAt.Value < 0.0)
			{
				if (score != null)
				{
					if (base.VariantStage == 3)
					{
						score.Cancel();
					}
					else if (base.VariantStage == 2)
					{
						score.FadeOut(1.5f);
					}
				}
				ReleaseFlyby();
				return;
			}
			double time = base.NetworkManager.ServerTime.Time;
			float num = (float)(time - startedAt.Value);
			flyby = AirstrikeFlyby.Track(flyby, this, base.FindId, new AirstrikeFlyby.Route
			{
				Center = RouteCenter,
				Forward = routeForward.Value,
				Radius = routeRadius.Value,
				Height = routeHeight.Value,
				StartedAt = startedAt.Value + FilmLead,
				FinalDropAt = finalBombDroppedAt.Value,
				ShortApproach = IsGift
			}, time);
			if(giftSender!=null && flyby)giftSender.Model=flyby.transform;
            if (IsGift && giftCamera == null && flyby != null && num >= 0f && !HasDropped)
			{
				giftCamera = new GameObject("Airstrike gift camera").AddComponent<AirstrikeGiftCamera>();
				giftCamera.Initialize(this, flyby, routeForward.Value);
			}
			if (num >= FilmLead && !scoreStarted)
			{
				scoreStarted = true;
				GameObject gameObject = new GameObject("Airstrike music and siren");
				if (base.SourceDirector != null)
				{
					gameObject.transform.SetParent(base.SourceDirector.transform, worldPositionStays: false);
				}
				score = gameObject.AddComponent<AirstrikeScore>();
				score.Begin(num - FilmLead);
			}
		}

		protected override void OnEnable()
		{
			base.OnEnable();
			if (base.IsSpawned)
			{
				spawned.Add(this);
			}
		}

		protected override void OnDisable()
		{
			spawned.Remove(this);
			if (giftCamera != null) giftCamera.EndStrike(base.VariantStage == 2);
			if (score != null)
			{
				score.Cancel();
			}
			ReleaseFlyby(base.IsSpawned && base.VariantStage == 1);
			base.OnDisable();
		}

		internal float GiftElapsed => base.NetworkManager == null ? -1f : (float)(base.NetworkManager.ServerTime.Time - startedAt.Value);

		private void ReleaseFlyby(bool keepFlying = false)
		{
			if (flyby != null)
			{
				flyby.Release(this, !keepFlying && base.VariantStage != 2);
			}
			flyby = null;
		}

		internal static void PrewarmPlane()
		{
			GameObject gameObject = global::RecoveryArt.LoadModel("FullGameTools/Airstrike Plane Visual");
			global::RecoveryArt.LoadMaterial("NeedleInAHaystack/Materials/RoughParticles");
			global::RecoveryArt.LoadMaterial("FullGameTools/Laser Beam");
			if (!(gameObject == null))
			{
				GameObject gameObject2 = new GameObject("Airstrike prewarm");
				gameObject2.SetActive(value: false);
				UnityEngine.Object.Instantiate(gameObject, gameObject2.transform);
				UnityEngine.Object.Destroy(gameObject2);
			}
		}

		protected override void __initializeVariables()
		{
			if (startedAt == null)
			{
				throw new Exception("AirstrikeRemoteFindItem.startedAt cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			startedAt.Initialize(this);
			__nameNetworkVariable(startedAt, "startedAt");
			NetworkVariableFields.Add(startedAt);
			if (routeForward == null)
			{
				throw new Exception("AirstrikeRemoteFindItem.routeForward cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			routeForward.Initialize(this);
			__nameNetworkVariable(routeForward, "routeForward");
			NetworkVariableFields.Add(routeForward);
			if (routeCenter == null)
			{
				throw new Exception("AirstrikeRemoteFindItem.routeCenter cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			routeCenter.Initialize(this);
			__nameNetworkVariable(routeCenter, "routeCenter");
			NetworkVariableFields.Add(routeCenter);
			if (routeRadius == null)
			{
				throw new Exception("AirstrikeRemoteFindItem.routeRadius cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			routeRadius.Initialize(this);
			__nameNetworkVariable(routeRadius, "routeRadius");
			NetworkVariableFields.Add(routeRadius);
			if (routeHeight == null)
			{
				throw new Exception("AirstrikeRemoteFindItem.routeHeight cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			routeHeight.Initialize(this);
			__nameNetworkVariable(routeHeight, "routeHeight");
			NetworkVariableFields.Add(routeHeight);
			if (finalBombDroppedAt == null)
			{
				throw new Exception("AirstrikeRemoteFindItem.finalBombDroppedAt cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			finalBombDroppedAt.Initialize(this);
			__nameNetworkVariable(finalBombDroppedAt, "finalBombDroppedAt");
			NetworkVariableFields.Add(finalBombDroppedAt);
			firstBombDropped.Initialize(this);
			__nameNetworkVariable(firstBombDropped, "firstBombDropped");
			NetworkVariableFields.Add(firstBombDropped);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			base.__initializeRpcs();
		}

		protected override string __getTypeName()
		{
			return "AirstrikeRemoteFindItem";
		}
	}
}
