using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class CampfireBurnZone : MonoBehaviour
	{
		private const float GatherRadius = 1.3f;

		private const float FlameRingRadius = 0.55f;

		private const float FlameHeight = 1.6f;

		private const float TickSeconds = 1f;

		private const float HayCheckSeconds = 0.12f;

		private const float HayConsumeRadius = 0.78f;

		private const float HayConsumeHeight = 1.45f;

		private const int DamagePerTick = 20;

		private static Collider[] BurnOverlaps = new Collider[16];

		private static readonly Collider[] HayOverlaps = new Collider[48];

		private static readonly List<CampfireBurnZone> ActiveZones = new List<CampfireBurnZone>(4);

		private readonly HashSet<int> locallyBurstHay = new HashSet<int>();

		private readonly HashSet<int> haySeenThisScan = new HashSet<int>();

		private readonly Dictionary<PlayerVitals, float> nextBurnByPlayer = new Dictionary<PlayerVitals, float>();

		private readonly HashSet<PlayerVitals> touchingPlayers = new HashSet<PlayerVitals>();

		private readonly List<PlayerVitals> exitedPlayers = new List<PlayerVitals>();

		private float nextHayCheckTime;

		private CampfireEffects effects;

		private void Awake()
		{
			effects = GetComponent<CampfireEffects>();
		}

		private void OnEnable()
		{
			if (!ActiveZones.Contains(this))
			{
				ActiveZones.Add(this);
			}
		}

		private void OnDisable()
		{
			ActiveZones.Remove(this);
			nextBurnByPlayer.Clear();
		}

		private void Update()
		{
			WeatherHazardDirector active = WeatherHazardDirector.Active;
			if (!(active == null))
			{
				if (effects == null)
				{
					effects = GetComponent<CampfireEffects>();
				}
				effects?.SetExtinguished(active.CampfireExtinguished);
			}
		}

		private void FixedUpdate()
		{
			WeatherHazardDirector active = WeatherHazardDirector.Active;
			if (active != null && active.CampfireExtinguished)
			{
				nextBurnByPlayer.Clear();
				return;
			}
			NetworkManager singleton = NetworkManager.Singleton;
			if (!(singleton == null) && singleton.IsListening)
			{
				if (Time.time >= nextHayCheckTime)
				{
					nextHayCheckTime = Time.time + 0.12f;
					ConsumePlacedHay(singleton.IsServer);
				}
				if (singleton.IsServer)
				{
					TickPlayerBurns(Time.time);
				}
			}
		}

		private void TickPlayerBurns(float now)
		{
			touchingPlayers.Clear();
			Vector3 position = base.transform.position;
			int layerMask = CrewRagdoll.ExcludeFrom(-1);
			int num;
			for (num = Physics.OverlapSphereNonAlloc(position + Vector3.up * 0.35f, 1.3f, BurnOverlaps, layerMask, QueryTriggerInteraction.Ignore); num == BurnOverlaps.Length; num = Physics.OverlapSphereNonAlloc(position + Vector3.up * 0.35f, 1.3f, BurnOverlaps, layerMask, QueryTriggerInteraction.Ignore))
			{
				Array.Resize(ref BurnOverlaps, BurnOverlaps.Length * 2);
			}
			for (int i = 0; i < num; i++)
			{
				Collider collider = BurnOverlaps[i];
				if (collider == null)
				{
					continue;
				}
				PlayerVitals componentInParent = collider.GetComponentInParent<PlayerVitals>();
				if (!(componentInParent == null) && componentInParent.IsSpawned)
				{
					Vector3 vector = componentInParent.transform.position - position;
					float y = vector.y;
					vector.y = 0f;
					if (!(vector.sqrMagnitude > 0.3025f) && !(y < -0.6f) && !(y > 1.6f) && touchingPlayers.Add(componentInParent) && (!nextBurnByPlayer.TryGetValue(componentInParent, out var value) || !(now < value)))
					{
						nextBurnByPlayer[componentInParent] = now + 1f;
						componentInParent.ApplyBurnDamageServer(20, position);
					}
				}
			}
			exitedPlayers.Clear();
			foreach (KeyValuePair<PlayerVitals, float> item in nextBurnByPlayer)
			{
				if (item.Key == null || !touchingPlayers.Contains(item.Key))
				{
					exitedPlayers.Add(item.Key);
				}
			}
			foreach (PlayerVitals exitedPlayer in exitedPlayers)
			{
				nextBurnByPlayer.Remove(exitedPlayer);
			}
		}

		internal static bool TryGetPigSlide(Vector3 position, out Vector3 direction)
		{
			foreach (CampfireBurnZone activeZone in ActiveZones)
			{
				if (activeZone == null)
				{
					continue;
				}
				Vector3 vector = position - activeZone.transform.position;
				if (!(vector.y < -0.1f) && !(vector.y > 1.6f))
				{
					vector.y = 0f;
					if (!(vector.sqrMagnitude > 0.80999994f))
					{
						direction = ((vector.sqrMagnitude > 0.001f) ? vector.normalized : Vector3.right);
						return true;
					}
				}
			}
			direction = Vector3.zero;
			return false;
		}

		private void ConsumePlacedHay(bool isServer)
		{
			Vector3 position = base.transform.position;
			haySeenThisScan.Clear();
			int num = Physics.OverlapCapsuleNonAlloc(position + Vector3.up * 0.08f, position + Vector3.up * 1.45f, 0.78f, HayOverlaps, -1, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < num; i++)
			{
				Collider collider = HayOverlaps[i];
				if (collider == null)
				{
					continue;
				}
				HayPiecePickup componentInParent = collider.GetComponentInParent<HayPiecePickup>();
				if (componentInParent == null)
				{
					HayInventoryWorldItem componentInParent2 = collider.GetComponentInParent<HayInventoryWorldItem>();
					if (componentInParent2 == null || !componentInParent2.IsSpawned || componentInParent2.ToolActive || componentInParent2.IsHeld || !componentInParent2.IsWorldPickup || componentInParent2.StoredHay != 0 || !BlueprintShelfPolicy.IsBurnable(componentInParent2.Tool) || !TouchesFlames(collider, position))
					{
						continue;
					}
					int instanceID = componentInParent2.GetInstanceID();
					haySeenThisScan.Add(instanceID);
					if (locallyBurstHay.Add(instanceID))
					{
						if (effects == null)
						{
							effects = GetComponent<CampfireEffects>();
						}
						effects?.PlayHayConsumedTransition(componentInParent2.gameObject, collider.bounds.ClosestPoint(position + Vector3.up * 0.28f));
					}
					if (isServer)
					{
						HaystackDirector.ActiveServerDirector?.TryBurnBlueprintServer(componentInParent2, position);
					}
				}
				else
				{
					if (!CanConsumePlacedHay(componentInParent, collider, position))
					{
						continue;
					}
					int instanceID2 = componentInParent.GetInstanceID();
					haySeenThisScan.Add(instanceID2);
					if (locallyBurstHay.Add(instanceID2))
					{
						if (effects == null)
						{
							effects = GetComponent<CampfireEffects>();
						}
						effects?.PlayHayConsumedTransition(componentInParent.gameObject, collider.bounds.ClosestPoint(position + Vector3.up * 0.28f));
					}
					if (isServer && !(componentInParent.NetworkObject == null) && componentInParent.NetworkObject.IsSpawned)
					{
						HaystackDirector haystackDirector = componentInParent.SourceDirector ?? HaystackDirector.ActiveServerDirector;
						ulong lastHandlerClientIdServer = componentInParent.LastHandlerClientIdServer;
						if (haystackDirector != null && haystackDirector.TryBurnWorldHayServer(componentInParent, position, out var burnedHay) && burnedHay > 0)
						{
							NeedleRunFunStats.RecordHayBurned(lastHandlerClientIdServer, burnedHay, position + Vector3.up * 0.4f);
						}
					}
				}
			}
			locallyBurstHay.IntersectWith(haySeenThisScan);
		}

		internal static bool CanConsumePlacedHay(HayPiecePickup pickup, Collider contactCollider, Vector3 pitCenter)
		{
			if (pickup == null || contactCollider == null || pickup.IsHeld || pickup.IsNeedle)
			{
				return false;
			}
			return TouchesFlames(contactCollider, pitCenter);
		}

		private static bool TouchesFlames(Collider contactCollider, Vector3 pitCenter)
		{
			Vector3 position = pitCenter + Vector3.up * 0.45f;
			Vector3 vector = contactCollider.ClosestPoint(position) - pitCenter;
			if (vector.y < -0.35f || vector.y > 1.45f)
			{
				return false;
			}
			vector.y = 0f;
			return vector.sqrMagnitude <= 0.6083999f;
		}

		internal static bool TryGetHeldCookingHeat(Vector3 samplePoint, out float heat01)
		{
			heat01 = 0f;
			for (int num = ActiveZones.Count - 1; num >= 0; num--)
			{
				CampfireBurnZone campfireBurnZone = ActiveZones[num];
				if (campfireBurnZone == null)
				{
					ActiveZones.RemoveAt(num);
				}
				else if (campfireBurnZone.isActiveAndEnabled)
				{
					if (campfireBurnZone.effects == null)
					{
						campfireBurnZone.effects = campfireBurnZone.GetComponent<CampfireEffects>();
					}
					if (!(campfireBurnZone.effects != null) || !campfireBurnZone.effects.IsExtinguished)
					{
						WeatherHazardDirector active = WeatherHazardDirector.Active;
						if (!(active != null) || !active.CampfireExtinguished)
						{
							Vector3 vector = samplePoint - campfireBurnZone.transform.position;
							float y = vector.y;
							vector.y = 0f;
							if (!(y < 0.05f) && !(y > 1.9f) && !(vector.sqrMagnitude > 0.6724f))
							{
								float num2 = 1f - Mathf.Clamp01(vector.magnitude / 0.82f);
								float num3 = 1f - Mathf.Clamp01(Mathf.Abs(y - 0.72f) / 1.18f);
								heat01 = Mathf.Max(heat01, Mathf.Lerp(0.45f, 1f, num2 * num3));
							}
						}
					}
				}
			}
			return heat01 > 0f;
		}
	}
}
