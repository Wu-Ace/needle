using System;

namespace NeedleInAHaystack
{
	public readonly struct EconomyDisplay : IFormattable
	{
		public const int CreditsPerDollar = 100;

		private readonly decimal value;

		private EconomyDisplay(decimal value)
		{
			this.value = value;
		}

		public static EconomyDisplay Money(long credits)
		{
			return new EconomyDisplay((decimal)credits / 100m);
		}

		public static EconomyDisplay Hay(long pieces)
		{
			return new EconomyDisplay(pieces);
		}

		public static string CompactMoney(long credits)
		{
			decimal num = (decimal)credits / 100m;
			decimal num2 = Math.Abs(num);
			if (num2 >= 1000000000000m)
			{
				return (num / 1000000000000m).ToString("0.##", GameLocalization.Culture) + "T";
			}
			if (num2 >= 1000000000m)
			{
				return (num / 1000000000m).ToString("0.##", GameLocalization.Culture) + "B";
			}
			if (num2 >= 1000000m)
			{
				return (num / 1000000m).ToString("0.##", GameLocalization.Culture) + "M";
			}
			return Money(credits).ToString();
		}

		public override string ToString()
		{
			return ToString(null, GameLocalization.Culture);
		}

		public string ToString(string format, IFormatProvider provider)
		{
			return value.ToString("#,0.##", provider ?? GameLocalization.Culture);
		}

		public static string MoneyText(string source, params object[] values)
		{
			for (int i = 0; i < values.Length; i++)
			{
				object obj = values[i];
				if (obj is int || obj is long || obj is uint || obj is ulong)
				{
					values[i] = new EconomyDisplay(Convert.ToDecimal(values[i]) / 100m);
				}
			}
			return GameLocalization.Format(source, values);
		}

		public static string HayText(string source, params object[] values)
		{
			for (int i = 0; i < Math.Min(2, values.Length); i++)
			{
				object obj = values[i];
				if (obj is int || obj is long || obj is uint || obj is ulong)
				{
					values[i] = new EconomyDisplay(Convert.ToDecimal(values[i]));
				}
			}
			return GameLocalization.Format(source, values);
		}
	}
}
