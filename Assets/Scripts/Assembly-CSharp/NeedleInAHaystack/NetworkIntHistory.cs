using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;

namespace NeedleInAHaystack
{
	public sealed class NetworkIntHistory : NetworkVariableBase, IEnumerable<int>, IEnumerable
	{
		private sealed class AppendedEvents : IReadOnlyList<NetworkListEvent<int>>, IEnumerable<NetworkListEvent<int>>, IEnumerable, IReadOnlyCollection<NetworkListEvent<int>>
		{
			private readonly List<int> values;

			private readonly int start;

			public int Count { get; }

			public NetworkListEvent<int> this[int index]
			{
				get
				{
					if ((uint)index >= (uint)Count)
					{
						throw new ArgumentOutOfRangeException("index");
					}
					return new NetworkListEvent<int>
					{
						Type = NetworkListEvent<int>.EventType.Add,
						Value = values[start + index],
						Index = start + index
					};
				}
			}

			public AppendedEvents(List<int> values, int start, int count)
			{
				this.values = values;
				this.start = start;
				Count = count;
			}

			public IEnumerator<NetworkListEvent<int>> GetEnumerator()
			{
				for (int index = 0; index < Count; index++)
				{
					yield return this[index];
				}
			}

			IEnumerator IEnumerable.GetEnumerator()
			{
				return GetEnumerator();
			}
		}

		internal const int AtomicDeltaThreshold = 32;

		private readonly List<int> values = new List<int>();

		private readonly List<NetworkListEvent<int>> changes = new List<NetworkListEvent<int>>();

		private readonly List<NetworkListEvent<int>> receivedChanges = new List<NetworkListEvent<int>>();

		private bool fullDirty;

		private ulong revision;

		private int lowestValue = int.MaxValue;

		private int highestValue = int.MinValue;

		private const byte AddRunRecord = 64;

		private readonly List<int> addRunScratch = new List<int>();

		public bool NeedsResynchronization { get; private set; }

		public ulong AppliedRevision => revision;

		internal int HighestTracked => highestValue;
        private int lowerPrefix, prefixThreshold;
        internal int FirstIndexAtLeast(int threshold)
        {
            if (threshold != prefixThreshold) { prefixThreshold = threshold; lowerPrefix = 0; }
            while (lowerPrefix < values.Count && values[lowerPrefix] < threshold) lowerPrefix++;
            return lowerPrefix;
        }
        public int Count => values.Count;

		public int this[int index] => values[index];

		public event Action ResynchronizationRequested;

		public event Action<NetworkListEvent<int>> OnListChanged;

		public event Action<IReadOnlyList<NetworkListEvent<int>>> OnBatchChanged;

		public void CopyValuesInRange(List<int> destination, int minimumInclusive, int maximumExclusive)
		{
			if (destination == null)
			{
				throw new ArgumentNullException("destination");
			}
			int count = values.Count;
			bool flag = lowestValue >= minimumInclusive && highestValue < maximumExclusive;
			if (!flag)
			{
				flag = true;
				for (int i = 0; i < count; i++)
				{
					int num = values[i];
					if (num < minimumInclusive || num >= maximumExclusive)
					{
						flag = false;
						break;
					}
				}
			}
			if (flag)
			{
				destination.AddRange(values);
				return;
			}
			if (destination.Capacity < destination.Count + count)
			{
				destination.Capacity = destination.Count + count;
			}
			for (int j = 0; j < count; j++)
			{
				int num2 = values[j];
				if (num2 >= minimumInclusive && num2 < maximumExclusive)
				{
					destination.Add(num2);
				}
			}
		}

		private void RequireAuthority()
		{
			NetworkBehaviour behaviour = GetBehaviour();
			if (behaviour != null && behaviour.IsSpawned && !behaviour.IsServer)
			{
				throw new InvalidOperationException("Only the server may write excavation history.");
			}
		}

		private void Track(int value)
		{
			if (value < lowestValue)
			{
				lowestValue = value;
			}
			if (value > highestValue)
			{
				highestValue = value;
			}
		}

