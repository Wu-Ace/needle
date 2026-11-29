using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class TorchPreview
	{
		public const float IconFlameSeconds = 1.6f;

		internal const string FlameFrameName = "Torch flame frame";

		private static Mesh frameMesh;

		public static GameObject Create()
		{
			GameObject gameObject = TorchVisual.Create();
			gameObject.GetComponent<TorchFlame>().ShowForIcon(1.6f);
			GameObject gameObject2 = new GameObject("Torch flame frame", typeof(MeshFilter), typeof(MeshRenderer));
			gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
			gameObject2.transform.localPosition = Vector3.up * 1.8800001f;
			gameObject2.transform.localScale = new Vector3(0.3f, 0.6f, 0.3f);
			gameObject2.GetComponent<MeshFilter>().sharedMesh = FrameMesh();
			gameObject2.GetComponent<MeshRenderer>().forceRenderingOff = true;
			return gameObject;
		}

		private static Mesh FrameMesh()
		{
			if (frameMesh != null)
			{
				return frameMesh;
			}
			Vector3[] array = new Vector3[8];
			for (int i = 0; i < 8; i++)
			{
				array[i] = new Vector3((float)(i & 1) - 0.5f, (float)((i >> 1) & 1) - 0.5f, (float)((i >> 2) & 1) - 0.5f);
			}
			Mesh mesh = new Mesh();
			mesh.name = "Torch flame frame";
			mesh.hideFlags = HideFlags.DontSave;
			mesh.vertices = array;
			mesh.triangles = new int[6] { 0, 1, 2, 5, 6, 7 };
			frameMesh = mesh;
			frameMesh.RecalculateBounds();
			return frameMesh;
		}
	}
}
