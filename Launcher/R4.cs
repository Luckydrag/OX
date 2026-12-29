using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace OX;

internal record Session(string Folder,string Build,DateTimeOffset Start,DateTimeOffset? End,int? Exit)
{
    internal string Status => Exit is 0?"Завершено":Exit is not null?"Ошибка запуска или игры": "Без отметки выхода";
    internal string Elapsed => End is {} end && end>Start ? $"{(int)(end-Start).TotalHours} ч {(end-Start).Minutes:D2} мин" : "—";
    internal static Session Load(string file)
    {
        using var doc=JsonDocument.Parse(File.ReadAllText(file));
        var root=doc.RootElement;
        var build=root.GetProperty("build").GetString()!.Split('/')[0].Trim();
        return new Session(Path.GetDirectoryName(file)!,build,root.GetProperty("start").GetDateTimeOffset(),
            root.TryGetProperty("end",out var e)?e.GetDateTimeOffset():null,
            root.TryGetProperty("exitCode",out var c)?c.GetInt32():null);
    }
}
internal static partial class R4
{
    internal static readonly string Root=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory),
        Home=Path.Combine(Root,"R4"), Config=Path.Combine(Home,"lmb.toml"),
        Bin=Path.Combine(Home,@"release-r4\bin"), Engine=Path.Combine(Bin,"larp.exe"),
        Logs=Path.Combine(Root,"logs"), Saves=Path.Combine(Root,"data"), Lock=Path.Combine(Root,"launch.lock"),
        Settings=Path.Combine(Root,"settings"), GameFile=Path.Combine(Settings,"game.txt"),
        Cache=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"OX\R4-S29-community\cache");
    internal const string GameName="game_scarlett_master.exe";
    internal static string Game {get; private set;}=File.Exists(GameFile)?File.ReadAllText(GameFile).Trim():"";
    internal static bool GameReady=>Path.IsPathFullyQualified(Game)&&File.Exists(Path.Combine(Game,GameName));
    internal static void SetGame(string path)
    {
        if(!Path.IsPathFullyQualified(path)||!File.Exists(Path.Combine(path,GameName)))throw new IOException("Выбери папку с "+GameName);
        if(SaveImport.Inside(path,Root)||SaveImport.Inside(Root,path))throw new IOException("Установи OX отдельно от папки игры.");
        SaveImport.EnsureFolder(Settings);
        File.WriteAllText(GameFile,path);Game=path;
    }
    internal static int Count {get;private set;}
    internal static string Version()=>"R4 S29 Community";
    internal static int DriverNumber(string? raw)
    {
        if(!System.Version.TryParse(raw,out var v) || v.Build<0 || v.Revision is <0 or >9999) return 0;
        return (v.Build%10)*10000+v.Revision;
    }
    internal sealed record Adapter(string Name,long Bytes,int DriverCode=0)
    {
        public bool Small => Bytes>0 && Bytes<=10L*1024*1024*1024;
        public string Memory => Bytes>0?$"{Math.Round(Bytes/1073741824d)} ГБ":"объём неизвестен";
    }
    internal static Adapter Detect()
    {
        // Use the display drivers mapped by this boot. The 32-bit MemorySize
        // value cannot distinguish 8 and 16 GiB on otherwise identical boards.
        var cards=new List<Adapter>();
        try {
            using var map=Registry.LocalMachine.OpenSubKey(@"HARDWARE\DEVICEMAP\VIDEO");
            const string prefix=@"\Registry\Machine\";
            if(map!=null)foreach(string n in map.GetValueNames()){
                if(map.GetValue(n) is not string path || !path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))continue;
                using var driver=Registry.LocalMachine.OpenSubKey(path[prefix.Length..]);
                if(driver?.GetValue("DriverDesc") is not string name)continue;
                if(!Regex.IsMatch(name,@"NVIDIA|Radeon|Intel.*Arc",RegexOptions.IgnoreCase))continue;
                long bytes=driver.GetValue("HardwareInformation.qwMemorySize") is long b && b>0?b:0;
                cards.Add(new Adapter(name.Replace("NVIDIA GeForce ",""),bytes, DriverNumber(driver.GetValue("DriverVersion") as string)));
            }
        } catch(Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
        return cards.OrderByDescending(c=>c.Bytes).FirstOrDefault()??new Adapter("Не определена",0);
    }
    internal sealed record Slot(bool Lite)
    {
        internal const string CardMiB="6656";
        internal string FileName=>Lite?"lmb-4060.toml":"lmb.toml";
        internal string PathName=>Path.Combine(Home,FileName);
        internal string Console=>Lite?"series-s":"series-x";
        internal string Title=>Lite?"Series S":"Series X";
        internal string Name=>Lite?"RTX 4060 · 8 ГБ":"Основной";
        internal static Slot Select(int id,Adapter adapter) => new(id==2 || (id==0 && adapter.Small));
    }
    internal static bool Busy()
    {
        foreach(string name in new[]{"larp","vodka","vodka-launcher","larp-launcher","victory-suspect","victory-amd"}){
            var procs=Process.GetProcessesByName(name);
            foreach(var p in procs)p.Dispose();
            if(procs.Length>0)return true;
        }
        try {
            if(File.Exists(Lock))using(new FileStream(Lock,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)){}
        } catch(IOException){return true;} catch(UnauthorizedAccessException){return true;}
        return false;
    }
    internal static List<Session> History()
    {
        var result=new List<Session>();
        if(Directory.Exists(Logs))
            foreach(var d in Directory.EnumerateDirectories(Logs).OrderDescending().Take(100)){
                if(!Regex.IsMatch(Path.GetFileName(d),@"^\d{8}-\d{9}$")||new DirectoryInfo(d).LinkTarget!=null)continue;
                try{ result.Add(Session.Load(Path.Combine(d,"run.json"))); }catch{ /* incomplete sessions */ }
            }
        return result;
    }
    internal static void Browse(string folder,string? file=null)
    {
        if(!Directory.Exists(folder))throw new DirectoryNotFoundException("Папка не найдена.");
        var info=new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe")){UseShellExecute=false};
        if(file!=null&&File.Exists(Path.Combine(folder,file)))info.Arguments="/select,\""+Path.Combine(folder,file)+"\"";
        else info.ArgumentList.Add(folder);
        Process.Start(info)?.Dispose();
    }
}
