using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(PhysicsPlayerController))]
	public sealed class InteractionOutlineController : MonoBehaviour
	{
		[SerializeField]
		private PhysicsPlayerController player;

		[SerializeField]
		private Color outlineColor = Color.white;

		[SerializeField]
		[Range(1f, 8f)]
		private int outlinePixels = 3;

		private readonly List<Renderer> selectedRenderers = new List<Renderer>(16);

		private Transform activeTarget;

		private Color activeColor = Color.white;

		private float outlineStrength;

		private const float AcquireSeconds = 0.1f;

		private const float ReleaseSeconds = 0.09f;

		private static Transform promptFocusTarget;

		private static Camera promptFocusCamera;

		private static Color promptFocusColor = Color.white;

		private static int promptFocusFrame = -1000;

		public static IReadOnlyList<Renderer> SelectedRenderers { get; private set; } = Array.Empty<Renderer>();

		public static Color SelectedColor { get; private set; } = Color.white;

		public static int SelectedWidthPixels { get; private set; } = 3;

		public static Camera SelectedCamera { get; private set; }

		public static void PublishPromptFocus(Camera viewCamera, Transform target)
		{
			PublishPromptFocus(viewCamera, target, Color.white);
		}

		public static void PublishPromptFocus(Camera viewCamera, Transform target, Color color)
		{
			promptFocusCamera = viewCamera;
			promptFocusTarget = target;
			promptFocusColor = color;
			promptFocusFrame = Time.frameCount;
		}

		private void Reset()
		{
			player = GetComponent<PhysicsPlayerController>();
		}

		private void Awake()
		{
			if (player == null)
			{
				player = GetComponent<PhysicsPlayerController>();
			}
		}

		private void OnValidate()
		{
			outlinePixels = Mathf.Clamp(outlinePixels, 1, 8);
			outlineColor = Color.white;
			if (player == null)
			{
				player = GetComponent<PhysicsPlayerController>();
			}
		}

		private void LateUpdate()
		{
			if (player == null || !player.IsSpawned || !player.IsOwner || player.ViewCamera == null || !player.AcceptGameplayInput || FilmCameraController.IsActive)
			{
				ClearSelection();
				return;
			}
			if (VehicleCrane.IsPlayerOperating(player))
			{
				ClearSelection();
				return;
			}
			Transform transform = ((Time.frameCount - promptFocusFrame <= 2 && promptFocusCamera == player.ViewCamera) ? promptFocusTarget : null);
			if (transform != null && transform != activeTarget)
			{
				activeTarget = transform;
				activeColor = promptFocusColor;
				outlineStrength = 0f;
				RebuildSelection(transform);
			}
			else if (transform != null)
			{
				activeColor = Color.Lerp(activeColor, promptFocusColor, 1f - Mathf.Exp(-20f * Time.unscaledDeltaTime));
				if (selectedRenderers.Count == 0)
				{
					RebuildSelection(transform);
				}
			}
			float num = ((transform != null) ? 0.1f : 0.09f);
			outlineStrength = Mathf.MoveTowards(outlineStrength, (transform != null) ? 1f : 0f, Time.unscaledDeltaTime / num);
			PruneInvalidRenderers();
			if (transform == null && outlineStrength <= 0.001f)
			{
				selectedRenderers.Clear();
				activeTarget = null;
			}
			SelectedRenderers = selectedRenderers;
			float num2 = outlineStrength * outlineStrength * (3f - 2f * outlineStrength);
			Color selectedColor = activeColor;
			selectedColor.a *= num2;
			SelectedColor = selectedColor;
			SelectedWidthPixels = outlinePixels;
			SelectedCamera = player.ViewCamera;
		}

		private void RebuildSelection(Transform target)
		{
			selectedRenderers.Clear();
			if (target == null)
			{
				return;
			}
			bool flag = target.GetComponentInParent<PhysicsPlayerController>() != null;
			Renderer[] componentsInChildren = target.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				if (!(renderer == null) && renderer.enabled && renderer.gameObject.activeInHierarchy && !renderer.forceRenderingOff && !(renderer is ParticleSystemRenderer) && !(renderer is TrailRenderer) && !(renderer is LineRenderer) && (!flag || renderer is SkinnedMeshRenderer || IsEquippedPlayerMesh(renderer)) && !renderer.TryGetComponent<OutlineExcluded>(out var _))
				{
					selectedRenderers.Add(renderer);
				}
			}
		}

		private static bool IsEquippedPlayerMesh(Renderer renderer)
		{
			if (renderer is MeshRenderer && renderer.shadowCastingMode != ShadowCastingMode.ShadowsOnly)
			{
				return renderer.GetComponentInParent<TMP_Text>() == null;
			}
			return false;
		}

		private void PruneInvalidRenderers()
		{
			for (int num = selectedRenderers.Count - 1; num >= 0; num--)
			{
				Renderer renderer = selectedRenderers[num];
				if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.forceRenderingOff)
				{
					selectedRenderers.RemoveAt(num);
				}
			}
		}

		private void OnDisable()
		{
			ClearSelection();
		}

		private void OnDestroy()
		{
			ClearSelection();
		}

		public static bool TryGetSelection(Camera camera, out IReadOnlyList<Renderer> renderers, out Color color, out int width)
		{
			renderers = SelectedRenderers;
			color = SelectedColor;
			width = SelectedWidthPixels;
			if (!FilmCameraController.IsActive && camera != null && camera == SelectedCamera && renderers != null)
			{
				return renderers.Count > 0;
			}
			return false;
		}

		public static Transform ResolveTargetRoot(Collider collider)
		{
			if (collider == null)
			{
				return null;
			}
			VanFixtureOutlineTarget componentInParent = collider.GetComponentInParent<VanFixtureOutlineTarget>();
			if (componentInParent != null)
			{
				return componentInParent.transform;
			}
			if (collider.GetComponentInParent<CampaignVanHub>() != null)
			{
				return null;
			}
			HandheldItem componentInParent2 = collider.GetComponentInParent<HandheldItem>();
			if (componentInParent2 != null && (componentInParent2.IsWorldPickup || componentInParent2.IsDeployed))
			{
				return componentInParent2.transform;
			}
			GrabbableBody componentInParent3 = collider.GetComponentInParent<GrabbableBody>();
			if (componentInParent3 != null)
			{
				return componentInParent3.transform;
			}
			VehicleCrane componentInParent4 = collider.GetComponentInParent<VehicleCrane>();
			if (componentInParent4 != null)
			{
				return componentInParent4.transform;
			}
			LedgeAnchor componentInParent5 = collider.GetComponentInParent<LedgeAnchor>();
			if (componentInParent5 != null)
			{
				return componentInParent5.transform;
			}
			IndoorStageButton componentInParent6 = collider.GetComponentInParent<IndoorStageButton>();
			if (componentInParent6 != null)
			{
				return componentInParent6.transform;
			}
			MonoBehaviour[] componentsInParent = collider.GetComponentsInParent<MonoBehaviour>(includeInactive: true);
			for (int i = 0; i < componentsInParent.Length; i++)
			{
				if (componentsInParent[i] is IIndoorStageInteractable)
				{
					return componentsInParent[i].transform;
				}
			}
			return null;
		}

		private void ClearSelection()
		{
			selectedRenderers.Clear();
			activeTarget = null;
			outlineStrength = 0f;
			if (SelectedCamera == ((player != null) ? player.ViewCamera : null))
			{
				SelectedRenderers = Array.Empty<Renderer>();
				SelectedCamera = null;
			}
		}
	}
}
