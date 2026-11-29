using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class TutorialPaperVisual
	{
		public const string ResourceRoot = "Tutorial/";

		public static string PageName(SearchPileMode mode)
		{
			return SearchPileModes.Normalize((int)mode).ToString();
		}

		public static GameObject Create()
		{
			GameObject gameObject = new GameObject("Tutorial paper");
			AddSurface(gameObject.transform, PrimitiveType.Cube, "Paper backing", Vector3.zero, new Vector3(0.46f, 0.64f, 0.006f), "PaperBack");
			AddSurface(gameObject.transform, PrimitiveType.Quad, "Tutorial page", new Vector3(0f, 0f, -0.0035f), new Vector3(0.46f, 0.64f, 1f), PageName(SearchPileModes.ActiveMode));
			gameObject.AddComponent<LocalizedTutorialPaper>().Configure(gameObject.transform.Find("Tutorial page").GetComponent<Renderer>(), SearchPileModes.ActiveMode);
			return gameObject;
		}

		private static void AddSurface(Transform parent, PrimitiveType shape, string name, Vector3 position, Vector3 scale, string material)
		{
			GameObject gameObject = GameObject.CreatePrimitive(shape);
			gameObject.name = name;
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			gameObject.transform.localPosition = position;
			gameObject.transform.localScale = scale;
			Collider component = gameObject.GetComponent<Collider>();
			component.enabled = false;
			if (Application.isPlaying)
			{
				Object.Destroy(component);
			}
			else
			{
				Object.DestroyImmediate(component);
			}
			gameObject.GetComponent<Renderer>().sharedMaterial = global::RecoveryArt.LoadMaterial("Tutorial/" + material);
		}
	}
}
