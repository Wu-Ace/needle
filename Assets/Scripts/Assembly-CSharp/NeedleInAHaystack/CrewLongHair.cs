using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class CrewLongHair : MonoBehaviour
	{
		public const string ObjectName = "Crew Long Hair";

		private static readonly int FaceEnabledId = Shader.PropertyToID("_CrewFaceEnabled");

		private static readonly int HairEnabledId = Shader.PropertyToID("_CrewHairEnabled");

		private static readonly int PartOverrideId = Shader.PropertyToID("_CrewPartOverride");

		private static readonly Dictionary<Mesh, Mesh> Built = new Dictionary<Mesh, Mesh>();

		private SkinnedMeshRenderer body;

		private MeshRenderer hair;

		private MaterialPropertyBlock block;

		internal static readonly Vector3 AuthoredHeadCenter = new Vector3(0f, 1.82f, -0.04f);

		internal static readonly Vector3 AuthoredHeadRadii = new Vector3(0.16f, 0.15f, 0.15f);

		public static void Sync(Renderer bodyRenderer, bool show)
		{
			if (!(bodyRenderer is SkinnedMeshRenderer skinnedMeshRenderer) || skinnedMeshRenderer.sharedMesh == null)
			{
				return;
			}
			Transform transform = FindHead(skinnedMeshRenderer);
			if (transform == null)
			{
				return;
			}
			Transform transform2 = transform.Find("Crew Long Hair");
			if (!show)
			{
				if (transform2 != null && transform2.gameObject.activeSelf)
				{
					transform2.gameObject.SetActive(value: false);
				}
				return;
			}
			CrewLongHair crewLongHair = ((transform2 != null) ? transform2.GetComponent<CrewLongHair>() : null);
			if (crewLongHair == null)
			{
				Mesh mesh = MeshFor(skinnedMeshRenderer, transform);
				if (mesh == null)
				{
					return;
				}
				GameObject gameObject = new GameObject("Crew Long Hair")
				{
					layer = skinnedMeshRenderer.gameObject.layer
				};
				gameObject.transform.SetParent(transform, worldPositionStays: false);
				gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
				crewLongHair = gameObject.AddComponent<CrewLongHair>();
				crewLongHair.hair = gameObject.AddComponent<MeshRenderer>();
				crewLongHair.hair.sharedMaterial = skinnedMeshRenderer.sharedMaterial;
			}
			crewLongHair.body = skinnedMeshRenderer;
			if (!crewLongHair.gameObject.activeSelf)
			{
				crewLongHair.gameObject.SetActive(value: true);
			}
			crewLongHair.Refresh();
		}

		public static Transform FindHead(SkinnedMeshRenderer skinned)
		{
			Animator componentInParent = skinned.GetComponentInParent<Animator>();
			Transform transform = ((componentInParent != null && componentInParent.isHuman) ? componentInParent.GetBoneTransform(HumanBodyBones.Head) : null);
			if (transform != null)
			{
				return transform;
			}
			Transform[] bones = skinned.bones;
			foreach (Transform transform2 in bones)
			{
				if (transform2 != null && transform2.name == "Head")
				{
					return transform2;
				}
			}
			return null;
		}

		internal static Mesh MeshFor(SkinnedMeshRenderer skinned, Transform head)
		{
			Mesh sharedMesh = skinned.sharedMesh;
			if (Built.TryGetValue(sharedMesh, out var value) && value != null)
			{
				return value;
			}
			int num = Array.IndexOf(skinned.bones, head);
			if (num < 0 || num >= sharedMesh.bindposes.Length)
			{
				return null;
			}
			MeasureHead(sharedMesh, num, out var center, out var radii);
			Mesh mesh = CrewLongHairShape.Build(center, radii, sharedMesh.bindposes[num]);
			mesh.name = "Crew Long Hair";
			Built[sharedMesh] = mesh;
			return mesh;
		}

		private static void MeasureHead(Mesh mesh, int headIndex, out Vector3 center, out Vector3 radii)
		{
			center = AuthoredHeadCenter;
			radii = AuthoredHeadRadii;
			if (!mesh.isReadable)
			{
				return;
			}
			Vector3[] vertices = mesh.vertices;
			BoneWeight[] boneWeights = mesh.boneWeights;
			if (boneWeights.Length != vertices.Length)
			{
				return;
			}
			bool flag = false;
			Bounds bounds = default;
			for (int i = 0; i < vertices.Length; i++)
			{
				BoneWeight boneWeight = boneWeights[i];
				if (!(((boneWeight.boneIndex0 == headIndex) ? boneWeight.weight0 : 0f) + ((boneWeight.boneIndex1 == headIndex) ? boneWeight.weight1 : 0f) + ((boneWeight.boneIndex2 == headIndex) ? boneWeight.weight2 : 0f) + ((boneWeight.boneIndex3 == headIndex) ? boneWeight.weight3 : 0f) < 0.5f))
				{
					if (!flag)
					{
						bounds = new Bounds(vertices[i], Vector3.zero);
						flag = true;
					}
					else
					{
						bounds.Encapsulate(vertices[i]);
					}
				}
			}
			if (flag && !(bounds.extents.x < 0.05f) && !(bounds.extents.y < 0.05f) && !(bounds.extents.z < 0.05f))
			{
				center = bounds.center;
				radii = bounds.extents;
			}
		}

		private void LateUpdate()
		{
			Refresh();
		}

		private void Refresh()
		{
			if (body == null || hair == null)
			{
				if (hair != null)
				{
					hair.enabled = false;
				}
				return;
			}
			bool flag = body.enabled && body.gameObject.activeInHierarchy;
			if (hair.enabled != flag)
			{
				hair.enabled = flag;
			}
			if (flag)
			{
				if (hair.shadowCastingMode != body.shadowCastingMode)
				{
					hair.shadowCastingMode = body.shadowCastingMode;
				}
				hair.receiveShadows = body.receiveShadows;
				if (base.gameObject.layer != body.gameObject.layer)
				{
					base.gameObject.layer = body.gameObject.layer;
				}
				if (hair.sharedMaterial != body.sharedMaterial)
				{
					hair.sharedMaterial = body.sharedMaterial;
				}
				if (block == null)
				{
					block = new MaterialPropertyBlock();
				}
				body.GetPropertyBlock(block);
				block.SetFloat(FaceEnabledId, 0f);
				block.SetFloat(HairEnabledId, 1f);
				block.SetFloat(PartOverrideId, 0f);
				hair.SetPropertyBlock(block);
			}
		}
	}
}