		private void ResetBounds()
		{
			lowestValue = int.MaxValue;
			highestValue = int.MinValue;
		}

		public void Add(int value)
		{
			RequireAuthority();
			values.Add(value);
			Track(value);
			Changed(new NetworkListEvent<int>
			{
				Type = NetworkListEvent<int>.EventType.Add,
				Value = value,
				Index = values.Count - 1
			});
		}

		public void AddRange(IReadOnlyList<int> added)
		{
			RequireAuthority();
			if (added == null || added.Count == 0)
			{
				return;
			}
			int count = values.Count;
			int count2 = added.Count;
			bool flag = !fullDirty;
			bool flag2 = count2 >= 32 && OnBatchChanged != null;
			Reserve(values, count + count2);
			if (flag)
			{
				Reserve(changes, changes.Count + count2);
			}
			receivedChanges.Clear();
			for (int i = 0; i < count2; i++)
			{
				int num = added[i];
				values.Add(num);
				Track(num);
				revision++;
				NetworkListEvent<int> item = new NetworkListEvent<int>
				{
					Type = NetworkListEvent<int>.EventType.Add,
					Value = num,
					Index = count + i
				};
				if (flag)
				{
					changes.Add(item);
				}
				if (!flag2)
				{
					receivedChanges.Add(item);
				}
			}
			if (GetBehaviour() != null)
			{
				MarkNetworkBehaviourDirty();
			}
			if (flag2)
			{
				OnBatchChanged(new AppendedEvents(values, count, count2));
			}
			else
			{
				for (int j = 0; j < receivedChanges.Count; j++)
				{
					OnListChanged?.Invoke(receivedChanges[j]);
				}
			}
			receivedChanges.Clear();
		}

		private static void Reserve<T>(List<T> list, int needed)
		{
			if (list.Capacity < needed)
			{
				list.Capacity = Math.Max(needed, list.Capacity * 2);
			}
		}

		public bool Remove(int value)
		{
			int num = values.IndexOf(value);
			if (num < 0)
			{
				return false;
			}
			RemoveAt(num);
			return true;
		}

		public void RemoveAt(int index)
		{
			RequireAuthority();
			int value = values[index];
			lowerPrefix = Math.Min(lowerPrefix, index);
            values.RemoveAt(index);
			Changed(new NetworkListEvent<int>
			{
				Type = NetworkListEvent<int>.EventType.RemoveAt,
				Value = value,
				Index = index
			});
		}

		public int RemoveAtIndices(List<int> indices)
		{
			RequireAuthority();
			if (indices == null || indices.Count == 0)
			{
				return 0;
			}
			indices.Sort();
			receivedChanges.Clear();
			int num = -1;
			for (int num2 = indices.Count - 1; num2 >= 0; num2--)
			{
				int num3 = indices[num2];
				if ((uint)num3 < (uint)values.Count && (num2 >= indices.Count - 1 || indices[num2 + 1] != num3))
				{
					revision++;
					NetworkListEvent<int> item = new NetworkListEvent<int>
					{
						Type = NetworkListEvent<int>.EventType.RemoveAt,
						Value = values[num3],
						Index = num3
					};
					changes.Add(item);
					receivedChanges.Add(item);
					num = num3;
				}
			}
			if (num < 0)
			{
				return 0;
			}
			lowerPrefix = Math.Min(lowerPrefix, num);
            int num4 = num;
			int i;
			for (i = 0; i < indices.Count && indices[i] < num; i++)
			{
			}
			for (int j = num; j < values.Count; j++)
			{
				if (i < indices.Count && indices[i] == j)
				{
					for (; i < indices.Count && indices[i] == j; i++)
					{
					}
				}
				else
				{
					values[num4++] = values[j];
				}
			}
			values.RemoveRange(num4, values.Count - num4);
			int count = receivedChanges.Count;
			if (GetBehaviour() != null)
			{
				MarkNetworkBehaviourDirty();
			}
			if (count >= 32 && OnBatchChanged != null)
			{
				OnBatchChanged(receivedChanges);
			}
			else
			{
				for (int k = 0; k < receivedChanges.Count; k++)
				{
					OnListChanged?.Invoke(receivedChanges[k]);
				}
			}
			receivedChanges.Clear();
			return count;
		}

