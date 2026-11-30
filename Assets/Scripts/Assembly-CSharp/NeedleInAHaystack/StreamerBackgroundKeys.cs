using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Threading;

namespace NeedleInAHaystack
{
	internal sealed class StreamerBackgroundKeys
	{
		private struct Msg
		{
			public IntPtr hwnd;

			public uint message;

			public IntPtr wParam;

			public IntPtr lParam;

			public uint time;

			public int x;

			public int y;
		}

		private readonly object gate = new object();

		private readonly int[] wanted = new int[35];

		private readonly ConcurrentQueue<int> pressed = new ConcurrentQueue<int>();

		private readonly ConcurrentQueue<int> refused = new ConcurrentQueue<int>();

		private Thread thread;

		private bool changed;

		private const int WmHotkey = 786;

		private const uint ModNoRepeat = 16384u;

		private const uint PmRemove = 1u;

		private const uint QsAllInput = 1279u;

		internal void Update(bool active, LocalStreamerKeyBindings keys)
		{
			if (!active && thread == null)
			{
				return;
			}
			lock (gate)
			{
				for (int i = 0; i < wanted.Length; i++)
				{
					int num = ((active && keys != null) ? VirtualKey(keys.Get(i)) : 0);
					if (wanted[i] != num)
					{
						wanted[i] = num;
						changed = true;
					}
				}
			}
			if (thread == null)
			{
				thread = new Thread(Run)
				{
					IsBackground = true,
					Name = "Streamer background keys"
				};
				thread.Start();
			}
		}

		internal bool TryDequeue(out int key)
		{
			return pressed.TryDequeue(out key);
		}

		internal bool TryDequeueRefused(out int key)
		{
			return refused.TryDequeue(out key);
		}

		internal static int VirtualKey(string path)
		{
			if (RecoveryGiftPanel.IsReservedBinding(path) || string.IsNullOrEmpty(path) || !path.StartsWith("<Keyboard>/", StringComparison.OrdinalIgnoreCase))
			{
				return 0;
			}
			string text = path.Substring("<Keyboard>/".Length).ToLowerInvariant();
			if (text.Length == 1)
			{
				char c = text[0];
				if (c >= 'a' && c <= 'z')
				{
					return 65 + (c - 97);
				}
				if (c >= '0' && c <= '9')
				{
					return 48 + (c - 48);
				}
			}
			if (text.StartsWith("numpad") && text.Length == 7 && char.IsDigit(text[6]))
			{
				return 96 + (text[6] - 48);
			}
			if (text.Length >= 2 && text[0] == 'f' && int.TryParse(text.Substring(1), out var result) && result >= 1 && result <= 24)
			{
				return 111 + result;
			}
			return text switch
			{
				"numpadmultiply" => 106, 
				"numpadplus" => 107, 
				"numpadminus" => 109, 
				"numpadperiod" => 110, 
				"numpaddivide" => 111, 
				"space" => 32, 
				"tab" => 9, 
				"backspace" => 8, 
				"enter" => 13, 
				"insert" => 45, 
				"delete" => 46, 
				"home" => 36, 
				"end" => 35, 
				"pageup" => 33, 
				"pagedown" => 34, 
				"uparrow" => 38, 
				"downarrow" => 40, 
				"leftarrow" => 37, 
				"rightarrow" => 39, 
				"minus" => 189, 
				"equals" => 187, 
				"leftbracket" => 219, 
				"rightbracket" => 221, 
				"semicolon" => 186, 
				"quote" => 222, 
				"comma" => 188, 
				"period" => 190, 
				"slash" => 191, 
				"backslash" => 220, 
				"backquote" => 192, 
				"pause" => 19, 
				"scrolllock" => 145, 
				_ => 0, 
			};
		}

		[DllImport("user32.dll")]
		private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint vk);

		[DllImport("user32.dll")]
		private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

		[DllImport("user32.dll")]
		private static extern bool PeekMessage(out Msg msg, IntPtr hWnd, uint min, uint max, uint remove);

		[DllImport("user32.dll")]
		private static extern uint MsgWaitForMultipleObjects(uint count, IntPtr[] handles, bool waitAll, uint milliseconds, uint wakeMask);

		private void Run()
		{
			int[] array = new int[wanted.Length];
			int[] array2 = new int[wanted.Length];
			while (true)
			{
				bool flag;
				lock (gate)
				{
					flag = changed;
					changed = false;
					if (flag)
					{
						Array.Copy(wanted, array2, wanted.Length);
					}
				}
				if (flag)
				{
					for (int i = 0; i < array.Length; i++)
					{
						if (array[i] == array2[i])
						{
							continue;
						}
						if (array[i] != 0)
						{
							UnregisterHotKey(IntPtr.Zero, i + 1);
						}
						array[i] = 0;
						if (array2[i] != 0)
						{
							if (RegisterHotKey(IntPtr.Zero, i + 1, 16384u, (uint)array2[i]))
							{
								array[i] = array2[i];
							}
							else
							{
								refused.Enqueue(i);
							}
						}
					}
				}
				MsgWaitForMultipleObjects(0u, null, waitAll: false, 50u, 1279u);
				Msg msg;
				while (PeekMessage(out msg, IntPtr.Zero, 0u, 0u, 1u))
				{
					if (msg.message == 786 && msg.hwnd == IntPtr.Zero)
					{
						int num = msg.wParam.ToInt32() - 1;
						if (num >= 0 && num < array.Length && array[num] != 0)
						{
							pressed.Enqueue(num);
						}
					}
				}
			}
		}
	}
}
