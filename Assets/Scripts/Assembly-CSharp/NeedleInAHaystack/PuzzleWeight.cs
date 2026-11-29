using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(Rigidbody), typeof(Collider), typeof(GrabbableBody))]
	public sealed class PuzzleWeight : MonoBehaviour
	{
		[SerializeField]
		[Min(1f)]
		private int weightTenths = 10;

		[SerializeField]
		private Rigidbody body;

		[SerializeField]
		private Collider footprintCollider;

		[SerializeField]
		private GrabbableBody grabbable;

		[SerializeField]
		private TextMesh weightLabel;

		[SerializeField]
		private bool showWeightLabel;

		[SerializeField]
		private Color labelColor = new Color(0.05f, 0.05f, 0.06f, 1f);

		public int WeightTenths => Mathf.Max(1, weightTenths);

		public Rigidbody Body
		{
			get
			{
				ResolveReferences();
				return body;
			}
		}

		public Collider FootprintCollider
		{
			get
			{
				ResolveReferences();
				return footprintCollider;
			}
		}

		public GrabbableBody Grabbable
		{
			get
			{
				ResolveReferences();
				return grabbable;
			}
		}

		public bool IsHeld
		{
			get
			{
				if (Grabbable != null)
				{
					return Grabbable.HasAnyReservation;
				}
				return false;
			}
		}

		public TextMesh WeightLabel => weightLabel;

		private void Reset()
		{
			ResolveReferences();
			EnsureWeightLabel();
		}

		private void Awake()
		{
			ResolveReferences();
			EnsureWeightLabel();
		}

		private void OnValidate()
		{
			weightTenths = Mathf.Max(1, weightTenths);
			ResolveReferences();
			UpdateWeightLabel();
		}

		public void Configure(int configuredWeightTenths, Collider configuredFootprint = null)
		{
			weightTenths = Mathf.Max(1, configuredWeightTenths);
			if (configuredFootprint != null)
			{
				footprintCollider = configuredFootprint;
			}
			ResolveReferences();
			EnsureWeightLabel();
		}

		public void SetLabelVisible(bool visible)
		{
			showWeightLabel = visible;
			EnsureWeightLabel();
			if (weightLabel != null)
			{
				weightLabel.gameObject.SetActive(visible);
			}
		}

		private void ResolveReferences()
		{
			if (body == null)
			{
				body = GetComponent<Rigidbody>();
			}
			if (footprintCollider == null)
			{
				footprintCollider = GetComponent<Collider>();
			}
			if (grabbable == null)
			{
				grabbable = GetComponent<GrabbableBody>();
			}
		}

		private void EnsureWeightLabel()
		{
			if (weightLabel == null)
			{
				Transform transform = base.transform.Find("Puzzle Weight Label");
				if (transform != null)
				{
					weightLabel = transform.GetComponent<TextMesh>();
				}
			}
			if (weightLabel == null)
			{
				GameObject gameObject = new GameObject("Puzzle Weight Label");
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				weightLabel = gameObject.AddComponent<TextMesh>();
			}
			weightLabel.anchor = TextAnchor.MiddleCenter;
			weightLabel.alignment = TextAlignment.Center;
			weightLabel.fontSize = 64;
			weightLabel.characterSize = 0.075f;
			weightLabel.color = labelColor;
			weightLabel.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
			if (footprintCollider != null)
			{
				Bounds localBounds = GetLocalBounds(footprintCollider);
				weightLabel.transform.localPosition = new Vector3(localBounds.center.x, localBounds.max.y + 0.012f, localBounds.center.z);
			}
			weightLabel.transform.localScale = Vector3.one;
			weightLabel.gameObject.SetActive(showWeightLabel);
			MeshRenderer component = weightLabel.GetComponent<MeshRenderer>();
			if (component != null)
			{
				component.shadowCastingMode = ShadowCastingMode.Off;
				component.receiveShadows = false;
			}
			UpdateWeightLabel();
		}

		private void UpdateWeightLabel()
		{
			if (weightLabel != null)
			{
				weightLabel.text = ExactWeightScaleObjective.FormatTenths(WeightTenths);
			}
		}

		private static Bounds GetLocalBounds(Collider source)
		{
			if (source is BoxCollider boxCollider)
			{
				return new Bounds(boxCollider.center, boxCollider.size);
			}
			Bounds bounds = source.bounds;
			Vector3 lhs = source.transform.InverseTransformPoint(bounds.min);
			Vector3 rhs = source.transform.InverseTransformPoint(bounds.max);
			Bounds result = default;
			result.SetMinMax(Vector3.Min(lhs, rhs), Vector3.Max(lhs, rhs));
			return result;
		}
	}
}