		public void Clear()
		{
			RequireAuthority();
			lowerPrefix = 0;
            values.Clear();
			changes.Clear();
			ResetBounds();
			fullDirty = true;
			Changed(new NetworkListEvent<int>
			{
				Type = NetworkListEvent<int>.EventType.Clear
			});
		}

		private void Changed(NetworkListEvent<int> change)
		{
			revision++;
			changes.Add(change);
			if (GetBehaviour() != null)
			{
				MarkNetworkBehaviourDirty();
			}
			OnListChanged?.Invoke(change);
		}

		public override bool IsDirty()
		{
			if (!fullDirty)
			{
				return changes.Count > 0;
			}
			return true;
		}

		public override void SetDirty(bool dirty)
		{
			fullDirty = dirty;
			base.SetDirty(dirty);
		}

		public override void ResetDirty()
		{
			fullDirty = false;
			changes.Clear();
			base.ResetDirty();
		}

		public override void WriteField(FastBufferWriter writer)
		{
			BytePacker.WriteValueBitPacked(writer, revision);
			BytePacker.WriteValueBitPacked(writer, values.Count);
			IntRunCodec.Write(writer, values, 0, values.Count);
		}

		public override void ReadField(FastBufferReader reader)
		{
			ByteUnpacker.ReadValueBitPacked(reader, out ulong value);
			ByteUnpacker.ReadValueBitPacked(reader, out int value2);
			if (value2 < 0)
			{
				throw new InvalidOperationException("Invalid excavation history snapshot length.");
			}
			if (value < revision)
			{
				addRunScratch.Clear();
				IntRunCodec.Read(reader, value2, addRunScratch);
				addRunScratch.Clear();
				return;
			}
			lowerPrefix = 0;
            values.Clear();
			IntRunCodec.Read(reader, value2, values);
			ResetBounds();
			for (int i = 0; i < values.Count; i++)
			{
				Track(values[i]);
			}
			revision = value;
			NeedsResynchronization = false;
		}

		public override void WriteDelta(FastBufferWriter writer)
		{
			writer.WriteValueSafe(in fullDirty, default(FastBufferWriter.ForPrimitives));
			if (fullDirty)
			{
				WriteField(writer);
				return;
			}
			BytePacker.WriteValueBitPacked(writer, revision - (ulong)changes.Count);
			BytePacker.WriteValueBitPacked(writer, changes.Count);
			long previous = 0L;
			int num = 0;
			while (num < changes.Count)
			{
				NetworkListEvent<int> networkListEvent = changes[num];
				if ((uint)networkListEvent.Type == 0u)
				{
					int i;
					for (i = num + 1; i < changes.Count && (uint)changes[i].Type == 0u; i++)
					{
					}
					addRunScratch.Clear();
					for (int j = num; j < i; j++)
					{
						addRunScratch.Add(changes[j].Value);
					}
					int num2;
					for (int k = 0; k < addRunScratch.Count; k += num2)
					{
						num2 = IntRunCodec.RunLength(addRunScratch, k, addRunScratch.Count, out var stride);
						writer.WriteValueSafe<byte>((byte)64, default(FastBufferWriter.ForPrimitives));
						IntRunCodec.WriteRun(writer, ref previous, addRunScratch[k], stride, num2);
					}
					addRunScratch.Clear();
					num = i;
				}
				else
				{
					byte value = (byte)networkListEvent.Type;
					writer.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
					if ((uint)networkListEvent.Type == 3u)
					{
						BytePacker.WriteValueBitPacked(writer, networkListEvent.Index);
					}
					num++;
				}
			}
		}

