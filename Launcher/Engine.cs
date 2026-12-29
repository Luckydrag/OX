using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace OX;

internal static partial class R4
{
    internal static ProcessStartInfo Command(Slot slot,string log)
    {
        var psi=new ProcessStartInfo(Engine){
            WorkingDirectory=Bin,UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardOutput=true,RedirectStandardError=true
        };
        var env=psi.Environment;
        foreach(var k in env.Keys.Where(k=>Regex.IsMatch(k,@"^(LARP_|VODKA_|LMB_)",RegexOptions.IgnoreCase)).ToArray())env.Remove(k);
        foreach(var (k,v) in Options)env[k]=v;
        env["LARP_R4_INDIRECT_MESH"]="1";
        env["LARP_R4_COMPACT_YIELD"]="1";
        env["LARP_R4_S29_MENU"]="1";
        env["LARP_R4_S29_RETRY"]="1";
        // Explicit zeroes keep the 8 GiB profile independent of engine defaults.
        string extended=slot.Lite?"0":"1";
        env["LARP_R4_TABLE_RESERVE"]=extended;
        env["LARP_R4_S29_CONTACT"]=extended;
        env["LARP_R4_S29_WAVE"]=extended;
        env["LARP_R4_S29_TILES"]=extended;
        if(!slot.Lite){
            env["LARP_LOCAL_SHADOW_ISOLATION"]="observe";
            env["LARP_R4_EARLY_MODELS"]="1";
            env["LARP_R4_CONTINUITY"]="1";
            env["LARP_R4_RAY_SPAN"]="1";
            env["LARP_R4_SHADE_PRECISION"]="1";
            env["LARP_SUBMIT_SPARE_PREFILL"]="1";
            env["LARP_ASYNC_METER"]="1";
            env["LARP_R4_EDGE_RAYS"]="1";
            env["LARP_R4_KEPT"]="1";
            env["LARP_R4_SHADE_PLANE"]="1";
            env["LARP_R4_SOFT_LOD"]="1";
            env["LARP_R4_SPARE"]="1";
            env["LARP_REAP_ASSIST"]="1";
            env["LARP_RR_RAW"]="1";
            env["LARP_RR_RAW_EVEN"]="1";
            env["LARP_RR_RAW_LIGHT"]="1";
            env["LARP_STREAM_SPEED_RULE"]="soft";
        }
        env["LARP_GAME_DIR"]=Game;
        env["LARP_DATA_DIR"]=Saves;
        env["LARP_CACHE_DIR"]=Cache;
        env["LARP_PIPELINE_CACHE_DIR"]=Path.Combine(Cache,"pipelines");
        env["LARP_CONFIG"]=slot.PathName;
        env["LARP_PROGRESS_FILE"]=Path.Combine(log,"progress.json");
        env["LARP_SETTINGS_INBOX"]=Path.Combine(log,"graphics-request.txt");
        env["LARP_STREAMLINE_DIR"]=Path.Combine(Bin,"streamline");
        env["LARP_FSR_PATH"]=Path.Combine(Bin,"fsr");
        env["LARP_DLSS_PATH"]=Path.Combine(Bin,"dlss");
        foreach(var a in new[]{"run",Path.Combine(Game,GameName),"--execute","--console",slot.Console,"--config",slot.PathName})psi.ArgumentList.Add(a);
        if(slot.Lite){
            string cfg=File.ReadAllText(slot.PathName);
            if(new[]{"rr_raw","ray_reconstruction"}.All(k=>Regex.IsMatch(cfg,@"(?im)^\s*"+k+@"\s*=\s*true\b")))env["LARP_ALIAS_SHARE"]="0";
            psi.ArgumentList.Add("--card-budget");
            psi.ArgumentList.Add(Slot.CardMiB);
        }
        psi.ArgumentList.Add("--");
        psi.ArgumentList.Add("-skipToIIS");
        return psi;
    }
    static string Hash(string file){
        SaveImport.CheckPath(file);
        using var s=File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(s));
    }
    internal static Task Check(Slot slot)=>Task.Run(()=>{
        if(!GameReady)throw new IOException("Выбери папку игры в разделе «Система».");
        SaveImport.CheckPath(Saves);
        SaveImport.CheckPath(SaveImport.Target);
        if(!SaveImport.Ready)throw new IOException("Выбери сохранения в разделе «Система».");
        string receipt=Path.Combine(Home,"receipt-r4.json");
        var pin=typeof(R4).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute),false)
            .Cast<System.Reflection.AssemblyMetadataAttribute>()
            .SingleOrDefault(a=>a.Key=="OXReceiptSHA256")?.Value;
        if(pin is null || !Regex.IsMatch(pin,"^[0-9A-F]{64}$") || Hash(receipt)!=pin)
            throw new IOException("Не удалось подтвердить список файлов R4. Повтори сборку через Stage.ps1 в новой папке.");
        var files=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(receipt))!;
        foreach(var (key,value) in files){
            var file=Path.Combine(Home,"release-r4",key);
            if(!File.Exists(file)||Hash(file)!=value)throw new IOException("Повреждён или отсутствует файл "+key);
        }
        if(!files.ContainsKey("bin/larp.exe") || !files.ContainsKey("bin/shader_tune_table.json"))
            throw new IOException("Неполный список файлов R4.");
        var actual=Directory.EnumerateFiles(Path.Combine(Home,"release-r4"),"*",
            new EnumerationOptions{ RecurseSubdirectories=true, AttributesToSkip=FileAttributes.ReparsePoint, IgnoreInaccessible=false })
            .Select(f=>Path.GetRelativePath(Path.Combine(Home,"release-r4"),f).Replace('\\','/'));
        if(actual.Any(f=>!files.ContainsKey(f)))
            throw new IOException("В папке движка обнаружены дополнительные файлы. Используй чистую сборку.");
        SaveImport.CheckPath(slot.PathName);
        if(Regex.IsMatch(File.ReadAllText(slot.PathName),@"(?i)LARP_(INPUT_SCRIPT|BENCH|LOCK_PHYSICAL_INPUT|QA_REMOTE|DATA_DIR|CACHE_DIR|GAME_DIR|PIPELINE_CACHE_DIR|CONFIG|SETTINGS_INBOX)"))
            throw new IOException("В профиле обнаружено переназначение путей или управления.");
        if(!System.Runtime.Intrinsics.X86.Avx2.IsSupported)throw new IOException("Этому движку нужен процессор с поддержкой AVX2.");
        Count=files.Count;
    });
    internal static int NextPollMs(string line) =>
        Regex.IsMatch(line,@"\bseen=10 assigned=\d+ active=10 failed=0\z") ? 30000 : 4200;
    static async Task TrackCompiler(Process p,Task exit,string log){
        try {
            var pool=R4CompilerPlacement.EfficiencySets();
            if(pool.Length<2)return;
            bool ready=false;
            string previous="";
            using var input=new StreamReader(new FileStream(Path.Combine(log,"stderr.log"),FileMode.Open,FileAccess.Read,FileShare.ReadWrite));
            int interval=4200;
            while(await Task.WhenAny(exit,Task.Delay(interval))!=exit){
                if(!ready && !(await input.ReadToEndAsync()).Contains("DLSS: feature made render"))continue;
                ready=true;
                p.Refresh();
                var line=R4CompilerPlacement.Place(p,pool[^1]);
                if(previous!=line)File.AppendAllText(Path.Combine(log,"compiler.log"),line+Environment.NewLine);
                interval=NextPollMs(line);
                previous=line;
            }
        } catch { /* Optional, only supported on some processors. */ }
    }
    internal static async Task Run(Slot slot,Action started){
        await Check(slot);
        if(Busy())throw new IOException("Сначала закрой другую игру и VODKA.");
        using var guard=new FileStream(Lock,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        string log=Path.Combine(Logs,DateTime.Now.ToString("yyyyMMdd-HHmmssfff"));
        foreach(var d in new[]{Saves,Path.Combine(Cache,"pipelines"),log})SaveImport.EnsureFolder(d);
        string build=Version()+" · "+slot.Title;
        var start=DateTimeOffset.Now;
        string file=Path.Combine(log,"run.json");
        File.WriteAllText(file,JsonSerializer.Serialize(new{build,start}));
        var psi=Command(slot,log);
        using var stdout=new FileStream(Path.Combine(log,"stdout.log"),FileMode.CreateNew,FileAccess.Write,FileShare.Read,4096,true);
        using var stderr=new FileStream(Path.Combine(log,"stderr.log"),FileMode.CreateNew,FileAccess.Write,FileShare.Read,4096,true);
        using var proc=Process.Start(psi)??throw new IOException("Не удалось запустить R4.");
        var exit=proc.WaitForExitAsync();
        var output=proc.StandardOutput.BaseStream.CopyToAsync(stdout);
        var errors=proc.StandardError.BaseStream.CopyToAsync(stderr);
        var compiler=Task.Run(()=>TrackCompiler(proc,exit,log));
        var stats=Task.Run(()=>Diagnostics.Record(log,slot,proc,exit));
        started();
        await Task.WhenAll(exit,output,errors,compiler,stats);
        int exitCode=proc.ExitCode;
        File.WriteAllText(file,JsonSerializer.Serialize(new{build,start,end=DateTimeOffset.Now,exitCode}));
        if(exitCode!=0)throw new IOException("R4 завершилась с ошибкой. Открой последний заезд в журнале.");
    }
}
