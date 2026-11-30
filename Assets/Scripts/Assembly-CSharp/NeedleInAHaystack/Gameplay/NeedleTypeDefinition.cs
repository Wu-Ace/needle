namespace NeedleInAHaystack.Gameplay
{
	public readonly struct NeedleTypeDefinition
	{
		public readonly string Name;

		public readonly string ModelResource;

		public readonly string MaterialResource;

		public bool UsesStandardModel => string.IsNullOrEmpty(ModelResource);

		public bool HasVariantMaterial => !string.IsNullOrEmpty(MaterialResource);

		public NeedleTypeDefinition(string name, string modelResource = "", string materialResource = "")
		{
			Name = name;
			ModelResource = modelResource ?? string.Empty;
			MaterialResource = materialResource ?? string.Empty;
		}
	}
}
