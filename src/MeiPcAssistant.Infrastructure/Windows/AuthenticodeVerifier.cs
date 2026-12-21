using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using MeiPcAssistant.Core.Enums;

namespace MeiPcAssistant.Infrastructure.Windows;

/// <summary>Проверка подписи Authenticode через WinVerifyTrust (без сетевой проверки отзыва).</summary>
public static class AuthenticodeVerifier
{
    private const int WtdUiNone = 2;
    private const int WtdRevokeNone = 0;
    private const int WtdChoiceFile = 1;
    private const int WtdStateActionVerify = 1;
    private const int WtdStateActionClose = 2;
    private const int WtdCacheOnlyUrlRetrieval = 0x00001000;
    private const int TrustENosignature = unchecked((int)0x800B0100);
    private const int TrustESubjectFormUnknown = unchecked((int)0x800B0003);
    private const int TrustEProviderUnknown = unchecked((int)0x800B0001);

    private static readonly Guid GenericVerifyV2 = new("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WinTrustFileInfo
    {
        public uint CbStruct;
        [MarshalAs(UnmanagedType.LPWStr)] public string FilePath;
        public IntPtr FileHandle;
        public IntPtr KnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WinTrustData
    {
        public uint CbStruct;
        public IntPtr PolicyCallbackData;
        public IntPtr SipClientData;
        public uint UiChoice;
        public uint RevocationChecks;
        public uint UnionChoice;
        public IntPtr FileInfo;
        public uint StateAction;
        public IntPtr StateData;
        public IntPtr UrlReference;
        public uint ProvFlags;
        public uint UiContext;
        public IntPtr SignatureSettings;
    }

    [DllImport("wintrust.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int WinVerifyTrust(
        IntPtr hwnd,
        ref Guid actionId,
        ref WinTrustData data);

    public static (UpdateSignatureStatus Status, string? SignerSubject) Verify(string filePath)
    {
        if (!File.Exists(filePath))
            return (UpdateSignatureStatus.Error, null);

        var fileInfoSize = Marshal.SizeOf<WinTrustFileInfo>();
        var fileInfoPtr = Marshal.AllocHGlobal(fileInfoSize);
        var dataPtr = IntPtr.Zero;
        try
        {
            var fileInfo = new WinTrustFileInfo
            {
                CbStruct = (uint)fileInfoSize,
                FilePath = filePath,
                FileHandle = IntPtr.Zero,
                KnownSubject = IntPtr.Zero
            };
            Marshal.StructureToPtr(fileInfo, fileInfoPtr, false);

            var data = new WinTrustData
            {
                CbStruct = (uint)Marshal.SizeOf<WinTrustData>(),
                UiChoice = WtdUiNone,
                RevocationChecks = WtdRevokeNone,
                UnionChoice = WtdChoiceFile,
                FileInfo = fileInfoPtr,
                StateAction = WtdStateActionVerify,
                ProvFlags = WtdCacheOnlyUrlRetrieval
            };

            var action = GenericVerifyV2;
            var result = WinVerifyTrust(IntPtr.Zero, ref action, ref data);
            data.StateAction = WtdStateActionClose;
            WinVerifyTrust(IntPtr.Zero, ref action, ref data);

            if (result == 0)
            {
                string? subject = null;
                try
                {
                    subject = X509Certificate.CreateFromSignedFile(filePath).Subject;
                }
                catch
                {
                    // Подпись проверена, но извлечь subject не удалось — это не повод блокировать установку.
                }
                return (UpdateSignatureStatus.Valid, subject);
            }

            if (result is TrustENosignature or TrustESubjectFormUnknown or TrustEProviderUnknown)
                return (UpdateSignatureStatus.Unsigned, null);

            return (UpdateSignatureStatus.Invalid, null);
        }
        catch
        {
            return (UpdateSignatureStatus.Error, null);
        }
        finally
        {
            Marshal.FreeHGlobal(fileInfoPtr);
            if (dataPtr != IntPtr.Zero) Marshal.FreeHGlobal(dataPtr);
        }
    }
}
