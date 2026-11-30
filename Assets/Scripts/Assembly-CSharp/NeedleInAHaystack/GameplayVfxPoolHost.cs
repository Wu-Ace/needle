using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	internal sealed class GameplayVfxPoolHost : MonoBehaviour
	{
		internal enum BurstStyle : byte
		{
			Puff = 0,
			Chaff = 1,
			Spark = 2,
			Ring = 3,
			Fountain = 4,
			Sphere = 5,
			ShovelHarvest = 6,
			PitchforkHarvest = 7,
			GroundSplatter = 8
		}

		internal sealed class Definition
		{
			public readonly GameplayVfxEvent Event;

			public readonly int PoolCapacity;

			public readonly int ActiveCap;

			public readonly int ParticleCount;

			public readonly float Lifetime;

			public readonly float MaximumDistance;

			public readonly float MinimumInterval;

			public readonly float Size;

			public readonly float Speed;

			public readonly Color Color;

			public readonly BurstStyle Style;

			public Definition(GameplayVfxEvent eventType, int poolCapacity, int activeCap, int particleCount, float lifetime, float maximumDistance, float minimumInterval, float size, float speed, Color color, BurstStyle style)
			{
				Event = eventType;
				PoolCapacity = poolCapacity;
				ActiveCap = activeCap;
				ParticleCount = particleCount;
				Lifetime = lifetime;
				MaximumDistance = maximumDistance;
				MinimumInterval = minimumInterval;
				Size = size;
				Speed = speed;
				Color = color;
				Style = style;
			}
		}

		private sealed class Slot
		{
			public ParticleSystem System;

			public AuthoredParticleBurst Authored;

			public AuthoredParticleBurst Paired;

			public float ReleaseAt;

			public bool IsActive(float now)
			{
				if (!(Authored != null))
				{
					return ReleaseAt > now;
				}
				if (!Authored.IsAlive)
				{
					if (Paired != null)
					{
						return Paired.IsAlive;
					}
					return false;
				}
				return true;
			}
		}

		private static readonly Definition[] Definitions = new Definition[29]
		{
			new Definition(GameplayVfxEvent.PickupChaff, 5, 4, 4, 0.55f, 20f, 0.045f, 0.12f, 0.65f, new Color(0.94f, 0.58f, 0.16f, 0.78f), BurstStyle.Chaff),
			new Definition(GameplayVfxEvent.SnapFlash, 4, 3, 3, 0.24f, 24f, 0.06f, 0.11f, 0.9f, new Color(1f, 0.92f, 0.68f, 0.84f), BurstStyle.Spark),
			new Definition(GameplayVfxEvent.DepositPuff, 5, 4, 6, 0.65f, 28f, 0.07f, 0.2f, 0.55f, new Color(0.95f, 0.63f, 0.25f, 0.62f), BurstStyle.Puff),
			new Definition(GameplayVfxEvent.ThrowChargePulse, 3, 2, 3, 0.32f, 18f, 0.1f, 0.1f, 0.5f, new Color(0.85f, 0.92f, 1f, 0.72f), BurstStyle.Ring),
			new Definition(GameplayVfxEvent.DiscoveryBurst, 3, 2, 9, 0.85f, 35f, 0.14f, 0.16f, 1.1f, new Color(1f, 0.72f, 0.24f, 0.88f), BurstStyle.Spark),
			new Definition(GameplayVfxEvent.SaleBurst, 4, 3, 7, 0.72f, 30f, 0.09f, 0.15f, 0.8f, new Color(0.42f, 0.92f, 0.42f, 0.82f), BurstStyle.Ring),
			new Definition(GameplayVfxEvent.PurchaseBurst, 4, 3, 14, 0.62f, 28f, 0.09f, 0.14f, 1.5f, new Color(0.92f, 0.84f, 0.65f, 1f), BurstStyle.Sphere),
			new Definition(GameplayVfxEvent.PlacementDust, 5, 4, 7, 0.52f, 28f, 0.07f, 0.1f, 0.72f, new Color(1f, 1f, 1f, 0.42f), BurstStyle.Ring),
			new Definition(GameplayVfxEvent.ContactPuff, 7, 5, 8, 0.48f, 20f, 0.085f, 0.095f, 0.72f, new Color(1f, 1f, 1f, 0.52f), BurstStyle.Ring),
			new Definition(GameplayVfxEvent.ReviveBurst, 3, 2, 7, 0.75f, 30f, 0.16f, 0.15f, 0.8f, new Color(0.72f, 0.94f, 0.8f, 0.76f), BurstStyle.Ring),
			new Definition(GameplayVfxEvent.NeedleRevealBurst, 2, 1, 10, 1f, 45f, 0.25f, 0.17f, 1.15f, new Color(0.95f, 0.97f, 1f, 0.9f), BurstStyle.Spark),
			new Definition(GameplayVfxEvent.RainSplash, 5, 4, 5, 0.44f, 22f, 0.09f, 0.09f, 0.54f, new Color(0.58f, 0.78f, 0.91f, 0.52f), BurstStyle.Ring),
			new Definition(GameplayVfxEvent.WindLiftDust, 5, 4, 6, 0.58f, 30f, 0.12f, 0.18f, 0.62f, new Color(0.78f, 0.7f, 0.56f, 0.46f), BurstStyle.Puff),
			new Definition(GameplayVfxEvent.FootstepSoftPuff, 6, 4, 7, 0.42f, 18f, 0.075f, 0.075f, 0.62f, new Color(1f, 1f, 1f, 0.32f), BurstStyle.Ring),
			new Definition(GameplayVfxEvent.FootstepHardPuff, 5, 3, 6, 0.34f, 16f, 0.085f, 0.068f, 0.56f, new Color(1f, 1f, 1f, 0.28f), BurstStyle.Ring),
			new Definition(GameplayVfxEvent.PigLandingWave, 5, 4, 16, 0.42f, 28f, 0.06f, 0.1f, 2.45f, new Color(1f, 1f, 1f, 0.74f), BurstStyle.Ring),
			new Definition(GameplayVfxEvent.PigShredChunks, 3, 3, 72, 1.15f, 40f, 0f, 0.18f, 3.35f, new Color(0.96f, 0.36f, 0.43f, 0.96f), BurstStyle.Fountain),
			new Definition(GameplayVfxEvent.PigShredSplatter, 3, 3, 64, 0.78f, 34f, 0f, 0.12f, 2.65f, new Color(0.58f, 0.1f, 0.16f, 0.92f), BurstStyle.Fountain),
			new Definition(GameplayVfxEvent.BeeNestBreakBurst, 3, 2, 12, 0.76f, 32f, 0.16f, 0.095f, 1.45f, new Color(0.91f, 0.5f, 0.09f, 0.94f), BurstStyle.Spark),
			new Definition(GameplayVfxEvent.BeeNestBreakDarkBurst, 3, 2, 8, 0.68f, 32f, 0.16f, 0.08f, 1.22f, new Color(0.25f, 0.15f, 0.1f, 0.92f), BurstStyle.Spark),
			new Definition(GameplayVfxEvent.ExplosionSmoke, 4, 4, 96, 1.32f, 70f, 0f, 0.48f, 14.5f, new Color(0.025f, 0.03f, 0.035f, 0.96f), BurstStyle.Sphere),
			new Definition(GameplayVfxEvent.ExplosionDebris, 4, 4, 104, 0.92f, 70f, 0f, 0.14f, 19f, new Color(0.055f, 0.06f, 0.065f, 0.98f), BurstStyle.Sphere),
			new Definition(GameplayVfxEvent.StrongGripSparkle, 6, 20, 16, 0.68f, 42f, 0f, 0.095f, 1.8f, new Color(1.35f, 0.88f, 0.28f, 0.98f), BurstStyle.Sphere),
			new Definition(GameplayVfxEvent.PigDeathBurst, 4, 4, 54, 1.05f, 44f, 0f, 0.19f, 4.6f, new Color(1f, 0.42f, 0.5f, 0.96f), BurstStyle.Fountain),
			new Definition(GameplayVfxEvent.FuseSparks, 4, 4, 5, 0.24f, 45f, 0.045f, 0.065f, 2.6f, new Color(1f, 0.7f, 0.22f, 1f), BurstStyle.Spark),
			new Definition(GameplayVfxEvent.ShovelHarvestChaff, 4, 3, 9, 0.38f, 22f, 0.075f, 0.085f, 1.35f, new Color(0.94f, 0.69f, 0.24f, 0.92f), BurstStyle.ShovelHarvest),
			new Definition(GameplayVfxEvent.PitchforkHarvestChaff, 3, 3, 7, 0.34f, 22f, 0.075f, 0.075f, 1.6f, new Color(1f, 0.76f, 0.3f, 0.94f), BurstStyle.PitchforkHarvest),
			new Definition(GameplayVfxEvent.WildlifeHitBurst, 6, 5, 15, 0.72f, 36f, 0.045f, 0.11f, 3.25f, new Color(0.88f, 0.075f, 0.065f, 0.98f), BurstStyle.Sphere),
			new Definition(GameplayVfxEvent.WildlifeGroundSplatter, 8, 6, 6, 4.8f, 34f, 0.08f, 0.56f, 0f, new Color(0.72f, 0.025f, 0.055f, 1f), BurstStyle.GroundSplatter)
		};

		private readonly List<Slot>[] pools = new List<Slot>[Definitions.Length];

		private readonly float[] nextAllowedAt = new float[Definitions.Length];

		private Material sharedMaterial;

		private Material sharedMeshMaterial;

		private Mesh sharedMoteMesh;

		private Mesh sharedSphereMesh;

		private Mesh sharedSparkMesh;

		private Mesh sharedHarvestStrawMesh;

		private int played;

		private int droppedByDistance;

		private int droppedByGlobalCap;

		private int droppedByEffectCap;

		private int droppedByQuality;

		private int droppedByRateLimit;

		internal static Definition GetDefinition(GameplayVfxEvent eventType)
		{
			if ((uint)eventType >= (uint)Definitions.Length)
			{
				throw new ArgumentOutOfRangeException("eventType", eventType, null);
			}
			return Definitions[(uint)eventType];
		}

		private void Awake()
		{
			GameplayVfxRouter.AttachHost(this);
			Prewarm();
		}

		private void Prewarm()
		{
			if (sharedMaterial == null)
			{
				sharedMaterial = CreateSharedMaterial();
			}
			if (sharedMeshMaterial == null)
			{
				sharedMeshMaterial = CreateSharedMeshMaterial();
			}
			if (sharedMoteMesh == null)
			{
				sharedMoteMesh = CreateLowPolyMoteMesh();
			}
			if (sharedSphereMesh == null)
			{
				sharedSphereMesh = CreateLowPolySphereMesh();
			}
			if (sharedSparkMesh == null)
			{
				sharedSparkMesh = CreateStylizedSparkMesh();
			}
			if (sharedHarvestStrawMesh == null)
			{
				sharedHarvestStrawMesh = CreateHarvestStrawMesh();
			}
			for (int i = 0; i < Definitions.Length; i++)
			{
				Definition definition = Definitions[i];
				List<Slot> list = new List<Slot>(definition.PoolCapacity);
				pools[i] = list;
				for (int j = 0; j < definition.PoolCapacity; j++)
				{
					list.Add(CreateSlot(definition, j));
				}
			}
		}

		internal bool TryPlay(GameplayVfxEvent eventType, Vector3 position, Vector3 normal, float intensity, float effectScale, GameplayVfxQuality quality, bool reducedParticles, float distanceScale, float nearestViewerDistanceSquared)
		{
			return TryPlayInternal(eventType, position, position, hasPairedPosition: false, normal, intensity, effectScale, quality, reducedParticles, distanceScale, nearestViewerDistanceSquared);
		}

		internal bool TryPlayPair(GameplayVfxEvent eventType, Vector3 firstPosition, Vector3 secondPosition, Vector3 normal, float intensity, GameplayVfxQuality quality, bool reducedParticles, float distanceScale, float nearestViewerDistanceSquared)
		{
			return TryPlayInternal(eventType, firstPosition, secondPosition, hasPairedPosition: true, normal, intensity, 1f, quality, reducedParticles, distanceScale, nearestViewerDistanceSquared);
		}

		private bool TryPlayInternal(GameplayVfxEvent eventType, Vector3 position, Vector3 pairedPosition, bool hasPairedPosition, Vector3 normal, float intensity, float effectScale, GameplayVfxQuality quality, bool reducedParticles, float distanceScale, float nearestViewerDistanceSquared)
		{
			if (GameplayVfxPolicy.IsPresentationSuppressed(eventType))
			{
				return false;
			}
			Definition definition = GetDefinition(eventType);
			int qualityLevel = QualitySettings.GetQualityLevel();
			int num = GameplayVfxPolicy.ResolveParticleCount(definition.ParticleCount, quality, qualityLevel, reducedParticles);
			if (hasPairedPosition && num > 0)
			{
				num = Mathf.Max(2, num);
			}
			if (num <= 0)
			{
				droppedByQuality++;
				return false;
			}
			float unscaledTime = Time.unscaledTime;
			if (unscaledTime < nextAllowedAt[(uint)eventType])
			{
				droppedByRateLimit++;
				return false;
			}
			float t = GameplayVfxPolicy.ResolveQualityScale(quality, qualityLevel);
			effectScale = Mathf.Clamp(effectScale, 0.25f, 10f);
			float num2 = definition.MaximumDistance * distanceScale * Mathf.Max(1f, effectScale) * Mathf.Lerp(0.75f, 1f, t);
			if (nearestViewerDistanceSquared > num2 * num2)
			{
				droppedByDistance++;
				return false;
			}
			CountActive(unscaledTime, out var activeGlobal, out var activeForEffect, (int)eventType);
			int num3 = GameplayVfxPolicy.ResolveActiveCap(definition.ActiveCap, quality, qualityLevel, reducedParticles);
			int num4 = GameplayVfxPolicy.ResolveActiveCap(24, quality, qualityLevel, reducedParticles);
			if (activeGlobal >= num4)
			{
				droppedByGlobalCap++;
				return false;
			}
			if (activeForEffect >= num3)
			{
				droppedByEffectCap++;
				return false;
			}
			Slot slot = AcquireSlot(pools[(uint)eventType], unscaledTime);
			if (slot == null)
			{
				droppedByEffectCap++;
				return false;
			}
			if (slot.Authored != null)
			{
				float num5 = (float)num / (float)Mathf.Max(1, definition.ParticleCount);
				float scale = effectScale * Mathf.Lerp(0.65f, 1f, intensity);
				if (hasPairedPosition)
				{
					if (slot.Paired == null)
					{
						slot.Paired = UnityEngine.Object.Instantiate(Resources.Load<AuthoredParticleBurst>($"VFX/Gameplay/{definition.Event}"), base.transform, worldPositionStays: false);
					}
					num5 *= 0.5f;
					slot.Paired.Play(pairedPosition, normal, scale, num5);
				}
				slot.Authored.Play(position, normal, scale, num5);
			}
			else
			{
				Emit(slot.System, definition, position, pairedPosition, hasPairedPosition, normal, intensity, effectScale, num);
			}
			slot.ReleaseAt = unscaledTime + definition.Lifetime;
			nextAllowedAt[(uint)eventType] = unscaledTime + definition.MinimumInterval;
			played++;
			return true;
		}

		internal GameplayVfxStats GetStats()
		{
			float unscaledTime = Time.unscaledTime;
			CountActive(unscaledTime, out var activeGlobal, out var _, -1);
			int num = 0;
			for (int i = 0; i < pools.Length; i++)
			{
				num += pools[i]?.Count ?? 0;
			}
			return new GameplayVfxStats(activeGlobal, num, played, droppedByDistance, droppedByGlobalCap, droppedByEffectCap, droppedByQuality, droppedByRateLimit);
		}

		private Slot CreateSlot(Definition definition, int slotIndex)
		{
			AuthoredParticleBurst authoredParticleBurst = Resources.Load<AuthoredParticleBurst>($"VFX/Gameplay/{definition.Event}");
			if (authoredParticleBurst != null)
			{
				AuthoredParticleBurst authoredParticleBurst2 = UnityEngine.Object.Instantiate(authoredParticleBurst, base.transform, worldPositionStays: false);
				authoredParticleBurst2.name = $"{definition.Event} {slotIndex + 1:00}";
				authoredParticleBurst2.Stop();
				return new Slot
				{
					Authored = authoredParticleBurst2,
					ReleaseAt = float.NegativeInfinity
				};
			}
			return CreateLegacySlot(definition, slotIndex);
		}

		private Slot CreateLegacySlot(Definition definition, int slotIndex)
		{
			GameObject gameObject = new GameObject($"{definition.Event} {slotIndex + 1:00}");
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			gameObject.hideFlags = HideFlags.HideInHierarchy;
			ParticleSystem particleSystem = gameObject.AddComponent<ParticleSystem>();
			particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			ParticleSystem.MainModule main = particleSystem.main;
			main.playOnAwake = false;
			main.loop = false;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			main.cullingMode = ParticleSystemCullingMode.Automatic;
			main.maxParticles = Mathf.Max(16, definition.ParticleCount * 2);
			main.startRotation = new ParticleSystem.MinMaxCurve(0f, MathF.PI * 2f);
			if (UsesHarvestStrawMesh(definition.Event))
			{
				main.gravityModifier = 0.22f;
			}
			if (definition.Event == GameplayVfxEvent.WildlifeHitBurst)
			{
				main.gravityModifier = 0.8f;
			}
			if (definition.Event == GameplayVfxEvent.WildlifeGroundSplatter)
			{
				main.startSize3D = true;
				main.startRotation3D = true;
			}
			if (UsesLowPolyMesh(definition.Event) && definition.Event != GameplayVfxEvent.ExplosionSmoke && definition.Event != GameplayVfxEvent.ExplosionDebris)
			{
				ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = particleSystem.sizeOverLifetime;
				sizeOverLifetime.enabled = true;
				sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.76f, 1f), new Keyframe(1f, 0f)));
			}
			ParticleSystem.EmissionModule emission = particleSystem.emission;
			emission.enabled = false;
			ParticleSystemRenderer component = gameObject.GetComponent<ParticleSystemRenderer>();
			bool flag = UsesLowPolyMesh(definition.Event);
			component.renderMode = (flag ? ParticleSystemRenderMode.Mesh : ParticleSystemRenderMode.Billboard);
			if (flag)
			{
				bool flag2 = UsesStylizedSparkMesh(definition.Event);
				bool flag3 = UsesHarvestStrawMesh(definition.Event);
				component.alignment = ParticleSystemRenderSpace.World;
				component.mesh = ((definition.Event == GameplayVfxEvent.WildlifeGroundSplatter) ? RoughParticleShapes.Splat : (flag3 ? sharedHarvestStrawMesh : (flag2 ? sharedSparkMesh : (UsesLowPolySphereMesh(definition.Event) ? sharedSphereMesh : sharedMoteMesh))));
				if (flag2 | flag3)
				{
					component.alignment = ParticleSystemRenderSpace.Velocity;
				}
			}
			component.shadowCastingMode = ShadowCastingMode.Off;
			component.receiveShadows = false;
			component.sharedMaterial = (flag ? sharedMeshMaterial : sharedMaterial);
			if (flag && definition.Event != GameplayVfxEvent.ExplosionSmoke && definition.Event != GameplayVfxEvent.ExplosionDebris)
			{
				component.sharedMaterial = RoughParticleShapes.Material;
				component.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
				{
					ParticleSystemVertexStream.Position,
					ParticleSystemVertexStream.Normal,
					ParticleSystemVertexStream.Color
				});
			}
			return new Slot
			{
				System = particleSystem,
				ReleaseAt = float.NegativeInfinity
			};
		}

		internal static bool UsesLowPolyMesh(GameplayVfxEvent eventType)
		{
			if (eventType != GameplayVfxEvent.RainSplash)
			{
				return eventType != GameplayVfxEvent.WindLiftDust;
			}
			return false;
		}

		internal static bool UsesLowPolySphereMesh(GameplayVfxEvent eventType)
		{
			return eventType == GameplayVfxEvent.ExplosionSmoke;
		}

		internal static bool UsesStylizedSparkMesh(GameplayVfxEvent eventType)
		{
			return eventType == GameplayVfxEvent.FuseSparks;
		}

		internal static bool UsesHarvestStrawMesh(GameplayVfxEvent eventType)
		{
			if (eventType != GameplayVfxEvent.ShovelHarvestChaff)
			{
				return eventType == GameplayVfxEvent.PitchforkHarvestChaff;
			}
			return true;
		}

		private static Slot AcquireSlot(List<Slot> pool, float now)
		{
			for (int i = 0; i < pool.Count; i++)
			{
				Slot slot = pool[i];
				if (slot.IsActive(now))
				{
					continue;
				}
				if (slot.Authored != null)
				{
					slot.Authored.Stop();
					if (slot.Paired != null)
					{
						slot.Paired.Stop();
					}
				}
				else
				{
					slot.System.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
				}
				return slot;
			}
			return null;
		}

		private void CountActive(float now, out int activeGlobal, out int activeForEffect, int requestedDefinition)
		{
			activeGlobal = 0;
			activeForEffect = 0;
			for (int i = 0; i < pools.Length; i++)
			{
				List<Slot> list = pools[i];
				if (list == null)
				{
					continue;
				}
				for (int j = 0; j < list.Count; j++)
				{
					if (list[j].IsActive(now))
					{
						activeGlobal++;
						if (i == requestedDefinition)
						{
							activeForEffect++;
						}
					}
				}
			}
		}

		private static void Emit(ParticleSystem system, Definition definition, Vector3 position, Vector3 pairedPosition, bool hasPairedPosition, Vector3 normal, float intensity, float effectScale, int particleCount)
		{
			normal = ((normal.sqrMagnitude > 0.0001f) ? normal.normalized : Vector3.up);
			Vector3 vector = Vector3.Cross(normal, Vector3.up);
			if (vector.sqrMagnitude < 0.01f)
			{
				vector = Vector3.Cross(normal, Vector3.right);
			}
			vector.Normalize();
			Vector3 normalized = Vector3.Cross(normal, vector).normalized;
			float num = Mathf.Lerp(0.65f, 1f, intensity);
			effectScale = Mathf.Clamp(effectScale, 0.25f, 10f);
			for (int i = 0; i < particleCount; i++)
			{
				Vector3 vector2 = ((hasPairedPosition && (i & 1) != 0) ? pairedPosition : position);
				float f = ((float)i + UnityEngine.Random.value * 0.5f) / (float)particleCount * MathF.PI * 2f;
				Vector3 vector3 = vector * Mathf.Cos(f) + normalized * Mathf.Sin(f);
				Vector3 vector4;
				switch (definition.Style)
				{
				case BurstStyle.Ring:
					vector4 = vector3 * definition.Speed + normal * definition.Speed * 0.18f;
					break;
				case BurstStyle.Spark:
					vector4 = (normal * 0.75f + vector3 * 0.65f).normalized * definition.Speed;
					break;
				case BurstStyle.Fountain:
					vector4 = (normal * UnityEngine.Random.Range(0.82f, 1.2f) + vector3 * UnityEngine.Random.Range(0.24f, 0.62f)).normalized * definition.Speed;
					break;
				case BurstStyle.Sphere:
					vector4 = UnityEngine.Random.onUnitSphere * definition.Speed * UnityEngine.Random.Range(0.82f, 1.18f);
					vector3 = vector4.normalized;
					break;
				case BurstStyle.Chaff:
					vector4 = normal * definition.Speed * 0.55f + vector3 * definition.Speed * UnityEngine.Random.Range(0.25f, 0.7f);
					break;
				case BurstStyle.ShovelHarvest:
					vector4 = (normal * 0.52f + vector3 * UnityEngine.Random.Range(0.5f, 0.95f)).normalized * definition.Speed * UnityEngine.Random.Range(0.85f, 1.15f);
					break;
				case BurstStyle.PitchforkHarvest:
					vector4 = (normal * 0.9f + vector3 * UnityEngine.Random.Range(0.16f, 0.42f)).normalized * definition.Speed * UnityEngine.Random.Range(0.9f, 1.18f);
					break;
				case BurstStyle.GroundSplatter:
					vector4 = vector3 * definition.Speed * UnityEngine.Random.Range(0.25f, 1f) + normal * definition.Speed * 0.025f;
					break;
				default:
					vector4 = normal * definition.Speed * 0.35f + vector3 * definition.Speed * UnityEngine.Random.Range(0.2f, 0.55f);
					break;
				}
				bool flag = definition.Style == BurstStyle.GroundSplatter;
				ParticleSystem.EmitParams emitParams = new ParticleSystem.EmitParams
				{
					position = vector2 + vector3 * definition.Size * effectScale * UnityEngine.Random.Range(flag ? 0.2f : 0f, flag ? 1.15f : 0.45f),
					velocity = vector4 * num * effectScale,
					startLifetime = definition.Lifetime * UnityEngine.Random.Range(0.82f, 1f),
					startColor = ResolveParticleColor(definition.Event, definition.Color, i),
					rotation = UnityEngine.Random.Range(0f, 360f)
				};
				float num2 = definition.Size * num * effectScale * UnityEngine.Random.Range(0.82f, 1.15f);
				if (flag)
				{
					float num3 = ((i == 0) ? (num2 * 1.35f) : (num2 * UnityEngine.Random.Range(0.18f, 0.42f)));
					emitParams.position = vector2 + normal * (0.0004f * (float)i) + vector3 * ((i == 0) ? 0f : (num2 * UnityEngine.Random.Range(0.42f, 0.85f)));
					emitParams.velocity = Vector3.zero;
					emitParams.rotation3D = (Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.AngleAxis(UnityEngine.Random.Range(0f, 360f), Vector3.up)).eulerAngles;
					emitParams.startSize3D = new Vector3(num3, 1f, num3 * UnityEngine.Random.Range(0.8f, 1.1f));
				}
				else
				{
					emitParams.startSize = num2;
				}
				system.Emit(emitParams, 1);
			}
		}

		private static Color ResolveParticleColor(GameplayVfxEvent eventType, Color baseColor, int particleIndex)
		{
			switch (eventType)
			{
			case GameplayVfxEvent.PurchaseBurst:
				return (particleIndex % 3) switch
				{
					0 => new Color(0.92f, 0.84f, 0.65f, 1f), 
					1 => new Color(0.78f, 0.55f, 0.18f, 1f), 
					_ => new Color(1f, 0.7f, 0.28f, 1f), 
				};
			case GameplayVfxEvent.StrongGripSparkle:
				if ((particleIndex & 1) != 0)
				{
					return new Color(0.72f, 1.12f, 1.35f, 0.94f);
				}
				return new Color(1.45f, 0.92f, 0.24f, 0.98f);
			case GameplayVfxEvent.FuseSparks:
				if (particleIndex % 3 != 0)
				{
					return new Color(1f, 0.7f, 0.22f, 1f);
				}
				return new Color(0.86f, 0.27f, 0.06f, 1f);
			case GameplayVfxEvent.WildlifeHitBurst:
			case GameplayVfxEvent.WildlifeGroundSplatter:
				return new Color(0.72f, 0.025f, 0.055f, 1f);
			default:
				return baseColor;
			}
		}

		internal static Material CreateSharedMaterial()
		{
			Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
			if (shader == null)
			{
				shader = Shader.Find("Particles/Standard Unlit");
			}
			if (shader == null)
			{
				shader = Shader.Find("Sprites/Default");
			}
			Material material = new Material(shader)
			{
				name = "Shared Gameplay VFX",
				hideFlags = HideFlags.HideAndDontSave
			};
			Texture2D texture2D = new Texture2D(32, 32, TextureFormat.RGBA32, mipChain: false)
			{
				name = "Shared Gameplay VFX Soft Particle",
				wrapMode = TextureWrapMode.Clamp,
				filterMode = FilterMode.Bilinear,
				hideFlags = HideFlags.HideAndDontSave
			};
			float num = 15.5f;
			for (int i = 0; i < 32; i++)
			{
				for (int j = 0; j < 32; j++)
				{
					float num2 = ((float)j - num) / num;
					float num3 = ((float)i - num) / num;
					float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(num2 * num2 + num3 * num3)), 1.6f);
					texture2D.SetPixel(j, i, new Color(1f, 1f, 1f, a));
				}
			}
			texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			material.mainTexture = texture2D;
			return material;
		}

		private static Material CreateSharedMeshMaterial()
		{
			Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
			if (shader == null)
			{
				shader = Shader.Find("Particles/Standard Unlit");
			}
			if (shader == null)
			{
				shader = Shader.Find("Unlit/Color");
			}
			Material material = new Material(shader)
			{
				name = "Shared Gameplay VFX Low Poly Mote",
				hideFlags = HideFlags.HideAndDontSave
			};
			material.mainTexture = Texture2D.whiteTexture;
			if (material.HasProperty("_BaseMap"))
			{
				material.SetTexture("_BaseMap", Texture2D.whiteTexture);
			}
			if (material.HasProperty("_BaseColor"))
			{
				material.SetColor("_BaseColor", Color.white);
			}
			if (material.HasProperty("_Color"))
			{
				material.SetColor("_Color", Color.white);
			}
			return material;
		}

		private static Mesh CreateLowPolyMoteMesh()
		{
			return RoughParticleShapes.BuildChunk();
		}

		private static Mesh CreateLowPolySphereMesh()
		{
			int num = 7;
			List<Vector3> list = new List<Vector3>(2 + num * 16);
			List<Vector3> list2 = new List<Vector3>(2 + num * 16);
			List<int> list3 = new List<int>(672);
			list.Add(Vector3.up * 0.5f);
			list2.Add(Vector3.up);
			for (int i = 1; i < 8; i++)
			{
				float f = (float)i / 8f * MathF.PI;
				float num2 = Mathf.Sin(f) * 0.5f;
				float y = Mathf.Cos(f) * 0.5f;
				for (int j = 0; j < 16; j++)
				{
					float f2 = (float)j / 16f * MathF.PI * 2f;
					Vector3 item = new Vector3(Mathf.Cos(f2) * num2, y, Mathf.Sin(f2) * num2);
					list.Add(item);
					list2.Add(item.normalized);
				}
			}
			int count = list.Count;
			list.Add(Vector3.down * 0.5f);
			list2.Add(Vector3.down);
			int num3 = 1;
			for (int k = 0; k < 16; k++)
			{
				int num4 = (k + 1) % 16;
				list3.Add(0);
				list3.Add(num3 + num4);
				list3.Add(num3 + k);
			}
			for (int l = 0; l < num - 1; l++)
			{
				int num5 = num3 + l * 16;
				int num6 = num5 + 16;
				for (int m = 0; m < 16; m++)
				{
					int num7 = (m + 1) % 16;
					list3.Add(num5 + m);
					list3.Add(num5 + num7);
					list3.Add(num6 + num7);
					list3.Add(num5 + m);
					list3.Add(num6 + num7);
					list3.Add(num6 + m);
				}
			}
			int num8 = num3 + (num - 1) * 16;
			for (int n = 0; n < 16; n++)
			{
				int num9 = (n + 1) % 16;
				list3.Add(count);
				list3.Add(num8 + n);
				list3.Add(num8 + num9);
			}
			Mesh mesh = new Mesh();
			mesh.name = "Shared Gameplay VFX Circular Sphere";
			mesh.hideFlags = HideFlags.HideAndDontSave;
			mesh.SetVertices(list);
			mesh.SetNormals(list2);
			mesh.SetTriangles(list3, 0, calculateBounds: true);
			mesh.RecalculateBounds();
			return mesh;
		}

		private static Mesh CreateStylizedSparkMesh()
		{
			return RoughParticleShapes.BuildChunk();
		}

		private static Mesh CreateHarvestStrawMesh()
		{
			Vector3 vector = new Vector3(-0.055f, -0.04f, -1.1f);
			Vector3 vector2 = new Vector3(0.055f, -0.04f, -1.1f);
			Vector3 vector3 = new Vector3(0.055f, 0.04f, -1.1f);
			Vector3 vector4 = new Vector3(-0.055f, 0.04f, -1.1f);
			Vector3 vector5 = new Vector3(0.005f, -0.035f, 1.1f);
			Vector3 vector6 = new Vector3(0.095f, -0.035f, 1.1f);
			Vector3 vector7 = new Vector3(0.095f, 0.035f, 1.1f);
			Vector3 vector8 = new Vector3(0.005f, 0.035f, 1.1f);
			List<Vector3> vertices = new List<Vector3>(36);
			List<int> triangles = new List<int>(36);
			AppendQuad(vertices, triangles, vector, vector2, vector3, vector4);
			AppendQuad(vertices, triangles, vector6, vector5, vector8, vector7);
			AppendQuad(vertices, triangles, vector2, vector6, vector7, vector3);
			AppendQuad(vertices, triangles, vector5, vector, vector4, vector8);
			AppendQuad(vertices, triangles, vector4, vector3, vector7, vector8);
			AppendQuad(vertices, triangles, vector5, vector6, vector2, vector);
			Mesh mesh = new Mesh();
			mesh.name = "Shared Gameplay VFX Harvest Straw";
			mesh.hideFlags = HideFlags.HideAndDontSave;
			mesh.SetVertices(vertices);
			mesh.SetTriangles(triangles, 0, calculateBounds: true);
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
		}

		private static void AppendOctahedron(List<Vector3> vertices, List<int> triangles, Vector3 center, Vector3 scale)
		{
			Vector3 a = center + Vector3.up * scale.y;
			Vector3 a2 = center - Vector3.up * scale.y;
			Vector3 vector = center - Vector3.right * scale.x;
			Vector3 vector2 = center + Vector3.right * scale.x;
			Vector3 vector3 = center - Vector3.forward * scale.z;
			Vector3 vector4 = center + Vector3.forward * scale.z;
			AppendTriangle(vertices, triangles, a, vector4, vector2);
			AppendTriangle(vertices, triangles, a, vector2, vector3);
			AppendTriangle(vertices, triangles, a, vector3, vector);
			AppendTriangle(vertices, triangles, a, vector, vector4);
			AppendTriangle(vertices, triangles, a2, vector2, vector4);
			AppendTriangle(vertices, triangles, a2, vector3, vector2);
			AppendTriangle(vertices, triangles, a2, vector, vector3);
			AppendTriangle(vertices, triangles, a2, vector4, vector);
		}

		private static void AppendTriangle(List<Vector3> vertices, List<int> triangles, Vector3 a, Vector3 b, Vector3 c)
		{
			int count = vertices.Count;
			vertices.Add(a);
			vertices.Add(b);
			vertices.Add(c);
			triangles.Add(count);
			triangles.Add(count + 1);
			triangles.Add(count + 2);
		}

		private static void AppendQuad(List<Vector3> vertices, List<int> triangles, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
		{
			AppendTriangle(vertices, triangles, a, b, c);
			AppendTriangle(vertices, triangles, a, c, d);
		}
	}
}
