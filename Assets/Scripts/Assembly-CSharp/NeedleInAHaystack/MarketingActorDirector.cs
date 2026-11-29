using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[DefaultExecutionOrder(1050)]
	public sealed class MarketingActorDirector : MonoBehaviour
	{
		private struct ActorFrame
		{
			public float Time;

			public Vector3 Position;

			public Quaternion Rotation;

			public float Forward;

			public float Strafe;

			public float Speed;
		}

		private sealed class MarketingActor
		{
			public GameObject Root;

			public Animator Animator;

			public Renderer[] Renderers = Array.Empty<Renderer>();

			public readonly List<ActorFrame> Frames = new List<ActorFrame>(512);

			public CrewAppearanceState Appearance;

			public int PaletteIndex;

			public float Duration;

			public Vector3 SpawnPosition;

			public Quaternion SpawnRotation;

			public float LiveForward;

			public float LiveStrafe;

			public float LiveSpeed;

			public bool HasTake
			{
				get
				{
					if (Frames.Count > 1)
					{
						return Duration > 0.01f;
					}
					return false;
				}
			}
		}

		public static readonly Rect PanelRect = new Rect(424f, 18f, 380f, 704f);

		private static readonly CrewAppearancePart[] ActorAppearanceParts = new CrewAppearancePart[5]
		{
			CrewAppearancePart.Top,
			CrewAppearancePart.Helmet,
			CrewAppearancePart.Gloves,
			CrewAppearancePart.Boots,
			CrewAppearancePart.Accent
		};

		private const int MaximumActors = 8;

		private const float WalkSpeed = 2.6f;

		private const float SprintSpeed = 5.4f;

		private const float TurnSpeed = 720f;

		private const float SampleInterval = 1f / 30f;

		private const float GroundProbeHeight = 2.5f;

		private const float GroundProbeDistance = 8f;

		private static readonly int SpeedId = Animator.StringToHash("Speed");

		private static readonly int ForwardId = Animator.StringToHash("Forward");

		private static readonly int StrafeId = Animator.StringToHash("Strafe");

		private static readonly int GroundedId = Animator.StringToHash("Grounded");

		private static readonly int CrouchedId = Animator.StringToHash("Crouched");

		private readonly List<MarketingActor> actors = new List<MarketingActor>();

		private PhysicsPlayerController sourcePlayer;

		private Camera stagingCamera;

		private int selectedActor = -1;

		private int recordingActor = -1;

		private float recordElapsed;

		private float sampleAccumulator;

		private float playbackTime;

		private bool playbackPaused;

		private bool loopPlayback = true;

		private string status = "Spawn an actor to begin";

		private Vector2 panelScroll;

		public int ActorCount => actors.Count;

		public int SelectedActorIndex => selectedActor;

		public bool IsCapturingActor => recordingActor >= 0;

		public bool PlaybackPaused => playbackPaused;

		public float PlaybackTime => playbackTime;

		public float MasterDuration => CalculateMasterDuration();

		public void Configure(PhysicsPlayerController player, Camera camera)
		{
			sourcePlayer = player;
			stagingCamera = camera;
			PruneDestroyedActors();
		}

		public void LeaveStaging()
		{
			if (IsCapturingActor)
			{
				StopActorRecording();
			}
			stagingCamera = null;
			sourcePlayer = null;
		}

		public bool SpawnActor()
		{
			PruneDestroyedActors();
			if (!MarketingStagingController.IsDeveloperFeatureAvailable || actors.Count >= 8)
			{
				status = ((actors.Count >= 8) ? $"Maximum of {8} actors" : "Marketing actors require developer tools");
				return false;
			}
			Animator animator = ((sourcePlayer != null) ? sourcePlayer.GetComponentInChildren<Animator>(includeInactive: true) : null);
			if (animator == null)
			{
				status = "No local crew rig is available";
				return false;
			}
			ResolveSpawnPose(out var position, out var rotation);
			GameObject gameObject = new GameObject($"Marketing Actor {actors.Count + 1}");
			gameObject.transform.SetPositionAndRotation(position, rotation);
			gameObject.SetActive(value: false);
			GameObject gameObject2 = UnityEngine.Object.Instantiate(animator.gameObject, gameObject.transform, worldPositionStays: false);
			gameObject2.name = "Crew Character";
			gameObject2.transform.localPosition = sourcePlayer.transform.InverseTransformPoint(animator.transform.position);
			gameObject2.transform.localRotation = Quaternion.Inverse(sourcePlayer.transform.rotation) * animator.transform.rotation;
			gameObject2.transform.localScale = animator.transform.lossyScale;
			StripGameplayComponents(gameObject2);
			SetLayerRecursively(gameObject2.transform, 0);
			Animator component = gameObject2.GetComponent<Animator>();
			if (component == null)
			{
				UnityEngine.Object.Destroy(gameObject);
				status = "Crew visual did not contain an Animator";
				return false;
			}
			component.enabled = true;
			component.applyRootMotion = false;
			component.cullingMode = AnimatorCullingMode.AlwaysAnimate;
			component.updateMode = AnimatorUpdateMode.Normal;
			MarketingActor marketingActor = new MarketingActor
			{
				Root = gameObject,
				Animator = component,
				Renderers = gameObject2.GetComponentsInChildren<Renderer>(includeInactive: true),
				PaletteIndex = DefaultPaletteIndex(actors.Count),
				SpawnPosition = position,
				SpawnRotation = rotation
			};
			marketingActor.Appearance = BuildActorAppearance(marketingActor.PaletteIndex);
			ApplyActorAppearance(marketingActor);
			gameObject.SetActive(value: true);
			component.Rebind();
			component.Update(0f);
			SetAnimation(marketingActor, 0f, 0f, 0f);
			actors.Add(marketingActor);
			selectedActor = actors.Count - 1;
			status = $"Actor {selectedActor + 1} spawned";
			return true;
		}

		public void SelectActor(int index)
		{
			PruneDestroyedActors();
			if (index >= 0 && index < actors.Count && !IsCapturingActor)
			{
				selectedActor = index;
				status = $"Actor {index + 1} selected";
			}
		}

		public void ToggleSelectedRecording()
		{
			if (IsCapturingActor)
			{
				StopActorRecording();
			}
			else
			{
				BeginActorRecording();
			}
		}

		public bool BeginActorRecording()
		{
			PruneDestroyedActors();
			if (selectedActor < 0 || selectedActor >= actors.Count || stagingCamera == null)
			{
				status = "Select an actor in marketing staging first";
				return false;
			}
			RestartAll();
			MarketingActor marketingActor = actors[selectedActor];
			marketingActor.Frames.Clear();
			marketingActor.Duration = 0f;
			marketingActor.LiveForward = 0f;
			marketingActor.LiveStrafe = 0f;
			marketingActor.LiveSpeed = 0f;
			recordingActor = selectedActor;
			recordElapsed = 0f;
			sampleAccumulator = 0f;
			playbackPaused = false;
			AddFrame(marketingActor, 0f);
			status = $"Recording Actor {selectedActor + 1}: use WASD, hold Shift to sprint";
			return true;
		}

		public void StopActorRecording()
		{
			if (IsCapturingActor)
			{
				MarketingActor marketingActor = actors[recordingActor];
				marketingActor.LiveForward = 0f;
				marketingActor.LiveStrafe = 0f;
				marketingActor.LiveSpeed = 0f;
				AddFrame(marketingActor, recordElapsed);
				marketingActor.Duration = Mathf.Max(1f / 30f, recordElapsed);
				SetAnimation(marketingActor, 0f, 0f, 0f);
				int num = recordingActor;
				recordingActor = -1;
				playbackTime = 0f;
				RestartActorAnimations();
				status = $"Actor {num + 1} take saved ({marketingActor.Duration:0.0}s)";
			}
		}

		public void ClearSelectedTake()
		{
			if (!IsCapturingActor && selectedActor >= 0 && selectedActor < actors.Count)
			{
				MarketingActor marketingActor = actors[selectedActor];
				marketingActor.Frames.Clear();
				marketingActor.Duration = 0f;
				marketingActor.Root.transform.SetPositionAndRotation(marketingActor.SpawnPosition, marketingActor.SpawnRotation);
				SetAnimation(marketingActor, 0f, 0f, 0f);
				playbackTime = 0f;
				status = $"Actor {selectedActor + 1} take cleared";
			}
		}

		public void DeleteSelectedActor()
		{
			if (!IsCapturingActor && selectedActor >= 0 && selectedActor < actors.Count)
			{
				MarketingActor marketingActor = actors[selectedActor];
				if (marketingActor.Root != null)
				{
					UnityEngine.Object.Destroy(marketingActor.Root);
				}
				actors.RemoveAt(selectedActor);
				selectedActor = ((actors.Count == 0) ? (-1) : Mathf.Min(selectedActor, actors.Count - 1));
				playbackTime = 0f;
				status = "Actor deleted";
			}
		}

		public void ClearAllActors()
		{
			recordingActor = -1;
			for (int i = 0; i < actors.Count; i++)
			{
				if (actors[i].Root != null)
				{
					UnityEngine.Object.Destroy(actors[i].Root);
				}
			}
			actors.Clear();
			selectedActor = -1;
			playbackTime = 0f;
			status = "All marketing actors cleared";
		}

		public void CycleSelectedAppearance()
		{
			if (selectedActor >= 0 && selectedActor < actors.Count)
			{
				MarketingActor marketingActor = actors[selectedActor];
				marketingActor.PaletteIndex = (marketingActor.PaletteIndex + 1) % CrewSuitColor.Palette.Count;
				marketingActor.Appearance = BuildActorAppearance(marketingActor.PaletteIndex);
				ApplyActorAppearance(marketingActor);
				status = $"Actor {selectedActor + 1} color: " + CrewSuitColor.PaletteColorNames[marketingActor.PaletteIndex];
			}
		}

		public void CycleSelectedPartAppearance(CrewAppearancePart part, int direction)
		{
			if (selectedActor >= 0 && selectedActor < actors.Count && !IsCapturingActor)
			{
				MarketingActor marketingActor = actors[selectedActor];
				IReadOnlyList<Color32> palette = GetPalette(part);
				int num = WrapIndex(FindNearestPaletteIndex(marketingActor.Appearance.GetColor(part), palette) + ((direction >= 0) ? 1 : (-1)), palette.Count);
				marketingActor.Appearance = marketingActor.Appearance.WithColor(part, palette[num]);
				if (part == CrewAppearancePart.Top)
				{
					marketingActor.PaletteIndex = num;
				}
				ApplyActorAppearance(marketingActor);
				status = $"Actor {selectedActor + 1} {CrewSuitColor.GetPartDisplayName(part).ToLowerInvariant()}: " + GetPaletteName(part, num);
			}
		}

		public void CycleSelectedExpression(int direction)
		{
			if (selectedActor >= 0 && selectedActor < actors.Count && !IsCapturingActor)
			{
				MarketingActor marketingActor = actors[selectedActor];
				int count = 5;
				int num = WrapIndex((int)marketingActor.Appearance.Expression + ((direction >= 0) ? 1 : (-1)), count);
				marketingActor.Appearance = marketingActor.Appearance.WithExpression((CrewFaceExpression)num);
				ApplyActorAppearance(marketingActor);
				status = $"Actor {selectedActor + 1} expression: {marketingActor.Appearance.Expression}";
			}
		}

		public bool CopyLocalPlayerAppearanceToSelected()
		{
			if (selectedActor < 0 || selectedActor >= actors.Count || IsCapturingActor)
			{
				return false;
			}
			CrewSuitColor crewSuitColor = ((sourcePlayer != null) ? sourcePlayer.GetComponent<CrewSuitColor>() : CrewSuitColor.FindLocalOwner());
			if (crewSuitColor == null)
			{
				status = "No local crew appearance is available";
				return false;
			}
			MarketingActor marketingActor = actors[selectedActor];
			marketingActor.Appearance = crewSuitColor.CurrentAppearance;
			marketingActor.PaletteIndex = FindNearestPaletteIndex(marketingActor.Appearance.GetColor(CrewAppearancePart.Top), CrewSuitColor.Palette);
			ApplyActorAppearance(marketingActor);
			status = $"Copied your complete look to Actor {selectedActor + 1}";
			return true;
		}

		public void RestartAll()
		{
			playbackTime = 0f;
			playbackPaused = false;
			for (int i = 0; i < actors.Count; i++)
			{
				MarketingActor marketingActor = actors[i];
				if (marketingActor.HasTake)
				{
					EvaluateActor(marketingActor, 0f);
				}
			}
			RestartActorAnimations();
			status = "All actor takes restarted together";
		}

		public void TogglePlayback()
		{
			playbackPaused = !playbackPaused;
			for (int i = 0; i < actors.Count; i++)
			{
				if (actors[i].Animator != null)
				{
					actors[i].Animator.speed = (playbackPaused ? 0f : 1f);
				}
			}
			status = (playbackPaused ? "Actor playback paused" : "Actor playback resumed");
		}

		public void DrawGui()
		{
			GUILayout.BeginArea(GetVisiblePanelRect(), GUI.skin.window);
			panelScroll = GUILayout.BeginScrollView(panelScroll);
			GUILayout.Label("MARKETING ACTORS");
			GUILayout.Label("Record one actor at a time. Earlier takes replay while you choreograph the next one.");
			GUILayout.BeginHorizontal();
			GUI.enabled = actors.Count < 8 && !IsCapturingActor;
			if (GUILayout.Button("SPAWN ACTOR"))
			{
				SpawnActor();
			}
			GUI.enabled = actors.Count > 0 && !IsCapturingActor;
			if (GUILayout.Button("CLEAR ALL"))
			{
				ClearAllActors();
			}
			GUILayout.EndHorizontal();
			GUI.enabled = !IsCapturingActor;
			for (int i = 0; i < actors.Count; i++)
			{
				MarketingActor marketingActor = actors[i];
				string arg = (marketingActor.HasTake ? $"  {marketingActor.Duration:0.0}s" : "  no take");
				if (GUILayout.Toggle(selectedActor == i, $"Actor {i + 1}  {CrewSuitColor.PaletteColorNames[marketingActor.PaletteIndex]}{arg}", "Button"))
				{
					selectedActor = i;
				}
			}
			GUI.enabled = selectedActor >= 0;
			GUILayout.BeginHorizontal();
			if (GUILayout.Button(IsCapturingActor ? "STOP ACTOR TAKE" : "RECORD MOVEMENT"))
			{
				ToggleSelectedRecording();
			}
			GUI.enabled = selectedActor >= 0 && !IsCapturingActor;
			if (GUILayout.Button("COPY MY LOOK"))
			{
				CopyLocalPlayerAppearanceToSelected();
			}
			GUILayout.EndHorizontal();
			if (selectedActor >= 0 && !IsCapturingActor)
			{
				GUILayout.Space(4f);
				GUILayout.Label($"CUSTOMIZE ACTOR {selectedActor + 1}");
				for (int j = 0; j < ActorAppearanceParts.Length; j++)
				{
					CrewAppearancePart part = ActorAppearanceParts[j];
					DrawAppearancePartRow(part);
				}
				GUILayout.BeginHorizontal();
				if (GUILayout.Button("<", GUILayout.Width(34f)))
				{
					CycleSelectedExpression(-1);
				}
				GUILayout.Label($"FACE: {actors[selectedActor].Appearance.Expression}");
				if (GUILayout.Button(">", GUILayout.Width(34f)))
				{
					CycleSelectedExpression(1);
				}
				GUILayout.EndHorizontal();
			}
			GUILayout.BeginHorizontal();
			if (GUILayout.Button("CLEAR TAKE"))
			{
				ClearSelectedTake();
			}
			if (GUILayout.Button("DELETE ACTOR"))
			{
				DeleteSelectedActor();
			}
			GUILayout.EndHorizontal();
			GUI.enabled = actors.Count > 0 && !IsCapturingActor;
			GUILayout.BeginHorizontal();
			if (GUILayout.Button("RESTART ALL"))
			{
				RestartAll();
			}
			if (GUILayout.Button(playbackPaused ? "PLAY ALL" : "PAUSE ALL"))
			{
				TogglePlayback();
			}
			GUILayout.EndHorizontal();
			loopPlayback = GUILayout.Toggle(loopPlayback, " Loop the complete choreography");
			GUI.enabled = true;
			GUILayout.Label($"Timeline: {playbackTime:0.0}s / {MasterDuration:0.0}s");
			GUILayout.Label(status);
			if (IsCapturingActor)
			{
				GUILayout.Label("WASD move actor   Shift sprint   Stop when the take is finished");
			}
			else
			{
				GUILayout.Label("After exiting: F9 opens the film camera and F6 restarts every actor.");
			}
			GUILayout.EndScrollView();
			GUILayout.EndArea();
		}

		public static Rect GetVisiblePanelRect()
		{
			float width = Mathf.Min(PanelRect.width, Mathf.Max(220f, (float)Screen.width - PanelRect.x - 12f));
			float height = Mathf.Min(PanelRect.height, Mathf.Max(130f, (float)Screen.height - PanelRect.y - 12f));
			return new Rect(PanelRect.x, PanelRect.y, width, height);
		}

		private void DrawAppearancePartRow(CrewAppearancePart part)
		{
			MarketingActor marketingActor = actors[selectedActor];
			int index = FindNearestPaletteIndex(palette: GetPalette(part), color: marketingActor.Appearance.GetColor(part));
			GUILayout.BeginHorizontal();
			if (GUILayout.Button("<", GUILayout.Width(34f)))
			{
				CycleSelectedPartAppearance(part, -1);
			}
			GUILayout.Label(CrewSuitColor.GetPartDisplayName(part) + ": " + GetPaletteName(part, index));
			if (GUILayout.Button(">", GUILayout.Width(34f)))
			{
				CycleSelectedPartAppearance(part, 1);
			}
			GUILayout.EndHorizontal();
		}

		private void Update()
		{
			PruneDestroyedActors();
			float unscaledDeltaTime = Time.unscaledDeltaTime;
			if (!(unscaledDeltaTime > 0f))
			{
				return;
			}
			Keyboard current = Keyboard.current;
			if (!IsCapturingActor && current != null && current.f6Key.wasPressedThisFrame)
			{
				RestartAll();
			}
			if (IsCapturingActor)
			{
				if (stagingCamera == null || recordingActor >= actors.Count)
				{
					StopActorRecording();
					return;
				}
				UpdateRecordingActor(actors[recordingActor], unscaledDeltaTime);
				recordElapsed += unscaledDeltaTime;
				sampleAccumulator += unscaledDeltaTime;
				if (sampleAccumulator >= 1f / 30f)
				{
					sampleAccumulator %= 1f / 30f;
					AddFrame(actors[recordingActor], recordElapsed);
				}
				for (int i = 0; i < actors.Count; i++)
				{
					if (i != recordingActor && actors[i].HasTake)
					{
						EvaluateActor(actors[i], recordElapsed);
					}
				}
			}
			else
			{
				if (playbackPaused)
				{
					return;
				}
				float num = CalculateMasterDuration();
				if (num <= 0.01f)
				{
					return;
				}
				playbackTime += unscaledDeltaTime;
				if (playbackTime > num)
				{
					playbackTime = (loopPlayback ? Mathf.Repeat(playbackTime, num) : num);
					if (loopPlayback)
					{
						RestartActorAnimations();
					}
				}
				for (int j = 0; j < actors.Count; j++)
				{
					if (actors[j].HasTake)
					{
						EvaluateActor(actors[j], playbackTime);
					}
				}
			}
		}

		private void UpdateRecordingActor(MarketingActor actor, float deltaTime)
		{
			Keyboard current = Keyboard.current;
			if (current != null && !(stagingCamera == null) && !(actor.Root == null))
			{
				Vector2 zero = Vector2.zero;
				if (current.wKey.isPressed)
				{
					zero.y++;
				}
				if (current.sKey.isPressed)
				{
					zero.y--;
				}
				if (current.dKey.isPressed)
				{
					zero.x++;
				}
				if (current.aKey.isPressed)
				{
					zero.x--;
				}
				zero = Vector2.ClampMagnitude(zero, 1f);
				Vector3 vector = Vector3.ProjectOnPlane(stagingCamera.transform.forward, Vector3.up).normalized;
				if (vector.sqrMagnitude < 0.001f)
				{
					vector = actor.Root.transform.forward;
				}
				Vector3 normalized = Vector3.Cross(Vector3.up, vector).normalized;
				Vector3 vector2 = vector * zero.y + normalized * zero.x;
				if (vector2.sqrMagnitude > 1f)
				{
					vector2.Normalize();
				}
				bool flag = current.leftShiftKey.isPressed || current.rightShiftKey.isPressed;
				float num = (flag ? 5.4f : 2.6f);
				if (vector2.sqrMagnitude > 0.001f)
				{
					Vector3 position = actor.Root.transform.position + vector2 * num * deltaTime;
					position.y = FindGroundHeight(position, actor.Root.transform.position.y);
					actor.Root.transform.position = position;
					Quaternion to = Quaternion.LookRotation(vector2, Vector3.up);
					actor.Root.transform.rotation = Quaternion.RotateTowards(actor.Root.transform.rotation, to, 720f * deltaTime);
				}
				Vector3 vector3 = actor.Root.transform.InverseTransformDirection(vector2);
				float liveSpeed = zero.magnitude * (flag ? 1f : 0.52f);
				actor.LiveForward = vector3.z * zero.magnitude;
				actor.LiveStrafe = vector3.x * zero.magnitude;
				actor.LiveSpeed = liveSpeed;
				SetAnimation(actor, actor.LiveForward, actor.LiveStrafe, actor.LiveSpeed);
			}
		}

		private static void AddFrame(MarketingActor actor, float time)
		{
			if (actor != null && !(actor.Root == null))
			{
				if (actor.Frames.Count > 0 && Mathf.Abs(actor.Frames[actor.Frames.Count - 1].Time - time) < 0.0001f)
				{
					actor.Frames.RemoveAt(actor.Frames.Count - 1);
				}
				actor.Frames.Add(new ActorFrame
				{
					Time = time,
					Position = actor.Root.transform.position,
					Rotation = actor.Root.transform.rotation,
					Forward = actor.LiveForward,
					Strafe = actor.LiveStrafe,
					Speed = actor.LiveSpeed
				});
			}
		}

		private static void EvaluateActor(MarketingActor actor, float timelineTime)
		{
			if (!actor.HasTake || actor.Root == null)
			{
				return;
			}
			float num = Mathf.Clamp(timelineTime, 0f, actor.Duration);
			List<ActorFrame> frames = actor.Frames;
			int num2 = frames.Count - 1;
			if (num <= frames[0].Time)
			{
				ApplyFrame(actor, frames[0]);
				return;
			}
			if (num >= frames[num2].Time)
			{
				ApplyFrame(actor, frames[num2]);
				return;
			}
			int num3 = 0;
			while (num2 - num3 > 1)
			{
				int num4 = num3 + num2 >> 1;
				if (frames[num4].Time <= num)
				{
					num3 = num4;
				}
				else
				{
					num2 = num4;
				}
			}
			ActorFrame actorFrame = frames[num3];
			ActorFrame actorFrame2 = frames[num2];
			float t = Mathf.InverseLerp(actorFrame.Time, actorFrame2.Time, num);
			actor.Root.transform.SetPositionAndRotation(Vector3.LerpUnclamped(actorFrame.Position, actorFrame2.Position, t), Quaternion.SlerpUnclamped(actorFrame.Rotation, actorFrame2.Rotation, t));
			SetAnimation(actor, Mathf.LerpUnclamped(actorFrame.Forward, actorFrame2.Forward, t), Mathf.LerpUnclamped(actorFrame.Strafe, actorFrame2.Strafe, t), Mathf.LerpUnclamped(actorFrame.Speed, actorFrame2.Speed, t));
		}

		private static void ApplyFrame(MarketingActor actor, ActorFrame frame)
		{
			actor.Root.transform.SetPositionAndRotation(frame.Position, frame.Rotation);
			SetAnimation(actor, frame.Forward, frame.Strafe, frame.Speed);
		}

		private static void SetAnimation(MarketingActor actor, float forward, float strafe, float speed)
		{
			if (!(actor.Animator == null))
			{
				actor.Animator.SetBool(GroundedId, value: true);
				actor.Animator.SetBool(CrouchedId, value: false);
				actor.Animator.SetFloat(ForwardId, forward, 0.08f, Time.unscaledDeltaTime);
				actor.Animator.SetFloat(StrafeId, strafe, 0.08f, Time.unscaledDeltaTime);
				actor.Animator.SetFloat(SpeedId, speed, 0.08f, Time.unscaledDeltaTime);
			}
		}

		private void ResolveSpawnPose(out Vector3 position, out Quaternion rotation)
		{
			Transform transform = ((stagingCamera != null) ? stagingCamera.transform : ((sourcePlayer != null) ? sourcePlayer.transform : base.transform));
			Vector3 vector = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
			if (vector.sqrMagnitude < 0.001f)
			{
				vector = Vector3.forward;
			}
			position = transform.position + vector * 3f;
			float fallback = ((sourcePlayer != null) ? sourcePlayer.transform.position.y : position.y);
			position.y = FindGroundHeight(position, fallback);
			rotation = Quaternion.LookRotation(vector, Vector3.up);
		}

		private static float FindGroundHeight(Vector3 position, float fallback)
		{
			if (Physics.Raycast(position + Vector3.up * 2.5f, Vector3.down, out var hitInfo, 10.5f, -1, QueryTriggerInteraction.Ignore))
			{
				return hitInfo.point.y;
			}
			return fallback;
		}

		private CrewAppearanceState BuildActorAppearance(int paletteIndex)
		{
			IReadOnlyList<Color32> palette = CrewSuitColor.Palette;
			int num = (paletteIndex % palette.Count + palette.Count) % palette.Count;
			CrewSuitColor component;
			return ((sourcePlayer != null && sourcePlayer.TryGetComponent<CrewSuitColor>(out component)) ? component.CurrentAppearance : new CrewAppearanceState(palette[num], palette[num], CrewSuitColor.DefaultSkinTone, palette[10 % palette.Count], palette[9 % palette.Count], palette[1 % palette.Count], CrewFaceExpression.Neutral)).WithColor(CrewAppearancePart.Top, palette[num]).WithColor(CrewAppearancePart.Pants, palette[num]).WithColor(CrewAppearancePart.Accent, palette[(num + 1) % palette.Count]);
		}

		private static int DefaultPaletteIndex(int actorIndex)
		{
			int[] array = new int[8] { 5, 2, 7, 4, 0, 6, 1, 8 };
			return array[Mathf.Abs(actorIndex) % array.Length] % CrewSuitColor.Palette.Count;
		}

		private static IReadOnlyList<Color32> GetPalette(CrewAppearancePart part)
		{
			if (part != CrewAppearancePart.Helmet)
			{
				return CrewSuitColor.Palette;
			}
			return CrewSuitColor.SkinTonePalette;
		}

		private static string GetPaletteName(CrewAppearancePart part, int index)
		{
			string[] array = ((part == CrewAppearancePart.Helmet) ? CrewSuitColor.SkinToneNames : CrewSuitColor.PaletteColorNames);
			if (index < 0 || index >= array.Length)
			{
				return "Custom";
			}
			return array[index];
		}

		private static int FindNearestPaletteIndex(Color32 color, IReadOnlyList<Color32> palette)
		{
			int result = 0;
			int num = int.MaxValue;
			for (int i = 0; i < palette.Count; i++)
			{
				Color32 color2 = palette[i];
				int num2 = color.r - color2.r;
				int num3 = color.g - color2.g;
				int num4 = color.b - color2.b;
				int num5 = num2 * num2 + num3 * num3 + num4 * num4;
				if (num5 < num)
				{
					num = num5;
					result = i;
				}
			}
			return result;
		}

		private static int WrapIndex(int value, int count)
		{
			if (count <= 0)
			{
				return 0;
			}
			int num = value % count;
			if (num >= 0)
			{
				return num;
			}
			return num + count;
		}

		private static void ApplyActorAppearance(MarketingActor actor)
		{
			for (int i = 0; i < actor.Renderers.Length; i++)
			{
				Renderer renderer = actor.Renderers[i];
				if (!(renderer == null))
				{
					bool flag = renderer.gameObject.name == "Crew Arms";
					renderer.enabled = !flag;
					renderer.forceRenderingOff = flag;
					if (!flag)
					{
						renderer.shadowCastingMode = ShadowCastingMode.On;
						CrewSuitColor.ApplyStandaloneAppearance(renderer, actor.Appearance);
					}
				}
			}
		}

		private static void StripGameplayComponents(GameObject visual)
		{
			MonoBehaviour[] componentsInChildren = visual.GetComponentsInChildren<MonoBehaviour>(includeInactive: true);
			foreach (MonoBehaviour monoBehaviour in componentsInChildren)
			{
				if (!(monoBehaviour == null))
				{
					monoBehaviour.enabled = false;
					UnityEngine.Object.DestroyImmediate(monoBehaviour);
				}
			}
			Collider[] componentsInChildren2 = visual.GetComponentsInChildren<Collider>(includeInactive: true);
			for (int j = 0; j < componentsInChildren2.Length; j++)
			{
				componentsInChildren2[j].enabled = false;
				UnityEngine.Object.Destroy(componentsInChildren2[j]);
			}
			Rigidbody[] componentsInChildren3 = visual.GetComponentsInChildren<Rigidbody>(includeInactive: true);
			for (int k = 0; k < componentsInChildren3.Length; k++)
			{
				componentsInChildren3[k].isKinematic = true;
				componentsInChildren3[k].detectCollisions = false;
				UnityEngine.Object.Destroy(componentsInChildren3[k]);
			}
			AudioSource[] componentsInChildren4 = visual.GetComponentsInChildren<AudioSource>(includeInactive: true);
			for (int l = 0; l < componentsInChildren4.Length; l++)
			{
				componentsInChildren4[l].enabled = false;
				UnityEngine.Object.Destroy(componentsInChildren4[l]);
			}
		}

		private static void SetLayerRecursively(Transform root, int layer)
		{
			root.gameObject.layer = layer;
			for (int i = 0; i < root.childCount; i++)
			{
				SetLayerRecursively(root.GetChild(i), layer);
			}
		}

		private void RestartActorAnimations()
		{
			for (int i = 0; i < actors.Count; i++)
			{
				Animator animator = actors[i].Animator;
				if (!(animator == null))
				{
					animator.speed = (playbackPaused ? 0f : 1f);
					animator.Rebind();
					animator.Update(0f);
				}
			}
		}

		private float CalculateMasterDuration()
		{
			float num = 0f;
			for (int i = 0; i < actors.Count; i++)
			{
				if (actors[i].HasTake)
				{
					num = Mathf.Max(num, actors[i].Duration);
				}
			}
			return num;
		}

		private void PruneDestroyedActors()
		{
			for (int num = actors.Count - 1; num >= 0; num--)
			{
				if (!(actors[num].Root != null))
				{
					actors.RemoveAt(num);
					if (selectedActor > num)
					{
						selectedActor--;
					}
					else if (selectedActor == num)
					{
						selectedActor = -1;
					}
					if (recordingActor == num)
					{
						recordingActor = -1;
					}
					else if (recordingActor > num)
					{
						recordingActor--;
					}
				}
			}
			if (selectedActor < 0 && actors.Count > 0)
			{
				selectedActor = 0;
			}
		}

		private void OnDestroy()
		{
			ClearAllActors();
		}
	}
}
