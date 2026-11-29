using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[DefaultExecutionOrder(140)]
	public sealed class FirstPersonLegsRig : MonoBehaviour
	{
		private readonly struct BoundaryEdge
		{
			public readonly int A;

			public readonly int B;

			public BoundaryEdge(int a, int b)
			{
				A = a;
				B = b;
			}
		}

		[Tooltip("Uniform scale on the clone's foot bones so the owner's own shoes read big and cartoonish. The shared body other players see is untouched.")]
		[SerializeField]
		[Range(1f, 2.5f)]
		private float shoeScale = 1.5f;

		private NetworkObject networkObject;

		private PhysicsPlayerController player;

		private SkinnedMeshRenderer legsRenderer;

		private SkinnedMeshRenderer legsSourceRenderer;

		private Material legsSourceMaterialAtCopy;

		private Material[] legsMaterialCopies;

		private Transform sourceRoot;

		private Transform cloneRoot;

		private Transform legsMount;

		private Transform[] sourceBones;

		private Transform[] cloneBones;

		private Transform collapsedSpine;

		private float nextBuildAttemptTime;

		private bool warnedNoBodyRenderer;

		private bool posePrimed;

		private Mesh shoesMesh;

		public Renderer ViewmodelRenderer => legsRenderer;

		private void Awake()
		{
			networkObject = GetComponentInParent<NetworkObject>();
			player = GetComponentInParent<PhysicsPlayerController>();
		}

		private void LateUpdate()
		{
			if (!(networkObject != null) || !networkObject.IsSpawned || !networkObject.IsOwner || !(player != null) || !(player.ViewCamera != null) || !player.ViewCamera.enabled || player.IsRagdollActive)
			{
				if (legsRenderer != null && legsRenderer.enabled)
				{
					legsRenderer.enabled = false;
				}
				return;
			}
			if (legsRenderer == null)
			{
				if (Time.unscaledTime < nextBuildAttemptTime)
				{
					return;
				}
				nextBuildAttemptTime = Time.unscaledTime + 1f;
				BuildLegsClone();
				if (legsRenderer == null)
				{
					return;
				}
			}
			if (!legsRenderer.enabled)
			{
				legsRenderer.enabled = true;
			}
			if (legsSourceRenderer != null && legsSourceMaterialAtCopy != legsSourceRenderer.sharedMaterial)
			{
				ApplyDoubleSidedMaterials();
			}
			float t = (posePrimed ? (1f - Mathf.Exp(-25f * Time.deltaTime)) : 1f);
			posePrimed = true;
			cloneRoot.SetLocalPositionAndRotation(Vector3.Lerp(cloneRoot.localPosition, sourceRoot.localPosition, t), Quaternion.Slerp(cloneRoot.localRotation, sourceRoot.localRotation, t));
			for (int i = 0; i < sourceBones.Length; i++)
			{
				Transform transform = sourceBones[i];
				Transform transform2 = cloneBones[i];
				if (!(transform == null) && !(transform2 == null))
				{
					transform2.SetLocalPositionAndRotation(Vector3.Lerp(transform2.localPosition, transform.localPosition, t), Quaternion.Slerp(transform2.localRotation, transform.localRotation, t));
				}
			}
			if (collapsedSpine != null)
			{
				collapsedSpine.localScale = Vector3.zero;
			}
		}

		private void BuildLegsClone()
		{
			Animator componentInChildren = player.GetComponentInChildren<Animator>(includeInactive: true);
			SkinnedMeshRenderer skinnedMeshRenderer = FindBodyRenderer();
			if (componentInChildren == null || skinnedMeshRenderer == null || skinnedMeshRenderer.sharedMesh == null)
			{
				if (!warnedNoBodyRenderer)
				{
					warnedNoBodyRenderer = true;
					Debug.LogWarning("FirstPersonLegsRig: no animated body renderer yet; retrying quietly.", this);
				}
				return;
			}
			sourceRoot = FindCommonSkeletonRoot(skinnedMeshRenderer);
			if (sourceRoot == null || sourceRoot.parent == null)
			{
				return;
			}
			GameObject gameObject = new GameObject("First Person Legs");
			gameObject.transform.SetParent(sourceRoot.parent, worldPositionStays: false);
			legsMount = gameObject.transform;
			cloneRoot = UnityEngine.Object.Instantiate(sourceRoot.gameObject, gameObject.transform, worldPositionStays: false).transform;
			cloneRoot.name = sourceRoot.name;
			MonoBehaviour[] componentsInChildren = cloneRoot.GetComponentsInChildren<MonoBehaviour>(includeInactive: true);
			foreach (MonoBehaviour obj in componentsInChildren)
			{
				obj.enabled = false;
				UnityEngine.Object.DestroyImmediate(obj);
			}
			Joint[] componentsInChildren2 = cloneRoot.GetComponentsInChildren<Joint>(includeInactive: true);
			for (int i = 0; i < componentsInChildren2.Length; i++)
			{
				UnityEngine.Object.Destroy(componentsInChildren2[i]);
			}
			Component[] componentsInChildren3 = cloneRoot.GetComponentsInChildren<Component>(includeInactive: true);
			foreach (Component component in componentsInChildren3)
			{
				if (!(component is Transform) && !(component is Joint) && !(component is MonoBehaviour))
				{
					UnityEngine.Object.Destroy(component);
				}
			}
			sourceBones = sourceRoot.GetComponentsInChildren<Transform>(includeInactive: true);
			cloneBones = cloneRoot.GetComponentsInChildren<Transform>(includeInactive: true);
			if (cloneBones.Length != sourceBones.Length)
			{
				Debug.LogWarning("FirstPersonLegsRig: skeleton clone mismatch; no legs.", this);
				UnityEngine.Object.Destroy(gameObject);
				return;
			}
			Transform[] bones = skinnedMeshRenderer.bones;
			Transform[] array = new Transform[bones.Length];
			for (int j = 0; j < bones.Length; j++)
			{
				int num = Array.IndexOf(sourceBones, bones[j]);
				if (num < 0)
				{
					Debug.LogWarning("FirstPersonLegsRig: a body bone had no clone; no legs.", this);
					UnityEngine.Object.Destroy(gameObject);
					return;
				}
				array[j] = cloneBones[num];
			}
			GameObject gameObject2 = new GameObject("Legs Mesh");
			gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
			legsRenderer = gameObject2.AddComponent<SkinnedMeshRenderer>();
			legsRenderer.sharedMesh = skinnedMeshRenderer.sharedMesh;
			legsRenderer.bones = array;
			int num2 = ((skinnedMeshRenderer.rootBone != null) ? Array.IndexOf(sourceBones, skinnedMeshRenderer.rootBone) : (-1));
			legsRenderer.rootBone = ((num2 >= 0) ? cloneBones[num2] : cloneRoot);
			legsRenderer.updateWhenOffscreen = false;
			legsRenderer.localBounds = new Bounds(Vector3.zero, Vector3.one * 6f);
			legsRenderer.shadowCastingMode = ShadowCastingMode.Off;
			legsSourceRenderer = skinnedMeshRenderer;
			ApplyDoubleSidedMaterials();
			legsRenderer.enabled = false;
			shoesMesh = BuildShoesOnlyMesh(skinnedMeshRenderer, componentInChildren);
			if (shoesMesh != null)
			{
				legsRenderer.sharedMesh = shoesMesh;
				collapsedSpine = null;
			}
			else
			{
				Transform boneTransform = componentInChildren.GetBoneTransform(HumanBodyBones.Spine);
				int num3 = ((boneTransform != null) ? Array.IndexOf(sourceBones, boneTransform) : (-1));
				collapsedSpine = ((num3 >= 0) ? cloneBones[num3] : null);
				if (collapsedSpine == null)
				{
					Debug.LogWarning("FirstPersonLegsRig: no spine bone resolved; no legs.", this);
					UnityEngine.Object.Destroy(gameObject);
					legsRenderer = null;
					return;
				}
			}
			int num4 = LayerMask.NameToLayer("OwnerFirstPersonFeet");
			if (num4 < 0)
			{
				num4 = base.gameObject.layer;
			}
			if (num4 >= 0)
			{
				Transform[] componentsInChildren4 = legsMount.GetComponentsInChildren<Transform>(includeInactive: true);
				for (int i = 0; i < componentsInChildren4.Length; i++)
				{
					componentsInChildren4[i].gameObject.layer = num4;
				}
				if (player != null && player.ViewCamera != null)
				{
					player.ViewCamera.cullingMask |= 1 << num4;
				}
			}
			HumanBodyBones[] array2 = new HumanBodyBones[2]
			{
				HumanBodyBones.LeftFoot,
				HumanBodyBones.RightFoot
			};
			foreach (HumanBodyBones humanBoneId in array2)
			{
				Transform boneTransform2 = componentInChildren.GetBoneTransform(humanBoneId);
				int num5 = ((boneTransform2 != null) ? Array.IndexOf(sourceBones, boneTransform2) : (-1));
				if (num5 >= 0 && cloneBones[num5] != null)
				{
					cloneBones[num5].localScale = Vector3.one * shoeScale;
				}
			}
			posePrimed = false;
		}

		private void ApplyDoubleSidedMaterials()
		{
			if (legsRenderer == null || legsSourceRenderer == null)
			{
				return;
			}
			DestroyMaterialCopies();
			Material[] sharedMaterials = legsSourceRenderer.sharedMaterials;
			legsSourceMaterialAtCopy = legsSourceRenderer.sharedMaterial;
			legsMaterialCopies = new Material[sharedMaterials.Length];
			for (int i = 0; i < sharedMaterials.Length; i++)
			{
				if (!(sharedMaterials[i] == null))
				{
					legsMaterialCopies[i] = new Material(sharedMaterials[i])
					{
						name = sharedMaterials[i].name + " (First Person Legs)"
					};
					if (legsMaterialCopies[i].HasProperty("_Cull"))
					{
						legsMaterialCopies[i].SetFloat("_Cull", 0f);
					}
				}
			}
			legsRenderer.sharedMaterials = legsMaterialCopies;
		}

		private void DestroyMaterialCopies()
		{
			if (legsMaterialCopies == null)
			{
				return;
			}
			Material[] array = legsMaterialCopies;
			foreach (Material material in array)
			{
				if (material != null)
				{
					UnityEngine.Object.Destroy(material);
				}
			}
			legsMaterialCopies = null;
		}

		private static Mesh BuildShoesOnlyMesh(SkinnedMeshRenderer source, Animator animator)
		{
			try
			{
				Mesh sharedMesh = source.sharedMesh;
				if (!sharedMesh.isReadable)
				{
					Debug.LogWarning("FirstPersonLegsRig: body mesh is not CPU-readable - enable Read/Write on the character FBX for shoes-only trimming. Falling back to hips-down legs.", source);
					return null;
				}
				BoneWeight[] boneWeights = sharedMesh.boneWeights;
				if (boneWeights == null || boneWeights.Length == 0)
				{
					return null;
				}
				bool[] array = new bool[boneWeights.Length];
				bool flag = false;
				Color32[] colors = sharedMesh.colors32;
				if (colors != null && colors.Length == array.Length)
				{
					for (int i = 0; i < colors.Length; i++)
					{
						Color32 color = colors[i];
						flag |= (array[i] = color.r == 176 && color.g == 0 && color.b == 0);
					}
				}
				if (!flag)
				{
					Transform[] bones = source.bones;
					HashSet<int> hashSet = new HashSet<int>();
					HumanBodyBones[] array2 = new HumanBodyBones[4]
					{
						HumanBodyBones.LeftFoot,
						HumanBodyBones.RightFoot,
						HumanBodyBones.LeftToes,
						HumanBodyBones.RightToes
					};
					foreach (HumanBodyBones humanBoneId in array2)
					{
						Transform boneTransform = animator.GetBoneTransform(humanBoneId);
						if (!(boneTransform == null))
						{
							int num = Array.IndexOf(bones, boneTransform);
							if (num >= 0)
							{
								hashSet.Add(num);
							}
						}
					}
					if (hashSet.Count == 0)
					{
						return null;
					}
					for (int k = 0; k < boneWeights.Length; k++)
					{
						BoneWeight boneWeight = boneWeights[k];
						float num2 = 0f;
						if (hashSet.Contains(boneWeight.boneIndex0))
						{
							num2 += boneWeight.weight0;
						}
						if (hashSet.Contains(boneWeight.boneIndex1))
						{
							num2 += boneWeight.weight1;
						}
						if (hashSet.Contains(boneWeight.boneIndex2))
						{
							num2 += boneWeight.weight2;
						}
						if (hashSet.Contains(boneWeight.boneIndex3))
						{
							num2 += boneWeight.weight3;
						}
						array[k] = num2 >= 0.3f;
					}
				}
				Mesh mesh = UnityEngine.Object.Instantiate(sharedMesh);
				mesh.name = sharedMesh.name + " (Shoes Only)";
				int num3 = 0;
				List<int>[] array3 = new List<int>[sharedMesh.subMeshCount];
				for (int l = 0; l < sharedMesh.subMeshCount; l++)
				{
					int[] triangles = sharedMesh.GetTriangles(l);
					List<int> list = new List<int>(1024);
					for (int m = 0; m < triangles.Length; m += 3)
					{
						if (array[triangles[m]] && array[triangles[m + 1]] && array[triangles[m + 2]])
						{
							list.Add(triangles[m]);
							list.Add(triangles[m + 1]);
							list.Add(triangles[m + 2]);
						}
					}
					array3[l] = list;
					num3 += list.Count;
				}
				if (num3 == 0)
				{
					UnityEngine.Object.Destroy(mesh);
					return null;
				}
				int num4 = SealShoeOpenings(sharedMesh.vertices, array3);
				for (int n = 0; n < array3.Length; n++)
				{
					mesh.SetTriangles(array3[n], n, calculateBounds: false);
				}
				if (num4 == 0)
				{
					Debug.LogWarning("FirstPersonLegsRig: shoe trim found no sealable cuff boundary; the source mesh may have changed.", source);
				}
				return mesh;
			}
			catch (Exception ex)
			{
				Debug.LogWarning("FirstPersonLegsRig: shoes-only trim failed, falling back to hips-down. " + ex.Message);
				return null;
			}
		}

		private static int SealShoeOpenings(Vector3[] vertices, List<int>[] submeshes)
		{
			if (vertices == null || vertices.Length == 0 || submeshes == null)
			{
				return 0;
			}
			int num = 0;
			foreach (List<int> list in submeshes)
			{
				if (list == null || list.Count < 3)
				{
					continue;
				}
				Dictionary<ulong, int> dictionary = new Dictionary<ulong, int>();
				Dictionary<ulong, BoundaryEdge> dictionary2 = new Dictionary<ulong, BoundaryEdge>();
				for (int j = 0; j + 2 < list.Count; j += 3)
				{
					CountBoundaryEdge(list[j], list[j + 1], dictionary, dictionary2);
					CountBoundaryEdge(list[j + 1], list[j + 2], dictionary, dictionary2);
					CountBoundaryEdge(list[j + 2], list[j], dictionary, dictionary2);
				}
				HashSet<ulong> hashSet = new HashSet<ulong>();
				Dictionary<int, List<int>> dictionary3 = new Dictionary<int, List<int>>();
				foreach (KeyValuePair<ulong, int> item2 in dictionary)
				{
					if (item2.Value == 1)
					{
						hashSet.Add(item2.Key);
						BoundaryEdge boundaryEdge = dictionary2[item2.Key];
						AddBoundaryNeighbour(dictionary3, boundaryEdge.A, boundaryEdge.B);
						AddBoundaryNeighbour(dictionary3, boundaryEdge.B, boundaryEdge.A);
					}
				}
				while (hashSet.Count > 0)
				{
					ulong num2 = 0uL;
					using (HashSet<ulong>.Enumerator enumerator2 = hashSet.GetEnumerator())
					{
						if (enumerator2.MoveNext())
						{
							num2 = enumerator2.Current;
						}
					}
					BoundaryEdge boundaryEdge2 = dictionary2[num2];
					List<int> list2 = new List<int> { boundaryEdge2.A, boundaryEdge2.B };
					hashSet.Remove(num2);
					int num3 = boundaryEdge2.A;
					int num4 = boundaryEdge2.B;
					bool flag = false;
					for (int k = 0; k < 512; k++)
					{
						if (!dictionary3.TryGetValue(num4, out var value))
						{
							break;
						}
						int num5 = -1;
						for (int l = 0; l < value.Count; l++)
						{
							int num6 = value[l];
							if (num6 != num3)
							{
								ulong item = MakeBoundaryEdgeKey(num4, num6);
								if (hashSet.Contains(item))
								{
									num5 = num6;
									hashSet.Remove(item);
									break;
								}
							}
						}
						if (num5 < 0)
						{
							break;
						}
						if (num5 == list2[0])
						{
							flag = true;
							break;
						}
						list2.Add(num5);
						num3 = num4;
						num4 = num5;
					}
					if (flag && IsShoeOpeningLoop(vertices, list2))
					{
						for (int m = 1; m + 1 < list2.Count; m++)
						{
							list.Add(list2[0]);
							list.Add(list2[m]);
							list.Add(list2[m + 1]);
						}
						num++;
					}
				}
			}
			return num;
		}

		private static bool IsShoeOpeningLoop(Vector3[] vertices, List<int> loop)
		{
			if (loop == null || loop.Count < 3 || loop.Count > 128)
			{
				return false;
			}
			Bounds bounds = new Bounds(vertices[loop[0]], Vector3.zero);
			for (int i = 1; i < loop.Count; i++)
			{
				bounds.Encapsulate(vertices[loop[i]]);
			}
			float num = Mathf.Max(bounds.size.x, bounds.size.z);
			float num2 = Mathf.Min(bounds.size.x, bounds.size.z);
			if (num >= 0.025f && num <= 0.65f && num2 >= 0.012f)
			{
				return bounds.size.y <= Mathf.Max(0.045f, num * 0.35f);
			}
			return false;
		}

		private static void CountBoundaryEdge(int a, int b, Dictionary<ulong, int> counts, Dictionary<ulong, BoundaryEdge> edges)
		{
			ulong key = MakeBoundaryEdgeKey(a, b);
			counts.TryGetValue(key, out var value);
			counts[key] = value + 1;
			if (!edges.ContainsKey(key))
			{
				edges.Add(key, new BoundaryEdge(a, b));
			}
		}

		private static void AddBoundaryNeighbour(Dictionary<int, List<int>> neighbours, int from, int to)
		{
			if (!neighbours.TryGetValue(from, out var value))
			{
				value = new List<int>(2);
				neighbours.Add(from, value);
			}
			value.Add(to);
		}

		private static ulong MakeBoundaryEdgeKey(int a, int b)
		{
			int num = Mathf.Min(a, b);
			uint num2 = (uint)Mathf.Max(a, b);
			return ((ulong)(uint)num << 32) | num2;
		}

		private void OnDestroy()
		{
			DestroyMaterialCopies();
			if (shoesMesh != null)
			{
				UnityEngine.Object.Destroy(shoesMesh);
				shoesMesh = null;
			}
		}

		private SkinnedMeshRenderer FindBodyRenderer()
		{
			Transform transform = ((player.ViewCamera != null) ? player.ViewCamera.transform : null);
			SkinnedMeshRenderer skinnedMeshRenderer = null;
			SkinnedMeshRenderer[] componentsInChildren = player.GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true);
			foreach (SkinnedMeshRenderer skinnedMeshRenderer2 in componentsInChildren)
			{
				if (!(skinnedMeshRenderer2 == null) && !(skinnedMeshRenderer2.sharedMesh == null) && !(skinnedMeshRenderer2.gameObject.name == "Crew Arms") && (!(transform != null) || !skinnedMeshRenderer2.transform.IsChildOf(transform)) && (!(legsMount != null) || !skinnedMeshRenderer2.transform.IsChildOf(legsMount)) && (!(cloneRoot != null) || !skinnedMeshRenderer2.transform.IsChildOf(cloneRoot)) && (skinnedMeshRenderer == null || skinnedMeshRenderer2.bones.Length > skinnedMeshRenderer.bones.Length))
				{
					skinnedMeshRenderer = skinnedMeshRenderer2;
				}
			}
			return skinnedMeshRenderer;
		}

		private static Transform FindCommonSkeletonRoot(SkinnedMeshRenderer source)
		{
			Transform transform = ((source.rootBone != null) ? source.rootBone : null);
			Transform[] bones = source.bones;
			for (int i = 0; i < bones.Length; i++)
			{
				if (!(transform != null))
				{
					break;
				}
				Transform transform2 = bones[i];
				if (!(transform2 == null))
				{
					while (transform != null && !(transform2 == transform) && !transform2.IsChildOf(transform))
					{
						transform = transform.parent;
					}
				}
			}
			return transform;
		}
	}
}
