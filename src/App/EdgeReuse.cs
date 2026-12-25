using System.Runtime.InteropServices;

namespace GPTDesktop;

// Inspect only browser roots using our exact profile. Never use the page title for identity.
internal static class EdgeReuse
{
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern nint CommandLineToArgvW(string command,out int count);
    [DllImport("kernel32.dll")] static extern nint LocalFree(nint memory);
    static bool Dedicated(string command)
    {
        var ptr=CommandLineToArgvW(command,out int count);
        if(ptr==0)return false;
        try
        {
            var args=Enumerable.Range(1,count-1).Select(i=>Marshal.PtrToStringUni(Marshal.ReadIntPtr(ptr,i*nint.Size))??"").ToArray();
            return !args.Any(x=>x.StartsWith("--type=")) &&
                   args.Count(x=>x.StartsWith("--user-data-dir",StringComparison.OrdinalIgnoreCase))==1 &&
                   args.Contains("--user-data-dir="+Browser.Profile,StringComparer.OrdinalIgnoreCase);
        }
        finally{LocalFree(ptr);}
    }
    public static Process? Find(string path)
    {
        // WMI is optional. A blocked query cannot grant control over a running process.
        try
        {
            dynamic locator=Activator.CreateInstance(Type.GetTypeFromProgID("WbemScripting.SWbemLocator")!)!;
            dynamic service=locator.ConnectServer(".",@"root\cimv2");
            foreach(dynamic item in service.ExecQuery(
                "SELECT ProcessId,CommandLine FROM Win32_Process WHERE Name='msedge.exe' AND CommandLine LIKE '%--user-data-dir=%GPTDesktop%BrowserData%'"))
            {
                if(item.CommandLine is not string cmd || !Dedicated(cmd))continue;
                var root=Process.GetProcessById((int)item.ProcessId);
                if(!root.HasExited && root.MainModule?.FileName.Equals(path,StringComparison.OrdinalIgnoreCase)==true)
                    return root;
                root.Dispose();
            }
        }
        catch(Exception) { }
        return null;
    }
}
