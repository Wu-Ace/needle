using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class BombFindItem : ExplosiveFindItemBase
	{
		internal const int RocketVariant = 32;

		internal const int AirstrikeVariant = 31;
		internal const int HayAirstrikeVariant = 33;
		internal const float HayAirstrikeVisualScale = 20f;

		internal bool IsHayAirstrike => base.VariantStage == HayAirstrikeVariant;
		internal bool IsAirstrikeBomb => base.VariantStage == AirstrikeVariant || IsHayAirstrike;

		internal Transform EnlargedVisual { get; private set; }

		private AudioSource fallingSound;

		internal const float RocketSpeed = 28f;

		internal const float RocketRadius = 0.09f;

		private readonly RaycastHit[] rocketHits = new RaycastHit[64];

		private readonly Collider[] rocketOverlaps = new Collider[32];

		private PhysicsPlayerController shooter;

		private Vector3 flightDirection;

		private bool flying;

		private bool rocketVisualApplied;

		private const int MaximumWhistles = 3;

		private static readonly List<AudioSource> ActiveWhistles = new List<AudioSource>();

		protected override float BlastRadiusMultiplier
		{
			get
			{
				if (!IsAirstrikeBomb)
				{
					if (base.VariantStage != 32)
					{
						return 1f;
					}
					return 0.65f * NeedleHaystackPlayerScale.SizeRelativeToLargest((!(base.SourceDirector != null)) ? 1 : base.SourceDirector.TargetPlayerCount);
				}
				return AirstrikePolicy.BlastRadiusMultiplier;
			}
		}

		protected override float HayRemovalScale
		{
			get
			{
				if (!IsAirstrikeBomb)
				{
					return 1f;
				}
				return AirstrikePolicy.HayRemovalMultiplier;
			}
		}

		protected override float EffectRadiusScale
		{
			get
			{
				if (!IsAirstrikeBomb)
				{
					return 1f;
				}
				return AirstrikePolicy.EffectRadiusMultiplier;
			}
		}

		public override bool IsAvailableAsHandheld
		{
			get
			{
				if (base.VariantStage != 32 && !IsAirstrikeBomb)
				{
					return base.IsAvailableAsHandheld;
				}
				return false;
			}
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			if (base.IsServer && IsAirstrikeBomb)
			{
				flightDirection = Vector3.down;
				flying = true;
				if (IsHayAirstrike) PrepareHayBombVisual();
				if (base.Body != null)
				{
					base.Body.isKinematic = true;
					base.Body.useGravity = false;
				}
			}
		}

		private float impactRadius = RocketRadius;
		private Vector3 impactCenterOffset;
		private float impactBottomOffset;
		internal Vector3? GroundImpact { get; private set; }
		internal Vector3? GroundBlastVisual { get; private set; }
		internal static event System.Action<Vector3, bool> GiftGroundContact;

		internal void BeginAirstrikeDropServer(ulong client, bool cinematic)
		{
			if (base.IsServer && base.IsSpawned)
			{


				SetVariantStageServer(cinematic ? HayAirstrikeVariant : AirstrikeVariant);
				ArmAirstrikeFuseServer(client, float.PositiveInfinity);

				flightDirection = Vector3.down;
				flying = true;
				if (IsHayAirstrike) PrepareHayBombVisual();
				if (base.Body != null)
				{
					base.Body.isKinematic = true;
					base.Body.useGravity = false;
				}
				ReportStateServer(BuriedFindLifecycle.World, base.VariantStage, 0uL);
			}
		}

		internal bool TryLaunchRocketServer(PhysicsPlayerController player, Vector3 muzzle, Vector3 target, ulong client)
		{
			Vector3 direction = target - muzzle;
			if (!base.IsServer || !base.IsSpawned || base.IsLit || player == null || !FullGameToolPolicy.Allows(HayTool.Bazooka) || !IsValidRocketDirection(direction))
			{
				return false;
			}
			direction.Normalize();
			shooter = player;
			Vector3 vector = muzzle - player.ServerEyePosition;
			bool flag = vector.sqrMagnitude > 0.0001f && TryFindRocketImpact(player.ServerEyePosition, vector.normalized, vector.magnitude, out var _);
			if (flag)
			{
				muzzle = player.ServerEyePosition;
			}
			direction = (target - muzzle).normalized;
			bool inventoryStowed = base.InventoryStowed;
			if (inventoryStowed && !TryRestoreFromHotbarServer(new Pose(muzzle, Quaternion.LookRotation(direction))))
			{
				return false;
			}
			if (!inventoryStowed)
			{
				base.transform.SetPositionAndRotation(muzzle, Quaternion.LookRotation(direction));
			}
			if (!TryLightRocketFuseServer(client))
			{
				if (inventoryStowed)
				{
					TryStowInHotbarServer();
				}
				return false;
			}
			SetVariantStageServer(32);
			ReportStateServer(BuriedFindLifecycle.World, 32, 0uL);
			shooter = player;
			flightDirection = direction;
			flying = true;
			if (base.Body != null)
			{
				base.Body.isKinematic = true;
				base.Body.useGravity = false;
			}
			ApplyRocketVisual();
			if (flag)
			{
				flying = false;
				DetonateServer();
			}
			return true;
		}

		internal static bool IsValidRocketDirection(Vector3 direction)
		{
			if (float.IsFinite(direction.x) && float.IsFinite(direction.y) && float.IsFinite(direction.z) && direction.sqrMagnitude > 0.01f)
			{
				return float.IsFinite(direction.sqrMagnitude);
			}
			return false;
		}

		protected override void OnServerFixedUpdate()
		{
			base.OnServerFixedUpdate();
			if (base.IsSpawned && flying)
			{
				Vector3 position = base.transform.position;
				float num = ((IsAirstrikeBomb) ? AirstrikePolicy.FallSpeed((base.SourceDirector != null) ? base.SourceDirector.DomeHeight : 0f) : 28f) * Time.fixedDeltaTime;
				float nearest;
				bool flag = IsHayAirstrike ? TryGiftSurfaceImpact(position, num, out nearest)
					: TryFindRocketImpact(position, flightDirection, num, out nearest);
				if (flag && IsHayAirstrike)
                {
                    if (AirstrikeIntro.Playing) return;
                    GiftGroundContact?.Invoke(GroundImpact.Value, impactOnHay);
                }
                Vector3 position2 = position + flightDirection * (flag ? nearest : num);
				base.transform.position = position2;
				if (base.Body != null)
				{
					base.Body.position = position2;
				}
				if (flag)
				{
					flying = false;
					DetonateServer();
				}
			}
		}

		private bool impactOnHay;
        private bool TryGiftSurfaceImpact(Vector3 position, float travel, out float distance)
		{
			Vector3 foot = position + impactCenterOffset;
			float height = float.NegativeInfinity;
			foreach (var terrain in Terrain.activeTerrains)
			{
				var local = foot - terrain.transform.position;
				var size = terrain.terrainData.size;
				if (local.x >= 0f && local.z >= 0f && local.x < size.x && local.z < size.z)
					height = Mathf.Max(height, terrain.SampleHeight(foot) + terrain.transform.position.y);
			}

			float terrainHeight = height;
			Vector3 hay = default;
			bool haySurface = SourceDirector != null && SourceDirector.TryGetPhysicsHayTopAbove(foot, out hay)
				&& hay.y - 0.8f > height;
			if (haySurface) height = hay.y - 0.8f;
			if (!float.IsFinite(height) && SourceDirector != null) height = SourceDirector.DomeCenterWorld.y;
			distance = Mathf.Max(0f, position.y + impactBottomOffset - height);
			if (distance > travel) return false;

			GroundImpact = new Vector3(foot.x, height, foot.z);
			GroundBlastVisual = new Vector3(foot.x, float.IsFinite(terrainHeight) ? terrainHeight : height, foot.z);
			impactOnHay = haySurface;
			return true;
		}

		internal bool TryFindRocketImpact(Vector3 origin, Vector3 direction, float distance, out float nearest)
		{
			nearest = float.PositiveInfinity;
			int num = Physics.OverlapSphereNonAlloc(origin, impactRadius, rocketOverlaps, -1, QueryTriggerInteraction.Ignore);
			Collider[] array = rocketOverlaps;
			if (num == array.Length)
			{
				array = Physics.OverlapSphere(origin, impactRadius, -1, QueryTriggerInteraction.Ignore);
				num = array.Length;
			}
			for (int i = 0; i < num; i++)
			{
				if (IsRocketObstacle(array[i]))
				{
					nearest = 0f;
					return true;
				}
			}
			int num2 = Physics.SphereCastNonAlloc(origin, impactRadius, direction, rocketHits, distance, -1, QueryTriggerInteraction.Ignore);
			RaycastHit[] array2 = rocketHits;
			if (num2 == array2.Length)
			{
				array2 = Physics.SphereCastAll(origin, impactRadius, direction, distance, -1, QueryTriggerInteraction.Ignore);
				num2 = array2.Length;
			}
			for (int j = 0; j < num2; j++)
			{
				RaycastHit raycastHit = array2[j];
				if (IsRocketObstacle(raycastHit.collider))
				{
					nearest = Mathf.Min(nearest, raycastHit.distance);
				}
			}
			return float.IsFinite(nearest);
		}

		private bool IsRocketObstacle(Collider collider)
		{
			if (collider != null && (!IsAirstrikeBomb || (!PlayAreaCeiling.Is(collider) && !AirstrikeFlyby.IsPlaneCollider(collider))) && !collider.transform.IsChildOf(base.transform))
			{
				if (IsHayAirstrike && collider.GetComponentInParent<BombFindItem>() is { IsHayAirstrike: true }) return false;
				if (shooter != null)
				{
					return !collider.transform.IsChildOf(shooter.transform);
				}
				return true;
			}
			return false;
		}

		private void PrepareHayBombVisual()
		{
			if (EnlargedVisual != null || base.VisualRoot == null || base.VisualRoot == transform) return;
			EnlargedVisual = base.VisualRoot;
			EnlargedVisual.localScale *= HayAirstrikeVisualScale;
			var renderers = EnlargedVisual.GetComponentsInChildren<MeshRenderer>();
			if (renderers.Length == 0) return;
			Bounds bounds = renderers[0].bounds;
			foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
			impactCenterOffset = bounds.center - transform.position;
			impactBottomOffset = bounds.min.y - transform.position.y;
			impactRadius = Mathf.Max(RocketRadius, bounds.extents.x, bounds.extents.y, bounds.extents.z);
		}

		protected override void UpdateItemPresentation()
		{
			base.UpdateItemPresentation();
			if (IsHayAirstrike && EnlargedVisual == null && base.VisualRoot != null && base.VisualRoot != transform)
			{
				PrepareHayBombVisual();
			}
			if (base.VariantStage == 32)
			{
				ApplyRocketVisual();
			}
			if (IsAirstrikeBomb && fallingSound == null)
			{
				FogExemptPresentation.Apply(base.gameObject);
				fallingSound = base.gameObject.AddComponent<AudioSource>();
				GameplaySfxPlayback.ConfigureSpatialSource(fallingSound, 100f, 600f);
				fallingSound.priority = 48;
				fallingSound.rolloffMode = AudioRolloffMode.Linear;
				fallingSound.loop = false;
				fallingSound.clip = global::RecoveryAudio.Resolve(Resources.Load<AudioClip>("FullGameTools/Audio/BombFalling/BombFalling"));
				uint num = (uint)((int)base.NetworkObjectId * -1640531535);
				fallingSound.pitch = 0.86f + (float)(num % 29) * 0.01f;
				ActiveWhistles.RemoveAll((AudioSource source) => source == null || !source.isPlaying);
				GameplaySfxPlayback.ApplyLoopVolume(fallingSound, 0.35f);
				if (fallingSound.clip != null && ActiveWhistles.Count < 3)
				{
					fallingSound.Play();
					ActiveWhistles.Add(fallingSound);
				}
			}
			if (fallingSound != null)
			{
				GameplaySfxPlayback.ApplyLoopVolume(fallingSound, 0.35f);
			}
		}

		private void ApplyRocketVisual()
		{
			if (rocketVisualApplied)
			{
				return;
			}
			rocketVisualApplied = true;
			if (flying || !base.IsServer)
			{
				Collider[] componentsInChildren = GetComponentsInChildren<Collider>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					componentsInChildren[i].enabled = false;
				}
			}
			Renderer[] componentsInChildren2 = GetComponentsInChildren<Renderer>(includeInactive: true);
			for (int i = 0; i < componentsInChildren2.Length; i++)
			{
				componentsInChildren2[i].enabled = false;
			}
			GameObject gameObject = global::RecoveryArt.LoadModel("FullGameTools/Bazooka Rocket Visual");
			if (gameObject == null)
			{
				Debug.LogError("Missing supplied bazooka rocket visual.", this);
				return;
			}
			GameObject obj = Object.Instantiate(gameObject);
			obj.name = "Bazooka Rocket";
			obj.transform.SetParent(base.transform, worldPositionStays: false);
		}

		protected override void __initializeVariables()
		{
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			base.__initializeRpcs();
		}

		protected override string __getTypeName()
		{
			return "BombFindItem";
		}
	}
}
