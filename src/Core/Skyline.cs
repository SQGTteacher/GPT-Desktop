using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Text;
using System.Text.Json;

namespace GPTDesktop;

public sealed class Problem(string message) : Exception(message);

public sealed class Cli(string path, int timeout)
{
    public static ProcessStartInfo Invocation(string file, params string[] args)
    {
        var utf8 = new UTF8Encoding(false);
        var p = new ProcessStartInfo(file)
        {
            UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden,
            RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true,
            StandardInputEncoding = utf8, StandardOutputEncoding = utf8, StandardErrorEncoding = utf8,
            WorkingDirectory = Path.GetDirectoryName(file)!
        };
        p.Environment["SKYLINE_CLI_NO_REPORT"] = "1";
        foreach (var a in args) p.ArgumentList.Add(a);
        return p;
    }

    public async Task<string> Run(CancellationToken token, string[] args, string? secret = null)
    {
        token.ThrowIfCancellationRequested();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(timeout));
        var ct = limit.Token;
        using var p = Process.Start(Invocation(path, args)) ?? throw new Problem("无法启动 Skyline。");
        try
        {
            var output = p.StandardOutput.ReadToEndAsync(ct);
            var error = p.StandardError.ReadToEndAsync(ct);
            if (secret != null)
                await p.StandardInput.WriteLineAsync(secret.AsMemory(),ct);
            p.StandardInput.Close();
            await Task.WhenAll(output,error,p.WaitForExitAsync(ct)).WaitAsync(ct);
            return p.ExitCode switch
            {
                0 => await output,
                1 => throw Failure(await output,args),
                2 => throw new Problem("命令不兼容，请核对 CLI 版本。"),
                3 => throw new Problem("请先在「账号」登录 Skyline。"),
                4 => throw new Problem("VPN 组件不可用，请检查安装与系统授权。"),
                5 => throw new Problem("Skyline 操作已取消。"),
                6 => throw new Problem("官方桌面端正在管理连接，已保留原会话。"),
                _ => throw new Problem("Skyline 命令失败，请检查网络、账号、套餐及剩余流量。")
            };
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new Problem("Skyline 响应超时，请重新检查连接状态。");
        }
        finally
        {
            try { if (!p.HasExited) p.Kill(false); } catch (Exception) { /* 仅回收本次命令 */ }
        }
    }

    public static Problem Failure(string raw,string[] args)
    {
        string code="";
        try
        {
            using var doc=JsonDocument.Parse(raw);
            code=doc.RootElement.Field("error").Text("code");
        }
        catch(JsonException) {}
        string action=args.FirstOrDefault(x=>x!="--json") switch {
            "nodes"=>"读取节点","status"=>"查询状态","connect"=>"连接节点","login"=>"登录",
            "account"=>"查询套餐","disconnect"=>"断开连接",_=>"执行命令"};
        string reason=code switch {
            "NETWORK"=>"网络请求失败，请检查网络",
            "NODE_NOT_FOUND"=>"找不到节点，请刷新列表",
            "NODE_AMBIGUOUS"=>"节点名称不唯一，请重新选择",
            "BACKEND_UNAVAILABLE"=>"后台组件不可用，请检查授权",
            "LOGIN_REQUIRED"=>"请重新登录",
            _=>"请检查 Skyline 服务、系统授权及账号状态"
        };
        return new Problem($"{action}失败。{reason}（CLI 退出码 1）。");
    }
    public async Task<JsonElement> Read(CancellationToken token, params string[] args) =>
        Wire.Data(await Run(token,["--json",..args]));
}

