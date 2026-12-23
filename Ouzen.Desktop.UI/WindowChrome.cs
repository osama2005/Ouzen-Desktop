using Microsoft.UI.Windowing;
using Windows.UI.ViewManagement;

namespace Ouzen;

internal sealed partial class MainWindow
{
    // Caption controls remain native Windows controls, not application
    // buttons. Palette colors are optional; Windows owns focus, close hover,
    // drag, double click, restore, captions, snapping and accessibility.
    string? appliedCaptionPalette;
    AccessibilitySettings? titleAccessibility;

    void CaptionHighContrastChanged(AccessibilitySettings sender,object args)
    {
        DispatcherQueue.TryEnqueue(()=>{if(!closed)UpdateNativeTitleBar();});
    }

    void UpdateNativeTitleBar()
    {
        try
        {
            if (!AppWindowTitleBar.IsCustomizationSupported()) return;
            var titleBar=AppWindow.TitleBar;
            if(titleAccessibility==null)
            {
                var accessibility=new AccessibilitySettings();
                titleAccessibility=accessibility;
                accessibility.HighContrastChanged+=CaptionHighContrastChanged;
                Closed+=(_,_)=>accessibility.HighContrastChanged-=CaptionHighContrastChanged;
            }
            bool highContrast=titleAccessibility.HighContrast;
            string caption=Tint(Palette.Background,Palette.Surface,.34);
            string inactive=Tint(Palette.Background,Palette.Surface,.18);
            string hover=Tint(caption,Palette.Text,.16);
            string pressed=Tint(caption,Palette.Text,.24);
            // Theme colors are kept only when foreground remains legible at
            // each state. In high contrast, let the OS define every color.
            string ink=Contrast(Palette.Text,caption)>=4.5 &&
                       Contrast(Palette.Text,hover)>=4.5 &&
                       Contrast(Palette.Text,pressed)>=4.5 &&
                       Contrast(Palette.Text,inactive)>=4.5
                       ? Palette.Text : "";
            var reset=highContrast || ink.Length==0;
            var key=reset?"system":$"{caption}|{inactive}|{hover}|{pressed}|{ink}";
            if (appliedCaptionPalette==key) return;
            if (reset)
                titleBar.ResetToDefault();
            else
            {
                titleBar.BackgroundColor=Colour(caption);
                titleBar.ForegroundColor=Colour(ink);
                titleBar.InactiveBackgroundColor=Colour(inactive);
                titleBar.InactiveForegroundColor=Colour(ink);
                titleBar.ButtonBackgroundColor=Colour(caption);
                titleBar.ButtonForegroundColor=Colour(ink);
                titleBar.ButtonHoverBackgroundColor=Colour(hover);
                titleBar.ButtonHoverForegroundColor=Colour(ink);
                titleBar.ButtonPressedBackgroundColor=Colour(pressed);
                titleBar.ButtonPressedForegroundColor=Colour(ink);
                titleBar.ButtonInactiveBackgroundColor=Colour(inactive);
                titleBar.ButtonInactiveForegroundColor=Colour(ink);
            }
            appliedCaptionPalette=key;
        }
        catch (Exception ex) { Program.Log("Native title colors "+ex.Message); }
    }
}
