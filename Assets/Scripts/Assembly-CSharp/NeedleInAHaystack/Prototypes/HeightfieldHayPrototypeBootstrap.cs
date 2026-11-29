using System.Reflection;
using UnityEngine;

namespace NeedleInAHaystack.Prototypes
{
	public sealed class HeightfieldHayPrototypeBootstrap : MonoBehaviour
	{
		[SerializeField]
		private Material hayMaterial;

		[SerializeField]
		private Material groundMaterial;

		private void Awake()
		{
			if (Object.FindFirstObjectByType<Light>() == null)
			{
				Light light = new GameObject("Sun").AddComponent<Light>();
				light.type = LightType.Directional;
				light.intensity = 1.25f;
				light.shadows = LightShadows.Soft;
				light.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
			}
			GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Plane);
			gameObject.name = "Prototype ground";
			gameObject.transform.localScale = new Vector3(12f, 1f, 12f);
			if (groundMaterial != null)
			{
				gameObject.GetComponent<Renderer>().sharedMaterial = groundMaterial;
			}
			GameObject obj = new GameObject("Heightfield hay pile");
			obj.SetActive(value: false);
			HeightfieldHayPile heightfieldHayPile = obj.AddComponent<HeightfieldHayPile>();
			typeof(HeightfieldHayPile).GetField("hayMaterial", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(heightfieldHayPile, hayMaterial);
			obj.SetActive(value: true);
			GameObject obj2 = new GameObject("Prototype player");
			obj2.SetActive(value: false);
			obj2.transform.position = new Vector3(0f, 0.1f, -17f);
			obj2.AddComponent<CharacterController>();
			obj2.AddComponent<HeightfieldHayPrototypePlayer>().Configure(heightfieldHayPile);
			obj2.SetActive(value: true);
		}
	}
}
