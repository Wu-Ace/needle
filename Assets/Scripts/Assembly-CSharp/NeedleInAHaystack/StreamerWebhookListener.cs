using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace NeedleInAHaystack
{
	internal sealed class StreamerWebhookListener
	{
		internal enum State
		{
			Off = 0,
			Listening = 1,
			PortInUse = 2,
			Failed = 3
		}

		private const int HeadLimit = 8192;

		private const int BodyLimit = 16384;

		private const int TimeoutMilliseconds = 2000;

		private static readonly byte[] HeadEnd = new byte[4] { 13, 10, 13, 10 };

		private readonly ConcurrentQueue<StreamerWebhookCall> calls = new ConcurrentQueue<StreamerWebhookCall>();

		private readonly StreamerWebhookRateLimit limit = new StreamerWebhookRateLimit();

		private readonly Stopwatch clock = Stopwatch.StartNew();

		private volatile TcpListener listener;

		private Thread thread;

		private volatile string token;

		private volatile int state;

		private int received;

		public State Status => (State)state;

		public int Port { get; private set; }

		public int Received => Volatile.Read(ref received);

		public bool Start(int port, string secret)
		{
			Stop();
			Port = port;
			token = secret;
			TcpListener socket = new TcpListener(IPAddress.Loopback, port);
			try
			{
				socket.ExclusiveAddressUse = true;
			}
			catch (Exception ex) when (ex is SocketException || ex is NotSupportedException || ex is InvalidOperationException)
			{
			}
			try
			{
				socket.Start(16);
			}
			catch (SocketException ex2)
			{
				SocketError socketErrorCode = ex2.SocketErrorCode;
				state = ((socketErrorCode == SocketError.AddressAlreadyInUse || socketErrorCode == SocketError.AccessDenied) ? 2 : 3);
				try
				{
					socket.Stop();
				}
				catch (SocketException)
				{
				}
				return false;
			}
			Port = ((IPEndPoint)socket.LocalEndpoint).Port;
			listener = socket;
			state = 1;
			thread = new Thread(() =>
			{
				Run(socket);
			})
			{
				IsBackground = true,
				Name = "Streamer TikFinity connection"
			};
			thread.Start();
			return true;
		}

		public void Stop()
		{
			TcpListener tcpListener = listener;
			listener = null;
			thread = null;
			state = 0;
			try
			{
				tcpListener?.Stop();
			}
			catch (SocketException)
			{
			}
		}

		public bool TryDequeue(out StreamerWebhookCall call)
		{
			return calls.TryDequeue(out call);
		}

		private void Run(TcpListener socket)
		{
			while (listener == socket)
			{
				TcpClient tcpClient;
				try
				{
					tcpClient = socket.AcceptTcpClient();
				}
				catch (SocketException)
				{
					break;
				}
				catch (ObjectDisposedException)
				{
					break;
				}
				catch (InvalidOperationException)
				{
					break;
				}
				try
				{
					using (tcpClient)
					{
						Handle(tcpClient);
						Finish(tcpClient);
					}
				}
				catch (IOException)
				{
				}
				catch (SocketException)
				{
				}
				catch (ObjectDisposedException)
				{
				}
				catch (InvalidOperationException)
				{
				}
			}
		}

		private void Handle(TcpClient client)
		{
			int receiveTimeout = (client.SendTimeout = 2000);
			client.ReceiveTimeout = receiveTimeout;
			NetworkStream stream = client.GetStream();
			if (!limit.TryTake(clock.Elapsed.TotalSeconds))
			{
				Respond(stream, 429, "Too many calls", trusted: false);
				return;
			}
			if (!TryReadHead(stream, out var head, out var rest))
			{
				Respond(stream, 400, "Bad request", trusted: false);
				return;
			}
			string[] array = head.Split(new string[1] { "\r\n" }, StringSplitOptions.None);
			string[] array2 = array[0].Split(' ');
			if (array2.Length != 3 || !array2[2].StartsWith("HTTP/1.", StringComparison.Ordinal))
			{
				Respond(stream, 400, "Bad request", trusted: false);
				return;
			}
			string host = null;
			string contentType = null;
			int result = 0;
			bool flag = false;
			bool flag2 = false;
			for (int i = 1; i < array.Length; i++)
			{
				int num2 = array[i].IndexOf(':');
				if (num2 > 0)
				{
					string text = array[i].Substring(0, num2).Trim();
					string text2 = array[i].Substring(num2 + 1).Trim();
					if (text.Equals("Host", StringComparison.OrdinalIgnoreCase))
					{
						host = text2;
					}
					else if (text.Equals("Content-Type", StringComparison.OrdinalIgnoreCase))
					{
						contentType = text2;
					}
					else if (text.Equals("Content-Length", StringComparison.OrdinalIgnoreCase) && !int.TryParse(text2, NumberStyles.None, CultureInfo.InvariantCulture, out result))
					{
						result = -1;
					}
					else if (text.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase))
					{
						flag = text2.IndexOf("chunked", StringComparison.OrdinalIgnoreCase) >= 0;
					}
					else if (text.Equals("Expect", StringComparison.OrdinalIgnoreCase))
					{
						flag2 = text2.Equals("100-continue", StringComparison.OrdinalIgnoreCase);
					}
				}
			}
			if (result < 0)
			{
				Respond(stream, 400, "Bad request", trusted: false);
				return;
			}
			if (result > 16384)
			{
				Respond(stream, 413, "Too large", trusted: false);
				return;
			}
			if (flag2 && ((result > 0) | flag))
			{
				byte[] bytes = Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");
				stream.Write(bytes, 0, bytes.Length);
			}
			string body;
			try
			{
				body = (flag ? ReadChunked(stream, rest) : ReadBody(stream, rest, result));
			}
			catch (InvalidDataException)
			{
				Respond(stream, 413, "Too large", trusted: false);
				return;
			}
			StreamerWebhookOutcome streamerWebhookOutcome = StreamerWebhook.Evaluate(array2[0], array2[1], host, contentType, body, token, out var call);
			if (streamerWebhookOutcome == StreamerWebhookOutcome.Queued)
			{
				calls.Enqueue(call);
				Interlocked.Increment(ref received);
			}
			int status = StreamerWebhook.StatusCode(streamerWebhookOutcome);
			string text3 = streamerWebhookOutcome switch
			{
				StreamerWebhookOutcome.Queued => "OK", 
				StreamerWebhookOutcome.Listening => "Needle in a Haystack is listening", 
				StreamerWebhookOutcome.Preflight => string.Empty, 
				StreamerWebhookOutcome.Forbidden => "Wrong link: copy it again from the game's Streamer settings", 
				StreamerWebhookOutcome.NotFound => "No such effect", 
				StreamerWebhookOutcome.BadMethod => "Use GET or POST", 
				_ => "Bad request", 
			};
			bool trusted = streamerWebhookOutcome == StreamerWebhookOutcome.Queued || streamerWebhookOutcome == StreamerWebhookOutcome.Listening || streamerWebhookOutcome == StreamerWebhookOutcome.Preflight;
			Respond(stream, status, text3, trusted);
		}

		private static void Finish(TcpClient client)
		{
			client.Client.Shutdown(SocketShutdown.Send);
			client.ReceiveTimeout = 500;
			NetworkStream stream = client.GetStream();
			byte[] array = new byte[4096];
			int num;
			for (int i = 0; i < 65536; i += num)
			{
				num = stream.Read(array, 0, array.Length);
				if (num <= 0)
				{
					break;
				}
			}
		}

		private static bool TryReadHead(NetworkStream stream, out string head, out byte[] rest)
		{
			head = null;
			rest = Array.Empty<byte>();
			byte[] array = new byte[8192];
			int num = 0;
			while (num < array.Length)
			{
				int num2 = stream.Read(array, num, array.Length - num);
				if (num2 <= 0)
				{
					return false;
				}
				int num3 = Math.Max(0, num - 3);
				num += num2;
				for (int i = num3; i + 3 < num; i++)
				{
					if (array[i] == HeadEnd[0] && array[i + 1] == HeadEnd[1] && array[i + 2] == HeadEnd[2] && array[i + 3] == HeadEnd[3])
					{
						head = Encoding.ASCII.GetString(array, 0, i);
						rest = new byte[num - i - 4];
						Array.Copy(array, i + 4, rest, 0, rest.Length);
						return head.Length > 0;
					}
				}
			}
			return false;
		}

		private static string ReadBody(NetworkStream stream, byte[] rest, int length)
		{
			if (length <= 0)
			{
				return string.Empty;
			}
			byte[] array = new byte[length];
			int i = Math.Min(rest.Length, length);
			Array.Copy(rest, array, i);
			int num;
			for (; i < length; i += num)
			{
				num = stream.Read(array, i, length - i);
				if (num <= 0)
				{
					break;
				}
			}
			return Encoding.UTF8.GetString(array, 0, i);
		}

		private static string ReadChunked(NetworkStream stream, byte[] rest)
		{
			MemoryStream memoryStream = new MemoryStream();
			memoryStream.Write(rest, 0, rest.Length);
			MemoryStream memoryStream2 = new MemoryStream();
			int num = 0;
			byte[] array = new byte[2048];
			int result;
			while (true)
			{
				int num2;
				for (num2 = IndexOfLine(memoryStream, num); num2 < 0; num2 = IndexOfLine(memoryStream, num))
				{
					if (memoryStream.Length > 32768)
					{
						throw new InvalidDataException();
					}
					int num3 = stream.Read(array, 0, array.Length);
					if (num3 <= 0)
					{
						return Encoding.UTF8.GetString(memoryStream2.ToArray());
					}
					memoryStream.Write(array, 0, num3);
				}
				string text = Encoding.ASCII.GetString(memoryStream.GetBuffer(), num, num2 - num);
				int num4 = text.IndexOf(';');
				if (num4 >= 0)
				{
					text = text.Substring(0, num4);
				}
				if (!int.TryParse(text.Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out result) || result < 0)
				{
					return Encoding.UTF8.GetString(memoryStream2.ToArray());
				}
				if (result == 0 || memoryStream2.Length + result > 16384)
				{
					break;
				}
				num = num2 + 2;
				while (memoryStream.Length < num + result + 2)
				{
					int num5 = stream.Read(array, 0, array.Length);
					if (num5 <= 0)
					{
						return Encoding.UTF8.GetString(memoryStream2.ToArray());
					}
					memoryStream.Write(array, 0, num5);
				}
				memoryStream2.Write(memoryStream.GetBuffer(), num, result);
				num += result + 2;
			}
			if (result > 0)
			{
				throw new InvalidDataException();
			}
			return Encoding.UTF8.GetString(memoryStream2.ToArray());
		}

		private static int IndexOfLine(MemoryStream raw, int from)
		{
			byte[] buffer = raw.GetBuffer();
			for (int i = from; i + 1 < raw.Length; i++)
			{
				if (buffer[i] == 13 && buffer[i + 1] == 10)
				{
					return i;
				}
			}
			return -1;
		}

		private static void Respond(NetworkStream stream, int status, string text, bool trusted)
		{
			string value = status switch
			{
				200 => "OK", 
				204 => "No Content", 
				400 => "Bad Request", 
				403 => "Forbidden", 
				404 => "Not Found", 
				405 => "Method Not Allowed", 
				413 => "Payload Too Large", 
				_ => "Too Many Requests", 
			};
			byte[] bytes = Encoding.UTF8.GetBytes(text ?? string.Empty);
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.Append("HTTP/1.1 ").Append(status.ToString(CultureInfo.InvariantCulture)).Append(' ')
				.Append(value)
				.Append("\r\n");
			stringBuilder.Append("Content-Type: text/plain; charset=utf-8\r\n");
			stringBuilder.Append("Content-Length: ").Append(bytes.Length.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
			stringBuilder.Append("Cache-Control: no-store\r\nConnection: close\r\n");
			if (trusted)
			{
				stringBuilder.Append("Access-Control-Allow-Origin: *\r\nAccess-Control-Allow-Methods: GET, POST\r\n").Append("Access-Control-Allow-Headers: Content-Type\r\nAccess-Control-Allow-Private-Network: true\r\n");
			}
			if (status == 405)
			{
				stringBuilder.Append("Allow: GET, POST\r\n");
			}
			stringBuilder.Append("\r\n");
			byte[] bytes2 = Encoding.ASCII.GetBytes(stringBuilder.ToString());
			stream.Write(bytes2, 0, bytes2.Length);
			if (bytes.Length != 0)
			{
				stream.Write(bytes, 0, bytes.Length);
			}
			stream.Flush();
		}
	}
}
