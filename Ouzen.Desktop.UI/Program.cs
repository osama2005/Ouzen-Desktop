using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System.Runtime.InteropServices;

namespace Ouzen;

internal static class Program
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern int MessageBox(IntPtr h, string msg, string title, int flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string? cls, string? title);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int mode);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string message);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, nint w, nint l);
    internal static readonly string[] Pages = ["home", "walls", "widgets", "dock", "groups", "themes", "personal", "profiles", "monitor", "settings", "about", "files"];
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h, out int pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] static extern bool IsIconic(nint h);
    [DllImport("Microsoft.WindowsAppRuntime.dll", ExactSpelling = true)]
    static extern int WindowsAppRuntime_EnsureIsLoaded();
    internal static uint ReleaseMessage { get; private set; }
    internal static uint NavMessage
    {
        get; private set;
    }
    internal static bool Launched
    {
        get; private set;
    }
    static string? eventName;
    internal static bool Supervised => eventName != null;
    static int exitCode;
    internal static Action? PendingInstaller;

    internal static void CleanUpdateFile(string? file, string? directory)
    {
        try { if (file is not null) File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        try { if (directory is not null) Directory.Delete(directory, false); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    internal static void StartVerifiedInstaller(string file, string directory, GitHubInstall.Candidate candidate, string failure)
    {
        try
        {
            long until = Environment.TickCount64 + 15_000;
            while (FindWindow("Ouzen.Desktop.Engine", null) != 0
                || FindWindow("Ouzen.Desktop.Quick", null) != 0
                || FindWindow(null, "Ouzen Desktop") != 0
                || File.Exists(Path.Combine(Library.Root, "running.lock")))
            {
                if (Environment.TickCount64 >= until) throw new IOException("Ouzen did not shut down gracefully.");
                Thread.Sleep(100);
            }
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            using var payload = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
            GitHubInstall.Verify(payload, candidate, deadline.Token).GetAwaiter().GetResult();
            // No arguments, no elevation request, no suppressed warning or installer UI.
            using var setup = Process.Start(new ProcessStartInfo { FileName = file, WorkingDirectory = directory, UseShellExecute = true })
                ?? throw new IOException("Installer start was not confirmed.");
        }
        catch (Exception error)
        {
            Log("Installer handoff failed: " + error.GetType().Name);
            CleanUpdateFile(file, directory);
            MessageBox(0, failure, "Ouzen Desktop", 16);
        }
    }
    static readonly object logGate = new();
    internal static void Log(string note)
    {
        try
        {
            lock (logGate)
            {
                Directory.CreateDirectory(Library.Root);
                var f = Path.Combine(Library.Root, "ui.log");
                if (File.Exists(f) && new FileInfo(f).Length > 524288)
                    File.Move(f, f + ".old", true);
                File.AppendAllText(f, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {note}\n");
            }
        }
        catch { }
    }
    public static void Error(Exception error)
    {
        exitCode = 1;
        Log(error.ToString());
        if (eventName == null || Launched)
            MessageBox(0, error.Message, "Ouzen Desktop", 16);
    }
    internal static bool Ready()
    {
        if (Launched)
            return true;
        if (eventName != null)
        {
            if (!EventWaitHandle.TryOpenExisting(eventName, out var ev))
            {
                Log("Launcher closed before readiness.");
                return false;
            }
            using (ev)
                ev.Set();
        }
        Launched = true;
        Log("Interface ready");
        return true;
    }
    static bool ActivateExisting(int route)
    {
        for (int i = 0; i < 40; i++)
        {
            nint h = FindWindow(null, "Ouzen Desktop");
            if (h != 0 && IsWindowVisible(h) && GetWindowThreadProcessId(h, out var pid) != 0)
            {
                using var other = Process.GetProcessById(pid);
                if (!string.Equals(other.MainModule?.FileName, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase))
                    return false;
                if (IsIconic(h))
                    ShowWindow(h, 9);
                SetForegroundWindow(h);
                if (route >= 0 && NavMessage != 0)
                    PostMessage(h, NavMessage, route, 0);
                return Ready();
            }
            Thread.Sleep(75);
        }
        return false;
    }
    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            var token = args.FirstOrDefault(a => a.StartsWith("--ready=", StringComparison.Ordinal))?[8..];
            if (token is { Length: > 0 and < 48 } && token.All(c => char.IsAsciiDigit(c) || c == '.'))
                eventName = @"Local\Ouzen.Desktop.Ready." + token;
            Log("1.10.0 x64 managed entry");
            AppDomain.CurrentDomain.UnhandledException += (_, e) => Log("Fatal " + e.ExceptionObject);
            ReleaseMessage = RegisterWindowMessage("Ouzen.Desktop.ReleaseChanged.1");
            NavMessage = RegisterWindowMessage("Ouzen.Desktop.Navigate.1");
            using var single = new Mutex(true, @"Local\Ouzen.Desktop.UI.1", out bool fresh);
            var route = Array.IndexOf(Pages, args.FirstOrDefault());
            if (!fresh)
            {
                if (ActivateExisting(route))
                    return 0;
                throw new InvalidOperationException("Another Ouzen interface is starting or belongs to another installation.");
            }
            Environment.SetEnvironmentVariable("MICROSOFT_WINDOWSAPPRUNTIME_BASE_DIRECTORY", AppContext.BaseDirectory);
            Environment.SetEnvironmentVariable("MICROSOFT_WINDOWSAPPRUNTIME_BASE_DIRECTORY_PID", Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
            Marshal.ThrowExceptionForHR(WindowsAppRuntime_EnsureIsLoaded());
            Log("App runtime loaded");
            RunXaml(route < 0 ? "home" : Pages[route]);
            var handoff = PendingInstaller;
            PendingInstaller = null;
            handoff?.Invoke();
            GC.KeepAlive(single);
            return exitCode;
        }
        catch (Exception error) { Error(error); return 1; }
    }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void RunXaml(string route)
    {
        WinRT.ComWrappersSupport.InitializeComWrappers();
        App? application = null;
        Application.Start(_ =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            Log("Starting XAML");
            try { application = new App(route); }
            catch (Exception e) { Log("XAML initialization " + e); throw; }
        });
        GC.KeepAlive(application);
    }
}
public sealed partial class App : Application
{
    readonly string route;
    MainWindow? window;
    internal App(string page)
    {
        route = page;
        UnhandledException += (_, args) => Program.Error(args.Exception);
        Program.Log("Loading application resources");
        InitializeComponent();
        Program.Log("Application resources ready");
    }
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            Program.Log("Creating main window");
            window = new MainWindow(route);
            window.Activate();
        }
        catch (Exception ex) { Program.Error(ex); Exit(); }
    }
}
