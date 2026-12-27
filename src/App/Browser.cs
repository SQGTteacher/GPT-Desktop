using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Interop;
using System.Windows.Media;

namespace GPTDesktop;

internal static class Win
{
    internal delegate bool Callback(nint h,nint data);
    [StructLayout(LayoutKind.Sequential)] internal struct Rect { public int L,T,R,B; }
    [DllImport("user32")] internal static extern bool EnumWindows(Callback call,nint data);
    [DllImport("user32")] internal static extern int GetWindowThreadProcessId(nint h,out int pid);
    [DllImport("user32",CharSet=CharSet.Unicode)] internal static extern int GetClassName(nint h,StringBuilder s,int size);
    [DllImport("user32",CharSet=CharSet.Unicode)] internal static extern int GetWindowText(nint h,StringBuilder s,int size);
    [DllImport("user32")] internal static extern nint GetWindow(nint h,int cmd);
    [DllImport("user32",EntryPoint="GetWindowLongPtrW")] internal static extern nint Style(nint h,int index);
    [DllImport("user32")] internal static extern bool IsWindowVisible(nint h);
    [DllImport("user32")] internal static extern bool IsIconic(nint h);
    [DllImport("user32")] internal static extern bool IsZoomed(nint h);
    [DllImport("user32")] internal static extern bool ShowWindowAsync(nint h,int cmd);
    [DllImport("user32")] internal static extern bool SetForegroundWindow(nint h);
    [DllImport("user32")] internal static extern nint GetForegroundWindow();
    [DllImport("user32")] internal static extern bool PostMessageW(nint h,int msg,nint w,nint l);
    [DllImport("user32")] internal static extern bool GetWindowRect(nint h,out Rect r);
    [DllImport("user32")] internal static extern bool SetWindowPos(nint h,nint after,int x,int y,int w,int height,uint flags);
    [DllImport("user32")] internal static extern uint GetDpiForWindow(nint h);
    internal static string Title(nint h)
    {
        var text=new StringBuilder(160);
        GetWindowText(h,text,text.Capacity);
        return text.ToString();
    }
}

