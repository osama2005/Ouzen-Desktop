using System.Globalization;
namespace Ouzen;

internal static class VisualDesignLogic
{
    internal static (float X,float Y,int Duration,int Fade) Page(bool rtl)=>(rtl?12f:-12f,5f,210,195);
    // A bounded overshoot, clipped to the physical track where possible.
    // StartingValue in Composition preserves continuity during rapid clicks.
    internal static float WaveOvershoot(double previous,double target,double width,double trackWidth)
    {
        if(!double.IsFinite(previous)||!double.IsFinite(target)||!double.IsFinite(width)||!double.IsFinite(trackWidth))return (float)target;
        double distance=target-previous;
        double overshoot=Math.Sign(distance)*Math.Min(6,Math.Abs(distance)*.055);
        double candidate=target+overshoot;
        // The curved tail can intentionally overhang the first/last tab.
        // Never worsen that intentional overhang during the overshoot.
        candidate=Math.Clamp(candidate,Math.Min(0,target),Math.Max(target,Math.Max(0,trackWidth-width)));
        return (float)candidate;
    }
    internal readonly record struct NavigationMetrics(double Gap,double ButtonWidth,double LabelWidth);
    // Account for both rail insets, the track padding and all inter-button gaps.
    // A wider accessibility scale keeps the minimum readable capsule; the
    // existing horizontal ScrollViewer keeps every route accessible on narrow screens.
    internal static NavigationMetrics Navigation(double width,double outside,int slots,bool compactIcons,
        bool compactDensity,double scale,int iconPercent)
    {
        width=double.IsFinite(width)?Math.Max(0,width):0;
        outside=double.IsFinite(outside)?Math.Clamp(outside,0,32):8;
        slots=Math.Clamp(slots,1,32);
        scale=double.IsFinite(scale)?Math.Clamp(scale,.85,1.35):1;
        iconPercent=Math.Clamp(iconPercent,85,130);
        double gap=compactDensity?4:width<1080?5:8;
        double icon=18*iconPercent/100d;
        if(compactIcons)return new(gap,Math.Clamp(Math.Ceiling(icon+22),44,50),0);
        double min=Math.Clamp(Math.Ceiling(92+28*(scale-1)+Math.Max(0,iconPercent-100)*.18),88,116);
        double available=(width-2*outside-22-(slots-1)*gap)/slots;
        double button=Math.Floor(Math.Clamp(available,min,178));
        return new(gap,button,Math.Max(24,button-icon-22));
    }
    internal static int SettingsGroup(string id)=>id switch
    {
        "general" or "appearance" or "accessibility" or "shortcuts"=>0,
        "performance" or "displays" or "storage" or "advanced"=>1,
        "updates" or "notifications" or "changelog"=>2,
        _=>3
    };
    internal static int[] SettingsOrder(IReadOnlyList<string> ids)
    {
        string[] preferred=["general","appearance","accessibility","shortcuts",
            "performance","displays","storage","advanced","updates","notifications","changelog"];
        return Enumerable.Range(0,ids.Count).OrderBy(i=>{
            int position=Array.IndexOf(preferred,ids[i]);
            return position<0?preferred.Length+i:position;
        }).ToArray();
    }
    internal static bool UseHorizontalSectionMenu(double availableWidth)
        => !double.IsFinite(availableWidth)||availableWidth<900;

