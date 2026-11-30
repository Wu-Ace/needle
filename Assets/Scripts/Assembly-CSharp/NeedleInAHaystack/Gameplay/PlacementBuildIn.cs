using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	internal sealed class PlacementBuildIn : MonoBehaviour
	{
		internal const float HologramSeconds = 0.2f;

		private static readonly Dictionary<uint, float> Pending = new Dictionary<uint, float>();

		private readonly List<Renderer> hidden = new List<Renderer>();

		private readonly List<GameObject> overlays = new List<GameObject>();

		private Material hologram;

		private float started;

		private static readonly List<(Vector3 position, float until)> Predicted = new List<(Vector3, float)>();

		private int startFrame = -1;

		private bool playing;

		internal static void Request(uint dropId)
		{
			HayInventoryWorldItem[] array = Object.FindObjectsByType<HayInventoryWorldItem>(FindObjectsSortMode.None);
			foreach (HayInventoryWorldItem hayInventoryWorldItem in array)
			{
				if (hayInventoryWorldItem != null && hayInventoryWorldItem.IsSpawned && hayInventoryWorldItem.DropId == dropId && hayInventoryWorldItem.ToolActive)
				{
					Begin(hayInventoryWorldItem);
					return;
				}
			}
			Pending[dropId] = Time.unscaledTime + 2f;
		}

		internal static void OnSpawned(HayInventoryWorldItem item)
		{
			if (!(item == null) && Pending.Count != 0 && Pending.Remove(item.DropId, out var value) && Time.unscaledTime <= value && item.ToolActive)
			{
				Begin(item);
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			Pending.Clear();
			Predicted.Clear();
		}

		internal static void PlayPredicted(GameObject standIn)
		{
			if (!(standIn == null) && !Application.isBatchMode)
			{
				Predicted.Add((standIn.transform.position, Time.unscaledTime + 6f));
				if (standIn.GetComponent<PlacementBuildIn>() == null)
				{
					standIn.AddComponent<PlacementBuildIn>();
				}
			}
		}

		private static bool ConsumePredicted(Vector3 position)
		{
			float unscaledTime = Time.unscaledTime;
			for (int num = Predicted.Count - 1; num >= 0; num--)
			{
				if (Predicted[num].until < unscaledTime)
				{
					Predicted.RemoveAt(num);
				}
				else if ((Predicted[num].position - position).sqrMagnitude < 2.25f)
				{
					Predicted.RemoveAt(num);
					return true;
				}
			}
			return false;
		}

		private static void Begin(HayInventoryWorldItem item)
		{
			if (!Application.isBatchMode && (Predicted.Count <= 0 || !ConsumePredicted(item.transform.position)))
			{
				PlacementBuildIn component = item.GetComponent<PlacementBuildIn>();
				if (component != null)
				{
					Object.Destroy(component);
				}
				item.gameObject.AddComponent<PlacementBuildIn>();
			}
		}

		private void Awake()
		{
			startFrame = Time.frameCount + 1;
		}

		private void Play()
		{
			playing = true;
			started = Time.time;
			hologram = new Material(ConveyorBeltVisualFactory.ResolveCornerGhostMaterial(valid: true))
			{
				name = "Placement build-in hologram"
			};
			Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>(includeInactive: false);
			foreach (Renderer renderer in componentsInChildren)
			{
				if (renderer == null || !renderer.enabled || renderer.forceRenderingOff)
				{
					continue;
				}
				Mesh mesh = ((renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var component)) ? component.sharedMesh : null);
				if (!(mesh == null))
				{
					GameObject gameObject = new GameObject("Build-in hologram", typeof(MeshFilter), typeof(MeshRenderer));
					gameObject.layer = renderer.gameObject.layer;
					gameObject.transform.SetParent(renderer.transform, worldPositionStays: false);
					gameObject.GetComponent<MeshFilter>().sharedMesh = mesh;
					MeshRenderer component2 = gameObject.GetComponent<MeshRenderer>();
					Material[] array = new Material[Mathf.Max(1, mesh.subMeshCount)];
					for (int j = 0; j < array.Length; j++)
					{
						array[j] = hologram;
					}
					component2.sharedMaterials = array;
					component2.shadowCastingMode = ShadowCastingMode.Off;
					component2.receiveShadows = false;
					overlays.Add(gameObject);
					renderer.forceRenderingOff = true;
					hidden.Add(renderer);
				}
			}
			if (overlays.Count == 0)
			{
				Object.Destroy(this);
			}
		}

		private void Update()
		{
			if (!playing)
			{
				if (Time.frameCount < startFrame)
				{
					return;
				}
				Play();
				if (this == null || overlays.Count == 0)
				{
					return;
				}
			}
			float num = Mathf.Clamp01((Time.time - started) / 0.2f);
			if (hologram != null)
			{
				Color color = (hologram.HasProperty("_BaseColor") ? hologram.GetColor("_BaseColor") : hologram.color);
				color.a = 0.38f + 0.32f * num;
				if (hologram.HasProperty("_BaseColor"))
				{
					hologram.SetColor("_BaseColor", color);
				}
				else
				{
					hologram.color = color;
				}
			}
			if (num >= 1f)
			{
				Object.Destroy(this);
			}
		}

		private void OnDestroy()
		{
			foreach (Renderer item in hidden)
			{
				if (item != null)
				{
					item.forceRenderingOff = false;
				}
			}
			foreach (GameObject overlay in overlays)
			{
				if (overlay != null)
				{
					Object.Destroy(overlay);
				}
			}
			if (hologram != null)
			{
				Object.Destroy(hologram);
			}
		}
	}
}
