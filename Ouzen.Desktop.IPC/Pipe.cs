using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text.Json.Nodes;
using Microsoft.Win32.SafeHandles;

namespace Ouzen;

internal static class Pipe
{
    static readonly SemaphoreSlim Gate = new(1, 1);
    static readonly string Name = $"Ouzen.Desktop.1.{WindowsIdentity.GetCurrent().User!.Value}.{Process.GetCurrentProcess().SessionId}";
    internal static readonly string Core = Path.Combine(AppContext.BaseDirectory, "Ouzen.Desktop.Core.exe");
    [DllImport("kernel32", SetLastError = true)]
    static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint pid);
    static async Task<NamedPipeClientStream> Connect(bool launch, CancellationToken token)
    {
        static NamedPipeClientStream Open() => new(".", Name, PipeDirection.InOut, PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
        var first = Open();
        try
        {
            await first.ConnectAsync(launch ? 300 : 2000, token).ConfigureAwait(false);
            return first;
        }
        catch (TimeoutException) when (launch) { first.Dispose(); }
        catch { first.Dispose(); throw; }
        using var child = Process.Start(new ProcessStartInfo(Core, "--background") { UseShellExecute = false, WorkingDirectory = AppContext.BaseDirectory })
            ?? throw new IOException("Engine did not start");
        Program.Log("Engine requested, pid " + child.Id);
        var pipe = Open();
        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
            var connected = pipe.ConnectAsync(14000, limit.Token);
            var ended = child.WaitForExitAsync(limit.Token);
            if (await Task.WhenAny(connected, ended).ConfigureAwait(false) == ended && child.HasExited && child.ExitCode != 0)
            {
                limit.Cancel();
                try
                {
                    await connected.ConfigureAwait(false);
                }
                catch (OperationCanceledException) { }
                throw new IOException($"Engine exited with code 0x{child.ExitCode:X8}");
            }
            await connected.ConfigureAwait(false);
            limit.Cancel();
            return pipe;
        }
        catch { pipe.Dispose(); throw; }
    }
    public static async Task<JsonObject> Ask(JsonObject message, bool launch = false)
    {
        await Gate.WaitAsync().ConfigureAwait(false);
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var t = timeout.Token;
            using var pipe = await Connect(launch, t).ConfigureAwait(false);
            if (!GetNamedPipeServerProcessId(pipe.SafePipeHandle, out var pid))
                throw new IOException("IPC identity");
            using var proc = Process.GetProcessById((int)pid);
            if (!string.Equals(proc.MainModule?.FileName, Core, StringComparison.OrdinalIgnoreCase))
                throw new UnauthorizedAccessException("Unexpected engine path");
            byte[] data = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(message);
            if (data.Length > 4194304)
                throw new InvalidDataException("Settings exceed 4 MiB");
            await pipe.WriteAsync(BitConverter.GetBytes(data.Length), t).ConfigureAwait(false);
            await pipe.WriteAsync(data, t).ConfigureAwait(false);
            byte[] length = new byte[4];
            await pipe.ReadExactlyAsync(length, t).ConfigureAwait(false);
            int n = BitConverter.ToInt32(length);
            if (n <= 0 || n > 8388608)
                throw new InvalidDataException("IPC frame");
            data = new byte[n];
            await pipe.ReadExactlyAsync(data, t).ConfigureAwait(false);
            await pipe.WriteAsync(new byte[] { 1 }, t).ConfigureAwait(false);
            var reply = JsonNode.Parse(data)!.AsObject();
            if (reply["error"] != null)
                throw new IOException(reply["error"]!.ToString());
            return reply;
        }
        finally { Gate.Release(); }
    }
}
