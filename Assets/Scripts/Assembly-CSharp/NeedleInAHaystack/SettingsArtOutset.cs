using UnityEngine;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(Image))]
	internal sealed class SettingsArtOutset : BaseMeshEffect
	{
		[SerializeField]
		private Vector4 outset;

		[SerializeField]
		private Sprite silhouette;

		internal Vector4 Outset => outset;

		internal static void Apply(Image fill, Vector4 outset)
		{
			if (!(fill == null))
			{
				SettingsArtOutset obj = fill.GetComponent<SettingsArtOutset>() ?? fill.gameObject.AddComponent<SettingsArtOutset>();
				obj.outset = outset;
				obj.silhouette = fill.sprite;
				fill.SetVerticesDirty();
			}
		}

		public override void ModifyMesh(VertexHelper vertices)
		{
			if (IsActive() && base.graphic is Image image && !(image.sprite == null) && !(image.sprite != silhouette) && !(outset == Vector4.zero))
			{
				Vector2 center = base.graphic.rectTransform.rect.center;
				UIVertex vertex = default;
				for (int i = 0; i < vertices.currentVertCount; i++)
				{
					vertices.PopulateUIVertex(ref vertex, i);
					vertex.position = Push(vertex.position, center, outset);
					vertices.SetUIVertex(vertex, i);
				}
			}
		}

		internal static Vector3 Push(Vector3 position, Vector2 centre, Vector4 outset)
		{
			if (position.x < centre.x)
			{
				position.x -= outset.x;
			}
			else if (position.x > centre.x)
			{
				position.x += outset.z;
			}
			if (position.y < centre.y)
			{
				position.y -= outset.y;
			}
			else if (position.y > centre.y)
			{
				position.y += outset.w;
			}
			return position;
		}
	}
}
