using Microsoft.Win32;

namespace Ouzen;

internal sealed partial class MainWindow
{
    bool checkingRelease,queuedReleaseRefresh,queuedReleaseManual,queuedReleaseStartup;
    CancellationTokenSource? downloadCancellation;
    string shownRelease="";
    InfoBar Notice => Find<InfoBar>("UpdateNotice");

    async Task ReleaseNotice(bool manual,bool startup=false)
    {
        if(closed || downloadCancellation != null)return;
        if(!manual && (!S.B("githubUpdates",true) || vm.Safe))
        {
            Notice.IsOpen=false;shownRelease="";
            return;
        }
        if(checkingRelease)
        {
            queuedReleaseRefresh=true;
            queuedReleaseManual|=manual;
            queuedReleaseStartup|=startup;
            return;
        }
        checkingRelease=true;
        try
        {
            if(manual) Warn(L("Checking GitHub for updates…","جارٍ البحث عن تحديثات على GitHub…"),true);
            var reply=await Pipe.Ask(new Obj{{"cmd","release"},{"check",manual},{"open",startup}});
            for(int n=0;manual && !closed && reply.B("checking") && n<37;n++)
            {
                await Task.Delay(480);
                if(closed)return;
                reply=await Pipe.Ask(new Obj{{"cmd","release"}});
            }
            if(closed)return;
            if(manual && (reply.B("failed") || reply.B("checking")))throw new IOException();
            if(!manual && !S.B("githubUpdates",true))return;
            if(manual)Warn("");
            if(reply.B("available") && Version.TryParse(reply.S("latest"),out var release) && release > GitHubInstall.RunningVersion)
            {
                if(!manual && shownRelease==release.ToString())return;
                shownRelease=release.ToString();
                RecordQualityEvent("release",L("Stable update available: ","يتوفر تحديث مستقر: ")+shownRelease);
                Notice.FlowDirection=Reading;
                Notice.Title=L("Update available","تحديث جديد متوفر");
                Notice.Message="Ouzen Desktop "+shownRelease;
                ShowUpdateAction(release);
                Notice.IsOpen=true;
            }
            else if(manual||reply.B("confirmed"))
            {
                Notice.IsOpen=false;
                shownRelease="";
                if(manual)Warn(L("You have the latest version.","أنت تستخدم أحدث إصدار."),true);
            }
        }
        catch(Exception) { if(manual && !closed) Warn(L("Could not check GitHub. Check your connection and try again later.","تعذّر الاتصال بـ GitHub. تحقّق من الاتصال وحاول لاحقًا.")); }
        finally
        {
            checkingRelease=false;
            if(queuedReleaseRefresh)
            {
                bool againManual=queuedReleaseManual,againStartup=queuedReleaseStartup;
                queuedReleaseRefresh=queuedReleaseManual=queuedReleaseStartup=false;
                if(!closed)DispatcherQueue.TryEnqueue(()=>{_=ReleaseNotice(againManual,againStartup);});
            }
        }
    }

