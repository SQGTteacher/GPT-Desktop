using System.Text.Json;

namespace GPTDesktop;

internal sealed class Network(ViewModel view, Browser browser)
{
    public Action<Node[]>? NodesLoaded;
    readonly Lease lease=new();
    Cli? current;
    string file="";
    int timeout;
    string retryId="", retryName="";
    public bool Initialized=>current!=null;
    public bool Online {get;private set;}
    public bool CanRetry=>retryId!="" || retryName!="";
    public string Version {get;private set;}="";
    public string Phase {get;private set;}="未检测";
    public string Backend {get;private set;}="";
    public void Forget()
    {
        lease.Drop();
        retryId=retryName="";
    }
    public void Invalidate()
    {
        Forget();
        current=null;
        Online=false;
        browser.Network="未检测";
        view.State="等待检查 Skyline";
        view.Light="#998459";
    }
    public async Task Init(Settings s,CancellationToken ct)
    {
        var path=await Task.Run(()=>Local.Skyline(s),ct);
        if(current!=null && path==file && timeout==s.Timeout) return;
        if(path!=file) Invalidate();
        view.Message="正在读取 CLI 版本和命令帮助…";
        var cli=new Cli(path,s.Timeout);
        Version=(await cli.Read(ct,"version")).Text("version");
        var help=await cli.Run(ct,["--help"]);
        var connect=await cli.Run(ct,["connect","--help"]);
        if(!help.Contains("--json") || !connect.Contains("--mode") || !connect.Contains("smart") ||
           !connect.Contains("--best")) throw new Problem("此 CLI 未确认支持 Smart 和 JSON。");
        file=path;
        timeout=s.Timeout;
        current=cli;
        view.Message="正在检查 Skyline 服务状态…";
        view.Version=$"Skyline CLI {Version}  ·  {path}";
    }
    public async Task<Snapshot> Probe(CancellationToken ct)
    {
        try
        {
            var s=Wire.Status(await current!.Read(ct,"status"));
            if(s.Up && !lease.Owns(s)) Forget();
            else lease.Observe(s);
            Backend=s.Backend;
            Phase=s.ExternalApp?"external_app":s.State;
            Online=s.Up;
            var state=s.State switch{"connected"=>"已连接","connecting"=>"连接中","disconnecting"=>"断开中",_=>"未连接"};
            view.Light=s.Up?"#13946A":"#C87824";
            browser.Network=s.Up?"已连接":"未连接";
            var owner=s.Up?(lease.Owns(s)?"本机受管":"复用"):"";
            view.State=s.ExternalApp?"复用 Skyline 官方客户端连接 · 节点及模式由官方客户端管理":$"{state}  {s.Mode}  {s.NodeName}  {owner}   ·   服务 {s.Backend}";
            view.Account=s.LoggedIn switch{
                true=>$"已登录   {s.Plan}   {(s.Expiry==""?"":"到期 "+s.Expiry)}",
                false=>"尚未登录 Skyline",_=>"账号状态未知"};
            return s;
        }
        catch
        {
            Online=false;
            Phase="未知";
            view.State="无法确认 Skyline 状态，已暂停宿主导航。";
            view.Light="#BE5047";
            browser.Network="状态未知";
            throw;
        }
    }
    public async Task<Node[]> List(CancellationToken ct,bool refresh=false)
    {
        var data=await current!.Read(ct,refresh?["nodes","--refresh"]:["nodes"]);
        return Wire.Nodes(data);
    }
    static void RequireFree(Snapshot s)
    {
        if(s.ExternalApp) throw new Problem("请在 Skyline 官方客户端中管理当前连接。");
        if(!s.Free) throw new Problem($"未执行操作。连接状态 {s.State}，后台状态 {s.Backend}，请检查 Skyline 授权与服务。");
    }
    public async Task Connect(Settings settings,CancellationToken ct,bool retry=false)
    {
        var before=await Probe(ct);
        if(before.Up) {view.Message="已复用当前 VPN，保持节点和模式。";return;}
        RequireFree(before);
        if(before.LoggedIn==false) throw new Problem("请在「账号」登录 Skyline 后连接。");
        view.Message="正在读取节点…";
        var nodes=await List(ct);
        if(!retry) NodesLoaded?.Invoke(nodes);
        var target=retry?Wire.Select(nodes,retryId,retryName,"",false):
            Wire.Select(nodes,settings.NodeId,settings.NodeName,settings.Region,settings.Best);
        before=await Probe(ct);
        if(before.Up) {view.Message="已复用当前 VPN，保持节点和模式。";return;}
        RequireFree(before);
        view.Message=retry?"正在重连原节点…":"正在建立智能分流连接…";
        Phase="connecting";
        var expected=target=="--best"?null:nodes.Single(n=>n.Name==target || n.Id==target);
        var data=await current!.Read(ct,Wire.SmartCommand(target));
        var after=await Probe(ct);
        for(int i=0;i<5 && after.State=="connecting";i++)
        {
            await Task.Delay(1000,ct);
            after=await Probe(ct);
        }
        Wire.ConfirmSmart(data,after,expected);
        lease.Claim(before,data,after);
        if(lease.Owns(after))
        {
            var match=nodes.Where(n=>n.Id==after.NodeKey || n.Name==after.NodeKey).ToArray();
            if(match.Length==1) {retryId=match[0].Id;retryName=match[0].Name;}
        }
        view.Message=lease.Owns(after)?"智能分流已连接。":"已连接。归属未确认，退出时将保留连接。";
    }
    public async Task Disconnect(CancellationToken ct)
    {
        var s=await Probe(ct);
        if(s.ExternalApp) throw new Problem("当前连接属于 Skyline 官方客户端，请在官方客户端中断开。");
        if(!lease.Owns(s)) throw new Problem("不能确认连接仍归本程序管理，已保留。请在原客户端操作。");
        Forget();
        Phase="disconnecting";
        var result=await current!.Read(ct,"disconnect");
        var after=await Probe(ct);
        view.Message=result.Flag("disconnected")==true && after.Free?"已断开受管连接。":"未确认断开，请检查当前连接。";
    }
    public async Task Login(string user,string password,CancellationToken ct)
    {
        if(user.Length==0 || user.StartsWith('-') || password.Length==0 || password.Contains('\n') || password.Contains('\r'))
            throw new Problem("请输入有效的账号和单行密码。");
        var help=await current!.Run(ct,["login","--help"]);
        string flag=user.Contains('@')?"--email":"--username";
        if(!help.Contains("--password-stdin") || !help.Contains(flag)) throw new Problem("CLI 不支持标准输入登录。");
        var state=await Probe(ct);
        RequireFree(state);
        if(state.LoggedIn!=false) throw new Problem("请先检查当前登录状态。");
        await Task.Run(()=>Local.Verify(file),ct);
        Wire.Data(await current.Run(ct,["--json","login",flag,user,"--password-stdin"],password));
        if((await Probe(ct)).LoggedIn!=true) throw new Problem("未确认登录，请检查账号与网络。");
        view.Message="Skyline 登录成功，请在网络页连接。";
    }
    public async Task Logout(CancellationToken ct)
    {
        RequireFree(await Probe(ct));
        Forget();
        await current!.Read(ct,"logout");
        await Probe(ct);
        view.Message="已退出 Skyline 账号。";
    }
    public async Task Details(CancellationToken ct)
    {
        await Probe(ct);
        var a=await current!.Read(ct,"account");
        if(a.Field("account").ValueKind==JsonValueKind.Object) a=a.Field("account");
        var info=new List<string>();
        foreach(var (k,label) in new[]{("plan","套餐"),("expires_at","到期"),("traffic_remaining","剩余流量"),
            ("traffic_down","下载量"),("traffic_up","上传量"),("device_limit","设备上限")})
            if(a.Text(k)!="") info.Add(label+" "+a.Text(k));
        if(info.Count>0) view.Account=string.Join("   ",info);
        view.Message="已查询套餐，仅显示可识别的字段。";
    }
}
