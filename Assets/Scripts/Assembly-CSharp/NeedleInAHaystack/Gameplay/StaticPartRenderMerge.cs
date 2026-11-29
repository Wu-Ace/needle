using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	internal sealed class StaticPartRenderMerge : MonoBehaviour
	{
		private struct GroupKey : IEquatable<GroupKey>
		{
			public Material Material;

			public ShadowCastingMode Shadows;

			public bool ReceiveShadows;

			public int Layer;

			public bool Equals(GroupKey other)
			{
				if (Material == other.Material && Shadows == other.Shadows && ReceiveShadows == other.ReceiveShadows)
				{
					return Layer == other.Layer;
				}
				return false;
			}

			public override bool Equals(object obj)
			{
				if (obj is GroupKey other)
				{
					return Equals(other);
				}
				return false;
			}

			public override int GetHashCode()
			{
				return (((Material != null) ? Material.GetInstanceID() : 0) * 397) ^ ((int)Shadows * 31 + (ReceiveShadows ? 1 : 0) * 7 + Layer);
			}
		}

		private const float LayoutCheckSeconds = 0.5f;

		private readonly List<MeshRenderer> hiddenParts = new List<MeshRenderer>();

		private readonly List<GameObject> mergedObjects = new List<GameObject>();

		private readonly List<Mesh> mergedMeshes = new List<Mesh>();

		private int layoutSignature;

		private float nextLayoutCheckAt;

		private void OnEnable()
		{
			nextLayoutCheckAt = Time.unscaledTime + (float)(GetInstanceID() & 0x3FF) / 1023f * 0.5f;
			Rebuild();
		}

		private void OnDisable()
		{
			Restore();
		}

		private void OnDestroy()
		{
			Restore();
		}

		private void LateUpdate()
		{
			if (!(Time.unscaledTime < nextLayoutCheckAt))
			{
				nextLayoutCheckAt = Time.unscaledTime + 0.5f;
				if (ComputeSignature() != layoutSignature)
				{
					Restore();
					Rebuild();
				}
			}
		}

		private static bool IsCandidate(MeshRenderer renderer, out MeshFilter filter, out Material material)
		{
			filter = null;
			material = null;
			if (renderer == null || !renderer.enabled || !renderer.gameObject.activeSelf || renderer.HasPropertyBlock() || !renderer.TryGetComponent<MeshFilter>(out filter) || filter.sharedMesh == null || !filter.sharedMesh.isReadable || filter.sharedMesh.subMeshCount != 1)
			{
				return false;
			}
			material = renderer.sharedMaterial;
			if (material != null)
			{
				return material.renderQueue <= 2500;
			}
			return false;
		}

		private int ComputeSignature()
		{
			int num = 17;
			for (int i = 0; i < base.transform.childCount; i++)
			{
				Transform child = base.transform.GetChild(i);
				if (!child.TryGetComponent<MergedRenderNode>(out var _) && child.TryGetComponent<MeshRenderer>(out var component2))
				{
					bool flag = IsCandidate(component2, out var filter, out var material);
					num = num * 31 + (flag ? 1 : 2);
					if (flag)
					{
						num = num * 31 + filter.sharedMesh.GetInstanceID();
						num = num * 31 + material.GetInstanceID();
						num = num * 31 + child.localPosition.GetHashCode();
						num = num * 31 + child.localRotation.GetHashCode();
						num = num * 31 + child.localScale.GetHashCode();
						num = (int)(num * 31 + component2.shadowCastingMode);
					}
				}
			}
			return num;
		}

		private void Rebuild()
		{
			layoutSignature = ComputeSignature();
			Dictionary<GroupKey, List<CombineInstance>> dictionary = new Dictionary<GroupKey, List<CombineInstance>>();
			Dictionary<GroupKey, List<MeshRenderer>> dictionary2 = new Dictionary<GroupKey, List<MeshRenderer>>();
			for (int i = 0; i < base.transform.childCount; i++)
			{
				Transform child = base.transform.GetChild(i);
				if (child.TryGetComponent<MeshRenderer>(out var component) && IsCandidate(component, out var filter, out var material))
				{
					GroupKey key = new GroupKey
					{
						Material = material,
						Shadows = component.shadowCastingMode,
						ReceiveShadows = component.receiveShadows,
						Layer = child.gameObject.layer
					};
					if (!dictionary.TryGetValue(key, out var value))
					{
						dictionary.Add(key, value = new List<CombineInstance>());
						dictionary2.Add(key, new List<MeshRenderer>());
					}
					value.Add(new CombineInstance
					{
						mesh = filter.sharedMesh,
						subMeshIndex = 0,
						transform = Matrix4x4.TRS(child.localPosition, child.localRotation, child.localScale)
					});
					dictionary2[key].Add(component);
				}
			}
			foreach (KeyValuePair<GroupKey, List<CombineInstance>> item in dictionary)
			{
				if (item.Value.Count < 2)
				{
					continue;
				}
				Mesh mesh = new Mesh
				{
					name = base.name + " merged " + item.Key.Material.name
				};
				mesh.CombineMeshes(item.Value.ToArray(), mergeSubMeshes: true, useMatrices: true);
				if (mesh.vertexCount == 0)
				{
					UnityEngine.Object.Destroy(mesh);
					continue;
				}
				GameObject gameObject = new GameObject("Merged rigid render");
				gameObject.AddComponent<MergedRenderNode>();
				gameObject.layer = item.Key.Layer;
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
				MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
				meshRenderer.sharedMaterial = item.Key.Material;
				meshRenderer.shadowCastingMode = item.Key.Shadows;
				meshRenderer.receiveShadows = item.Key.ReceiveShadows;
				mergedObjects.Add(gameObject);
				mergedMeshes.Add(mesh);
				foreach (MeshRenderer item2 in dictionary2[item.Key])
				{
					item2.forceRenderingOff = true;
					hiddenParts.Add(item2);
				}
			}
		}

		private void Restore()
		{
			foreach (MeshRenderer hiddenPart in hiddenParts)
			{
				if (hiddenPart != null)
				{
					hiddenPart.forceRenderingOff = false;
				}
			}
			hiddenParts.Clear();
			foreach (GameObject mergedObject in mergedObjects)
			{
				if (mergedObject != null)
				{
					UnityEngine.Object.Destroy(mergedObject);
				}
			}
			mergedObjects.Clear();
			foreach (Mesh mergedMesh in mergedMeshes)
			{
				if (mergedMesh != null)
				{
					UnityEngine.Object.Destroy(mergedMesh);
				}
			}
			mergedMeshes.Clear();
		}
	}
}
