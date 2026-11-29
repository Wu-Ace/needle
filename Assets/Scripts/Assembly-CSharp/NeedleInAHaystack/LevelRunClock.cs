using System;

namespace NeedleInAHaystack
{
	public sealed class LevelRunClock
	{
		private double runningElapsedOffsetSeconds;

		public LevelTimerPhase Phase { get; private set; }

		public double StartedAt { get; private set; }

		public double CompletionSeconds { get; private set; }

		public void Start(double timestamp)
		{
			ValidateTimestamp(timestamp);
			StartedAt = timestamp;
			CompletionSeconds = 0.0;
			runningElapsedOffsetSeconds = 0.0;
			Phase = LevelTimerPhase.Running;
		}

		public void RestoreRunning(double timestamp, double elapsedSeconds)
		{
			ValidateTimestamp(timestamp);
			ValidateTimestamp(elapsedSeconds);
			StartedAt = timestamp;
			CompletionSeconds = 0.0;
			runningElapsedOffsetSeconds = elapsedSeconds;
			Phase = LevelTimerPhase.Running;
		}

		public bool TryComplete(double timestamp)
		{
			ValidateTimestamp(timestamp);
			if (Phase != LevelTimerPhase.Running)
			{
				return false;
			}
			CompletionSeconds = runningElapsedOffsetSeconds + Math.Max(0.0, timestamp - StartedAt);
			runningElapsedOffsetSeconds = 0.0;
			Phase = LevelTimerPhase.Completed;
			return true;
		}

		public void RestoreCompleted(double completionSeconds)
		{
			ValidateTimestamp(completionSeconds);
			StartedAt = 0.0;
			CompletionSeconds = completionSeconds;
			runningElapsedOffsetSeconds = 0.0;
			Phase = LevelTimerPhase.Completed;
		}

		public double GetElapsed(double timestamp)
		{
			ValidateTimestamp(timestamp);
			return Phase switch
			{
				LevelTimerPhase.Running => runningElapsedOffsetSeconds + Math.Max(0.0, timestamp - StartedAt), 
				LevelTimerPhase.Completed => CompletionSeconds, 
				_ => 0.0, 
			};
		}

		public void Clear()
		{
			Phase = LevelTimerPhase.Waiting;
			StartedAt = 0.0;
			CompletionSeconds = 0.0;
			runningElapsedOffsetSeconds = 0.0;
		}

		private static void ValidateTimestamp(double timestamp)
		{
			if (double.IsNaN(timestamp) || double.IsInfinity(timestamp) || timestamp < 0.0)
			{
				throw new ArgumentOutOfRangeException("timestamp");
			}
		}
	}
}
