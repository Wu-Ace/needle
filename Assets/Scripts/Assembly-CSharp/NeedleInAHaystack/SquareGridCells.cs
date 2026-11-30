using UnityEngine;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	[RequireComponent(typeof(GridLayoutGroup))]
	public sealed class SquareGridCells : MonoBehaviour
	{
		private GridLayoutGroup grid;

		private bool pending = true;

		private void OnEnable()
		{
			pending = true;
		}

		private void OnRectTransformDimensionsChange()
		{
			pending = true;
		}

		private void LateUpdate()
		{
			if (pending)
			{
				pending = false;
				Fit();
			}
		}

		public bool Fit()
		{
			if (grid == null)
			{
				grid = GetComponent<GridLayoutGroup>();
			}
			int num = Mathf.Max(1, grid.constraintCount);
			float num2 = ((RectTransform)base.transform).rect.width - (float)grid.padding.horizontal - grid.spacing.x * (float)(num - 1);
			if (num2 <= 0f)
			{
				return false;
			}
			float num3 = Mathf.Floor(num2 / (float)num);
			if (Mathf.Abs(grid.cellSize.x - num3) < 0.5f && Mathf.Abs(grid.cellSize.y - num3) < 0.5f)
			{
				return false;
			}
			grid.cellSize = new Vector2(num3, num3);
			return true;
		}
	}
}