		public override void ReadDelta(FastBufferReader reader, bool keepDirtyDelta)
		{
			reader.ReadValueSafe(out bool value, default(FastBufferWriter.ForPrimitives));
			if (value)
			{
				ReadField(reader);
				if (keepDirtyDelta)
				{
					SetDirty(true);
				}
				OnListChanged?.Invoke(new NetworkListEvent<int>
				{
					Type = NetworkListEvent<int>.EventType.Full
				});
				return;
			}
			ByteUnpacker.ReadValueBitPacked(reader, out ulong value2);
			ByteUnpacker.ReadValueBitPacked(reader, out int value3);
			if (value3 < 0)
			{
				throw new InvalidOperationException("Invalid excavation history delta length.");
			}
			bool needsResynchronization = NeedsResynchronization;
			bool flag = value3 >= 32;
			receivedChanges.Clear();
			bool flag2 = false;
			long previous = 0L;
			int num = 0;
			while (num < value3)
			{
				reader.ReadValueSafe(out byte value4, default(FastBufferWriter.ForPrimitives));
				if (value4 == 64)
				{
					IntRunCodec.ReadRun(reader, ref previous, value3 - num, out var start, out var stride, out var length);
					int num2 = 0;
					while (num2 < length)
					{
						NetworkListEvent<int> change = new NetworkListEvent<int>
						{
							Type = NetworkListEvent<int>.EventType.Add,
							Value = (int)(start + stride * num2)
						};
						ulong num3 = (ulong)((long)value2 + (long)num + 1);
						if (num3 > revision && !NeedsResynchronization && TryNextRevision(num3))
						{
							change.Index = values.Count;
							values.Add(change.Value);
							Track(change.Value);
							flag2 = true;
							Applied(change, num3, keepDirtyDelta, flag);
						}
						num2++;
						num++;
					}
					continue;
				}
				NetworkListEvent<int> change2 = new NetworkListEvent<int>
				{
					Type = (NetworkListEvent<int>.EventType)value4
				};
				ulong num4 = (ulong)((long)value2 + (long)num + 1);
				num++;
				bool flag3 = num4 <= revision;
				if ((uint)change2.Type == 3u)
				{
					ByteUnpacker.ReadValueBitPacked(reader, out change2.Index);
					if (!flag3 && !NeedsResynchronization && TryNextRevision(num4))
					{
						if ((uint)change2.Index >= (uint)values.Count)
						{
							throw new InvalidOperationException("Invalid excavation history removal.");
						}
						change2.Value = values[change2.Index];
						lowerPrefix = Math.Min(lowerPrefix, change2.Index);
                        values.RemoveAt(change2.Index);
						flag2 = true;
						Applied(change2, num4, keepDirtyDelta, flag);
					}
					continue;
				}
				throw new InvalidOperationException("Invalid excavation history operation.");
			}
			if (flag & flag2)
			{
				if (OnBatchChanged != null)
				{
					OnBatchChanged(receivedChanges);
				}
				else
				{
					OnListChanged?.Invoke(new NetworkListEvent<int>
					{
						Type = NetworkListEvent<int>.EventType.Full
					});
				}
			}
			receivedChanges.Clear();
			if (!needsResynchronization && NeedsResynchronization)
			{
				ResynchronizationRequested?.Invoke();
			}
		}

		private void Applied(NetworkListEvent<int> change, ulong appliedRevision, bool keepDirtyDelta, bool atomicNotification)
		{
			revision = appliedRevision;
			if (keepDirtyDelta)
			{
				changes.Add(change);
			}
			if (atomicNotification)
			{
				receivedChanges.Add(change);
			}
			else
			{
				OnListChanged?.Invoke(change);
			}
		}

		private bool TryNextRevision(ulong incoming)
		{
			if (incoming == revision + 1)
			{
				return true;
			}
			NeedsResynchronization = true;
			return false;
		}

		public IEnumerator<int> GetEnumerator()
		{
			return values.GetEnumerator();
		}

		IEnumerator IEnumerable.GetEnumerator()
		{
			return GetEnumerator();
		}

		public override void Dispose()
		{
			lowerPrefix = 0;
            values.Clear();
			ResetBounds();
			changes.Clear();
			receivedChanges.Clear();
			OnListChanged = null;
			OnBatchChanged = null;
			ResynchronizationRequested = null;
			base.Dispose();
		}
	}
}
