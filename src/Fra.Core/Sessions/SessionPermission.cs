namespace Fra.Core.Sessions;

[Flags]
public enum SessionPermission
{
    None = 0,
    ViewScreen = 1 << 0,
    ControlInput = 1 << 1,
    UploadFiles = 1 << 2,
    DownloadFiles = 1 << 3,
    Clipboard = 1 << 4,
    Reboot = 1 << 5
}
