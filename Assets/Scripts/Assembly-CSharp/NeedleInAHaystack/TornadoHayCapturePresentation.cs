using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	internal sealed class TornadoHayCapturePresentation : MonoBehaviour
	{
		private sealed class RendererFadeState
		{
			internal Renderer Renderer;

			internal Material[] OriginalMaterials;

			internal Material[] FadeMaterials;

			internal Color[] BaseColors;

			internal Color[] LegacyColors;

			internal Color[] EmissionColors;

			internal MaterialPropertyBlock OriginalPropertyBlock;

			internal MaterialPropertyBlock FadePropertyBlock;

			internal Color PropertyBaseColor;

			internal Color PropertyLegacyColor;

			internal Color PropertyEmissionColor;

			internal bool HadPropertyBlock;

			internal bool HasPropertyBaseColor;

			internal bool HasPropertyLegacyColor;

			internal bool HasPropertyEmissionColor;
		}

		private const float MinimumVisualScale = 0.08f;

		private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

		private static readonly int ColorId = Shader.PropertyToID("_Color");

		private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

		private readonly List<RendererFadeState> rendererStates = new List<RendererFadeState>(4);

		private HayPiecePickup pickup;

		private Transform visualRoot;

		private Vector3 originalVisualScale;

		private double fadeStartsAt;

		private double consumeAt;

		private bool presentationActive;

		internal static void Begin(HayPiecePickup target, double fadeStartsAt, double consumeAt)
		{
			if (!(target == null) && double.IsFinite(fadeStartsAt) && double.IsFinite(consumeAt) && !(consumeAt <= fadeStartsAt))
			{
				TornadoHayCapturePresentation tornadoHayCapturePresentation = target.GetComponent<TornadoHayCapturePresentation>();
				if (tornadoHayCapturePresentation == null)
				{
					tornadoHayCapturePresentation = target.gameObject.AddComponent<TornadoHayCapturePresentation>();
				}
				tornadoHayCapturePresentation.Activate(target, fadeStartsAt, consumeAt);
			}
		}

		internal static void Cancel(HayPiecePickup target)
		{
			if (!(target == null) && target.TryGetComponent<TornadoHayCapturePresentation>(out var component))
			{
				component.CancelAndDisable();
			}
		}

		private void Activate(HayPiecePickup target, double startsAt, double endsAt)
		{
			RestoreAuthoredPresentation();
			pickup = target;
			visualRoot = ((target.VisualRoot != null) ? target.VisualRoot : target.transform);
			if (!(visualRoot == null))
			{
				originalVisualScale = visualRoot.localScale;
				fadeStartsAt = startsAt;
				consumeAt = endsAt;
				CaptureFadeMaterials();
				presentationActive = true;
				base.enabled = true;
			}
		}

		private void LateUpdate()
		{
			if (!presentationActive || pickup == null || visualRoot == null)
			{
				CancelAndDisable();
				return;
			}
			if (pickup.IsHeld || pickup.IsSecuredAsCargo)
			{
				CancelAndDisable();
				return;
			}
			float num = TornadoHayCapturePolicy.ResolveFadeProgress(ResolvePresentationTime(), fadeStartsAt, consumeAt);
			float num2 = Mathf.Lerp(1f, 0.08f, num);
			visualRoot.localScale = originalVisualScale * num2;
			ApplyMaterialFade(1f - num);
		}

		private void CaptureFadeMaterials()
		{
			rendererStates.Clear();
			Renderer[] componentsInChildren = visualRoot.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				if (renderer == null)
				{
					continue;
				}
				Material[] sharedMaterials = renderer.sharedMaterials;
				if (sharedMaterials == null || sharedMaterials.Length == 0)
				{
					continue;
				}
				RendererFadeState rendererFadeState = new RendererFadeState
				{
					Renderer = renderer,
					OriginalMaterials = sharedMaterials,
					FadeMaterials = new Material[sharedMaterials.Length],
					BaseColors = new Color[sharedMaterials.Length],
					LegacyColors = new Color[sharedMaterials.Length],
					EmissionColors = new Color[sharedMaterials.Length],
					OriginalPropertyBlock = new MaterialPropertyBlock(),
					FadePropertyBlock = new MaterialPropertyBlock(),
					HadPropertyBlock = renderer.HasPropertyBlock()
				};
				renderer.GetPropertyBlock(rendererFadeState.OriginalPropertyBlock);
				renderer.GetPropertyBlock(rendererFadeState.FadePropertyBlock);
				rendererFadeState.HasPropertyBaseColor = rendererFadeState.OriginalPropertyBlock.HasColor(BaseColorId);
				rendererFadeState.HasPropertyLegacyColor = rendererFadeState.OriginalPropertyBlock.HasColor(ColorId);
				rendererFadeState.HasPropertyEmissionColor = rendererFadeState.OriginalPropertyBlock.HasColor(EmissionColorId);
				if (rendererFadeState.HasPropertyBaseColor)
				{
					rendererFadeState.PropertyBaseColor = rendererFadeState.OriginalPropertyBlock.GetColor(BaseColorId);
				}
				if (rendererFadeState.HasPropertyLegacyColor)
				{
					rendererFadeState.PropertyLegacyColor = rendererFadeState.OriginalPropertyBlock.GetColor(ColorId);
				}
				if (rendererFadeState.HasPropertyEmissionColor)
				{
					rendererFadeState.PropertyEmissionColor = rendererFadeState.OriginalPropertyBlock.GetColor(EmissionColorId);
				}
				for (int j = 0; j < sharedMaterials.Length; j++)
				{
					Material material = sharedMaterials[j];
					if (!(material == null))
					{
						Material material2 = new Material(material)
						{
							name = material.name + " (Tornado Capture)",
							hideFlags = HideFlags.HideAndDontSave,
							renderQueue = 3000
						};
						ConfigureTransparentMaterial(material2);
						rendererFadeState.FadeMaterials[j] = material2;
						rendererFadeState.BaseColors[j] = ReadColor(material, BaseColorId, Color.white);
						rendererFadeState.LegacyColors[j] = ReadColor(material, ColorId, rendererFadeState.BaseColors[j]);
						rendererFadeState.EmissionColors[j] = ReadColor(material, EmissionColorId, Color.black);
					}
				}
				renderer.sharedMaterials = rendererFadeState.FadeMaterials;
				rendererStates.Add(rendererFadeState);
			}
		}

		private void ApplyMaterialFade(float alpha)
		{
			alpha = Mathf.Clamp01(alpha);
			for (int i = 0; i < rendererStates.Count; i++)
			{
				RendererFadeState rendererFadeState = rendererStates[i];
				if (rendererFadeState == null || rendererFadeState.Renderer == null)
				{
					continue;
				}
				for (int j = 0; j < rendererFadeState.FadeMaterials.Length; j++)
				{
					Material material = rendererFadeState.FadeMaterials[j];
					if (!(material == null))
					{
						if (material.HasProperty(BaseColorId))
						{
							Color value = rendererFadeState.BaseColors[j];
							value.a *= alpha;
							material.SetColor(BaseColorId, value);
						}
						if (material.HasProperty(ColorId))
						{
							Color value2 = rendererFadeState.LegacyColors[j];
							value2.a *= alpha;
							material.SetColor(ColorId, value2);
						}
						if (material.HasProperty(EmissionColorId))
						{
							material.SetColor(EmissionColorId, rendererFadeState.EmissionColors[j] * alpha);
						}
					}
				}
				if (rendererFadeState.FadePropertyBlock != null)
				{
					if (rendererFadeState.HasPropertyBaseColor)
					{
						Color propertyBaseColor = rendererFadeState.PropertyBaseColor;
						propertyBaseColor.a *= alpha;
						rendererFadeState.FadePropertyBlock.SetColor(BaseColorId, propertyBaseColor);
					}
					if (rendererFadeState.HasPropertyLegacyColor)
					{
						Color propertyLegacyColor = rendererFadeState.PropertyLegacyColor;
						propertyLegacyColor.a *= alpha;
						rendererFadeState.FadePropertyBlock.SetColor(ColorId, propertyLegacyColor);
					}
					if (rendererFadeState.HasPropertyEmissionColor)
					{
						rendererFadeState.FadePropertyBlock.SetColor(EmissionColorId, rendererFadeState.PropertyEmissionColor * alpha);
					}
					rendererFadeState.Renderer.SetPropertyBlock(rendererFadeState.FadePropertyBlock);
				}
			}
		}

		private void CancelAndDisable()
		{
			RestoreAuthoredPresentation();
			base.enabled = false;
		}

		private void RestoreAuthoredPresentation()
		{
			if (visualRoot != null && presentationActive)
			{
				visualRoot.localScale = originalVisualScale;
			}
			for (int i = 0; i < rendererStates.Count; i++)
			{
				RendererFadeState rendererFadeState = rendererStates[i];
				if (rendererFadeState == null)
				{
					continue;
				}
				if (rendererFadeState.Renderer != null && rendererFadeState.OriginalMaterials != null)
				{
					rendererFadeState.Renderer.sharedMaterials = rendererFadeState.OriginalMaterials;
					rendererFadeState.Renderer.SetPropertyBlock(rendererFadeState.HadPropertyBlock ? rendererFadeState.OriginalPropertyBlock : null);
				}
				if (rendererFadeState.FadeMaterials == null)
				{
					continue;
				}
				for (int j = 0; j < rendererFadeState.FadeMaterials.Length; j++)
				{
					Material material = rendererFadeState.FadeMaterials[j];
					if (!(material == null))
					{
						if (Application.isPlaying)
						{
							Object.Destroy(material);
						}
						else
						{
							Object.DestroyImmediate(material);
						}
					}
				}
			}
			rendererStates.Clear();
			presentationActive = false;
			pickup = null;
			visualRoot = null;
		}

		private void OnDisable()
		{
			RestoreAuthoredPresentation();
		}

		private void OnDestroy()
		{
			RestoreAuthoredPresentation();
		}

		private static double ResolvePresentationTime()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (!(singleton != null) || !singleton.IsListening)
			{
				return Time.unscaledTimeAsDouble;
			}
			return singleton.ServerTime.Time;
		}

		private static Color ReadColor(Material material, int property, Color fallback)
		{
			if (!(material != null) || !material.HasProperty(property))
			{
				return fallback;
			}
			return material.GetColor(property);
		}

		private static void ConfigureTransparentMaterial(Material material)
		{
			if (!(material == null))
			{
				material.SetOverrideTag("RenderType", "Transparent");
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
			}
		}
	}
}
