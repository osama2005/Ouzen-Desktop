using System;
using System.Collections.Generic;
using System.Linq;
namespace Ouzen;

// Logical DIP geometry shared by the managed stage and its deterministic tests.
internal static class WidgetLayoutLogic
{
    internal readonly record struct Box(double X,double Y,double W,double H)
    {
        internal double Right=>X+W;
        internal double Bottom=>Y+H;
    }
    internal readonly record struct Placement(double X,double Y,double? GuideX,double? GuideY,double Overlap);
    internal readonly record struct Preset(int Width,int Height,int X,int Y);
    internal static bool SquareFace(string type)
    {
        if(CollectionWidgetDesigns.Is(type)){var d=CollectionWidgetDesigns.Size(type);return d.width==d.height;}
        return type is "analog" or "compass" or "yearprogress" or "rings" or "waves" or "dial" or
            "cells" or "orbit" or "water" or "focus" or "instrument" or "glassfocus" or "arabic_date" or "arabic_month";
    }
    internal static int MinimumPresetShort(string type)
    {
        if(CollectionWidgetDesigns.Weather(type)||type is "weather" or "forecast" or "weeklyweather" or "soft_media_tile" or "soft_shortcuts" or "ref_week_ribbon")return 88;
        if(type is "calendar" or "planner" or "notes" or "todo" or "agenda" or "appointments" or
            "worldcities" or "launchergroup" or "composition" or "arabic_month" or "arabic_prayer" or "ref_reactive_disc" or "ref_liquid_audio" or "ref_water_color" or "ref_ram_grid" or "yearprogress" or "soft_resource_dial")return 144;
        return 70;
    }
    internal static Preset? SizePreset(string type,int slots,int gap,int workWidth,int workHeight,int oldWidth,int oldHeight,int x,int y,bool automatic,bool locked)
    {
        if(slots is <1 or >3||workWidth<=0||workHeight<=0||oldWidth<96||oldHeight<52)return null;
        int size=112*slots+Math.Clamp(gap,0,64)*(slots-1),width=size,height=size;
        if(!SquareFace(type))
        {
            if(oldWidth>=oldHeight)height=(size*oldHeight+oldWidth/2)/oldWidth;
            else width=(size*oldWidth+oldHeight/2)/oldHeight;
        }
        if(width<96||height<52||Math.Min(width,height)<MinimumPresetShort(type)||width>workWidth||height>workHeight)return null;
        if(automatic)return new(width,height,x,y);
        int nx=Math.Clamp(x,0,workWidth-width),ny=Math.Clamp(y,0,workHeight-height);
        return locked&&(nx!=x||ny!=y)?null:new(width,height,nx,ny);
    }
    internal static int Columns(double width)=>width>=920?4:width>=660?3:width>=410?2:1;
    internal static double PreviewHeight(double width,int columns)=>Math.Clamp((width-Math.Max(0,columns-1)*10)/Math.Max(1,columns)*.48,86,122);
    internal static double Overlap(Box a,Box b)=>Math.Max(0,Math.Min(a.Right,b.Right)-Math.Max(a.X,b.X))*Math.Max(0,Math.Min(a.Bottom,b.Bottom)-Math.Max(a.Y,b.Y));
    internal static Placement Align(Box raw,double width,double height,IReadOnlyList<Box> others,bool grid,bool smart,double gap)
    {
        double Clamp(double x,double max,double size)=>Math.Clamp(x,0,Math.Max(0,max-size));
        double Cost(double x,double y)=>others.Sum(b=>Overlap(new Box(x,y,raw.W,raw.H),b));
        double x=Clamp(raw.X,width,raw.W),y=Clamp(raw.Y,height,raw.H);
        double gx=grid?Clamp(Math.Round(x/8)*8,width,raw.W):x,gy=grid?Clamp(Math.Round(y/8)*8,height,raw.H):y;
        if(Cost(gx,gy)>Cost(x,y)){gx=x;gy=y;}
        var best=new Placement(gx,gy,null,null,Cost(gx,gy));int bestGuides=0;double bestDistance=0;
        if(!smart)return best;
        List<(double pos,double? guide)> Axis(double pos,double baseline,double extent,double limit,bool horizontal)
        {
            var list=new List<(double pos,double? guide)>{(baseline,null)};
            void Add(double target,double anchor)
            {
                double p=target-anchor;
                if(p<0||p+extent>limit||Math.Abs(p-pos)>10||list.Skip(1).Any(v=>Math.Abs(v.pos-p)<.001))return;
                list.Add((p,target));
            }
            Add(0,0);Add(limit,extent);Add(limit/2,extent/2);
            foreach(var b in others)
            {
                double a=horizontal?b.X:b.Y,z=horizontal?b.Right:b.Bottom;
                Add(a,0);Add(z,extent);Add((a+z)/2,extent/2);Add(a-gap,extent);Add(z+gap,0);
            }
            return list.Take(1).Concat(list.Skip(1).OrderBy(v=>Math.Abs(v.pos-pos)).Take(6)).ToList();
        }
        foreach(var a in Axis(x,gx,raw.W,width,true))foreach(var b in Axis(y,gy,raw.H,height,false))
        {
            double cost=Cost(a.pos,b.pos),distance=Math.Abs(a.pos-x)+Math.Abs(b.pos-y);
            int guides=(a.guide.HasValue?1:0)+(b.guide.HasValue?1:0);
            if(cost<best.Overlap-.001||(Math.Abs(cost-best.Overlap)<.001&&(guides>bestGuides||guides==bestGuides&&distance<bestDistance)))
            {
                best=new(a.pos,b.pos,a.guide,b.guide,cost);bestGuides=guides;bestDistance=distance;
            }
        }
        return best;
    }
}
