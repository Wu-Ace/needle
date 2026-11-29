using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class MenuPhysicsHeap : MonoBehaviour
	{
		internal const string MenuSceneName = "Lobby";

		private HayDomeRenderer dome;

		private PhysicsHayRenderer heap;

		private bool built;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			SceneManager.sceneLoaded -= OnSceneLoaded;
			SceneManager.sceneLoaded += OnSceneLoaded;
			for (int i = 0; i < SceneManager.sceneCount; i++)
			{
				Attach(SceneManager.GetSceneAt(i));
			}
		}

		private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
		{
			Attach(scene);
		}

		private static void Attach(Scene scene)
		{
			if (!scene.IsValid() || !scene.isLoaded || scene.name != "Lobby")
			{
				return;
			}
			GameObject[] rootGameObjects = scene.GetRootGameObjects();
			for (int i = 0; i < rootGameObjects.Length; i++)
			{
				HayDomeRenderer[] componentsInChildren = rootGameObjects[i].GetComponentsInChildren<HayDomeRenderer>(includeInactive: true);
				foreach (HayDomeRenderer hayDomeRenderer in componentsInChildren)
				{
					if (hayDomeRenderer.GetComponent<HaystackDirector>() == null && hayDomeRenderer.GetComponent<MenuPhysicsHeap>() == null)
					{
						hayDomeRenderer.gameObject.AddComponent<MenuPhysicsHeap>();
					}
				}
			}
		}

		private void Awake()
		{
			dome = GetComponent<HayDomeRenderer>();
		}

		private void LateUpdate()
		{
			if (!built && !(dome == null))
			{
				built = true;
				HayDomeLayout hayDomeLayout = dome.Layout.Validated();
				HayHeightfield hayHeightfield = HayHeightfield.Generate(hayDomeLayout.center, hayDomeLayout.radius, hayDomeLayout.height, Mathf.Max(1, hayDomeLayout.strandCount), hayDomeLayout.seed);
				hayHeightfield.FollowGround(TerrainSandService.TryGetTerrainHeight);
				GameObject gameObject = new GameObject("Menu Physics Haystack")
				{
					hideFlags = (HideFlags.DontSave | HideFlags.HideInHierarchy)
				};
				SceneManager.MoveGameObjectToScene(gameObject, base.gameObject.scene);
				heap = gameObject.AddComponent<PhysicsHayRenderer>();
				heap.Bind(hayHeightfield, dome.BaseColor, dome.TipColor, dome.DarkColor, hayDomeLayout.height, 1f, hayDomeLayout.seed);
				heap.UploadChunks(null);
				dome.enabled = false;
				base.enabled = false;
			}
		}

		private void OnDestroy()
		{
			if (heap != null)
			{
				Object.Destroy(heap.gameObject);
			}
		}
	}
}
