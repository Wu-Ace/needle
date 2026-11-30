using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class RescueFinaleBlast : IDisposable
	{
		private const int HayCount = 40;

		private const int StemCount = 14;

		private const int CapCount = 24;

		private static readonly Color SmokeColor = new Color(0.02f, 0.018f, 0.017f);

		private static readonly Color FlashColor = new Color(4f, 3.87f, 3.53f);

		private static readonly Color FrontColor = new Color(4.5f, 4.37f, 4.18f, 0.96f);

		private readonly Transform root;

		private readonly Transform flash;

		private readonly Transform column;

		private readonly Transform ring;

		private readonly Transform front;

		private readonly HayDomeRenderer haystack;

		private readonly Transform[] hay = new Transform[40];

		private readonly Transform[] stem = new Transform[14];

		private readonly Transform[] cap = new Transform[24];

		private readonly Material strawMaterial;

		private readonly Material smokeMaterial;

		private readonly Material flashMaterial;

		private readonly Material ringMaterial;

		private readonly Material frontMaterial;

		private readonly Light glow;

		private readonly float groundY;

		public RescueFinaleBlast(Transform parent, HelicopterRescueSettings settings)
		{
			if (!(settings == null) && settings.FinaleExplosion)
			{
				root = new GameObject("Finale haystack and blast").transform;
				root.SetParent(parent, worldPositionStays: false);
				groundY = GroundHeight(settings);
				strawMaterial = NewMaterial("Universal Render Pipeline/Lit", "Finale flying hay");
				SetColor(strawMaterial, new Color(0.93f, 0.68f, 0.22f));
				smokeMaterial = NewMaterial("Universal Render Pipeline/Lit", "Finale smoke");
				SetColor(smokeMaterial, SmokeColor);
				Matte(smokeMaterial);
				Matte(strawMaterial);
				frontMaterial = Transparent(NewMaterial("Universal Render Pipeline/Unlit", "Finale blast dome"));
				SetColor(frontMaterial, FrontColor);
				flashMaterial = Transparent(NewMaterial("Universal Render Pipeline/Unlit", "Finale flash"));
				ringMaterial = Transparent(NewMaterial("Universal Render Pipeline/Unlit", "Finale shock ring"));
				GameObject gameObject = new GameObject("Giant haystack");
				gameObject.transform.SetParent(root, worldPositionStays: false);
				gameObject.layer = parent.gameObject.layer;
				haystack = gameObject.AddComponent<HayDomeRenderer>();
				haystack.ClearsTerrainFoliage = false;
				HayDomeLayout value = HayDomeLayout.Default;
				value.center = root.TransformPoint(Center(settings, 0f));
				value.radius = settings.FinaleHaystackRadius;
				value.height = settings.FinaleHaystackHeight;
				haystack.Configure(value);
				haystack.RenderDensity = 1f;
				Mesh mesh = Resources.Load<Mesh>("VFX/Shared/Mesh_Shared Gameplay VFX Circular Sphere") ?? PrimitiveMesh(PrimitiveType.Sphere);
				Mesh mesh2 = PrimitiveMesh(PrimitiveType.Cylinder);
				flash = Part("Blast flash", PrimitiveMesh(PrimitiveType.Sphere), flashMaterial);
				column = Part("Blast column", PrimitiveMesh(PrimitiveType.Sphere), flashMaterial);
				ring = Part("Blast shock ring", mesh2, ringMaterial);
				front = Part("Blast dome", PrimitiveMesh(PrimitiveType.Sphere), frontMaterial);
				for (int i = 0; i < 14; i++)
				{
					stem[i] = Part("Stem smoke", mesh, smokeMaterial);
				}
				for (int j = 0; j < 24; j++)
				{
					cap[j] = Part("Cap smoke", mesh, smokeMaterial);
				}
				for (int k = 0; k < 40; k++)
				{
					hay[k] = Part("Flying hay", mesh, strawMaterial);
				}
				GameObject gameObject2 = new GameObject("Blast glow");
				gameObject2.transform.SetParent(root, worldPositionStays: false);
				glow = gameObject2.AddComponent<Light>();
				glow.type = LightType.Point;
				glow.shadows = LightShadows.None;
				glow.color = new Color(1f, 0.93f, 0.82f);
				Sample(settings, 0f, Vector3.forward);
			}
		}

		public static float BlastSeconds(HelicopterRescueSettings settings)
		{
			return Mathf.Clamp(Mathf.Min(settings.FinaleBlastSeconds, settings.DepartureSeconds - 0.4f - settings.FinaleBlastAt), 0.5f, 30f);
		}

		public static float ContactAge(HelicopterRescueSettings settings)
		{
			return settings.FinaleBlastAt + BlastSeconds(settings);
		}

		public static float BlackAge(HelicopterRescueSettings settings)
		{
			return ContactAge(settings) + Mathf.Max(0f, settings.FinaleWhiteHoldSeconds);
		}

		public static bool Reached(HelicopterRescueSettings settings, float age)
		{
			if (settings != null && settings.FinaleExplosion)
			{
				return age >= ContactAge(settings);
			}
			return false;
		}

		public static float HazeDistance(HelicopterRescueSettings settings)
		{
			if (settings == null || !settings.FinaleExplosion)
			{
				return 0f;
			}
			float f = settings.ForestDirection * (MathF.PI / 180f);
			Vector2 vector = new Vector2(Mathf.Sin(f), Mathf.Cos(f)) * settings.ForestSpeed * settings.FinaleBlastAt;
			return (settings.FinaleHaystackPosition - vector).magnitude + 30f;
		}

		public Vector3 Center(HelicopterRescueSettings settings, float age)
		{
			float f = settings.ForestDirection * (MathF.PI / 180f);
			Vector3 vector = new Vector3(Mathf.Sin(f), 0f, Mathf.Cos(f)) * settings.ForestSpeed * age;
			return new Vector3(settings.FinaleHaystackPosition.x, groundY, settings.FinaleHaystackPosition.y) - vector;
		}

		public void Sample(HelicopterRescueSettings settings, float age, Vector3 cameraAtContact)
		{
			if (root == null)
			{
				return;
			}
			float finaleBlastAt = settings.FinaleBlastAt;
			float num = BlastSeconds(settings);
			float num2 = age - finaleBlastAt;
			float num3 = Mathf.Clamp01(num2 / num);
			Vector3 vector = Center(settings, age);
			bool flag = num2 >= 0f;
			haystack.gameObject.SetActive(!flag || num2 < 0.12f);
			if (haystack.isActiveAndEnabled)
			{
				haystack.SetWorldCenter(root.TransformPoint(vector + Vector3.down * 1.5f));
			}
			float num4 = Vector3.Distance(cameraAtContact, Center(settings, finaleBlastAt + num));
			float num5 = Mathf.Min(num4 * 0.5f, settings.FinaleHaystackRadius * 1.3f);
			float num6 = (flag ? (num5 * (1f - Mathf.Exp((0f - num2) * 12f)) + (num4 - num5) * Mathf.Pow(num3, 1.4f)) : 0f);
			float num7 = age * 0.35f;
			float num8 = num2;
			bool flag2 = flag && num8 < 1.1f;
			flash.gameObject.SetActive(flag2);
			column.gameObject.SetActive(flag && num2 < 1.1f);
			if (flag2)
			{
				float t = 1f - Mathf.Pow(1f - Mathf.Clamp01(num8 / 0.35f), 4f);
				flash.localPosition = vector + Vector3.up * settings.FinaleHaystackHeight * 0.4f;
				flash.localScale = Vector3.one * Mathf.Lerp(settings.FinaleHaystackRadius * 2.4f, settings.FinaleHaystackRadius * 4.2f, t);
				float num9 = ((num8 <= 0.2f) ? 1f : Mathf.Pow(1f - Mathf.InverseLerp(0.2f, 1.1f, num8), 2f));
				SetColor(flashMaterial, new Color(FlashColor.r * num9, FlashColor.g * num9, FlashColor.b * num9, num9));
			}
			if (column.gameObject.activeSelf)
			{
				float num10 = Mathf.Clamp01(num2 / 1.1f);
				float num11 = Mathf.Lerp(20f, settings.FinaleHaystackHeight * 5f, 1f - Mathf.Pow(1f - num10, 3f));
				column.localPosition = vector + Vector3.up * num11 * 0.5f;
				float num12 = settings.FinaleHaystackRadius * Mathf.Lerp(0.5f, 0.9f, num10) * (1f - num10 * 0.6f);
				column.localScale = new Vector3(num12, num11, num12);
			}
			ring.gameObject.SetActive(flag && num2 < 3f);
			if (ring.gameObject.activeSelf)
			{
				ring.localPosition = vector + Vector3.up * 1.5f;
				ring.localScale = new Vector3(num6 * 2.2f, 0.4f, num6 * 2.2f);
				float num13 = 1f - Mathf.Clamp01(num2 / 3f);
				SetColor(ringMaterial, new Color(FlashColor.r * num13, FlashColor.g * num13, FlashColor.b * num13, num13 * 0.8f));
			}
			front.gameObject.SetActive(flag);
			if (flag)
			{
				front.localPosition = vector;
				front.localScale = Vector3.one * num6 * 2f;
			}
			float num14 = num6 * 1.2f;
			for (int i = 0; i < 14; i++)
			{
				Transform transform = stem[i];
				transform.gameObject.SetActive(flag);
				if (flag)
				{
					float num15 = ((float)i + 0.5f) / 14f;
					transform.localPosition = vector + new Vector3(Mathf.Sin((float)i * 1.7f + num7 * 3f), 0f, Mathf.Cos((float)i * 2.3f)) * num6 * 0.03f + Vector3.up * num14 * num15;
					transform.localScale = Vector3.one * num6 * Mathf.Lerp(0.2f, 0.13f, num15) * (0.85f + 0.3f * Hash(i, 7));
					transform.localRotation = Quaternion.Euler(0f, (float)i * 47f + age * 12f, 0f);
				}
			}
			for (int j = 0; j < 24; j++)
			{
				Transform transform2 = cap[j];
				transform2.gameObject.SetActive(flag);
				if (flag)
				{
					float f = (float)j * MathF.PI * 2f / 24f + Hash(j, 8) * 0.3f;
					float num16 = num6 * ((j % 3 == 0) ? 0.08f : 0.24f);
					transform2.localPosition = vector + new Vector3(Mathf.Cos(f) * num16, num14 + num6 * (Hash(j, 9) - 0.3f) * 0.12f, Mathf.Sin(f) * num16);
					transform2.localScale = Vector3.one * num6 * (0.2f + 0.06f * Mathf.Sin((num7 + Hash(j, 10)) * MathF.PI * 2f));
					transform2.localRotation = Quaternion.Euler(Hash(j, 11) * 360f, age * 10f, 0f);
				}
			}
			for (int k = 0; k < 40; k++)
			{
				Transform transform3 = hay[k];
				bool flag3 = flag && num2 < 4f;
				transform3.gameObject.SetActive(flag3);
				if (flag3)
				{
					float num17 = Hash(k, 16) * MathF.PI * 2f;
					float f2 = Mathf.Lerp(0.35f, 1.35f, Hash(k, 17));
					float num18 = Mathf.Lerp(70f, 150f, Hash(k, 18));
					Vector3 vector2 = new Vector3(Mathf.Cos(num17) * Mathf.Cos(f2), Mathf.Sin(f2), Mathf.Sin(num17) * Mathf.Cos(f2));
					Vector3 localPosition = vector + Vector3.up * settings.FinaleHaystackHeight * 0.5f + vector2 * num18 * num2 + Vector3.down * 12f * num2 * num2;
					localPosition.y = Mathf.Max(localPosition.y, groundY);
					transform3.localPosition = localPosition;
					transform3.localScale = new Vector3(1f, 0.55f, 1f) * Mathf.Lerp(16f, 6f, Hash(k, 19)) * (1f - Mathf.Clamp01((num2 - 2.5f) / 1.5f));
					transform3.localRotation = Quaternion.Euler(num2 * 200f * Hash(k, 20), num17 * 57.29578f, num2 * 150f);
				}
			}
			glow.enabled = flag;
			if (flag)
			{
				glow.transform.localPosition = vector + Vector3.up * num6 * 0.25f;
				glow.range = Mathf.Max(60f, num6 * 2.2f);
				glow.intensity = Mathf.Lerp(24f, 5f, Mathf.Clamp01(num2 / 1.5f)) * Mathf.Lerp(1f, 0.6f, num3);
			}
		}

		public static float ScreenFlash(HelicopterRescueSettings settings, float age)
		{
			if (settings == null || !settings.FinaleExplosion)
			{
				return 0f;
			}
			float num = age - settings.FinaleBlastAt;
			if (num < 0f)
			{
				return 0f;
			}
			if (!(num < 0.08f))
			{
				return 0.6f * Mathf.Exp((0f - (num - 0.08f)) * 3.5f);
			}
			return 0.6f * num / 0.08f;
		}

		public static Quaternion CameraShake(HelicopterRescueSettings settings, float age)
		{
			if (settings == null || !settings.FinaleExplosion || GameplayPresentationSettings.ReducedMotion)
			{
				return Quaternion.identity;
			}
			float num = age - settings.FinaleBlastAt;
			if (num < 0f)
			{
				return Quaternion.identity;
			}
			float value = Mathf.Clamp01(num / BlastSeconds(settings));
			float num2 = 0.7f * Mathf.Exp((0f - num) * 2.2f) + 2.4f * Mathf.Pow(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, value)), 2f);
			return Quaternion.Euler((Mathf.Sin(age * 37f) + 0.5f * Mathf.Sin(age * 61f + 1.3f)) * num2, (Mathf.Sin(age * 29f + 2.1f) + 0.5f * Mathf.Sin(age * 53f)) * num2, Mathf.Sin(age * 23f + 0.4f) * num2 * 0.6f);
		}

		private static float Hash(int i, int k)
		{
			float num = Mathf.Sin((float)i * 12.9898f + (float)k * 78.233f) * 43758.547f;
			return num - Mathf.Floor(num);
		}

		private float GroundHeight(HelicopterRescueSettings settings)
		{
			TerrainData forestTerrain = settings.ForestTerrain;
			if (forestTerrain == null)
			{
				return settings.ForestHeight;
			}
			float x = forestTerrain.size.x;
			float x2 = Mathf.Repeat(settings.FinaleHaystackPosition.x + x * 0.5f, x) / x;
			float y = Mathf.Repeat(settings.FinaleHaystackPosition.y + x * 0.5f, x) / x;
			return settings.ForestHeight + forestTerrain.GetInterpolatedHeight(x2, y);
		}

		private Transform Part(string name, Mesh mesh, Material material)
		{
			GameObject gameObject = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
			gameObject.transform.SetParent(root, worldPositionStays: false);
			gameObject.GetComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer component = gameObject.GetComponent<MeshRenderer>();
			component.sharedMaterial = material;
			component.shadowCastingMode = ShadowCastingMode.Off;
			component.receiveShadows = false;
			component.lightProbeUsage = LightProbeUsage.Off;
			component.reflectionProbeUsage = ReflectionProbeUsage.Off;
			return gameObject.transform;
		}

		private static Mesh PrimitiveMesh(PrimitiveType type)
		{
			GameObject gameObject = GameObject.CreatePrimitive(type);
			Mesh sharedMesh = gameObject.GetComponent<MeshFilter>().sharedMesh;
			if (Application.isPlaying)
			{
				UnityEngine.Object.Destroy(gameObject);
				return sharedMesh;
			}
			UnityEngine.Object.DestroyImmediate(gameObject);
			return sharedMesh;
		}

		private static Material NewMaterial(string shaderName, string name)
		{
			return new Material(Shader.Find(shaderName) ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"))
			{
				name = name,
				hideFlags = HideFlags.HideAndDontSave
			};
		}

		private static void Matte(Material material)
		{
			if (material.HasProperty("_Smoothness"))
			{
				material.SetFloat("_Smoothness", 0f);
			}
			if (material.HasProperty("_EnvironmentReflections"))
			{
				material.SetFloat("_EnvironmentReflections", 0f);
			}
			if (material.HasProperty("_SpecularHighlights"))
			{
				material.SetFloat("_SpecularHighlights", 0f);
			}
			material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
			material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
		}

		private static Material Transparent(Material material)
		{
			material.renderQueue = 3000;
			material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
			if (material.HasProperty("_Surface"))
			{
				material.SetFloat("_Surface", 1f);
			}
			if (material.HasProperty("_Blend"))
			{
				material.SetFloat("_Blend", 0f);
			}
			if (material.HasProperty("_ZWrite"))
			{
				material.SetFloat("_ZWrite", 0f);
			}
			if (material.HasProperty("_SrcBlend"))
			{
				material.SetFloat("_SrcBlend", 5f);
			}
			if (material.HasProperty("_DstBlend"))
			{
				material.SetFloat("_DstBlend", 10f);
			}
			return material;
		}

		private static void SetColor(Material material, Color color)
		{
			if (material.HasProperty("_BaseColor"))
			{
				material.SetColor("_BaseColor", color);
			}
			if (material.HasProperty("_Color"))
			{
				material.SetColor("_Color", color);
			}
		}

		public void Dispose()
		{
			if (root == null)
			{
				return;
			}
			if (Application.isPlaying)
			{
				UnityEngine.Object.Destroy(root.gameObject);
			}
			else
			{
				UnityEngine.Object.DestroyImmediate(root.gameObject);
			}
			UnityEngine.Object[] array = new UnityEngine.Object[5] { strawMaterial, smokeMaterial, flashMaterial, ringMaterial, frontMaterial };
			foreach (UnityEngine.Object obj in array)
			{
				if (obj != null)
				{
					if (Application.isPlaying)
					{
						UnityEngine.Object.Destroy(obj);
					}
					else
					{
						UnityEngine.Object.DestroyImmediate(obj);
					}
				}
			}
		}
	}
}
