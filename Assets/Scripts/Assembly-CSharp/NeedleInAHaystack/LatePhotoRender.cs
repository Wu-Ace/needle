using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(32000)]
	internal sealed class LatePhotoRender : MonoBehaviour
	{
		private static LatePhotoRender instance;

		private readonly List<Action> queued = new List<Action>();

		private readonly List<Action> running = new List<Action>();

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatic()
		{
			instance = null;
		}

		internal static void Schedule(Action render)
		{
			if (render != null)
			{
				if (instance == null)
				{
					GameObject obj = new GameObject("Late photo render")
					{
						hideFlags = HideFlags.HideAndDontSave
					};
					UnityEngine.Object.DontDestroyOnLoad(obj);
					instance = obj.AddComponent<LatePhotoRender>();
				}
				instance.queued.Add(render);
			}
		}

		private void LateUpdate()
		{
			if (queued.Count == 0)
			{
				return;
			}
			running.Clear();
			running.AddRange(queued);
			queued.Clear();
			foreach (Action item in running)
			{
				try
				{
					item();
				}
				catch (Exception ex)
				{
					Debug.LogWarning("Photo render failed: " + ex.Message);
				}
			}
			running.Clear();
		}
	}
}
