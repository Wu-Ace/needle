using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class RoyaleSupplyPlane : MonoBehaviour
	{
		private const string PresentationAssetsResource = "NeedleInAHaystack/PlaneFlybyPresentationAssets";

		private const string FogFreePlaneShaderResource = "NeedleInAHaystack/Shaders/PlaneFogFreeOpaque";

		private const float EngineFadeSeconds = 2.5f;

		private const float ParachuteSpan = 2.6f;

		private PlaneFlybyPresentationAssets assets;

		private GameObject plane;

		private readonly List<Material> planeMaterials = new List<Material>();

		private double shownPassAt = -1.0;

		private float descentSeconds = 8f;

		private readonly List<(ulong Id, float Until)> pendingParachutes = new List<(ulong, float)>();

		internal void Present(RoyaleMatchState match, double now)
		{
			descentSeconds = match.SupplyDescentOrDefault;
			TickPendingParachutes();
			double supplyAt = match.SupplyAt;
			double num = match.SupplyLeadOrDefault;
			double num2 = match.SupplyTailOrDefault;
			if (!(supplyAt > 0.0) || !(now >= supplyAt) || !(now <= supplyAt + num + num2))
			{
				Hide();
				return;
			}
			if (plane == null || shownPassAt != supplyAt)
			{
				Hide();
				GameObject gameObject = Assets()?.SupplyPlanePrefab;
				if (gameObject == null)
				{
					return;
				}
				plane = Object.Instantiate(gameObject, base.transform, worldPositionStays: false);
				plane.name = "Royale Supply Plane (Local Presentation)";
				plane.SetActive(value: true);
				ApplyFogFreeMaterials(plane);
				shownPassAt = supplyAt;
			}
			Vector3 vector = new Vector3(Mathf.Cos(match.SupplyHeading), 0f, Mathf.Sin(match.SupplyHeading));
			float num3 = (float)(now - (supplyAt + num));
			Vector3 position = match.SupplyTarget + Vector3.up * 32f + vector * (num3 * 24f);
			plane.transform.SetPositionAndRotation(position, Quaternion.LookRotation(vector, Vector3.up));
			float num4 = (float)(now - supplyAt);
			float num5 = (float)(supplyAt + num + num2 - now);
			float intensity = Mathf.Clamp01(num4 / 2.5f) * Mathf.Clamp01(num5 / 2.5f);
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.PlaneFlybyEngine, plane.transform, playing: true, intensity);
			PlaneSmokeTrail.SetEmitting(plane.transform, active: true);
		}

		internal void AttachParachute(ulong networkObjectId)
		{
			if (!TryAttach(networkObjectId))
			{
				pendingParachutes.Add((networkObjectId, Time.unscaledTime + 3f));
			}
		}

		private void TickPendingParachutes()
		{
			for (int num = pendingParachutes.Count - 1; num >= 0; num--)
			{
				if (TryAttach(pendingParachutes[num].Id) || Time.unscaledTime > pendingParachutes[num].Until)
				{
					pendingParachutes.RemoveAt(num);
				}
			}
		}

		private bool TryAttach(ulong networkObjectId)
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton == null || singleton.SpawnManager == null || !singleton.SpawnManager.SpawnedObjects.TryGetValue(networkObjectId, out var value) || value == null)
			{
				return false;
			}
			HandheldItem component = value.GetComponent<HandheldItem>();
			GameObject gameObject = CreateParachute(Assets()?.ParachutePrefab);
			if (gameObject != null && component != null)
			{
				gameObject.AddComponent<RoyaleCrateParachute>().Configure(component, descentSeconds);
			}
			else if (gameObject != null)
			{
				Object.Destroy(gameObject);
			}
			return true;
		}

		private GameObject CreateParachute(GameObject prefab)
		{
			if (prefab == null)
			{
				return null;
			}
			GameObject gameObject = Object.Instantiate(prefab, base.transform, worldPositionStays: false);
			gameObject.name = "Royale Supply Parachute";
			gameObject.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
			Collider[] componentsInChildren = gameObject.GetComponentsInChildren<Collider>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				Object.Destroy(componentsInChildren[i]);
			}
			Light[] componentsInChildren2 = gameObject.GetComponentsInChildren<Light>(includeInactive: true);
			for (int i = 0; i < componentsInChildren2.Length; i++)
			{
				componentsInChildren2[i].enabled = false;
			}
			Renderer[] componentsInChildren3 = gameObject.GetComponentsInChildren<Renderer>(includeInactive: true);
			for (int i = 0; i < componentsInChildren3.Length; i++)
			{
				Material[] materials = componentsInChildren3[i].materials;
				foreach (Material material in materials)
				{
					if (material != null && material.HasProperty("_Cull"))
					{
						material.SetFloat("_Cull", 0f);
						material.doubleSidedGI = true;
					}
				}
			}
			Bounds bounds = RoyaleCrateParachute.RenderBounds(gameObject.transform);
			float num = Mathf.Max(0.05f, Mathf.Max(bounds.size.x, bounds.size.z));
			gameObject.transform.localScale *= 2.6f / num;
			return gameObject;
		}

		private PlaneFlybyPresentationAssets Assets()
		{
			if (!(assets != null))
			{
				return assets = Resources.Load<PlaneFlybyPresentationAssets>("NeedleInAHaystack/PlaneFlybyPresentationAssets");
			}
			return assets;
		}

		private void Hide()
		{
			if (plane == null)
			{
				return;
			}
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.PlaneFlybyEngine, plane.transform, playing: false, 0f);
			PlaneSmokeTrail.SetEmitting(plane.transform, active: false);
			Object.Destroy(plane);
			plane = null;
			shownPassAt = -1.0;
			foreach (Material planeMaterial in planeMaterials)
			{
				if (planeMaterial != null)
				{
					Object.Destroy(planeMaterial);
				}
			}
			planeMaterials.Clear();
		}

		private void ApplyFogFreeMaterials(GameObject visual)
		{
			Shader shader = Resources.Load<Shader>("NeedleInAHaystack/Shaders/PlaneFogFreeOpaque");
			if (shader == null)
			{
				return;
			}
			Renderer[] componentsInChildren = visual.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				Material[] sharedMaterials = renderer.sharedMaterials;
				Material[] array = new Material[sharedMaterials.Length];
				for (int j = 0; j < sharedMaterials.Length; j++)
				{
					Material material = sharedMaterials[j];
					Material material2 = new Material(shader)
					{
						name = ((material != null) ? material.name : "Plane") + " (Fog Free Royale)",
						hideFlags = HideFlags.HideAndDontSave
					};
					if (material != null)
					{
						material2.SetTexture("_BaseMap", material.mainTexture);
						material2.SetColor("_BaseColor", material.color);
					}
					array[j] = material2;
					planeMaterials.Add(material2);
				}
				renderer.sharedMaterials = array;
			}
		}

		private void OnDestroy()
		{
			Hide();
		}
	}
}
