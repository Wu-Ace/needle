using UnityEngine;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(-1000)]
	public sealed class GamePhysicsBootstrap : MonoBehaviour
	{
		[SerializeField]
		[Range(30f, 120f)]
		private int physicsRate = 60;

		[SerializeField]
		[Range(4f, 20f)]
		private int solverIterations = 8;

		[SerializeField]
		[Range(1f, 10f)]
		private int solverVelocityIterations = 3;

		private void Awake()
		{
			Time.fixedDeltaTime = 1f / (float)Mathf.Clamp(physicsRate, 30, 120);
			Physics.defaultSolverIterations = solverIterations;
			Physics.defaultSolverVelocityIterations = solverVelocityIterations;
			Physics.defaultMaxDepenetrationVelocity = 10f;
		}
	}
}
