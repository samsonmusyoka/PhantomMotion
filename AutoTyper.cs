using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace PhantomMotion;

public sealed class AutoTyper
{
    private const uint UnicodeKeyDown = 0x0004;
    private const uint KeyUp = 0x0002;
    private const ushort ReturnKey = 0x0D;
    private const ushort TabKey = 0x09;
    private const uint InputKeyboard = 1;

    public static bool IsOwnWindowForeground()
    {
        IntPtr window = NativeMethods.GetForegroundWindow();
        if (window == IntPtr.Zero)
            return true;
        NativeMethods.GetWindowThreadProcessId(window, out uint processId);
        return processId == Environment.ProcessId;
    }

    public static async Task<bool> TypeOnceAsync(string text, int wordsPerMinute,
        CancellationToken token, Action<int>? onCharacterTyped = null)
    {
        if (string.IsNullOrEmpty(text) || wordsPerMinute < 20 || wordsPerMinute > 300)
            return false;

        text = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var random = Random.Shared;
        var elements = StringInfo.GetTextElementEnumerator(text);
        int typed = 0;
        double baseDelay = 60000.0 / (wordsPerMinute * 5.0);

        while (elements.MoveNext())
        {
            token.ThrowIfCancellationRequested();
            while (IsOwnWindowForeground())
                await Task.Delay(250, token);

            string element = elements.GetTextElement();
            if (element == "\n")
            {
                SendVirtualKey(ReturnKey);
            }
            else if (element == "\t")
            {
                SendVirtualKey(TabKey);
            }
            else if (element.Length == 1)
            {
                SendUnicode(element[0]);
            }
            else if (element.Length == 2 && char.IsSurrogatePair(element[0], element[1]))
            {
                foreach (char value in element)
                    SendUnicode(value);
            }
            else
            {
                foreach (char value in element.Normalize(NormalizationForm.FormC))
                    SendUnicode(value);
            }

            typed++;
            onCharacterTyped?.Invoke(typed);
            double variation = random.NextDouble() * 0.75 + 0.65;
            double delay = baseDelay * variation;
            if (".,!?;:".Contains(element, StringComparison.Ordinal))
                delay += random.Next(120, 351);
            else if (char.IsWhiteSpace(element[0]))
                delay += random.Next(70, 181);
            await Task.Delay((int)Math.Min(1500, delay), token);
        }
        return true;
    }

    public static string SmokeTest() => Marshal.SizeOf<NativeMethods.INPUT>() == 40 && IntPtr.Size == 8
        ? "PASS: Unicode SendInput layout is valid for x64."
        : $"FAIL: Unexpected INPUT size {Marshal.SizeOf<NativeMethods.INPUT>()}.";

    private static void SendUnicode(char value)
    {
        var inputs = new[]
        {
            CreateKey(0, value, UnicodeKeyDown),
            CreateKey(0, value, UnicodeKeyDown | KeyUp)
        };
        Send(inputs);
    }

    private static void SendVirtualKey(ushort key)
    {
        var inputs = new[]
        {
            CreateKey(key, 0, 0),
            CreateKey(key, 0, KeyUp)
        };
        Send(inputs);
    }

    private static NativeMethods.INPUT CreateKey(ushort virtualKey, ushort scanCode, uint flags) => new()
    {
        Type = InputKeyboard,
        Union = new NativeMethods.INPUTUNION
        {
            Keyboard = new NativeMethods.KEYBDINPUT
            {
                VirtualKey = virtualKey,
                ScanCode = scanCode,
                Flags = flags,
                ExtraInfo = UIntPtr.Zero
            }
        }
    };

    private static void Send(NativeMethods.INPUT[] inputs)
    {
        uint sent = NativeMethods.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<NativeMethods.INPUT>());
        if (sent != inputs.Length)
            throw new InvalidOperationException($"Windows accepted {sent} of {inputs.Length} keyboard events. " +
                "The target application may be running with higher privileges.");
    }
}
