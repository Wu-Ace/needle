using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	internal sealed class VanAnemometer : MonoBehaviour
	{
		private const string CargoRoofPath = "Panel Van Shell/Cargo Roof";

		private static readonly Vector3 FallbackRoofLocalPosition = new Vector3(0f, 4.77f, 0f);

		private Transform rotor;

		private Transform windVane;

		private Material metalMaterial;

		private Material accentMaterial;

		private float targetSpeed;

		private float displayedSpeed;

		private float tornadoStrength;

		private Vector3 direction = Vector3.right;

		public static VanAnemometer EnsureInstalled(Component sceneContext = null)
		{
			CampaignVanHub campaignVanHub = FindVanForScene(sceneContext);
			if (campaignVanHub == null)
			{
				return null;
			}
			VanAnemometer componentInChildren = campaignVanHub.GetComponentInChildren<VanAnemometer>(includeInactive: true);
			if (componentInChildren != null)
			{
				SeatOnCargoRoof(campaignVanHub.transform, componentInChildren.transform);
				return componentInChildren;
			}
			GameObject gameObject = new GameObject("Van Roof Anemometer");
			SeatOnCargoRoof(campaignVanHub.transform, gameObject.transform);
			return gameObject.AddComponent<VanAnemometer>();
		}

		private static CampaignVanHub FindVanForScene(Component sceneContext)
		{
			if (sceneContext != null && sceneContext.gameObject.scene.IsValid())
			{
				int num = sceneContext.gameObject.scene.handle;
				CampaignVanHub[] array = Object.FindObjectsByType<CampaignVanHub>(FindObjectsInactive.Include, FindObjectsSortMode.None);
				foreach (CampaignVanHub campaignVanHub in array)
				{
					if (campaignVanHub != null && campaignVanHub.gameObject.scene.handle == num)
					{
						return campaignVanHub;
					}
				}
			}
			if (!(CampaignVanHub.Active != null))
			{
				return Object.FindFirstObjectByType<CampaignVanHub>();
			}
			return CampaignVanHub.Active;
		}

		private static void SeatOnCargoRoof(Transform van, Transform device)
		{
			if (!(van == null) && !(device == null))
			{
				device.SetParent(van, worldPositionStays: false);
				device.localPosition = CalculateRoofMountLocalPosition(van);
				device.localRotation = Quaternion.identity;
				device.localScale = Vector3.one;
			}
		}

		private static Vector3 CalculateRoofMountLocalPosition(Transform van)
		{
			if (van == null)
			{
				return FallbackRoofLocalPosition;
			}
			Transform transform = van.Find("Panel Van Shell/Cargo Roof");
			if (transform == null)
			{
				Transform[] componentsInChildren = van.GetComponentsInChildren<Transform>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					if (componentsInChildren[i] != null && componentsInChildren[i].name == "Cargo Roof")
					{
						transform = componentsInChildren[i];
						break;
					}
				}
			}
			BoxCollider boxCollider = ((transform != null) ? transform.GetComponent<BoxCollider>() : null);
			if (boxCollider == null)
			{
				return FallbackRoofLocalPosition;
			}
			Vector3 vector = boxCollider.transform.TransformPoint(boxCollider.center);
			Vector3 vector2 = ((van.up.sqrMagnitude > 0.0001f) ? van.up.normalized : Vector3.up);
			Vector3 vector3 = boxCollider.size * 0.5f;
			float num = float.NegativeInfinity;
			for (int j = -1; j <= 1; j += 2)
			{
				for (int k = -1; k <= 1; k += 2)
				{
					for (int l = -1; l <= 1; l += 2)
					{
						Vector3 lhs = boxCollider.transform.TransformPoint(new Vector3(boxCollider.center.x + vector3.x * (float)j, boxCollider.center.y + vector3.y * (float)k, boxCollider.center.z + vector3.z * (float)l));
						num = Mathf.Max(num, Vector3.Dot(lhs, vector2));
					}
				}
			}
			float num2 = Vector3.Dot(vector, vector2);
			Vector3 position = vector + vector2 * (num - num2 + 0.06f);
			Vector3 vector4 = van.InverseTransformPoint(position);
			if (!IsFinite(vector4) || !(vector4.y > 0f) || !(vector4.y < 12f))
			{
				return FallbackRoofLocalPosition;
			}
			return vector4;
		}

		private static bool IsFinite(Vector3 value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y))
			{
				return float.IsFinite(value.z);
			}
			return false;
		}

		private void Awake()
		{
			BuildModel();
		}

		private void Update()
		{
			float num = Mathf.Lerp(520f, 5200f, tornadoStrength);
			displayedSpeed = Mathf.MoveTowards(displayedSpeed, targetSpeed, Time.deltaTime * num);
			if (rotor != null)
			{
				rotor.Rotate(Vector3.up, displayedSpeed * Time.deltaTime, Space.Self);
			}
			if (windVane != null && direction.sqrMagnitude > 0.001f)
			{
				Transform parent = base.transform.parent;
				Quaternion b = Quaternion.LookRotation((parent != null) ? parent.InverseTransformDirection(direction) : direction, Vector3.up);
				windVane.localRotation = Quaternion.Slerp(windVane.localRotation, b, 1f - Mathf.Exp(-5f * Time.deltaTime));
			}
		}

		private void OnDestroy()
		{
			if (metalMaterial != null)
			{
				Object.Destroy(metalMaterial);
			}
			if (accentMaterial != null)
			{
				Object.Destroy(accentMaterial);
			}
		}

		public void SetWind(float strength, Vector3 worldDirection, float activeTornadoStrength)
		{
			tornadoStrength = (float.IsFinite(activeTornadoStrength) ? Mathf.Clamp01(activeTornadoStrength) : 0f);
			targetSpeed = WeatherHazardDirector.ComputeTornadoAnemometerDegreesPerSecond(strength, tornadoStrength);
			direction = worldDirection;
		}

		public void ResetImmediately()
		{
			targetSpeed = 0f;
			displayedSpeed = 0f;
			tornadoStrength = 0f;
		}

		private void BuildModel()
		{
			Shader shader = Shader.Find("Needle in a Haystack/Stylized PBR Lit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
			if (!(shader == null))
			{
				metalMaterial = CreateMaterial(shader, "Anemometer Metal", new Color(0.14f, 0.18f, 0.2f));
				accentMaterial = CreateMaterial(shader, "Anemometer Cups", new Color(0.92f, 0.32f, 0.12f));
				CreatePrimitive(PrimitiveType.Cylinder, "Mast", base.transform, new Vector3(0f, 0.28f, 0f), new Vector3(0.045f, 0.28f, 0.045f), Quaternion.identity, metalMaterial);
				rotor = new GameObject("Cup Rotor").transform;
				rotor.SetParent(base.transform, worldPositionStays: false);
				rotor.localPosition = new Vector3(0f, 0.59f, 0f);
				for (int i = 0; i < 3; i++)
				{
					float y = (float)i * 120f;
					Transform transform = new GameObject($"Rotor Arm {i + 1}").transform;
					transform.SetParent(rotor, worldPositionStays: false);
					transform.localRotation = Quaternion.Euler(0f, y, 0f);
					CreatePrimitive(PrimitiveType.Cube, "Arm", transform, new Vector3(0f, 0f, 0.24f), new Vector3(0.025f, 0.025f, 0.48f), Quaternion.identity, metalMaterial);
					CreatePrimitive(PrimitiveType.Cube, "Cup", transform, new Vector3(0f, 0f, 0.49f), new Vector3(0.15f, 0.1f, 0.2f), Quaternion.Euler(0f, 90f, 0f), accentMaterial);
				}
				CreatePrimitive(PrimitiveType.Cube, "Rotor Hub", rotor, Vector3.zero, Vector3.one * 0.12f, Quaternion.identity, metalMaterial);
				CreatePrimitive(PrimitiveType.Cylinder, "Upper Vane Spindle", base.transform, new Vector3(0f, 0.705f, 0f), new Vector3(0.035f, 0.13f, 0.035f), Quaternion.identity, metalMaterial);
				windVane = new GameObject("Wind Direction Vane").transform;
				windVane.SetParent(base.transform, worldPositionStays: false);
				windVane.localPosition = new Vector3(0f, 0.82f, 0f);
				CreatePrimitive(PrimitiveType.Cube, "Direction Arrow", windVane, new Vector3(0f, 0f, 0.22f), new Vector3(0.035f, 0.035f, 0.48f), Quaternion.identity, metalMaterial);
				CreatePrimitive(PrimitiveType.Cube, "Direction Tail", windVane, new Vector3(0f, 0.08f, -0.12f), new Vector3(0.02f, 0.2f, 0.2f), Quaternion.identity, accentMaterial);
			}
		}

		private static Material CreateMaterial(Shader shader, string name, Color color)
		{
			Material material = new Material(shader)
			{
				name = name
			};
			if (material.HasProperty("_BaseColor"))
			{
				material.SetColor("_BaseColor", color);
			}
			if (material.HasProperty("_Color"))
			{
				material.SetColor("_Color", color);
			}
			if (material.HasProperty("_Smoothness"))
			{
				material.SetFloat("_Smoothness", 0.35f);
			}
			return material;
		}

		private static GameObject CreatePrimitive(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 localScale, Quaternion localRotation, Material material)
		{
			GameObject obj = GameObject.CreatePrimitive(type);
			obj.name = name;
			obj.transform.SetParent(parent, worldPositionStays: false);
			obj.transform.localPosition = localPosition;
			obj.transform.localRotation = localRotation;
			obj.transform.localScale = localScale;
			Collider component = obj.GetComponent<Collider>();
			if (component != null)
			{
				Object.Destroy(component);
			}
			Renderer component2 = obj.GetComponent<Renderer>();
			if (component2 != null)
			{
				component2.sharedMaterial = material;
			}
			return obj;
		}
	}
}
