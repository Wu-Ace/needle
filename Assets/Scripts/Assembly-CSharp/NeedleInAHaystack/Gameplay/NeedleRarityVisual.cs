using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class NeedleRarityVisual : MonoBehaviour
	{
		private int rarity = -1;

		private bool appliedHay;

		private HayPiecePickup pickup;

		public static void Set(GameObject root, int value)
		{
			(root.GetComponent<NeedleRarityVisual>() ?? root.AddComponent<NeedleRarityVisual>()).Apply(value);
		}

		public static void Track(HayPiecePickup item)
		{
			NeedleRarityVisual obj = item.GetComponent<NeedleRarityVisual>() ?? item.gameObject.AddComponent<NeedleRarityVisual>();
			obj.pickup = item;
			obj.rarity = -1;
			obj.Apply(HaystackDirector.ActiveLocalDirector?.NeedlePresentation(item.LogicalStrandIndex) ?? 0);
		}

		private void LateUpdate()
		{
			if (pickup != null && pickup.IsNeedle)
			{
				Apply(HaystackDirector.ActiveLocalDirector?.NeedlePresentation(pickup.LogicalStrandIndex) ?? 0);
			}
			else if (pickup == null && rarity >= 0 && appliedHay != HayKindCatalog.Shows(NeedleTypeCatalog.Type(rarity)))
			{
				int value = rarity;
				rarity = -1;
				Apply(value);
			}
		}

		private void Apply(int value)
		{
			bool flag = HayKindCatalog.Shows(NeedleTypeCatalog.Type(value));
			if (value == rarity && flag == appliedHay)
			{
				return;
			}
			rarity = value;
			appliedHay = flag;
			ResolveCollectionVisual(NeedleTypeCatalog.Type(value), out var mesh, out var materials);
			MeshFilter[] componentsInChildren = GetComponentsInChildren<MeshFilter>(includeInactive: true);
			foreach (MeshFilter meshFilter in componentsInChildren)
			{
				if (meshFilter.TryGetComponent<MeshRenderer>(out var component))
				{
					bool flag2 = meshFilter.gameObject.name == "Needle Model";
					if ((!(meshFilter.sharedMesh == null) || flag2) && (flag2 || !(meshFilter.gameObject.name != "Hay Piece Visual") || (pickup == null && meshFilter.transform == base.transform)))
					{
						meshFilter.sharedMesh = mesh;
						component.sharedMaterials = materials;
						component.SetPropertyBlock(null);
					}
				}
			}
		}

		public static void ResolveTypeVisual(int type, out Mesh mesh, out Material[] materials)
		{
			NeedleTypeDefinition needleTypeDefinition = NeedleTypeCatalog.Definition((type >= 0 && type < NeedleTypeCatalog.Count) ? type : 0);
			GameObject gameObject = (needleTypeDefinition.UsesStandardModel ? null : global::RecoveryArt.LoadModel(needleTypeDefinition.ModelResource));
			MeshFilter meshFilter = ((gameObject != null) ? gameObject.GetComponent<MeshFilter>() : null);
			Renderer renderer = ((gameObject != null) ? gameObject.GetComponent<Renderer>() : null);
			Material material = (needleTypeDefinition.HasVariantMaterial ? global::RecoveryArt.LoadMaterial(needleTypeDefinition.MaterialResource) : null);
			mesh = ((meshFilter != null && meshFilter.sharedMesh != null) ? meshFilter.sharedMesh : HayStrandVisualResources.NeedlePlaceholder);
			materials = ((!(material != null)) ? ((renderer != null) ? renderer.sharedMaterials : new Material[1] { HayStrandVisualResources.NeedleMaterial }) : new Material[1] { material });
		}

		public static void ResolveCollectionVisual(int type, out Mesh mesh, out Material[] materials)
		{
			if (HayKindCatalog.Shows(type))
			{
				mesh = HayKindCatalog.PieceMesh;
				materials = HayKindCatalog.MaterialArray(type);
			}
			else
			{
				ResolveTypeVisual(type, out mesh, out materials);
			}
		}
	}
}
