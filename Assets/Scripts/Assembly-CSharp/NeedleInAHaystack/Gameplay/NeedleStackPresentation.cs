using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	internal sealed class NeedleStackPresentation : MonoBehaviour
	{
		private HaystackDirector director;

		private void Awake()
		{
			director = GetComponent<HaystackDirector>();
		}

		private void Update()
		{
			Sync();
		}

		internal void Sync()
		{
			int num;
			int objectiveIsHay;
			if (director != null && director.IsSpawned && director.IsClient)
			{
				num = (director.IsNeedleStack ? 1 : 0);
				if (num != 0)
				{
					objectiveIsHay = (director.ObjectiveIsHay ? 1 : 0);
					goto IL_0047;
				}
			}
			else
			{
				num = 0;
			}
			objectiveIsHay = 0;
			goto IL_0047;
			IL_0047:
			NeedleStackLook.SetRun((byte)num != 0, (byte)objectiveIsHay != 0);
		}

		private void OnDisable()
		{
			NeedleStackLook.SetRun(active: false, objectiveIsHay: false);
		}
	}
}
