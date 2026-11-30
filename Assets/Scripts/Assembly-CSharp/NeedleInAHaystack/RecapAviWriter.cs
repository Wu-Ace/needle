using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace NeedleInAHaystack
{
	internal sealed class RecapAviWriter : IDisposable
	{
		private readonly BinaryWriter writer;

		private readonly List<(string id, uint offset, uint size)> index = new List<(string, uint, uint)>();

		private readonly long riff;

		private readonly long movi;

		private readonly long frameCountOffset;

		private readonly long videoLengthOffset;

		private readonly long audioLengthOffset;

		private readonly int blockAlign;

		private int frames;

		private int audioFrames;

		private bool finished;

		internal RecapAviWriter(string path, int width, int height, int fps, int sampleRate, int channels)
		{
			if (width <= 0 || height <= 0 || fps <= 0 || sampleRate <= 0 || channels < 1 || channels > 2)
			{
				throw new ArgumentOutOfRangeException("width");
			}
			blockAlign = channels * 2;
			writer = new BinaryWriter(new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read, 65536), Encoding.ASCII);
			riff = Begin("RIFF");
			FourCC("AVI ");
			long start = Begin("LIST");
			FourCC("hdrl");
			long start2 = Begin("avih");
			writer.Write(1000000 / fps);
			writer.Write(0);
			writer.Write(0);
			writer.Write(16);
			frameCountOffset = writer.BaseStream.Position;
			writer.Write(0);
			writer.Write(0);
			writer.Write(2);
			writer.Write(width * height * 3);
			writer.Write(width);
			writer.Write(height);
			for (int i = 0; i < 4; i++)
			{
				writer.Write(0);
			}
			End(start2);
			long start3 = Begin("LIST");
			FourCC("strl");
			videoLengthOffset = StreamHeader("vids", "MJPG", 1, fps, 0, width, height);
			long start4 = Begin("strf");
			writer.Write(40);
			writer.Write(width);
			writer.Write(height);
			writer.Write((ushort)1);
			writer.Write((ushort)24);
			FourCC("MJPG");
			writer.Write(width * height * 3);
			for (int j = 0; j < 4; j++)
			{
				writer.Write(0);
			}
			End(start4);
			End(start3);
			long start5 = Begin("LIST");
			FourCC("strl");
			audioLengthOffset = StreamHeader("auds", "\0\0\0\0", blockAlign, sampleRate * blockAlign, blockAlign, 0, 0);
			long start6 = Begin("strf");
			writer.Write((ushort)1);
			writer.Write((ushort)channels);
			writer.Write(sampleRate);
			writer.Write(sampleRate * blockAlign);
			writer.Write((ushort)blockAlign);
			writer.Write((ushort)16);
			End(start6);
			End(start5);
			End(start);
			movi = Begin("LIST");
			FourCC("movi");
		}

		internal void Append(byte[] jpeg, byte[] pcm)
		{
			if (jpeg == null)
			{
				throw new InvalidDataException("Missing JPEG video frame.");
			}
			if (pcm == null)
			{
				throw new InvalidDataException("Incomplete PCM sample.");
			}
			Append(jpeg, jpeg.Length, pcm, pcm.Length);
		}

		internal void Append(byte[] jpeg, int jpegLength, byte[] pcm, int pcmLength)
		{
			if (finished)
			{
				throw new InvalidOperationException("The recap is already complete.");
			}
			if (jpeg == null || jpegLength < 4 || jpegLength > jpeg.Length || jpeg[0] != byte.MaxValue || jpeg[1] != 216)
			{
				throw new InvalidDataException("Missing JPEG video frame.");
			}
			if (pcm == null || pcmLength < 0 || pcmLength > pcm.Length || pcmLength % blockAlign != 0)
			{
				throw new InvalidDataException("Incomplete PCM sample.");
			}
			if (writer.BaseStream.Position + jpegLength + pcmLength > 1800000000)
			{
				throw new IOException("The recap exceeded the safe AVI size limit.");
			}
			Data("00dc", jpeg, jpegLength);
			Data("01wb", pcm, pcmLength);
			frames++;
			audioFrames += pcmLength / blockAlign;
		}

		internal void Finish()
		{
			if (finished)
			{
				return;
			}
			if (frames == 0)
			{
				throw new InvalidDataException("No recap frames were rendered.");
			}
			End(movi);
			long start = Begin("idx1");
			foreach (var item in index)
			{
				FourCC(item.id);
				writer.Write(16);
				writer.Write(item.offset);
				writer.Write(item.size);
			}
			End(start);
			End(riff);
			Patch(frameCountOffset, frames);
			Patch(videoLengthOffset, frames);
			Patch(audioLengthOffset, audioFrames);
			writer.Flush();
			((FileStream)writer.BaseStream).Flush(flushToDisk: true);
			finished = true;
		}

		private long StreamHeader(string type, string codec, int scale, int rate, int sampleSize, int width, int height)
		{
			long start = Begin("strh");
			FourCC(type);
			FourCC(codec);
			writer.Write(0);
			writer.Write((ushort)0);
			writer.Write((ushort)0);
			writer.Write(0);
			writer.Write(scale);
			writer.Write(rate);
			writer.Write(0);
			long position = writer.BaseStream.Position;
			writer.Write(0);
			writer.Write(0);
			writer.Write(-1);
			writer.Write(sampleSize);
			writer.Write((short)0);
			writer.Write((short)0);
			writer.Write((short)width);
			writer.Write((short)height);
			End(start);
			return position;
		}

		private void Data(string id, byte[] bytes, int length)
		{
			uint item = checked((uint)(writer.BaseStream.Position - (movi + 8)));
			FourCC(id);
			writer.Write(length);
			writer.Write(bytes, 0, length);
			if ((length & 1) != 0)
			{
				writer.Write((byte)0);
			}
			index.Add((id, item, (uint)length));
		}

		private long Begin(string id)
		{
			long position = writer.BaseStream.Position;
			FourCC(id);
			writer.Write(0);
			return position;
		}

		private void End(long start)
		{
			int num = checked((int)(writer.BaseStream.Position - start - 8));
			Patch(start + 4, num);
			if ((num & 1) != 0)
			{
				writer.Write((byte)0);
			}
		}

		private void Patch(long at, int value)
		{
			long position = writer.BaseStream.Position;
			writer.BaseStream.Position = at;
			writer.Write(value);
			writer.BaseStream.Position = position;
		}

		private void FourCC(string value)
		{
			for (int i = 0; i < value.Length; i++)
			{
				writer.Write((byte)value[i]);
			}
		}

		public void Dispose()
		{
			writer.Dispose();
		}
	}
}