    bool RegisteredInstaller()
    {
        try
        {
            using var hive = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);
            using var entry = hive.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\OuzenDesktop");
            if (entry?.GetValue("InstallLocation") is not string registered
                || entry.GetValue("DisplayVersion") is not string version
                || !Version.TryParse(version, out var parsed) || parsed != GitHubInstall.RunningVersion)
                return false;
            var folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(AppContext.BaseDirectory));
            return Path.IsPathFullyQualified(registered)
                && string.Equals(folder, Path.TrimEndingDirectorySeparator(Path.GetFullPath(registered)), StringComparison.OrdinalIgnoreCase)
                && new[] { "Uninstall.exe", "OuzenDesktop.exe", "Ouzen.Desktop.Core.exe" }.All(n => File.Exists(Path.Combine(folder, n)));
        }
        catch (Exception) { return false; }
    }

    void ShowUpdateAction(Version version)
    {
        Notice.Title = L("Update available", "تحديث جديد متوفر");
        Notice.Message = "Ouzen Desktop " + version;
        if (!RegisteredInstaller())
        {
            Notice.Message += " · " + L("Portable or unregistered copy: update it manually in a separate folder.",
                "نسخة محمولة أو غير مسجّلة: حدّثها يدويًا في مجلد منفصل.");
            Notice.ActionButton = null;
            return;
        }
        Notice.ActionButton = Act(L("Download update", "تنزيل التحديث"), () => { _ = DownloadUpdate(version); }, true);
    }

    async Task DownloadUpdate(Version version)
    {
        if (closed || downloadCancellation != null || Program.PendingInstaller != null || !RegisteredInstaller()) return;
        using var cancel = new CancellationTokenSource();
        downloadCancellation = cancel;
        // This closes only the user-requested transfer. No background install exists.
        Windows.Foundation.TypedEventHandler<object, Microsoft.UI.Xaml.WindowEventArgs> close = (_, _) => cancel.Cancel();
        Closed += close;
        string? directory = null, file = null;
        bool handedOff = false;
        try
        {
            Notice.FlowDirection = Reading;
            Notice.IsOpen = true;
            Notice.IsClosable = false;
            Notice.Title = L("Downloading update", "جارٍ تنزيل التحديث");
            Notice.Message = L("Checking the official installer…", "جارٍ التحقق من المُثبّت الرسمي…");
            Notice.ActionButton = Act(L("Cancel download", "إلغاء التنزيل"), cancel.Cancel, true);
            var candidate = await GitHubInstall.LatestInstaller(version, cancel.Token);
            directory = Path.Combine(Path.GetTempPath(), "OuzenUpdate-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var progress = new Progress<int>(percent =>
            {
                if (!closed && downloadCancellation == cancel)
                    Notice.Message = $"{percent}% · Ouzen Desktop {candidate.Version}";
            });
            file = await GitHubInstall.Download(candidate, directory, progress, cancel.Token);
            // Preserve Windows' normal downloaded-file protection (including SmartScreen).
            await File.WriteAllTextAsync(file + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n", cancel.Token);
            if (closed) return;
            Notice.Message = L("Download verified. Nothing has been installed.", "تم التحقق من التنزيل. لم يُثبّت شيء بعد.");
            Notice.ActionButton = null;
            var content = Stack();
            content.Children.Add(Hint(L(
                "The file matches GitHub’s SHA-256. Windows may still warn if the publisher has not signed it.",
                "الملف يطابق بصمة SHA-256 على GitHub. قد يعرض ويندوز تنبيهًا إذا لم يوقّعه الناشر.")));
            content.Children.Add(Hint(L(
                "Continue to close Ouzen, restore temporary Windows settings, and open its standard installer. Keep the existing installation folder when prompted.",
                "تابع لإغلاق أوزن واستعادة إعدادات ويندوز المؤقتة ثم فتح المُثبّت المعتاد. اختر مجلد التثبيت الحالي عند الطلب.")));
            if (!await Dialog("Ouzen Desktop " + candidate.Version, content, L("Open installer", "فتح المُثبّت"))
                || closed || !RegisteredInstaller()) return;
            // WinUI returns control to Program.Main only after its own window has closed.
            // The engine's authenticated exit leaves still wallpapers and restores temporary Windows appearance.
            var installer = file;
            var staging = directory;
            var failure = L("The installer could not start. Reopen Ouzen to retry.", "تعذّر فتح المُثبّت. أعد فتح أوزن وحاول مجددًا.");
            Program.PendingInstaller = () => Program.StartVerifiedInstaller(installer, staging, candidate, failure);
            try
            {
                willExit = true;
                await Pipe.Ask(new() { { "cmd", "exit" } });
                handedOff = true;
                if (!closed) Close();
            }
            catch
            {
                // On a rejected exit, never try to force-close another component.
                Program.PendingInstaller = null;
                willExit = false;
                throw;
            }
        }
        catch (OperationCanceledException)
        {
            if (!closed) Warn(cancel.IsCancellationRequested
                ? L("Download cancelled.", "أُلغي التنزيل.")
                : L("The download timed out. Try again.", "انتهت مهلة التنزيل. حاول مرة أخرى."), true);
        }
        catch (Exception ex)
        {
            Program.Log("Update stopped: " + ex.GetType().Name);
            if (!closed) Warn(L(
                "Could not verify or prepare the update. No installer was started. Check for the latest release and try again.",
                "تعذّر التحقق من التحديث أو تجهيزه. لم يُشغّل المُثبّت. تحقّق من أحدث إصدار وحاول مرة أخرى."));
        }
        finally
        {
            Closed -= close;
            downloadCancellation = null;
            if (!handedOff) Program.CleanUpdateFile(file, directory);
            if (!closed)
            {
                Notice.IsClosable = true;
                ShowUpdateAction(version);
            }
        }
    }
}
