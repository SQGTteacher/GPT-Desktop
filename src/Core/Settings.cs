using System.Text.Json;
using System.Text.Json.Serialization;

namespace GPTDesktop;

public sealed class Settings
{
    public int SchemaVersion {get;set;} = 1;
    public string CliPath {get;set;} = "";
    public string EdgePath {get;set;} = "";
    public bool AutoConnect {get;set;} = true;
    public bool Reconnect {get;set;} = true;
    public int Retries {get;set;} = 3;
    public int Timeout {get;set;} = 45;
    public bool DisconnectOnExit {get;set;}
    public string Region {get;set;} = "";
    public string NodeId {get;set;} = "";
    public string NodeName {get;set;} = Wire.DefaultNode;
    public bool Best {get;set;}
    public string Homepage {get;set;} = "https://chatgpt.com/";
    public bool AutoOpen {get;set;} = true;
    public bool Maximize {get;set;} = true;
    public bool HideSingle {get;set;} = true;
    public bool ToTray {get;set;}
    public bool AutoStart {get;set;}
    public string Theme {get;set;} = "跟随系统";
    public int Height {get;set;} = 56;
    public bool Large {get;set;} = true;
    public bool LogErrors {get;set;} = true;
    [JsonExtensionData] public Dictionary<string,JsonElement>? Extra {get;set;}
    public void Validate()
    {
        if(SchemaVersion>1) throw new NotSupportedException();
        if(SchemaVersion<0 || Timeout is <10 or >120 || Retries is <0 or >5 || Height is <52 or >64 ||
           !Uri.TryCreate(Homepage,UriKind.Absolute,out var uri) || uri.Scheme!="https" ||
           uri.IdnHost!="chatgpt.com" || uri.UserInfo!="" || uri.Query!="" || uri.Fragment!="" || !uri.IsDefaultPort ||
           CliPath==null || EdgePath==null || Region==null || NodeId==null || NodeName==null ||
           Theme is not ("跟随系统" or "浅色" or "深色"))
            throw new Problem("请检查主页（仅限 https://chatgpt.com/ 站内路径）、重试次数、超时和标签高度。");
        SchemaVersion=1;
    }
}

public class Storage(string directory)
{
    static readonly JsonSerializerOptions Format=new(JsonSerializerDefaults.Web){ WriteIndented=true };
    string FileName=>Path.Combine(directory,"settings.json");
    string Backup=>Path.Combine(directory,"settings.backup.json");
    bool valid;
    public bool Recovered {get;private set;}
    public Settings Load()
    {
        valid=false;
        foreach(var path in new[]{FileName,Backup})
        {
            if(!File.Exists(path)) continue;
            try
            {
                var s=JsonSerializer.Deserialize<Settings>(File.ReadAllText(path),Format) ?? throw new JsonException();
                s.Validate();
                valid=path==FileName;
                Recovered=!valid;
                return s;
            }
            catch(Exception ex) when (ex is JsonException or Problem) { Recovered=true; }
        }
        return new();
    }

    public void Save(Settings settings)
    {
        settings.Validate();
        Directory.CreateDirectory(directory);
        var tmp=Path.Combine(directory,Path.GetRandomFileName());
        try
        {
            using(var stream=File.Create(tmp))
            {
                JsonSerializer.Serialize(stream,settings,Format);
                stream.Flush(true);
            }
            if(File.Exists(FileName)) File.Replace(tmp,FileName,valid ? Backup:null);
            else File.Move(tmp,FileName);
            valid=true;
        }
        finally { File.Delete(tmp); }
    }
}
public static class WindowPolicy
{
    public static bool DisconnectOnExit(bool mainClosed,bool manualPreference)=>mainClosed || manualPreference;
    public static bool Candidate(int pid,int launched,string windowClass,bool owned,bool visible,bool tool) =>
        pid==launched && launched>0 && visible && !owned && !tool && windowClass=="Chrome_WidgetWin_1";
    public static bool ShowStrip(int count,bool hideSingle)=>count>1 || count==1 && !hideSingle;
}
