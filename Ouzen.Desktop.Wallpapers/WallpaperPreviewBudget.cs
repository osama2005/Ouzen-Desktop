namespace Ouzen;
internal static class WallpaperPreviewBudget
{
    // The common image helper requests twice its width hint in pixels.
    // Stable 260 DIP for a generated thumbnail requests 520 pixels, below
    // the 600-pixel in-memory cache limit. Originals remain independently
    // bounded and are not retained in that generated-thumbnail cache.
    internal static double RequestWidth(bool generated,double height,double renderedWidth,bool detail)
    {
        if(generated)return 260;
        double demand=double.IsNaN(renderedWidth)?height*1.25:renderedWidth;
        if(!double.IsFinite(demand))demand=300;
        return Math.Clamp(demand,48,detail?650:300);
    }
}
