#nullable enable
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace AxiomForce
{
    /// <summary>Stores only the current API's refresh credential between process launches.</summary>
    internal interface IRememberedSignIn
    {
        /// <summary>Reads the existing refresh credential if the current Windows user can decrypt it.</summary>
        string? Read();
        /// <summary>Replaces a remembered credential with the latest rotation.</summary>
        void Write(string refreshToken);
        /// <summary>Removes remembered sign-in for this API endpoint.</summary>
        void Forget();
    }

    /// <summary>Protects Windows refresh tokens with CurrentUser DPAPI and uses a different file per API.</summary>
    internal sealed class WindowsRememberedSignIn : IRememberedSignIn
    {
        private const int NoUi = 0x1;
        private readonly string _path;

        /// <summary>Resolves the credential location without opening or creating files.</summary>
        internal WindowsRememberedSignIn(string userData, string apiBaseUrl)
        {
            using var sha = SHA256.Create();
            var endpoint = sha.ComputeHash(Encoding.UTF8.GetBytes(apiBaseUrl));
            _path = Path.Combine(userData, "auth", BitConverter.ToString(endpoint).Replace("-", "") + ".dat");
        }

        /// <inheritdoc />
        public string? Read()
        {
            try
            {
                if (!File.Exists(_path)) return null;
                var plain = Protect(File.ReadAllBytes(_path), decrypt: true);
                try { return Encoding.UTF8.GetString(plain); }
                finally { Array.Clear(plain, 0, plain.Length); }
            }
            catch (Exception error) when (IsStorageFailure(error)) { return null; }
        }

        /// <inheritdoc />
        public void Write(string refreshToken)
        {
            string temp = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            var plain = Encoding.UTF8.GetBytes(refreshToken);
            try
            {
                var protectedToken = Protect(plain, decrypt: false);
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
                File.WriteAllBytes(temp, protectedToken);
                if (File.Exists(_path)) File.Replace(temp, _path, null);
                else File.Move(temp, _path);
            }
            catch (Exception error) when (IsStorageFailure(error))
            {
                // Persisted tokens are single-use. An old file can revoke the live token family on replay.
                Forget();
            }
            finally
            {
                Array.Clear(plain, 0, plain.Length);
                Delete(temp);
            }
        }

        /// <inheritdoc />
        public void Forget() => Delete(_path);

        /// <summary>Best-effort cleanup. An inaccessible credential does not expose its value in logs.</summary>
        private static void Delete(string path)
        {
            try { File.Delete(path); }
            catch (Exception error) when (IsStorageFailure(error)) { }
        }

        /// <summary>Recognizes OS and filesystem errors that make remembered sign-in unavailable.</summary>
        private static bool IsStorageFailure(Exception error) =>
            error is IOException or UnauthorizedAccessException or CryptographicException;

        /// <summary>Calls Windows DPAPI, omitting LOCAL_MACHINE so encryption is tied to the current user.</summary>
        private static byte[] Protect(byte[] bytes, bool decrypt)
        {
            var pinned = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            try
            {
                var input = new DataBlob { Size = bytes.Length, Data = pinned.AddrOfPinnedObject() };
                bool success = decrypt
                    ? CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, NoUi, out var output)
                    : CryptProtectData(ref input, null, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, NoUi, out output);
                if (!success) throw new CryptographicException(Marshal.GetLastWin32Error());
                try
                {
                    var result = new byte[output.Size];
                    Marshal.Copy(output.Data, result, 0, result.Length);
                    return result;
                }
                finally
                {
                    if (decrypt) Marshal.Copy(new byte[output.Size], 0, output.Data, output.Size);
                    LocalFree(output.Data);
                }
            }
            finally { pinned.Free(); }
        }

        /// <summary>Windows DATA_BLOB structure backed by a pinned or Win32-allocated buffer.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct DataBlob
        {
            public int Size;
            public IntPtr Data;
        }

        /// <summary>Encrypts a buffer into a DPAPI blob owned by the current Windows user.</summary>
        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode, ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CryptProtectData(ref DataBlob input, string? description, IntPtr entropy,
            IntPtr reserved, IntPtr prompt, int flags, out DataBlob output);

        /// <summary>Decrypts a DPAPI blob accessible to the current Windows user.</summary>
        [DllImport("crypt32.dll", SetLastError = true, ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CryptUnprotectData(ref DataBlob input, IntPtr description, IntPtr entropy,
            IntPtr reserved, IntPtr prompt, int flags, out DataBlob output);

        /// <summary>Releases the result buffer allocated by DPAPI.</summary>
        [DllImport("kernel32.dll", ExactSpelling = true)]
        private static extern IntPtr LocalFree(IntPtr memory);
    }
}
