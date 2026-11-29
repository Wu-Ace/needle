using UnityEngine;

namespace NeedleInAHaystack
{
	[ExecuteAlways]
	[DisallowMultipleComponent]
	public sealed class MenuCrewAppearance : MonoBehaviour
	{
		[SerializeField]
		private Renderer bodyRenderer;

		[SerializeField]
		private CrewAppearanceState appearance;

		private static readonly int CustomizationEnabledId = Shader.PropertyToID("_CrewCustomizationEnabled");

		private static readonly int PartOverrideId = Shader.PropertyToID("_CrewPartOverride");

		private static readonly int TopColorId = Shader.PropertyToID("_CrewTopColor");

		private static readonly int PantsColorId = Shader.PropertyToID("_CrewPantsColor");

		private static readonly int HelmetColorId = Shader.PropertyToID("_CrewHelmetColor");

		private static readonly int GlovesColorId = Shader.PropertyToID("_CrewGlovesColor");

		private static readonly int BootsColorId = Shader.PropertyToID("_CrewBootsColor");

		private static readonly int AccentColorId = Shader.PropertyToID("_CrewAccentColor");

		private static readonly int FaceEnabledId = Shader.PropertyToID("_CrewFaceEnabled");

		private static readonly int FaceExpressionId = Shader.PropertyToID("_CrewFaceExpression");

		private static readonly int FaceColorId = Shader.PropertyToID("_CrewFaceColor");

		private static readonly int HairEnabledId = Shader.PropertyToID("_CrewHairEnabled");

		private MaterialPropertyBlock propertyBlock;

		public Renderer BodyRenderer => bodyRenderer;

		public CrewAppearanceState Appearance => appearance;

		public void Configure(Renderer configuredBodyRenderer, CrewAppearanceState configuredAppearance)
		{
			bodyRenderer = configuredBodyRenderer;
			appearance = configuredAppearance;
			ApplyAppearance();
		}

		private void OnEnable()
		{
			ApplyAppearance();
		}

		private void OnValidate()
		{
			ApplyAppearance();
		}

		public void ApplyAppearance()
		{
			if (!(bodyRenderer == null))
			{
				if (propertyBlock == null)
				{
					propertyBlock = new MaterialPropertyBlock();
				}
				propertyBlock.Clear();
				bodyRenderer.GetPropertyBlock(propertyBlock);
				propertyBlock.SetFloat(CustomizationEnabledId, 1f);
				propertyBlock.SetFloat(PartOverrideId, 0f);
				Color32 color = appearance.GetColor(CrewAppearancePart.Top);
				propertyBlock.SetColor(TopColorId, color);
				propertyBlock.SetColor(PantsColorId, color);
				propertyBlock.SetColor(HelmetColorId, appearance.GetColor(CrewAppearancePart.Helmet));
				propertyBlock.SetColor(GlovesColorId, appearance.GetColor(CrewAppearancePart.Gloves));
				propertyBlock.SetColor(BootsColorId, appearance.GetColor(CrewAppearancePart.Boots));
				propertyBlock.SetColor(AccentColorId, appearance.GetColor(CrewAppearancePart.Accent));
				propertyBlock.SetFloat(FaceEnabledId, 1f);
				propertyBlock.SetFloat(FaceExpressionId, (int)appearance.Expression);
				propertyBlock.SetColor(FaceColorId, Color.black);
				propertyBlock.SetFloat(HairEnabledId, 1f);
				bodyRenderer.SetPropertyBlock(propertyBlock);
			}
		}
	}
}
