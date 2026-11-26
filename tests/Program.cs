using System.Text.Json;
using HotLapParty;
var dir=Path.Combine(Path.GetTempPath(),"HotLapParty-test-"+Guid.NewGuid().ToString("N"));
try {
    var e=new PartyEngine(dir);
    e.Start("Test party","Assetto Corsa");
    var key=e.GuestKey!;
    Check(e.Authorize(key)&&!e.Authorize("wrong"),"invite key");
    e.Join("Alice");
    Sample S(int lap,bool safe=false,bool pit=false,bool incident=false,string track="Track")=>new("session",track,"Car",lap,95000,safe,pit,incident,true);
    void Feed(Sample s)=>e.Observe("Assetto Corsa",s);
    JsonElement P()=>JsonSerializer.SerializeToElement(e.Snapshot(true),new JsonSerializerOptions(JsonSerializerDefaults.Web)).GetProperty("party");
    int Count()=>P().GetProperty("laps").GetArrayLength();
    Feed(S(0)); Feed(S(1)); Check(Count()==0,"first crossing ignored");
    Feed(S(2)); Check(Count()==1,"full lap captured");
    Feed(S(2)); Check(Count()==1,"duplicate ignored");
    e.Join("Bob"); Check(P().GetProperty("pending").ValueKind==JsonValueKind.String,"queued while moving");
    Feed(S(2,true,true)); Check(P().GetProperty("pending").ValueKind==JsonValueKind.Null,"safe handoff");
    Feed(S(3)); Check(Count()==1,"first crossing after handoff ignored");
    Feed(S(3,incident:true)); Feed(S(4)); Check(Count()==1,"incident lap rejected");
    Feed(S(5)); Check(Count()==2,"clean lap recorded");
    var p=P(); var bob=p.GetProperty("drivers").EnumerateArray().Single(d=>d.GetProperty("name").GetString()=="Bob").GetProperty("id").GetString();
    Check(p.GetProperty("laps")[1].GetProperty("driverId").GetString()==bob,"driver attribution");
    Feed(S(0,track:"Other track")); Feed(S(1,track:"Other track")); Feed(S(2,track:"Other track"));
    Check(Count()==3,"track change re-arms");
    e.Observe("Assetto Corsa",null); Feed(S(3,track:"Other track")); Feed(S(4,track:"Other track"));
    Check(Count()==3,"reconnect crossing ignored");
    var restored=new PartyEngine(dir);
    var saved=JsonSerializer.SerializeToElement(restored.Snapshot(true),new JsonSerializerOptions(JsonSerializerDefaults.Web)).GetProperty("party");
    Check(saved.GetProperty("laps").GetArrayLength()==3&&saved.GetProperty("active").ValueKind==JsonValueKind.Null,"restore safely");
    e.End(); e.Start("Demo party","Demo"); Check(!e.Authorize(key),"old invite revoked");
    e.Join("Demo driver"); e.DemoLap(); Check(Count()==1,"demo recorded");
    e.End(); e.Start("Duplicate names","Demo");
    e.Join("Sam"); e.DemoLap();
    var samId=P().GetProperty("active").GetString()!;
    try { e.Join(" sam "); throw new Exception("FAIL: duplicate silently accepted"); }
    catch(DuplicateDriverException ex) { Check(ex.Driver.Id==samId,"duplicate requires explicit confirmation"); }
    Check(P().GetProperty("drivers").GetArrayLength()==1&&Count()==1,"duplicate has no side effects");
    e.Join("Sam R."); e.DemoLap();
    var otherSam=P().GetProperty("active").GetString()!;
    Check(samId!=otherSam,"new Sam has distinct identity");
    e.Join(null,samId); e.DemoLap();
    var result=P();
    Check(result.GetProperty("drivers").GetArrayLength()==2,"returning Sam not duplicated");
    Check(result.GetProperty("laps").EnumerateArray().Count(l=>l.GetProperty("driverId").GetString()==samId)==2,"returning Sam retains laps");
    Check(result.GetProperty("laps").EnumerateArray().Count(l=>l.GetProperty("driverId").GetString()==otherSam)==1,"other Sam keeps separate laps");
    try { e.Join(null,"missing"); throw new Exception("FAIL: invalid ID accepted"); }
    catch(InvalidOperationException) { Check(true,"unknown driver rejected"); }
    var oldKey=e.GuestKey!;
    File.WriteAllText(Path.Combine(dir,oldKey+".json"),"legacy archive");
    File.WriteAllText(Path.Combine(dir,oldKey+".json.tmp"),"legacy temporary archive");
    File.WriteAllText(Path.Combine(dir,"recovery-"+Guid.NewGuid()+".json"),"legacy recovery");
    File.WriteAllText(Path.Combine(dir,"user-notes.json"),"unrelated file");
    e.End();
    Check(Count()==3,"ended party retained until replacement");
    e.Start("Fresh party","Demo");
    Check(Count()==0&&P().GetProperty("drivers").GetArrayLength()==0,"new party replaces previous data");
    Check(!e.Authorize(oldKey),"previous QR revoked");
    Check(Directory.GetFiles(dir).Select(Path.GetFileName).OrderBy(x=>x).SequenceEqual(new[]{"current.json","user-notes.json"}),"only current party retained; unrelated files untouched");
    var fresh=new PartyEngine(dir);
    var state=JsonSerializer.SerializeToElement(fresh.Snapshot(true),new JsonSerializerOptions(JsonSerializerDefaults.Web)).GetProperty("party");
    Check(state.GetProperty("name").GetString()=="Fresh party"&&state.GetProperty("laps").GetArrayLength()==0,"replacement survives restart");
    const string irYaml="""
        ---
        WeekendInfo:
          TrackName: limerock
        SessionInfo:
          ResultsFastestLap:
          - CarIdx: 0
            FastestTime: 51.424
        DriverInfo:
          DriverCarIdx: 0
          Drivers:
          - CarIdx: 1
            CarPath: othercar
          - CarIdx: 0
            CarPath: mazdaspecmx5
            CarScreenName: Mazda MX-5
        SplitTimeInfo:
          Sectors:
          - SectorNum: 0
        """;
    Check(IrSessionIdentity.PlayerCar(irYaml,0)=="mazdaspecmx5","iRacing ignores earlier result CarIdx entries");
    Check(IrSessionIdentity.PlayerCar(irYaml,-1)=="mazdaspecmx5","iRacing uses DriverCarIdx when live index unavailable");
    Check(IrSessionIdentity.PlayerCar(irYaml,1)=="mazdaspecmx5","iRacing prefers session local driver identity");
    Check(IrSessionIdentity.PlayerCar(irYaml.Replace("CarPath: mazdaspecmx5","CarPath:"),0)=="Mazda MX-5","iRacing car display-name fallback");
    Check(IrSessionIdentity.PlayerCar(irYaml.Replace("DriverCarIdx: 0","DriverCarIdx: 9"),9)=="","unknown car not mixed with another driver's results");
    e.End(); e.Start("iRacing delayed timing","iRacing"); e.Join("Timing driver");
    Sample IR(int lap,int ms,bool pit=false,bool incident=false,bool safe=false,string session="ir-session")=>new(session,"Lime Rock","porsche992cup",lap,ms,safe,pit,incident,true);
    void IrFeed(Sample s)=>e.Observe("iRacing",s);
    IrFeed(IR(0,0)); IrFeed(IR(1,0)); IrFeed(IR(1,51424));
    Check(Count()==0,"iRacing first crossing ignored even when time arrives later");
    IrFeed(IR(2,0)); Check(Count()==0,"iRacing waits for delayed time");
    IrFeed(IR(2,51130)); Check(Count()==1&&P().GetProperty("laps")[0].GetProperty("milliseconds").GetInt32()==51130,"iRacing delayed lap recorded correctly");
    IrFeed(IR(2,51130)); Check(Count()==1,"iRacing delayed lap not duplicated");
    IrFeed(IR(3,51130)); Check(Count()==1,"iRacing stale previous lap time not reused");
    IrFeed(IR(3,50800)); Check(Count()==2,"iRacing updated time accepted");
    IrFeed(IR(4,0)); IrFeed(IR(4,50800)); Check(Count()==3,"iRacing identical time after invalid transition accepted");
    IrFeed(IR(4,50800,incident:true)); IrFeed(IR(5,0)); IrFeed(IR(5,50900)); Check(Count()==3,"iRacing incident lap not recovered by delayed time");
    IrFeed(IR(6,0)); IrFeed(IR(6,51000,session:"new-session")); Check(Count()==3,"iRacing pending timing discarded on session reset");
    IrFeed(IR(7,0,session:"new-session")); IrFeed(IR(7,51000,session:"new-session"));
    IrFeed(IR(8,0,session:"new-session")); e.Join("Next timing driver");
    IrFeed(IR(8,0,pit:true,safe:true,session:"new-session")); IrFeed(IR(8,51200,session:"new-session"));
    Check(Count()==3,"iRacing delayed timing cannot leak across driver handoff");
    Console.WriteLine("All party-engine checks passed.");
}finally{Directory.Delete(dir,true);}
static void Check(bool value,string label){if(!value)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);}
