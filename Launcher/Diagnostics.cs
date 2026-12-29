using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace OX;

internal static class Diagnostics
{
    internal static async Task Record(string folder,R4.Slot slot,Process game,Task exit){
        try{
            var adapter=R4.Detect();
            var cfg=new Profile(slot.PathName);
            var info=new{
                launcher="OX S29 Community Preview",engine=R4.Version(),profile=slot.Title,
                system=Environment.OSVersion.Version.ToString(),threads=Environment.ProcessorCount,
                gpu=adapter.Name,vram_bytes=adapter.Bytes,budget_mib=slot.Lite?R4.Slot.CardMiB:"auto",
                graphics=Field.All.Where(f=>cfg.Values.ContainsKey(f.Key)&&f.Values.Contains(cfg.Values[f.Key]))
                    .ToDictionary(f=>f.Key,f=>cfg.Values[f.Key])
            };
            File.WriteAllText(Path.Combine(folder,"graphics.json"),JsonSerializer.Serialize(info,new JsonSerializerOptions{WriteIndented=true}));
            using var log=new StreamWriter(Path.Combine(folder,"performance.csv"),false,Encoding.UTF8){AutoFlush=true};
            log.WriteLine("time_local,cpu_percent_all_cores,working_set_mib,private_mib,threads,handles");
            var clock=Stopwatch.StartNew();
            double at=clock.Elapsed.TotalSeconds;
            var cpu=game.TotalProcessorTime;
            while(!exit.IsCompleted){
                game.Refresh();
                var next=game.TotalProcessorTime;
                double now=clock.Elapsed.TotalSeconds;
                string pct=now-at<0.2?"":Math.Clamp((next-cpu).TotalSeconds*100/((now-at)*Environment.ProcessorCount),0,100).ToString("F2",System.Globalization.CultureInfo.InvariantCulture);
                log.WriteLine($"{DateTimeOffset.Now:O},{pct},{game.WorkingSet64/1048576},{game.PrivateMemorySize64/1048576},{game.Threads.Count},{game.HandleCount}");
                cpu=next;at=now;
                if(await Task.WhenAny(exit,Task.Delay(5000))==exit)break;
            }
        } catch(Exception ex){
            try{if(!exit.IsCompleted)File.AppendAllText(Path.Combine(folder,"diagnostics.log"),ex.GetType().Name+Environment.NewLine);}catch{}
        }
    }
    static readonly Regex Paths=new(@"(?i)(?:[a-z]:[\\/]|\\\\[^\\\s]+\\|file:///|https?://).*",RegexOptions.CultureInvariant);
    static readonly Regex Sensitive=new(@"(?i)(?:password|bearer |api[_-]?key|token=|authorization:|cookie:|[^\s@]+@[^\s@]+\.[^\s@]+|xuid|gamertag|sarc[0-9]|player~)",RegexOptions.CultureInvariant);
    internal static string Clean(string line){
        if(Sensitive.IsMatch(line))return "[private]";
        if(line.Contains('\\')||line.Contains('/'))line=Paths.Replace(line,"[path]");
        foreach(string value in privateNames)
            if(value.Length>=3)line=line.Replace(value,"[local]",StringComparison.OrdinalIgnoreCase);
        return line;
    }
    static readonly string[] privateNames=[Environment.UserName,Environment.MachineName];
    internal static void Export(Session record,string output){
        if(!Regex.IsMatch(Path.GetFileName(record.Folder),@"^\d{8}-\d{9}$")
           ||!string.Equals(Path.GetDirectoryName(record.Folder),R4.Logs,StringComparison.OrdinalIgnoreCase)
           ||new DirectoryInfo(record.Folder).LinkTarget!=null)
            throw new IOException("Проверь папку заезда.");
        if(!string.Equals(Path.GetExtension(output),".zip",StringComparison.OrdinalIgnoreCase))
            throw new IOException("Укажи новое имя с расширением .zip.");
        if(!Path.IsPathFullyQualified(output)||File.Exists(output))throw new IOException("Выбери новое имя файла.");
        if(Regex.IsMatch(output,@"(?i)[\\/](?:saves|7952987A|storage|cache)[\\/]"))
            throw new IOException("Выбери папку для документов вне игры.");
        string tmp=output+"."+Guid.NewGuid().ToString("N")+".tmp";
        using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        using(var zip=new ZipArchive(file,ZipArchiveMode.Create)){
            void Put(string name,string text){
                using var writer=new StreamWriter(zip.CreateEntry(name,CompressionLevel.Fastest).Open());
                writer.Write(text);
            }
            Put("session.json",JsonSerializer.Serialize(new{release="OX S29 Community Preview",record.Start,record.End,record.Exit,snapshot=DateTimeOffset.Now}));
            int count=0;
            foreach(string name in new[]{"graphics.json","performance.csv","stderr.log","stdout.log","compiler.log","diagnostics.log"}){
                string source=Path.Combine(record.Folder,name);
                if(!File.Exists(source)||new FileInfo(source).LinkTarget!=null)continue;
                using var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
                long length=input.Length;
                if(length==0)continue;
                count++;
                bool tail=length>67108864;
                if(tail)input.Seek(-67108864,SeekOrigin.End);
                using var reader=new StreamReader(input);
                using var writer=new StreamWriter(zip.CreateEntry(name,CompressionLevel.Fastest).Open());
                if(tail){reader.ReadLine();writer.WriteLine("[last 64 MiB]");}
                while(reader.ReadLine() is string line){
                    writer.WriteLine(Clean(line));
                    if(input.Position>length)break;
                }
            }
            if(count==0)throw new IOException("Журнал пока пуст. Дождись запуска игры.");
        }
        File.Move(tmp,output,false);
    }
}
public partial class MainWindow
{
    bool exporting;
    async void SaveReport(Session record){
        if(exporting||trial)return;
        var dialog=new SaveFileDialog{Title="Сохранить лог заезда",Filter="Отчёт OX (*.zip)|*.zip",DefaultExt=".zip",
            FileName="OX-log-"+record.Start.ToLocalTime().ToString("yyyyMMdd-HHmmss")+".zip",
            InitialDirectory=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)};
        if(dialog.ShowDialog(this)!=true)return;
        var output=dialog.FileName;
        try{
            exporting=true;
            Notice.Text="Собираю отчёт…";
            await Task.Run(()=>Diagnostics.Export(record,output));
            Alert("Лог сохранён в ZIP\n"+dialog.FileName+"\n\nСохранения игры не включены. Отчёт никуда не отправлялся.");
        }catch(Exception e){Alert("Не удалось сохранить лог.\n"+e.Message);}
        finally{exporting=false;if(page==3)LogPage();}
    }
}
