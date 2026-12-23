namespace Ouzen;

internal sealed class SessionClipboard
{
    public const int MaxItems=12, MaxChars=2048;
    internal sealed record Entry(Guid Id,string Text,bool Pinned);
    readonly List<Entry> entries=[];
    public bool Enabled {get;private set;}
    public IReadOnlyList<Entry> Entries => entries;
    public void Enable()=>Enabled=true;
    public void Disable(){Enabled=false;entries.Clear();}
    public void Clear()=>entries.Clear();
    public bool Add(string text)
    {
        if(!Enabled || string.IsNullOrWhiteSpace(text)||text.Length>MaxChars||text.Contains('\0'))return false;
        var existing=entries.FindIndex(x=>x.Text==text);
        if(existing>=0){var e=entries[existing];entries.RemoveAt(existing);entries.Insert(0,e);return true;}
        if(entries.Count==MaxItems){var i=entries.FindLastIndex(x=>!x.Pinned);if(i<0)return false;entries.RemoveAt(i);}
        entries.Insert(0,new(Guid.NewGuid(),text,false));return true;
    }
    public void Pin(Guid id){var i=entries.FindIndex(x=>x.Id==id);if(i>=0)entries[i]=entries[i] with {Pinned=!entries[i].Pinned};}
    public void Remove(Guid id)=>entries.RemoveAll(x=>x.Id==id);
}

internal sealed class QuickFocusSession
{
    readonly Func<TimeSpan> now;
    TimeSpan end,paused;
    public bool Running {get;private set;}
    public bool Quiet {get;private set;}
    public QuickFocusSession(Func<TimeSpan>? clock=null)=>now=clock??(()=>TimeSpan.FromSeconds((double)System.Diagnostics.Stopwatch.GetTimestamp()/System.Diagnostics.Stopwatch.Frequency));
    public TimeSpan Remaining=>Running?Max(end-now()):paused;
    static TimeSpan Max(TimeSpan v)=>v>TimeSpan.Zero?v:TimeSpan.Zero;
    public bool QuietActive=>Quiet&&Running&&Remaining>TimeSpan.Zero;
    public void Start(int minutes,bool quiet){if(minutes<1||minutes>180)throw new ArgumentOutOfRangeException(nameof(minutes));paused=TimeSpan.FromMinutes(minutes);Quiet=quiet;Resume();}
    public void Resume(){if(paused<=TimeSpan.Zero)return;end=now()+paused;Running=true;}
    public void Pause(){paused=Remaining;Running=false;}
    public void Stop(){Running=false;paused=TimeSpan.Zero;Quiet=false;}
    public bool FinishIfDue(){if(!Running||Remaining>TimeSpan.Zero)return false;Stop();return true;}
}

internal static class QuickTaskLines
{
    // WinUI TextBox is RichEdit-backed and may expose CR line endings even
    // when assigned LF. The shared native widget model expects LF separators.
    public static string Normalize(string input)=>input.Replace("\r\n","\n",StringComparison.Ordinal).Replace('\r','\n');
    public static int Count(string input)=>Normalize(input).Split('\n').Length;
    public static string Toggle(string input,int line)
    {
        input=Normalize(input);
        var rows=input.Split('\n');if(line<0||line>=rows.Length||string.IsNullOrWhiteSpace(rows[line]))return input;
        rows[line]=rows[line].StartsWith("[x] ",StringComparison.Ordinal)?rows[line][4..]:"[x] "+rows[line];
        return string.Join('\n',rows);
    }
}
