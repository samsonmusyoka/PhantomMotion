using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace PhantomMotion;

public static class SecretStore
{
    private static readonly string KeyPath = Path.Combine(AppData.Root, "gemini-key.bin");

    public static bool HasKey => File.Exists(KeyPath) && new FileInfo(KeyPath).Length > 0;

    public static void Save(string secret)
    {
        if (string.IsNullOrWhiteSpace(secret))
            throw new ArgumentException("A key is required.", nameof(secret));
        byte[] plaintext = System.Text.Encoding.UTF8.GetBytes(secret.Trim());
        try
        {
            byte[] encrypted = Protect(plaintext);
            string directory = Path.GetDirectoryName(KeyPath)!;
            Directory.CreateDirectory(directory);
            string temporary = KeyPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllBytes(temporary, encrypted);
            File.Move(temporary, KeyPath, true);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    public static string? Load()
    {
        if (!HasKey)
            return null;
        byte[] encrypted = File.ReadAllBytes(KeyPath);
        byte[] plaintext = Unprotect(encrypted);
        try
        {
            return System.Text.Encoding.UTF8.GetString(plaintext);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    public static void Clear()
    {
        if (File.Exists(KeyPath))
            File.Delete(KeyPath);
    }

    public static string SmokeTest()
    {
        byte[] plaintext = System.Text.Encoding.UTF8.GetBytes("PhantomMotion DPAPI smoke test");
        try
        {
            byte[] encrypted = Protect(plaintext);
            byte[] decrypted = Unprotect(encrypted);
            bool roundTrip = plaintext.AsSpan().SequenceEqual(decrypted);
            CryptographicOperations.ZeroMemory(decrypted);
            const string testKey = "PhantomMotion smoke key";
            Save(testKey);
            string? loaded = Load();
            Clear();
            bool valid = roundTrip && loaded == testKey && !HasKey;
            return valid
                ? "PASS: Gemini key DPAPI and saved-file round-trip succeeded."
                : "FAIL: Gemini key protection or saved-file round-trip failed.";
        }
        catch (Exception ex)
        {
            return $"FAIL: {ex.Message}";
        }
        finally
        {
            Clear();
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    private static byte[] Protect(byte[] data)
    {
        var input = new DataBlob { Length = data.Length };
        var output = new DataBlob();
        IntPtr pointer = Marshal.AllocHGlobal(data.Length);
        try
        {
            Marshal.Copy(data, 0, pointer, data.Length);
            input.Data = pointer;
            if (!CryptProtectData(ref input, "PhantomMotion Gemini API key", IntPtr.Zero,
                    IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out output))
                throw new CryptographicException("Windows could not protect the API key.");
            byte[] result = new byte[output.Length];
            Marshal.Copy(output.Data, result, 0, output.Length);
            return result;
        }
        finally
        {
            if (output.Data != IntPtr.Zero)
                LocalFree(output.Data);
            Marshal.FreeHGlobal(pointer);
        }
    }

    private static byte[] Unprotect(byte[] data)
    {
        var input = new DataBlob { Length = data.Length };
        var output = new DataBlob();
        IntPtr pointer = Marshal.AllocHGlobal(data.Length);
        try
        {
            Marshal.Copy(data, 0, pointer, data.Length);
            input.Data = pointer;
            if (!CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero,
                    IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out output))
                throw new CryptographicException("Windows could not read the saved API key for this user.");
            byte[] result = new byte[output.Length];
            Marshal.Copy(output.Data, result, 0, output.Length);
            return result;
        }
        finally
        {
            if (output.Data != IntPtr.Zero)
                LocalFree(output.Data);
            Marshal.FreeHGlobal(pointer);
        }
    }

    private const int CryptProtectUiForbidden = 0x1;

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int Length;
        public IntPtr Data;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(ref DataBlob input, string description,
        IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out DataBlob output);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(ref DataBlob input, IntPtr description,
        IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out DataBlob output);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);
}
