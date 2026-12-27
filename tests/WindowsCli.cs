using GPTDesktop;
using System.Text.Json;

public class WindowsCli
{
    [Theory]
    [InlineData(true,false,true)]
    [InlineData(true,true,true)]
    [InlineData(false,false,false)]
    [InlineData(false,true,true)]
    public void ClosePolicy(bool main,bool preference,bool expected)=>
        Assert.Equal(expected,WindowPolicy.DisconnectOnExit(main,preference));

    [Fact]
    public void AppIsReusedEvenWithIdleCli()
    {
        var state=Wire.Status(Wire.Data("""{"ok":true,"data":{"backend":{"state":"in_use_by_app","owner":"app","connected":false},"connection":{"status":"disconnected","owner":"app","mode":"smart","node":null}}}"""));
        Assert.True(state.Up && state.ExternalApp);
        Assert.False(state.Free || state.Identifiable);
        Assert.Empty(state.Mode);
    }

    [Fact]
    public void VerifyTargetAndSession()
    {
        var nodes=Wire.Nodes(Wire.Data("""{"ok":true,"data":{"nodes":[{"country":"新加坡节点","id":69,"number":69,"nodeid":"464","name":"新加坡节点14","available":true}]}}"""));
        var ack=Wire.Data("""{"ok":true,"data":{"already":false,"connected":true,"switched":false,"mode":"smart","node":{"nodeid":"464","name":"新加坡节点14","id":69}}}""");
        var connected=Wire.Status(Wire.Data("""{"ok":true,"data":{"backend":{"connected":true,"owner":"cli","state":"ready"},"connection":{"mode":"smart","node":{"nodeid":"464","id":69,"name":"新加坡节点14"},"since_ms":1234,"status":"connected","owner":"cli"}}}"""));
        var idle=Wire.Status(Wire.Data("""{"ok":true,"data":{"backend":{"connected":false,"owner":null,"state":"ready"},"connection":{"owner":null,"status":"disconnected"}}}"""));
        Check(nodes,ack,connected,idle);
    }

    static void Check(Node[] nodes,JsonElement ack,Snapshot connected,Snapshot idle)
    {
        var target=Wire.Select(nodes,"",Wire.DefaultNode,"",false);
        Assert.Equal(new[]{"connect","新加坡节点14","--mode","smart"},Wire.SmartCommand(target));
        var node=Assert.Single(nodes,n=>n.Name==target);
        Assert.Equal("nodeid:464",node.Id);
        Assert.Equal(target,Wire.Select(nodes,"69",target,node.Region,false));
        Assert.Equal(target,Wire.Select(nodes,node.Id,target,node.Region,false));
        Wire.ConfirmSmart(ack,connected,node);
        Assert.Throws<Problem>(()=>Wire.ConfirmSmart(ack,connected with{Mode="global"},node));
        Assert.Throws<Problem>(()=>Wire.ConfirmSmart(ack,connected with{NodeKey="nodeid:999"},node));
        var lease=new Lease();
        Assert.False(lease.Owns(connected));
        lease.Claim(idle,ack,connected);
        Assert.True(lease.Owns(connected));
        Assert.False(lease.Owns(connected with{Since="5678"}));
        Assert.False(lease.Owns(connected));
        Assert.True(idle.Free);
    }
#if LOCAL_REPLAY
    [Fact]
    public void OriginalWindowsTranscript()
    {
        var data=File.ReadLines(Environment.GetEnvironmentVariable("TRANSCRIPT")!)
            .Where(l=>l.TrimStart().StartsWith("{")).Select(Wire.Data).ToArray();
        var states=data.Where(x=>x.Field("connection").ValueKind==JsonValueKind.Object).Select(Wire.Status).ToArray();
        Assert.True(states.First().ExternalApp);
        var list=Wire.Nodes(data.Single(x=>x.Field("nodes").ValueKind==JsonValueKind.Array));
        Assert.Equal(166,list.Length);
        Check(list,data.Single(x=>x.Flag("already")!=null),states.Single(s=>s.Owner=="cli"),states.Last());
        Assert.Contains(data,x=>x.Flag("disconnected")==true && x.Flag("was_connected")==true);
    }
#endif
}
