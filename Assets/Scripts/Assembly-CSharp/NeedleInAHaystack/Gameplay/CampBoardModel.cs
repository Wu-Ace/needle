using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	internal static class CampBoardModel
	{
		internal const string ModelName = "Camp board model";

		private const string MaterialPath = "NeedleInAHaystack/Materials/PropTexturePass/CampBoards_Atlas";

		internal static readonly string[] FrameParts = new string[5] { "Left post", "Right post", "Collection backing", "Top frame", "Bottom frame" };

		private static Material material;

		internal static GameObject Attach(Transform parent, string resource)
		{
			if (parent == null)
			{
				return null;
			}
			Transform transform = parent.Find("Camp board model");
			if (transform != null)
			{
				return transform.gameObject;
			}
			GameObject gameObject = global::RecoveryArt.LoadModel("CampBoards/" + resource);
			if (gameObject == null)
			{
				return null;
			}
			GameObject gameObject2 = Object.Instantiate(gameObject, parent, worldPositionStays: false);
			gameObject2.name = "Camp board model";
			gameObject2.transform.localPosition = Vector3.zero;
			gameObject2.transform.localRotation = Quaternion.identity;
			gameObject2.transform.localScale = Vector3.one;
			if (!Application.isPlaying)
			{
				gameObject2.hideFlags = HideFlags.DontSaveInEditor | HideFlags.NotEditable;
			}
			if (material == null)
			{
				material = global::RecoveryArt.LoadMaterial("NeedleInAHaystack/Materials/PropTexturePass/CampBoards_Atlas");
			}
			MeshRenderer[] componentsInChildren = gameObject2.GetComponentsInChildren<MeshRenderer>(includeInactive: true);
			foreach (MeshRenderer meshRenderer in componentsInChildren)
			{
				if (material != null)
				{
					Material[] sharedMaterials = meshRenderer.sharedMaterials;
					for (int j = 0; j < sharedMaterials.Length; j++)
					{
						sharedMaterials[j] = material;
					}
					meshRenderer.sharedMaterials = sharedMaterials;
				}
				meshRenderer.shadowCastingMode = ShadowCastingMode.On;
				meshRenderer.receiveShadows = true;
			}
			Collider[] componentsInChildren2 = gameObject2.GetComponentsInChildren<Collider>(includeInactive: true);
			for (int i = 0; i < componentsInChildren2.Length; i++)
			{
				Object.Destroy(componentsInChildren2[i]);
			}
			gameObject2.layer = parent.gameObject.layer;
			Transform[] componentsInChildren3 = gameObject2.GetComponentsInChildren<Transform>(includeInactive: true);
			for (int i = 0; i < componentsInChildren3.Length; i++)
			{
				componentsInChildren3[i].gameObject.layer = parent.gameObject.layer;
			}
			return gameObject2;
		}

		internal static void HideFrame(Transform root)
		{
			string[] frameParts = FrameParts;
			foreach (string n in frameParts)
			{
				Transform transform = root.Find(n);
				if (transform != null && transform.TryGetComponent<Renderer>(out var component))
				{
					component.enabled = false;
				}
			}
		}
	}
}
