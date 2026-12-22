using System;
using System.IO;
using System.Collections.Generic;

static class Locale {
    public static readonly string[] Codes={"ru","en","es","fr","zh-CN","pt-BR"};
    public static readonly string[] Names={"Русский","English","Español","Français","简体中文","Português (Brasil)"};
    static readonly Dictionary<string,string[]> Rows=new Dictionary<string,string[]>();
    public static int Index;
    static Locale() {
        using(var reader=new StreamReader(typeof(Locale).Assembly.GetManifestResourceStream("Strings.txt"))) {
            string line;
            while((line=reader.ReadLine())!=null) {
                var fields=line.Split('|');
                if(fields.Length!=Codes.Length+1) throw new InvalidDataException(line);
                Rows.Add(fields[0],fields);
            }
        }
    }
    public static string T(string key,params object[] args) {
        return String.Format(Rows[key][Index+1],args);
    }
    public static void Apply(System.Windows.Window window,string code) {
        Index=Math.Max(0,Array.IndexOf(Codes,code));
        foreach(var row in Rows) window.Resources["lang."+row.Key]=row.Value[Index+1];
    }
}
