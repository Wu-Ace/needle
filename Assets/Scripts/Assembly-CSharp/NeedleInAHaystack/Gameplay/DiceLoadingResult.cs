using System;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class DiceLoadingResult
	{
		public float CenterOfMassFraction;

		public int Throws;

		public int Scored;

		public int Void;

		public readonly int[] FaceCounts = new int[7];

		public double WinShare
		{
			get
			{
				if (Scored <= 0)
				{
					return 0.0;
				}
				return (double)(FaceCounts[4] + FaceCounts[5] + FaceCounts[6]) / (double)Scored;
			}
		}

		public double WinShareMargin
		{
			get
			{
				if (Scored <= 0)
				{
					return 1.0;
				}
				return 1.96 * Math.Sqrt(WinShare * (1.0 - WinShare) / (double)Scored);
			}
		}

		public double ExpectedValuePercent => DicePolicy.ExpectedValuePercent(new double[6]
		{
			FaceCounts[1],
			FaceCounts[2],
			FaceCounts[3],
			FaceCounts[4],
			FaceCounts[5],
			FaceCounts[6]
		});

		public override string ToString()
		{
			return $"fraction {CenterOfMassFraction:0.###}: wins {WinShare:P1} (+/-{WinShareMargin:P1}), EV {ExpectedValuePercent:+0.00;-0.00}% of the stake, " + $"{Scored}/{Throws} scored ({Void} void) | 1:{FaceCounts[1]} 2:{FaceCounts[2]} 3:{FaceCounts[3]} " + $"4:{FaceCounts[4]} 5:{FaceCounts[5]} 6:{FaceCounts[6]}";
		}
	}
}
