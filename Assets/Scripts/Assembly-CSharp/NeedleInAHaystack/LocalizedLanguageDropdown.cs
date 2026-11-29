using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace NeedleInAHaystack
{
	public sealed class LocalizedLanguageDropdown : TMP_Dropdown
	{
		private IReadOnlyList<string> optionCodes = Array.Empty<string>();

		private GameObject lastDropdownList;

		public void SetOptionCodes(IReadOnlyList<string> codes)
		{
			optionCodes = codes ?? Array.Empty<string>();
		}

		public override void OnPointerClick(PointerEventData eventData)
		{
			base.OnPointerClick(eventData);
			ApplyItemFonts();
		}

		public override void OnSubmit(BaseEventData eventData)
		{
			base.OnSubmit(eventData);
			ApplyItemFonts();
		}

		protected override GameObject CreateDropdownList(GameObject template)
		{
			lastDropdownList = base.CreateDropdownList(template);
			if (base.isActiveAndEnabled)
			{
				StartCoroutine(RefontNextFrame(lastDropdownList));
			}
			return lastDropdownList;
		}

		private IEnumerator RefontNextFrame(GameObject list)
		{
			yield return null;
			if (list != null && list == lastDropdownList)
			{
				ApplyItemFonts();
			}
		}

		public void ApplyCaptionFont(string code)
		{
			ApplyFont(base.captionText, code);
		}

		private void ApplyItemFonts()
		{
			if (!(lastDropdownList == null) && optionCodes.Count != 0)
			{
				DropdownItem[] componentsInChildren = lastDropdownList.GetComponentsInChildren<DropdownItem>(includeInactive: false);
				int num = Mathf.Min(optionCodes.Count, componentsInChildren.Length);
				for (int i = 0; i < num; i++)
				{
					ApplyFont((componentsInChildren[i].text != null) ? componentsInChildren[i].text : componentsInChildren[i].GetComponentInChildren<TMP_Text>(includeInactive: true), optionCodes[i]);
				}
			}
		}

		private static void ApplyFont(TMP_Text label, string code)
		{
			if (!(label == null))
			{
				GameLocalizationCatalog catalog = GameLocalization.Catalog;
				TMP_FontAsset tMP_FontAsset = ((catalog != null) ? catalog.Font(code) : null) ?? GameUiTypography.MainFont;
				if (!(tMP_FontAsset == null))
				{
					GameUiTypography.KeepOwnFont(label);
					label.font = tMP_FontAsset;
					label.fontSharedMaterial = tMP_FontAsset.material;
					GameLocalization.KeepOriginal(label);
				}
			}
		}
	}
}
