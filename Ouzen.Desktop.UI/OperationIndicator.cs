using Microsoft.UI.Xaml.Automation;
namespace Ouzen;
internal sealed partial class MainWindow
{
    DispatcherTimer? operationIndicatorTimer;
    void ArmOperationIndicator()
    {
        if(closed||modal||!ready)return;
        if(operationIndicatorTimer==null)
        {
            operationIndicatorTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(180)};
            operationIndicatorTimer.Tick+=(_,_)=>{
                operationIndicatorTimer.Stop();
                if(closed||modal||!busy)return;
                var marker=Find<Border>("OperationIndicator");
                var ring=Find<ProgressRing>("OperationSpinner");
                var text=Find<TextBlock>("OperationLabel");
                marker.Background=Brush(elevated);marker.BorderBrush=Brush(border);
                text.Text=L("Working…","جارٍ العمل…");
                text.Foreground=Brush(fg);text.FontFamily=InterfaceFont;
                AutomationProperties.SetName(text,text.Text);
                ring.IsActive=IsMotionAllowed;
                ring.Visibility=IsMotionAllowed?Visibility.Visible:Visibility.Collapsed;
                marker.Visibility=Visibility.Visible;
            };
            Closed+=(_,_)=>operationIndicatorTimer.Stop();
        }
        operationIndicatorTimer.Stop();operationIndicatorTimer.Start();
    }
    void HideOperationIndicator()
    {
        operationIndicatorTimer?.Stop();
        if(closed)return;
        Find<Border>("OperationIndicator").Visibility=Visibility.Collapsed;
        Find<ProgressRing>("OperationSpinner").IsActive=false;
    }
}
