using System.Text.Json;
using GPTDesktop;

public class Contracts
{
    const string LoggedOut="""{"data":{"account":{"expires_at":null,"logged_in":false,"plan":"standard","seconds_left":null,"username":null,"vip_available":false},"agent":{"running":true},"backend":{"connected":null,"core_version":null,"hints":[],"owner":null,"state":"not_running","version":null},"connection":{"mode":"global","node":null,"owner":null,"since":null,"since_ms":null,"status":"disconnected","traffic":null},"legacy_clients":[]},"ok":true}""";
    static Snapshot Before=>Wire.Status(Wire.Data(LoggedOut));
    static Snapshot After=>Before with{State="connected",Owner="cli",Since="101",NodeKey="alpha",Mode="smart"};
    static JsonElement Ack=>JsonDocument.Parse("""{"connected":true,"node":{"id":"alpha"},"already":false,"mode":"smart","switched":false}""").RootElement;
    [Fact] public void ObservedStatus()
    {
        Assert.True(Before.Free);
        Assert.False(Before.LoggedIn);
        Assert.False(Before.Up);
        Assert.Equal("global",Before.Mode);
    }
    [Fact] public void NoShell()
    {
        var p=Cli.Invocation(Path.GetFullPath("skyline.exe"),"login","--username","test & echo 1","--password-stdin");
        Assert.False(p.UseShellExecute);
        Assert.True(p.CreateNoWindow && p.RedirectStandardInput && p.RedirectStandardOutput && p.RedirectStandardError);
        Assert.Equal(4,p.ArgumentList.Count);
        Assert.Equal("test & echo 1",p.ArgumentList[2]);
        Assert.Empty(p.Arguments);
        Assert.Equal("1",p.Environment["SKYLINE_CLI_NO_REPORT"]);
    }
    [Theory]
    [InlineData("{}")]
    [InlineData("""{"ok":false,"data":{}}""")]
    [InlineData("""{"ok":true,"data":{}}""")]
    [InlineData("""{"ok":true,"data":{"connection":{"status":"disconnected","owner":null},"backend":{"owner":"app"}}}""")]
    [InlineData("""{"ok":true,"data":{"connection":{"status":"disconnected","owner":null},"backend":{"owner":null,"connected":true}}}""")]
    public void UnknownDoesNotConnect(string input)=>Assert.Throws<Problem>(()=>Wire.Status(Wire.Data(input)));
    [Theory]
    [InlineData("""{"connection":{"status":"disconnected"}}""")]
    [InlineData("""{"connection":{"status":"disconnected","owner":"cli"},"backend":{"owner":"cli","connected":false,"state":"idle"}}""")]
    [InlineData("""{"connection":{"status":"Disconnected"},"backend":{"owner":""}}""")]
    public void OptionalOwnerDoesNotBlockIdle(string json)
    {
        using var doc=JsonDocument.Parse(json);
        Assert.True(Wire.Status(doc.RootElement).Free);
    }
    [Fact] public void MixedOwnershipCanBeReadButNeverClaimed()
    {
        using var doc=JsonDocument.Parse("""{"connection":{"status":"connected","owner":"cli","since_ms":123,"mode":"smart","node":"alpha"},"backend":{"owner":"app"}}""");
        var state=Wire.Status(doc.RootElement);
        Assert.True(state.Up);
        Assert.False(state.Identifiable);
        Assert.False(state.Free);
    }
    [Fact] public void NoClaimOfExistingOrAmbiguous()
    {
        var lease=new Lease();
        lease.Claim(After,Ack,After);
        Assert.False(lease.Owns(After));
        lease.Claim(Before,default,After);
        Assert.False(lease.Owns(After));
        lease.Claim(Before,Ack,After with{Owner="app"});
        Assert.False(lease.Owns(After));
        lease.Claim(Before,Ack,After with{Since=""});
        Assert.False(lease.Owns(After));
    }
    [Fact] public void LosingIdentityIsIrreversible()
    {
        foreach(var other in new[]{Before,After with{Since="102"},After with{Owner="app"},After with{Mode="global"},After with{NodeKey="beta"}})
        {
            var lease=new Lease();
            lease.Claim(Before,Ack,After);
            Assert.True(lease.Owns(After));
            Assert.False(lease.Owns(other));
            Assert.False(lease.Owns(After));
        }
    }
    static Node[] Nodes=>Wire.Nodes(Wire.Data("""
    {"ok":true,"data":{"nodes":[
    {"name":"A","id":"a-id","country":"X","maintenance":true},
    {"name":"B","id":"b-id","country":"X","users":8},
    {"name":"C","id":"c-id","country":"Y","last_used":true}]}}
    """));
    [Theory]
    [InlineData("新加坡14号","")]
    [InlineData("新加坡节点14","新加坡节点")]
    [InlineData("Singapore #14","SG")]
    [InlineData("🇸🇬 SG-014","Singapore")]
    [InlineData("SG14","新加坡")]
    public void DefaultNodeIsNotListPosition(string name,string country)
    {
        var settings=new Settings();
        Assert.False(settings.Best);
        Node one=new("stable",name,country,true,"",false);
        Assert.Equal("stable",Wire.Select([one],settings.NodeId,settings.NodeName,settings.Region,settings.Best));
        foreach(var wrong in new[]{one with{Region="JP"},one with{Name="Singapore 140"},one with{Name="London 14"},one with{Available=false}})
            Assert.Throws<Problem>(()=>Wire.Select([wrong],"",settings.NodeName,"",true));
        Assert.Throws<Problem>(()=>Wire.Select([one,one],"",settings.NodeName,"",true));
    }
    [Fact] public void SavedChineseTargetCannotDrift()
    {
        Node target=new("123","新加坡节点14","新加坡节点",true,"",false);
        var other=target with{Id="old",Name="新加坡节点15"};
        Assert.Equal(target.Name,Wire.Select([other,target],"old",target.Name,target.Region,true));
        Assert.Throws<Problem>(()=>Wire.Select([other],"old",target.Name,target.Region,true));
        Assert.Throws<Problem>(()=>Wire.Select([other,target with{Available=false}],"123",target.Name,target.Region,true));
    }
    [Fact] public void ErrorDetailsAreRedacted()
    {
        var failure=Cli.Failure("""{"error":{"code":"NETWORK","message":"secret"}}""",["--json","nodes"]);
        Assert.Contains("读取节点",failure.Message);
        Assert.DoesNotContain("secret",failure.Message);
    }
    [Fact] public void SelectionOrder()
    {
        Assert.Equal("b-id",Wire.Select(Nodes,"b-id","Old","Y",true));
        Assert.Equal("b-id",Wire.Select(Nodes,"a-id","A","X",true));
        Assert.Equal("c-id",Wire.Select(Nodes,"","","",true));
        Assert.Equal("--best",Wire.Select(Nodes,"gone","","Z",true));
        Assert.Throws<Problem>(()=>Wire.Select(Nodes,"gone","","Z",false));
    }
    [Fact] public void NoOrdinalOrFlag()
    {
        var a=new Node("123","--best","X",true,"",false);
        Assert.Throws<Problem>(()=>Wire.Select([a],"123","","",false));
        Assert.Equal("東京",Wire.Select([a with{Name="東京"}],"123","","",false));
        Assert.Throws<Problem>(()=>Wire.Select([a,a],"123","","",true));
    }
    [Theory]
    [InlineData("http://chatgpt.com")]
    [InlineData("https://chatgpt.com.evil.example/")]
    [InlineData("https://x@chatgpt.com/")]
    [InlineData("https://chatgpt.com/?token=x")]
    [InlineData("file:///etc/passwd")]
    public void RejectUnsafeHomepage(string url)=>Assert.Throws<Problem>(()=>new Settings{Homepage=url}.Validate());
    [Fact] public void FiftyWindowTransitions()
    {
        for(int i=0;i<50;i++)
        {
            Assert.True(WindowPolicy.Candidate(i+1,i+1,"Chrome_WidgetWin_1",false,true,false));
            Assert.False(WindowPolicy.Candidate(i+2,i+1,"Chrome_WidgetWin_1",false,true,false));
            Assert.False(WindowPolicy.Candidate(i+1,i+1,"#32770",false,true,false));
            Assert.False(WindowPolicy.Candidate(i+1,i+1,"Chrome_WidgetWin_1",true,true,false));
            Assert.False(WindowPolicy.ShowStrip(1,true));
            Assert.True(WindowPolicy.ShowStrip(2,true));
        }
    }
    [Fact] public void DiskRecovery()
    {
        var dir=Directory.CreateTempSubdirectory();
        try
        {
            var path=Path.Combine(dir.FullName,"settings.json");
            File.WriteAllText(path,"""{"schemaVersion":0,"futureField":42}""");
            for(int i=0;i<20;i++)
            {
                var store=new Storage(dir.FullName);
                var s=store.Load();
                Assert.Equal(1,s.SchemaVersion);
                Assert.Equal(42,s.Extra!["futureField"].GetInt32());
                store.Save(s);
            }
            File.WriteAllText(path,"{");
            var recovery=new Storage(dir.FullName);
            var clean=recovery.Load();
            Assert.True(recovery.Recovered);
            recovery.Save(clean);
            Assert.DoesNotContain("password",File.ReadAllText(path),StringComparison.OrdinalIgnoreCase);
            Assert.Throws<Problem>(()=>recovery.Save(new(){Timeout=-1}));
            Assert.Equal(42,recovery.Load().Extra!["futureField"].GetInt32());
            File.WriteAllText(path,"""{"schemaVersion":99}""");
            Assert.Throws<NotSupportedException>(()=>recovery.Load());
        }
        finally{dir.Delete(true);}
    }
    [Fact] public async Task PreCancelled()
    {
        var ct=new CancellationToken(true);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>new Cli("unused",1).Read(ct,"status"));
    }
#if SKYLINE_LOCAL_CHECK
    [Fact] public async Task OfficialLinux315WithoutAccount()
    {
        var cli=new Cli(Environment.GetEnvironmentVariable("SKYLINE_TEST_BINARY")!,10);
        Assert.Equal("3.1.5",(await cli.Read(default,"version")).Text("version"));
        Assert.False(Wire.Status(await cli.Read(default,"status")).LoggedIn);
        Assert.Contains("--password-stdin",await cli.Run(default,["login","--help"]));
        Assert.Contains("--mode smart",await cli.Run(default,["connect","--help"]));
        Assert.Contains("--refresh",await cli.Run(default,["nodes","--help"]));
        Assert.Contains("组件不可用",(await Assert.ThrowsAsync<Problem>(()=>cli.Read(default,"daemon"))).Message);
        foreach(var command in new[]{"nodes","account"})
        {
            var err=await Assert.ThrowsAsync<Problem>(()=>cli.Read(default,command));
            Assert.Contains("登录",err.Message);
        }
    }
#endif
}
