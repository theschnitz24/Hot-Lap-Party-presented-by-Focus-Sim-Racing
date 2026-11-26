using System.IO.MemoryMappedFiles;
using System.Text;
using System.Text.RegularExpressions;

namespace HotLapParty;

internal sealed class TelemetryWorker : IDisposable {
    readonly PartyEngine engine;
    readonly CancellationTokenSource stop=new();
    readonly Task task;
    public TelemetryWorker(PartyEngine engine){this.engine=engine;task=Task.Run(Loop);}
    async Task Loop(){
        var ac=new AcReader();var ir=new IrReader();
        string? lastGame=null;
        while(!stop.IsCancellationRequested){
            var game=engine.Game;
            if(game!=lastGame){ac=new AcReader();ir=new IrReader();lastGame=game;}
            try{
                if(game=="Assetto Corsa")engine.Observe(game,ac.Read());
                else if(game=="iRacing")engine.Observe(game,ir.Read());
            }catch(TransientTelemetryException){
                // A concurrent write is not a game disconnect. Keep the current lap armed.
            }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or OverflowException){
                if(game!=null)engine.Observe(game,null,ex is FileNotFoundException?"Game shared memory not found":ex.GetType().Name+": "+ex.Message);
            }
            try{await Task.Delay(100,stop.Token);}catch(OperationCanceledException){break;}
        }
    }
    public void Dispose(){stop.Cancel();try{task.GetAwaiter().GetResult();}catch(OperationCanceledException){}stop.Dispose();}
}
internal sealed class TransientTelemetryException : Exception { }
internal static class Mem {
    public static MemoryMappedFile Open(string name)=>MemoryMappedFile.OpenExisting(name,MemoryMappedFileRights.Read);
    public static MemoryMappedViewAccessor View(MemoryMappedFile file)=>file.CreateViewAccessor(0,0,MemoryMappedFileAccess.Read);
    public static byte[] Bytes(MemoryMappedViewAccessor v,long offset,int count){if(offset<0||count<0||offset>v.Capacity-count)throw new IOException("Telemetry buffer bounds.");var b=new byte[count];v.ReadArray(offset,b,0,count);return b;}
    public static string Wide(MemoryMappedViewAccessor v,long offset,int chars)=>Encoding.Unicode.GetString(Bytes(v,offset,chars*2)).Split('\0')[0].Trim();
    public static string Ascii(MemoryMappedViewAccessor v,long offset,int count)=>Encoding.UTF8.GetString(Bytes(v,offset,count)).Split('\0')[0].Trim();
}
internal sealed class AcReader {
    int? tick; DateTime fresh=DateTime.UtcNow;
    public Sample? Read(){
        using var g=Mem.Open("Local\\acpmf_graphics");using var p=Mem.Open("Local\\acpmf_physics");using var s=Mem.Open("Local\\acpmf_static");
        using var gv=Mem.View(g);using var pv=Mem.View(p);using var sv=Mem.View(s);
        var packet=gv.ReadInt32(0);
        if(tick!=packet){tick=packet;fresh=DateTime.UtcNow;}
        if(DateTime.UtcNow-fresh>TimeSpan.FromSeconds(2)||gv.ReadInt32(4)!=2)return null;
        var session=gv.ReadInt32(8).ToString();
        var car=Mem.Wide(sv,68,33);var track=Mem.Wide(sv,134,33);
        var config=sv.Capacity>=590?Mem.Wide(sv,524,33):"";
        if(config.Length>0)track+=" / "+config;
        var completed=gv.ReadInt32(132);var last=gv.ReadInt32(144);
        var inPit=gv.ReadInt32(160)!=0;
        var pitLane=gv.Capacity>=280&&gv.ReadInt32(276)!=0;
        var speed=pv.ReadSingle(28);
        var tyresOut=pv.ReadInt32(244);
        if(gv.ReadInt32(0)!=packet)throw new TransientTelemetryException();
        return new Sample(session,track,car,completed,last,inPit&&speed<1,inPit||pitLane,tyresOut>=3,true);
    }
}
internal sealed class IrReader {
    record Var(int Type,int Offset,int Count);
    Dictionary<string,Var> vars=new(StringComparer.Ordinal);
    int varCount=-1,varOffset=-1,sessionUpdate=-1;
    string track="",car="",sessionId="";
    int? tick,incidents;
    DateTime fresh=DateTime.UtcNow;
    public Sample? Read(){
        using var m=Mem.Open("Local\\IRSDKMemMapFileName");using var v=Mem.View(m);
        if((v.ReadInt32(4)&1)==0){Reset();return null;}
        var n=v.ReadInt32(24);var off=v.ReadInt32(28);var buffers=v.ReadInt32(32);var len=v.ReadInt32(36);
        if(n<=0||n>10000||off<48||buffers<1||buffers>4||len<=0||len>1000000)return null;
        if(n!=varCount||off!=varOffset){
            vars.Clear();
            for(int i=0;i<n;i++){
                long at=off+144L*i;
                var type=v.ReadInt32(at);var o=v.ReadInt32(at+4);var count=v.ReadInt32(at+8);
                var name=Mem.Ascii(v,at+16,32);
                if(o>=0&&o<len&&count>0)vars[name]=new(type,o,count);
            }
            varCount=n;varOffset=off;sessionUpdate=-1;
        }
        int best=0;
        for(int i=1;i<buffers;i++)if(unchecked(v.ReadInt32(48+16*i)-v.ReadInt32(48+16*best))>0)best=i;
        var t=v.ReadInt32(48+16*best);var dataOff=v.ReadInt32(52+16*best);
        if(tick!=t){tick=t;fresh=DateTime.UtcNow;}
        if(DateTime.UtcNow-fresh>TimeSpan.FromSeconds(2)){Reset();return null;}
        var bytes=Mem.Bytes(v,dataOff,len);
        if(v.ReadInt32(48+16*best)!=t)throw new TransientTelemetryException();
        int? I(string name){if(!vars.TryGetValue(name,out var x)||x.Offset>bytes.Length-4||x.Type is not (2 or 3))return null;return BitConverter.ToInt32(bytes,x.Offset);}
        float? F(string name){if(!vars.TryGetValue(name,out var x)||x.Offset>bytes.Length-4||x.Type!=4)return null;return BitConverter.ToSingle(bytes,x.Offset);}
        bool? B(string name){if(!vars.TryGetValue(name,out var x)||x.Offset>=bytes.Length||x.Type!=1)return null;return bytes[x.Offset]!=0;}
        var lap=I("LapCompleted");var last=F("LapLastLapTime");var speed=F("Speed");var pit=B("OnPitRoad");var onTrack=B("IsOnTrack");
        if(lap==null||last==null||speed==null||pit==null||onTrack==null)
            throw new InvalidOperationException("Required iRacing telemetry fields missing: "+string.Join(", ",new[]{lap==null?"LapCompleted":null,last==null?"LapLastLapTime":null,speed==null?"Speed":null,pit==null?"OnPitRoad":null,onTrack==null?"IsOnTrack":null}.Where(x=>x!=null)));
        if(B("IsReplayPlaying")==true)return null;
        var update=v.ReadInt32(12);
        if(update!=sessionUpdate||car.Length==0){
            var slen=v.ReadInt32(16);var soff=v.ReadInt32(20);
            if(slen<=0||slen>4000000)return null;
            var yaml=Mem.Ascii(v,soff,slen);
            if(v.ReadInt32(12)!=update)throw new TransientTelemetryException();
            track=Field(yaml,"TrackName");var cfg=Field(yaml,"TrackConfigName");
            if(cfg.Length>0)track+=" / "+cfg;
            sessionId=Field(yaml,"SessionID")+"/"+Field(yaml,"SubSessionID");
            car=IrSessionIdentity.PlayerCar(yaml,I("PlayerCarIdx"));
            sessionUpdate=update;
        }
        var incidentCount=I("PlayerCarMyIncidentCount");
        var incident=incidentCount.HasValue&&incidents.HasValue&&incidentCount.Value>incidents.Value;
        incidents=incidentCount;
        var session=sessionId+"/"+(I("SessionNum")??-1)+"/"+(I("SessionUniqueID")??-1);
        int ms=float.IsFinite(last.Value)&&last.Value>0&&last.Value<3600?(int)Math.Round(last.Value*1000):0;
        return new Sample(session,track,car,lap.Value,ms,(!onTrack.Value||pit.Value)&&Math.Abs(speed.Value)<0.3,pit.Value||!onTrack.Value,incident,true);
    }
    void Reset(){tick=null;incidents=null;varCount=-1;sessionUpdate=-1;}
    static string Field(string yaml,string key){
        var match=Regex.Match(yaml,@"(?m)^\s*"+Regex.Escape(key)+@":\s*([^\r\n]*)");
        return match.Success?match.Groups[1].Value.Trim().Trim('"','\''):"";
    }
}
