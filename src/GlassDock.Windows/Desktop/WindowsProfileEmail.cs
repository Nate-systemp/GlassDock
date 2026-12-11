using System.Security.Principal;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace GlassDock.Windows.Desktop;

public static class WindowsProfileEmail
{
    public static string? ReadCurrentUser()
    {
        using var identity = WindowsIdentity.GetCurrent();
        if (identity.User is not { } sid) return null;
        using var key = Registry.LocalMachine.OpenSubKey(
            $@"SOFTWARE\Microsoft\IdentityStore\Cache\{sid.Value}\IdentityCache");
        var cached = ReadAddress(key, 2);
        if (cached is not null) return cached;
        uint length = 0;
        GetUserNameEx(8, null, ref length);
        if (length == 0 || length > 32768) return null;
        var buffer = new StringBuilder((int)length);
        return GetUserNameEx(8, buffer, ref length) && IsAddress(buffer.ToString()) ? buffer.ToString() : null;
    }

    private static string? ReadAddress(RegistryKey? key, int depth)
    {
        if (key is null) return null;
        foreach (var value in new[] { "UserName", "InternetUserName", "EmailAddress" })
            if (key.GetValue(value) is string address && IsAddress(address)) return address;
        if (depth == 0) return null;
        foreach (var name in key.GetSubKeyNames())
        {
            using var child = key.OpenSubKey(name);
            if (ReadAddress(child, depth - 1) is { } address) return address;
        }
        return null;
    }

    [DllImport("secur32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool GetUserNameEx(int format, StringBuilder? buffer, ref uint size);
    public static bool IsAddress(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Contains('@') &&
        System.Net.Mail.MailAddress.TryCreate(value, out var address) &&
        string.Equals(address.Address, value, StringComparison.OrdinalIgnoreCase);
}
