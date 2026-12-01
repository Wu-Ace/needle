using System;
using System.IO;
using System.Text;

// Session-only overflow index. Chains and exact IDs live on disk; bucket heads have fixed size.
namespace RecoveryTikTok
{
    internal sealed class SessionReceiptArchive : IDisposable
    {
        private readonly long[] heads = new long[65536];
        private readonly FileStream file;
        private readonly BinaryReader reader;
        private readonly BinaryWriter writer;

        internal SessionReceiptArchive()
        {
            string path = Path.Combine(Path.GetTempPath(), "needle-receipts-" + Guid.NewGuid().ToString("N"));
            file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 8192,
                FileOptions.RandomAccess | FileOptions.DeleteOnClose);
            reader = new BinaryReader(file, Encoding.UTF8, true);
            writer = new BinaryWriter(file, Encoding.UTF8, true);
            file.WriteByte(0); // Zero marks the end of a bucket chain.
        }

        private int Bucket(string id) => StringComparer.Ordinal.GetHashCode(id) & (heads.Length - 1);

        internal void Add(string id, bool result, int accepted, string route, string viewer)
        {
            int bucket = Bucket(id);
            long offset = file.Seek(0, SeekOrigin.End);
            writer.Write(heads[bucket]);
            writer.Write(result);
            writer.Write(accepted);
            writer.Write(route ?? string.Empty);
            writer.Write(viewer ?? string.Empty);
            // Preserve exact UTF-16 code units (including unpaired surrogates).
            writer.Write((ushort)id.Length);
            foreach (char ch in id) writer.Write((ushort)ch);
            heads[bucket] = offset;
        }

        internal bool TryGet(string id, out bool result, out int accepted, out string route, out string viewer)
        {
            for (long offset = heads[Bucket(id)]; offset != 0;)
            {
                file.Position = offset;
                offset = reader.ReadInt64();
                bool value = reader.ReadBoolean();
                int count = reader.ReadInt32();
                string gift = reader.ReadString();
                string sender = reader.ReadString();
                int length = reader.ReadUInt16();
                if (length != id.Length) continue;
                int i = 0;
                while (i < length && reader.ReadUInt16() == id[i]) i++;
                if (i == length) { result = value; accepted = count; route = gift; viewer = sender; return true; }
            }
            accepted = 0; route = viewer = null; result = false;
            return false;
        }

        public void Dispose() { writer.Dispose(); reader.Dispose(); file.Dispose(); }
    }
}
