using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class HayStrandHoverVisual : MonoBehaviour
	{
		private MeshRenderer outerRenderer;

		private MeshRenderer innerRenderer;

		private Material duckHoverMaterial;

		private Material hoverSource;

		private MaterialPropertyBlock duckProperties;

		private MaterialPropertyBlock tintProperties;

		private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

		private static readonly int ColorId = Shader.PropertyToID("_Color");

		private static readonly List<Renderer> MeshMasks = new List<Renderer>();

		internal static bool OutlinesEnabled
		{
			get
			{
				LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
				if ((object)instance == null)
				{
					return true;
				}
				return instance.EffectiveSettings?.hayOutlines != false;
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetMasks()
		{
			MeshMasks.Clear();
		}

		public static bool TryGetMeshSelection(Camera camera, out IReadOnlyList<Renderer> renderers)
		{
			for (int num = MeshMasks.Count - 1; num >= 0; num--)
			{
				if (MeshMasks[num] == null)
				{
					MeshMasks.RemoveAt(num);
				}
			}
			renderers = MeshMasks;
			if (!FilmCameraController.IsActive && camera != null && camera == Camera.main)
			{
				return MeshMasks.Count > 0;
			}
			return false;
		}

		public static HayStrandHoverVisual Create(Transform parent)
		{
			GameObject gameObject = new GameObject("Aimed Hay Piece Highlight");
			if (parent != null)
			{
				gameObject.transform.SetParent(parent, worldPositionStays: true);
			}
			HayStrandHoverVisual hayStrandHoverVisual = gameObject.AddComponent<HayStrandHoverVisual>();
			hayStrandHoverVisual.Build();
			gameObject.SetActive(value: false);
			return hayStrandHoverVisual;
		}

		public void Show(HayStrandPose strand, bool goose = false, bool ownColour = false)
		{
			if (FilmCameraController.IsActive || !OutlinesEnabled)
			{
				Hide();
				return;
			}
			if (outerRenderer == null || innerRenderer == null)
			{
				Build();
			}
			if (SearchPileModes.IsMeshLevel)
			{
				ShowMesh(strand, SearchPileModes.ActiveMode, goose);
				return;
			}
			MeshMasks.Remove(innerRenderer);
			outerRenderer.enabled = true;
			innerRenderer.shadowCastingMode = ShadowCastingMode.Off;
			outerRenderer.GetComponent<MeshFilter>().sharedMesh = HayStrandVisualResources.UnitStraw;
			innerRenderer.GetComponent<MeshFilter>().sharedMesh = HayStrandVisualResources.UnitStraw;
			innerRenderer.sharedMaterial = HayStrandVisualResources.HoverInteriorMaterial;
			if (ownColour)
			{
				if (tintProperties == null)
				{
					tintProperties = new MaterialPropertyBlock();
				}
				tintProperties.SetColor(BaseColorId, strand.Color);
				tintProperties.SetColor(ColorId, strand.Color);
				innerRenderer.SetPropertyBlock(tintProperties);
			}
			else
			{
				innerRenderer.SetPropertyBlock(null);
			}
			base.transform.SetPositionAndRotation(strand.Midpoint, strand.Rotation);
			base.transform.localScale = Vector3.one;
			Transform obj = outerRenderer.transform;
			Transform transform = innerRenderer.transform;
			obj.localScale = new Vector3(strand.Width * 2.75f, strand.Width * 2.75f, strand.Length + strand.Width * 0.55f);
			transform.localScale = new Vector3(strand.Width * 2.1f, strand.Width * 2.1f, strand.Length + strand.Width * 0.12f);
			if (!base.gameObject.activeSelf)
			{
				base.gameObject.SetActive(value: true);
			}
		}

		private void ShowMesh(HayStrandPose strand, SearchPileMode mode, bool goose)
		{
			if (outerRenderer == null || innerRenderer == null)
			{
				Build();
			}
			Mesh sharedMesh = SearchPileVisuals.MeshFor(mode, goose);
			Material material = SearchPileVisuals.MaterialFor(mode, goose);
			outerRenderer.GetComponent<MeshFilter>().sharedMesh = sharedMesh;
			innerRenderer.GetComponent<MeshFilter>().sharedMesh = sharedMesh;
			if (duckHoverMaterial == null || hoverSource != material)
			{
				if (duckHoverMaterial != null)
				{
					if (Application.isPlaying)
					{
						Object.Destroy(duckHoverMaterial);
					}
					else
					{
						Object.DestroyImmediate(duckHoverMaterial);
					}
				}
				hoverSource = material;
				duckHoverMaterial = new Material(material)
				{
					name = "Aimed search piece",
					renderQueue = 3001,
					hideFlags = HideFlags.HideAndDontSave
				};
				duckHoverMaterial.SetShaderPassEnabled("ShadowCaster", enabled: false);
			}
			outerRenderer.enabled = false;
			innerRenderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
			if (!MeshMasks.Contains(innerRenderer))
			{
				MeshMasks.Add(innerRenderer);
			}
			innerRenderer.sharedMaterial = duckHoverMaterial;
			if (duckProperties == null)
			{
				duckProperties = new MaterialPropertyBlock();
			}
			duckProperties.SetFloat("_Goose", goose ? 1f : 0f);
			innerRenderer.SetPropertyBlock(duckProperties);
			base.transform.SetPositionAndRotation(strand.Root, strand.Rotation);
			base.transform.localScale = Vector3.one;
			outerRenderer.transform.localScale = Vector3.one * strand.Length * 1.012f;
			innerRenderer.transform.localScale = Vector3.one * strand.Length;
			base.gameObject.SetActive(value: true);
		}

		public void Hide()
		{
			MeshMasks.Remove(innerRenderer);
			if (base.gameObject.activeSelf)
			{
				base.gameObject.SetActive(value: false);
			}
		}

		private void OnDisable()
		{
			MeshMasks.Remove(innerRenderer);
		}

		private void OnDestroy()
		{
			MeshMasks.Remove(innerRenderer);
			if (!(duckHoverMaterial == null))
			{
				if (Application.isPlaying)
				{
					Object.Destroy(duckHoverMaterial);
				}
				else
				{
					Object.DestroyImmediate(duckHoverMaterial);
				}
			}
		}

		private void Build()
		{
			if (!(outerRenderer != null) || !(innerRenderer != null))
			{
				outerRenderer = CreateLayer("White Outline", HayStrandVisualResources.OutlineMaterial);
				innerRenderer = CreateLayer("Original Hay Interior", HayStrandVisualResources.HoverInteriorMaterial);
				outerRenderer.shadowCastingMode = ShadowCastingMode.Off;
				innerRenderer.shadowCastingMode = ShadowCastingMode.Off;
				outerRenderer.receiveShadows = false;
				innerRenderer.receiveShadows = false;
				outerRenderer.sortingOrder = 0;
				innerRenderer.sortingOrder = 1;
			}
		}

		private MeshRenderer CreateLayer(string layerName, Material material)
		{
			GameObject obj = new GameObject(layerName);
			obj.transform.SetParent(base.transform, worldPositionStays: false);
			obj.AddComponent<MeshFilter>().sharedMesh = HayStrandVisualResources.UnitStraw;
			MeshRenderer meshRenderer = obj.AddComponent<MeshRenderer>();
			meshRenderer.sharedMaterial = material;
			return meshRenderer;
		}
	}
}
