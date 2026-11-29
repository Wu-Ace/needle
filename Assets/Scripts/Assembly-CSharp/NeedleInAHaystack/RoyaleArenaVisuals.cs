using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class RoyaleArenaVisuals : MonoBehaviour
	{
		private const float BeamHeight = 40f;

		private const float BeamWidth = 0.35f;

		private static readonly Color GoldColour = new Color(1f, 0.78f, 0.2f, 0.8f);

		private Material material;

		private Mesh beamMesh;

		private const float HolderMarkerHeight = 2.4f;

		private Transform marker;

		private MeshRenderer markerRenderer;

		private MaterialPropertyBlock block;

		private readonly List<(Transform beam, MeshRenderer renderer, float started)> sparkles = new List<(Transform, MeshRenderer, float)>();

		internal void Present(HaystackDirector director, RoyaleMatchState match)
		{
			EnsureBuilt();
			if (marker == null)
			{
				return;
			}
			bool flag = false;
			float num = 3f;
			if (match.PhaseValue == RoyalePhase.Playing && match.NeedleStateValue == RoyaleNeedleState.Held && TryHolderPosition(director, match.NeedleHolder, out var position))
			{
				marker.position = position + Vector3.up * 2.4f;
				flag = true;
				if (match.NeedleHeldSince > 0.0)
				{
					num = 9f;
				}
			}
			if (marker.gameObject.activeSelf != flag)
			{
				marker.gameObject.SetActive(flag);
			}
			if (flag)
			{
				Tint(markerRenderer, GoldColour, 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * num));
			}
			for (int num2 = sparkles.Count - 1; num2 >= 0; num2--)
			{
				(Transform, MeshRenderer, float) tuple = sparkles[num2];
				float num3 = Time.unscaledTime - tuple.Item3;
				if (num3 > 3f || tuple.Item1 == null)
				{
					if (tuple.Item1 != null)
					{
						UnityEngine.Object.Destroy(tuple.Item1.gameObject);
					}
					sparkles.RemoveAt(num2);
				}
				else
				{
					Tint(tuple.Item2, GoldColour, 1f - num3 / 3f);
				}
			}
		}

		internal void Sparkle(Vector3 at, bool wide)
		{
			EnsureBuilt();
			if (!(beamMesh == null))
			{
				Transform transform = Part("Royale find beam", beamMesh, out var renderer);
				transform.position = at;
				transform.localScale = new Vector3(wide ? 2.4f : 1f, 1f, wide ? 2.4f : 1f);
				sparkles.Add((transform, renderer, Time.unscaledTime));
			}
		}

		private void EnsureBuilt()
		{
			if (!(material != null))
			{
				Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
				if (shader == null)
				{
					shader = Shader.Find("Sprites/Default");
				}
				if (!(shader == null))
				{
					material = new Material(shader)
					{
						name = "Royale needle beam",
						hideFlags = HideFlags.HideAndDontSave
					};
					material.SetColor("_BaseColor", Color.white);
					material.SetFloat("_Surface", 1f);
					material.SetInt("_SrcBlend", 5);
					material.SetInt("_DstBlend", 1);
					material.SetInt("_ZWrite", 0);
					material.SetFloat("_Cull", 0f);
					material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
					material.renderQueue = 3000;
					block = new MaterialPropertyBlock();
					beamMesh = BuildBeam(12, 0.35f, 40f);
					marker = Part("Royale needle marker", beamMesh, out markerRenderer);
					marker.localScale = new Vector3(2f, 1f, 2f);
					marker.gameObject.SetActive(value: false);
				}
			}
		}

		private static bool TryHolderPosition(HaystackDirector director, ulong holder, out Vector3 position)
		{
			position = default;
			NetworkManager networkManager = ((director != null) ? director.NetworkManager : null);
			if (networkManager == null || networkManager.SpawnManager == null || holder == ulong.MaxValue || holder == networkManager.LocalClientId)
			{
				return false;
			}
			NetworkObject playerNetworkObject = networkManager.SpawnManager.GetPlayerNetworkObject(holder);
			if (playerNetworkObject == null || !playerNetworkObject.IsSpawned)
			{
				return false;
			}
			position = playerNetworkObject.transform.position;
			if (float.IsFinite(position.x) && float.IsFinite(position.y))
			{
				return float.IsFinite(position.z);
			}
			return false;
		}

		private Transform Part(string name, Mesh mesh, out MeshRenderer renderer)
		{
			GameObject gameObject = new GameObject(name)
			{
				hideFlags = HideFlags.DontSaveInEditor
			};
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
			renderer = gameObject.AddComponent<MeshRenderer>();
			renderer.sharedMaterial = material;
			renderer.shadowCastingMode = ShadowCastingMode.Off;
			renderer.receiveShadows = false;
			renderer.lightProbeUsage = LightProbeUsage.Off;
			renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
			return gameObject.transform;
		}

		private void Tint(Renderer renderer, Color colour, float strength)
		{
			if (!(renderer == null))
			{
				colour.a *= Mathf.Clamp01(strength);
				block.SetColor("_BaseColor", colour);
				renderer.SetPropertyBlock(block);
			}
		}

		private static Mesh BuildBeam(int segments, float radius, float height)
		{
			Vector3[] array = new Vector3[(segments + 1) * 2];
			Color[] array2 = new Color[array.Length];
			Vector2[] array3 = new Vector2[array.Length];
			int[] array4 = new int[segments * 6];
			for (int i = 0; i <= segments; i++)
			{
				float f = (float)i * MathF.PI * 2f / (float)segments;
				array[i * 2 + 1] = (array[i * 2] = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * radius) + Vector3.up * height;
				array2[i * 2] = Color.white;
				array2[i * 2 + 1] = new Color(1f, 1f, 1f, 0f);
				array3[i * 2] = new Vector2((float)i / (float)segments, 0f);
				array3[i * 2 + 1] = new Vector2((float)i / (float)segments, 1f);
				if (i != segments)
				{
					int num = i * 6;
					int num2 = (array4[num] = i * 2);
					array4[num + 1] = num2 + 1;
					array4[num + 2] = num2 + 2;
					array4[num + 3] = num2 + 1;
					array4[num + 4] = num2 + 3;
					array4[num + 5] = num2 + 2;
				}
			}
			Mesh mesh = new Mesh();
			mesh.name = "Royale beam";
			mesh.hideFlags = HideFlags.HideAndDontSave;
			mesh.vertices = array;
			mesh.colors = array2;
			mesh.uv = array3;
			mesh.triangles = array4;
			mesh.RecalculateBounds();
			return mesh;
		}

		private void OnDestroy()
		{
			if (material != null)
			{
				UnityEngine.Object.Destroy(material);
			}
			if (beamMesh != null)
			{
				UnityEngine.Object.Destroy(beamMesh);
			}
		}
	}
}
