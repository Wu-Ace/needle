using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace MetaVoiceChat.Input.Mic
{
	public class VcMic : IDisposable
	{
		private readonly MonoBehaviour coroutineProvider;

		private readonly int samplesPerFrame;

		private int nextFrameIndex;

		private Coroutine recordCoroutine;

		public bool IsRecording { get; private set; }

		public AudioClip AudioClip { get; private set; }

		public string[] Devices => Microphone.devices;

		public string SelectedDevice { get; private set; }

		public string ActiveDevice { get; private set; }

		private int NextFrameIndex => nextFrameIndex++;

		public event Action<int, float[]> OnFrameReady;

		public event Action<string> OnActiveDeviceChanged;

		public VcMic(MonoBehaviour coroutineProvider, int samplesPerFrame)
		{
			this.coroutineProvider = coroutineProvider;
			this.samplesPerFrame = samplesPerFrame;
		}

		public void SetSelectedDevice(string device)
		{
			if (!(device == SelectedDevice))
			{
				SelectedDevice = device;
				if (IsRecording)
				{
					StartRecording();
				}
			}
		}

		public bool StartRecording()
		{
			StopRecording();
			if (Devices.Length == 0)
			{
				Debug.LogWarning("No microphone detected for voice chat!");
				return false;
			}
			if (!Devices.Contains(SelectedDevice))
			{
				ActiveDevice = Devices[0];
			}
			else
			{
				ActiveDevice = SelectedDevice;
			}
			OnActiveDeviceChanged?.Invoke(ActiveDevice);
			AudioClip = Microphone.Start(ActiveDevice, loop: true, 1, 48000);
			if (AudioClip == null)
			{
				Debug.LogWarning("Microphone failed to start recording for voice chat!");
				StopRecording();
				return false;
			}
			if (AudioClip.channels != 1 || samplesPerFrame <= 0 || AudioClip.samples < samplesPerFrame)
			{
				Debug.LogWarning("Voice chat requires a mono microphone with a valid capture buffer.");
				StopRecording();
				return false;
			}
			IsRecording = true;
			recordCoroutine = coroutineProvider.StartCoroutine(CoRecord());
			return IsRecording;
		}

		public void StopRecording()
		{
			if (recordCoroutine != null)
			{
				coroutineProvider.StopCoroutine(recordCoroutine);
				recordCoroutine = null;
			}
			IsRecording = false;
			if (Microphone.IsRecording(ActiveDevice))
			{
				Microphone.End(ActiveDevice);
			}
			UnityEngine.Object.Destroy(AudioClip);
			AudioClip = null;
			if (ActiveDevice != null)
			{
				ActiveDevice = null;
				OnActiveDeviceChanged?.Invoke(ActiveDevice);
			}
		}

		private IEnumerator CoRecord()
		{
			var clip = AudioClip;
			long wraps = 0;
			long readAbsPos = 0;
			int prevPos = 0;
			float[] samples = new float[samplesPerFrame];
			while (clip && clip == AudioClip && Microphone.IsRecording(ActiveDevice))
			{
				int capacity = clip.samples;
				int position = Microphone.GetPosition(ActiveDevice);
				// A disconnected input can temporarily expose a zero-length clip.
				if (capacity < samples.Length || position < 0 || position > capacity) break;
				if (position < prevPos) wraps++;
				prevPos = position;
				long available = wraps * capacity + position;
				while (readAbsPos + samples.Length < available)
				{
					if (!clip.GetData(samples, (int)(readAbsPos % capacity))) break;
					readAbsPos += samples.Length;
					int index = NextFrameIndex;
					OnFrameReady?.Invoke(index, samples);
					if (clip != AudioClip) yield break;
				}
				yield return null;
			}
			if (clip == AudioClip) StopRecording();
		}

		public void Dispose()
		{
			StopRecording();
		}
	}
}
