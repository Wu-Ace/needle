// Unity Collections generates this registration when compiling the project.
#if !UNITY_5_3_OR_NEWER
using System;
using NeedleInAHaystack.Gameplay;
using Unity.Jobs;
using UnityEngine;


internal class __JobReflectionRegistrationOutput__1221673671587648887
{
	public static void CreateJobReflectionData()
	{
		try
		{
			IJobExtensions.EarlyJobInit<HayExcavationCollider.CollisionCookJob>();
			IJobParallelForExtensions.EarlyJobInit<PhysicsHayCollider.BakeJob>();
		}
		catch (Exception ex)
		{
			EarlyInitHelpers.JobReflectionDataCreationFailed(ex);
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
	public static void EarlyInit()
	{
		CreateJobReflectionData();
	}
}

#endif
