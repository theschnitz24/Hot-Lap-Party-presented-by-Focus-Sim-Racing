using System.Text.RegularExpressions;

namespace HotLapParty;

// iRacing has CarIdx entries in several unrelated YAML sections.
// Only DriverInfo.Drivers contains the authoritative car identity.
internal static class IrSessionIdentity {
    static string Field(string yaml,string key) {
        var match=Regex.Match(yaml,@"(?m)^[ \t]*"+Regex.Escape(key)+@":[ \t]*([^\r\n]*)");
        return match.Success?match.Groups[1].Value.Trim().Trim('"','\''):"";
    }
    public static string PlayerCar(string yaml,int? liveIndex) {
        var section=Regex.Match(yaml,@"(?ms)^DriverInfo:[ \t]*\r?\n(.*?)(?=^[^ \t\r\n#]|\z)");
        if(!section.Success)return "";
        var info=section.Groups[1].Value;
        var driverList=Regex.Match(info,@"(?m)^[ \t]+Drivers:[ \t]*\r?$");
        if(!driverList.Success)return "";
        var entries=Regex.Matches(info[(driverList.Index+driverList.Length)..],@"(?ms)^[ \t]*-[ \t]*CarIdx:[ \t]*(-?\d+)[ \t]*\r?$(.*?)(?=^[ \t]*-[ \t]*CarIdx:|\z)");
        var yamlIndex=int.TryParse(Field(info[..driverList.Index],"DriverCarIdx"),out var idx)?idx:-1;
        foreach(var candidate in new[]{yamlIndex,liveIndex??-1}.Where(x=>x>=0).Distinct()){
            foreach(Match entry in entries){
                if(!int.TryParse(entry.Groups[1].Value,out var entryIdx)||entryIdx!=candidate)continue;
                var fields=entry.Groups[2].Value;
                var path=Field(fields,"CarPath");
                var name=Field(fields,"CarScreenName");
                var id=Field(fields,"CarID");
                if(path.Length>0)return path;
                if(name.Length>0)return name;
                if(int.TryParse(id,out var carId)&&carId>0)return "iRacing car #"+carId;
            }
        }
        return "";
    }
}
