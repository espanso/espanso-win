using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Espanso.UI.Core.Updates;

/// <summary>The signatures of Windows executables.</summary>
[SupportedOSPlatform("windows")]
public static unsafe partial class Authenticode
{
    private const uint NoUi = 2;
    private const uint RevokeWholeChain = 1;
    private const uint ChoiceFile = 1;
    private const uint StateVerify = 1;
    private const uint StateClose = 2;
    private const uint RevocationCheckChainExcludeRoot = 0x80;
    private const uint DisableMd2Md4 = 0x2000;

    private static readonly Guid GenericVerifyV2 = new("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");

    /// <summary>The name in the certificate, or null if Windows doesn't trust the signature or there is none.</summary>
    public static string? GetPublisher(string file)
    {
        if (!IsTrusted(file))
        {
            return null;
        }

        try
        {
#pragma warning disable SYSLIB0057 // There is no replacement that reads the certificate of an executable.
            using var certificate = new X509Certificate2(X509Certificate.CreateFromSignedFile(file));
#pragma warning restore SYSLIB0057
            return certificate.GetNameInfo(X509NameType.SimpleName, forIssuer: false);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private static bool IsTrusted(string file)
    {
        fixed (char* path = file)
        {
            var fileInfo = new FileInfo { Size = (uint)sizeof(FileInfo), Path = path };
            var data = new TrustData
            {
                Size = (uint)sizeof(TrustData),
                UiChoice = NoUi,
                RevocationChecks = RevokeWholeChain,
                UnionChoice = ChoiceFile,
                File = &fileInfo,
                StateAction = StateVerify,
                ProviderFlags = RevocationCheckChainExcludeRoot | DisableMd2Md4,
            };
            var result = WinVerifyTrust(-1, GenericVerifyV2, &data);
            data.StateAction = StateClose;
            _ = WinVerifyTrust(-1, GenericVerifyV2, &data);
            return result == 0;
        }
    }

    [LibraryImport("wintrust.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int WinVerifyTrust(nint window, in Guid action, TrustData* data);

    /// <summary>WINTRUST_FILE_INFO.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct FileInfo
    {
        public uint Size;
        public char* Path;
        public nint Handle;
        public Guid* KnownSubject;
    }

    /// <summary>WINTRUST_DATA.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct TrustData
    {
        public uint Size;
        public nint PolicyCallbackData;
        public nint SipClientData;
        public uint UiChoice;
        public uint RevocationChecks;
        public uint UnionChoice;
        public FileInfo* File;
        public uint StateAction;
        public nint StateData;
        public nint UrlReference;
        public uint ProviderFlags;
        public uint UiContext;
        public nint SignatureSettings;
    }
}
