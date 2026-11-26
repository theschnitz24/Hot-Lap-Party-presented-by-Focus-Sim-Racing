using System.Security.Cryptography;
using System.Text.Json;

namespace HotLapParty;

public sealed record Driver(string Id,string Name);
public sealed class DuplicateDriverException(Driver driver) : InvalidOperationException("A driver with that name already exists.") {
    public Driver Driver { get; } = driver;
}
public sealed record Lap(string Id,string DriverId,string Track,string Car,int Milliseconds,DateTimeOffset At);
public sealed class Party {
    public string Name {get;set;}="";
    public string Game {get;set;}="";
    public string Key {get;set;}="";
    public bool Ended {get;set;}
    public List<Driver> Drivers {get;set;}=new();
    public List<Lap> Laps {get;set;}=new();
    public string? Active {get;set;}
    public string? Pending {get;set;}
}
public sealed record Sample(string Session,string Track,string Car,int Completed,int LastMs,bool SafeToSwitch,bool Pit,bool Incident,bool Live);
public sealed class PartyEngine {
    readonly object gate=new();
    readonly string root;
    Party? party;
    Sample? previous;
    bool armed, dirtyLap;
    // iRacing may increment LapCompleted before the corresponding LapLastLapTime arrives.
    sealed record PendingLap(int Completed,string DriverId,string Track,string Car,int PriorMs,bool SawInvalid,long Started,DateTimeOffset At);
    PendingLap? waitingLap;
    static bool Usable(int ms)=>ms is >=5000 and <=3600000;
    bool connected;
    string status="Waiting for simulator";
    string lapDecision="No lap crossing seen yet";
    public PartyEngine(string? directory=null) {
        root=directory??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"HotLapParty");
        Directory.CreateDirectory(root);
        try { party=JsonSerializer.Deserialize<Party>(File.ReadAllText(Path.Combine(root,"current.json"))); }
        catch(FileNotFoundException) {}
        catch(JsonException) { /* Leave unreadable current state in place until the next successful start. Do not create recovery archives. */ }
        if(party!=null) { party.Active=null; party.Pending=null; }
    }
    public string? GuestKey {get {lock(gate) return party?.Key;}}
    public string? Game {get {lock(gate) return party is {Ended:false} ? party.Game:null;}}
    public bool Authorize(string key) {lock(gate) return party!=null && key.Length>0 && key==party.Key;}
    static string Clean(string? s,int max) {
        s=(s??"").Trim();
        if(s.Length==0||s.Length>max||s.Any(char.IsControl)) throw new InvalidOperationException($"Enter a name of 1–{max} characters.");
        return s;
    }
    public void Start(string name,string game) { lock(gate) {
        if(party is {Ended:false}) throw new InvalidOperationException("End the current party first.");
        if(game is not ("Assetto Corsa" or "iRacing" or "Demo")) throw new InvalidOperationException("Choose a simulator.");
        party=new Party{Name=Clean(name,80),Game=game,Key=Convert.ToHexString(RandomNumberGenerator.GetBytes(18))};
        Reset(); Save(); RemoveLegacyArchives();
    }}
    public void End() {lock(gate) {
        Require(); party!.Ended=true; party.Active=null; party.Pending=null; Reset(); Save();
    }}
    public void Join(string? name, string? driverId=null) {lock(gate) {
        Require();
        Driver driver;
        if(!string.IsNullOrEmpty(driverId)) {
            driver=party!.Drivers.FirstOrDefault(d=>d.Id==driverId)
                ?? throw new InvalidOperationException("That driver is no longer in this party.");
        } else {
            name=Clean(name,40);
            var existing=party!.Drivers.FirstOrDefault(d=>string.Equals(d.Name,name,StringComparison.OrdinalIgnoreCase));
            if(existing!=null) throw new DuplicateDriverException(existing);
            if(party.Drivers.Count>=250) throw new InvalidOperationException("Driver limit reached.");
            driver=new Driver(Guid.NewGuid().ToString("N"),name); party.Drivers.Add(driver);
        }
        if(party.Active==driver.Id) { party.Pending=null; Save(); return; }
        if(!connected || previous?.SafeToSwitch==true || party.Game=="Demo") Activate(driver.Id);
        else party.Pending=driver.Id;
        Save();
    }}
    void Activate(string id) {if(waitingLap!=null){waitingLap=null;lapDecision="Skipped: driver changed before lap time arrived";}party!.Active=id; party.Pending=null; armed=false; dirtyLap=false;}
    void Require(){if(party is not {Ended:false}) throw new InvalidOperationException("No active party.");}
    void Reset(){waitingLap=null;previous=null; armed=false; dirtyLap=false; connected=false; status="Waiting for simulator";lapDecision="Waiting for a full lap";}
    public void Observe(string game,Sample? s,string? detail=null){lock(gate){
        if(party is not {Ended:false} || party.Game!=game || game=="Demo") return;
        if(s==null || !s.Live) {
            if(connected) { Reset(); }
            status=detail??"Waiting for live simulator telemetry";
            if(party.Pending is { } id) {Activate(id);Save();}
            return;
        }
        connected=true; status="Connected — results unverified";
        if(previous==null || previous.Session!=s.Session || previous.Track!=s.Track || previous.Car!=s.Car || s.Completed<previous.Completed || s.Completed>previous.Completed+1) {
            waitingLap=null;armed=false; dirtyLap=s.Pit||s.Incident; previous=s;lapDecision="Session baseline set; waiting for a full lap";
            if(s.SafeToSwitch && party.Pending is { } next) {Activate(next);Save();}
            return;
        }
        if(waitingLap is { } pending) {
            if(s.Completed!=pending.Completed||System.Diagnostics.Stopwatch.GetElapsedTime(pending.Started)>TimeSpan.FromSeconds(8)){
                waitingLap=null;lapDecision="Rejected: timed out waiting for a fresh last lap time";
            } else if(!Usable(s.LastMs)) {
                waitingLap=pending with {SawInvalid=true};
            } else if(pending.SawInvalid||s.LastMs!=pending.PriorMs){
                Record(pending.DriverId,pending.Track,pending.Car,s.LastMs,pending.At);
                waitingLap=null;
            }
        }
        if(s.Completed==previous.Completed+1) {
            if(party.Active==null)lapDecision="Rejected: no active driver";
            else if(!armed)lapDecision="Skipped: first crossing after start, reset or driver change";
            else if(dirtyLap||s.Pit||s.Incident)lapDecision="Rejected: pit lane or incident detected during lap";
            else if(s.Track.Length==0||s.Car.Length==0)lapDecision="Rejected: missing car or track identity";
            else if(game=="iRacing"&&(!Usable(s.LastMs)||s.LastMs==previous.LastMs)){
                waitingLap=new PendingLap(s.Completed,party.Active,s.Track,s.Car,previous.LastMs,!Usable(s.LastMs),System.Diagnostics.Stopwatch.GetTimestamp(),DateTimeOffset.Now);
                lapDecision="Waiting for iRacing to publish the completed lap time";
            }
            else if(!Usable(s.LastMs))lapDecision="Rejected: game has not supplied a usable last lap time";
            else Record(party.Active,s.Track,s.Car,s.LastMs,DateTimeOffset.Now);
            armed=party.Active!=null; dirtyLap=s.Pit;
        } else dirtyLap |= s.Pit||s.Incident;
        previous=s;
        if(s.SafeToSwitch && party.Pending is { } nextDriver){Activate(nextDriver);Save();}
    }}
    void Record(string driverId,string track,string car,int ms,DateTimeOffset at){
        party!.Laps.Add(new Lap(Guid.NewGuid().ToString("N"),driverId,track,car,ms,at));Save();
        lapDecision="Lap recorded";
    }
    public void DemoLap(){lock(gate){
        Require(); if(party!.Game!="Demo"||party.Active==null) throw new InvalidOperationException("Select a demo driver first.");
        party.Laps.Add(new Lap(Guid.NewGuid().ToString("N"),party.Active,"Demo Raceway","Demo GT",Random.Shared.Next(85000,101000),DateTimeOffset.Now)); Save();
    }}
    public void Remove(string id){lock(gate){
        if(party==null) throw new InvalidOperationException("No party.");
        party.Laps.RemoveAll(l=>l.Id==id);Save();
    }}
    public object Snapshot(bool host,bool tv=false){lock(gate){
        if(party==null) return new { host, party=(object?)null };
        return new { host, party=new {
            party.Name, party.Game, party.Ended, key=host?party.Key:null,
            tvRevision=tv?Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(party.Key)))[..16]:null,
            drivers=party.Drivers.ToArray(), laps=party.Laps.ToArray(), party.Active, party.Pending,
            connected=connected||party.Game=="Demo", status=party.Game=="Demo"?"Demo mode":status,
            track=previous?.Track, car=previous?.Car,
            diagnostic=host?new { completed=previous?.Completed,lastMs=previous?.LastMs,pit=previous?.Pit,incident=previous?.Incident,armed,dirtyLap,decision=lapDecision }:null
        }};
    }}
    void Save(){
        if(party==null)return;
        var json=JsonSerializer.Serialize(party);
        Write(Path.Combine(root,"current.json"),json);
    }
    // Previous development builds created per-party copies and recovery files.
    // Remove only the known generated filenames in our dedicated data directory,
    // and only after the replacement party is successfully saved.
    void RemoveLegacyArchives(){
        foreach(var file in Directory.EnumerateFiles(root)){
            var name=Path.GetFileName(file);
            if(name.EndsWith(".tmp",StringComparison.OrdinalIgnoreCase)) name=name[..^4];
            if(!name.EndsWith(".json",StringComparison.OrdinalIgnoreCase)) continue;
            var stem=name[..^5];
            bool oldParty=stem.Length==36&&stem.All(Uri.IsHexDigit);
            bool oldRecovery=stem.StartsWith("recovery-",StringComparison.OrdinalIgnoreCase)&&Guid.TryParseExact(stem[9..],"D",out _);
            if(oldParty||oldRecovery){
                try { File.Delete(file); }
                catch(IOException) { /* Retry on the next new party if a file is locked. */ }
                catch(UnauthorizedAccessException) { /* Leave inaccessible files untouched. */ }
            }
        }
    }
    static void Write(string path,string json){var tmp=path+".tmp";File.WriteAllText(tmp,json);File.Move(tmp,path,true);}
}
