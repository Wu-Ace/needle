using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	public static class RescueCrewVisual
	{
		public static RescueCrewHangMotion Copy(Transform source, Transform destination)
		{
			Dictionary<Transform, Transform> transforms = new Dictionary<Transform, Transform> { [source] = destination };
			Renderer[] componentsInChildren = source.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer)) || renderer.gameObject.layer == 28 || renderer.gameObject.layer == 27 || renderer.gameObject.layer == 31 || renderer.name.Contains("Name Tag") || renderer.name.Contains("NameTag"))
				{
					continue;
				}
				Transform transform = CopyTransform(renderer.transform);
				Renderer renderer2;
				if (renderer is SkinnedMeshRenderer skinnedMeshRenderer)
				{
					if (skinnedMeshRenderer.sharedMesh == null)
					{
						continue;
					}
					SkinnedMeshRenderer skinnedMeshRenderer2 = transform.gameObject.AddComponent<SkinnedMeshRenderer>();
					skinnedMeshRenderer2.sharedMesh = skinnedMeshRenderer.sharedMesh;
					Transform[] bones = skinnedMeshRenderer.bones;
					Transform[] array = new Transform[bones.Length];
					for (int j = 0; j < bones.Length; j++)
					{
						array[j] = CopyTransform(bones[j]);
					}
					skinnedMeshRenderer2.bones = array;
					skinnedMeshRenderer2.rootBone = CopyTransform(skinnedMeshRenderer.rootBone);
					skinnedMeshRenderer2.localBounds = skinnedMeshRenderer.localBounds;
					skinnedMeshRenderer2.updateWhenOffscreen = true;
					skinnedMeshRenderer2.quality = skinnedMeshRenderer.quality;
					for (int k = 0; k < skinnedMeshRenderer.sharedMesh.blendShapeCount; k++)
					{
						skinnedMeshRenderer2.SetBlendShapeWeight(k, skinnedMeshRenderer.GetBlendShapeWeight(k));
					}
					renderer2 = skinnedMeshRenderer2;
				}
				else
				{
					Mesh mesh = (renderer.TryGetComponent<MeshFilter>(out var component) ? component.sharedMesh : null);
					if (mesh == null)
					{
						continue;
					}
					transform.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
					renderer2 = transform.gameObject.AddComponent<MeshRenderer>();
				}
				renderer2.sharedMaterials = renderer.sharedMaterials;
				renderer2.shadowCastingMode = ((renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly) ? ShadowCastingMode.On : renderer.shadowCastingMode);
				renderer2.receiveShadows = renderer.receiveShadows;
				MaterialPropertyBlock materialPropertyBlock = new MaterialPropertyBlock();
				renderer.GetPropertyBlock(materialPropertyBlock);
				renderer2.SetPropertyBlock(materialPropertyBlock);
				for (int l = 0; l < renderer.sharedMaterials.Length; l++)
				{
					materialPropertyBlock.Clear();
					renderer.GetPropertyBlock(materialPropertyBlock, l);
					if (!materialPropertyBlock.isEmpty)
					{
						renderer2.SetPropertyBlock(materialPropertyBlock, l);
					}
				}
			}
			Animator animator = null;
			Animator[] componentsInChildren2 = source.GetComponentsInChildren<Animator>(includeInactive: true);
			foreach (Animator animator2 in componentsInChildren2)
			{
				if (animator2.avatar != null && animator2.isHuman)
				{
					animator = animator2;
					break;
				}
			}
			source.GetComponent<ProceduralCrewLocomotion>()?.RescueHangMotion?.CopyRestPoseTo(CopyTransform);
			return new RescueCrewHangMotion(destination, (HumanBodyBones kind) => (!(animator != null)) ? null : CopyTransform(animator.GetBoneTransform(kind)));
			Transform CopyTransform(Transform original)
			{
				if (original == null || (!original.IsChildOf(source) && original != source))
				{
					return null;
				}
				if (transforms.TryGetValue(original, out var value))
				{
					return value;
				}
				Transform parent = CopyTransform(original.parent);
				Transform transform2 = new GameObject(original.name).transform;
				transform2.SetParent(parent, worldPositionStays: false);
				transform2.SetLocalPositionAndRotation(original.localPosition, original.localRotation);
				transform2.localScale = original.localScale;
				transforms.Add(original, transform2);
				return transform2;
			}
		}
	}
}
