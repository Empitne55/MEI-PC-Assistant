using MeiPcAssistant.Core.Enums;

namespace MeiPcAssistant.Core.Models;

public sealed class AppUpdateDownloadResult
{
    public bool Succeeded { get; init; }
    public string Error { get; init; } = "";
    public string InstallerPath { get; init; } = "";
    public string Sha256 { get; init; } = "";
    public bool ChecksumVerified { get; init; }
    public UpdateSignatureStatus SignatureStatus { get; init; } = UpdateSignatureStatus.NotChecked;
    public string? SignerSubject { get; init; }
}
