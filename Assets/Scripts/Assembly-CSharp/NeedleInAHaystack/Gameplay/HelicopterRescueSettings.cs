using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[CreateAssetMenu(menuName = "Needle/Helicopter rescue settings")]
	public sealed class HelicopterRescueSettings : ScriptableObject
	{
		public GameObject HelicopterPrefab;

		public GameObject DownwashPrefab;

		public AudioClip Call;

		public AudioClip Reply;

		public AudioClip Confirmation;

		public AudioClip DepartureLine;

		public AudioClip RotorLoop;

		public AudioClip TensionMusic;

		public bool ReplyIncludesConfirmation;

		[Header("Radio voice treatment")]
		[Range(100f, 1000f)]
		public float RadioHighPass = 420f;

		[Range(1800f, 6000f)]
		public float RadioLowPass = 3100f;

		[Range(0f, 0.5f)]
		public float RadioDistortion = 0.18f;

		[Range(0f, 0.2f)]
		public float RadioStaticVolume = 0.055f;

		[Range(0f, 1f)]
		public float RadioCueVolume = 0.24f;

		[Header("Hover movement")]
		[Range(0f, 2f)]
		public float HoverDrift = 0.65f;

		[Range(0f, 10f)]
		public float HoverTilt = 3.5f;

		[Range(0f, 2f)]
		public float HoverRopeSway = 0.6f;

		[Header("Final shot arrival")]
		[Tooltip("Seconds to drift into the looping hover after the shot starts fading in.")]
		[Range(0f, 8f)]
		public float DepartureEntrySeconds = 3.5f;

		[Tooltip("Starting offset from the final hover position, in metres.")]
		public Vector3 DepartureEntryOffset = new Vector3(-10f, 2f, -4f);

		[Tooltip("Extra pitch, yaw and bank at the start, settling smoothly to the hover.")]
		public Vector3 DepartureEntryTilt = new Vector3(-3f, -8f, 14f);

		[Header("Final shot movement")]
		[Range(0.2f, 3f)]
		public float DepartureMotionSpeed = 1.15f;

		[Tooltip("Sideways, vertical and forward movement in metres.")]
		public Vector3 DepartureDrift = new Vector3(1.25f, 0.55f, 0.8f);

		[Tooltip("Pitch, yaw and bank in degrees.")]
		public Vector3 DepartureTilt = new Vector3(4f, 3f, 6f);

		[Range(0f, 5f)]
		public float DepartureRopeSway = 2.5f;

		[Range(0f, 8f)]
		public float DepartureWind = 3.5f;

		[Range(0f, 20f)]
		public float DepartureCrewSway = 10f;

		[Header("Players around the rope")]
		[Tooltip("Crew heading offset from the helicopter's forward direction. Zero faces forward, with each player's individual offset applied afterward.")]
		[Range(-180f, 180f)]
		public float CrewFacing;

		[Tooltip("Individual rotation around the grip, in rope slot order from bottom to top.")]
		public float[] CrewFacingOffsets = new float[6] { -16f, 12f, -5f, 24f, -24f, 5f };

		[Tooltip("Air force on the suspended physics ragdolls. Gravity and joints remain active even at zero.")]
		[Range(0f, 2f)]
		public float CrewLimbMotion = 1f;

		[Header("Forest below the final shot")]
		public TerrainData ForestTerrain;

		public Material ForestMaterial;

		[Range(0f, 40f)]
		public float ForestSpeed = 16f;

		[Range(-100f, -20f)]
		public float ForestHeight = -44f;

		[Range(-180f, 180f)]
		public float ForestDirection;

		[Range(0f, 40f)]
		public float ForestCameraLift;

		[Header("Final shot framing")]
		[Range(25f, 80f)]
		public float DepartureFieldOfView = 49f;

		[Tooltip("Orbit angles around the helicopter at the start and end of the shot.")]
		public Vector2 DepartureCameraOrbit = new Vector2(-45f, -30f);

		[Tooltip("1 keeps automatic framing for the crew size. Larger values move the camera farther away.")]
		[Range(0.5f, 2f)]
		public float DepartureCameraDistance = 1f;

		public float DepartureCameraHeight = -1.5f;

		[Tooltip("Offset from the automatically calculated centre of the helicopter and hanging crew.")]
		public Vector3 DepartureCameraTargetOffset;

		[Tooltip("Moves the camera without moving its look-at target.")]
		public Vector3 DepartureCameraPositionOffset;

		[Range(0f, 1f)]
		public float DepartureCameraDrift = 0.3f;

		[Tooltip("Fog strength for the final shot only. 1 matches the game atmosphere; lower values reveal more of the forest.")]
		[Range(0f, 1f)]
		public float DepartureFogMultiplier = 0.4f;

		[Header("Final shot haystack explosion")]
		public bool FinaleExplosion = true;

		[Tooltip("Ground position of the giant haystack at the start of the shot, in metres from the helicopter (x toward screen left, z toward the camera). It drifts away with the forest.")]
		public Vector2 FinaleHaystackPosition = new Vector2(130f, -560f);

		[Range(20f, 300f)]
		public float FinaleHaystackRadius = 120f;

		[Range(20f, 300f)]
		public float FinaleHaystackHeight = 92f;

		[Tooltip("Shot time when the haystack explodes.")]
		[Range(1f, 20f)]
		public float FinaleBlastAt = 7f;

		[Tooltip("Seconds for the blast to roll from the haystack to the camera. The shot cuts to black on contact.")]
		[Range(1f, 12f)]
		public float FinaleBlastSeconds = 5.2f;

		[Tooltip("Seconds the whole screen stays white after the blast reaches the camera. It cuts to black on the music's drop.")]
		[Range(0f, 6f)]
		public float FinaleWhiteHoldSeconds = 3f;

		[Tooltip("Time in the rescue music of the beat drop that the cut to black lands on. The music jumps so the drop arrives exactly then.")]
		[Min(0f)]
		public float FinaleMusicDropTime = 22.88f;

		[Tooltip("Seconds the music keeps playing over black after the drop, fading out, before the credits.")]
		[Range(0.5f, 8f)]
		public float FinaleMusicTailSeconds = 3f;

		[Header("Sequence timing and placement")]
		[Min(0f)]
		public float PickupDelay = 3f;

		[Min(0f)]
		public float ReplyGap = 2f;

		[Min(1f)]
		public float ApproachSeconds = 24f;

		[Min(1f)]
		public float RopeLowerSeconds = 3f;

		[Min(5f)]
		public float DepartureSeconds = 14f;

		[Min(16f)]
		public float HoverHeight = 19f;

		[Min(0f)]
		public float RopeAnchorHeight = 1.7f;

		public float RadioSeconds => PickupDelay + Length(Call, 1.5f) + ReplyGap + Length(Reply, 0.9f) + (ReplyIncludesConfirmation ? 0f : (0.35f + Length(Confirmation, 4.6f)));

		public float RiderFacing(int slot)
		{
			slot = Mathf.Clamp(slot, 0, 5);
			float num = ((CrewFacingOffsets == null || slot >= CrewFacingOffsets.Length) ? (slot switch
			{
				0 => -16f, 
				1 => 12f, 
				2 => -5f, 
				3 => 24f, 
				4 => -24f, 
				_ => 5f, 
			}) : CrewFacingOffsets[slot]);
			float num2 = num;
			return CrewFacing + num2;
		}

		private static float Length(AudioClip clip, float fallback)
		{
			if (!(clip != null))
			{
				return fallback;
			}
			return clip.length;
		}

		public static HelicopterRescueSettings Load()
		{
			return Resources.Load<HelicopterRescueSettings>("Rescue/HelicopterRescueSettings");
		}
	}
}
