using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class FallenChunkMeshes : MonoBehaviour
	{
		internal Mesh[] Meshes;

		private void OnDestroy()
		{
			if (Meshes == null)
			{
				return;
			}
			Mesh[] meshes = Meshes;
			foreach (Mesh mesh in meshes)
			{
				if (mesh != null)
				{
					Object.Destroy(mesh);
				}
			}
		}
	}
}
