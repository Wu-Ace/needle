using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class HayNeedleExtractionMarker : MonoBehaviour
	{
		private MaterialPropertyBlock needleTint;

		internal static Color ExposedNeedleColor(int type)
		{
			return Color.HSVToRGB(Mathf.Repeat(0.53f + type * 0.618034f, 1f), 0.76f, 1f);
		}

		private const string FinalVisualName = "Final Needle Model";

		[SerializeField]
		private Collider interactionCollider;

		[SerializeField]
		private Renderer[] renderers = Array.Empty<Renderer>();

		public Collider InteractionCollider
		{
			get
			{
				if (!(interactionCollider != null))
				{
					return GetComponent<Collider>();
				}
				return interactionCollider;
			}
		}

		private void Awake()
		{
			EnsureFinalNeedleVisual();
		}

		private void Reset()
		{
			interactionCollider = GetComponent<Collider>();
			EnsureFinalNeedleVisual();
		}

		public void Configure(Collider configuredCollider)
		{
			interactionCollider = ((configuredCollider != null) ? configuredCollider : GetComponent<Collider>());
			EnsureFinalNeedleVisual();
		}

		private void EnsureFinalNeedleVisual()
		{
			Renderer component = GetComponent<Renderer>();
			bool flag = component != null && component.enabled;
			if (component != null)
			{
				component.enabled = false;
			}
			Transform transform = base.transform.Find("Final Needle Model");
			bool flag2 = transform == null;
			if (transform == null)
			{
				GameObject obj = new GameObject("Final Needle Model");
				transform = obj.transform;
				transform.SetParent(base.transform, worldPositionStays: false);
				transform.localPosition = Vector3.zero;
				transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
				obj.AddComponent<MeshFilter>().sharedMesh = HayStrandVisualResources.NeedlePlaceholder;
				MeshRenderer meshRenderer = obj.AddComponent<MeshRenderer>();
				meshRenderer.sharedMaterial = HayStrandVisualResources.NeedleMaterial;
				meshRenderer.shadowCastingMode = ShadowCastingMode.On;
				meshRenderer.receiveShadows = true;
			}
			MeshFilter component2 = transform.GetComponent<MeshFilter>();
			if (component2 != null)
			{
				component2.sharedMesh = HayStrandVisualResources.NeedlePlaceholder;
			}
			MeshRenderer component3 = transform.GetComponent<MeshRenderer>();
			if (component3 != null)
			{
				component3.sharedMaterial = HayStrandVisualResources.NeedleMaterial;
				if (flag2)
				{
					component3.enabled = flag;
				}
			}
			Vector3 lossyScale = base.transform.lossyScale;
			float num = Mathf.Max(0.0001f, Mathf.Abs(lossyScale.x));
			float num2 = Mathf.Max(0.0001f, Mathf.Abs(lossyScale.y));
			float num3 = Mathf.Max(0.0001f, Mathf.Abs(lossyScale.z));
			float num4 = 0.3f;
			transform.localScale = new Vector3(num4 / num, num4 / num3, num4 / num2);
			if (InteractionCollider is CapsuleCollider capsuleCollider)
			{
				capsuleCollider.direction = 1;
				capsuleCollider.center = Vector3.zero;
				capsuleCollider.height = num4 / num2;
				capsuleCollider.radius = num4 * 0.265f / Mathf.Max(num, num3);
			}
			renderers = ((!(component3 != null)) ? Array.Empty<Renderer>() : new Renderer[1] { component3 });
		}

		public void SetExposed(bool exposed, Vector3 worldPosition, Vector3 outwardNormal)
		{
			SetPresentation(exposed, exposed, worldPosition, outwardNormal);
		}

		public void SetPresentation(bool visible, bool interactable, Vector3 worldPosition, Vector3 outwardNormal)
		{
			base.transform.position = worldPosition;
			if (outwardNormal.sqrMagnitude > 0.001f)
			{
				base.transform.rotation = Quaternion.FromToRotation(Vector3.up, outwardNormal.normalized);
			}
			Collider collider = InteractionCollider;
			if (collider != null)
			{
				collider.enabled = interactable;
			}
			if (renderers == null)
			{
				return;
			}
			if (visible && renderers.Length != 0 && renderers[0] is MeshRenderer meshRenderer && meshRenderer.TryGetComponent<MeshFilter>(out var component))
			{
				bool objectiveIsHay = NeedleStackLook.ObjectiveIsHay;
				component.sharedMesh = (objectiveIsHay ? NeedleStackLook.HayPieceMesh : HayStrandVisualResources.NeedlePlaceholder);
				meshRenderer.sharedMaterial = (objectiveIsHay ? NeedleStackLook.HayPiece : HayStrandVisualResources.NeedleMaterial);
				var director = HaystackDirector.ActiveLocalDirector;
				if (!objectiveIsHay && director != null && !director.IsImpossible)
				{
					int type = NeedleTypeCatalog.Type(director.NeedlePresentation(director.NeedleLogicalIndex));
					Color tint = ExposedNeedleColor(type);
					needleTint ??= new MaterialPropertyBlock();
					needleTint.SetColor("_BaseColor", tint);
					needleTint.SetColor("_Color", tint);
					meshRenderer.SetPropertyBlock(needleTint);
				}
				else
				{
					meshRenderer.SetPropertyBlock(null);
				}
			}
			for (int i = 0; i < renderers.Length; i++)
			{
				if (renderers[i] != null)
				{
					renderers[i].enabled = visible;
				}
			}
		}
	}
}
