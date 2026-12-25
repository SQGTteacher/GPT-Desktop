using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using Microsoft.Win32;

namespace GPTDesktop;

internal sealed class ViewModel:INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    void Change([CallerMemberName]string? name=null)=>PropertyChanged?.Invoke(this,new(name));
    public string Message {get;set {field=value; Change();}}="正在检查运行环境…";
    public string State {get;set {field=value; Change();}}="Skyline · 等待检查";
    public string Version {get;set {field=value; Change();}}="Skyline CLI · 路径留空时自动检测";
    public string EdgeVersion {get;set {field=value; Change();}}="Microsoft Edge · 路径留空时自动检测";
    public string Light {get;set {field=value; Change();}}="#998459";
    public string Account {get;set {field=value; Change();}}="请检查账号状态";
    public bool Busy {get;set {field=value; Change();Change(nameof(Ready));}}
    public bool Ready=>!Busy;
    public Settings Edit {get;set {field=value; Change();Change(nameof(Preference));}}=new();
    public string Preference=>$"地区：{(Edit.Region==""?"不限":Edit.Region)}    节点：{(Edit.NodeName==""?"自动":Edit.NodeName)}";
    public string Profile=>"专用配置  "+Browser.Profile;
    public void Selected()=>Change(nameof(Preference));
}

internal static class Local
{
    static string Program(string name, string manual, IEnumerable<string> defaults)
    {
        var paths=manual.Length>0 ? new[]{Directory.Exists(manual)?Path.Combine(manual,name):manual} : defaults;
        return paths.FirstOrDefault(p=>Path.IsPathFullyQualified(p) && !p.StartsWith(@"\\") &&
            Path.GetFileName(p).Equals(name,StringComparison.OrdinalIgnoreCase) && File.Exists(p))
            ?? throw new Problem($"未找到 {name}，请在维护页安装或选择正确的程序路径。");
    }
    public static string Edge(Settings s)=>Program("msedge.exe",s.EdgePath,
        new[]{Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.ProgramFiles,
            Environment.SpecialFolder.LocalApplicationData}.Select(f=>Path.Combine(Environment.GetFolderPath(f),@"Microsoft\Edge\Application\msedge.exe")));
    public static string Skyline(Settings s)=>Program("skyline.exe",s.CliPath,
        new[]{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Skyline CLI\skyline.exe")}
        .Concat((Environment.GetEnvironmentVariable("PATH")??"").Split(';',StringSplitOptions.RemoveEmptyEntries)
            .Select(p=>Path.Combine(p.Trim('"'),"skyline.exe"))));
    static string Hash(string path)
    {
        using var stream=File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }
    public static void Verify(string path)
    {
        var core=Path.Combine(Path.GetDirectoryName(path)!,"core");
        var binary=Path.Combine(core,"skyline-core.exe");
        if(!File.Exists(binary) || !File.Exists(Path.Combine(core,"skyline-core.version")))
            throw new Problem("Skyline 核心组件不完整，请通过官方安装包修复。");
        if(Hash(path)!="d9ed31cd6610848dfae1353d9685125a3100735f1dcc65bece0485535ebd8b3b" ||
           Hash(binary)!="2c20aef1658b2164fc9ed9343cc146b83a1095c0170b9b539c2ef4df868b7102")
            throw new Problem("CLI 或核心与已核验的官方 v3.1.5 x64 不一致，请核对版本。");
    }
    public static void Startup(bool enable)
    {
        using var key=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        if(enable) key.SetValue("GPTDesktop",'"'+Environment.ProcessPath+'"');
        else key.DeleteValue("GPTDesktop",false);
    }
    public static string Logs=>Path.Combine(App.Root,"Logs");
    public static void Log(Exception ex)
    {
        var entry=$"{DateTimeOffset.Now:u} {ex.GetType().Name}\n";
        _=Task.Run(()=>{
            try {
                Directory.CreateDirectory(Logs);
                foreach(var f in new DirectoryInfo(Logs).EnumerateFiles("host-????????.log"))
                    if(f.LastWriteTimeUtc<DateTime.UtcNow.AddDays(-7)) f.Delete();
                string path=Path.Combine(Logs,$"host-{DateTime.Now:yyyyMMdd}.log");
                if(!File.Exists(path) || new FileInfo(path).Length<10485760) File.AppendAllText(path,entry);
            } catch { }
        });
    }
}