internal sealed class Browser : IDisposable
{
    Process? process;
    readonly List<nint> windows=[];
    readonly HashSet<nint> fitted=[];
    nint main, active, restoring;
    Window? bar;
    string last="";
    int ticks;
    public bool Running=>main!=0 && Valid(main);
    public static string Profile=>Path.Combine(App.Root,"BrowserData");
    public Action? SettingsRequested;
    public Action? Closed;
    public string Network="检查中";
    public Settings Options=new();
    public static ProcessStartInfo LaunchInfo(string path,string home)
    {
        var start=new ProcessStartInfo(path){UseShellExecute=false};
        start.ArgumentList.Add("--user-data-dir="+Profile);
        start.ArgumentList.Add("--app="+home);
        return start;
    }
    bool Valid(nint h)
    {
        if(process==null || process.HasExited) return false;
        Win.GetWindowThreadProcessId(h,out int pid);
        if(pid!=process.Id) return false;
        var name=new StringBuilder(64);
        Win.GetClassName(h,name,64);
        return WindowPolicy.Candidate(pid,process.Id,name.ToString(),Win.GetWindow(h,4)!=0,
            Win.IsWindowVisible(h),(Win.Style(h,-20)&0x80)!=0);
    }
    void Scan()
    {
        windows.RemoveAll(h=>!Valid(h));
        fitted.RemoveWhere(h=>!windows.Contains(h));
        if(process==null || process.HasExited) return;
        Win.EnumWindows((h,_)=>{
            if(!windows.Contains(h) && Valid(h)) windows.Add(h);
            return true;
        },0);
    }
    public async Task Open(string path,CancellationToken token)
    {
        if(Running) { FocusMain(); return; }
        Scan();
        if(windows.Any(Valid)) throw new Problem("请先关闭剩余的专用 Edge 窗口。");
        await Task.Run(()=>{
            using var machine=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Policies\Microsoft\Edge");
            using var user=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Policies\Microsoft\Edge");
            if(machine?.GetValue("UserDataDir")!=null || user?.GetValue("UserDataDir")!=null)
                throw new Problem("系统策略覆盖了 Edge 配置目录，已停止启动。");
            Directory.CreateDirectory(Profile);
        },token);
        token.ThrowIfCancellationRequested();
        process?.Dispose();
        process=null;
        var existing=await Task.Run(()=>EdgeReuse.Find(path),token).WaitAsync(TimeSpan.FromSeconds(5),token);
        if(existing!=null)
        {
            process=existing;
            Scan();
            if(windows.Count>0)
            {
                process.Dispose();
                process=null;
                windows.Clear();
                throw new Problem("专用配置已有窗口在使用。请先关闭专用 Edge，再重新打开。");
            }
        }
        token.ThrowIfCancellationRequested();
        var launched=Process.Start(LaunchInfo(path,Options.Homepage)) ?? throw new Problem("Edge 启动失败。");
        process=launched;
        // Only adopt windows of this exact live browser process. No title-based fallback.
        for(int i=0;i<80;i++)
        {
            await Task.Delay(200);
            if(process.HasExited)
            {
                if(existing==null || existing.HasExited)break;
                process.Dispose();
                process=existing;
                existing=null;
            }
            Scan();
            if(windows.Count>0)
            {
                existing?.Dispose();
                main=active=windows[0];
                if(Options.Maximize) Win.ShowWindowAsync(main,3);
                FocusMain();
                return;
            }
            if(token.IsCancellationRequested) break;
        }
        existing?.Dispose();
        throw new Problem("未识别到独立 Edge 窗口。若已复用后台实例，请关闭专用配置的窗口并检查 Edge 启动增强与后台运行设置。");
    }
    public void FocusMain()=>Activate(main);
    void Activate(nint h)
    {
        if(h==0 || !Valid(h)) return;
        if(Win.IsIconic(h)) Win.ShowWindowAsync(h,9);
        Win.SetForegroundWindow(h);
    }
    void CloseOne(nint h)
    {
        if(Valid(h)) Win.PostMessageW(h,0x10,0,0);
    }
    public void Tick()
    {
        if(process==null || main==0) return;
        if(++ticks%4==0) Scan();
        // Hidden, minimized and temporarily re-owned windows still have a live HWND.
        Win.GetWindowThreadProcessId(main,out int currentPid);
        if(process.HasExited || currentPid!=process.Id)
        {
            windows.Remove(main);
            main=0;
            Restore();
            Closed?.Invoke();
        }
        if(main==0) return;
        var fg=Win.GetForegroundWindow();
        if(windows.Contains(fg)) active=fg;
        if(!WindowPolicy.ShowStrip(windows.Count,Options.HideSingle))
        { Restore(); return; }
        if((fg!=active && (bar==null || fg!=new WindowInteropHelper(bar).Handle)) ||
           !Valid(active) || Win.IsIconic(active) || !Win.GetWindowRect(active,out var rect))
        { bar?.Hide(); return; }

        var screen=Forms.Screen.FromHandle(active);
        var area=screen.WorkingArea;
        int height=(int)Math.Round(Options.Height*Win.GetDpiForWindow(active)/96.0);
        if(rect.T<=screen.Bounds.Top && rect.B>=screen.Bounds.Bottom && !Win.IsZoomed(active))
        { bar?.Hide(); return; } // 原生全屏
        if(Win.IsZoomed(active))
        {
            fitted.Add(active);
            restoring=active;
            Win.ShowWindowAsync(active,9);
            bar?.Hide();
            return;
        }
        if(restoring==active)
        {
            restoring=0;
            Win.SetWindowPos(active,0,area.Left,area.Top+height,area.Width,area.Height-height,0x4014);
            return;
        }
        int top=rect.T-height;
        if(top<area.Top)
        {
            int gap=area.Top-top;
            Win.SetWindowPos(active,0,rect.L,rect.T+gap,rect.R-rect.L,Math.Max(260,rect.B-rect.T-gap),0x4014);
            return;
        }
        bar??=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
            ShowInTaskbar=false,ShowActivated=false,Topmost=true,Title="GPT Desktop · 窗口",
            Width=640,Height=Options.Height,WindowStartupLocation=WindowStartupLocation.Manual};
        var signature=$"{active}/{Network}/{Options.Height}/"+string.Join('|',windows.Select(h=>$"{h}:{(h==main?"ChatGPT":Win.Title(h))}"));
        if(last!=signature) { Draw(); last=signature; }
        if(!bar.IsVisible) bar.Show();
        Win.SetWindowPos(new WindowInteropHelper(bar).Handle,-1,rect.L,top,rect.R-rect.L,height,0x10);
    }
    void Restore()
    {
        bar?.Hide();
        foreach(var h in fitted) if(Valid(h) && !Win.IsIconic(h)) Win.ShowWindowAsync(h,3);
        fitted.Clear();
        restoring=0;
    }
    void Draw()
    {
        var dock=new DockPanel();
        Button Make(string label,Action action,double width)
        {
            var b=new Button{Content=new TextBlock{Text=label,TextTrimming=TextTrimming.CharacterEllipsis},
                Width=width,Margin=new Thickness(1),Padding=new Thickness(5,0,5,0),MinHeight=44};
            b.Click+=(_,_)=>action();
            return b;
        }
        var settings=Make(Network+"  ⚙",()=>SettingsRequested?.Invoke(),128);
        DockPanel.SetDock(settings,Dock.Right);
        dock.Children.Add(settings);
        if(Valid(main))
        {
            var pin=Make("ChatGPT",()=>Activate(main),140);
            if(active==main){pin.Background=new SolidColorBrush(Color.FromRgb(0,103,146));pin.Foreground=Brushes.White;}
            dock.Children.Add(pin);
        }
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        var scroll=new ScrollViewer{Content=row,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,PanningMode=PanningMode.HorizontalOnly};
        scroll.PreviewMouseWheel+=(_,e)=>scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset-e.Delta);
        foreach(var h in windows.Where(h=>h!=main))
        {
            var button=Make(Win.Title(h),()=>Activate(h),194);
            row.Children.Add(button);
            row.Children.Add(Make("×",()=>CloseOne(h),48));
            if(h==active)
            {
                button.Background=new SolidColorBrush(Color.FromRgb(0,103,146));
                button.Foreground=Brushes.White;
                button.Loaded+=(_,_)=>button.BringIntoView();
            }
        }
        dock.Children.Add(scroll);
        bar!.Content=dock;
    }
    public async Task<bool> CloseAsync()
    {
        Restore();
        Scan();
        foreach(var h in windows.ToArray()) CloseOne(h);
        for(int i=0;i<25;i++)
        {
            await Task.Delay(200);
            Scan();
            if(windows.Count==0) { main=0; return true; }
        }
        return false;
    }
    public void Dispose() { Restore(); bar?.Hide(); process?.Dispose(); process=null; }
}
