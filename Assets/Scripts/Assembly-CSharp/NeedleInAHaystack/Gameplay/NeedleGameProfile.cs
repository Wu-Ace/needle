using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DefaultExecutionOrder(-32000)]
	[DisallowMultipleComponent]
	public sealed class NeedleGameProfile : MonoBehaviour
	{
		private static readonly HashSet<string> SuppressedBehaviourNames = new HashSet<string>(StringComparer.Ordinal)
		{
			"NeedleInAHaystack.AntAgent", "NeedleInAHaystack.AntColony", "NeedleInAHaystack.CampfireAreaPlacer", "NeedleInAHaystack.CampfireBurnZone", "NeedleInAHaystack.CampfireProp", "NeedleInAHaystack.CritterAgent", "NeedleInAHaystack.CritterLiveliness", "NeedleInAHaystack.CritterPopulation", "NeedleInAHaystack.RepairSocket", "NeedleInAHaystack.ScorpionAgent",
			"NeedleInAHaystack.ShedLoot", "NeedleInAHaystack.SupplyShedPlacer", "NeedleInAHaystack.TerrainSandService", "NeedleInAHaystack.TowerFuseObjectiveDirector", "NeedleInAHaystack.WeatherElectricalHazard"
		};

		private static readonly HashSet<string> LegacyActorBehaviourNames = new HashSet<string>(StringComparer.Ordinal) { "NeedleInAHaystack.CampaignVanStockItem", "NeedleInAHaystack.CraneBlueprintItem", "NeedleInAHaystack.EpiPenItem", "NeedleInAHaystack.LadderItem", "NeedleInAHaystack.RatchetStrapTool", "NeedleInAHaystack.RepairRewardBag", "NeedleInAHaystack.SandbagItem", "NeedleInAHaystack.SuperGlueItem" };

		private static readonly string[] LegacySceneRootPrefixes = new string[14]
		{
			"Cell Tower -", "Supply Shed ", "Shed Loot ", "Ant Colony", "Anthill", "Ant Hill", "5,000,000 PIECES.", "10,000,000 PIECES.", "15,000,000 PIECES.", "SELL HAY",
			"Needle Extraction Station", "Extraction Platform", "EXTRACT NEEDLE", "Drop Zone Corner"
		};

		private bool applied;

		public bool IsApplied => applied;

		private void Awake()
		{
			ApplyNow();
		}

		private void Start()
		{
			ApplyNow();
		}

		public void ApplyNow()
		{
			if (!NeedleGameMode.IsGameplayScene(this))
			{
				return;
			}
			NeedleGameMode.ForceNeutralEnvironment();
			MonoBehaviour[] array = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			HashSet<GameObject> hashSet = new HashSet<GameObject>();
			int disabledBehaviours = 0;
			foreach (MonoBehaviour monoBehaviour in array)
			{
				if (!(monoBehaviour == null) && !(monoBehaviour == this) && !(monoBehaviour.gameObject.scene.handle != base.gameObject.scene.handle))
				{
					string item = monoBehaviour.GetType().FullName ?? string.Empty;
					if (LegacyActorBehaviourNames.Contains(item))
					{
						hashSet.Add(monoBehaviour.gameObject);
					}
					else if (SuppressedBehaviourNames.Contains(item) && monoBehaviour.enabled)
					{
						monoBehaviour.enabled = false;
						disabledBehaviours++;
					}
				}
			}
			foreach (GameObject item2 in hashSet)
			{
				SuppressLegacyActor(item2, ref disabledBehaviours);
			}
			Transform[] array2 = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			foreach (Transform transform in array2)
			{
				if (!(transform == null) && !(transform.gameObject.scene.handle != base.gameObject.scene.handle) && IsLegacySceneRoot(transform.name) && hashSet.Add(transform.gameObject))
				{
					SuppressLegacyActor(transform.gameObject, ref disabledBehaviours);
				}
			}
			if (!applied)
			{
				Debug.Log("[NeedleGameProfile] Needle-only flow active. " + $"Suppressed {disabledBehaviours} legacy behaviours across " + $"{hashSet.Count} retained legacy actors.", this);
			}
			applied = true;
		}

		public static bool IsSuppressedBehaviourType(Type type)
		{
			string item = type?.FullName ?? string.Empty;
			if (!SuppressedBehaviourNames.Contains(item))
			{
				return LegacyActorBehaviourNames.Contains(item);
			}
			return true;
		}

		private static bool IsLegacySceneRoot(string objectName)
		{
			if (string.IsNullOrWhiteSpace(objectName))
			{
				return false;
			}
			for (int i = 0; i < LegacySceneRootPrefixes.Length; i++)
			{
				if (objectName.StartsWith(LegacySceneRootPrefixes[i], StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
			return false;
		}

		private static void SuppressLegacyActor(GameObject actor, ref int disabledBehaviours)
		{
			if (actor == null)
			{
				return;
			}
			Renderer[] componentsInChildren = actor.GetComponentsInChildren<Renderer>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				if (componentsInChildren[i] != null)
				{
					componentsInChildren[i].enabled = false;
				}
			}
			Collider[] componentsInChildren2 = actor.GetComponentsInChildren<Collider>(includeInactive: true);
			for (int j = 0; j < componentsInChildren2.Length; j++)
			{
				if (componentsInChildren2[j] != null)
				{
					componentsInChildren2[j].enabled = false;
				}
			}
			Rigidbody[] componentsInChildren3 = actor.GetComponentsInChildren<Rigidbody>(includeInactive: true);
			foreach (Rigidbody rigidbody in componentsInChildren3)
			{
				if (!(rigidbody == null))
				{
					if (!rigidbody.isKinematic)
					{
						rigidbody.linearVelocity = Vector3.zero;
						rigidbody.angularVelocity = Vector3.zero;
					}
					rigidbody.useGravity = false;
					rigidbody.isKinematic = true;
				}
			}
			MonoBehaviour[] componentsInChildren4 = actor.GetComponentsInChildren<MonoBehaviour>(includeInactive: true);
			foreach (MonoBehaviour monoBehaviour in componentsInChildren4)
			{
				if (!(monoBehaviour == null) && !(monoBehaviour is NetworkObject) && monoBehaviour.enabled)
				{
					monoBehaviour.enabled = false;
					disabledBehaviours++;
				}
			}
		}
	}
}
