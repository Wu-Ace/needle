using System.Text;

namespace NeedleInAHaystack
{
	internal sealed class CampaignSaveJsonShape
	{
		private const int MaximumDepth = 64;

		private static readonly byte[] FormatVersionKey = Encoding.ASCII.GetBytes("formatVersion");

		private static readonly byte[] SlotsKey = Encoding.ASCII.GetBytes("slots");

		private readonly bool[] objectAt = new bool[64];

		private readonly byte[] key = new byte[16];

		private int depth;

		private int keyLength;

		private int byteOrderMark;

		private bool started;

		private bool finished;

		private bool failed;

		private bool inString;

		private bool escaped;

		private bool expectKey;

		private bool readingKey;

		private bool sawFormatVersion;

		private bool sawSlots;

		public bool IsCompleteSave
		{
			get
			{
				if (!failed && finished && sawFormatVersion)
				{
					return sawSlots;
				}
				return false;
			}
		}

		public void Append(byte[] buffer, int offset, int count)
		{
			for (int i = offset; i < offset + count; i++)
			{
				if (failed)
				{
					break;
				}
				Step(buffer[i]);
			}
		}

		private void Step(byte value)
		{
			if (inString)
			{
				if (escaped)
				{
					escaped = false;
					Capture(value);
				}
				else if (value == 92)
				{
					escaped = true;
				}
				else if (value == 34)
				{
					inString = false;
					if (readingKey)
					{
						readingKey = false;
						if (depth == 1)
						{
							sawFormatVersion |= KeyIs(FormatVersionKey);
							sawSlots |= KeyIs(SlotsKey);
						}
					}
				}
				else if (value < 32)
				{
					failed = true;
				}
				else
				{
					Capture(value);
				}
			}
			else
			{
				if (IsWhitespace(value))
				{
					return;
				}
				if (finished)
				{
					failed = true;
					return;
				}
				if (!started)
				{
					if (byteOrderMark < 3 && value == ((byteOrderMark == 0) ? 239 : ((byteOrderMark == 1) ? 187 : 191)))
					{
						byteOrderMark++;
						return;
					}
					if (value != 123 || (byteOrderMark != 0 && byteOrderMark != 3))
					{
						failed = true;
						return;
					}
					started = true;
					Push(isObject: true);
					return;
				}
				bool flag = depth > 0 && objectAt[depth - 1];
				switch (value)
				{
				case 91:
				case 123:
					if (expectKey)
					{
						failed = true;
					}
					else
					{
						Push(value == 123);
					}
					break;
				case 93:
				case 125:
					if (depth == 0 || objectAt[depth - 1] != (value == 125))
					{
						failed = true;
						break;
					}
					depth--;
					expectKey = false;
					if (depth == 0)
					{
						finished = true;
					}
					break;
				case 58:
					if (!flag)
					{
						failed = true;
					}
					expectKey = false;
					break;
				case 44:
					expectKey = flag;
					break;
				case 34:
					inString = true;
					if (flag && expectKey)
					{
						readingKey = true;
						keyLength = 0;
						expectKey = false;
					}
					break;
				default:
					if (expectKey || !IsScalar(value))
					{
						failed = true;
					}
					break;
				}
			}
		}

		private void Push(bool isObject)
		{
			if (depth >= 64)
			{
				failed = true;
				return;
			}
			objectAt[depth++] = isObject;
			expectKey = isObject;
		}

		private void Capture(byte value)
		{
			if (readingKey)
			{
				if (keyLength < key.Length)
				{
					key[keyLength] = value;
				}
				keyLength++;
			}
		}

		private bool KeyIs(byte[] expected)
		{
			if (keyLength != expected.Length)
			{
				return false;
			}
			for (int i = 0; i < expected.Length; i++)
			{
				if (key[i] != expected[i])
				{
					return false;
				}
			}
			return true;
		}

		private static bool IsWhitespace(byte value)
		{
			if (value != 32 && value != 9 && value != 13)
			{
				return value == 10;
			}
			return true;
		}

		private static bool IsScalar(byte value)
		{
			if ((value < 48 || value > 57) && value != 45 && value != 43 && value != 46 && value != 101 && value != 69 && value != 116 && value != 114 && value != 117 && value != 102 && value != 97 && value != 108 && value != 115)
			{
				return value == 110;
			}
			return true;
		}
	}
}
