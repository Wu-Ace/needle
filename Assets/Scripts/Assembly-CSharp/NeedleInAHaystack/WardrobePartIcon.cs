using UnityEngine.UI;

namespace NeedleInAHaystack
{
	public sealed class WardrobePartIcon : Image
	{
		private CrewAppearancePart part;

		public CrewAppearancePart Part
		{
			get
			{
				return part;
			}
			set
			{
				part = value;
				MinimalUiIcons.Set(this, value switch
				{
					CrewAppearancePart.Helmet => "Face", 
					CrewAppearancePart.Gloves => "Gloves", 
					CrewAppearancePart.Boots => "Boots", 
					CrewAppearancePart.Accent => "Strap", 
					_ => "Jumpsuit", 
				});
				base.preserveAspect = true;
				raycastTarget = false;
			}
		}
	}
}
