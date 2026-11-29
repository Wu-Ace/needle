using System;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(-1100)]
	[DisallowMultipleComponent]
	public sealed class SeededSupplyPile : MonoBehaviour
	{
		[Serializable]
		private struct PropPresentation
		{
			public GrabbableBody Prop;

			public Collider[] Colliders;

			public bool[] ColliderEnabled;

			public Renderer[] Renderers;

			public bool[] RendererEnabled;
		}

		[Header("Recipe binding")]
		[SerializeField]
		[Range(0f, 7f)]
		private int stageIndex;

		[SerializeField]
		private IndoorStageSection section;

		[Tooltip("Seven entries in IndoorRunRecipeGenerator catalog order.")]
		[SerializeField]
		private GrabbableBody[] catalogProps = Array.Empty<GrabbableBody>();

		[Tooltip("Recipe-owned cargo such as the insertion cube; its objective controls visibility.")]
		[SerializeField]
		private GrabbableBody[] objectiveCargo = Array.Empty<GrabbableBody>();

		[SerializeField]
		private HandheldItem[] tools = Array.Empty<HandheldItem>();

		[SerializeField]
		private Vector3 leftGroundAnchor;

		[SerializeField]
		private Vector3 rightGroundAnchor;

		private PropPresentation[] presentation = Array.Empty<PropPresentation>();

		private IndoorRunRecipeCoordinator subscribedCoordinator;

		private bool snapshotsCaptured;

		private bool recipeApplied;

		private int appliedContentSeed;

		private IndoorSupplySide appliedSide;

		private uint selectedMask;

		public int StageIndex => stageIndex;

		public IReadOnlyList<GrabbableBody> CatalogProps => catalogProps;

		public IReadOnlyList<HandheldItem> Tools => tools;

		public IReadOnlyList<GrabbableBody> ObjectiveCargo => objectiveCargo;

		public uint SelectedMask => selectedMask;

		private void Awake()
		{
			Normalize();
			CapturePresentation();
		}

		private void OnEnable()
		{
			TryBindCoordinator();
		}

		private void Start()
		{
			CapturePresentation(refresh: true);
			TryBindCoordinator();
			ApplyCurrentRecipe();
		}

		private void OnDisable()
		{
			UnbindCoordinator();
		}

		private void LateUpdate()
		{
			if (subscribedCoordinator == null)
			{
				TryBindCoordinator();
				ApplyCurrentRecipe();
			}
			if (recipeApplied)
			{
				ReassertPresentation();
			}
		}

		private void OnValidate()
		{
			stageIndex = Mathf.Clamp(stageIndex, 0, 7);
			Normalize();
		}

		public void Configure(int configuredStageIndex, IndoorStageSection configuredSection, GrabbableBody[] configuredCatalogProps, GrabbableBody[] configuredObjectiveCargo, HandheldItem[] configuredTools, Vector3 configuredLeftGroundAnchor, Vector3 configuredRightGroundAnchor)
		{
			stageIndex = Mathf.Clamp(configuredStageIndex, 0, 7);
			section = configuredSection;
			catalogProps = configuredCatalogProps ?? Array.Empty<GrabbableBody>();
			objectiveCargo = configuredObjectiveCargo ?? Array.Empty<GrabbableBody>();
			tools = configuredTools ?? Array.Empty<HandheldItem>();
			leftGroundAnchor = configuredLeftGroundAnchor;
			rightGroundAnchor = configuredRightGroundAnchor;
			snapshotsCaptured = false;
			CapturePresentation();
		}

		public void ApplyRecipe(IndoorStageRecipe recipe)
		{
			if (recipe.StageIndex == stageIndex)
			{
				CapturePresentation();
				selectedMask = recipe.SelectedPropMask;
				bool num = !recipeApplied || appliedContentSeed != recipe.ContentSeed || appliedSide != recipe.SupplySide;
				recipeApplied = true;
				appliedContentSeed = recipe.ContentSeed;
				appliedSide = recipe.SupplySide;
				if (num && ShouldAuthorPhysicsPose())
				{
					ArrangeSelectedContent(recipe);
				}
				ReassertPresentation();
			}
		}

		public void ReassertPresentation()
		{
			if (!recipeApplied)
			{
				return;
			}
			bool flag = section == null || section.RuntimeState != IndoorStageSectionState.Future;
			bool flag2 = section == null || section.RuntimeState == IndoorStageSectionState.Active;
			bool flag3 = ShouldAuthorPhysicsPose();
			for (int i = 0; i < presentation.Length; i++)
			{
				PropPresentation propPresentation = presentation[i];
				bool flag4 = i < 32 && (selectedMask & (uint)(1 << i)) != 0;
				for (int j = 0; j < propPresentation.Colliders.Length; j++)
				{
					Collider collider = propPresentation.Colliders[j];
					if (collider != null)
					{
						collider.enabled = (flag4 & flag) && propPresentation.ColliderEnabled[j];
					}
				}
				for (int k = 0; k < propPresentation.Renderers.Length; k++)
				{
					Renderer renderer = propPresentation.Renderers[k];
					if (renderer != null)
					{
						renderer.enabled = flag4 && propPresentation.RendererEnabled[k];
					}
				}
				Rigidbody rigidbody = ((propPresentation.Prop != null) ? propPresentation.Prop.Body : null);
				if (flag3 && rigidbody != null && (!flag4 || !flag2) && !rigidbody.isKinematic)
				{
					rigidbody.linearVelocity = Vector3.zero;
					rigidbody.angularVelocity = Vector3.zero;
					rigidbody.isKinematic = true;
					rigidbody.Sleep();
				}
			}
			if (flag3 && !flag2)
			{
				FreezeAncillaryBodies();
			}
		}

		private void FreezeAncillaryBodies()
		{
			for (int i = 0; i < tools.Length; i++)
			{
				FreezeBody((tools[i] != null) ? tools[i].Body : null);
			}
			for (int j = 0; j < objectiveCargo.Length; j++)
			{
				FreezeBody((objectiveCargo[j] != null) ? objectiveCargo[j].Body : null);
			}
		}

		private static void FreezeBody(Rigidbody body)
		{
			if (!(body == null) && !body.isKinematic)
			{
				body.linearVelocity = Vector3.zero;
				body.angularVelocity = Vector3.zero;
				body.isKinematic = true;
				body.Sleep();
			}
		}

		private void ArrangeSelectedContent(IndoorStageRecipe recipe)
		{
			Vector3 vector = ((recipe.SupplySide == IndoorSupplySide.Left) ? leftGroundAnchor : rightGroundAnchor);
			int[] array = BuildSelectedOrder(recipe.SelectedPropMask, recipe.ContentSeed);
			for (int i = 0; i < array.Length; i++)
			{
				int num = array[i];
				GrabbableBody grabbableBody = catalogProps[num];
				if (!(grabbableBody == null))
				{
					Vector3 vector2 = ComputeCatalogSlotOffset(i);
					float y = QuarterTurn(recipe.ContentSeed, num, 17);
					Quaternion rotation = Quaternion.Euler(0f, y, 0f);
					Vector3 groundPosition = vector + vector2;
					PropPresentation propPresentation = presentation[num];
					SetGroundedPose(grabbableBody.Body, propPresentation.Colliders, propPresentation.ColliderEnabled, groundPosition, rotation);
					grabbableBody.CaptureResetPose();
				}
			}
			for (int j = 0; j < tools.Length; j++)
			{
				HandheldItem handheldItem = tools[j];
				if (!(handheldItem == null))
				{
					Vector3 groundPosition2 = vector + ComputeToolSlotOffset(j);
					Quaternion rotation2 = handheldItem.transform.rotation;
					SetGroundedPose(handheldItem.Body, new Collider[1] { handheldItem.PickupCollider }, new bool[1] { handheldItem.PickupCollider != null }, groundPosition2, rotation2);
					handheldItem.RecaptureResetPoseAtCurrentWorldPose();
				}
			}
			for (int k = 0; k < objectiveCargo.Length; k++)
			{
				GrabbableBody grabbableBody2 = objectiveCargo[k];
				if (!(grabbableBody2 == null))
				{
					Vector3 groundPosition3 = vector + new Vector3(((float)k - (float)(objectiveCargo.Length - 1) * 0.5f) * 1.5f, 0f, -2.9f);
					Collider[] componentsInChildren = grabbableBody2.GetComponentsInChildren<Collider>(includeInactive: true);
					SetGroundedPose(grabbableBody2.Body, componentsInChildren, BuildGroundingMask(componentsInChildren), groundPosition3, Quaternion.Euler(0f, QuarterTurn(recipe.ContentSeed, k, 97), 0f));
					grabbableBody2.CaptureResetPose();
				}
			}
		}

		public static Vector3 ComputeCatalogSlotOffset(int slot)
		{
			int num = Mathf.Max(0, slot);
			int num2 = num % 4;
			int num3 = num / 4;
			return new Vector3(((float)num2 - 1.5f) * 4.7f, 0f, (float)num3 * 4.6f);
		}

		public static Vector3 ComputeToolSlotOffset(int slot)
		{
			return slot switch
			{
				0 => new Vector3(-3f, 0f, -4.8f), 
				1 => new Vector3(0f, 0f, -5.4f), 
				2 => new Vector3(2.6f, 0f, -4.8f), 
				3 => new Vector3(4f, 0f, -4.8f), 
				_ => new Vector3(4f + (float)(slot - 3) * 1.4f, 0f, -4.8f), 
			};
		}

		private static void SetGroundedPose(Rigidbody body, Collider[] colliders, bool[] authoredEnabled, Vector3 groundPosition, Quaternion rotation)
		{
			if (body == null)
			{
				return;
			}
			body.isKinematic = true;
			body.position = new Vector3(groundPosition.x, groundPosition.y + 5f, groundPosition.z);
			body.rotation = rotation;
			bool[] array = new bool[colliders.Length];
			for (int i = 0; i < colliders.Length; i++)
			{
				Collider collider = colliders[i];
				array[i] = collider != null && collider.enabled;
				bool flag = collider != null && !collider.isTrigger && i < authoredEnabled.Length && authoredEnabled[i];
				if (collider != null)
				{
					collider.enabled = flag;
				}
			}
			Physics.SyncTransforms();
			float num = float.PositiveInfinity;
			foreach (Collider collider2 in colliders)
			{
				if (collider2 != null && collider2.enabled && !collider2.isTrigger)
				{
					num = Mathf.Min(num, collider2.bounds.min.y);
				}
			}
			for (int k = 0; k < colliders.Length; k++)
			{
				if (colliders[k] != null)
				{
					colliders[k].enabled = array[k];
				}
			}
			float num2 = (float.IsFinite(num) ? (groundPosition.y + 0.035f - num) : 0f);
			body.position += Vector3.up * num2;
			body.isKinematic = false;
			body.linearVelocity = Vector3.zero;
			body.angularVelocity = Vector3.zero;
			body.Sleep();
			NetworkTransform component = body.GetComponent<NetworkTransform>();
			if (component != null && component.IsSpawned && component.IsServer)
			{
				component.Teleport(body.position, body.rotation, body.transform.localScale);
			}
		}

		private static bool[] BuildGroundingMask(Collider[] colliders)
		{
			bool[] array = new bool[colliders.Length];
			for (int i = 0; i < colliders.Length; i++)
			{
				array[i] = colliders[i] != null && !colliders[i].isTrigger;
			}
			return array;
		}

		private static int[] BuildSelectedOrder(uint mask, int seed)
		{
			List<int> list = new List<int>(7);
			for (int i = 0; i < 7; i++)
			{
				if ((mask & (uint)(1 << i)) != 0)
				{
					list.Add(i);
				}
			}
			uint num = (uint)(seed ^ -1521486534);
			for (int num2 = list.Count - 1; num2 > 0; num2--)
			{
				num = NextState(num);
				int num3 = (int)(num % (uint)(num2 + 1));
				List<int> list2 = list;
				int index = num2;
				List<int> list3 = list;
				int index2 = num3;
				int num4 = list[num3];
				int num5 = list[num2];
				int num6 = (list2[index] = num4);
				num6 = (list3[index2] = num5);
			}
			return list.ToArray();
		}

		private static float QuarterTurn(int seed, int index, int salt)
		{
			return (float)(NextState((uint)(seed ^ (index * 397 + salt))) & 3) * 90f;
		}

		private static uint NextState(uint value)
		{
			value = ((value == 0) ? 2654435769u : value);
			value ^= value << 13;
			value ^= value >> 17;
			value ^= value << 5;
			if (value != 0)
			{
				return value;
			}
			return 2738958700u;
		}

		private void CapturePresentation(bool refresh = false)
		{
			if (snapshotsCaptured && !refresh)
			{
				return;
			}
			Dictionary<Collider, bool> dictionary = new Dictionary<Collider, bool>();
			Dictionary<Renderer, bool> dictionary2 = new Dictionary<Renderer, bool>();
			if (snapshotsCaptured)
			{
				for (int i = 0; i < presentation.Length; i++)
				{
					PropPresentation propPresentation = presentation[i];
					for (int j = 0; j < propPresentation.Colliders.Length; j++)
					{
						if (propPresentation.Colliders[j] != null)
						{
							dictionary[propPresentation.Colliders[j]] = propPresentation.ColliderEnabled[j];
						}
					}
					for (int k = 0; k < propPresentation.Renderers.Length; k++)
					{
						if (propPresentation.Renderers[k] != null)
						{
							dictionary2[propPresentation.Renderers[k]] = propPresentation.RendererEnabled[k];
						}
					}
				}
			}
			Normalize();
			presentation = new PropPresentation[catalogProps.Length];
			for (int l = 0; l < catalogProps.Length; l++)
			{
				GrabbableBody grabbableBody = catalogProps[l];
				Collider[] array = ((grabbableBody != null) ? grabbableBody.GetComponentsInChildren<Collider>(includeInactive: true) : Array.Empty<Collider>());
				Renderer[] array2 = ((grabbableBody != null) ? grabbableBody.GetComponentsInChildren<Renderer>(includeInactive: true) : Array.Empty<Renderer>());
				List<Renderer> list = new List<Renderer>(array2.Length);
				foreach (Renderer renderer in array2)
				{
					if (renderer != null && renderer.GetComponent<TextMesh>() == null)
					{
						list.Add(renderer);
					}
				}
				Renderer[] array3 = list.ToArray();
				bool[] array4 = new bool[array.Length];
				bool[] array5 = new bool[array3.Length];
				for (int n = 0; n < array.Length; n++)
				{
					array4[n] = array[n] != null && (dictionary.TryGetValue(array[n], out var value) ? value : array[n].enabled);
				}
				for (int num = 0; num < array3.Length; num++)
				{
					array5[num] = array3[num] != null && (dictionary2.TryGetValue(array3[num], out var value2) ? value2 : array3[num].enabled);
				}
				presentation[l] = new PropPresentation
				{
					Prop = grabbableBody,
					Colliders = array,
					ColliderEnabled = array4,
					Renderers = array3,
					RendererEnabled = array5
				};
			}
			snapshotsCaptured = true;
		}

		private void TryBindCoordinator()
		{
			IndoorRunRecipeCoordinator instance = IndoorRunRecipeCoordinator.Instance;
			if (!(instance == subscribedCoordinator))
			{
				UnbindCoordinator();
				subscribedCoordinator = instance;
				if (subscribedCoordinator != null)
				{
					subscribedCoordinator.RecipeChanged += HandleRecipeChanged;
				}
			}
		}

		private void UnbindCoordinator()
		{
			if (subscribedCoordinator != null)
			{
				subscribedCoordinator.RecipeChanged -= HandleRecipeChanged;
				subscribedCoordinator = null;
			}
		}

		private void HandleRecipeChanged(IndoorRunRecipe _)
		{
			ApplyCurrentRecipe();
		}

		private void ApplyCurrentRecipe()
		{
			if (subscribedCoordinator != null && subscribedCoordinator.TryGetStageRecipe(stageIndex, out var recipe))
			{
				ApplyRecipe(recipe);
			}
		}

		private static bool ShouldAuthorPhysicsPose()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (!(singleton == null) && singleton.IsListening)
			{
				return singleton.IsServer;
			}
			return true;
		}

		private void Normalize()
		{
			if (catalogProps == null)
			{
				catalogProps = Array.Empty<GrabbableBody>();
			}
			if (objectiveCargo == null)
			{
				objectiveCargo = Array.Empty<GrabbableBody>();
			}
			if (tools == null)
			{
				tools = Array.Empty<HandheldItem>();
			}
		}
	}
}
