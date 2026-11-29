using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	internal sealed class HayToolGpuLoadRenderer : MonoBehaviour
	{
		private const int StrandCount = 7;

		private static readonly Matrix4x4[] LocalInstances = BuildLocalInstances();

		private readonly Matrix4x4[] worldInstances = new Matrix4x4[7];

		private GameObject meshLoad;

		private SearchPileMode meshMode;

		private int pieceCount;

		public void SetPieceCount(int count)
		{
			pieceCount = Mathf.Max(0, count);
			RefreshMeshLoad();
		}

		private void OnDisable()
		{
			if (meshLoad != null)
			{
				meshLoad.SetActive(value: false);
			}
		}

		private void OnEnable()
		{
			RefreshMeshLoad();
		}

		private void RefreshMeshLoad()
		{
			SearchPileMode activeMode = SearchPileModes.ActiveMode;
			if (meshLoad != null && activeMode != meshMode)
			{
				meshLoad.SetActive(value: false);
				Object.Destroy(meshLoad);
				meshLoad = null;
			}
			if (!SearchPileModes.UsesMeshPile(activeMode))
			{
				return;
			}
			if (meshLoad == null && pieceCount > 0)
			{
				meshMode = activeMode;
				meshLoad = new GameObject("Collected pile pieces");
				meshLoad.transform.SetParent(base.transform, worldPositionStays: false);
				for (int i = 0; i < 5; i++)
				{
					GameObject gameObject = SearchPileVisuals.CreateModel(activeMode, goal: false);
					if (!(gameObject == null))
					{
						gameObject.transform.SetParent(meshLoad.transform, worldPositionStays: false);
						gameObject.transform.localScale = Vector3.one * ((activeMode == SearchPileMode.HayInNeedles) ? 0.22f : 0.14f);
						gameObject.transform.localPosition = ((i == 0) ? new Vector3(0f, 0f, -0.1f) : new Vector3((i % 2 == 0) ? 0.04f : (-0.04f), (float)((i + 1) / 2) * 0.065f, -0.1f));
						gameObject.transform.localRotation = Quaternion.Euler((activeMode == SearchPileMode.HayInNeedles) ? 85f : 0f, i * 95, 0f);
						Transform[] componentsInChildren = gameObject.GetComponentsInChildren<Transform>(includeInactive: true);
						for (int j = 0; j < componentsInChildren.Length; j++)
						{
							componentsInChildren[j].gameObject.layer = base.gameObject.layer;
						}
					}
				}
			}
			if (!(meshLoad == null))
			{
				meshLoad.SetActive(base.isActiveAndEnabled && pieceCount > 0);
				int num = Mathf.Min(pieceCount, 5);
				for (int k = 0; k < meshLoad.transform.childCount; k++)
				{
					meshLoad.transform.GetChild(k).gameObject.SetActive(k < num);
				}
			}
		}

		private void LateUpdate()
		{
			if (SearchPileModes.IsMeshLevel)
			{
				return;
			}
			Mesh unitStraw = HayStrandVisualResources.UnitStraw;
			Material hayMaterial = HayStrandVisualResources.HayMaterial;
			if (!(unitStraw == null) && !(hayMaterial == null))
			{
				if (!hayMaterial.enableInstancing)
				{
					hayMaterial.enableInstancing = true;
				}
				Matrix4x4 localToWorldMatrix = base.transform.localToWorldMatrix;
				for (int i = 0; i < 7; i++)
				{
					worldInstances[i] = localToWorldMatrix * LocalInstances[i];
				}
				Graphics.DrawMeshInstanced(unitStraw, 0, hayMaterial, worldInstances, 7, null, ShadowCastingMode.Off, receiveShadows: false, base.gameObject.layer, null, LightProbeUsage.Off, null);
			}
		}

		private static Matrix4x4[] BuildLocalInstances()
		{
			Matrix4x4[] array = new Matrix4x4[7];
			for (int i = 0; i < 7; i++)
			{
				float num = (float)i * 2.3999631f;
				float num2 = ((i == 0) ? 0f : (0.038f + (float)(i % 3) * 0.018f));
				Vector3 pos = new Vector3(Mathf.Cos(num) * num2, (float)(i % 3) * 0.012f, Mathf.Sin(num) * num2 * 0.62f);
				Quaternion q = Quaternion.Euler(82f + (float)(i % 3 - 1) * 7f, num * 57.29578f, (float)(i % 4 - 2) * 4f);
				array[i] = Matrix4x4.TRS(pos, q, new Vector3(0.018f, 0.018f, 0.2f));
			}
			return array;
		}
	}
}
