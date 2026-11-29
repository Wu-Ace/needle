using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class RescueCrewHangMotion : IDisposable
	{
		private sealed class Part
		{
			internal Transform bone;

			internal Rigidbody body;

			internal Vector3 position;

			internal Vector3 localPosition;

			internal Quaternion rotation;

			internal Quaternion localRotation;

			internal HumanBodyBones kind;
		}

		private readonly Transform root;

		private readonly List<Part> parts = new List<Part>();

		private readonly Dictionary<Transform, Part> byBone = new Dictionary<Transform, Part>();

		private readonly Scene scene;

		private readonly PhysicsScene physics;

		private readonly Vector3 origin;

		private readonly Rigidbody anchor;

		private readonly Part hand;

		private readonly Part hips;

		private float accumulator;

		private bool initialized;

		private bool disposed;

		private Vector3 lastAnchor;

		public int BodyCount => parts.Count;

		public PhysicsScene PhysicsScene => physics;

		public Rigidbody HipsBody => hips?.body;

		public RescueCrewHangMotion(Transform root, Func<HumanBodyBones, Transform> resolve)
		{
			this.root = root;
			origin = root.position;
			scene = SceneManager.CreateScene("Rescue ragdoll physics " + Guid.NewGuid().ToString("N"), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
			physics = scene.GetPhysicsScene();
			anchor = CreateBody("Rope grip", Vector3.zero, Quaternion.identity, 1f);
			anchor.isKinematic = true;
			HumanBodyBones[] array = new HumanBodyBones[16]
			{
				HumanBodyBones.Hips,
				HumanBodyBones.Spine,
				HumanBodyBones.Chest,
				HumanBodyBones.Head,
				HumanBodyBones.LeftUpperArm,
				HumanBodyBones.LeftLowerArm,
				HumanBodyBones.LeftHand,
				HumanBodyBones.RightUpperArm,
				HumanBodyBones.RightLowerArm,
				HumanBodyBones.RightHand,
				HumanBodyBones.LeftUpperLeg,
				HumanBodyBones.LeftLowerLeg,
				HumanBodyBones.LeftFoot,
				HumanBodyBones.RightUpperLeg,
				HumanBodyBones.RightLowerLeg,
				HumanBodyBones.RightFoot
			};
			for (int i = 0; i < array.Length; i++)
			{
				HumanBodyBones humanBodyBones = array[i];
				Transform transform = resolve(humanBodyBones);
				if (!(transform == null) && !byBone.ContainsKey(transform))
				{
					Part part = new Part
					{
						bone = transform,
						kind = humanBodyBones,
						position = root.InverseTransformPoint(transform.position),
						rotation = Quaternion.Inverse(root.rotation) * transform.rotation,
						localPosition = transform.localPosition,
						localRotation = transform.localRotation
					};
					int num;
					switch (humanBodyBones)
					{
					default:
						num = 3;
						break;
					case HumanBodyBones.Head:
						num = 4;
						break;
					case HumanBodyBones.Hips:
					case HumanBodyBones.Chest:
						num = 10;
						break;
					}
					float mass = num;
					part.body = CreateBody(humanBodyBones.ToString(), transform.position - origin, transform.rotation, mass);
					parts.Add(part);
					byBone.Add(transform, part);
					if (humanBodyBones == HumanBodyBones.RightHand)
					{
						hand = part;
					}
					if (humanBodyBones == HumanBodyBones.Hips)
					{
						hips = part;
					}
				}
			}
			foreach (Part part2 in parts)
			{
				Transform parent = part2.bone.parent;
				while (parent != null && !byBone.ContainsKey(parent))
				{
					parent = parent.parent;
				}
				if (parent != null)
				{
					ConfigurableJoint configurableJoint = Connect(part2.body, byBone[parent].body, grip: false);
					configurableJoint.axis = part2.body.transform.InverseTransformDirection(root.right);
					configurableJoint.secondaryAxis = part2.body.transform.InverseTransformDirection(root.up);
					ConfigureMuscles(configurableJoint, part2.kind);
				}
				part2.body.gameObject.AddComponent<SphereCollider>().radius = ((part2.kind == HumanBodyBones.Hips || part2.kind == HumanBodyBones.Chest) ? 0.18f : 0.09f);
			}
			for (int j = 0; j < parts.Count; j++)
			{
				for (int k = j + 1; k < parts.Count; k++)
				{
					Physics.IgnoreCollision(parts[j].body.GetComponent<Collider>(), parts[k].body.GetComponent<Collider>());
				}
			}
			if (hand != null)
			{
				anchor.transform.SetPositionAndRotation(hand.body.position, hand.body.rotation);
				anchor.position = hand.body.position;
				anchor.rotation = hand.body.rotation;
				Connect(hand.body, anchor, grip: true);
			}
		}

		private Rigidbody CreateBody(string name, Vector3 position, Quaternion rotation, float mass)
		{
			GameObject obj = new GameObject(name)
			{
				hideFlags = HideFlags.HideAndDontSave
			};
			SceneManager.MoveGameObjectToScene(obj, scene);
			obj.transform.SetPositionAndRotation(position, rotation);
			Rigidbody rigidbody = obj.AddComponent<Rigidbody>();
			rigidbody.mass = mass;
			rigidbody.linearDamping = 0.8f;
			rigidbody.angularDamping = 4f;
			rigidbody.solverIterations = 20;
			rigidbody.solverVelocityIterations = 8;
			rigidbody.maxAngularVelocity = 4f;
			rigidbody.maxDepenetrationVelocity = 2f;
			rigidbody.sleepThreshold = 0f;
			rigidbody.interpolation = RigidbodyInterpolation.None;
			return rigidbody;
		}

		private static void ConfigureMuscles(ConfigurableJoint joint, HumanBodyBones kind)
		{
			bool flag = kind == HumanBodyBones.Spine || kind == HumanBodyBones.Chest || kind == HumanBodyBones.Head;
			bool flag2 = kind == HumanBodyBones.RightUpperArm || kind == HumanBodyBones.RightLowerArm || kind == HumanBodyBones.RightHand;
			bool flag3 = kind == HumanBodyBones.LeftLowerLeg || kind == HumanBodyBones.RightLowerLeg || kind == HumanBodyBones.LeftLowerArm || kind == HumanBodyBones.RightLowerArm;
			bool flag4 = kind == HumanBodyBones.LeftHand || kind == HumanBodyBones.RightHand || kind == HumanBodyBones.LeftFoot || kind == HumanBodyBones.RightFoot;
			float num = (flag ? 12 : (flag4 ? 15 : 28));
			float limit = (flag ? 10 : (flag3 ? 8 : (flag4 ? 12 : 20)));
			joint.lowAngularXLimit = new SoftJointLimit
			{
				limit = 0f - num
			};
			joint.highAngularXLimit = new SoftJointLimit
			{
				limit = num
			};
			SoftJointLimit angularYLimit = (joint.angularZLimit = new SoftJointLimit
			{
				limit = limit
			});
			joint.angularYLimit = angularYLimit;
			joint.rotationDriveMode = RotationDriveMode.Slerp;
			joint.targetRotation = Quaternion.identity;
			joint.slerpDrive = new JointDrive
			{
				positionSpring = (flag2 ? 2000 : (flag ? 1200 : 450)),
				positionDamper = (flag2 ? 140 : (flag ? 80 : 35)),
				maximumForce = float.MaxValue
			};
		}

		internal void CopyRestPoseTo(Func<Transform, Transform> resolveCopy)
		{
			foreach (Part part in parts)
			{
				Transform transform = resolveCopy(part.bone);
				if (transform != null)
				{
					transform.SetLocalPositionAndRotation(part.localPosition, part.localRotation);
				}
			}
		}

		private static ConfigurableJoint Connect(Rigidbody body, Rigidbody parent, bool grip)
		{
			ConfigurableJoint configurableJoint = body.gameObject.AddComponent<ConfigurableJoint>();
			configurableJoint.connectedBody = parent;
			configurableJoint.autoConfigureConnectedAnchor = false;
			configurableJoint.anchor = Vector3.zero;
			configurableJoint.connectedAnchor = parent.transform.InverseTransformPoint(body.position);
			ConfigurableJointMotion configurableJointMotion = (configurableJoint.zMotion = ConfigurableJointMotion.Locked);
			ConfigurableJointMotion xMotion = (configurableJoint.yMotion = configurableJointMotion);
			configurableJoint.xMotion = xMotion;
			configurableJointMotion = (configurableJoint.angularZMotion = ((!grip) ? ConfigurableJointMotion.Limited : ConfigurableJointMotion.Locked));
			xMotion = (configurableJoint.angularYMotion = configurableJointMotion);
			configurableJoint.angularXMotion = xMotion;
			configurableJoint.projectionMode = JointProjectionMode.PositionAndRotation;
			configurableJoint.projectionDistance = 0.003f;
			configurableJoint.projectionAngle = 6f;
			configurableJoint.enableCollision = false;
			configurableJoint.enablePreprocessing = false;
			return configurableJoint;
		}

		public void Reset()
		{
			initialized = false;
			accumulator = 0f;
			foreach (Part part in parts)
			{
				if (part.bone != null)
				{
					part.bone.localPosition = part.localPosition;
					part.bone.localRotation = part.localRotation;
				}
			}
		}

		public void Sample(float deltaTime, float age, int slot, float windStrength, bool bothHands, bool restorePose = true)
		{
			if (disposed || hand == null || hips == null || root == null)
			{
				return;
			}
			Vector3 vector = root.TransformPoint(hand.position) - origin;
			Quaternion quaternion = root.rotation * hand.rotation;
			if (!initialized || Vector3.Distance(lastAnchor, vector) > 8f)
			{
				foreach (Part part in parts)
				{
					part.body.position = root.TransformPoint(part.position) - origin;
					part.body.rotation = root.rotation * part.rotation;
					Rigidbody body = part.body;
					Vector3 linearVelocity = (part.body.angularVelocity = Vector3.zero);
					body.linearVelocity = linearVelocity;
				}
				anchor.position = vector;
				anchor.rotation = quaternion;
				lastAnchor = vector;
				initialized = true;
				accumulator = 0f;
			}
			accumulator = Mathf.Min(accumulator + Mathf.Max(0f, deltaTime), 0.12f);
			int num = Mathf.FloorToInt((accumulator + 1E-06f) / (1f / 120f));
			Vector3 position = anchor.position;
			Quaternion rotation = anchor.rotation;
			for (int i = 0; i < num; i++)
			{
				anchor.position = Vector3.Lerp(position, vector, ((float)i + 1f) / (float)num);
				anchor.rotation = Quaternion.Slerp(rotation, quaternion, ((float)i + 1f) / (float)num);
				float num2 = age + (float)slot * 1.13f;
				Vector3 force = new Vector3(1.4f + 0.65f * Mathf.Sin(num2 * 0.7f), 0f, -0.8f + 0.3f * Mathf.Sin(num2 * 1.1f));
				force *= Mathf.Clamp(windStrength, 0f, 2f);
				foreach (Part part2 in parts)
				{
					part2.body.AddForce(force, ForceMode.Acceleration);
				}
				physics.Simulate(1f / 120f);
				accumulator -= 1f / 120f;
			}
			lastAnchor = vector;
			foreach (Part part3 in parts)
			{
				part3.bone.localPosition = part3.localPosition;
				part3.bone.rotation = part3.body.rotation;
			}
			hips.bone.position = hips.body.position + origin;
			hips.bone.position += vector + origin - hand.bone.position;
		}

		public void Dispose()
		{
			if (!disposed)
			{
				disposed = true;
				Reset();
				if (scene.IsValid() && scene.isLoaded)
				{
					SceneManager.UnloadSceneAsync(scene);
				}
			}
		}
	}
}