    // Glow is decorative only. The palette and selected capsule fill never
    // change when a user chooses an independent illumination color.
    internal static string NeonColor(string choice,string palette)=>choice switch
    {
        "lime"=>"#E8FF39","blue"=>"#45B7FF","violet"=>"#A98CFF","teal"=>"#33E6C4",
        _=>Hex(palette)?palette:"#E8FF39"
    };
    internal static double NeonStrength(bool enabled,int intensity,bool light,bool blocked)
        => !enabled||blocked?0:Math.Clamp(intensity,0,100)/100d*(light ? .35 : 1);
    internal readonly record struct WaveLayout(double X,double Width,double Tail);
    // Single tapered tail in the physical navigation track. Reserve the
    // outline inset, then shorten the trail rather than crossing an edge.
    internal static WaveLayout NeonWaveLayout(double left,double width,double track,bool rtl)
    {
        if(!double.IsFinite(left)||!double.IsFinite(width)||!double.IsFinite(track)||
            width<=0||track<=0)return new(0,4,0);
        left=Math.Clamp(left,0,track);width=Math.Min(width,track-left);
        var leading=Math.Min(2,left);
        var trailing=Math.Min(2,Math.Max(0,track-left-width));
        double free=rtl?left-leading:track-left-width-trailing;
        double tail=Math.Min(Math.Max(0,free),Math.Clamp(width*.70,28,92));
        return new(left-leading-(rtl?tail:0),width+leading+trailing+tail,tail);
    }
    internal static int Spacing(string preference,int fallback)=>preference switch{"tight"=>8,"regular"=>14,"relaxed"=>20,_=>fallback};
    internal static int CardRadius(string preference,int fallback)=>preference switch{"square"=>8,"rounded"=>17,"soft"=>24,_=>fallback};
    static bool Hex(string value)=>value.Length==7&&value[0]=='#'&&value.Skip(1).All(Uri.IsHexDigit);
    static (int R,int G,int B) Parse(string value)
    {
        int n=int.Parse(value.AsSpan(1),NumberStyles.HexNumber,CultureInfo.InvariantCulture);
        return (n>>16&255,n>>8&255,n&255);
    }
    internal static string Mix(string from,string to,double amount)
    {
        var x=Parse(from);var y=Parse(to);
        int C(int a,int b)=>(int)Math.Round(a+(b-a)*amount);
        return $"#{C(x.R,y.R):X2}{C(x.G,y.G):X2}{C(x.B,y.B):X2}";
    }
    internal static double Contrast(string x,string y)
    {
        double L(string value)
        {
            var c=Parse(value);
            static double F(int n){double d=n/255d;return d<=.04045?d/12.92:Math.Pow((d+.055)/1.055,2.4);}
            return .2126*F(c.R)+.7152*F(c.G)+.0722*F(c.B);
        }
        double a=L(x),b=L(y);return (Math.Max(a,b)+.05)/(Math.Min(a,b)+.05);
    }
    // Dominant opaque local sample. No image paths, metadata or pixels retained.
    internal static string DominantBgra(byte[] pixels)
    {
        if(pixels.Length<4||pixels.Length>48*48*4||pixels.Length%4!=0)throw new ArgumentException("Bounded BGRA sample required");
        var histogram=new Dictionary<int,(long r,long g,long b,int n)>();
        for(int i=0;i<pixels.Length;i+=4)
        {
            if(pixels[i+3]<128)continue;
            int r=pixels[i+2],g=pixels[i+1],b=pixels[i];
            int bucket=((r>>4)<<8)|((g>>4)<<4)|(b>>4);
            histogram.TryGetValue(bucket,out var value);
            histogram[bucket]=(value.r+r,value.g+g,value.b+b,value.n+1);
        }
        if(histogram.Count==0)throw new ArgumentException("No opaque pixels");
        var d=histogram.OrderByDescending(p=>p.Value.n).ThenBy(p=>p.Key).First().Value;
        return $"#{d.r/d.n:X2}{d.g/d.n:X2}{d.b/d.n:X2}";
    }
    internal readonly record struct Glass(string Start,string End,bool Tinted);
    internal static Glass TintGlass(string surface,string elevated,string sample,string background,string backdropEnd,
        string foreground,string muted,int opacity,bool gradients)
    {
        if(!Hex(surface)||!Hex(elevated))throw new ArgumentException("Valid base palette required");
        string plainEnd=gradients?Mix(surface,elevated,.24):surface;
        var baseline=new Glass(surface,plainEnd,false);
        if(!new[]{sample,background,backdropEnd,foreground,muted}.All(Hex)||opacity is <80 or >=100)return baseline;
        // Never choose a new accent/theme. Keep the user's selected text and
        // palette; blend only two decorative surface endpoints. Test the
        // resulting alpha composite on both workspace gradient endpoints.
        for(double strength=.18;strength>=.039;strength-=.04)
        {
            var a=Mix(surface,sample,strength);
            var b=gradients?Mix(plainEnd,sample,Math.Min(.24,strength+.035)):a;
            bool readable=true;
            // Bound intermediate stops as well as each endpoint. Color
            // blending is performed in the same sRGB domain as the UI brush.
            for(int i=0;i<=4&&readable;i++)
            for(int j=0;j<=4&&readable;j++)
            {
                string baseShade=Mix(background,backdropEnd,i/4d);
                string shade=Mix(a,b,j/4d);
                string composite=Mix(baseShade,shade,opacity/100d);
                readable=Contrast(foreground,composite)>=4.5&&Contrast(muted,composite)>=4.5
                    &&Contrast(foreground,shade)>=4.5&&Contrast(muted,shade)>=4.5;
            }
            if(readable)return new(a,b,true);
        }
        return baseline;
    }
}
