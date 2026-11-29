using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class PhysicsHayRareGlints : MonoBehaviour
	{
		private const float StrawLength = 0.36f;

		private const float StrawWidth = 0.024f;

		private const float Lift = 0.035f;

		private readonly List<MeshRenderer> straws = new List<MeshRenderer>();

		private readonly Dictionary<HayRarity, Material> materials = new Dictionary<HayRarity, Material>();

		private Mesh mesh;

		private Color gold = new Color(1f, 0.69f, 0.08f);

		private Color lapis = new Color(0.08f, 0.3f, 0.88f);

		private Color diamond = new Color(0.36f, 0.95f, 1f);

		internal const float DayBrightness = 1.5f;

		internal const float NightBrightness = 0.28f;

		private float appliedBrightness = 1.5f;

		public void Configure(Color goldColour, Color lapisColour, Color diamondColour)
		{
			gold = goldColour;
			lapis = lapisColour;
			diamond = diamondColour;
			foreach (Material value in materials.Values)
			{
				if (value != null)
				{
					Object.Destroy(value);
				}
			}
			materials.Clear();
		}

		public void Show(IReadOnlyList<Vector4> glints)
		{
			int num = glints?.Count ?? 0;
			while (straws.Count < num)
			{
				straws.Add(CreateStraw(straws.Count));
			}
			for (int i = 0; i < straws.Count; i++)
			{
				bool flag = i < num;
				if (straws[i].gameObject.activeSelf != flag)
				{
					straws[i].gameObject.SetActive(flag);
				}
				if (flag)
				{
					Vector4 vector = glints[i];
					HayRarity rarity = (HayRarity)Mathf.Clamp(Mathf.RoundToInt(vector.w), 1, 3);
					float y = (uint)((Mathf.RoundToInt(vector.x * 97f) * 73856093) ^ (Mathf.RoundToInt(vector.z * 97f) * 19349663)) % 360u;
					straws[i].transform.SetPositionAndRotation(new Vector3(vector.x, vector.y + 0.035f, vector.z), Quaternion.Euler(0f, y, 0f) * Quaternion.Euler(-16f, 0f, 0f));
					straws[i].sharedMaterial = MaterialFor(rarity);
				}
			}
		}

		private MeshRenderer CreateStraw(int index)
		{
			if ((object)mesh == null)
			{
				mesh = BuildMesh();
			}
			GameObject gameObject = new GameObject("Rare hay glint " + index)
			{
				hideFlags = (HideFlags.HideInHierarchy | HideFlags.DontSaveInEditor)
			};
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
			meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
			meshRenderer.receiveShadows = false;
			gameObject.SetActive(value: false);
			return meshRenderer;
		}

		private static Mesh BuildMesh()
		{
			float num = 0.012f;
			float z = 0.36f;
			Vector3[] vertices = new Vector3[8]
			{
				new Vector3(0f - num, 0f, 0f),
				new Vector3(num, 0f, 0f),
				new Vector3(num, 2f * num, 0f),
				new Vector3(0f - num, 2f * num, 0f),
				new Vector3(0f - num, 0f, z),
				new Vector3(num, 0f, z),
				new Vector3(num, 2f * num, z),
				new Vector3(0f - num, 2f * num, z)
			};
			int[] triangles = new int[36]
			{
				0, 2, 1, 0, 3, 2, 4, 5, 6, 4,
				6, 7, 0, 1, 5, 0, 5, 4, 3, 7,
				6, 3, 6, 2, 0, 4, 7, 0, 7, 3,
				1, 2, 6, 1, 6, 5
			};
			Mesh obj = new Mesh();
			obj.name = "Rare hay glint";
			obj.hideFlags = HideFlags.HideAndDontSave;
			obj.vertices = vertices;
			obj.triangles = triangles;
			obj.RecalculateNormals();
			obj.RecalculateBounds();
			return obj;
		}

		private Color ColourOf(HayRarity rarity, float brightness)
		{
			Color result = rarity switch
			{
				HayRarity.Lapis => lapis, 
				HayRarity.Diamond => diamond, 
				_ => gold, 
			} * brightness;
			result.a = 1f;
			return result;
		}

		internal static float BrightnessAt(float night)
		{
			return Mathf.Lerp(1.5f, 0.28f, Mathf.Clamp01(night));
		}

		private void Update()
		{
			float num = BrightnessAt(ProceduralCampaignLevel.CurrentNightAmount);
			if (Mathf.Abs(num - appliedBrightness) < 0.01f)
			{
				return;
			}
			appliedBrightness = num;
			foreach (KeyValuePair<HayRarity, Material> material in materials)
			{
				if (material.Value != null)
				{
					material.Value.SetColor("_BaseColor", ColourOf(material.Key, num));
				}
			}
		}

		private Material MaterialFor(HayRarity rarity)
		{
			if (materials.TryGetValue(rarity, out var value) && value != null)
			{
				return value;
			}
			Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
			if (shader == null)
			{
				return null;
			}
			value = new Material(shader)
			{
				hideFlags = HideFlags.HideAndDontSave
			};
			value.SetColor("_BaseColor", ColourOf(rarity, appliedBrightness));
			materials[rarity] = value;
			return value;
		}

		private void OnDestroy()
		{
			foreach (Material value in materials.Values)
			{
				if (value != null)
				{
					Object.Destroy(value);
				}
			}
			materials.Clear();
			if (mesh != null)
			{
				Object.Destroy(mesh);
			}
		}
	}
}
