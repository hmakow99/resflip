using System;
using System.Collections.Generic;
using System.Linq;
using System.ComponentModel;
using System.Runtime.InteropServices;

public class Rule {
    public string Id, Action;
}
public class Profile {
    public string Name, Exe;
    public bool Enabled=true;
    public List<Rule> Rules = new List<Rule>();
    public string ProcessName { get { return System.IO.Path.GetFileNameWithoutExtension(Exe); } }
}
public class MonitorInfo {
    public string Id, Name, Number;
    public List<string> Options = new List<string>();
}
public class Layout {
    [StructLayout(LayoutKind.Sequential)]
    public struct Route {
        public long SourceAdapter;
        public uint SourceId, SourceIndex, SourceFlags;
        public uint TargetLow, TargetHigh, TargetId, TargetIndex, TargetType, Rotation, Scaling, Rate, Divider, Scan, Available, TargetFlags, Flags;
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct Mode {
        public uint Type, Id;
        public long Adapter;
        // The 48-byte union holds either a source mode or opaque signal data.
        public int Width, Height, Format, X, Y, A, B, C, D, E, F, G;
        public string Size { get { return Width+" × "+Height; } }
    }
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    struct Target {
        public uint Type, Size, Low, High, Id, Flags, Technology;
        public ushort Manufacturer, Product;
        public uint Connector;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=64)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=128)] public string Path;
    }
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    struct Source {
        public uint Type, Size;
        public long Adapter;
        public uint Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string Device;
    }
    [StructLayout(LayoutKind.Explicit, Size=220)]
    struct DevMode {
        [FieldOffset(68)] public ushort Size;
        [FieldOffset(168)] public int Bits;
        [FieldOffset(172)] public int Width;
        [FieldOffset(176)] public int Height;
    }
    [DllImport("user32")] static extern int GetDisplayConfigBufferSizes(uint flags,out uint paths,out uint modes);
    [DllImport("user32")] static extern int QueryDisplayConfig(uint flags,ref uint count,[Out] Route[] paths,ref uint length,[Out] Mode[] modes,IntPtr topology);
    [DllImport("user32")] static extern int SetDisplayConfig(int count,Route[] paths,int length,Mode[] modes,uint flags);
    [DllImport("user32")] static extern int DisplayConfigGetDeviceInfo(ref Target info);
    [DllImport("user32")] static extern int DisplayConfigGetDeviceInfo(ref Source info);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern bool EnumDisplaySettings(string name,int index,ref DevMode mode);
    static void Check(int code) {
        if(code!=0) throw new Win32Exception(code);
    }
    public Route[] Routes;
    public Mode[] Modes;
    public MonitorInfo[] Monitors;
    public Mode At(int i) { return Modes[Routes[i].SourceIndex]; }
    public static Layout Read(bool options) {
        for(int attempt=0;attempt<4;attempt++) {
            uint n,m;
            Check(GetDisplayConfigBufferSizes(2,out n,out m));
            var l=new Layout { Routes=new Route[n], Modes=new Mode[m] };
            int code=QueryDisplayConfig(2,ref n,l.Routes,ref m,l.Modes,IntPtr.Zero);
            if(code==122) continue;
            Check(code);
            Array.Resize(ref l.Routes,(int)n);
            Array.Resize(ref l.Modes,(int)m);
            l.Monitors=new MonitorInfo[n];
            for(int i=0;i<n;i++) {
                Route p=l.Routes[i];
                var t=new Target { Type=2, Size=420, Low=p.TargetLow, High=p.TargetHigh, Id=p.TargetId };
                var s=new Source { Type=1, Size=84, Adapter=p.SourceAdapter, Id=p.SourceId };
                Check(DisplayConfigGetDeviceInfo(ref t));
                Check(DisplayConfigGetDeviceInfo(ref s));
                var d=l.Monitors[i]=new MonitorInfo {
                    Id=String.IsNullOrEmpty(t.Path)?s.Device+"-"+p.TargetId:t.Path,
                    Name=String.IsNullOrWhiteSpace(t.Name)?Locale.T("monitor"):t.Name,
                    Number=s.Device.Replace(@"\\.\DISPLAY","")
                };
                if(!options) continue;
                var dm=new DevMode {Size=220};
                var sizes=new SortedSet<int>();
                for(int j=0;EnumDisplaySettings(s.Device,j,ref dm);j++)
                    if(dm.Bits==32) sizes.Add(dm.Width*65536+dm.Height);
                foreach(int v in sizes.Reverse()) d.Options.Add((v>>16)+" × "+(v&65535));
            }
            return l;
        }
        throw new Exception(Locale.T("changing"));
    }
    public const string Keep="Без изменений", Off="Отключить";
    public Layout Plan(Profile profile) {
        if(Routes.Select(p=>p.SourceIndex).Distinct().Count()!=Routes.Length)
            throw new Exception(Locale.T("extend"));
        foreach(var rule in profile.Rules)
            if(rule.Action!=Keep && !Monitors.Any(d=>d.Id==rule.Id))
                throw new Exception(Locale.T("disconnected"));
        var paths=new List<Route>();
        var modes=new List<Mode>();
        var devices=new List<MonitorInfo>();
        var original=new List<Mode>();
        for(int i=0;i<Routes.Length;i++) {
            var d=Monitors[i];
            var rule=profile.Rules.FirstOrDefault(r=>r.Id==d.Id);
            string action=rule==null?Keep:rule.Action;
            if(action==Off) continue;
            var p=Routes[i];
            var mode=At(i);
            original.Add(mode);
            p.SourceIndex=(uint)modes.Count;
            if(action!=Keep && action!=mode.Size) {
                if(!d.Options.Contains(action)) throw new Exception(Locale.T("mode",action,d.Name));
                var parts=action.Split('×');
                mode.Width=int.Parse(parts[0]);
                mode.Height=int.Parse(parts[1]);
                p.TargetIndex=uint.MaxValue;
                p.Rate=p.Divider=p.Scan=0;
                p.Scaling=128;
            } else p.TargetIndex=p.SourceIndex+1;
            modes.Add(mode);
            if(p.TargetIndex!=uint.MaxValue) modes.Add(Modes[Routes[i].TargetIndex]);
            devices.Add(d);
            paths.Add(p);
        }
        if(paths.Count==0) throw new Exception(Locale.T("one"));
        // Anchor at the surviving primary and attach neighbours by their previous edges.
        int root=Math.Max(0,original.FindIndex(v=>v.X==0 && v.Y==0));
        var placed=new List<int>{root};
        var first=modes[(int)paths[root].SourceIndex];
        first.X=first.Y=0;
        modes[(int)paths[root].SourceIndex]=first;
        while(placed.Count<paths.Count) {
            int best=-1, distance=int.MaxValue;
            Mode next=new Mode();
            foreach(int a in placed) for(int b=0;b<paths.Count;b++) {
                if(placed.Contains(b)) continue;
                var x=original[a]; var y=original[b];
                var u=modes[(int)paths[a].SourceIndex]; var v=modes[(int)paths[b].SourceIndex];
                int dx=y.X-x.X,dy=y.Y-x.Y;
                int gapX=Math.Max(dx-x.Width,-dx-y.Width), gapY=Math.Max(dy-x.Height,-dy-y.Height);
                int gap=Math.Max(0,gapX)+Math.Max(0,gapY);
                if(gap>=distance) continue;
                if(gapX>=gapY) {
                    v.X=u.X+(dx>=0?u.Width:-v.Width);
                    v.Y=u.Y+Math.Max(1-v.Height,Math.Min(dy,u.Height-1));
                } else {
                    v.Y=u.Y+(dy>=0?u.Height:-v.Height);
                    v.X=u.X+Math.Max(1-v.Width,Math.Min(dx,u.Width-1));
                }
                if(placed.Any(k=>Overlaps(modes[(int)paths[k].SourceIndex],v))) continue;
                distance=gap;best=b;next=v;
            }
            if(best<0) throw new Exception(Locale.T("overlap"));
            modes[(int)paths[best].SourceIndex]=next;
            placed.Add(best);
        }
        return new Layout {Routes=paths.ToArray(),Modes=modes.ToArray(),Monitors=devices.ToArray()};
    }
    static bool Overlaps(Mode a,Mode b) {
        return a.X<b.X+b.Width && b.X<a.X+a.Width && a.Y<b.Y+b.Height && b.Y<a.Y+a.Height;
    }
    public bool Matches(Layout now,bool restore) {
        if(now.Routes.Length!=Routes.Length) return false;
        for(int i=0;i<Monitors.Length;i++) {
            int j=Array.FindIndex(now.Monitors,d=>d.Id==Monitors[i].Id);
            if(j<0) return false;
            var expected=At(i);
            var actual=now.At(j);
            if(expected.Width!=actual.Width || expected.Height!=actual.Height) return false;
            if(restore && (expected.X!=actual.X || expected.Y!=actual.Y ||
                Routes[i].Rotation!=now.Routes[j].Rotation)) return false;
        }
        return true;
    }
    public void Apply(bool restore) {
        // Supplied configuration, no database write. Validate before applying.
        uint flags=0x20u | (restore?0u:0x400u);
        Check(SetDisplayConfig(Routes.Length,Routes,Modes.Length,Modes,flags|0x40));
        Check(SetDisplayConfig(Routes.Length,Routes,Modes.Length,Modes,flags|0x80));
        var now=Read(false);
        if(!Matches(now,restore))
            throw new Exception(Locale.T("different"));
    }
}
