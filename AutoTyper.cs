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
    private const ushort BackspaceKey = 0x08;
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
        CancellationToken token, Action<int>? onCharacterTyped = null, int dwellMilliseconds = 40,
        bool burstMode = true, int correctionPercent = 2)
    {
        if (string.IsNullOrEmpty(text) || wordsPerMinute < 20 || wordsPerMinute > 300)
            return false;
        dwellMilliseconds = Math.Clamp(dwellMilliseconds, 10, 150);
        correctionPercent = Math.Clamp(correctionPercent, 0, 10);

        text = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var random = Random.Shared;
        var elements = StringInfo.GetTextElementEnumerator(text);
        int typed = 0;
        int burstLength = random.Next(3, 9);
        int burstPosition = 0;
        double baseDelay = 60000.0 / (wordsPerMinute * 5.0);

        while (elements.MoveNext())
        {
            token.ThrowIfCancellationRequested();
            while (IsOwnWindowForeground())
                await Task.Delay(250, token);

            string element = elements.GetTextElement();
            if (element == "\n")
            {
                await SendVirtualKeyAsync(ReturnKey, dwellMilliseconds, token);
            }
            else if (element == "\t")
            {
                await SendVirtualKeyAsync(TabKey, dwellMilliseconds, token);
            }
            else if (element.Length == 1)
            {
                if (correctionPercent > 0 && char.IsLetterOrDigit(element[0]) && random.Next(100) < correctionPercent)
                {
                    char mistake = GetAdjacentMistake(element[0], random);
                    await SendUnicodeAsync(mistake, dwellMilliseconds, token);
                    await SendVirtualKeyAsync(BackspaceKey, dwellMilliseconds, token);
                    await Task.Delay(random.Next(30, 81), token);
                }
                await SendUnicodeAsync(element[0], dwellMilliseconds, token);
            }
            else if (element.Length == 2 && char.IsSurrogatePair(element[0], element[1]))
            {
                foreach (char value in element)
                    await SendUnicodeAsync(value, dwellMilliseconds, token);
            }
            else
            {
                foreach (char value in element.Normalize(NormalizationForm.FormC))
                    await SendUnicodeAsync(value, dwellMilliseconds, token);
            }

            typed++;
            onCharacterTyped?.Invoke(typed);
            double variation = random.NextDouble() * 0.75 + 0.65;
            double delay = baseDelay * variation;
            if (".,!?;:".Contains(element, StringComparison.Ordinal))
                delay += random.Next(120, 351);
            else if (char.IsUpper(element[0]) || char.IsSymbol(element[0]))
                delay += random.Next(40, 121);
            else if (char.IsWhiteSpace(element[0]))
                delay += random.Next(70, 181);
            await Task.Delay((int)Math.Min(1500, delay), token);

            if (burstMode)
            {
                burstPosition++;
                if (burstPosition >= burstLength)
                {
                    await Task.Delay(random.Next(300, 1201), token);
                    burstPosition = 0;
                    burstLength = random.Next(3, 9);
                }
            }
        }
        return true;
    }

    public static string SmokeTest() => Marshal.SizeOf<NativeMethods.INPUT>() == 40 && IntPtr.Size == 8
        ? "PASS: Unicode SendInput layout is valid for x64."
        : $"FAIL: Unexpected INPUT size {Marshal.SizeOf<NativeMethods.INPUT>()}.";

    private static async Task SendUnicodeAsync(char value, int dwellMilliseconds, CancellationToken token)
    {
        var inputs = new[]
        {
            CreateKey(0, value, UnicodeKeyDown),
        };
        Send(inputs);
        await Task.Delay(dwellMilliseconds, token);
        Send([CreateKey(0, value, UnicodeKeyDown | KeyUp)]);
    }

    private static async Task SendVirtualKeyAsync(ushort key, int dwellMilliseconds, CancellationToken token)
    {
        var inputs = new[]
        {
            CreateKey(key, 0, 0),
        };
        Send(inputs);
        await Task.Delay(dwellMilliseconds, token);
        Send([CreateKey(key, 0, KeyUp)]);
    }

    private static char GetAdjacentMistake(char value, Random random)
    {
        if (char.IsDigit(value))
            return value == '0' ? '1' : (char)(value - 1);
        char lower = char.ToLowerInvariant(value);
        char mistake = lower == 'a' ? 'b' : (char)(lower - 1);
        return char.IsUpper(value) ? char.ToUpperInvariant(mistake) : mistake;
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
