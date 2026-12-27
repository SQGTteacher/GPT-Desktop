using System.ComponentModel;
using System.Windows.Threading;
using System.Text.Json;
using Microsoft.Win32;
using System.Net.NetworkInformation;

namespace GPTDesktop;

public partial class MainWindow:Window
{
    readonly Storage storage=new(Path.Combine(App.Root,"Config"));
    readonly Browser browser=new();
    readonly ViewModel vm=new();
    readonly Network vpn;
    readonly DispatcherTimer tick=new(){Interval=TimeSpan.FromMilliseconds(300)};
    readonly Forms.NotifyIcon tray=new(){Text="GPT Desktop",Icon=System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!)};
    Settings saved=new();
    Node[] list=[];
    CancellationTokenSource? command;
    bool initialized,exiting,done,selecting,loading=true;
    int attempts;
    long next;
    public MainWindow():this(false) {}
    internal MainWindow(bool checkOnly)
    {
        InitializeComponent();
        DataContext=vm;
        vpn=new(vm,browser);
        vpn.NodesLoaded=Fill;
        if(checkOnly)
        {
            Loaded-=Start;
            Closing-=ClosingHost;
            tray.Dispose();
            return;
        }
        browser.SettingsRequested=ShowPanel;
        browser.Closed=()=>QuitCore(true);
        tray.DoubleClick+=(_,_)=>BringBack();
        var menu=new Forms.ContextMenuStrip();
        menu.Items.Add("返回 ChatGPT",null,(_,_)=>BringBack());
        menu.Items.Add("打开设置",null,(_,_)=>ShowPanel());
        menu.Items.Add("检查网络",null,(_,_)=>{ShowPanel();Check(this,new());});
        menu.Items.Add("退出",null,(_,_)=>Quit());
        tray.ContextMenuStrip=menu;
        tray.Visible=true;
        tick.Tick+=Tick;
    }
    internal void CheckLayout()
    {
        Fill([]);
        foreach(var theme in new[]{"跟随系统","深色","浅色"})
        {
            Apply(new Settings{Theme=theme});
            for(int i=0;i<Tabs.Items.Count;i++)
            {
                Tabs.SelectedIndex=i;
                UpdateLayout();
                if(i==0)
                {
                    foreach(var box in new[]{Regions,Nodes})
                    {
                        box.IsDropDownOpen=true;
                        box.UpdateLayout();
                        if(box.Template.FindName("PART_Popup",box) is not System.Windows.Controls.Primitives.Popup {IsOpen:true} popup)
                            throw new InvalidOperationException();
                        popup.Child.UpdateLayout();
                        if(box.ItemContainerGenerator.ContainerFromIndex(0) is not ComboBoxItem row || row.ActualHeight<47)
                            throw new InvalidOperationException();
                        box.IsDropDownOpen=false;
                    }
                }
                if(!IsLoaded || Tabs.ActualWidth<100 || Tabs.ActualHeight<100)
                    throw new InvalidOperationException();
            }
        }
    }
    void ShowPanel()
    {
        if(exiting) return;
        Show();
        if(WindowState==WindowState.Minimized) WindowState=WindowState.Normal;
        Activate();
    }
    public void BringBack()
    {
        if(browser.Running && !exiting) browser.FocusMain();
        else ShowPanel();
    }
    void Apply(Settings s)
    {
        saved=browser.Options=s;
        bool dark=s.Theme=="深色" || (s.Theme=="跟随系统" &&
            Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1) is 0);
        void Color(string key,string light,string night)
        {
            var brush=new System.Windows.Media.BrushConverter().ConvertFromString(dark?night:light);
            Application.Current.Resources[key]=brush;
        }
        Color("Surface","#F1F5F8","#161C24");
        Color("Panel","#FFFFFF","#222B36");
        Color("Ink","#182432","#F3F6FB");
        Color("Line","#CBD5E1","#526274");
        Color("Action","#E9EFF5","#344253");
        Color("Muted","#475569","#CAD5E3");
        Application.Current.Resources["ControlHeight"]=s.Large?54d:48d;
    }
    static Settings Copy(Settings s)=>JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;
    async void Start(object sender,RoutedEventArgs e)
    {
        if(initialized) return;
        initialized=true;
        NetworkChange.NetworkAddressChanged+=NetworkChanged;
        SystemEvents.PowerModeChanged+=Power;
        tick.Start();
        await Work(async ct=>{
            var model=await Task.Run(storage.Load,ct);
            Apply(model);
            vm.Edit=Copy(saved);
            Fill([]);
            loading=false;
            if(storage.Recovered){vm.Message="配置异常，已恢复备份或默认值。请核对后保存。";return;}
            await InspectEdge(saved,ct,false);
            await vpn.Init(saved,ct);
            var state=await vpn.Probe(ct);
            if(!state.Up && saved.AutoConnect) await vpn.Connect(saved,ct);
            if(saved.AutoOpen && vpn.Online) await Launch(saved,ct);
            else vm.Message=vpn.Online?"已连接，可打开 ChatGPT。":"请登录或连接 Skyline。";
        });
    }
    void NetworkChanged(object? sender,EventArgs e)=>Dispatcher.BeginInvoke(()=>next=Environment.TickCount64+2500);
    void Power(object sender,PowerModeChangedEventArgs e)
    {
        if(e.Mode==PowerModes.Resume) NetworkChanged(null,e);
    }
    async Task Work(Func<CancellationToken,Task> job,bool quiet=false)
    {
        if(exiting || command!=null) return;
        using var source=new CancellationTokenSource();
        command=source;
        vm.Busy=true;
        try {await job(source.Token);}
        catch(OperationCanceledException) {vm.Message="操作已取消，请重新检查状态。";}
        catch(Exception ex)
        {
            if(saved.LogErrors) Local.Log(ex);
            vm.Message=ex switch
            {
                Problem=>ex.Message,
                UnauthorizedAccessException=>"没有访问权限，请检查本地目录和安装。",
                JsonException=>"CLI 响应格式异常，未继续操作。",
                NotSupportedException=>"配置版本过新，请升级程序。",
                IOException=>"文件或进程通信失败，请检查目录、磁盘和依赖。",
                _=>"操作失败，请检查依赖或查看本地错误类型。"
            };
            if(!quiet) ShowPanel();
        }
        finally
        {
            command=null;
            vm.Busy=false;
            if(!quiet) next=Environment.TickCount64+15000;
        }
    }
    async void Tick(object? sender,EventArgs e)
    {
        if(exiting) return;
        try {browser.Tick();}
        catch(Exception ex){if(saved.LogErrors) Local.Log(ex);tick.Interval=TimeSpan.FromSeconds(3);}
        if(exiting || command!=null || !vpn.Initialized || Environment.TickCount64<next) return;
        next=Environment.TickCount64+20000;
        await Work(async ct=>{
            bool was=vpn.Online;
            try
            {
                var s=await vpn.Probe(ct);
                if(s.Up)
                {
                    attempts=0;
                    if(!was) vm.Message="网络已恢复，原页面未刷新。";
                    return;
                }
                if(s.Free && s.LoggedIn==true && saved.Reconnect && vpn.CanRetry && attempts<saved.Retries)
                {
                    attempts++;
                    next=Environment.TickCount64+(5000L<<attempts);
                    await vpn.Connect(saved,ct,true);
                }
            }
            finally
            {
                if(was && !vpn.Online && browser.Running)
                {
                    tray.ShowBalloonTip(5000,"Skyline 连接异常","宿主已暂停打开网页。Edge 仍可能直连。",Forms.ToolTipIcon.Warning);
                    ShowPanel();
                }
            }
        },true);
    }
    async Task InspectEdge(Settings s,CancellationToken ct,bool required)
    {
        try
        {
            var version=await Task.Run(()=>FileVersionInfo.GetVersionInfo(Local.Edge(s)).ProductVersion,ct);
            vm.EdgeVersion="Microsoft Edge  "+version;
        }
        catch(Problem) when(!required){vm.EdgeVersion="未找到 Edge，请指定路径。";}
    }
    async Task Launch(Settings s,CancellationToken ct)
    {
        if(!(await vpn.Probe(ct)).Up) throw new Problem("VPN 未连接，已暂停打开页面。");
        await InspectEdge(s,ct,true);
        vm.Message="正在启动 Microsoft Edge…";
        await browser.Open(Local.Edge(s),ct);
        vm.Message="已启动 Edge。可通过托盘返回设置。";
        Hide();
    }
    Settings Draft()
    {
        if(loading) throw new Problem("无法读取现有设置，为保护原文件已停止保存。");
        if(Invalid(Tabs)) throw new Problem("请修正输入框中的无效数值。");
        var s=Copy(vm.Edit);
        s.Validate();
        return s;
    }
    static bool Invalid(DependencyObject o)
    {
        if(Validation.GetHasError(o))return true;
        for(int i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(o);i++)
            if(Invalid(System.Windows.Media.VisualTreeHelper.GetChild(o,i)))return true;
        return false;
    }
    async Task Commit(Settings s)
    {
        await Task.Run(()=>storage.Save(s));
        if(saved.CliPath!=s.CliPath) vpn.Invalidate();
        var change=s.AutoStart!=saved.AutoStart;
        Apply(s);
        if(change || s.AutoStart) await Task.Run(()=>Local.Startup(s.AutoStart));
        vm.Message="已保存设置。启动选项将在下次启动时生效。";
    }
    async void Save(object o,RoutedEventArgs e)=>await Work(_=>Commit(Draft()));
    async void Check(object o,RoutedEventArgs e)=>await Work(async ct=>{
        var s=Draft();
        await InspectEdge(s,ct,false);
        await vpn.Init(s,ct);
        var state=await vpn.Probe(ct);
        vm.Message="已检查 CLI 和连接状态。";
        if(state.LoggedIn==true) Fill(await vpn.List(ct));
    });
    async void Connect(object o,RoutedEventArgs e)=>await Work(async ct=>{
        var s=Draft();
        await Commit(s);
        await vpn.Init(s,ct);
        attempts=0;
        await vpn.Connect(s,ct);
    });
    async void Disconnect(object o,RoutedEventArgs e)=>await Work(async ct=>{
        if(!vpn.Initialized) throw new Problem("请先检查连接。");
        await vpn.Disconnect(ct);
    });
    async void OpenPage(object o,RoutedEventArgs e)=>await Work(async ct=>{
        if(browser.Running) {browser.FocusMain();Hide();return;}
        var s=Draft();
        await vpn.Init(s,ct);
        await Launch(s,ct);
    });
    async void Login(object o,RoutedEventArgs e)=>await Work(async ct=>{
        var name=Username.Text.Trim();
        var secret=Password.Password;
        Password.Clear();
        try
        {
            await vpn.Init(Draft(),ct);
            await vpn.Login(name,secret,ct);
            Username.Clear();
            Fill(await vpn.List(ct));
        }
        finally {secret=string.Empty;}
    });
    async void Logout(object o,RoutedEventArgs e)
    {
        if(!Ask("退出本机 Skyline CLI 账号？"))return;
        await Work(async ct=>{await vpn.Init(Draft(),ct);await vpn.Logout(ct);Fill([]);});
    }
    async void Details(object o,RoutedEventArgs e)=>await Work(async ct=>{
        await vpn.Init(Draft(),ct);await vpn.Details(ct);
    });
    async void Refresh(object o,RoutedEventArgs e)=>await Work(async ct=>{
        await vpn.Init(Draft(),ct);
        Fill(await vpn.List(ct,true));
        vm.Message=list.Length==0?"未获取可用节点，请检查账号和 CLI。":$"已读取 {list.Length} 个节点。";
    });
    void Fill(Node[] items)
    {
        selecting=true;
        list=items;
        Regions.ItemsSource=new[]{"不限地区"}.Concat(list.Select(n=>n.Region).Append(vm.Edit.Region)
            .Where(x=>x!="").Distinct()).ToArray();
        Regions.SelectedIndex=0;
        if(vm.Edit.Region!="")Regions.SelectedItem=vm.Edit.Region;
        FillNodes();
        selecting=false;
    }
    void FillNodes()
    {
        var s=vm.Edit;
        var matches=list.Where(n=>s.Region=="" || n.Region==s.Region).ToArray();
        Nodes.ItemsSource=new object[]{"自动选择","固定 · 新加坡 14 号"}.Concat(matches).ToArray();
        Nodes.SelectedIndex=s.NodeName=="" && s.NodeId=="" ? 0 : -1;
        var found=matches.FirstOrDefault(n=>s.NodeId!=""?n.Id==s.NodeId:n.Name==s.NodeName);
        if(s.NodeName!="" && Wire.Singapore14(new Node(s.NodeId,s.NodeName,s.Region,true,"",false)))
            found=matches.FirstOrDefault(Wire.Singapore14);
        if(s.NodeName==Wire.DefaultNode || (found==null && s.NodeName!="" && Wire.Singapore14(new Node(s.NodeId,s.NodeName,s.Region,true,"",false))))Nodes.SelectedIndex=1;
        else if(found!=null)Nodes.SelectedItem=found;
    }
    void RegionChanged(object o,SelectionChangedEventArgs e)
    {
        if(selecting)return;
        vm.Edit.Region=Regions.SelectedIndex>0?Regions.SelectedItem.ToString()!:"";
        vm.Edit.NodeId=vm.Edit.NodeName="";
        selecting=true;FillNodes();selecting=false;
        vm.Selected();
    }
    void NodeChanged(object o,SelectionChangedEventArgs e)
    {
        if(selecting)return;
        var n=Nodes.SelectedItem as Node;
        vm.Edit.NodeId=n?.Id??"";
        vm.Edit.NodeName=Nodes.SelectedIndex==1?Wire.DefaultNode:n?.Name??"";
        vm.Selected();
    }
    void Pick(bool cli)
    {
        string file=cli?"skyline.exe":"msedge.exe";
        var dialog=new OpenFileDialog{Filter=file+"|"+file};
        if(dialog.ShowDialog(this)!=true)return;
        var s=Copy(vm.Edit);
        if(cli)s.CliPath=dialog.FileName;else s.EdgePath=dialog.FileName;
        vm.Edit=s;
    }
    void PickCli(object o,RoutedEventArgs e)=>Pick(true);
    void PickEdge(object o,RoutedEventArgs e)=>Pick(false);
    void Shell(string target)
    {
        try{Process.Start(new ProcessStartInfo(target){UseShellExecute=true})?.Dispose();}
        catch{vm.Message="无法打开，请检查默认应用。";}
    }
    void Install(object o,RoutedEventArgs e)=>Shell("https://github.com/skyline-projext/skylinevpn-cli/releases/tag/v3.1.5");
    void EdgeSite(object o,RoutedEventArgs e)=>Shell("https://www.microsoft.com/edge/download");
    async Task Folder(string path)=>await Work(async ct=>{await Task.Run(()=>Directory.CreateDirectory(path),ct);Shell(path);});
    async void ConfigFolder(object o,RoutedEventArgs e)=>await Folder(Path.Combine(App.Root,"Config"));
    async void LogsFolder(object o,RoutedEventArgs e)=>await Folder(Local.Logs);
    async void Export(object o,RoutedEventArgs e)
    {
        var dialog=new SaveFileDialog{FileName="GPTDesktop-diagnostics.json",Filter="JSON|*.json"};
        if(dialog.ShowDialog(this)!=true)return;
        await Work(async ct=>{
            await File.WriteAllTextAsync(dialog.FileName,JsonSerializer.Serialize(new{
                os=Environment.OSVersion.VersionString,runtime=Environment.Version.ToString(),
                cli=vpn.Version,phase=vpn.Phase,edge=browser.Running,configuration=saved.SchemaVersion}),ct);
            vm.Message="已导出本机诊断。";
        });
    }
    bool Ask(string question)=>MessageBox.Show(this,question,"GPT Desktop",MessageBoxButton.YesNo,
        MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
    async void Reset(object o,RoutedEventArgs e)
    {
        if(!Ask("恢复设置默认值？浏览器数据和 Skyline 登录将保留。"))return;
        await Work(async _=>{Draft();await Commit(new());vm.Edit=Copy(saved);Fill([]);});
    }
    async void ClearData(object o,RoutedEventArgs e)
    {
        if(!Ask("清除 Cookie 会使站点退出登录。继续打开专用 Edge 的清理界面？"))return;
        await Work(_=>{
            if(!browser.Running) throw new Problem("请先打开专用 ChatGPT 窗口。");
            var start=new ProcessStartInfo(Local.Edge(saved)){UseShellExecute=false};
            start.ArgumentList.Add("--user-data-dir="+Browser.Profile);
            start.ArgumentList.Add("edge://settings/clearBrowserData");
            Process.Start(start)?.Dispose();
            return Task.CompletedTask;
        });
    }
    void Cancel(object o,RoutedEventArgs e)=>command?.Cancel();
    void HidePanel(object o,RoutedEventArgs e)=>Hide();
    void Exit(object o,RoutedEventArgs e)=>Quit();
    void ClosingHost(object? sender,CancelEventArgs e)
    {
        if(done)return;
        e.Cancel=true;
        if(saved.ToTray) Hide();else Dispatcher.BeginInvoke(Quit);
    }
    void Quit()=>QuitCore(false);
    async void QuitCore(bool mainClosed)
    {
        if(exiting)return;
        exiting=true;
        tick.Stop();
        command?.Cancel();
        vm.Message="正在关闭受管窗口…";
        try
        {
            while(command!=null)await Task.Delay(100);
            if(!await browser.CloseAsync())
            {
                exiting=false;
                tick.Start();
                ShowPanel();
                vm.Message="Edge 仍有窗口，请处理网页的关闭确认后重试。";
                return;
            }
            if(WindowPolicy.DisconnectOnExit(mainClosed,saved.DisconnectOnExit) && vpn.Initialized)
            {
                using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(10));
                await vpn.Disconnect(deadline.Token);
            }
        }
        catch(Exception ex){if(saved.LogErrors) Local.Log(ex);}
        if(!exiting)return;
        NetworkChange.NetworkAddressChanged-=NetworkChanged;
        SystemEvents.PowerModeChanged-=Power;
        browser.Dispose();
        tray.Visible=false;
        tray.ContextMenuStrip?.Dispose();
        tray.Dispose();
        done=true;
        Application.Current.Shutdown();
    }
}
