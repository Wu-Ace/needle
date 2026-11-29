using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class PigGrazingRig
	{
		private static readonly Dictionary<(Mesh, Matrix4x4), Mesh> Skins = new Dictionary<(Mesh, Matrix4x4), Mesh>();

		private readonly Transform head;

		private readonly PigWalkingRig walking;

		private PigGrazingRig(Transform head, PigWalkingRig walking)
		{
			this.head = head;
			this.walking = walking;
		}

		internal void SetPitch(float degrees)
		{
			head.localRotation = Quaternion.Euler(degrees, 0f, 0f);
		}

		internal void UpdateWalk(bool moving, bool reset, float deltaTime)
		{
			walking.Update(moving, reset, deltaTime);
		}

		private static void EmitFootstep(int leg, RaycastHit contact)
		{
			if (Application.isPlaying)
			{
				FootstepDust.Emit(contact.point, contact.normal, FootstepDust.ClassifySurface(contact.collider), crouched: false);
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetCache()
		{
			foreach (Mesh value in Skins.Values)
			{
				if (value != null)
				{
					Object.Destroy(value);
				}
			}
			Skins.Clear();
		}

		internal static PigGrazingRig Create(Transform visual)
		{
			if (visual == null)
			{
				return null;
			}
			MeshFilter[] componentsInChildren = visual.GetComponentsInChildren<MeshFilter>(includeInactive: true);
			Bounds bounds = default;
			bool flag = false;
			List<Vector3> list = new List<Vector3>();
			MeshFilter[] array = componentsInChildren;
			foreach (MeshFilter meshFilter in array)
			{
				if (meshFilter.sharedMesh == null || !meshFilter.sharedMesh.isReadable)
				{
					continue;
				}
				Matrix4x4 matrix4x = visual.worldToLocalMatrix * meshFilter.transform.localToWorldMatrix;
				Vector3[] vertices = meshFilter.sharedMesh.vertices;
				foreach (Vector3 point in vertices)
				{
					Vector3 vector = matrix4x.MultiplyPoint3x4(point);
					list.Add(vector);
					if (!flag)
					{
						bounds = new Bounds(vector, Vector3.zero);
						flag = true;
					}
					else
					{
						bounds.Encapsulate(vector);
					}
				}
			}
			if (!flag)
			{
				return null;
			}
			Transform transform = new GameObject("Pig rest joint").transform;
			transform.SetParent(visual, worldPositionStays: false);
			Transform transform2 = new GameObject("Pig grazing head joint").transform;
			transform2.SetParent(transform, worldPositionStays: false);
			transform2.localPosition = new Vector3(bounds.center.x, Mathf.Lerp(bounds.min.y, bounds.max.y, 0.66f), Mathf.Lerp(bounds.min.z, bounds.max.z, 0.66f));
			PigWalkingRig pigWalkingRig = new PigWalkingRig(visual, transform, transform2, bounds, list);
			pigWalkingRig.FootPlanted += EmitFootstep;
			Transform[] bones = pigWalkingRig.Bones;
			array = componentsInChildren;
			foreach (MeshFilter meshFilter2 in array)
			{
				Mesh sharedMesh = meshFilter2.sharedMesh;
				MeshRenderer component = meshFilter2.GetComponent<MeshRenderer>();
				if (sharedMesh == null || !sharedMesh.isReadable || component == null)
				{
					continue;
				}
				Matrix4x4 item = transform.worldToLocalMatrix * meshFilter2.transform.localToWorldMatrix;
				(Mesh, Matrix4x4) key = (sharedMesh, item);
				if (!Skins.TryGetValue(key, out var value) || value == null)
				{
					value = Object.Instantiate(sharedMesh);
					value.name = sharedMesh.name + " grazing skin";
					value.hideFlags = HideFlags.HideAndDontSave;
					Vector3[] vertices2 = sharedMesh.vertices;
					Vector3[] normals = sharedMesh.normals;
					Vector4[] tangents = sharedMesh.tangents;
					BoneWeight[] array2 = new BoneWeight[vertices2.Length];
					Bounds bounds2 = new Bounds(item.MultiplyPoint3x4(vertices2[0]), Vector3.zero);
					Matrix4x4 transpose = item.inverse.transpose;
					Quaternion quaternion = Quaternion.Euler(43f, 0f, 0f);
					for (int k = 0; k < vertices2.Length; k++)
					{
						Vector3 vector2 = (vertices2[k] = item.MultiplyPoint3x4(vertices2[k]));
						if (k < normals.Length)
						{
							normals[k] = transpose.MultiplyVector(normals[k]).normalized;
						}
						if (k < tangents.Length)
						{
							Vector3 normalized = item.MultiplyVector(tangents[k]).normalized;
							tangents[k] = new Vector4(normalized.x, normalized.y, normalized.z, tangents[k].w);
						}
						float t = PigGrazingMotion.HeadWeight(vector2, bounds);
						array2[k] = pigWalkingRig.Weights(vector2);
						Vector3 b = transform2.localPosition + quaternion * (vector2 - transform2.localPosition);
						bounds2.Encapsulate(vector2);
						bounds2.Encapsulate(Vector3.Lerp(vector2, b, t));
					}
					bounds2.Expand(new Vector3(0.2f, 0.25f, 0.5f));
					value.vertices = vertices2;
					value.normals = normals;
					value.tangents = tangents;
					value.boneWeights = array2;
					Matrix4x4[] array3 = new Matrix4x4[bones.Length];
					for (int l = 0; l < bones.Length; l++)
					{
						array3[l] = bones[l].worldToLocalMatrix * transform.localToWorldMatrix;
					}
					value.bindposes = array3;
					value.bounds = bounds2;
					Skins[key] = value;
				}
				GameObject gameObject = new GameObject("Grazing surface");
				gameObject.layer = meshFilter2.gameObject.layer;
				gameObject.transform.SetParent(visual, worldPositionStays: false);
				SkinnedMeshRenderer skinnedMeshRenderer = gameObject.AddComponent<SkinnedMeshRenderer>();
				skinnedMeshRenderer.sharedMesh = value;
				skinnedMeshRenderer.sharedMaterials = component.sharedMaterials;
				skinnedMeshRenderer.bones = bones;
				skinnedMeshRenderer.rootBone = transform;
				skinnedMeshRenderer.localBounds = value.bounds;
				skinnedMeshRenderer.quality = SkinQuality.Bone4;
				skinnedMeshRenderer.shadowCastingMode = component.shadowCastingMode;
				skinnedMeshRenderer.receiveShadows = component.receiveShadows;
				skinnedMeshRenderer.lightProbeUsage = component.lightProbeUsage;
				skinnedMeshRenderer.reflectionProbeUsage = component.reflectionProbeUsage;
				skinnedMeshRenderer.renderingLayerMask = component.renderingLayerMask;
				skinnedMeshRenderer.enabled = component.enabled;
				component.enabled = false;
			}
			return new PigGrazingRig(transform2, pigWalkingRig);
		}
	}
}
