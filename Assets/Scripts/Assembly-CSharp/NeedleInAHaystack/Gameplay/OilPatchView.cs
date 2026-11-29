using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class OilPatchView : MonoBehaviour
	{
		private const int Segments = 48;

		private const float UvScale = 0.5f;

		private const float BeaconHeight = 14f;

		private const float BeaconWidth = 0.35f;

		private const float GooLift = 0.06f;

		private const float GooSwell = 0.018f;

		private const float SoakLift = 0.03f;

		private static readonly float[] GooRings = new float[5] { 0.22f, 0.45f, 0.65f, 0.82f, 1f };

		private static readonly Vector2[] LipProfile = new Vector2[7]
		{
			new Vector2(0.86f, 0f),
			new Vector2(0.94f, 0.07f),
			new Vector2(1f, 0.105f),
			new Vector2(1.06f, 0.12f),
			new Vector2(1.14f, 0.085f),
			new Vector2(1.24f, 0.035f),
			new Vector2(1.34f, -0.02f)
		};

		private const int LipTarBands = 3;

		private static readonly Color Tar = new Color(0.05f, 0.045f, 0.05f);

		private static readonly Color WetEarth = new Color(0.12f, 0.095f, 0.075f);

		private static readonly Color Soak = new Color(0.025f, 0.02f, 0.018f);

		private static readonly Color GooShallow = new Color(0.04f, 0.036f, 0.045f);

		private static readonly Color GooDeep = new Color(0.012f, 0.01f, 0.014f);

		private static Material gooMaterial;

		private static Material soakMaterial;

		private static Material tarLipMaterial;

		private static Material earthLipMaterial;

		private static readonly List<OilPatchView> live = new List<OilPatchView>();

		private readonly List<Vector4> shown = new List<Vector4>();

		private readonly List<GameObject> patches = new List<GameObject>();

		private readonly List<GameObject> beacons = new List<GameObject>();

		private readonly List<Mesh> meshes = new List<Mesh>();

		private HaystackDirector director;

		private bool dirty;

		private bool beaconsShown;

		private float nextBeaconCheck;

		internal int PatchCount => patches.Count;

		internal void Configure(HaystackDirector owner)
		{
			director = owner;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			gooMaterial = null;
			soakMaterial = null;
			tarLipMaterial = null;
			earthLipMaterial = null;
			live.Clear();
		}

		private void OnEnable()
		{
			if (!live.Contains(this))
			{
				live.Add(this);
			}
		}

		private void OnDisable()
		{
			live.Remove(this);
		}

		internal static bool ContainsFootContact(Vector3 point)
		{
			for (int i = 0; i < live.Count; i++)
			{
				if (live[i] != null && OilSprinklerPolicy.InAnyPool(live[i].shown, point))
				{
					return true;
				}
			}
			return false;
		}

		private void Update()
		{
			if (Time.unscaledTime < nextBeaconCheck)
			{
				return;
			}
			nextBeaconCheck = Time.unscaledTime + 0.25f;
			NetworkManager singleton = NetworkManager.Singleton;
			bool flag = director != null && director.IsSpawned && singleton != null && singleton.IsClient && director.GetEquippedTool(singleton.LocalClientId) == HayTool.OilPump;
			if (flag == beaconsShown)
			{
				return;
			}
			beaconsShown = flag;
			foreach (GameObject beacon in beacons)
			{
				if (beacon != null)
				{
					beacon.SetActive(flag);
				}
			}
		}

		internal void Show(IReadOnlyList<Vector4> list)
		{
			shown.Clear();
			if (list != null)
			{
				for (int i = 0; i < list.Count; i++)
				{
					shown.Add(list[i]);
				}
			}
			dirty = true;
		}

		private void LateUpdate()
		{
			if (dirty)
			{
				dirty = false;
				Clear();
				for (int i = 0; i < shown.Count; i++)
				{
					patches.Add(Build(shown[i], i));
				}
			}
		}

		private void OnDestroy()
		{
			Clear();
		}

		private void Clear()
		{
			foreach (GameObject patch in patches)
			{
				if (patch != null)
				{
					UnityEngine.Object.Destroy(patch);
				}
			}
			foreach (Mesh mesh in meshes)
			{
				if (mesh != null)
				{
					UnityEngine.Object.Destroy(mesh);
				}
			}
			patches.Clear();
			meshes.Clear();
			beacons.Clear();
		}

		private GameObject Build(Vector4 patch, int index)
		{
			GameObject gameObject = new GameObject("Oil patch " + index);
			gameObject.SetActive(value: false);
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			Vector3 position = new Vector3(patch.x, patch.y, patch.z);
			gameObject.transform.SetPositionAndRotation(position, Quaternion.identity);
			AddMeshPart(gameObject.transform, "Oil pool goo", GooMesh(patch), new Material[1] { GooMaterial() }, receiveShadows: false);
			AddMeshPart(gameObject.transform, "Oil pool lip", LipMesh(patch), new Material[2]
			{
				LipMaterial(ref tarLipMaterial, Tar),
				LipMaterial(ref earthLipMaterial, WetEarth)
			}, receiveShadows: true);
			AddMeshPart(gameObject.transform, "Oil-soaked ground", SoakMesh(patch), new Material[1] { SoakMaterial() }, receiveShadows: false);
			float num = OilSprinklerPolicy.GrassClearRadius(patch);
			gameObject.AddComponent<GrassFootprintOccluder>().SetCustomRoundFootprint(new Bounds(Vector3.up * 0.1f, new Vector3(num * 2f, 1f, num * 2f)), 0.5f);
			GameObject gameObject2 = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
			gameObject2.name = "Oil patch beacon";
			Collider component = gameObject2.GetComponent<Collider>();
			component.enabled = false;
			UnityEngine.Object.Destroy(component);
			gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
			gameObject2.transform.localPosition = Vector3.up * 7f;
			gameObject2.transform.localScale = new Vector3(0.35f, 7f, 0.35f);
			MeshRenderer component2 = gameObject2.GetComponent<MeshRenderer>();
			component2.sharedMaterial = ConveyorBeltVisualFactory.ResolveCornerGhostMaterial(valid: true);
			component2.shadowCastingMode = ShadowCastingMode.Off;
			component2.receiveShadows = false;
			gameObject2.SetActive(beaconsShown);
			beacons.Add(gameObject2);
			gameObject.SetActive(value: true);
			return gameObject;
		}

		private void AddMeshPart(Transform parent, string name, Mesh mesh, Material[] materials, bool receiveShadows)
		{
			meshes.Add(mesh);
			GameObject obj = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
			obj.transform.SetParent(parent, worldPositionStays: false);
			obj.GetComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer component = obj.GetComponent<MeshRenderer>();
			component.sharedMaterials = materials;
			component.shadowCastingMode = ShadowCastingMode.Off;
			component.receiveShadows = receiveShadows;
			component.reflectionProbeUsage = ReflectionProbeUsage.Off;
		}

		private static Material LipMaterial(ref Material cached, Color color)
		{
			if (cached != null)
			{
				return cached;
			}
			Material material = MachineRemakes.SlotMaterial("Accent", color);
			if (material == null)
			{
				return null;
			}
			cached = new Material(material)
			{
				name = "Oil pool lip (matte)",
				hideFlags = HideFlags.DontSave
			};
			Set(cached, "_Metallic", 0f);
			Set(cached, "_Smoothness", 0f);
			Set(cached, "_SpecularStrength", 0f);
			Set(cached, "_EnvironmentReflections", 0f);
			Set(cached, "_SpecularHighlights", 0f);
			cached.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
			cached.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
			return cached;
		}

		private static Mesh GooMesh(Vector4 patch)
		{
			int num = GooRings.Length;
			int num2 = num * 48;
			Vector3[] array = new Vector3[num2 + 1];
			for (int i = 0; i < num; i++)
			{
				for (int j = 0; j < 48; j++)
				{
					array[i * 48 + j] = RingPoint(patch, j, GooRings[i], 0f, 0.06f);
				}
			}
			array[num2] = Ground(patch, 0f, 0f, 0.06f);
			List<int> list = new List<int>(48 * (3 + 6 * (num - 1)));
			for (int k = 0; k < 48; k++)
			{
				list.Add(num2);
				list.Add(k);
				list.Add((k + 1) % 48);
			}
			AddBands(list, 0, num - 1);
			Mesh mesh = new Mesh();
			mesh.name = "Oil pool goo";
			mesh.vertices = array;
			mesh.SetTriangles(list, 0);
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
		}

		private static Mesh LipMesh(Vector4 patch)
		{
			int num = LipProfile.Length;
			Vector3[] array = new Vector3[num * 48];
			Vector2[] array2 = new Vector2[array.Length];
			for (int i = 0; i < num; i++)
			{
				for (int j = 0; j < 48; j++)
				{
					Vector3 vector = (array[i * 48 + j] = RingPoint(patch, j, LipProfile[i].x, 0f, LipProfile[i].y));
					array2[i * 48 + j] = new Vector2(patch.x + vector.x, patch.z + vector.z) * 0.5f;
				}
			}
			List<int> triangles = new List<int>();
			List<int> triangles2 = new List<int>();
			AddBands(triangles, 0, 3);
			AddBands(triangles2, 3, num - 1);
			Mesh mesh = new Mesh();
			mesh.name = "Oil pool lip";
			mesh.vertices = array;
			mesh.uv = array2;
			mesh.subMeshCount = 2;
			mesh.SetTriangles(triangles, 0);
			mesh.SetTriangles(triangles2, 1);
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
		}

		private static Mesh SoakMesh(Vector4 patch)
		{
			Vector3[] array = new Vector3[3]
			{
				new Vector3(1.2f, 0f, 0.85f),
				new Vector3(1.34f, 0.35f, 0.55f),
				new Vector3(1.34f, 1.1f, 0f)
			};
			Vector3[] array2 = new Vector3[array.Length * 48];
			Color[] array3 = new Color[array2.Length];
			for (int i = 0; i < array.Length; i++)
			{
				for (int j = 0; j < 48; j++)
				{
					array2[i * 48 + j] = RingPoint(patch, j, array[i].x, array[i].y, 0.03f);
					array3[i * 48 + j] = new Color(Soak.r, Soak.g, Soak.b, array[i].z);
				}
			}
			List<int> triangles = new List<int>();
			AddBands(triangles, 0, array.Length - 1);
			Mesh mesh = new Mesh();
			mesh.name = "Oil-soaked ground";
			mesh.vertices = array2;
			mesh.colors = array3;
			mesh.SetTriangles(triangles, 0);
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
		}

		private static void AddBands(List<int> triangles, int firstRing, int lastRing)
		{
			for (int i = firstRing; i < lastRing; i++)
			{
				for (int j = 0; j < 48; j++)
				{
					int num = (j + 1) % 48;
					int item = i * 48 + j;
					int item2 = (i + 1) * 48 + j;
					int item3 = (i + 1) * 48 + num;
					int item4 = i * 48 + num;
					triangles.Add(item);
					triangles.Add(item2);
					triangles.Add(item3);
					triangles.Add(item);
					triangles.Add(item3);
					triangles.Add(item4);
				}
			}
		}

		private static Vector3 RingPoint(Vector4 patch, int spoke, float share, float metres, float lift)
		{
			float num = (float)spoke / 48f * MathF.PI * 2f;
			float num2 = OilSprinklerPolicy.PoolRadius(patch, num) * share + metres;
			return Ground(patch, Mathf.Sin(num) * num2, Mathf.Cos(num) * num2, lift);
		}

		private static Vector3 Ground(Vector4 patch, float x, float z, float lift)
		{
			float num = (TerrainSandService.TryGetTerrainHeight(new Vector3(patch.x + x, patch.y, patch.z + z), out var height) ? height : patch.y);
			return new Vector3(x, num - patch.y + lift, z);
		}

		private static Material GooMaterial()
		{
			if (gooMaterial != null)
			{
				return gooMaterial;
			}
			gooMaterial = ToonWaterMaterialFactory.CreateRuntimeMaterial("Oil pool goo");
			if (gooMaterial == null)
			{
				return gooMaterial = MachineRemakes.SlotMaterial("Accent", Tar);
			}
			gooMaterial.hideFlags = HideFlags.DontSave;
			ToonWaterMaterialFactory.Configure(gooMaterial, GooShallow, GooDeep);
			Set(gooMaterial, "_Opacity", 1f);
			Set(gooMaterial, "_DepthFadeDistance", 0.3f);
			Set(gooMaterial, "_FoamColor", Tar);
			Set(gooMaterial, "_FoamOpacity", 0f);
			Set(gooMaterial, "_ShoreDistance", 0.002f);
			Set(gooMaterial, "_ShoreSoftness", 0.001f);
			Set(gooMaterial, "_WaveScale", 2.2f);
			Set(gooMaterial, "_WaveSpeed", new Vector4(0.24f, 0.17f, -0.15f, 0.2f));
			Set(gooMaterial, "_WaveBanding", 0.35f);
			Set(gooMaterial, "_WaveStrength", 0.1f);
			Set(gooMaterial, "_WaveHeight", 0.018f);
			Set(gooMaterial, "_RefractionStrength", 0f);
			Set(gooMaterial, "_SpeckStrength", 0f);
			Set(gooMaterial, "_SpeckDensity", 0f);
			Set(gooMaterial, "_LightResponse", 0.12f);
			Set(gooMaterial, "_SkyReflection", 0f);
			Set(gooMaterial, "_ClearShallows", 0f);
			Set(gooMaterial, "_ShallowOpacity", 1f);
			return gooMaterial;
		}

		private static Material SoakMaterial()
		{
			if (soakMaterial != null)
			{
				return soakMaterial;
			}
			Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
			if (shader == null)
			{
				shader = Shader.Find("Sprites/Default");
			}
			soakMaterial = new Material(shader)
			{
				name = "Oil-soaked ground",
				hideFlags = HideFlags.DontSave
			};
			soakMaterial.mainTexture = Texture2D.whiteTexture;
			if (soakMaterial.HasProperty("_BaseMap"))
			{
				soakMaterial.SetTexture("_BaseMap", Texture2D.whiteTexture);
			}
			soakMaterial.renderQueue = 2999;
			soakMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
			Set(soakMaterial, "_Surface", 1f);
			Set(soakMaterial, "_Blend", 0f);
			Set(soakMaterial, "_ZWrite", 0f);
			Set(soakMaterial, "_SrcBlend", 5f);
			Set(soakMaterial, "_DstBlend", 10f);
			return soakMaterial;
		}

		private static void Set(Material material, string property, float value)
		{
			if (material.HasProperty(property))
			{
				material.SetFloat(property, value);
			}
		}

		private static void Set(Material material, string property, Color value)
		{
			if (material.HasProperty(property))
			{
				material.SetColor(property, value);
			}
		}

		private static void Set(Material material, string property, Vector4 value)
		{
			if (material.HasProperty(property))
			{
				material.SetVector(property, value);
			}
		}
	}
}
