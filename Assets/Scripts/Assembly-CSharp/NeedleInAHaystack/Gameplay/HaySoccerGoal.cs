using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class HaySoccerGoal : MonoBehaviour
	{
		[SerializeField]
		[Min(0.5f)]
		private float openingWidth = 3.4f;

		[SerializeField]
		[Min(0.5f)]
		private float openingHeight = 2.25f;

		public static bool CrossedOpening(Vector3 previous, Vector3 current, float radius, float width, float height)
		{
			if (previous.z <= 0f - radius || current.z > 0f - radius)
			{
				return false;
			}
			float t = (previous.z + radius) / (previous.z - current.z);
			Vector3 vector = Vector3.Lerp(previous, current, t);
			if (Mathf.Abs(vector.x) + radius <= width * 0.5f && vector.y >= radius * 0.8f)
			{
				return vector.y + radius <= height;
			}
			return false;
		}

		private void OnTriggerStay(Collider other)
		{
			HaySoccerBall component = other.GetComponent<HaySoccerBall>();
			CheckBall(component);
		}

		internal void CheckBall(HaySoccerBall ball)
		{
			if (!(ball == null) && ball.IsSpawned && ball.IsServer)
			{
				float num = Mathf.Max(0.001f, base.transform.lossyScale.x);
				if (CrossedOpening(base.transform.InverseTransformPoint(ball.PreviousPosition), base.transform.InverseTransformPoint(ball.GetComponent<Rigidbody>().position), ball.Radius / num, openingWidth, openingHeight))
				{
					ball.TryScore(base.transform.TransformPoint(new Vector3(0f, 1.2f, -0.3f)));
				}
			}
		}

		private void OnTriggerEnter(Collider other)
		{
			OnTriggerStay(other);
		}
	}
}
