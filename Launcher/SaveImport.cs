using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace OX;

internal static class SaveImport
{
    internal const string Title="7952987A";
    internal const string User=@"0009000000000001\00000000-0000-0000-0000-00007952987a";
    internal static string Target=>Path.Combine(R4.Saves,Title,"saves");
    internal static string Marker=>Path.Combine(R4.Settings,"new-game");
    internal static bool Ready=>File.Exists(Marker)||Directory.Exists(Path.Combine(Target,User));
    internal static bool Inside(string path,string parent){
        string rel=Path.GetRelativePath(Path.GetFullPath(parent),Path.GetFullPath(path));
        return !Path.IsPathRooted(rel)&&rel!=".."&&!rel.StartsWith(@"..\",StringComparison.Ordinal);
    }
    internal static void CheckPath(string path){
        string? part=Path.GetFullPath(path);
        while(part!=null){
            try{
                if((File.GetAttributes(part)&FileAttributes.ReparsePoint)!=0)
                    throw new IOException("Ссылка или связанная папка не поддерживается. Выбери прямой путь.\n"+part);
            }catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
            part=Path.GetDirectoryName(part);
        }
    }
    internal static void EnsureFolder(string path){
        CheckPath(path);Directory.CreateDirectory(path);CheckPath(path);
    }
    internal sealed record Export(string PathName,int Slots,DateTime Latest,Dictionary<string,string> Items);
    internal static IEnumerable<string> Defaults(){
        string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        foreach(var name in new[]{"larp","VODKA","LarpMoreBetter"})
            yield return Path.Combine(local,name,"data");
        if(R4.GameReady)yield return Path.Combine(R4.Game,"data");
    }
    internal static Export? Find(string selected){
        var input=Path.TrimEndingDirectorySeparator(Path.GetFullPath(selected));
        if(!Directory.Exists(input))return null;
        var roots=new[]{Path.Combine(input,"data",Title,"saves"),Path.Combine(input,Title,"saves"),Path.Combine(input,"saves"),input};
        var source=roots.FirstOrDefault(r=>Directory.Exists(Path.Combine(r,User)));
        if(source==null && input.EndsWith(@"\"+User,StringComparison.OrdinalIgnoreCase))
            source=Directory.GetParent(input)!.Parent!.FullName;
        if(source==null)return null;
        return Inspect(source);
    }
    static Export Inspect(string source){
        var container=Path.Combine(source,User);
        CheckPath(container);
        var items=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        int slots=0;long total=0;
        var latest=DateTime.MinValue;
        foreach(string sub in Directory.EnumerateDirectories(container)){
            CheckPath(sub);
            string id=Path.GetFileName(sub);
            if(!Regex.IsMatch(id,@"^[A-Za-z0-9_-]+~[0-9A-Fa-f]{16}$"))continue;
            var versions=Directory.EnumerateDirectories(sub).Where(v=>Regex.IsMatch(Path.GetFileName(v),@"^v[0-9]{1,18}$"))
                .OrderByDescending(v=>long.Parse(Path.GetFileName(v)[1..])).ToList();
            if(versions.Count==0)continue;
            var dir=versions[0];
            CheckPath(dir);
            string manifest=Path.Combine(dir,"manifest");
            CheckPath(manifest);
            if(!File.Exists(manifest)||new FileInfo(manifest).Length>1048576)throw new IOException("Повреждён manifest в "+dir);
            var fields=new List<string>();
            using(var reader=new BinaryReader(File.OpenRead(manifest))){
                while(reader.BaseStream.Position<reader.BaseStream.Length){
                    int len=reader.ReadInt32();
                    if(len<0||len>reader.BaseStream.Length-reader.BaseStream.Position||fields.Count>1024)
                        throw new IOException("Повреждено описание сохранения в "+dir);
                    fields.Add(Encoding.UTF8.GetString(reader.ReadBytes(len)));
                }
            }
            if(fields.Count<2)throw new IOException("Неполное сохранение в "+dir);
            if(!id.StartsWith(fields[0]+"~",StringComparison.OrdinalIgnoreCase))
                throw new IOException("Имя сохранения не совпадает с данными в "+dir);
            string countPath=Path.Combine(dir,"blobs");
            if(File.Exists(countPath)){
                CheckPath(countPath);
                if(new FileInfo(countPath).Length!=4||BitConverter.ToInt32(File.ReadAllBytes(countPath))!=fields.Count-2)
                    throw new IOException("Число файлов сохранения не совпадает в "+dir);
            }
            if(fields[0].StartsWith("SARC",StringComparison.OrdinalIgnoreCase)&&fields.Count>2){
                slots++;
                latest=new[]{latest,File.GetLastWriteTime(manifest)}.Max();
            }
            var names=Enumerable.Range(0,fields.Count-2).Select(i=>i.ToString()).Append("manifest");
            if(File.Exists(Path.Combine(dir,"blobs")))names=names.Append("blobs");
            foreach(string name in names){
                string file=Path.Combine(dir,name);
                CheckPath(file);
                var info=new FileInfo(file);
                if(!info.Exists||items.Count>=16384||(total+=info.Length)>1073741824L)
                    throw new IOException("Неполные или слишком большие данные сохранения.\n"+file);
                using var stream=File.OpenRead(file);
                items.Add(Path.GetRelativePath(source,file),Convert.ToHexString(SHA256.HashData(stream)));
            }
        }
        if(slots==0)throw new IOException("В папке нет завершённых сюжетных сохранений SARC.\n"+source);
        return new(source,slots,latest,items);
    }
    static bool Same(Export a,Export b)=>a.Items.Count==b.Items.Count&&a.Items.All(pair=>b.Items.GetValueOrDefault(pair.Key)==pair.Value);
    internal static void Copy(Export source){
        if(R4.Busy())throw new IOException("Сначала закрой VODKA и игру.");
        using var guard=new FileStream(R4.Lock,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        string dest=Target;
        if(Inside(source.PathName,dest)||Inside(dest,source.PathName)||Directory.Exists(dest)||File.Exists(dest))
            throw new IOException("В OX уже есть папка saves. Перезапись запрещена. Для другого прохождения собери OX в отдельную папку по инструкции docs/BUILD.md.");
        string parent=Path.GetDirectoryName(dest)!;
        EnsureFolder(parent);
        string tmp=Path.Combine(parent,".import-"+Guid.NewGuid().ToString("N"));
        EnsureFolder(tmp);
        foreach(var pair in source.Items){
            var file=Path.Combine(source.PathName,pair.Key);
            var output=Path.Combine(tmp,pair.Key);
            if(!Inside(file,source.PathName)||!Inside(output,tmp))throw new IOException("Недопустимый путь.");
            CheckPath(file);
            EnsureFolder(Path.GetDirectoryName(output)!);
            File.Copy(file,output,false);
            File.SetAttributes(output,FileAttributes.Normal);
        }
        if(!Same(source,Inspect(tmp))||!Same(source,Inspect(source.PathName)))
            throw new IOException("Сохранения изменились при копировании. Закрой VODKA и повтори импорт.");
        CheckPath(parent);
        Directory.Move(tmp,dest);
    }
}
