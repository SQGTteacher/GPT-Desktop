using System.Windows.Threading;

namespace GPTDesktop;

public partial class App : Application
{
    public static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GPTDesktop");
    const string Name=@"Local\GPTDesktop.70EB4937.";
    Mutex? mutex;
    EventWaitHandle? signal;
    RegisteredWaitHandle? registration;
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if(e.Args is ["--check-ui"])
        {
            try
            {
                var window=new MainWindow(true);
                window.Show();
                window.CheckLayout();
                Shutdown(0);
            }
            catch(Exception) {Shutdown(2);}
            return;
        }
        signal=new EventWaitHandle(false,EventResetMode.AutoReset,Name+"Activate");
        mutex=new Mutex(true,Name+"App",out bool created);
        if(!created) {signal.Set(); mutex.Dispose(); mutex=null; Shutdown();return;}
        var panel=new MainWindow();
        MainWindow=panel;
        registration=ThreadPool.RegisterWaitForSingleObject(signal,(_,_)=>Dispatcher.BeginInvoke(panel.BringBack),null,-1,false);
        panel.Show();
    }
    protected override void OnExit(ExitEventArgs e)
    {
        registration?.Unregister(null);
        signal?.Dispose();
        mutex?.ReleaseMutex();
        mutex?.Dispose();
        base.OnExit(e);
    }
}
