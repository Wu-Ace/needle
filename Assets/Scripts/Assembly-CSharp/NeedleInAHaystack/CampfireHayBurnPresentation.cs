using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	internal sealed class CampfireHayBurnPresentation : MonoBehaviour
	{
		private sealed class Proxy
		{
			public GameObject Root;

			public readonly List<MeshRenderer> Renderers = new List<MeshRenderer>(4);

			public readonly List<Color> BaseColors = new List<Color>(4);

			public float StartedAt;

			public bool Active;
		}

		internal const int PoolSize = 12;

		internal const float BurnDuration = 0.62f;

		private const int RenderersPerProxy = 4;

		private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

		private static readonly int ColorId = Shader.PropertyToID("_Color");

		private readonly Proxy[] pool = new Proxy[12];

		private readonly Dictionary<Material, Material> fadeVariants = new Dictionary<Material, Material>();

		private MaterialPropertyBlock block;

		private readonly List<MeshRenderer> sourceRenderers = new List<MeshRenderer>(8);

		private readonly List<Material> sourceMaterials = new List<Material>(8);

		private readonly List<Material> fadeMaterials = new List<Material>(8);

		private int cursor;

		private void Awake()
		{
			EnsureInitialized();
		}

		private void OnEnable()
		{
			EnsureInitialized();
		}

		private void EnsureInitialized()
		{
			if (block == null)
			{
				block = new MaterialPropertyBlock();
			}
			for (int i = 0; i < pool.Length; i++)
			{
				Proxy proxy = pool[i];
				if (proxy != null && proxy.Root != null)
				{
					continue;
				}
				string n = $"Pooled Hay Burn {i + 1:00}";
				Transform transform = base.transform.Find(n);
				GameObject gameObject = ((transform != null) ? transform.gameObject : new GameObject(n));
				if (transform == null)
				{
					gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				}
				for (int j = 0; j < 4; j++)
				{
					string n2 = $"Burn Mesh {j + 1:00}";
					Transform transform2 = gameObject.transform.Find(n2);
					GameObject gameObject2 = ((transform2 != null) ? transform2.gameObject : CreateChild(j));
					if (transform2 == null)
					{
						gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
					}
					if (gameObject2.GetComponent<MeshFilter>() == null)
					{
						gameObject2.AddComponent<MeshFilter>();
					}
					if (gameObject2.GetComponent<MeshRenderer>() == null)
					{
						gameObject2.AddComponent<MeshRenderer>();
					}
					gameObject2.SetActive(value: false);
				}
				gameObject.SetActive(value: false);
				pool[i] = new Proxy
				{
					Root = gameObject
				};
			}
		}

		private void Update()
		{
			EnsureInitialized();
			float unscaledTime = Time.unscaledTime;
			for (int i = 0; i < pool.Length; i++)
			{
				Proxy proxy = pool[i];
				if (!proxy.Active)
				{
					continue;
				}
				float num = Mathf.Clamp01((unscaledTime - proxy.StartedAt) / 0.62f);
				float t = num * num * (3f - 2f * num);
				float num2 = (GameplayPresentationSettings.ReducedMotion ? 1f : Mathf.Lerp(1f, 0.035f, t));
				proxy.Root.transform.localScale = Vector3.one * num2;
				for (int j = 0; j < proxy.Renderers.Count; j++)
				{
					MeshRenderer meshRenderer = proxy.Renderers[j];
					if (!(meshRenderer == null))
					{
						Color value = Color.Lerp(proxy.BaseColors[j], new Color(0.1f, 0.055f, 0.025f, 1f), Mathf.Clamp01(num * 1.45f));
						value.a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.38f, 1f, num));
						block.Clear();
						block.SetColor(BaseColorId, value);
						block.SetColor(ColorId, value);
						meshRenderer.SetPropertyBlock(block);
					}
				}
				if (!(num < 1f))
				{
					proxy.Active = false;
					proxy.Root.SetActive(value: false);
				}
			}
		}

		private void OnDestroy()
		{
			foreach (Material value in fadeVariants.Values)
			{
				if (value != null)
				{
					Object.Destroy(value);
				}
			}
			fadeVariants.Clear();
		}

		public void Play(GameObject source, Vector3 burnPoint)
		{
			if (source == null)
			{
				return;
			}
			EnsureInitialized();
			Proxy proxy = pool[cursor++ % pool.Length];
			ClearProxy(proxy);
			proxy.Root.transform.SetPositionAndRotation(burnPoint, Quaternion.identity);
			proxy.Root.transform.localScale = Vector3.one;
			sourceRenderers.Clear();
			source.GetComponentsInChildren(includeInactive: true, sourceRenderers);
			int num = Mathf.Min(sourceRenderers.Count, 4);
			for (int i = 0; i < num; i++)
			{
				MeshRenderer meshRenderer = sourceRenderers[i];
				MeshFilter meshFilter = ((meshRenderer != null) ? meshRenderer.GetComponent<MeshFilter>() : null);
				if (!(meshFilter == null) && !(meshFilter.sharedMesh == null))
				{
					GameObject obj = proxy.Root.transform.GetChild(proxy.Renderers.Count).gameObject;
					obj.SetActive(value: true);
					obj.transform.SetPositionAndRotation(meshRenderer.transform.position, meshRenderer.transform.rotation);
					obj.transform.localScale = meshRenderer.transform.lossyScale;
					obj.GetComponent<MeshFilter>().sharedMesh = meshFilter.sharedMesh;
					MeshRenderer component = obj.GetComponent<MeshRenderer>();
					sourceMaterials.Clear();
					fadeMaterials.Clear();
					meshRenderer.GetSharedMaterials(sourceMaterials);
					for (int j = 0; j < sourceMaterials.Count; j++)
					{
						fadeMaterials.Add(GetFadeVariant(sourceMaterials[j]));
					}
					component.SetSharedMaterials(fadeMaterials);
					component.shadowCastingMode = ShadowCastingMode.On;
					component.receiveShadows = true;
					component.enabled = meshRenderer.enabled;
					proxy.Renderers.Add(component);
					proxy.BaseColors.Add(ResolveColor((sourceMaterials.Count > 0) ? sourceMaterials[0] : null));
				}
			}
			if (proxy.Renderers.Count != 0)
			{
				proxy.StartedAt = Time.unscaledTime;
				proxy.Active = true;
				proxy.Root.SetActive(value: true);
				GameplayEventSfx.PlayWorld(GameplaySfxEvent.CampfireHaySizzle, burnPoint, Random.Range(0.94f, 1.07f), 0.42f);
			}
		}

		private static GameObject CreateChild(int index)
		{
			GameObject obj = new GameObject($"Burn Mesh {index + 1:00}");
			obj.AddComponent<MeshFilter>();
			obj.AddComponent<MeshRenderer>();
			return obj;
		}

		private static void ClearProxy(Proxy proxy)
		{
			proxy.Active = false;
			proxy.Root.SetActive(value: false);
			for (int i = 0; i < proxy.Root.transform.childCount; i++)
			{
				proxy.Root.transform.GetChild(i).gameObject.SetActive(value: false);
			}
			proxy.Renderers.Clear();
			proxy.BaseColors.Clear();
		}

		private Material GetFadeVariant(Material source)
		{
			if (source == null)
			{
				return null;
			}
			if (fadeVariants.TryGetValue(source, out var value) && value != null)
			{
				return value;
			}
			Material material = new Material(source)
			{
				name = source.name + " (Campfire Burn Fade)",
				renderQueue = 3000
			};
			if (material.HasProperty("_Surface"))
			{
				material.SetFloat("_Surface", 1f);
			}
			if (material.HasProperty("_Blend"))
			{
				material.SetFloat("_Blend", 0f);
			}
			if (material.HasProperty("_SrcBlend"))
			{
				material.SetFloat("_SrcBlend", 5f);
			}
			if (material.HasProperty("_DstBlend"))
			{
				material.SetFloat("_DstBlend", 10f);
			}
			if (material.HasProperty("_ZWrite"))
			{
				material.SetFloat("_ZWrite", 0f);
			}
			material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
			material.DisableKeyword("_ALPHATEST_ON");
			fadeVariants[source] = material;
			return material;
		}

		private static Color ResolveColor(Material material)
		{
			if (material == null)
			{
				return new Color(0.92f, 0.49f, 0.1f, 1f);
			}
			if (material.HasProperty(BaseColorId))
			{
				return material.GetColor(BaseColorId);
			}
			if (material.HasProperty(ColorId))
			{
				return material.GetColor(ColorId);
			}
			return Color.white;
		}
	}
}