public record Node(string Id,string Name,string Region,bool Available,string Load,bool Last)
{
    public override string ToString() => $"{Region}  {Name}  {(Available ? Load : "不可用")}{(Last ? " · 上次" : "")}";
}
public record Snapshot(string State,string Mode,string Owner,string Since,string NodeKey,string NodeName,
                       bool? LoggedIn,string Backend,string Plan,string Expiry)
{
    public bool ExternalApp => Owner=="app" && Backend=="in_use_by_app";
    public bool Up => State=="connected";
    public bool Free => State=="disconnected" && Owner is "" or "cli" or "none" or "unknown"
        && Backend!="in_use_by_app";
    public bool Identifiable => Up && Owner=="cli" && Mode=="smart" && Since!="" && Since!="0" && NodeKey!="";
}
public class Lease
{
    private Snapshot? held;
    public void Observe(Snapshot s)
    {
        if(!s.Identifiable || held?.Since!=s.Since || held.NodeKey!=s.NodeKey) Drop();
    }
    public void Claim(Snapshot before, JsonElement result, Snapshot after)
    {
        Drop();
        if(before.Free && after.Identifiable && result.Flag("connected")==true && result.Flag("already")==false &&
           result.Flag("switched")==false && result.Text("mode")=="smart" &&
           Wire.Key(result.Field("node"))==after.NodeKey) held=after;
    }
    public bool Owns(Snapshot current) { Observe(current); return held!=null; }
    public void Drop() => held=null;
}
public static class Wire
{
    public static JsonElement Field(this JsonElement e,string key) =>
        e.ValueKind==JsonValueKind.Object && e.TryGetProperty(key,out var v) ? v : default;
    public static string Scalar(this JsonElement e) => e.ValueKind is JsonValueKind.String or JsonValueKind.Number ? e.ToString() : "";
    public static string Text(this JsonElement e,string key) => e.Field(key).Scalar();
    public static bool? Flag(this JsonElement e,string key) => e.Field(key).ValueKind switch
    {JsonValueKind.True=>true,JsonValueKind.False=>false,_=>null};
    public static JsonElement Data(string raw)
    {
        using var doc=JsonDocument.Parse(raw);
        var root=doc.RootElement;
        if(root.Flag("ok")!=true || root.Field("data").ValueKind is not (JsonValueKind.Object or JsonValueKind.Array))
            throw new Problem("无法识别 Skyline JSON，已停止操作。");
        return root.Field("data").Clone();
    }
    public static string Key(JsonElement n) => n.Text("nodeid")!="" ? "nodeid:"+n.Text("nodeid") : n.Text("id")!="" ? n.Text("id") : n.Text("name")!="" ? n.Text("name") : n.Scalar();
    public static Snapshot Status(JsonElement data)
    {
        var c=data.Field("connection"); var a=data.Field("account"); var b=data.Field("backend");
        var n=c.Field("node");
        var state=c.Text("status").Trim().ToLowerInvariant();
        if(state is not ("connected" or "disconnected" or "connecting" or "disconnecting"))
            throw new Problem("无法识别 connection.status，请检查 skyline --json status。");
        // Connection status drives display. Only a positively identified session can be released.
        var owner=c.Text("owner");
        var backendOwner=b.Text("owner");
        var backend=b.Text("state").Trim().ToLowerInvariant();
        // On Windows this status refers to the CLI tunnel only. The desktop app owns a separate session.
        if(backend=="in_use_by_app" && backendOwner=="app" && owner=="app")
            return new("connected","","app","","","",a.Flag("logged_in"),backend,a.Text("plan"),a.Text("expires_at"));
        if(state=="disconnected" && (b.Flag("connected")==true ||
            backendOwner is not ("" or "none" or "unknown" or "cli") || backend=="in_use_by_app"))
            throw new Problem("后台仍有其他连接，请在 Skyline 中确认当前会话。");
        if(state=="connected" && (b.Flag("connected")!=true || backendOwner!=owner || backend!="ready"))
            owner="";
        return new(state,c.Text("mode"),owner,c.Text("since_ms"),Key(n),
            n.Text("name")!=""?n.Text("name"):n.Scalar(),a.Flag("logged_in"),backend,a.Text("plan"),a.Text("expires_at"));
    }
    public static Node[] Nodes(JsonElement data)
    {
        var items=data.ValueKind==JsonValueKind.Array?data:data.Field("nodes");
        if(items.ValueKind!=JsonValueKind.Array) throw new Problem("无法识别节点列表，请核对 CLI 版本。");
        return items.EnumerateArray().Select(n=>new Node(n.Text("nodeid")==""?n.Text("id"):Key(n),n.Text("name"),n.Text("country"),
            n.Flag("maintenance")!=true && n.Flag("disabled")!=true && n.Flag("enabled")!=false &&
            n.Flag("available")!=false && n.Text("state") is "" or "available" or "online" or "ready",
            n.Text("users")==""?"":$"用户 {n.Text("users")}",n.Flag("last_used")==true))
            .Where(n=>n.Name!="").OrderBy(n=>n.Region).ToArray();
    }
    public const string DefaultNode="新加坡 14";
    public static bool Singapore14(Node n)
    {
        const RegexOptions opts=RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        const string region=@"(?:新加坡(?: *节点)?|新嘉坡|Singapore|SGP?|🇸🇬)";
        string name=n.Name.Normalize(NormalizationForm.FormKC).Trim();
        if(n.Region!="" && !Regex.IsMatch(n.Region.Trim(),"^"+region+"$",opts))return false;
        var prefix=Regex.IsMatch(n.Region.Trim(),"^"+region+"$",opts)?"*":"+";
        return Regex.IsMatch(name,@"^(?:"+region+@"[ #_.·-]*)"+prefix+@"0*14(?: *号)?$",opts);
    }
    public static string Select(Node[] nodes,string id,string name,string region,bool best)
    {
        bool fixedSingapore=name==DefaultNode || (name!="" && Singapore14(new Node(id,name,region,true,"",false)));
        var matches=nodes.Where(n=>fixedSingapore?Singapore14(n):id!=""?n.Id==id:name!="" && n.Name==name).ToArray();
        if(fixedSingapore && (matches.Length!=1 || !matches[0].Available || (id.StartsWith("nodeid:") && matches[0].Id!=id)))
            throw new Problem("未找到唯一可用的新加坡 14 号节点。请刷新节点并核对，未自动切换。");
        if(matches.Length>1) throw new Problem("节点标识重复，请重新选择。");
        var node=matches.SingleOrDefault(n=>n.Available);
        if(node==null && id.StartsWith("nodeid:")) throw new Problem("固定节点不可用，请刷新列表。");
        if(node==null && region!="") node=nodes.FirstOrDefault(n=>n.Region==region && n.Available && n.Last)
                                  ?? nodes.FirstOrDefault(n=>n.Region==region && n.Available);
        if(node==null && id=="" && name=="" && region=="") node=nodes.FirstOrDefault(n=>n.Last && n.Available);
        if(node==null) return best ? "--best" : throw new Problem("没有匹配的可用节点，请手动选择。");
        // 纯数字可能被 CLI 解释为列表序号，优先使用非数字 ID 或唯一名称
        if(!node.Id.StartsWith("nodeid:") && Safe(node.Id) && nodes.Count(n=>n.Id==node.Id)==1) return node.Id;
        if(Safe(node.Name) && nodes.Count(n=>n.Name.Contains(node.Name,StringComparison.OrdinalIgnoreCase))==1)
            return node.Name;
        throw new Problem("无法唯一识别节点，请改选其他节点。");
    }
    public static string[] SmartCommand(string target)=>["connect",target,"--mode","smart"];
    public static void ConfirmSmart(JsonElement result,Snapshot after,Node? expected)
    {
        var node=result.Field("node");
        if(result.Flag("connected")!=true || result.Text("mode")!="smart" ||
           !after.Up || after.ExternalApp || after.Mode!="smart")
            throw new Problem("未确认 Smart 已连接，请检查 Skyline 状态。");
        if(Key(node)=="" || Key(node)!=after.NodeKey ||
           expected!=null && ((expected.Id!="" && expected.Id!=after.NodeKey) ||
            expected.Name!=after.NodeName || expected.Name!=node.Text("name")))
            throw new Problem("连接返回的节点与目标不符，已保留当前连接，请核对节点。");
    }
    static bool Safe(string value) => value.Trim()==value && value.Length>0 && !value.StartsWith('-')
        && !value.All(char.IsDigit) && !value.Any(char.IsControl);
}
