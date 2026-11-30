using System;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack.Gameplay
{
	public static class DiceLoadingSimulation
	{
		private const float ReleaseHeight = 1.4f;

		private const float MinimumPitch = -10f;

		private const float MaximumPitch = 35f;

		private const float UpwardAimBias = 0.08f;

		private const float ThrowSpinImpulse = 1.4f;

		private const float GroundSize = 400f;

		public static DiceLoadingResult Run(int throws, int seed = 1)
		{
			return Run(throws, seed, 0f);
		}

		public static DiceLoadingResult Run(int throws, int seed, float centerOfMassFraction, float maximumGroundTiltDegrees = 6f, GameObject template = null)
		{
			Scene scene = SceneManager.CreateScene("Dice odds physics " + Guid.NewGuid().ToString("N"), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
			try
			{
				return Run(scene, throws, seed, centerOfMassFraction, maximumGroundTiltDegrees, template);
			}
			finally
			{
				SceneManager.UnloadSceneAsync(scene);
			}
		}

		public static string Sweep(float[] fractions, int throwsEach, int seed = 1)
		{
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.AppendLine($"Dice odds, target {0.5:P0} wins, current fraction {0f:0.###}");
			float[] array = fractions ?? Array.Empty<float>();
			foreach (float centerOfMassFraction in array)
			{
				stringBuilder.AppendLine(Run(throwsEach, seed, centerOfMassFraction).ToString());
			}
			return stringBuilder.ToString();
		}

		public static DiceLoadingResult Run(Scene scene, int throws, int seed, float centerOfMassFraction, float maximumGroundTiltDegrees = 6f, GameObject template = null)
		{
			DiceLoadingResult diceLoadingResult = new DiceLoadingResult
			{
				CenterOfMassFraction = centerOfMassFraction,
				Throws = Math.Max(0, throws)
			};
			PhysicsScene physicsScene = scene.GetPhysicsScene();
			if (!scene.IsValid() || physicsScene == Physics.defaultPhysicsScene)
			{
				throw new InvalidOperationException("The dice odds simulation needs an isolated physics scene.");
			}
			if (template == null)
			{
				template = global::RecoveryArt.LoadModel("BuriedFinds/Dice");
			}
			BoxCollider boxCollider = ((template != null) ? template.GetComponent<BoxCollider>() : null);
			Rigidbody rigidbody = ((template != null) ? template.GetComponent<Rigidbody>() : null);
			DiceFindItem diceFindItem = ((template != null) ? template.GetComponent<DiceFindItem>() : null);
			GameObject gameObject = new GameObject("Dice odds ground");
			GameObject gameObject2 = new GameObject("Dice odds die");
			try
			{
				SceneManager.MoveGameObjectToScene(gameObject, scene);
				SceneManager.MoveGameObjectToScene(gameObject2, scene);
				BoxCollider boxCollider2 = gameObject.AddComponent<BoxCollider>();
				boxCollider2.size = new Vector3(400f, 1f, 400f);
				boxCollider2.center = Vector3.down * 0.5f;
				BoxCollider boxCollider3 = gameObject2.AddComponent<BoxCollider>();
				boxCollider3.size = ((boxCollider != null) ? boxCollider.size : (Vector3.one * 0.3f));
				boxCollider3.center = ((boxCollider != null) ? boxCollider.center : Vector3.zero);
				boxCollider3.sharedMaterial = ((boxCollider != null) ? boxCollider.sharedMaterial : null);
				Rigidbody rigidbody2 = gameObject2.AddComponent<Rigidbody>();
				rigidbody2.mass = ((rigidbody != null) ? rigidbody.mass : 0.6f);
				rigidbody2.linearDamping = ((rigidbody != null) ? rigidbody.linearDamping : 0.05f);
				rigidbody2.angularDamping = ((rigidbody != null) ? rigidbody.angularDamping : 0.3f);
				rigidbody2.interpolation = RigidbodyInterpolation.None;
				rigidbody2.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
				rigidbody2.maxAngularVelocity = 40f;
				System.Random random = new System.Random(seed);
				float num = Mathf.Max(0.001f, Time.fixedDeltaTime);
				int num2 = Mathf.CeilToInt(30f / num);
				for (int i = 0; i < diceLoadingResult.Throws; i++)
				{
					float angle = (float)random.NextDouble() * Mathf.Max(0f, maximumGroundTiltDegrees);
					Quaternion quaternion = Quaternion.AngleAxis((float)random.NextDouble() * 360f, Vector3.up) * Quaternion.AngleAxis(angle, Vector3.right);
					gameObject.transform.SetPositionAndRotation(Vector3.zero, quaternion);
					float y = (float)random.NextDouble() * 360f;
					Vector3 vector = Quaternion.Euler(0f - Mathf.Lerp(-10f, 35f, (float)random.NextDouble()), y, 0f) * Vector3.forward;
					float num3 = (float)random.NextDouble();
					Vector3 normalized = (vector + Vector3.up * 0.08f).normalized;
					Vector3 linearVelocity = ((diceFindItem != null && diceFindItem.Body != null) ? diceFindItem.ResolvePredictedHotbarVelocity(vector, num3) : (normalized * (Mathf.Lerp(2.5f, 10f, num3 * num3 * (3f - 2f * num3)) / rigidbody2.mass)));
					rigidbody2.isKinematic = false;
					gameObject2.transform.SetPositionAndRotation(quaternion * Vector3.up * 1.4f, DicePolicy.RandomOrientation((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble()));
					rigidbody2.position = gameObject2.transform.position;
					rigidbody2.rotation = gameObject2.transform.rotation;
					rigidbody2.centerOfMass = DicePolicy.LoadedCenterOfMass(boxCollider3, centerOfMassFraction);
					rigidbody2.linearVelocity = linearVelocity;
					rigidbody2.angularVelocity = DicePolicy.RandomSpin((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble());
					Vector3 vector2 = Vector3.Cross(Vector3.up, normalized);
					if (vector2.sqrMagnitude < 0.01f)
					{
						vector2 = Vector3.right;
					}
					rigidbody2.AddTorque(vector2.normalized * 1.4f, ForceMode.Impulse);
					rigidbody2.WakeUp();
					Physics.SyncTransforms();
					float num4 = 0f;
					float num5 = -1f;
					int num6 = 0;
					for (int j = 1; j <= num2; j++)
					{
						physicsScene.Simulate(num);
						float num7 = (float)j * num;
						if (rigidbody2.position.y < -20f)
						{
							break;
						}
						float magnitude = rigidbody2.angularVelocity.magnitude;
						num4 += magnitude * num;
						bool flag = rigidbody2.IsSleeping();
						if ((!flag && (!(rigidbody2.linearVelocity.sqrMagnitude <= 0.0036f) || !(magnitude <= 0.3f))) || num7 < 0.3f)
						{
							num5 = -1f;
							continue;
						}
						if (num5 < 0f)
						{
							num5 = num7;
						}
						if (flag || !(num7 - num5 < 0.5f))
						{
							if (num4 >= MathF.PI * 2f)
							{
								num6 = DicePolicy.FaceUp(rigidbody2.rotation);
							}
							break;
						}
					}
					if (num6 >= 1 && num6 <= 6)
					{
						diceLoadingResult.FaceCounts[num6]++;
						diceLoadingResult.Scored++;
					}
					else
					{
						diceLoadingResult.Void++;
					}
				}
				return diceLoadingResult;
			}
			finally
			{
				Release(gameObject2);
				Release(gameObject);
			}
		}

		private static void Release(GameObject target)
		{
			if (!(target == null))
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(target);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(target);
				}
			}
		}
	}
}
