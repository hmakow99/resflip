using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

// Run the normal templates, bindings and dispatcher on synthetic controls. No display or profile writes.
static class ButtonTests {
    sealed class Sample : Button {
        public void Press(bool pressed) {IsPressed=pressed;}
    }
    static void Wait(int ms) {
        var frame=new DispatcherFrame();
        var timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(ms)};
        timer.Tick+=(s,e)=>{timer.Stop();frame.Continue=false;};
        timer.Start();
        Dispatcher.PushFrame(frame);
    }
    static double Scale(Button button) {
        var face=(FrameworkElement)button.Template.FindName("face",button);
        return face.RenderTransform.Value.M11;
    }
    public static void AfterAuto(Window window) {
        window.ShowActivated=false;
        window.ShowInTaskbar=false;
        window.WindowStartupLocation=WindowStartupLocation.Manual;
        window.Left=window.Top=-20000;
        var toggle=(CheckBox)window.FindName("Auto");
        var names=new[]{"Add","Browse","Save","Test","Refresh","Delete"};
        try {
            window.Show();
            Wait(350);
            using(var log=new StreamWriter("bin/auto-tests.txt")) {
                log.AutoFlush=true;
                for(int pass=0;pass<3;pass++) {
                    if(pass>0) {
                        toggle.IsChecked=!toggle.IsChecked;
                        toggle.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                    }
                    Wait(650);
                    foreach(var name in names) Motion.Hover((Button)window.FindName(name),true);
                    Wait(55);
                    bool intermediate=true;
                    foreach(var name in names) {
                        var button=(Button)window.FindName(name);
                        var hover=(FrameworkElement)button.Template.FindName("hover",button);
                        intermediate &= hover.Opacity>0 && hover.Opacity<1;
                        log.WriteLine("Auto {0}, {1} opacity {2:F3} enabled {3}",toggle.IsChecked,name,hover.Opacity,button.IsEnabled);
                    }
                    if(SystemParameters.ClientAreaAnimation && !intermediate) throw new Exception("Auto transition "+pass);
                    Wait(200);
                    foreach(var name in names) Motion.Hover((Button)window.FindName(name),false);
                    Wait(300);
                }
            }
        } finally {window.Close();}
    }
    public static void Run(Window window) {
        var panel=new StackPanel {Margin=new Thickness(25)};
        window.Content=panel;
        window.ShowActivated=false;
        window.ShowInTaskbar=false;
        window.WindowStartupLocation=WindowStartupLocation.Manual;
        window.Left=window.Top=-20000;
        var samples=new[]{new Sample(),new Sample()};
        samples[0].Style=(Style)window.Resources["Action"];
        samples[1].Style=(Style)window.Resources[typeof(Button)];
        foreach(var button in samples) {
            button.Content="Resflip";
            button.Width=200;button.Height=44;
            panel.Children.Add(button);
            Motion.Button(button);
        }
        try {
            window.Show();
            Wait(300);
            using(var log=new StreamWriter("bin/button-tests.txt")) {
                log.WriteLine("Animations enabled: "+SystemParameters.ClientAreaAnimation);
                foreach(var button in samples) {
                    Motion.Hover(button,true);
                    Wait(300);
                    var face=(FrameworkElement)button.Template.FindName("face",button);
                    var hover=(FrameworkElement)button.Template.FindName("hover",button);
                    if(hover.Opacity!=1 || face.RenderTransform.Value.OffsetY!=-2) throw new Exception("Hover");
                    Motion.Hover(button,false);
                    double min=1;
                    int count=0;
                    EventHandler sample=(s,e)=>{
                        double x=Scale(button);
                        if(x<1 && x>.935) count++;
                        min=Math.Min(min,x);
                    };
                    CompositionTarget.Rendering+=sample;
                    button.Press(true);
                    Wait(15);
                    button.Press(false);
                    Wait(350);
                    if(hover.Opacity!=0 || face.RenderTransform.Value.OffsetY!=0) throw new Exception("Hover exit");
                    CompositionTarget.Rendering-=sample;
                    log.WriteLine("Min scale {0:F4}, intermediate frames {1}, final {2:F4}",min,count,Scale(button));
                    if(Scale(button)!=1 || (SystemParameters.ClientAreaAnimation && (count<1 || min>=.97)))
                        throw new Exception("Button transition");
                    for(int i=0;i<4;i++){button.Press(true);Wait(20);button.Press(false);Wait(20);}
                    Wait(350);
                    if(Scale(button)!=1) throw new Exception("Repeated press");
                }
            }
        } finally {window.Close();}
    }
}
