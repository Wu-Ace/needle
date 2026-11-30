using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NeedleInAHaystack.FinalArena;
using NeedleInAHaystack.Gameplay;
using TMPro;
using Unity.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.Experimental.Rendering;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class NeedleVictoryCinematic : MonoBehaviour
	{
		private sealed class PrintView
		{
			public RectTransform Root;

			public RectTransform Shadow;

			public CanvasGroup Group;

			public RawImage Photo;

			public Image Develop;

			public TMP_Text Placeholder;
		}

		private readonly struct VideoFrameKey : IEquatable<VideoFrameKey>
		{
			private readonly float blackout;

			private readonly float title;

			private readonly float card;

			private readonly float thanks;

			private readonly int cardIndex;

			internal VideoFrameKey(float blackout, float title, float card, float thanks, int cardIndex)
			{
				this.blackout = blackout;
				this.title = title;
				this.card = card;
				this.thanks = thanks;
				this.cardIndex = cardIndex;
			}

			public bool Equals(VideoFrameKey other)
			{
				if (blackout.Equals(other.blackout) && title.Equals(other.title) && card.Equals(other.card) && thanks.Equals(other.thanks))
				{
					return cardIndex == other.cardIndex;
				}
				return false;
			}

			public override bool Equals(object value)
			{
				if (value is VideoFrameKey other)
				{
					return Equals(other);
				}
				return false;
			}

			public override int GetHashCode()
			{
				return HashCode.Combine(blackout, title, card, thanks, cardIndex);
			}
		}

		private sealed class RecapVideoRender : IDisposable
		{
			internal enum Pace
			{
				Background = 0,
				EndScreen = 1,
				Export = 2
			}

			private enum JobState
			{
				Idle = 0,
				Reading = 1,
				WaitingEncode = 2,
				Encoding = 3,
				Encoded = 4,
				Duplicate = 5
			}

			private sealed class Job
			{
				internal JobState State;

				internal NativeArray<byte> Pixels;

				internal AsyncGPUReadbackRequest Readback;

				internal bool ReadbackDone;

				internal bool ReadbackFailed;

				internal readonly Action<AsyncGPUReadbackRequest> OnReadback;

				internal NativeArray<byte> Jpeg;

				internal Exception EncodeError;

				internal int Finished;

				internal byte[] Pcm;

				internal int PcmLength;

				internal Job()
				{
					OnReadback = CompleteReadback;
				}

				private void CompleteReadback(AsyncGPUReadbackRequest request)
				{
					ReadbackFailed = request.hasError;
					ReadbackDone = true;
				}
			}

			private const int Width = 1280;

			private const int Height = 720;

			private const int Fps = 15;

			private const int JpegQuality = 82;

			private const int FrameBytes = 3686400;

			private const int MaxQueuedFrames = 96;

			private const float BackgroundRendersPerSecond = 20f;

			private static readonly List<RecapVideoRender> Live = new List<RecapVideoRender>();

			private static readonly WaitCallback EncodeCallback = Encode;

			private readonly NeedleVictoryCinematic owner;

			private readonly string tempPath;

			private readonly int frameCount = Mathf.RoundToInt(1245f);

			private readonly Queue<Job> queued = new Queue<Job>();

			private readonly Stack<Job> spareJobs = new Stack<Job>();

			private readonly Stack<NativeArray<byte>> sparePixels = new Stack<NativeArray<byte>>();

			private readonly List<Job> jobs = new List<Job>();

			private readonly List<NativeArray<byte>> pixelBuffers = new List<NativeArray<byte>>();

			private readonly Dictionary<int, float[]> audioScratch = new Dictionary<int, float[]>();

			private readonly AudioClip clip;

			private readonly float audioDeadline;

			private GameObject root;

			private GameObject cameraRoot;

			private NeedleVictoryCinematic view;

			private Camera camera;

			private RenderTexture target;

			private RenderPipeline.StandardRequest request;

			private Texture2D readbackFallback;

			private RecapAviWriter writer;

			private byte[] lastJpeg;

			private VideoFrameKey lastKey;

			private bool hasLastKey;

			private bool fileClosed;

			private bool disposed;

			private int nextRender;

			private int nextWrite;

			private int activeEncodes;

			private int channels;

			private int frequency;

			private int clipSamples;

			private int lastJpegLength;

			private float renderAllowance;

			private Task finishing;

			internal bool Complete { get; private set; }

			internal bool Committed { get; private set; }

			internal Exception Failure { get; private set; }

			internal bool Failed => Failure != null;

			internal int FramesWritten => nextWrite;

			internal int FramesRendered { get; private set; }

			internal double MainThreadMilliseconds { get; private set; }

			internal double LongestPumpMilliseconds { get; private set; }

			internal double SetupMilliseconds { get; private set; }

			internal int Pumps { get; private set; }

			internal string TemporaryPath => tempPath;

			internal RecapVideoRender(NeedleVictoryCinematic owner)
			{
				long timestamp = Stopwatch.GetTimestamp();
				this.owner = owner;
				clip = ((owner.music != null) ? owner.music.clip : null);
				if (clip == null)
				{
					throw new InvalidOperationException("The recap music is missing.");
				}
				if (clip.loadState != AudioDataLoadState.Loaded)
				{
					clip.LoadAudioData();
				}
				audioDeadline = Time.realtimeSinceStartup + 15f;
				string videoTempFolder = VideoTempFolder;
				Directory.CreateDirectory(videoTempFolder);
				tempPath = Path.Combine(videoTempFolder, "Recap_" + Guid.NewGuid().ToString("N") + ".avi.tmp");
				Live.Add(this);
				try
				{
					BuildView();
				}
				catch
				{
					Dispose();
					throw;
				}
				SetupMilliseconds = Elapsed(timestamp);
			}

			internal static void DisposeAll()
			{
				for (int num = Live.Count - 1; num >= 0; num--)
				{
					if (num < Live.Count)
					{
						Live[num].Dispose();
					}
				}
			}

			private void BuildView()
			{
				creatingExportView = true;
				try
				{
					root = new GameObject("Recap video render");
					UnityEngine.Object.DontDestroyOnLoad(root);
					view = root.AddComponent<NeedleVictoryCinematic>();
				}
				finally
				{
					creatingExportView = false;
				}
				view.Build();
				view.enabled = false;
				if (view.TryGetComponent<GraphicRaycaster>(out var component))
				{
					component.enabled = false;
				}
				view.title.text = owner.title.text;
				view.thanks.text = owner.thanks.text;
				view.cards = owner.cards;
				view.recapPhotos = owner.recapPhotos;
				view.currentCard = -1;
				view.photoPlaceholder.text = owner.photoPlaceholder.text;
				cameraRoot = new GameObject("Recap export camera");
				UnityEngine.Object.DontDestroyOnLoad(cameraRoot);
				camera = cameraRoot.AddComponent<Camera>();
				camera.enabled = false;
				camera.transform.position = new Vector3(0f, -40000f, 0f);
				camera.clearFlags = CameraClearFlags.Color;
				camera.backgroundColor = Color.black;
				camera.cullingMask = int.MinValue;
				camera.nearClipPlane = 0.1f;
				camera.farClipPlane = 10f;
				camera.allowHDR = false;
				camera.allowMSAA = false;
				target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
				target.Create();
				camera.targetTexture = target;
				Canvas component2 = view.GetComponent<Canvas>();
				component2.renderMode = RenderMode.ScreenSpaceCamera;
				component2.worldCamera = camera;
				component2.planeDistance = 1f;
				Transform[] componentsInChildren = root.GetComponentsInChildren<Transform>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					componentsInChildren[i].gameObject.layer = 31;
				}
				root.SetActive(value: true);
				request = new RenderPipeline.StandardRequest
				{
					destination = target,
					face = CubemapFace.Unknown
				};
				if (!RenderPipeline.SupportsRenderRequest(camera, request))
				{
					throw new NotSupportedException("The current graphics device cannot render the recap video.");
				}
				if (!SystemInfo.supportsAsyncGPUReadback)
				{
					readbackFallback = new Texture2D(1280, 720, TextureFormat.RGBA32, mipChain: false);
				}
			}

			internal void Pump(Pace pace, bool cardsReady)
			{
				if (!disposed && !Complete && !Failed && !fileClosed)
				{
					long timestamp = Stopwatch.GetTimestamp();
					try
					{
						PumpFrames(pace, cardsReady, timestamp);
					}
					catch (Exception ex)
					{
						Exception ex2 = (Failure = ex);
						UnityEngine.Debug.LogWarning("Recap video render failed: " + ex2.Message);
					}
					double num = Elapsed(timestamp);
					MainThreadMilliseconds += num;
					Pumps++;
					if (num > LongestPumpMilliseconds)
					{
						LongestPumpMilliseconds = num;
					}
				}
			}

			private void PumpFrames(Pace pace, bool cardsReady, long start)
			{
				if (finishing != null)
				{
					if (finishing.IsCompleted)
					{
						Exception ex = finishing.Exception?.GetBaseException();
						finishing = null;
						if (ex != null)
						{
							throw ex;
						}
						Complete = true;
					}
				}
				else
				{
					if (writer == null && !OpenWriter())
					{
						return;
					}
					double num = pace switch
					{
						Pace.EndScreen => 4.0, 
						Pace.Export => 12.0, 
						_ => 1.5, 
					};
					int maxEncodes = pace switch
					{
						Pace.EndScreen => 2, 
						Pace.Export => Mathf.Clamp(SystemInfo.processorCount - 2, 1, 4), 
						_ => 1, 
					};
					int num2 = pace switch
					{
						Pace.EndScreen => 4, 
						Pace.Export => 8, 
						_ => 2, 
					};
					int num3 = pace switch
					{
						Pace.EndScreen => 4, 
						Pace.Export => 32, 
						_ => 1, 
					};
					if (pace == Pace.Background)
					{
						renderAllowance = Mathf.Min(1f, renderAllowance + Time.unscaledDeltaTime * 20f);
					}
					else
					{
						renderAllowance = num3;
					}
					CollectEncodes();
					DispatchEncodes(maxEncodes);
					WriteReadyFrames(start, num);
					int num4 = 0;
					while (nextRender < frameCount && queued.Count < 96 && Elapsed(start) < num && (pace != Pace.Background || num4 <= 0))
					{
						float num5 = (float)nextRender / 15f;
						if (!cardsReady && num5 >= 6.25f)
						{
							break;
						}
						view.RenderAt(num5);
						VideoFrameKey videoFrameKey = view.CaptureVideoFrameKey();
						bool flag = hasLastKey && videoFrameKey.Equals(lastKey);
						if (!flag && (num4 >= num3 || renderAllowance < 1f || (pixelBuffers.Count >= num2 && sparePixels.Count == 0) || (pace == Pace.Background && Elapsed(start) > 0.5)))
						{
							break;
						}
						Job job = ((spareJobs.Count > 0) ? spareJobs.Pop() : NewJob());
						FillAudio(job, nextRender);
						if (flag)
						{
							job.State = JobState.Duplicate;
						}
						else
						{
							job.Pixels = ((sparePixels.Count > 0) ? sparePixels.Pop() : NewPixels());
							Canvas.ForceUpdateCanvases();
							RenderPipeline.SubmitRenderRequest(camera, request);
							if (readbackFallback == null)
							{
								job.ReadbackDone = (job.ReadbackFailed = false);
								job.State = JobState.Reading;
								job.Readback = AsyncGPUReadback.RequestIntoNativeArray(ref job.Pixels, target, 0, TextureFormat.RGBA32, job.OnReadback);
							}
							else
							{
								RenderTexture active = RenderTexture.active;
								try
								{
									RenderTexture.active = target;
									readbackFallback.ReadPixels(new Rect(0f, 0f, 1280f, 720f), 0, 0, recalculateMipMaps: false);
								}
								finally
								{
									RenderTexture.active = active;
								}
								NativeArray<byte>.Copy(readbackFallback.GetPixelData<byte>(0), job.Pixels, 3686400);
								job.State = JobState.WaitingEncode;
							}
							lastKey = videoFrameKey;
							hasLastKey = true;
							num4++;
							renderAllowance--;
							FramesRendered++;
						}
						queued.Enqueue(job);
						nextRender++;
					}
					DispatchEncodes(maxEncodes);
					WriteReadyFrames(start, num);
					if (nextWrite == frameCount && queued.Count == 0 && finishing == null)
					{
						RecapAviWriter recapAviWriter = writer;
						finishing = Task.Run((Action)recapAviWriter.Finish);
					}
				}
			}

			private static double Elapsed(long start)
			{
				return (double)(Stopwatch.GetTimestamp() - start) * 1000.0 / (double)Stopwatch.Frequency;
			}

			private bool OpenWriter()
			{
				switch (clip.loadState)
				{
				case AudioDataLoadState.Failed:
					throw new InvalidOperationException("The recap music could not be decoded.");
				default:
					if (clip.loadState == AudioDataLoadState.Unloaded)
					{
						clip.LoadAudioData();
					}
					if (Time.realtimeSinceStartup < audioDeadline)
					{
						return false;
					}
					throw new InvalidOperationException("The recap music could not be decoded.");
				case AudioDataLoadState.Loaded:
					channels = clip.channels;
					frequency = clip.frequency;
					clipSamples = clip.samples;
					if (channels < 1 || channels > 2)
					{
						throw new InvalidOperationException("The recap music could not be decoded.");
					}
					writer = new RecapAviWriter(tempPath, 1280, 720, 15, frequency, channels);
					return true;
				}
			}

			private Job NewJob()
			{
				Job job = new Job();
				jobs.Add(job);
				return job;
			}

			private NativeArray<byte> NewPixels()
			{
				NativeArray<byte> nativeArray = new NativeArray<byte>(3686400, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
				pixelBuffers.Add(nativeArray);
				return nativeArray;
			}

			private void FillAudio(Job job, int frame)
			{
				int num = (int)((long)frame * (long)frequency / 15);
				int num2 = ((int)((long)(frame + 1) * (long)frequency / 15) - num) * channels;
				if (!audioScratch.TryGetValue(num2, out var value))
				{
					value = (audioScratch[num2] = new float[num2]);
				}
				if (num < clipSamples)
				{
					if (!clip.GetData(value, num))
					{
						throw new InvalidOperationException("The recap music samples could not be read.");
					}
				}
				else
				{
					Array.Clear(value, 0, num2);
				}
				if (job.Pcm == null || job.Pcm.Length < num2 * 2)
				{
					job.Pcm = new byte[num2 * 2];
				}
				byte[] pcm = job.Pcm;
				for (int i = 0; i < num2; i++)
				{
					float num3 = (float)(num + i / channels) / (float)frequency;
					float num4 = Mathf.Clamp01((83f - num3) / 0.75f);
					short num5 = (short)Mathf.RoundToInt(Mathf.Clamp(value[i] * num4, -1f, 1f) * 32767f);
					pcm[i * 2] = (byte)num5;
					pcm[i * 2 + 1] = (byte)(num5 >> 8);
				}
				job.PcmLength = num2 * 2;
			}

			private void CollectEncodes()
			{
				foreach (Job item in queued)
				{
					if (item.State == JobState.Encoding && Volatile.Read(ref item.Finished) != 0)
					{
						item.State = JobState.Encoded;
						activeEncodes--;
						sparePixels.Push(item.Pixels);
						item.Pixels = default;
					}
				}
			}

			private void DispatchEncodes(int maxEncodes)
			{
				foreach (Job item in queued)
				{
					if (item.State == JobState.Reading)
					{
						if (!item.ReadbackDone)
						{
							break;
						}
						if (item.ReadbackFailed)
						{
							throw new InvalidOperationException("The recap frame could not be read back from the GPU.");
						}
						item.State = JobState.WaitingEncode;
					}
					if (item.State == JobState.WaitingEncode)
					{
						if (activeEncodes >= maxEncodes)
						{
							break;
						}
						item.State = JobState.Encoding;
						item.EncodeError = null;
						Volatile.Write(ref item.Finished, 0);
						activeEncodes++;
						ThreadPool.QueueUserWorkItem(EncodeCallback, item);
					}
				}
			}

			private static void Encode(object state)
			{
				Job job = (Job)state;
				try
				{
					job.Jpeg = ImageConversion.EncodeNativeArrayToJPG(job.Pixels, GraphicsFormat.R8G8B8A8_SRGB, 1280u, 720u, 0u, 82);
				}
				catch (Exception encodeError)
				{
					job.EncodeError = encodeError;
				}
				finally
				{
					Volatile.Write(ref job.Finished, 1);
				}
			}

			private void WriteReadyFrames(long start, double budget)
			{
				while (queued.Count > 0 && Elapsed(start) < budget)
				{
					Job job = queued.Peek();
					if (job.State == JobState.Encoding && Volatile.Read(ref job.Finished) != 0)
					{
						job.State = JobState.Encoded;
						activeEncodes--;
						sparePixels.Push(job.Pixels);
						job.Pixels = default;
					}
					if (job.State == JobState.Encoded)
					{
						if (job.EncodeError != null)
						{
							throw job.EncodeError;
						}
						if (!job.Jpeg.IsCreated)
						{
							throw new InvalidOperationException("A recap frame could not be encoded.");
						}
						int length = job.Jpeg.Length;
						if (lastJpeg == null || lastJpeg.Length < length)
						{
							lastJpeg = new byte[(length + 65535) & -65536];
						}
						NativeArray<byte>.Copy(job.Jpeg, 0, lastJpeg, 0, length);
						lastJpegLength = length;
						job.Jpeg.Dispose();
						job.Jpeg = default;
					}
					else if (job.State != JobState.Duplicate || lastJpegLength == 0)
					{
						break;
					}
					writer.Append(lastJpeg, lastJpegLength, job.Pcm, job.PcmLength);
					queued.Dequeue();
					job.State = JobState.Idle;
					spareJobs.Push(job);
					nextWrite++;
				}
			}

			internal Task CommitAsync(string destination)
			{
				if (!Complete || disposed)
				{
					throw new InvalidOperationException("The recap video is not ready.");
				}
				if (!fileClosed)
				{
					writer.Dispose();
					writer = null;
					fileClosed = true;
				}
				string source = tempPath;
				return Task.Run(() =>
				{
					MoveVideo(source, destination);
				});
			}

			internal void MarkCommitted()
			{
				Committed = true;
			}

			private static void MoveVideo(string source, string destination)
			{
				Directory.CreateDirectory(Path.GetDirectoryName(destination));
				if (string.Equals(Path.GetPathRoot(Path.GetFullPath(source)), Path.GetPathRoot(Path.GetFullPath(destination)), StringComparison.OrdinalIgnoreCase))
				{
					File.Move(source, destination);
					return;
				}
				string text = destination + ".partial";
				try
				{
					File.Copy(source, text, overwrite: false);
					File.Move(text, destination);
				}
				finally
				{
					if (File.Exists(text))
					{
						File.Delete(text);
					}
				}
				try
				{
					File.Delete(source);
				}
				catch (IOException)
				{
				}
				catch (UnauthorizedAccessException)
				{
				}
			}

			public void Dispose()
			{
				if (disposed)
				{
					return;
				}
				disposed = true;
				Live.Remove(this);
				foreach (Job job in jobs)
				{
					if (job.State == JobState.Reading && !job.ReadbackDone)
					{
						job.Readback.WaitForCompletion();
					}
				}
				Stopwatch stopwatch = Stopwatch.StartNew();
				bool flag = false;
				while (!flag && stopwatch.ElapsedMilliseconds < 3000)
				{
					flag = true;
					foreach (Job job2 in jobs)
					{
						if (job2.State == JobState.Encoding && Volatile.Read(ref job2.Finished) == 0)
						{
							flag = false;
							break;
						}
					}
					if (!flag)
					{
						Thread.Sleep(1);
					}
				}
				bool flag2 = finishing == null;
				if (!flag2)
				{
					try
					{
						flag2 = finishing.Wait(Math.Max(0, 3000 - (int)stopwatch.ElapsedMilliseconds));
					}
					catch (AggregateException)
					{
						flag2 = true;
					}
				}
				if (flag)
				{
					foreach (Job job3 in jobs)
					{
						if (job3.Jpeg.IsCreated)
						{
							job3.Jpeg.Dispose();
						}
						job3.Jpeg = default;
						job3.Pixels = default;
					}
					foreach (NativeArray<byte> pixelBuffer in pixelBuffers)
					{
						if (pixelBuffer.IsCreated)
						{
							pixelBuffer.Dispose();
						}
					}
				}
				pixelBuffers.Clear();
				sparePixels.Clear();
				queued.Clear();
				spareJobs.Clear();
				jobs.Clear();
				lastJpeg = null;
				lastJpegLength = 0;
				if (flag2)
				{
					try
					{
						writer?.Dispose();
					}
					catch (Exception ex2)
					{
						UnityEngine.Debug.LogWarning("Could not close a recap video render: " + ex2.Message);
					}
					writer = null;
					if (!Committed)
					{
						try
						{
							if (File.Exists(tempPath))
							{
								File.Delete(tempPath);
							}
						}
						catch (Exception ex3)
						{
							UnityEngine.Debug.LogWarning("Could not remove a temporary recap video: " + ex3.Message);
						}
					}
				}
				if (readbackFallback != null)
				{
					UnityEngine.Object.Destroy(readbackFallback);
				}
				if (target != null)
				{
					target.Release();
					UnityEngine.Object.Destroy(target);
				}
				if (root != null)
				{
					UnityEngine.Object.Destroy(root);
				}
				if (cameraRoot != null)
				{
					UnityEngine.Object.Destroy(cameraRoot);
				}
			}
		}

		private sealed class ClickSink : MonoBehaviour, IPointerClickHandler, IEventSystemHandler
		{
			public void OnPointerClick(PointerEventData eventData)
			{
			}
		}

		private const string OpenFolderCaption = "Open folder";

		private static bool creatingExportView;

		private bool exportView;

		private bool exportBusy;

		private bool exportFinished;

		private GameObject exportControls;

		private Button exportButton;

		private Button returnButton;

		private Button continueButton;

		private TMP_Text exportLabel;

		private TMP_Text returnLabel;

		private TMP_Text continueLabel;

		private bool continuePending;

		private bool layoutContinue;

		private Image exportIcon;

		private string exportCaption = "Export video";

		private string layoutCaption;

		private string layoutLanguage;

		private float layoutWidth;

		private string exportedVideoPath;

		private string recapArchiveKey;

		private bool openedFromSaveMenu;

		private bool ownsArchivedPhotos;

		private bool autoContinueStarted;

		private bool autoContinueFailed;

		private const float MusicGuardInterval = 0.25f;

		internal static bool MusicGuardEnabled = true;

		private AudioListener fallbackListener;

		private float nextMusicGuardAt;

		private const int PrintSlots = 4;

		private const float PrintDropStart = 0.12f;

		private const float PrintDropSeconds = 0.75f;

		private const float PrintDevelopDelay = 0.3f;

		private const float PrintDevelopSeconds = 1.8f;

		private const float PrintFadeSeconds = 0.6f;

		private const float FlashSeconds = 0.35f;

		private static readonly Vector2 PrintSize = new Vector2(600f, 500f);

		private const float PrintBorder = 24f;

		private const float PrintBottomBorder = 96f;

		private static readonly string[] SnapSoundResources = new string[2] { "Audio/Credits/PhotoSnap1", "Audio/Credits/PhotoSnap2" };

		private const string PlaceSoundResource = "Audio/Credits/PhotoPlace";

		private const string PlaceSoundFallback = "Audio/Guide/Drop/DropPaper";

		private RectTransform printBoard;

		private CanvasGroup printBoardGroup;

		private readonly PrintView[] printViews = new PrintView[4];

		private Image snapshotFlash;

		private AudioSource printAudio;

		private AudioClip[] snapClips;

		private AudioClip placeClip;

		private int lastSnapCard = -1;

		private int lastPlaceCard = -1;

		private float printMotion;

		internal const string VideoTempExtension = ".avi.tmp";

		internal static bool VideoPrerenderEnabled = true;

		private const float VideoPrerenderDelaySeconds = 1.5f;

		private RecapVideoRender videoRender;

		private float videoPrerenderAt = float.PositiveInfinity;

		private bool videoPhotosResolved;

		private Slider creditsVolumeSlider;

		private RectTransform creditsVolumePanel;

		internal const float DefaultCreditsVolume = 0.5f;

		private float creditsVolume = 0.5f;

		private float lastAudibleCreditsVolume = 0.5f;

		private bool draggingCreditsVolume;

		public const float ShareRecapTotalSeconds = 83f;

		private const float BlackFadeSeconds = 0.65f;

		private const float CardsStartSeconds = 6.25f;

		private const float CardsEndSeconds = 76.75f;

		internal const string MusicResource = "Audio/Music/Mud and Mayhem2";

		internal const char CreditsSeparator = '\u001e';

		private static NeedleVictoryCinematic instance;

		private static bool sessionEnded;

		private bool closingArenaRecap;

		private readonly HashSet<int> usedPhotoIds = new HashSet<int>();

		private List<SessionRecapCard> cards;

		private Image blackout;

		private TMP_Text title;

		private TMP_Text fact;

		private TMP_Text thanks;

		private TMP_Text photoPlaceholder;

		private TMP_FontAsset menuFont;

		private RawImage photograph;

		private CanvasGroup titleGroup;

		private CanvasGroup cardGroup;

		private CanvasGroup thanksGroup;

		private AudioSource music;

		private bool musicMuted;

		private Button musicMuteButton;

		private Button skipButton;

		private CanvasGroup skipGroup;

		private bool skipping;

		private float skipOpacity = 1f;

		private TMP_Text musicMuteLabel;

		private Image musicMuteIcon;

		private Sprite speakerIcon;

		private Sprite mutedSpeakerIcon;

		private float startedAt = float.NegativeInfinity;

		private bool transitionOnly;

		private bool awaitingSceneChange;

		private bool enteredFromBlack;

		private Texture2D[] recapPhotos;

		private int sceneHandleAtBegin;

		private int currentCard = -1;

		private int playbackGeneration;

		private bool creditsAudioIsolationActive;

		private bool listenerWasPausedBeforeCredits;

		private float listenerVolumeBeforeCredits = 1f;

		internal static string VideoTempFolder => Path.Combine(Application.temporaryCachePath, "RecapVideo");

		public static bool IsPlaying
		{
			get
			{
				if (instance != null && instance.isActiveAndEnabled && !instance.transitionOnly && float.IsFinite(instance.startedAt))
				{
					return Time.unscaledTime - instance.startedAt < 83f;
				}
				return false;
			}
		}

		public static bool BlocksGameplay
		{
			get
			{
				if (instance != null && instance.isActiveAndEnabled && !instance.exportView)
				{
					return !instance.transitionOnly;
				}
				return false;
			}
		}

		public static float TransitionToBlackSeconds => 0.65f;

		public static void OpenCompletedSaveRecap(string key)
		{
			SessionRecapArchive.Record record = SessionRecapArchive.Read(key);
			if (record == null || SessionRecapArchive.HasExport(key))
			{
				SessionRecapArchive.OpenVideoFolder(key);
				return;
			}
			EnsureInstance();
			NeedleVictoryCinematic needleVictoryCinematic = instance;
			needleVictoryCinematic.Build();
			needleVictoryCinematic.DiscardVideoRender();
			needleVictoryCinematic.ReleaseArchivedPhotos();
			needleVictoryCinematic.openedFromSaveMenu = true;
			needleVictoryCinematic.recapArchiveKey = key;
			needleVictoryCinematic.title.text = record.title;
			needleVictoryCinematic.thanks.text = GameLocalization.Text("CAMPAIGN COMPLETE");
			needleVictoryCinematic.photoPlaceholder.text = record.placeholder;
			needleVictoryCinematic.cards = new List<SessionRecapCard>();
			SessionRecapArchive.Card[] array = record.cards;
			foreach (SessionRecapArchive.Card card in array)
			{
				needleVictoryCinematic.cards.Add(new SessionRecapCard((SessionRecapMomentKind)card.moment, card.text));
			}
			needleVictoryCinematic.recapPhotos = SessionRecapArchive.LoadPhotos(key, record);
			needleVictoryCinematic.ownsArchivedPhotos = true;
			needleVictoryCinematic.currentCard = -1;
			needleVictoryCinematic.transitionOnly = false;
			needleVictoryCinematic.awaitingSceneChange = false;
			needleVictoryCinematic.startedAt = Time.unscaledTime - 83f;
			needleVictoryCinematic.exportFinished = false;
			needleVictoryCinematic.exportedVideoPath = null;
			needleVictoryCinematic.SetExportCaption("Export video");
			needleVictoryCinematic.music.clip = global::RecoveryAudio.Resolve(Resources.Load<AudioClip>("Audio/Music/Mud and Mayhem2"));
			needleVictoryCinematic.music.Stop();
			needleVictoryCinematic.gameObject.SetActive(value: true);
			needleVictoryCinematic.RenderAt(83f);
			needleVictoryCinematic.ShowExportControls();
			needleVictoryCinematic.ExportVideoClicked();
		}

		private void ReleaseArchivedPhotos()
		{
			if (!ownsArchivedPhotos)
			{
				return;
			}
			if (recapPhotos != null)
			{
				Texture2D[] array = recapPhotos;
				foreach (Texture2D texture2D in array)
				{
					if (texture2D != null && !SessionRecapStock.IsStockAsset(texture2D))
					{
						UnityEngine.Object.Destroy(texture2D);
					}
				}
			}
			recapPhotos = null;
			ownsArchivedPhotos = false;
		}

		private void BuildMusicControl()
		{
			musicMuteButton = ExportAction("Mute music", new Vector2(0.825f, 0.04f), new Vector2(0.975f, 0.102f), () =>
			{
				SetMusicMuted(!musicMuted);
			}, out musicMuteLabel);
			musicMuteButton.transform.SetParent(base.transform, worldPositionStays: false);
			musicMuteButton.navigation = new Navigation
			{
				mode = Navigation.Mode.None
			};
			RectTransform obj = (RectTransform)musicMuteButton.transform;
			Vector2 vector = (obj.pivot = new Vector2(1f, 0f));
			Vector2 anchorMin = (obj.anchorMax = vector);
			obj.anchorMin = anchorMin;
			obj.anchoredPosition = new Vector2(-24f, 24f);
			obj.sizeDelta = new Vector2(60f, 60f);
			musicMuteLabel.gameObject.SetActive(value: false);
			RectTransform rectTransform = Rect(obj, "Speaker icon", Vector2.zero, Vector2.one);
			rectTransform.offsetMin = new Vector2(3f, 3f);
			rectTransform.offsetMax = new Vector2(-3f, -3f);
			musicMuteIcon = rectTransform.gameObject.AddComponent<Image>();
			musicMuteIcon.preserveAspect = true;
			musicMuteIcon.raycastTarget = false;
			speakerIcon = MinimalUiIcons.Get("Speaker");
			mutedSpeakerIcon = MinimalUiIcons.Get("SpeakerMuted");
			musicMuteIcon.material = MinimalUiIcons.Material;
			musicMuteIcon.sprite = speakerIcon;
			BuildCreditsVolumeSlider();
		}

		private void SetMusicMuted(bool muted)
		{
			SetCreditsVolume(muted ? 0f : Mathf.Max(0.01f, lastAudibleCreditsVolume));
		}

		private void LateUpdate()
		{
			UpdateCreditsVolumeHover();
			if (musicMuteIcon != null && musicMuteLabel != null)
			{
				musicMuteIcon.color = musicMuteLabel.color;
			}
			if (exportIcon != null && exportLabel != null)
			{
				exportIcon.color = exportLabel.color * exportLabel.canvasRenderer.GetColor();
			}
			if (!exportView && !transitionOnly && base.gameObject.activeInHierarchy && float.IsFinite(startedAt))
			{
				Cursor.lockState = CursorLockMode.None;
				Cursor.visible = true;
			}
			PumpVideoRender();
		}

		private void BuildExportControls()
		{
			exportControls = Rect(base.transform, "Recap actions", Vector2.zero, Vector2.one).gameObject;
			continueButton = ExportAction("Continue", new Vector2(0.36f, 0.44f), new Vector2(0.64f, 0.51f), () =>
			{
				StartCoroutine(ContinueToFarm());
			}, out continueLabel);
			exportButton = ExportAction("Export video", new Vector2(0.36f, 0.24f), new Vector2(0.64f, 0.31f), ExportVideoClicked, out exportLabel);
			returnButton = ExportAction("Exit", new Vector2(0.025f, 0.04f), new Vector2(0.22f, 0.105f), () =>
			{
				StartCoroutine(FadeRecapToMenu());
			}, out returnLabel);
			RectTransform rectTransform = Rect(exportButton.transform, "Export icon", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
			rectTransform.sizeDelta = new Vector2(42f, 42f);
			rectTransform.anchoredPosition = new Vector2(45f, 0f);
			exportIcon = rectTransform.gameObject.AddComponent<Image>();
			exportIcon.sprite = global::RecoveryArt.LoadSprite("UI/MinimalIcons/ExportVideo");
			exportIcon.preserveAspect = true;
			exportIcon.raycastTarget = false;
			exportButton.navigation = new Navigation
			{
				mode = Navigation.Mode.Explicit,
				selectOnDown = returnButton,
				selectOnUp = returnButton
			};
			returnButton.navigation = new Navigation
			{
				mode = Navigation.Mode.Explicit,
				selectOnDown = exportButton,
				selectOnUp = exportButton
			};
			LayoutExportActions();
			exportControls.SetActive(value: false);
		}

		private void SetExportCaption(string source)
		{
			exportCaption = source;
			layoutCaption = null;
			LayoutExportActions();
		}

		private void LayoutExportActions()
		{
			if (exportLabel == null || returnLabel == null)
			{
				return;
			}
			bool flag = !openedFromSaveMenu && (HaystackDirector.ActiveLocalDirector?.CanContinueAfterRecap ?? false);
			if (continueButton != null)
			{
				continueButton.gameObject.SetActive(flag);
			}
			float width = ((RectTransform)base.transform).rect.width * 0.86f;
			if (!(layoutCaption == exportCaption) || !(layoutLanguage == GameLocalization.CurrentCode) || !Mathf.Approximately(width, layoutWidth) || layoutContinue != flag)
			{
				layoutContinue = flag;
				layoutCaption = exportCaption;
				layoutLanguage = GameLocalization.CurrentCode;
				layoutWidth = width;
				exportLabel.text = GameLocalization.Text(exportCaption);
				returnLabel.text = GameLocalization.Text("Exit");
				if (flag)
				{
					continueLabel.text = GameLocalization.Text("Continue");
					Fit(continueButton, continueLabel, 0.44f, 0f);
				}
				bool flag2 = exportCaption != "Open folder";
				if (exportIcon != null)
				{
					exportIcon.gameObject.SetActive(flag2);
				}
				Fit(exportButton, exportLabel, flag ? 0.35f : 0.44f, flag2 ? 56 : 0);
				Fit(returnButton, returnLabel, flag ? 0.26f : 0.35f, 0f);
				exportButton.navigation = new Navigation
				{
					mode = Navigation.Mode.Explicit,
					selectOnUp = (flag ? continueButton : returnButton),
					selectOnDown = returnButton
				};
				returnButton.navigation = new Navigation
				{
					mode = Navigation.Mode.Explicit,
					selectOnUp = exportButton,
					selectOnDown = (flag ? continueButton : exportButton)
				};
				if (flag)
				{
					continueButton.navigation = new Navigation
					{
						mode = Navigation.Mode.Explicit,
						selectOnUp = returnButton,
						selectOnDown = exportButton
					};
				}
			}
			void Fit(Button button, TMP_Text label, float y, float iconSpace)
			{
				GameUiTypography.Apply(label);
				label.enableAutoSizing = true;
				label.fontSizeMin = 20f;
				float fontSizeMax = (label.fontSize = 36f);
				label.fontSizeMax = fontSizeMax;
				label.alignment = TextAlignmentOptions.Center;
				label.textWrappingMode = TextWrappingModes.NoWrap;
				float x = label.GetPreferredValues(label.text, float.PositiveInfinity, float.PositiveInfinity).x;
				RectTransform obj = (RectTransform)button.transform;
				Vector2 anchorMin = (obj.anchorMax = new Vector2(0.5f, y));
				obj.anchorMin = anchorMin;
				obj.pivot = new Vector2(0.5f, 0.5f);
				obj.anchoredPosition = Vector2.zero;
				obj.sizeDelta = new Vector2(Mathf.Min(Mathf.Max(160f, width), x + 48f + iconSpace), 68f);
				RectTransform rectTransform = label.rectTransform;
				rectTransform.anchorMin = Vector2.zero;
				rectTransform.anchorMax = Vector2.one;
				rectTransform.offsetMin = new Vector2(24f + iconSpace, 8f);
				rectTransform.offsetMax = new Vector2(-24f, -8f);
			}
		}

		private Button ExportAction(string text, Vector2 min, Vector2 max, UnityAction action, out TMP_Text label)
		{
			ProductionCanvasView productionCanvasView = UnityEngine.Object.FindFirstObjectByType<ProductionCanvasView>(FindObjectsInactive.Include);
			Button button = ((productionCanvasView != null) ? productionCanvasView.SettingsButtonTemplate("settings") : null);
			if (button != null)
			{
				Button button2 = UnityEngine.Object.Instantiate(button, exportControls.transform, worldPositionStays: false);
				button2.name = text;
				ProductionCanvasView.ClearClonedControlEvents(button2.gameObject);
				RectTransform obj = (RectTransform)button2.transform;
				obj.anchorMin = min;
				obj.anchorMax = max;
				Vector2 offsetMin = (obj.offsetMax = Vector2.zero);
				obj.offsetMin = offsetMin;
				obj.localScale = Vector3.one;
				label = button2.GetComponentInChildren<TMP_Text>(includeInactive: true);
				label.text = GameLocalization.Text(text);
				label.enableAutoSizing = true;
				label.fontSizeMin = 17f;
				label.fontSizeMax = 28f;
				label.rectTransform.localScale = Vector3.one;
				button2.GetComponent<UiHoverTextGrow>()?.ConfigureLegacyLabelOnly(label);
				GameLocalization.Attach(label);
				ProductionUiSfxRelay.Attach(button2.gameObject, isSlider: false);
				button2.onClick.AddListener(action);
				button2.gameObject.SetActive(value: true);
				return button2;
			}
			RectTransform rectTransform = Rect(exportControls.transform, text, min, max);
			Image image = rectTransform.gameObject.AddComponent<Image>();
			image.color = Color.clear;
			Button button3 = rectTransform.gameObject.AddComponent<Button>();
			button3.targetGraphic = image;
			button3.onClick.AddListener(action);
			label = Label(rectTransform, "Label", 28f, TextAlignmentOptions.Center, new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.92f));
			label.text = GameLocalization.Text(text);
			label.enableAutoSizing = true;
			label.fontSizeMin = 17f;
			button3.targetGraphic = label;
			ColorBlock colors = button3.colors;
			Color color = (colors.selectedColor = new Color(0.98f, 0.97f, 0.96f, 1f));
			Color normalColor = (colors.highlightedColor = color);
			colors.normalColor = normalColor;
			colors.pressedColor = new Color(0.8036f, 0.7954f, 0.7872f, 1f);
			button3.colors = colors;
			rectTransform.gameObject.AddComponent<UiHoverTextGrow>().ConfigureLegacyLabelOnly(label);
			ProductionUiSfxRelay.Attach(rectTransform.gameObject, isSlider: false);
			return button3;
		}

		private void ShowExportControls()
		{
			if (exportControls == null)
			{
				return;
			}
			if (!openedFromSaveMenu && !closingArenaRecap && !autoContinueFailed)
			{
				HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
				if ((object)activeLocalDirector != null && activeLocalDirector.CanContinueAfterRecap)
				{
					if (!autoContinueStarted)
					{
						autoContinueStarted = true;
						StartCoroutine(AutoContinueToFarm());
					}
					return;
				}
			}
			thanksGroup.alpha = 1f;
			bool num = !exportControls.activeSelf;
			exportControls.SetActive(value: true);
			if (musicMuteButton != null)
			{
				musicMuteButton.gameObject.SetActive(value: false);
			}
			thanks.rectTransform.anchorMin = new Vector2(0.08f, 0.53f);
			thanks.rectTransform.anchorMax = new Vector2(0.92f, 0.66f);
			LayoutExportActions();
			HaystackDirector activeLocalDirector2 = HaystackDirector.ActiveLocalDirector;
			returnButton.interactable = !exportBusy && !continuePending && (openedFromSaveMenu || layoutContinue || (activeLocalDirector2 != null && activeLocalDirector2.IsSpawned) || CompetitiveRace.Active != null || SceneManager.GetActiveScene().handle != sceneHandleAtBegin);
			if (continueButton != null)
			{
				continueButton.interactable = !exportBusy && !continuePending;
			}
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
			if (num)
			{
				if (layoutContinue)
				{
					continueButton.Select();
				}
				else
				{
					exportButton.Select();
				}
			}
		}

		private void ExportVideoClicked()
		{
			if (!exportBusy)
			{
				if (exportFinished && !string.IsNullOrEmpty(exportedVideoPath))
				{
					SessionRecapArchive.RevealVideo(exportedVideoPath);
				}
				else
				{
					StartCoroutine(ExportRecapVideo());
				}
			}
		}

		private IEnumerator FadeRecapToMenu()
		{
			if (exportBusy)
			{
				yield break;
			}
			DiscardVideoRender();
			exportControls.SetActive(value: false);
			startedAt = float.NegativeInfinity;
			thanksGroup.alpha = 0f;
			HaystackDirector director = HaystackDirector.ActiveLocalDirector;
			if (director == null && CompetitiveRace.Active != null)
			{
				director = CompetitiveRace.Active.ForSlot(0);
			}
			if (!openedFromSaveMenu && director != null && (director.IsSpawned || director.IsCompetitive))
			{
				blackout.color = Color.black;
				director.ExitCompletedSessionLocal();
				while (director != null && director.IsSpawned)
				{
					yield return null;
				}
				while (SceneManager.GetActiveScene().handle == sceneHandleAtBegin)
				{
					yield return null;
				}
			}
			float start = Time.unscaledTime;
			while (Time.unscaledTime - start < 0.65f)
			{
				blackout.color = new Color(0f, 0f, 0f, 1f - Smooth01((Time.unscaledTime - start) / 0.65f));
				yield return null;
			}
			ForceHide();
		}

		private IEnumerator AutoContinueToFarm()
		{
			if (musicMuteButton != null)
			{
				musicMuteButton.gameObject.SetActive(value: false);
			}
			int generation = playbackGeneration;
			GameNetworkSession session = UnityEngine.Object.FindFirstObjectByType<GameNetworkSession>();
			float deadline = Time.unscaledTime + 20f;
			while (session == null || !session.IsLocalSpectatorClient)
			{
				HaystackDirector director = HaystackDirector.ActiveLocalDirector;
				if (generation != playbackGeneration)
				{
					yield break;
				}
				if (director == null || !director.CanContinueAfterRecap || Time.unscaledTime >= deadline || director.IsFreePlay)
				{
					break;
				}
				director.RequestContinueAfterRecap();
				float wait = Time.unscaledTime + 1f;
				while (Time.unscaledTime < wait && director != null && !director.IsFreePlay)
				{
					yield return null;
				}
			}
			if (generation != playbackGeneration)
			{
				yield break;
			}
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if ((session != null && session.IsLocalSpectatorClient) || (activeLocalDirector != null && activeLocalDirector.IsFreePlay))
			{
				yield return ContinueToFarm();
				if (!base.gameObject.activeSelf || generation != playbackGeneration)
				{
					yield break;
				}
			}
			autoContinueFailed = true;
			ShowExportControls();
		}

		private IEnumerator ContinueToFarm()
		{
			if (exportBusy || continuePending)
			{
				yield break;
			}
			GameNetworkSession gameNetworkSession = UnityEngine.Object.FindFirstObjectByType<GameNetworkSession>();
			if (gameNetworkSession != null && gameNetworkSession.IsLocalSpectatorClient)
			{
				ForceHide();
				yield break;
			}
			HaystackDirector director = HaystackDirector.ActiveLocalDirector;
			if (director == null || !director.CanContinueAfterRecap)
			{
				yield break;
			}
			continuePending = true;
			director.RequestContinueAfterRecap();
			float deadline = Time.unscaledTime + 8f;
			while (director != null && !director.IsFreePlay && Time.unscaledTime < deadline)
			{
				yield return null;
			}
			continuePending = false;
			if (!(director == null) && director.IsFreePlay)
			{
				DiscardVideoRender();
				exportControls.SetActive(value: false);
				thanksGroup.alpha = 0f;
				startedAt = float.NegativeInfinity;
				awaitingSceneChange = false;
				float refillStartDeadline = Time.unscaledTime + 0.6f;
				while (director != null && !director.IsPileResetting && Time.unscaledTime < refillStartDeadline)
				{
					yield return null;
				}
				float refillDeadline = Time.unscaledTime + 8f;
				while (director != null && director.IsPileResetting && Time.unscaledTime < refillDeadline)
				{
					yield return null;
				}
				float start = Time.unscaledTime;
				while (Time.unscaledTime - start < 0.65f)
				{
					blackout.color = new Color(0f, 0f, 0f, 1f - Smooth01((Time.unscaledTime - start) / 0.65f));
					yield return null;
				}
				ForceHide();
			}
		}

		private IEnumerator ExportRecapVideo()
		{
			int generation = playbackGeneration;
			exportBusy = true;
			Button button = exportButton;
			Button button2 = returnButton;
			bool interactable = false;
			button2.interactable = false;
			button.interactable = interactable;
			SetExportCaption("Exporting video...");
			Exception ex = null;
			string savedPath = null;
			for (int attempt = 0; attempt < 2; attempt++)
			{
				if (savedPath != null)
				{
					break;
				}
				RecapVideoRender render;
				try
				{
					render = EnsureVideoRender();
				}
				catch (Exception ex2)
				{
					ex = ex2;
					break;
				}
				while (render == videoRender && !render.Complete && !render.Failed)
				{
					yield return null;
				}
				if (generation != playbackGeneration)
				{
					yield break;
				}
				if (render != videoRender)
				{
					ex = new InvalidOperationException("The recap video was closed.");
					break;
				}
				if (render.Failed)
				{
					ex = render.Failure;
					DiscardVideoRender();
					continue;
				}
				string videosFolder = SessionRecapArchive.VideosFolder;
				string finalPath = Path.Combine(videosFolder, "Recap_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + "_" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".avi");
				Task move;
				try
				{
					move = render.CommitAsync(finalPath);
				}
				catch (Exception ex3)
				{
					ex = ex3;
					break;
				}
				while (!move.IsCompleted)
				{
					yield return null;
				}
				if (generation != playbackGeneration)
				{
					yield break;
				}
				if (move.IsFaulted)
				{
					ex = move.Exception.GetBaseException();
					break;
				}
				render.MarkCommitted();
				if (render == videoRender)
				{
					DiscardVideoRender();
				}
				savedPath = finalPath;
				ex = null;
			}
			exportBusy = false;
			Button button3 = exportButton;
			Button button4 = returnButton;
			interactable = true;
			button4.interactable = true;
			button3.interactable = interactable;
			exportFinished = savedPath != null;
			if (exportFinished)
			{
				exportedVideoPath = savedPath;
				SessionRecapArchive.RecordExport(recapArchiveKey, savedPath);
			}
			SetExportCaption(exportFinished ? "Open folder" : "Export failed - Try again");
			if (!exportFinished)
			{
				UnityEngine.Debug.LogWarning("Recap video export failed: " + (ex?.Message ?? "unknown error"), this);
			}
		}

		private void GuardCreditsMusic()
		{
			if (exportView || music == null || !MusicGuardEnabled)
			{
				return;
			}
			float num = Time.unscaledTime - startedAt;
			if (transitionOnly || skipping || !float.IsFinite(startedAt) || num >= 82.5f)
			{
				ReleaseFallbackListener();
			}
			else
			{
				if (Time.unscaledTime < nextMusicGuardAt)
				{
					return;
				}
				nextMusicGuardAt = Time.unscaledTime + 0.25f;
				music.priority = 0;
				EnsureCreditsListener();
				AudioClip clip = music.clip;
				if (!(clip == null) && !music.isPlaying && !(num >= clip.length - 0.5f))
				{
					if (clip.loadState == AudioDataLoadState.Unloaded)
					{
						clip.LoadAudioData();
					}
					if (clip.loadState == AudioDataLoadState.Loaded)
					{
						music.time = Mathf.Max(0f, num);
						music.Play();
					}
				}
			}
		}

		private void EnsureCreditsListener()
		{
			AudioListener[] array = UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
			foreach (AudioListener audioListener in array)
			{
				if (!(audioListener == fallbackListener) && audioListener.enabled)
				{
					ReleaseFallbackListener();
					return;
				}
			}
			if (fallbackListener == null)
			{
				fallbackListener = base.gameObject.AddComponent<AudioListener>();
			}
			fallbackListener.enabled = true;
		}

		private void ReleaseFallbackListener()
		{
			if (fallbackListener != null && fallbackListener.enabled)
			{
				fallbackListener.enabled = false;
			}
		}

		private void BuildPrintBoard(RectTransform card)
		{
			printBoard = Rect(base.transform, "Photo board", new Vector2(0.04f, 0.14f), new Vector2(0.6f, 0.86f));
			printBoard.SetSiblingIndex(card.GetSiblingIndex());
			printBoardGroup = printBoard.gameObject.AddComponent<CanvasGroup>();
			printBoardGroup.blocksRaycasts = false;
			printBoardGroup.interactable = false;
			BuildCorkBoard();
			for (int i = 0; i < 4; i++)
			{
				printViews[i] = BuildPrint(i);
			}
			snapshotFlash = Rect(base.transform, "Snapshot flash", Vector2.zero, Vector2.one).gameObject.AddComponent<Image>();
			snapshotFlash.color = new Color(1f, 1f, 1f, 0f);
			snapshotFlash.raycastTarget = false;
			printAudio = base.gameObject.AddComponent<AudioSource>();
			printAudio.playOnAwake = false;
			printAudio.loop = false;
			printAudio.spatialBlend = 0f;
			printAudio.ignoreListenerPause = true;
			snapClips = new AudioClip[SnapSoundResources.Length];
			for (int j = 0; j < snapClips.Length; j++)
			{
				snapClips[j] = Resources.Load<AudioClip>(SnapSoundResources[j]);
			}
			placeClip = Resources.Load<AudioClip>("Audio/Credits/PhotoPlace") ?? Resources.Load<AudioClip>("Audio/Guide/Drop/DropPaper");
		}

		private void BuildCorkBoard()
		{
			RectTransform rectTransform = Child(printBoard, "Board frame", Vector2.zero, Vector2.one);
			rectTransform.offsetMin = new Vector2(-26f, -26f);
			rectTransform.offsetMax = new Vector2(26f, 26f);
			Image image = rectTransform.gameObject.AddComponent<Image>();
			image.color = new Color32(92, 58, 36, byte.MaxValue);
			image.raycastTarget = false;
			RawImage rawImage = Child(printBoard, "Cork", Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
			rawImage.texture = Resources.Load<Texture2D>("ContractBoard/CorkBoard");
			rawImage.color = ((rawImage.texture != null) ? new Color(0.72f, 0.66f, 0.6f) : ((Color)new Color32(120, 84, 52, byte.MaxValue)));
			rawImage.uvRect = new Rect(0f, 0f, 2.6f, 1.85f);
			rawImage.raycastTarget = false;
		}

		private PrintView BuildPrint(int slot)
		{
			PrintView printView = new PrintView();
			GameObject gameObject = new GameObject("Instant print " + slot, typeof(RectTransform));
			printView.Root = (RectTransform)gameObject.transform;
			printView.Root.SetParent(printBoard, worldPositionStays: false);
			RectTransform root = printView.Root;
			RectTransform root2 = printView.Root;
			Vector2 vector = (printView.Root.pivot = new Vector2(0.5f, 0.5f));
			Vector2 anchorMin = (root2.anchorMax = vector);
			root.anchorMin = anchorMin;
			printView.Root.sizeDelta = PrintSize;
			printView.Group = gameObject.AddComponent<CanvasGroup>();
			printView.Shadow = Child(printView.Root, "Shadow", Vector2.zero, Vector2.one);
			Image image = printView.Shadow.gameObject.AddComponent<Image>();
			image.color = new Color(0f, 0f, 0f, 0.35f);
			image.raycastTarget = false;
			Image image2 = Child(printView.Root, "Paper", Vector2.zero, Vector2.one).gameObject.AddComponent<Image>();
			image2.color = new Color32(246, 243, 235, byte.MaxValue);
			image2.raycastTarget = false;
			RectTransform rectTransform = Child(printView.Root, "Photo window", Vector2.zero, Vector2.one);
			rectTransform.offsetMin = new Vector2(24f, 96f);
			rectTransform.offsetMax = new Vector2(-24f, -24f);
			Image image3 = rectTransform.gameObject.AddComponent<Image>();
			image3.color = new Color32(28, 26, 24, byte.MaxValue);
			image3.raycastTarget = false;
			printView.Photo = Child(rectTransform, "Photo", Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
			printView.Photo.raycastTarget = false;
			printView.Placeholder = Label(rectTransform, "Photo placeholder", 44f, TextAlignmentOptions.Center, new Vector2(0.05f, 0.1f), new Vector2(0.95f, 0.9f));
			printView.Placeholder.text = "Needle in a\nhaystack";
			printView.Placeholder.fontStyle = FontStyles.Bold;
			printView.Develop = Child(rectTransform, "Developing", Vector2.zero, Vector2.one).gameObject.AddComponent<Image>();
			printView.Develop.color = new Color(0.93f, 0.92f, 0.88f, 0f);
			printView.Develop.raycastTarget = false;
			gameObject.SetActive(value: false);
			return printView;
		}

		private static RectTransform Child(RectTransform parent, string name, Vector2 min, Vector2 max)
		{
			RectTransform obj = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
			obj.SetParent(parent, worldPositionStays: false);
			obj.anchorMin = min;
			obj.anchorMax = max;
			Vector2 offsetMin = (obj.offsetMax = Vector2.zero);
			obj.offsetMin = offsetMin;
			return obj;
		}

		internal static void PrintRestingPose(int card, out Vector2 offset, out float angle)
		{
			float num = ((card % 2 == 0) ? 1f : (-1f));
			angle = num * (2.2f + (float)(card * 53 % 7) * 0.55f);
			offset = new Vector2((float)(card * 71 % 9 - 4) * 16f - num * 18f, (float)(card * 29 % 7 - 3) * 12f);
		}

		private void RenderPrints(float elapsed, int current, float cardDuration)
		{
			printMotion = 0f;
			float num = Smooth01((elapsed - 6.25f) / 0.5f) * Smooth01((77.35f - elapsed) / 0.8f);
			printBoardGroup.alpha = num * skipOpacity;
			float num2 = 0f;
			for (int i = 0; i < 4; i++)
			{
				printViews[i].Root.gameObject.SetActive(value: false);
			}
			if (current < 0 || cards == null || num <= 0f)
			{
				snapshotFlash.color = new Color(1f, 1f, 1f, 0f);
				return;
			}
			for (int j = Mathf.Max(0, current - 3); j <= current; j++)
			{
				float num3 = 6.25f + (float)j * cardDuration;
				float num4 = elapsed - num3;
				PrintView printView = printViews[j % 4];
				printView.Root.gameObject.SetActive(value: true);
				printView.Root.SetAsLastSibling();
				Texture2D texture2D = ((recapPhotos != null && j < recapPhotos.Length) ? recapPhotos[j] : null);
				if (printView.Photo.texture != texture2D)
				{
					printView.Photo.texture = texture2D;
				}
				printView.Photo.gameObject.SetActive(texture2D != null);
				printView.Placeholder.gameObject.SetActive(texture2D == null);
				if (texture2D != null)
				{
					CropPrintPhoto(printView.Photo, texture2D);
				}
				PrintRestingPose(j, out var offset, out var angle);
				float num5 = Mathf.Clamp01((num4 - 0.12f) / 0.75f);
				float t = EaseOutBack(num5);
				float num6 = ((j % 2 == 0) ? 1f : (-1f));
				printView.Root.anchoredPosition = Vector2.LerpUnclamped(offset + new Vector2(num6 * 70f, -150f), offset, t);
				printView.Root.localEulerAngles = new Vector3(0f, 0f, Mathf.LerpUnclamped(angle + num6 * 11f, angle, t));
				printView.Root.localScale = Vector3.one * Mathf.LerpUnclamped(1.32f, 1f, t);
				float t2 = 1f - Smooth01(num5);
				printView.Shadow.anchoredPosition = Vector2.Lerp(new Vector2(9f, -11f), new Vector2(30f, -40f), t2);
				float num7 = 1f - Smooth01((num4 - 0.3f) / 1.8f);
				Color color = printView.Develop.color;
				color.a = num7;
				printView.Develop.color = color;
				float num8 = Mathf.Clamp01((num4 - 0.12f) * 6f);
				float num9 = ((j <= current - 3) ? (1f - Smooth01((elapsed - (6.25f + (float)(j + 4 - 1) * cardDuration)) / 0.6f)) : 1f);
				printView.Group.alpha = num8 * num9;
				printMotion += num5 + num7 * 3f + num9 * 7f + num8 * 11f;
				if (j == current && num4 >= 0f && num4 < 0.35f)
				{
					num2 = 0.7f * (1f - Smooth01(num4 / 0.35f));
				}
			}
			snapshotFlash.color = new Color(1f, 1f, 1f, num2 * skipOpacity);
			printMotion += num2 * 13f;
			PlayPrintSounds(elapsed, current, cardDuration);
		}

		private void PlayPrintSounds(float elapsed, int current, float cardDuration)
		{
			if (exportView || skipping || printAudio == null)
			{
				return;
			}
			float num = elapsed - (6.25f + (float)current * cardDuration);
			if (current != lastSnapCard && num >= 0f && num < 0.5f)
			{
				lastSnapCard = current;
				AudioClip audioClip = ((snapClips != null && snapClips.Length != 0) ? snapClips[current % snapClips.Length] : null);
				if (audioClip != null)
				{
					printAudio.PlayOneShot(global::RecoveryAudio.Resolve(audioClip), creditsVolume);
				}
			}
			float num2 = 0.72f;
			if (current != lastPlaceCard && num >= num2 && num < num2 + 0.5f)
			{
				lastPlaceCard = current;
				if (placeClip != null)
				{
					printAudio.PlayOneShot(global::RecoveryAudio.Resolve(placeClip), creditsVolume);
				}
			}
		}

		private void ResetPrints()
		{
			lastSnapCard = (lastPlaceCard = -1);
			printMotion = 0f;
			PrintView[] array = printViews;
			foreach (PrintView printView in array)
			{
				if (printView != null)
				{
					printView.Photo.texture = null;
					printView.Root.gameObject.SetActive(value: false);
				}
			}
		}

		private static void CropPrintPhoto(RawImage image, Texture photo)
		{
			Rect rect = image.rectTransform.rect;
			float num = ((rect.height > 0f) ? (rect.width / rect.height) : 1.45f);
			float num2 = (float)photo.width / (float)photo.height;
			Vector2 vector = ((num < num2) ? new Vector2(num / num2, 1f) : new Vector2(1f, num2 / num));
			image.uvRect = new Rect((Vector2.one - vector) * 0.5f, vector);
		}

		private static float EaseOutBack(float t)
		{
			t = Mathf.Clamp01(t) - 1f;
			return 1f + t * t * (2.25f * t + 1.25f);
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void PrepareVideoTempFolder()
		{
			Application.quitting -= RecapVideoRender.DisposeAll;
			Application.quitting += RecapVideoRender.DisposeAll;
			string folder = VideoTempFolder;
			ThreadPool.QueueUserWorkItem((object _) =>
			{
				DeleteStaleVideoRenders(folder);
			});
		}

		internal static int DeleteStaleVideoRenders(string folder)
		{
			int num = 0;
			try
			{
				if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
				{
					return 0;
				}
				string[] files = Directory.GetFiles(folder, "*.avi.tmp");
				foreach (string path in files)
				{
					try
					{
						File.Delete(path);
						num++;
					}
					catch (IOException)
					{
					}
					catch (UnauthorizedAccessException)
					{
					}
				}
			}
			catch (Exception ex3)
			{
				UnityEngine.Debug.LogWarning("Could not remove old recap video renders: " + ex3.Message);
			}
			return num;
		}

		private void ScheduleVideoPrerender()
		{
			DiscardVideoRender();
			videoPhotosResolved = false;
			if (Application.isPlaying && VideoPrerenderEnabled && !exportView && !transitionOnly)
			{
				videoPrerenderAt = Time.unscaledTime + 1.5f;
			}
		}

		private void DiscardVideoRender()
		{
			videoPrerenderAt = float.PositiveInfinity;
			if (videoRender != null)
			{
				RecapVideoRender recapVideoRender = videoRender;
				videoRender = null;
				recapVideoRender.Dispose();
			}
		}

		private RecapVideoRender EnsureVideoRender()
		{
			if (videoRender != null && videoRender.Failed)
			{
				DiscardVideoRender();
			}
			videoPrerenderAt = float.PositiveInfinity;
			return videoRender ?? (videoRender = new RecapVideoRender(this));
		}

		private void PumpVideoRender()
		{
			if (exportView)
			{
				return;
			}
			if (videoRender == null)
			{
				if (Time.unscaledTime < videoPrerenderAt)
				{
					return;
				}
				videoPrerenderAt = float.PositiveInfinity;
				try
				{
					videoRender = new RecapVideoRender(this);
				}
				catch (Exception ex)
				{
					UnityEngine.Debug.LogWarning("Recap video pre-render could not start: " + ex.Message, this);
					return;
				}
			}
			float num = Time.unscaledTime - startedAt;
			bool flag = openedFromSaveMenu || (num >= 6.25f && (!SessionRecapCapture.IsBusy || num >= 12.25f));
			if (flag && !videoPhotosResolved)
			{
				videoPhotosResolved = true;
				if (!openedFromSaveMenu)
				{
					ResolveRemainingRecapPhotos();
				}
			}
			RecapVideoRender.Pace pace = (exportBusy ? RecapVideoRender.Pace.Export : ((num >= 83f) ? RecapVideoRender.Pace.EndScreen : RecapVideoRender.Pace.Background));
			videoRender.Pump(pace, flag);
		}

		private void ResolveRemainingRecapPhotos()
		{
			if (cards == null || recapPhotos == null)
			{
				return;
			}
			for (int i = 0; i < cards.Count && i < recapPhotos.Length; i++)
			{
				if (!(recapPhotos[i] != null))
				{
					recapPhotos[i] = SessionRecapCapture.SelectCardPhoto(cards[i], usedPhotoIds, out var photoId);
					if (recapPhotos[i] != null)
					{
						usedPhotoIds.Add(photoId);
					}
				}
			}
		}

		private VideoFrameKey CaptureVideoFrameKey()
		{
			float num = cardGroup.alpha + printMotion * 1000f + printBoardGroup.alpha * 7f;
			return new VideoFrameKey(blackout.color.a, titleGroup.alpha, num, thanksGroup.alpha, (num > 0f) ? currentCard : (-1));
		}

		private void BuildCreditsVolumeSlider()
		{
			ProductionCanvasView productionCanvasView = UnityEngine.Object.FindFirstObjectByType<ProductionCanvasView>(FindObjectsInactive.Include);
			if (!(productionCanvasView == null) && productionCanvasView.TryGetSettingsRow("sound_music", out var row) && !(row.slider == null))
			{
				creditsVolumePanel = Rect(musicMuteButton.transform, "Credits music volume", Vector2.zero, Vector2.one);
				RectTransform rectTransform = creditsVolumePanel;
				Vector2 anchorMin = (creditsVolumePanel.anchorMax = new Vector2(0.5f, 1f));
				rectTransform.anchorMin = anchorMin;
				creditsVolumePanel.pivot = new Vector2(0.5f, 0f);
				creditsVolumePanel.anchoredPosition = Vector2.zero;
				creditsVolumePanel.sizeDelta = new Vector2(60f, 192f);
				creditsVolumePanel.gameObject.AddComponent<ClickSink>();
				creditsVolumeSlider = UnityEngine.Object.Instantiate(row.slider, creditsVolumePanel);
				creditsVolumeSlider.name = "Credits volume slider";
				creditsVolumeSlider.onValueChanged = new Slider.SliderEvent();
				creditsVolumeSlider.minValue = 0f;
				creditsVolumeSlider.maxValue = 1f;
				creditsVolumeSlider.wholeNumbers = false;
				creditsVolumeSlider.interactable = true;
				creditsVolumeSlider.navigation = new Navigation
				{
					mode = Navigation.Mode.None
				};
				RectTransform obj = (RectTransform)creditsVolumeSlider.transform;
				Vector2 vector2 = (obj.pivot = new Vector2(0.5f, 0.5f));
				anchorMin = (obj.anchorMax = vector2);
				obj.anchorMin = anchorMin;
				obj.anchoredPosition = Vector2.zero;
				obj.sizeDelta = new Vector2(164f, 40f);
				obj.localRotation = Quaternion.identity;
				creditsVolumeSlider.SetDirection(Slider.Direction.BottomToTop, includeRectLayouts: true);
				creditsVolumeSlider.handleRect.anchorMin = new Vector2(0.5f, 0f);
				creditsVolumeSlider.handleRect.anchorMax = new Vector2(0.5f, 0f);
				creditsVolumeSlider.handleRect.sizeDelta = new Vector2(26f, 18f);
				creditsVolumeSlider.SetValueWithoutNotify(creditsVolume);
				creditsVolumeSlider.onValueChanged.AddListener(SetCreditsVolume);
				creditsVolumeSlider.gameObject.SetActive(value: true);
				creditsVolumePanel.gameObject.SetActive(value: false);
			}
		}

		private void SetCreditsVolume(float value)
		{
			creditsVolume = Mathf.Clamp01(value);
			if (creditsVolume > 0f)
			{
				lastAudibleCreditsVolume = creditsVolume;
			}
			musicMuted = creditsVolume <= 0f;
			if (music != null)
			{
				music.volume = Mathf.Clamp01(creditsVolume);
			}
			if (creditsVolumeSlider != null)
			{
				creditsVolumeSlider.SetValueWithoutNotify(creditsVolume);
			}
			if (musicMuteLabel != null)
			{
				musicMuteLabel.text = GameLocalization.Text(musicMuted ? "Unmute music" : "Mute music");
			}
			if (musicMuteIcon != null)
			{
				musicMuteIcon.sprite = (musicMuted ? mutedSpeakerIcon : speakerIcon);
			}
		}

		private void UpdateCreditsVolumeHover()
		{
			if (creditsVolumePanel == null)
			{
				return;
			}
			Mouse current = Mouse.current;
			if (!musicMuteButton.gameObject.activeInHierarchy || exportView || transitionOnly || current == null)
			{
				draggingCreditsVolume = false;
				creditsVolumePanel.gameObject.SetActive(value: false);
				return;
			}
			Canvas componentInParent = GetComponentInParent<Canvas>();
			Camera camera = ((componentInParent != null && componentInParent.renderMode != RenderMode.ScreenSpaceOverlay) ? componentInParent.worldCamera : null);
			Vector2 vector = current.position.ReadValue();
			bool flag = RectTransformUtility.RectangleContainsScreenPoint((RectTransform)musicMuteButton.transform, vector, camera);
			bool flag2 = creditsVolumePanel.gameObject.activeSelf && RectTransformUtility.RectangleContainsScreenPoint(creditsVolumePanel, vector, camera);
			if (flag2 && current.leftButton.wasPressedThisFrame && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)creditsVolumeSlider.transform, vector, camera))
			{
				draggingCreditsVolume = true;
			}
			if (!current.leftButton.isPressed)
			{
				draggingCreditsVolume = false;
			}
			if (draggingCreditsVolume)
			{
				SetCreditsVolumeFromPointer(vector, camera);
			}
			creditsVolumePanel.gameObject.SetActive((flag | flag2) || draggingCreditsVolume);
		}

		private void SetCreditsVolumeFromPointer(Vector2 point, Camera camera)
		{
			if (!(creditsVolumeSlider == null) && !(creditsVolumeSlider.handleRect == null))
			{
				RectTransform rectTransform = creditsVolumeSlider.handleRect.parent as RectTransform;
				if (!(rectTransform == null) && !(rectTransform.rect.height <= 0f) && RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, point, camera, out var localPoint))
				{
					SetCreditsVolume(Mathf.InverseLerp(rectTransform.rect.yMin, rectTransform.rect.yMax, localPoint.y));
				}
			}
		}

		internal static void BeginNetworkSession()
		{
			sessionEnded = false;
		}

		internal static void EndNetworkSession(bool preserveCompletedArena = false)
		{
			sessionEnded = true;
			if (!preserveCompletedArena || !(instance != null) || !instance.closingArenaRecap || !(Time.unscaledTime - instance.startedAt >= 83f))
			{
				ForceHide();
			}
		}

		public static void Show(string finderName, string payload)
		{
			if (!sessionEnded)
			{
				EnsureInstance();
				instance.Begin(finderName, payload, arenaWinner: false);
			}
		}

		public static void ShowSynchronized(string finderName, string payload, float elapsed, bool fromBlack = false)
		{
			if (!sessionEnded)
			{
				Show(finderName, payload);
				instance.enteredFromBlack = fromBlack;
				float num = Mathf.Clamp(elapsed, 0f, 83f);
				instance.startedAt -= num;
				if (instance.music != null && instance.music.clip != null && num < instance.music.clip.length)
				{
					instance.music.time = num;
				}
				instance.RenderAt(num);
			}
		}

		public static IEnumerator PlayClosingRecap(string winnerDisplayName, string payload)
		{
			if (!sessionEnded)
			{
				EnsureInstance();
				NeedleVictoryCinematic player = instance;
				player.Begin(winnerDisplayName, payload, arenaWinner: true);
				int generation = player.playbackGeneration;
				while (player != null && player.isActiveAndEnabled && generation == player.playbackGeneration && Time.unscaledTime - player.startedAt < 83f)
				{
					yield return null;
				}
				if (player != null && generation == player.playbackGeneration)
				{
					player.RenderAt(83f);
				}
			}
		}

		public static void BeginFinalArenaTransition(string finderName = "", string payload = "")
		{
			if (!sessionEnded)
			{
				EndingArrivalGuard.Arm(finderName, payload);
				EnsureInstance();
				instance.BeginTransitionOnly();
			}
		}

		internal static string EncodeCredits(IReadOnlyList<string> lines)
		{
			if (lines != null)
			{
				return string.Join('\u001e'.ToString(), lines);
			}
			return string.Empty;
		}

		internal static int CountCredits(string payload)
		{
			return SessionRecapPayload.Decode(payload).Count;
		}

		internal static float GetCreditsDuration(int lineCount)
		{
			return 70.5f;
		}

		internal static float GetTotalDuration(int lineCount)
		{
			return 83f;
		}

		public static void ForceHide()
		{
			if (!(instance == null))
			{
				instance.playbackGeneration++;
				instance.startedAt = float.NegativeInfinity;
				instance.awaitingSceneChange = false;
				instance.transitionOnly = false;
				instance.continuePending = false;
				if (instance.music != null)
				{
					instance.music.Stop();
				}
				instance.EndCreditsAudioIsolation();
				instance.gameObject.SetActive(value: false);
			}
		}

		private static void EnsureInstance()
		{
			if (!(instance != null))
			{
				instance = UnityEngine.Object.FindFirstObjectByType<NeedleVictoryCinematic>(FindObjectsInactive.Include);
				if (!(instance != null))
				{
					GameObject obj = new GameObject("Session Recap Cinematic");
					UnityEngine.Object.DontDestroyOnLoad(obj);
					instance = obj.AddComponent<NeedleVictoryCinematic>();
					instance.Build();
				}
			}
		}

		private void Awake()
		{
			if (creatingExportView)
			{
				exportView = true;
				return;
			}
			if (instance != null && instance != this)
			{
				UnityEngine.Object.Destroy(base.gameObject);
				return;
			}
			instance = this;
			SceneManager.sceneLoaded += HandleSceneLoaded;
		}

		private void OnDestroy()
		{
			if (!exportView)
			{
				EndCreditsAudioIsolation();
				ReleaseArchivedPhotos();
				SceneManager.sceneLoaded -= HandleSceneLoaded;
				if (instance == this)
				{
					instance = null;
				}
			}
		}

		private void OnDisable()
		{
			if (music != null)
			{
				music.Stop();
			}
			EndCreditsAudioIsolation();
			ReleaseFallbackListener();
			DiscardVideoRender();
			exportBusy = false;
		}

		private void Build()
		{
			if (!(blackout != null))
			{
				Canvas canvas = base.gameObject.GetComponent<Canvas>();
				if (canvas == null)
				{
					canvas = base.gameObject.AddComponent<Canvas>();
				}
				canvas.renderMode = RenderMode.ScreenSpaceOverlay;
				canvas.sortingOrder = 32761;
				CanvasScaler canvasScaler = base.gameObject.AddComponent<CanvasScaler>();
				canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
				canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
				canvasScaler.matchWidthOrHeight = 0.5f;
				base.gameObject.AddComponent<GraphicRaycaster>();
				blackout = base.gameObject.AddComponent<Image>();
				blackout.color = Color.black;
				blackout.raycastTarget = true;
				ProductionCanvasView productionCanvasView = UnityEngine.Object.FindFirstObjectByType<ProductionCanvasView>(FindObjectsInactive.Include);
				menuFont = ((productionCanvasView != null) ? productionCanvasView.MainMenuFont : TMP_Settings.defaultFontAsset);
				title = Label(base.transform, "Found Copy", 58f, TextAlignmentOptions.Center, new Vector2(0.08f, 0.32f), new Vector2(0.92f, 0.68f));
				title.fontStyle = FontStyles.Bold;
				title.enableAutoSizing = true;
				title.fontSizeMin = 32f;
				title.fontSizeMax = 58f;
				titleGroup = title.gameObject.AddComponent<CanvasGroup>();
				RectTransform rectTransform = Rect(base.transform, "Session Card", Vector2.zero, Vector2.one);
				cardGroup = rectTransform.gameObject.AddComponent<CanvasGroup>();
				RectTransform rectTransform2 = Rect(rectTransform, "Photograph Crop", new Vector2(0.065f, 0.24f), new Vector2(0.585f, 0.76f));
				rectTransform2.gameObject.AddComponent<RectMask2D>();
				photograph = Rect(rectTransform2, "Session Photograph", Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
				photograph.raycastTarget = false;
				photoPlaceholder = Label(rectTransform2, "Branded Card", 58f, TextAlignmentOptions.Center, new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.92f));
				photoPlaceholder.text = "Needle in a\nhaystack";
				photoPlaceholder.fontStyle = FontStyles.Bold;
				fact = Label(rectTransform, "Recap Fact", 48f, TextAlignmentOptions.MidlineLeft, new Vector2(0.64f, 0.31f), new Vector2(0.935f, 0.72f));
				fact.fontStyle = FontStyles.Bold;
				fact.enableAutoSizing = true;
				fact.fontSizeMin = 30f;
				fact.fontSizeMax = 48f;
				rectTransform2.gameObject.SetActive(value: false);
				BuildPrintBoard(rectTransform);
				thanks = Label(base.transform, "Thanks Copy", 52f, TextAlignmentOptions.Center, new Vector2(0.08f, 0.35f), new Vector2(0.92f, 0.65f));
				thanks.text = GameLocalization.Text("CAMPAIGN COMPLETE");
				thanks.fontStyle = FontStyles.Bold;
				thanksGroup = thanks.gameObject.AddComponent<CanvasGroup>();
				Sprite sprite = global::RecoveryArt.LoadSprite("NeedleInAHaystack/UI/LibraryLogo");
				if (sprite != null)
				{
					thanks.alpha = 0f;
					Image component = new GameObject("Needle in a Haystack logo", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
					component.rectTransform.SetParent(thanks.rectTransform, worldPositionStays: false);
					component.rectTransform.anchorMin = Vector2.zero;
					component.rectTransform.anchorMax = Vector2.one;
					RectTransform rectTransform3 = component.rectTransform;
					Vector2 offsetMin = (component.rectTransform.offsetMax = Vector2.zero);
					rectTransform3.offsetMin = offsetMin;
					component.sprite = sprite;
					component.preserveAspect = true;
					component.raycastTarget = false;
				}
				music = base.gameObject.AddComponent<AudioSource>();
				music.playOnAwake = false;
				music.loop = false;
				music.spatialBlend = 0f;
				music.ignoreListenerPause = true;
				music.priority = 0;
				if (!exportView)
				{
					BuildExportControls();
					BuildMusicControl();
					BuildSkipControl();
				}
				base.gameObject.SetActive(value: false);
			}
		}

		private void Begin(string name, string payload, bool arenaWinner)
		{
			closingArenaRecap = arenaWinner;
			autoContinueStarted = (autoContinueFailed = false);
			enteredFromBlack = false;
			skipping = false;
			skipOpacity = 1f;
			Build();
			DiscardVideoRender();
			ReleaseArchivedPhotos();
			thanks.text = GameLocalization.Text("CAMPAIGN COMPLETE");
			openedFromSaveMenu = false;
			recapArchiveKey = SessionRecapArchive.CurrentHostKey();
			SetExportCaption("Export video");
			thanks.rectTransform.anchorMin = new Vector2(0.08f, 0.35f);
			thanks.rectTransform.anchorMax = new Vector2(0.92f, 0.65f);
			string text = (string.IsNullOrWhiteSpace(name) ? "Someone" : name.Trim());
			title.text = ((CompetitiveRace.Active != null) ? GameLocalization.Format("{0} won the needle race!", text) : ((!arenaWinner) ? (string.IsNullOrWhiteSpace(name) ? GameLocalization.Text("Search complete") : (text + " found the " + SearchPileModes.Objective(NeedleStackRules.ObjectiveMode) + ".")) : (string.IsNullOrWhiteSpace(name) ? "Nobody leaves with the needle" : (text + " leaves with the needle."))));
			cards = PrepareCards(payload);
			usedPhotoIds.Clear();
			currentCard = -1;
			ResetPrints();
			SessionRecapCapture.StagePortraits(cards);
			recapPhotos = new Texture2D[cards.Count];
			for (int i = 0; i < cards.Count; i++)
			{
				recapPhotos[i] = SessionRecapCapture.SelectCardPhoto(cards[i], usedPhotoIds, out var photoId);
				if (recapPhotos[i] != null)
				{
					usedPhotoIds.Add(photoId);
				}
			}
			SessionRecapArchive.Save(recapArchiveKey, title.text, thanks.text, photoPlaceholder.text, cards, recapPhotos);
			exportFinished = false;
			exportBusy = false;
			if (exportControls != null)
			{
				exportControls.SetActive(value: false);
			}
			transitionOnly = false;
			SessionRecapCapture.StopRunCapture();
			music.Stop();
			music.clip = global::RecoveryAudio.Resolve(Resources.Load<AudioClip>("Audio/Music/Mud and Mayhem2"));
			musicMuted = false;
			SetMusicMuted(muted: false);
			BeginCreditsAudioIsolation();
			StartClock();
			if (music.clip != null)
			{
				music.Play();
			}
			else
			{
				UnityEngine.Debug.LogWarning("Session recap music is missing: Audio/Music/Mud and Mayhem2", this);
			}
			RenderAt(0f);
			ScheduleVideoPrerender();
		}

		internal static List<SessionRecapCard> PrepareCards(string payload)
		{
			List<SessionRecapCard> list = SessionRecapPayload.Decode(payload);
			list.RemoveAll((SessionRecapCard card) => string.IsNullOrWhiteSpace(card.Text));
			if (list.Count > 8)
			{
				list.RemoveRange(8, list.Count - 8);
			}
			string[] array = new string[9] { "So I dropped this piece of hay in a pile of needles the other day...", "\"It was really tempting putting no needle in there\" -Dev", "So has anyone stopped to ask why we're doing this?", "You could've just bought a needle, but okay.", "There were other games. You picked the hay one.", "So... was that worth it?", "If anyone asks what you did today, just say you were busy.", "Cool. Now we need some thread.", "Anyway, who's up for another one?" };
			int num = 0;
			string text = payload ?? string.Empty;
			foreach (char c in text)
			{
				num = (num + c) % array.Length;
			}
			int num3 = 0;
			while (list.Count < 6)
			{
				list.Add(new SessionRecapCard(SessionRecapMomentKind.Gameplay, array[(num + num3) % array.Length]));
				num3++;
			}
			return list;
		}

		private void BeginTransitionOnly()
		{
			Build();
			DiscardVideoRender();
			music.Stop();
			transitionOnly = true;
			StartClock();
			RenderAt(0f);
		}

		private void StartClock()
		{
			playbackGeneration++;
			startedAt = Time.unscaledTime;
			sceneHandleAtBegin = SceneManager.GetActiveScene().handle;
			awaitingSceneChange = true;
			base.gameObject.SetActive(value: true);
			base.transform.SetAsLastSibling();
		}

		private void Update()
		{
			MaintainCreditsAudioIsolation();
			GuardCreditsMusic();
			if (float.IsFinite(startedAt))
			{
				RenderAt(Time.unscaledTime - startedAt);
			}
			if (!exportView && !transitionOnly && float.IsFinite(startedAt) && Time.unscaledTime - startedAt >= 83f)
			{
				ShowExportControls();
			}
		}

		private void BeginCreditsAudioIsolation()
		{
			if (!exportView && !creditsAudioIsolationActive)
			{
				listenerWasPausedBeforeCredits = AudioListener.pause;
				AudioListener.pause = true;
				listenerVolumeBeforeCredits = AudioListener.volume;
				AudioListener.volume = 1f;
				creditsAudioIsolationActive = true;
				MaintainCreditsAudioIsolation();
			}
		}

		private void MaintainCreditsAudioIsolation()
		{
			if (!creditsAudioIsolationActive)
			{
				return;
			}
			AudioSource[] array = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			foreach (AudioSource audioSource in array)
			{
				if (!(audioSource == null) && !(audioSource == music) && !(audioSource == printAudio))
				{
					if (MusicGuardEnabled && !audioSource.loop)
					{
						audioSource.Stop();
					}
					else if (audioSource.ignoreListenerPause && audioSource.isPlaying)
					{
						audioSource.Pause();
					}
				}
			}
		}

		private void EndCreditsAudioIsolation()
		{
			if (creditsAudioIsolationActive)
			{
				AudioListener.pause = listenerWasPausedBeforeCredits;
				AudioListener.volume = listenerVolumeBeforeCredits;
				creditsAudioIsolationActive = false;
			}
		}

		private void RenderAt(float elapsed)
		{
			blackout.color = new Color(0f, 0f, 0f, enteredFromBlack ? 1f : Smooth01(elapsed / 0.65f));
			CanvasGroup canvasGroup = titleGroup;
			CanvasGroup canvasGroup2 = cardGroup;
			float num = (thanksGroup.alpha = 0f);
			float alpha = (canvasGroup2.alpha = num);
			canvasGroup.alpha = alpha;
			if (musicMuteButton != null)
			{
				musicMuteButton.gameObject.SetActive(!transitionOnly && elapsed < 83f);
			}
			if (skipGroup != null)
			{
				bool flag = !transitionOnly && !exportView && elapsed >= 5f && elapsed < 83f && !skipping;
				bool num4 = flag && !skipGroup.gameObject.activeSelf;
				skipGroup.gameObject.SetActive(flag);
				if (num4)
				{
					skipButton.Select();
				}
				skipGroup.alpha = Smooth01((elapsed - 5f) / 0.65f);
				CanvasGroup canvasGroup3 = skipGroup;
				bool interactable = (skipGroup.blocksRaycasts = flag);
				canvasGroup3.interactable = interactable;
			}
			if (transitionOnly)
			{
				return;
			}
			titleGroup.alpha = Envelope(elapsed, 0.72f, 5.75f, 0.55f);
			if (elapsed >= 6.25f && elapsed < 76.75f && cards != null && cards.Count > 0)
			{
				float num5 = 70.5f / (float)cards.Count;
				int num6 = Mathf.Min(cards.Count - 1, Mathf.FloorToInt((elapsed - 6.25f) / num5));
				float time = elapsed - 6.25f - (float)num6 * num5;
				if (num6 != currentCard)
				{
					currentCard = num6;
					fact.text = cards[num6].Text;
					if (recapPhotos[num6] == null && !exportView)
					{
						recapPhotos[num6] = SessionRecapCapture.SelectCardPhoto(cards[num6], usedPhotoIds, out var photoId);
						if (recapPhotos[num6] != null)
						{
							usedPhotoIds.Add(photoId);
						}
					}
				}
				cardGroup.alpha = Envelope(time, 0f, num5, 0.5f);
			}
			int num7 = ((cards == null || cards.Count == 0 || elapsed < 6.25f) ? (-1) : Mathf.Min(cards.Count - 1, Mathf.FloorToInt((elapsed - 6.25f) / (70.5f / (float)cards.Count))));
			RenderPrints(elapsed, transitionOnly ? (-1) : num7, (cards != null && cards.Count > 0) ? (70.5f / (float)cards.Count) : 1f);
			thanksGroup.alpha = Envelope(elapsed, 77.25f, 83f, 0.65f);
			if (creditsAudioIsolationActive)
			{
				AudioListener.volume = 1f;
			}
			music.volume = Mathf.Clamp01(creditsVolume) * Mathf.Clamp01((83f - elapsed) / 0.75f);
			titleGroup.alpha *= skipOpacity;
			cardGroup.alpha *= skipOpacity;
			thanksGroup.alpha *= skipOpacity;
			music.volume *= skipOpacity;
			if (elapsed >= 83f && music.isPlaying)
			{
				music.Stop();
			}
		}

		private void BuildSkipControl()
		{
			skipButton = ExportAction("Skip", new Vector2(0.025f, 0.04f), new Vector2(0.14f, 0.102f), () =>
			{
				if (!skipping)
				{
					StartCoroutine(SkipRecap());
				}
			}, out var _);
			skipButton.transform.SetParent(base.transform, worldPositionStays: false);
			skipGroup = skipButton.gameObject.AddComponent<CanvasGroup>();
			skipGroup.gameObject.SetActive(value: false);
			skipButton.navigation = new Navigation
			{
				mode = Navigation.Mode.Automatic
			};
		}

		private IEnumerator SkipRecap()
		{
			if (transitionOnly || exportView || Time.unscaledTime - startedAt < 5f)
			{
				yield break;
			}
			skipping = true;
			int generation = playbackGeneration;
			float start = Time.unscaledTime;
			while (Time.unscaledTime - start < 0.65f)
			{
				if (generation != playbackGeneration)
				{
					yield break;
				}
				skipOpacity = 1f - Smooth01((Time.unscaledTime - start) / 0.65f);
				yield return null;
			}
			startedAt = Time.unscaledTime - 83f;
			skipOpacity = 1f;
			RenderAt(83f);
			ShowExportControls();
		}

		private void FramePhotograph()
		{
			Rect rect = photograph.rectTransform.rect;
			float num = ((rect.height > 0f) ? (rect.width / rect.height) : 1.7777778f);
			float num2 = (float)photograph.texture.width / (float)photograph.texture.height;
			Vector2 vector = ((num < num2) ? new Vector2(num / num2, 1f) : new Vector2(1f, num2 / num));
			photograph.uvRect = new Rect((Vector2.one - vector) * 0.5f, vector);
		}

		private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
		{
			if (awaitingSceneChange && !(scene.handle == sceneHandleAtBegin))
			{
				if (!transitionOnly && Time.unscaledTime - startedAt >= 82.5f)
				{
					awaitingSceneChange = false;
					ShowExportControls();
				}
				else
				{
					ForceHide();
				}
			}
		}

		private static float Envelope(float time, float start, float end, float fade)
		{
			return Smooth01((time - start) / fade) * Smooth01((end - time) / fade);
		}

		private static float Smooth01(float value)
		{
			value = Mathf.Clamp01(value);
			return value * value * (3f - 2f * value);
		}

		private static RectTransform Rect(Transform parent, string name, Vector2 min, Vector2 max)
		{
			GameObject obj = new GameObject(name, typeof(RectTransform));
			obj.transform.SetParent(parent, worldPositionStays: false);
			RectTransform obj2 = (RectTransform)obj.transform;
			obj2.anchorMin = min;
			obj2.anchorMax = max;
			Vector2 offsetMin = (obj2.offsetMax = Vector2.zero);
			obj2.offsetMin = offsetMin;
			return obj2;
		}

		private TMP_Text Label(Transform parent, string name, float size, TextAlignmentOptions alignment, Vector2 min, Vector2 max)
		{
			TMP_Text tMP_Text = Rect(parent, name, min, max).gameObject.AddComponent<TextMeshProUGUI>();
			if (menuFont != null)
			{
				tMP_Text.font = menuFont;
			}
			tMP_Text.fontSize = size;
			tMP_Text.alignment = alignment;
			tMP_Text.color = Color.white;
			tMP_Text.textWrappingMode = TextWrappingModes.Normal;
			tMP_Text.raycastTarget = false;
			tMP_Text.richText = false;
			GameLocalization.Attach(tMP_Text);
			return tMP_Text;
		}
	}
}
