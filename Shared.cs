using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Xml.Serialization;

public class Settings {
    public bool Enabled=true;
    public string Language="ru";
    public Profile Match(Func<Profile,bool> running) {
        return Items.FirstOrDefault(p=>p.Enabled && running(p));
    }
    public List<Profile> Items=new List<Profile>();
}

class Store {
    protected const string Owner=@"Local\Resflip.Show";
    protected static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Resflip");
    protected static readonly string ProfilesFile=Path.Combine(Folder,"profiles.xml");
    protected static readonly string Backup=Path.Combine(Folder,"restore.xml");
    protected const string Run=@"Software\Microsoft\Windows\CurrentVersion\Run";
    protected static bool Running(Profile profile) {
        var matches=Process.GetProcessesByName(profile.ProcessName);
        foreach(var proc in matches) proc.Dispose();
        return matches.Length>0;
    }
    protected static void Write<T>(string file,T value) {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file)));
        using(var f=File.Create(file+".tmp")) new XmlSerializer(typeof(T)).Serialize(f,value);
        if(File.Exists(file)) File.Replace(file+".tmp",file,null);
        else File.Move(file+".tmp",file);
    }
    protected static T Read<T>(string file) {
        using(var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete))
            return (T)new XmlSerializer(typeof(T)).Deserialize(f);
    }
}
