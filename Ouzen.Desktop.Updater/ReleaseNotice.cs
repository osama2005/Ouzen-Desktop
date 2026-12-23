namespace Ouzen;

internal sealed partial class MainWindow
{
    const string ReleaseUrl="https://github.com/osama2005/Ouzen-Desktop/releases/latest";
    bool checkingRelease;
    string shownRelease="";
    InfoBar Notice => Find<InfoBar>("UpdateNotice");

    async Task ReleaseNotice(bool manual)
    {
        if (closed || checkingRelease || (!manual && (!S.B("githubUpdates",true) || vm.Safe))) return;
        checkingRelease=true;
        try
        {
            if(manual) Warn(L("Checking GitHub for updates…","جارٍ البحث عن تحديثات على GitHub…"),true);
            var reply=await Pipe.Ask(new Obj{{"cmd","release"},{"check",manual}});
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
            if(reply.B("available") && Version.TryParse(reply.S("latest"),out var release) && release>new Version(1,2,0))
            {
                if(!manual && shownRelease==release.ToString())return;
                shownRelease=release.ToString();
                Notice.FlowDirection=Reading;
                Notice.Title=L("Update available","تحديث جديد متوفر");
                Notice.Message="Ouzen Desktop "+shownRelease;
                Notice.ActionButton=Act(L("View download","عرض التنزيل"),()=>Open(ReleaseUrl),true);
                Notice.IsOpen=true;
            }
            else if(manual)
            {
                Notice.IsOpen=false;
                Warn(L("You have the latest version.","أنت تستخدم أحدث إصدار."),true);
            }
        }
        catch(Exception) { if(manual && !closed) Warn(L("Could not check GitHub. Check your connection and try again later.","تعذّر الاتصال بـ GitHub. تحقّق من الاتصال وحاول لاحقًا.")); }
        finally {checkingRelease=false;}
    }
}
