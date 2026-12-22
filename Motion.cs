using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;

static class Motion {
    static bool Enabled {get {return SystemParameters.ClientAreaAnimation;}}

    // Commit the final value immediately. A reversal starts at the currently drawn value.
    static AnimationClock Tween(IAnimatable target,DependencyProperty property,double end,int ms,bool animate) {
        var obj=(DependencyObject)target;
        double start=(double)obj.GetValue(property);
        obj.SetValue(property,end);
        if(!animate || !Enabled || start==end) {
            target.BeginAnimation(property,null);
            return null;
        }
        var animation=new DoubleAnimation(start,end,TimeSpan.FromMilliseconds(ms)) {
            EasingFunction=new QuadraticEase {EasingMode=EasingMode.EaseOut},
            FillBehavior=FillBehavior.Stop
        };
        var clock=animation.CreateClock();
        target.ApplyAnimationClock(property,clock);
        // Let WPF start on the next render. The previous frame may predate a long idle period.
        return clock;
    }
    public static void Fade(UIElement view,double opacity) {
        Tween(view,UIElement.OpacityProperty,opacity,155,view.IsVisible);
    }
    public static void Reveal(FrameworkElement view) {
        if(!Enabled || !view.IsVisible) return;
        var slide=new TranslateTransform(0,5);
        view.RenderTransform=slide;
        Tween(slide,TranslateTransform.YProperty,0,180,true);
        view.Opacity=.65;
        Fade(view,1);
    }
    static FrameworkElement Part(Control c,string name) {
        return c.Template==null?null:c.Template.FindName(name,c) as FrameworkElement;
    }
    static TransformGroup Layers(FrameworkElement face) {
        var group=face.RenderTransform as TransformGroup;
        if(group==null || group.IsFrozen) {
            group=new TransformGroup();
            group.Children.Add(new ScaleTransform());
            group.Children.Add(new TranslateTransform());
            face.RenderTransform=group;
        }
        return group;
    }
    // A very quick click can start and end between two rendered frames.
    // Finish a short compression before releasing even in that case.
    static void PressAxis(ScaleTransform scale,DependencyProperty axis,double depth,bool down,bool animate) {
        double start=(double)scale.GetValue(axis);
        if(down || !animate || !Enabled || start<=depth+.01) {
            Tween(scale,axis,down?depth:1,down?90:205,animate);
            return;
        }
        var ease=new QuadraticEase {EasingMode=EasingMode.EaseOut};
        var release=new DoubleAnimationUsingKeyFrames {FillBehavior=FillBehavior.Stop};
        release.KeyFrames.Add(new LinearDoubleKeyFrame(start,TimeSpan.Zero));
        release.KeyFrames.Add(new EasingDoubleKeyFrame(depth,TimeSpan.FromMilliseconds(45),ease));
        release.KeyFrames.Add(new EasingDoubleKeyFrame(1,TimeSpan.FromMilliseconds(245),ease));
        scale.SetValue(axis,1.0);
        scale.BeginAnimation(axis,release);
    }
    static readonly DependencyProperty Pressed=DependencyProperty.RegisterAttached(
        "Pressed",typeof(bool),typeof(Motion),new PropertyMetadata(false,(obj,e)=>{
            var button=(Button)obj;
            var face=Part(button,"face");
            if(face==null) return;
            var scale=(ScaleTransform)Layers(face).Children[0];
            bool down=(bool)e.NewValue;
            PressAxis(scale,ScaleTransform.ScaleXProperty,.935,down,button.IsVisible);
            PressAxis(scale,ScaleTransform.ScaleYProperty,.90,down,button.IsVisible);
        }));
    internal static void Hover(Button button,bool over) {
        var surface=Part(button,"hover");
        if(surface==null) return;
        var lift=(TranslateTransform)Layers(Part(button,"face")).Children[1];
        Tween(lift,TranslateTransform.YProperty,over?-2:0,175,button.IsVisible);
        Fade(surface,over?1:0);
    }
    public static void Button(Button button) {
        button.SetBinding(Pressed,new Binding("IsPressed") {Source=button,Mode=BindingMode.OneWay});
        button.MouseEnter+=(s,e)=>Hover(button,button.IsEnabled);
        button.MouseLeave+=(s,e)=>Hover(button,false);
        button.IsEnabledChanged+=(s,e)=>Hover(button,button.IsMouseOver && button.IsEnabled);
    }
    public static void Field(Control field) {
        var combo=field as ComboBox;
        Action update=()=>{
            var ring=Part(field,"ring");
            if(ring==null) return;
            bool open=combo!=null && combo.IsDropDownOpen;
            Fade(ring,open || field.IsKeyboardFocusWithin?1:field.IsMouseOver?.55:0);
        };
        field.MouseEnter+=(s,e)=>update();
        field.MouseLeave+=(s,e)=>update();
        field.IsKeyboardFocusWithinChanged+=(s,e)=>update();
        if(combo!=null) {
            combo.DropDownOpened+=(s,e)=>update();
            combo.DropDownClosed+=(s,e)=>update();
        }
    }
    public static void SelfTest() {
        var slide=new TranslateTransform();
        // Advance the actual WPF clocks without depending on a visible desktop or wall time.
        AnimationClock clock=null;
        foreach(double end in new double[]{16,0,16,0}) {
            double before=slide.X;
            clock=Tween(slide,TranslateTransform.XProperty,end,155,true);
            if(!Enabled) {
                if(slide.X!=end) throw new Exception("Reduced motion");
                continue;
            }
            clock.Controller.SeekAlignedToLastTick(TimeSpan.Zero,TimeSeekOrigin.BeginTime);
            if(Math.Abs(slide.X-before)>.01) throw new Exception("Motion reversal");
            clock.Controller.SeekAlignedToLastTick(TimeSpan.FromMilliseconds(55),TimeSeekOrigin.BeginTime);
            if(slide.X<=Math.Min(before,end) || slide.X>=Math.Max(before,end))
                throw new Exception("No intermediate frame");
        }
        if(clock!=null) clock.Controller.SeekAlignedToLastTick(TimeSpan.FromMilliseconds(180),TimeSeekOrigin.BeginTime);
        if(slide.X!=0) throw new Exception("Motion end");
    }
    public static void Switch(CheckBox box) {
        Action<bool> update=animate=>{
            var dot=Part(box,"dot");
            if(dot==null) return;
            var slide=dot.RenderTransform as TranslateTransform;
            if(slide==null || slide.IsFrozen) dot.RenderTransform=slide=new TranslateTransform();
            bool on=box.IsChecked==true;
            Tween(slide,TranslateTransform.XProperty,on?16:0,155,animate);
            Tween(Part(box,"onTrack"),UIElement.OpacityProperty,on?1:0,155,animate);
            Tween(Part(box,"onDot"),UIElement.OpacityProperty,on?1:0,155,animate);
        };
        box.Loaded+=(s,e)=>update(false);
        box.Checked+=(s,e)=>update(box.IsVisible);
        box.Unchecked+=(s,e)=>update(box.IsVisible);
        box.ApplyTemplate();
        update(false);
    }
}
