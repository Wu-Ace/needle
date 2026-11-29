using System;
using System.Collections;
using System.Collections.Generic;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class StrandIdSet : ICollection<int>, IEnumerable<int>, IEnumerable
	{
		public struct Enumerator : IEnumerator<int>, IEnumerator, IDisposable
		{
			private readonly StrandIdSet set;

			private readonly int version;

			private HashSet<int>.Enumerator negatives;

			private bool inNegatives;

			private int word;

			private ulong remaining;

			public int Current { get; private set; }

			object IEnumerator.Current => Current;

			internal Enumerator(StrandIdSet set)
			{
				this.set = set;
				version = set.version;
				inNegatives = set.outside != null && set.outside.Count > 0;
				negatives = (inNegatives ? set.outside.GetEnumerator() : default(HashSet<int>.Enumerator));
				word = -1;
				remaining = 0uL;
				Current = 0;
			}

			public bool MoveNext()
			{
				if (version != set.version)
				{
					throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
				}
				if (inNegatives)
				{
					if (negatives.MoveNext())
					{
						Current = negatives.Current;
						return true;
					}
					inNegatives = false;
				}
				while (remaining == 0L)
				{
					if (++word >= set.words.Length)
					{
						return false;
					}
					remaining = set.words[word];
				}
				int num = TrailingZeros(remaining);
				remaining &= remaining - 1;
				Current = (word << 6) + num;
				return true;
			}

			private static int TrailingZeros(ulong value)
			{
				int num = 0;
				if ((value & 0xFFFFFFFFu) == 0L)
				{
					num += 32;
					value >>= 32;
				}
				if ((value & 0xFFFF) == 0L)
				{
					num += 16;
					value >>= 16;
				}
				if ((value & 0xFF) == 0L)
				{
					num += 8;
					value >>= 8;
				}
				if ((value & 0xF) == 0L)
				{
					num += 4;
					value >>= 4;
				}
				if ((value & 3) == 0L)
				{
					num += 2;
					value >>= 2;
				}
				if ((value & 1) == 0L)
				{
					num++;
				}
				return num;
			}

			public void Reset()
			{
				throw new NotSupportedException();
			}

			public void Dispose()
			{
			}
		}

		internal const int DenseLimit = 134217728;

		private ulong[] words = Array.Empty<ulong>();

		private HashSet<int> outside;

		private int version;

		public int Count { get; private set; }

		bool ICollection<int>.IsReadOnly => false;

		public bool Contains(int id)
		{
			if ((uint)id >= 134217728u)
			{
				if (outside != null)
				{
					return outside.Contains(id);
				}
				return false;
			}
			int num = id >> 6;
			if (num < words.Length)
			{
				return (words[num] & (ulong)(1L << id)) != 0;
			}
			return false;
		}

		public bool Add(int id)
		{
			if ((uint)id >= 134217728u)
			{
				if (outside == null)
				{
					outside = new HashSet<int>();
				}
				if (!outside.Add(id))
				{
					return false;
				}
			}
			else
			{
				int num = id >> 6;
				if (num >= words.Length)
				{
					Grow(num + 1);
				}
				ulong num2 = (ulong)(1L << id);
				if ((words[num] & num2) != 0L)
				{
					return false;
				}
				words[num] |= num2;
			}
			Count++;
			version++;
			return true;
		}

		public bool Remove(int id)
		{
			if ((uint)id >= 134217728u)
			{
				if (outside == null || !outside.Remove(id))
				{
					return false;
				}
			}
			else
			{
				int num = id >> 6;
				if (num >= words.Length)
				{
					return false;
				}
				ulong num2 = (ulong)(1L << id);
				if ((words[num] & num2) == 0L)
				{
					return false;
				}
				words[num] &= ~num2;
			}
			Count--;
			version++;
			return true;
		}

		public void Clear()
		{
			Array.Clear(words, 0, words.Length);
			outside?.Clear();
			Count = 0;
			version++;
		}

		public int EnsureCapacity(int capacity)
		{
			capacity = Math.Min(capacity, 134217728);
			if (capacity > 0 && capacity + 63 >> 6 > words.Length)
			{
				Grow(capacity + 63 >> 6);
			}
			return words.Length * 64;
		}

		public void TrimExcess()
		{
			int num = words.Length;
			while (num > 0 && words[num - 1] == 0L)
			{
				num--;
			}
			if (num < words.Length)
			{
				Array.Resize(ref words, num);
			}
		}

		private void Grow(int needed)
		{
			int newSize = Math.Max(needed, Math.Min(1073741823, words.Length * 2));
			Array.Resize(ref words, newSize);
		}

		void ICollection<int>.Add(int id)
		{
			Add(id);
		}

		public void CopyTo(int[] array, int arrayIndex)
		{
			if (array == null)
			{
				throw new ArgumentNullException("array");
			}
			if (arrayIndex < 0 || array.Length - arrayIndex < Count)
			{
				throw new ArgumentException("Destination array is too small.");
			}
			using Enumerator enumerator = GetEnumerator();
			while (enumerator.MoveNext())
			{
				int current = enumerator.Current;
				array[arrayIndex++] = current;
			}
		}

		public Enumerator GetEnumerator()
		{
			return new Enumerator(this);
		}

		IEnumerator<int> IEnumerable<int>.GetEnumerator()
		{
			return GetEnumerator();
		}

		IEnumerator IEnumerable.GetEnumerator()
		{
			return GetEnumerator();
		}
	}
}
