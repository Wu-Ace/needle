using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	internal sealed class ModalCanvasIsolation : MonoBehaviour
	{
		private readonly List<Canvas> hiddenCanvases = new List<Canvas>();

		private readonly List<GraphicRaycaster> hiddenRaycasters = new List<GraphicRaycaster>();

		private Canvas modalCanvas;

		private GameObject previousSelection;

		private float nextDiscovery;

		public static bool IsActive { get; private set; }

		public static void Ensure(GameObject dialog)
		{
			if (dialog.GetComponent<ModalCanvasIsolation>() == null)
			{
				dialog.AddComponent<ModalCanvasIsolation>();
			}
		}

		private void OnEnable()
		{
			modalCanvas = GetComponent<Canvas>();
			if (modalCanvas == null)
			{
				modalCanvas = base.gameObject.AddComponent<Canvas>();
			}
			modalCanvas.overrideSorting = true;
			modalCanvas.sortingOrder = 32760;
			modalCanvas.enabled = true;
			if (GetComponent<GraphicRaycaster>() == null)
			{
				base.gameObject.AddComponent<GraphicRaycaster>();
			}
			previousSelection = ((EventSystem.current != null) ? EventSystem.current.currentSelectedGameObject : null);
			if (EventSystem.current != null)
			{
				EventSystem.current.SetSelectedGameObject(null);
			}
			IsActive = true;
			Canvas[] componentsInParent = GetComponentsInParent<Canvas>();
			foreach (Canvas canvas in componentsInParent)
			{
				HideCanvas(canvas);
			}
			Discover();
		}

		private void LateUpdate()
		{
			if (Time.unscaledTime >= nextDiscovery)
			{
				Discover();
			}
			foreach (Canvas hiddenCanvase in hiddenCanvases)
			{
				if (hiddenCanvase != null)
				{
					hiddenCanvase.enabled = false;
				}
			}
			foreach (GraphicRaycaster hiddenRaycaster in hiddenRaycasters)
			{
				if (hiddenRaycaster != null)
				{
					hiddenRaycaster.enabled = false;
				}
			}
		}

		private void Discover()
		{
			nextDiscovery = Time.unscaledTime + 0.2f;
			Canvas[] array = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
			foreach (Canvas canvas in array)
			{
				HideCanvas(canvas);
			}
		}

		private void HideCanvas(Canvas canvas)
		{
			if (canvas == modalCanvas || canvas.transform.IsChildOf(base.transform) || !canvas.enabled)
			{
				return;
			}
			if (!hiddenCanvases.Contains(canvas))
			{
				hiddenCanvases.Add(canvas);
			}
			canvas.enabled = false;
			GraphicRaycaster[] components = canvas.GetComponents<GraphicRaycaster>();
			foreach (GraphicRaycaster graphicRaycaster in components)
			{
				if (graphicRaycaster.enabled)
				{
					if (!hiddenRaycasters.Contains(graphicRaycaster))
					{
						hiddenRaycasters.Add(graphicRaycaster);
					}
					graphicRaycaster.enabled = false;
				}
			}
		}

		private void OnDisable()
		{
			foreach (Canvas hiddenCanvase in hiddenCanvases)
			{
				if (hiddenCanvase != null)
				{
					hiddenCanvase.enabled = true;
				}
			}
			foreach (GraphicRaycaster hiddenRaycaster in hiddenRaycasters)
			{
				if (hiddenRaycaster != null)
				{
					hiddenRaycaster.enabled = true;
				}
			}
			hiddenCanvases.Clear();
			hiddenRaycasters.Clear();
			IsActive = false;
			if (previousSelection != null && previousSelection.activeInHierarchy && EventSystem.current != null)
			{
				EventSystem.current.SetSelectedGameObject(previousSelection);
			}
			previousSelection = null;
		}
	}
}
