using Microsoft.Win32;
using System.Runtime.Versioning;

namespace Ouzen;

// The Run value is the real registration. Never enable login startup merely
// because the saved JSON says true (for example after a portable move).
internal sealed record LoginEntry(string Command, RegistryValueKind Kind);
internal interface ILoginEntryStore
{
    LoginEntry? Read();
    void Write(LoginEntry? entry);
}
internal static class LoginStartup
{
    internal static string Command(string corePath)
    {
        if (string.IsNullOrWhiteSpace(corePath) || corePath.Contains('"') || corePath.Contains('\r') || corePath.Contains('\n'))
            throw new InvalidDataException("Invalid engine path.");
        return $"\"{corePath}\" --startup";
    }
    internal static bool IsCurrent(LoginEntry? entry, string command) =>
        entry is { Kind: RegistryValueKind.String } && string.Equals(entry.Command, command, StringComparison.OrdinalIgnoreCase);

    internal static LoginEntry? Desired(LoginEntry? before, string command, bool enabled)
    {
        if (enabled)
        {
            if (command.Length > 260) throw new InvalidOperationException("The startup command is longer than Windows allows.");
            return IsCurrent(before, command) ? before : new LoginEntry(command, RegistryValueKind.String);
        }
        // A portable copy must not disable a different copy's registration.
        return IsCurrent(before, command) ? null : before;
    }

    // Save only on a deliberate settings action, and restore the captured
    // registration if saving preferences fails. Never undo a concurrent edit.
    internal static async Task ApplyAsync(ILoginEntryStore store, LoginEntry? before, LoginEntry? next, Func<Task> save)
    {
        if (store.Read() != before)
            throw new InvalidOperationException("Windows startup registration changed. Refresh Settings and try again.");
        bool changed = next != before;
        try
        {
            if (changed)
            {
                store.Write(next);
                if (store.Read() != next) throw new IOException("Windows did not retain the startup registration.");
            }
            await save();
        }
        catch (Exception error)
        {
            if (changed)
            {
                try
                {
                    if (store.Read() == next)
                    {
                        store.Write(before);
                        if (store.Read() != before) throw new IOException("Windows did not restore the previous startup registration.");
                    }
                }
                catch (Exception rollback)
                {
                    throw new IOException("Settings could not be saved or startup restored. Check Windows Startup Apps.", new AggregateException(error, rollback));
                }
            }
            throw;
        }
    }
}
[SupportedOSPlatform("windows")]
internal sealed class WindowsLoginEntryStore : ILoginEntryStore
{
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Name = "OuzenDesktop";

    public LoginEntry? Read()
    {
        using var key = Registry.CurrentUser.OpenSubKey(Key);
        var value = key?.GetValue(Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (value == null) return null;
        // Do not overwrite a malformed or unexpected non-command value.
        if (value is not string command)
            throw new InvalidDataException("The Windows startup entry is not a command.");
        var kind = key!.GetValueKind(Name);
        if (kind is not (RegistryValueKind.String or RegistryValueKind.ExpandString))
            throw new InvalidDataException("The Windows startup command has an unexpected type.");
        return new LoginEntry(command, kind);
    }
    public void Write(LoginEntry? entry)
    {
        if (entry == null)
        {
            using var key = Registry.CurrentUser.OpenSubKey(Key, writable: true);
            key?.DeleteValue(Name, false);
            return;
        }
        using var writable = Registry.CurrentUser.CreateSubKey(Key, writable: true)
            ?? throw new IOException("Cannot open Windows startup registration.");
        writable.SetValue(Name, entry.Command, entry.Kind);
    }
}
