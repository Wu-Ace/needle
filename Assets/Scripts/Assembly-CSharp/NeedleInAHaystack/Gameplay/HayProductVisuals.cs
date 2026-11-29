using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	internal static class HayProductVisuals
	{
		public const byte Paste = 1;

		public const byte Heavy = 2;

		public const float HeavyHeight = 0.55f;

		private static readonly Material[] materials = new Material[3];

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			for (int i = 0; i < materials.Length; i++)
			{
				materials[i] = null;
			}
		}

		internal static GameObject Create(int product)
		{
			string text = ((product == 2) ? "HeavyHay" : "HayPaste");
			GameObject gameObject = global::RecoveryArt.LoadModel("MachineRemakes/" + text);
			GameObject gameObject2 = ((gameObject != null) ? Object.Instantiate(gameObject) : GameObject.CreatePrimitive(PrimitiveType.Cube));
			gameObject2.name = ((product == 2) ? "Heavy hay" : "Hay paste");
			if (materials[product] == null)
			{
				materials[product] = global::RecoveryArt.LoadMaterial("MachineRemakes/Materials/" + text);
			}
			Renderer[] componentsInChildren = gameObject2.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				Material[] sharedMaterials = renderer.sharedMaterials;
				for (int j = 0; j < sharedMaterials.Length; j++)
				{
					sharedMaterials[j] = ((sharedMaterials[j] != null && sharedMaterials[j].name.Contains("Trim")) ? MachineRemakes.SlotMaterial("Trim", Color.white) : ((materials[product] != null) ? materials[product] : MachineRemakes.SlotMaterial("Working", Color.white)));
				}
				renderer.sharedMaterials = sharedMaterials;
				renderer.shadowCastingMode = ShadowCastingMode.On;
			}
			Collider[] componentsInChildren2 = gameObject2.GetComponentsInChildren<Collider>(includeInactive: true);
			foreach (Collider collider in componentsInChildren2)
			{
				collider.enabled = false;
				if (Application.isPlaying)
				{
					Object.Destroy(collider);
				}
				else
				{
					Object.DestroyImmediate(collider);
				}
			}
			GameObject gameObject3 = new GameObject(gameObject2.name);
			gameObject2.transform.SetParent(gameObject3.transform, worldPositionStays: false);
			return gameObject3;
		}
	}
}
