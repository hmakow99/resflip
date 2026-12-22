using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Markup;
using System.Xml.Serialization;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("1.0.0")]
[assembly: System.Reflection.AssemblyTitle("Resflip")]
[assembly: System.Reflection.AssemblyProduct("Resflip")]
[assembly: System.Reflection.AssemblyCompany("Vyacheslav Hmakow")]

class App : Store {
    readonly string Config;
    App(string config=null) {Config=config??ProfilesFile;}
    static string Command { get {return "\""+Forms.Application.ExecutablePath+"\" --tray";} }
    static Window CreateWindow() {
        using(var f=typeof(App).Assembly.GetManifestResourceStream("Main.xaml")) {
            var window=(Window)XamlReader.Load(f);
            foreach(string name in new[]{"Add","Delete","Test","Save","Refresh","Browse","About","CloseAbout","Email","GitHub"})
                Motion.Button((Button)window.FindName(name));
            foreach(string name in new[]{"Label","Exe","Languages"})
                Motion.Field((Control)window.FindName(name));
            foreach(string name in new[]{"Auto","Startup"})
                Motion.Switch((CheckBox)window.FindName(name));
            return window;
        }
    }
    [STAThread] static int Main(string[] args) {
        try {
            if(args.Contains("--self-test")) {
                SelfTest(args.Contains("--render"));
                if(args.Contains("--ui-test")) {
                    TestAuto();
                    ButtonTests.Run(CreateWindow());
                }
                return 0;
            }
            bool fresh;
            using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,Owner,out fresh)) {
                if(!fresh) {signal.Set();return 0;}
                var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
                var ui=new App();
                ui.Start(args.Contains("--tray"),signal);
                app.Run();
                GC.KeepAlive(ui);
            }
            return 0;
        } catch(Exception e) {
            if(args.Contains("--self-test")) File.WriteAllText("self-test-error.txt",e.ToString());
            else MessageBox.Show(e.GetBaseException().Message.TrimEnd('.','。'),"Resflip");
            return 1;
        }
    }
    Window w;
    T Get<T>(string name) where T:FrameworkElement {return (T)w.FindName(name);}
    Button Btn(string name) {return Get<Button>(name);}
    TextBox Field(string name) {return Get<TextBox>(name);}
    CheckBox Toggle(string name) {return Get<CheckBox>(name);}
    Settings settings=new Settings();
    Profile selected,active,failed;
    Layout baseline;
    readonly Stopwatch previewTime=new Stopwatch();
    bool missingRule;
    bool preview,closing,busy,dirty;
    Forms.NotifyIcon icon;
    Forms.ToolStripMenuItem automation;
    Dictionary<string,ComboBox> choices=new Dictionary<string,ComboBox>();
    static Brush Color(string s) {return (Brush)new BrushConverter().ConvertFromString(s);}
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr handle,int attribute,ref int value,int size);
    sealed class TrayRenderer : Forms.ToolStripProfessionalRenderer {
        public TrayRenderer() : base(new TrayColors()) {RoundedEdges=false;}
        protected override void OnRenderItemCheck(Forms.ToolStripItemImageRenderEventArgs e) {
            var box=e.ImageRectangle;
            var g=e.Graphics;
            var state=g.Save();
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using(var pen=new System.Drawing.Pen(System.Drawing.Color.FromArgb(178,255,88),Math.Max(2,box.Width/7))) {
                g.DrawLines(pen,new[]{
                    new System.Drawing.PointF(box.X+box.Width*.14f,box.Y+box.Height*.48f),
                    new System.Drawing.PointF(box.X+box.Width*.4f,box.Y+box.Height*.76f),
                    new System.Drawing.PointF(box.X+box.Width*.87f,box.Y+box.Height*.22f)
                });
            }
            g.Restore(state);
        }
    }
    sealed class TrayColors : Forms.ProfessionalColorTable {
        static readonly System.Drawing.Color Surface=System.Drawing.Color.FromArgb(16,31,40);
        static readonly System.Drawing.Color Hover=System.Drawing.Color.FromArgb(44,68,76);
        public override System.Drawing.Color ToolStripDropDownBackground {get{return Surface;}}
        public override System.Drawing.Color ImageMarginGradientBegin {get{return Surface;}}
        public override System.Drawing.Color ImageMarginGradientMiddle {get{return Surface;}}
        public override System.Drawing.Color ImageMarginGradientEnd {get{return Surface;}}
        public override System.Drawing.Color MenuBorder {get{return Hover;}}
        public override System.Drawing.Color MenuItemBorder {get{return Hover;}}
        public override System.Drawing.Color MenuItemSelected {get{return Hover;}}
        public override System.Drawing.Color SeparatorDark {get{return Hover;}}
        public override System.Drawing.Color SeparatorLight {get{return Surface;}}
        public override System.Drawing.Color CheckBackground {get{return Hover;}}
        public override System.Drawing.Color CheckSelectedBackground {get{return Hover;}}
    }
    Brush Theme(string key) {return (Brush)w.Resources[key];}
    void About(bool open) {
        var layer=Get<Grid>("AboutLayer");
        Get<DockPanel>("Workspace").IsEnabled=!open;
        layer.Visibility=open?Visibility.Visible:Visibility.Collapsed;
        if(open) Motion.Reveal(Get<Border>("AboutCard"));
        Btn(open?"CloseAbout":"About").Focus();
    }
    void OpenLink(string uri) {
        try {Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});}
        catch(Exception ex){MessageBox.Show(w,ex.Message.TrimEnd('.', '。'),"Resflip");}
    }
    void BindAbout() {
        var assembly=typeof(App).Assembly;
        var version=assembly.GetName().Version.ToString(3);
        Get<TextBlock>("ShortVersion").Text=version;
        Get<TextBlock>("FullVersion").Text=version;
        Get<TextBlock>("Developer").Text=((System.Reflection.AssemblyCompanyAttribute)
            Attribute.GetCustomAttribute(assembly,typeof(System.Reflection.AssemblyCompanyAttribute))).Company;
        Btn("About").Click+=(s,e)=>About(true);
        Btn("CloseAbout").Click+=(s,e)=>About(false);
        Get<Border>("Shade").MouseLeftButtonDown+=(s,e)=>{e.Handled=true;About(false);};
        Btn("Email").Click+=(s,e)=>OpenLink("mailto:hmakow99@proton.me");
        Btn("GitHub").Click+=(s,e)=>OpenLink("https://github.com/hmakow99");
        w.PreviewKeyDown+=(s,e)=>{
            if(e.Key==System.Windows.Input.Key.Escape && Get<Grid>("AboutLayer").Visibility==Visibility.Visible) {
                e.Handled=true;
                About(false);
            }
        };
    }
    System.Drawing.Icon SetLogo() {
        using(var stream=typeof(App).Assembly.GetManifestResourceStream("logo.ico")) {
            var decoder=new System.Windows.Media.Imaging.IconBitmapDecoder(stream,
                System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,
                System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            w.Icon=decoder.Frames.First(frame=>frame.PixelWidth==32);
            Get<Image>("AboutLogo").Source=decoder.Frames.First(frame=>frame.PixelWidth==128);
            BindAbout();
            stream.Position=0;
            return new System.Drawing.Icon(stream,Forms.SystemInformation.SmallIconSize);
        }
    }
    void Start(bool hidden,EventWaitHandle signal) {
        Directory.CreateDirectory(Folder);
        if(File.Exists(Config)) settings=Read<Settings>(Config);
        w=CreateWindow();
        Locale.Apply(w,settings.Language);
        var languages=Get<ComboBox>("Languages");
        languages.ItemsSource=Locale.Names;
        languages.SelectedIndex=Locale.Index;
        languages.SelectionChanged+=(s,e)=>{
            if(languages.SelectedIndex==Locale.Index) return;
            var old=settings.Language;
            settings.Language=Locale.Codes[languages.SelectedIndex];
            try {Write(Config,settings);}
            catch(Exception ex){settings.Language=old;languages.SelectedIndex=Locale.Index;Error(ex);return;}
            Locale.Apply(w,settings.Language);
            TranslateMenu();
            Update();
        };
        var logo=SetLogo();
        w.SourceInitialized+=(s,e)=>{
            var handle=new System.Windows.Interop.WindowInteropHelper(w).Handle;
            int dark=1,caption=0x281F10;
            if(DwmSetWindowAttribute(handle,20,ref dark,4)!=0)
                DwmSetWindowAttribute(handle,19,ref dark,4);
            DwmSetWindowAttribute(handle,35,ref caption,4);
        };
        var menu=new Forms.ContextMenuStrip {
            Renderer=new TrayRenderer(),
            ForeColor=System.Drawing.Color.FromArgb(244,247,255)
        };
        menu.Items.Add(Locale.T("open"),null,(s,e)=>Show());
        automation=new Forms.ToolStripMenuItem(Locale.T("auto"));
        automation.Click+=(s,e)=>Enable(!settings.Enabled);
        automation.ForeColor=System.Drawing.Color.FromArgb(178,255,88);
        menu.Items.Add(automation);
        menu.Items.Add(Locale.T("pause"),null,(s,e)=>Enable(false));
        var reset=menu.Items.Add(Locale.T("retain"),null,(s,e)=>{
            if(baseline==null || active!=null || !Ask(Locale.T("confirmKeep"))) return;
            try {File.Delete(Backup);baseline=null;Enable(false);Cards(Rules());}
            catch(Exception ex){Error(ex);}
        });
        menu.Opening+=(s,e)=>reset.Visible=baseline!=null && active==null;
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(Locale.T("exit"),null,(s,e)=>Quit());
        icon=new Forms.NotifyIcon {Icon=logo,Text="Resflip",ContextMenuStrip=menu,Visible=true};
        icon.DoubleClick+=(s,e)=>Show();
        w.Closing+=(s,e)=>{if(!closing){e.Cancel=true;w.Hide();}};
        w.StateChanged+=(s,e)=>{if(w.WindowState==WindowState.Minimized) w.Hide();};
        Application.Current.SessionEnding+=(s,e)=>{closing=true;Restore();icon.Dispose();};
        Application.Current.Exit+=(s,e)=>icon.Dispose();
        BindAuto();
        using(var key=Registry.CurrentUser.OpenSubKey(Run))
            Toggle("Startup").IsChecked=key!=null && (key.GetValue("Resflip") as string)==Command;
        Toggle("Startup").Click+=(s,e)=>{
            var box=Toggle("Startup");
            try {
                using(var key=Registry.CurrentUser.CreateSubKey(Run)) {
                    if(box.IsChecked==true) key.SetValue("Resflip",Command);
                    else key.DeleteValue("Resflip",false);
                }
            } catch(Exception ex){box.IsChecked=!box.IsChecked;Error(ex);}
        };
        Btn("Browse").Click+=(s,e)=>{
            var dlg=new OpenFileDialog { Filter=Locale.T("apps")+" (*.exe)|*.exe" };
            if(dlg.ShowDialog(w)==true) {
                Field("Exe").Text=dlg.SafeFileName;
                if(Field("Label").Text.Trim()=="") Field("Label").Text=Path.GetFileNameWithoutExtension(dlg.SafeFileName);
            }
        };
        Field("Label").TextChanged+=(s,e)=>dirty=true;
        Field("Exe").TextChanged+=(s,e)=>dirty=true;
        Btn("Add").Click+=(s,e)=>{if(Discard()) Select(null);};
        Btn("Refresh").Click+=(s,e)=>{Cards(Rules());Motion.Reveal(Get<StackPanel>("Cards"));dirty=true;};
        Btn("Save").Click+=(s,e)=>Save(false);
        Btn("Delete").Click+=(s,e)=>{if(Ask(Locale.T("confirmDelete",selected.Name))) Save(true);};
        Btn("Test").Click+=(s,e)=>{
            if(baseline!=null) {Enable(false);return;}
            try {Begin(Draft(),true);} catch(Exception ex){Error(ex);}
        };
        if(File.Exists(Backup)) {
            baseline=Read<Layout>(Backup);
            if(!Restore()) hidden=false;
        }
        Select(settings.Items.FirstOrDefault());
        if(!hidden) Show();
        var timer=new DispatcherTimer {Interval=TimeSpan.FromSeconds(1)};
        timer.Tick+=(s,e)=>{if(signal.WaitOne(0)) Show(); Tick();};
        timer.Start();
        Tick();
    }
    void TranslateMenu() {
        var items=icon.ContextMenuStrip.Items;
        string[] keys={"open","auto","pause","retain",null,"exit"};
        for(int i=0;i<keys.Length;i++) if(keys[i]!=null) items[i].Text=Locale.T(keys[i]);
    }
    void Show() {w.Show();w.WindowState=WindowState.Normal;w.Activate();}
    bool Ask(string text) {
        return (w.IsVisible ? MessageBox.Show(w,text,"Resflip",MessageBoxButton.YesNo,MessageBoxImage.Question)
            : MessageBox.Show(text,"Resflip",MessageBoxButton.YesNo,MessageBoxImage.Question))==MessageBoxResult.Yes;
    }
    bool Discard(){return !dirty || Ask(Locale.T("discard"));}
    void Error(Exception e) {
        string msg=e.GetBaseException().Message.TrimEnd('.', '。');
        Status(msg,true);
        if(icon!=null && !w.IsVisible) icon.ShowBalloonTip(5000,"Resflip",msg,Forms.ToolTipIcon.Warning);
    }
    void Status(string msg,bool error=false) {
        var t=Get<TextBlock>("Status");
        t.Foreground=error?Color("#FF9999"):settings.Enabled?Theme("Accent"):Theme("Muted");
        t.Text=msg;
    }
    void SwitchProfile(Profile p,bool enabled) {
        p.Enabled=enabled;
        try {Write(Config,settings);}
        catch(Exception ex){p.Enabled=!enabled;ListProfiles();Error(ex);return;}
        failed=null;
        Update();
        Tick();
    }
    readonly Dictionary<Profile,Action> profileUpdates=new Dictionary<Profile,Action>();
    void ListProfiles() {
        var panel=Get<StackPanel>("Profiles");
        if(settings.Items.Count>0 && profileUpdates.Count==settings.Items.Count &&
            settings.Items.All(profileUpdates.ContainsKey)) {
            foreach(var update in profileUpdates.Values) update();
            return;
        }
        profileUpdates.Clear();
        panel.Children.Clear();
        foreach(var p in settings.Items) {
            var title=new StackPanel();
            var name=new TextBlock {TextTrimming=TextTrimming.CharacterEllipsis};
            title.Children.Add(name);
            title.Children.Add(new TextBlock {Text=p.Exe,Foreground=Theme("Muted"),FontSize=12,Margin=new Thickness(0,4,0,0),TextTrimming=TextTrimming.CharacterEllipsis});
            var b=new Button {Content=title,HorizontalContentAlignment=HorizontalAlignment.Stretch,Background=Brushes.Transparent,Margin=new Thickness(0,2,0,2)};
            Motion.Button(b);
            b.Click+=(s,e)=>{if(Discard()) Select(p);};
            var row=new DockPanel();
            var toggle=new CheckBox {IsChecked=p.Enabled,VerticalAlignment=VerticalAlignment.Center,
                Margin=new Thickness(8,0,6,0)};
            toggle.Click+=(s,e)=>SwitchProfile(p,toggle.IsChecked==true);
            DockPanel.SetDock(toggle,Dock.Right);
            row.Children.Add(toggle);
            row.Children.Add(b);
            var highlight=new Border {Background=Theme("Panel"),BorderBrush=Theme("Accent"),
                BorderThickness=new Thickness(3,0,0,0),CornerRadius=new CornerRadius(0,5,5,0)};
            var container=new Grid {Margin=new Thickness(0,2,0,2)};
            row.Margin=new Thickness(3,0,6,0);
            container.Children.Add(highlight);
            container.Children.Add(row);
            panel.Children.Add(container);
            Motion.Switch(toggle);
            profileUpdates[p]=()=>{
                name.Text=(p==active&&!preview?"●  ":"")+p.Name;
                name.Foreground=p==active||p==selected?Theme("Accent"):Brushes.White;
                toggle.IsChecked=p.Enabled;
                toggle.ToolTip=Locale.T(p.Enabled?"disable":"enable");
                System.Windows.Automation.AutomationProperties.SetName(toggle,toggle.ToolTip+" "+p.Name);
                Motion.Fade(title,p.Enabled?1:.55);
                Motion.Fade(highlight,p==selected?1:0);
            };
            profileUpdates[p]();
        }
        if(settings.Items.Count==0) panel.Children.Add(new TextBlock {Text=Locale.T("empty"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(10),Foreground=Theme("Muted")});
    }
    void Select(Profile p) {
        selected=p;

        Btn("Delete").Visibility=p==null?Visibility.Collapsed:Visibility.Visible;
        Field("Label").Text=p==null?"":p.Name;
        Field("Exe").Text=p==null?"":p.Exe;
        Update();
        Cards(p==null?new List<Rule>():p.Rules);
        Motion.Reveal(Get<StackPanel>("Editor"));
        dirty=false;
    }
    List<Rule> Rules() {
        return choices.Select(c=>new Rule {Id=c.Key,Action=c.Value.SelectedIndex==0?Layout.Keep:c.Value.SelectedIndex==1?Layout.Off:(string)c.Value.SelectedItem}).ToList();
    }
    void Cards(List<Rule> rules) {
        choices.Clear();
        missingRule=false;
        var panel=Get<StackPanel>("Cards");
        panel.Children.Clear();
        try {
            var l=baseline??Layout.Read(true);
            for(int i=0;i<l.Monitors.Length;i++) {
                var d=l.Monitors[i]; var mode=l.At(i);
                var row=new DockPanel();
                var art=new ContentControl {ContentTemplate=(DataTemplate)w.Resources["ScreenArt"],Content=d,Margin=new Thickness(0,0,16,0)};
                row.Children.Add(art);
                var combo=new ComboBox {Width=164,Height=40,VerticalAlignment=VerticalAlignment.Center};
                Motion.Field(combo);
                foreach(string key in new[]{"keep","off"}) {
                    var item=new ComboBoxItem();
                    item.SetResourceReference(ContentControl.ContentProperty,"lang."+key);
                    combo.Items.Add(item);
                }
                foreach(var size in d.Options) combo.Items.Add(size);
                var rule=rules.FirstOrDefault(r=>r.Id==d.Id);
                if(rule==null || rule.Action==Layout.Keep) combo.SelectedIndex=0;
                else if(rule.Action==Layout.Off) combo.SelectedIndex=1;
                else combo.SelectedItem=rule.Action;
                if(combo.SelectedIndex<0) {missingRule=true;combo.SelectedIndex=0;Status(Locale.T("unavailable"),true);}
                combo.SelectionChanged+=(s,e)=>{dirty=true;Motion.Fade(art,combo.SelectedIndex==1?.52:1);};
                art.Opacity=combo.SelectedIndex==1?.52:1;
                choices.Add(d.Id,combo);
                DockPanel.SetDock(combo,Dock.Right);row.Children.Add(combo);
                var labels=new StackPanel {VerticalAlignment=VerticalAlignment.Center};
                labels.Children.Add(new TextBlock {Text=d.Number+"   "+d.Name,FontSize=15,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis,ToolTip=d.Name});
                var detail=new TextBlock {Text=mode.Size,FontSize=13,Foreground=Theme("Muted"),Margin=new Thickness(0,6,0,0),TextWrapping=TextWrapping.Wrap};
                if(mode.X==0 && mode.Y==0) {
                    detail.Inlines.Add("  ·  ");
                    var primary=new System.Windows.Documents.Run();
                    primary.SetResourceReference(System.Windows.Documents.Run.TextProperty,"lang.primary");
                    detail.Inlines.Add(primary);
                }
                labels.Children.Add(detail);
                row.Children.Add(labels);
                panel.Children.Add(new Border {Background=Theme("Panel"),CornerRadius=new CornerRadius(6),Padding=new Thickness(16),Margin=new Thickness(0,0,0,10),Child=row});
            }
            if(rules.Any(r=>r.Action!=Layout.Keep&&!choices.ContainsKey(r.Id))) {
                missingRule=true;
                Status(Locale.T("missing"),true);
            }
        } catch(Exception ex){choices.Clear();Error(ex);}
    }
    Profile Draft() {
        string exe=Path.GetFileName(Field("Exe").Text.Trim().Trim('"'));
        if(!exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)) exe+=".exe";
        if(exe.Length<=4 || exe.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
            throw new Exception(Locale.T("exe"));
        if(settings.Items.Any(p=>p!=selected && String.Equals(p.Exe,exe,StringComparison.OrdinalIgnoreCase)))
            throw new Exception(Locale.T("duplicate"));
        var p1=new Profile {Enabled=selected==null||selected.Enabled,Exe=exe,Name=Field("Label").Text.Trim(),Rules=Rules()};
        if(p1.Name=="") p1.Name=p1.ProcessName;
        if(p1.Rules.Count==0 || p1.Rules.All(r=>r.Action==Layout.Off))
            throw new Exception(Locale.T("one"));
        if(p1.Rules.All(r=>r.Action==Layout.Keep)) throw new Exception(Locale.T("choose"));
        return p1;
    }
    static bool LosesRule(Profile saved,Profile draft) {
        return saved!=null && saved.Rules.Any(r=>r.Action!=Layout.Keep &&
            !draft.Rules.Any(current=>current.Id==r.Id));
    }
    void Save(bool delete) {
        try {
            var p=delete?null:Draft();
            if(!delete && (missingRule || LosesRule(selected,p)) && !Ask(Locale.T("removeRules"))) return;
            var next=new Settings {Language=settings.Language,Enabled=settings.Enabled,Items=settings.Items.ToList()};
            if(delete) next.Items.Remove(selected);
            else if(selected==null) next.Items.Add(p);
            else next.Items[next.Items.IndexOf(selected)]=p;
            Write(Config,next);
            settings=next;failed=null;
            Select(p??settings.Items.FirstOrDefault());
            Tick();
        } catch(Exception ex){Error(ex);}
    }
    void BindAuto() {
        Toggle("Auto").IsChecked=automation.Checked=settings.Enabled;
        Toggle("Auto").Click+=(s,e)=>Enable(Toggle("Auto").IsChecked==true);
    }
    static void TestAuto() {
        var ui=new App("bin/obj/auto-test.xml") {w=CreateWindow()};
        Locale.Apply(ui.w,"ru");
        using(ui.automation=new Forms.ToolStripMenuItem()) {
            ui.settings.Items.Add(new Profile {Name="Test",Exe="resflip-test.exe",Enabled=false});
            ui.selected=ui.settings.Items[0];
            ui.BindAuto();
            ui.Update();
            ButtonTests.AfterAuto(ui.w);
        }
    }
    void Enable(bool value) {
        settings.Enabled=value;
        Toggle("Auto").IsChecked=automation.Checked=value;
        failed=null;
        if(!value) Restore();
        if(baseline==null) Update();
        try {Write(Config,settings);} catch(Exception e){Error(e);}
        Tick();
    }
    void Update() {
        Get<TextBlock>("TitleText").Text=selected==null?Locale.T("new"):Locale.T("edit");
        bool idle=baseline==null;
        Btn("Test").Content=idle?Locale.T("test"):Locale.T("stop");
        Btn("Save").IsEnabled=Btn("Delete").IsEnabled=Get<StackPanel>("Editor").IsEnabled=idle;
        string state=settings.Enabled?Locale.T("waiting"):Locale.T("paused");
        if(!idle) state=active==null?Locale.T("recovery"):Locale.T("active",active.Name);
        Status("●   "+state);
        if(icon!=null) icon.Text="Resflip · "+state.Substring(0,Math.Min(50,state.Length));
        ListProfiles();
    }
    void Begin(Profile p,bool test) {
        var original=Layout.Read(true);
        var plan=original.Plan(p);
        Write(Backup,original);
        baseline=original;
        try {plan.Apply(false);}
        catch {if(!Restore()) throw new Exception(Locale.T("retry"));throw;}
        active=p;preview=test;
        if(test) previewTime.Restart();
        Update();
    }
    bool Restore() {
        if(baseline==null) return true;
        preview=false;active=null;
        try {
            baseline.Apply(true);
            File.Delete(Backup);
            baseline=null;
            Update();
            return true;
        } catch(Exception e){Update();Error(e);return false;}
    }
    void Tick() {
        if(busy||closing) return;
        busy=true;
        try {
            if(preview) {
                int seconds=(int)Math.Ceiling(15-previewTime.Elapsed.TotalSeconds);
                if(seconds<=0) Restore();
                else Status(Locale.T("timer",seconds));
                return;
            }
            if(baseline!=null && active==null) return;
            if(!settings.Enabled) return;
            Profile wanted=settings.Match(Running);
            if(wanted==failed && failed!=null) return;
            if(failed!=null){failed=null;Update();}
            if(wanted==active) return;
            if(!Restore()) return;
            if(wanted!=null) {
                try {Begin(wanted,false);} catch(Exception ex){failed=wanted;Error(ex);}
            }
        } catch(Exception ex){Error(ex);}
        finally {busy=false;}
    }
    void Quit() {
        if(!Restore() && !Ask(Locale.T("confirmExit"))) return;
        closing=true;
        Application.Current.Shutdown();
    }
    static void SelfTest(bool render) {
        Motion.SelfTest();
        var ui=new App {w=CreateWindow()};
        var a=new MonitorInfo {Id="1",Name="Full HD",Number="1"};
        var b=new MonitorInfo {Id="2",Name="Ultrawide",Number="2"};
        b.Options.Add("1920 × 1080");
        var l=new Layout {Monitors=new[]{a,b},Routes=new[]{new Layout.Route {TargetIndex=1},new Layout.Route {SourceIndex=2,TargetIndex=3}},
            Modes=new[]{new Layout.Mode {X=544,Y=-1080,Width=1920,Height=1080},new Layout.Mode(),new Layout.Mode {Width=3440,Height=1440},new Layout.Mode()}};
        var p=new Profile {Name="CS2",Exe="cs2.exe",Rules=new List<Rule>{new Rule {Id="1",Action=Layout.Off},new Rule {Id="2",Action=b.Options[0]}}};
        var plan=l.Plan(p);
        if(!l.Matches(l,true) || l.Matches(plan,true)) throw new Exception("Layout match");
        var displaced=new Layout {Monitors=l.Monitors,Routes=l.Routes,Modes=l.Modes.ToArray()};
        displaced.Modes[0].X+=50;
        if(l.Matches(displaced,true)) throw new Exception("Position match");
        if(plan.At(0).X!=0 || plan.At(0).Width!=1920 || plan.Routes.Length!=1 || l.At(1).Width!=3440) throw new Exception("Plan");
        Locale.Apply(ui.w,"ru");
        ui.Get<ComboBox>("Languages").ItemsSource=Locale.Names;
        ui.Get<ComboBox>("Languages").SelectedIndex=0;
        ui.SetLogo();
        ui.settings.Items.Add(p);
        ui.settings.Items.Add(new Profile {Name="Studio",Exe="studio.exe",Enabled=false});
        ui.Toggle("Auto").IsChecked=true;
        ui.baseline=l;
        ui.Select(p);
        ui.baseline=null;
        ui.Update();
        var root=(FrameworkElement)ui.w.Content;
        root.Measure(new Size(948,674));root.Arrange(new Rect(0,0,948,674));root.UpdateLayout();
        if(render) {
            var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(948,674,96,96,PixelFormats.Pbgra32);
            bitmap.Render(root);
            var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
            png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
            using(var file=File.Create("bin/preview.png")) png.Save(file);
            Locale.Apply(ui.w,"en");
            ui.Get<ComboBox>("Languages").SelectedIndex=Locale.Index;
            ui.Update();
            root.UpdateLayout();
            bitmap.Clear();
            bitmap.Render(root);
            png=new System.Windows.Media.Imaging.PngBitmapEncoder();
            png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
            using(var file=File.Create("bin/preview-en.png")) png.Save(file);
            ui.Btn("About").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            root.UpdateLayout();
            if(ui.Get<Grid>("AboutLayer").Visibility!=Visibility.Visible || ui.Get<DockPanel>("Workspace").IsEnabled)
                throw new Exception("About dialog");
            bitmap.Clear();
            bitmap.Render(root);
            png=new System.Windows.Media.Imaging.PngBitmapEncoder();
            png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
            using(var file=File.Create("bin/about.png")) png.Save(file);
            ui.Btn("CloseAbout").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(!ui.Get<DockPanel>("Workspace").IsEnabled) throw new Exception("About close");
        }
        foreach(var code in Locale.Codes) {
            Locale.Apply(ui.w,code);
            ui.Update();
            root.Measure(new Size(810,554));
            root.Arrange(new Rect(0,0,810,554));
            root.UpdateLayout();
            if(ui.Btn("Test").ActualWidth<60 || ui.Btn("Save").ActualWidth<150 ||
                ui.Btn("Test").TranslatePoint(new Point(ui.Btn("Test").ActualWidth,0),root).X >
                ui.Btn("Save").TranslatePoint(new Point(0,0),root).X)
                throw new Exception("Action layout "+code);
            if((string)ui.Btn("Save").Content!=Locale.T("save") ||
                (string)((ComboBoxItem)ui.choices["1"].SelectedItem).Content!=Locale.T("off") ||
                ui.Draft().Rules.First(r=>r.Id=="1").Action!=Layout.Off) throw new Exception("UI "+code);
        }
        if(LosesRule(p,ui.Draft()) || !LosesRule(p,new Profile())) throw new Exception("Missing monitor");
        p.Enabled=false;
        if(ui.settings.Match(x=>true)!=null || ui.Draft().Enabled) throw new Exception("Disabled");
        ui.settings.Items[1].Enabled=true;
        if(ui.settings.Match(x=>true)!=ui.settings.Items[1]) throw new Exception("Priority");
        var serializer=new XmlSerializer(typeof(Settings));
        var legacy=(Settings)serializer.Deserialize(new StringReader("<Settings><Items><Profile /></Items></Settings>"));
        if(!legacy.Items[0].Enabled || legacy.Language!="ru") throw new Exception("Migration");
        ui.settings.Language="zh-CN";
        using(var stream=new MemoryStream()) {
            serializer.Serialize(stream,ui.settings);
            stream.Position=0;
            var saved=(Settings)serializer.Deserialize(stream);
            if(saved.Items[0].Enabled || saved.Language!="zh-CN") throw new Exception("Preferences");
        }
        p.Rules[0].Action=Layout.Keep;
        var both=l.Plan(p);
        if(both.At(1).Width!=1920 || both.At(0).Y!=-1080) throw new Exception("Dual");
        p.Rules[0].Action=Layout.Off;
        p.Rules[1].Action=Layout.Off;
        bool rejected=false;
        try {l.Plan(p);} catch{rejected=true;}
        if(!rejected) throw new Exception("Safety");
        using(var f=new MemoryStream()) {
            var xml=new XmlSerializer(typeof(Layout));xml.Serialize(f,l);f.Position=0;
            if(((Layout)xml.Deserialize(f)).At(1).Width!=3440) throw new Exception("Backup");
        }
    }
}
