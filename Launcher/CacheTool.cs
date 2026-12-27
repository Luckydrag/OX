using System.IO;
using System.Text.RegularExpressions;
using System.Windows;

namespace OX;

internal static class CacheTool
{
    internal record Entry(string Name,long Size,long Stamp);
    internal record Plan(string Root,List<Entry> Files,int Unknown){
        internal long Bytes=>Files.Sum(f=>f.Size);
        internal string Size=>Bytes>=1073741824?$"{Bytes/1073741824d:F2} ГиБ":$"{Bytes/1048576d:F1} МиБ";
    }
    static bool Within(string a,string b){
        if(!Path.IsPathFullyQualified(b))return false;
        string rel=Path.GetRelativePath(b,a);
        return rel!=".."&&!rel.StartsWith(@"..\")&&!Path.IsPathRooted(rel);
    }
    static void Check(string path){
        string? part=path;
        while(part!=null){
            if((File.GetAttributes(part)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Эта папка содержит ссылку. Очистка отменена.\n"+part);
            part=Path.GetDirectoryName(part);
        }
    }
    // Delete only named transient files. Never recursively remove a user-selected folder.
    static readonly Regex Known=new(@"^(?:shaders/(?:shaders\.(?:data|index|lock)|[0-9a-f]{2}/[0-9a-f]{14,64}\.(?:bin|dxil)|[0-9a-f]{2}/(?:[0-9a-f]{30}|[0-9a-f]{62}))|images/larp-image-[0-9a-f]{16,64}\.dll|dstorage/(?:data\.bin|index\.bin|writer\.lock)|pipelines/(?:(?:created-pipelines|created-shaders|root-signatures)\.bin|root-signatures\.lock|(?:dispatched-compute|drawn-pipelines|quad-pipelines|phase-ready-graphics)\.txt|warm-manifest-v[0-9]+(?:-[0-9a-f]+)?\.bin|blobs(?:-[a-zA-Z0-9_-]+)?/(?:blobs\.(?:data|index|lock)|[0-9a-f]{2}/[0-9a-f]{30})))$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static Plan Scan(string folder){
        string root=Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        if(root.StartsWith(@"\\")||root.Length<4||!Directory.Exists(root))throw new IOException("Выбери папку кэша на локальном диске.");
        Check(root);
        foreach(var keep in new[]{R4.Cache,R4.Saves,R4.Game,AppContext.BaseDirectory}){
            if(string.IsNullOrWhiteSpace(keep))continue;
            if(Within(root,keep)||Within(keep,root))throw new IOException("Здесь находятся файлы игры или рабочей сборки. Выбери только старый кэш VODKA.");
        }
        foreach(string part in root.Split('\\')){
            if(Regex.IsMatch(part,@"^(saves|data|7952987A|storage|backup|backups|lmb-test-.*|DXCache|GLCache|D3DSCache)$",RegexOptions.IgnoreCase))
                throw new IOException("Эта папка защищена от очистки.");
        }
        if(new[]{"saves","7952987A","data","storage","game_scarlett_master.exe","vodka.exe","larp.exe","OX.exe"}.Any(n=>Path.Exists(Path.Combine(root,n))))
            throw new IOException("Здесь есть данные игры. Выбери вложенную папку cache.");
        int other=0;
        var entries=new List<Entry>();
        void Visit(string directory,int depth){
            Check(directory);
            foreach(string item in Directory.EnumerateFileSystemEntries(directory)){
                if((File.GetAttributes(item)&FileAttributes.ReparsePoint)!=0)throw new IOException("Ссылка в папке кэша. Очистка отменена.");
                if(Regex.IsMatch(Path.GetFileName(item),@"^(saves|data|7952987A|storage|backup|backups|manifest|SARC\d+~.*)$",RegexOptions.IgnoreCase)&&Directory.Exists(item))
                    throw new IOException("Здесь есть папка с данными игры. Очистка отменена.");
                var name=Path.GetRelativePath(root,item).Replace('\\','/');
                if(Directory.Exists(item)){
                    if(depth==2&&Regex.IsMatch(name,@"^pipelines/blobs(?:-[a-zA-Z0-9_-]+)?/[0-9a-f]{2}$",RegexOptions.IgnoreCase)
                      ||depth==0&&Regex.IsMatch(name,@"^(pipelines|images|dstorage|shaders)$",RegexOptions.IgnoreCase)
                      ||depth==1&&Regex.IsMatch(name,@"^(?:pipelines/blobs(?:-[a-zA-Z0-9_-]+)?|shaders/[0-9a-f]{2})$",RegexOptions.IgnoreCase))
                        Visit(item,depth+1);
                    else other++;
                } else if(Known.IsMatch(name)){
                    var file=new FileInfo(item);
                    entries.Add(new(name,file.Length,file.LastWriteTimeUtc.Ticks));
                }else other++;
            }
        }
        Visit(root,0);
        entries.Sort((a,b)=>string.CompareOrdinal(a.Name,b.Name));
        return new(root,entries,other);
    }
    internal static void Clear(Plan plan){
        if(R4.Busy())throw new IOException("Сначала закрой игру и VODKA.");
        var now=Scan(plan.Root);
        if(!now.Files.SequenceEqual(plan.Files))throw new IOException("Состав кэша изменился. Проверь папку ещё раз.");
        foreach(var file in now.Files){
            string path=Path.GetFullPath(Path.Combine(now.Root,file.Name));
            if(!Within(path,now.Root)||!Known.IsMatch(file.Name))throw new IOException("Неверный путь.");
            Check(path);
            var info=new FileInfo(path);
            if(info.Length!=file.Size||info.LastWriteTimeUtc.Ticks!=file.Stamp)throw new IOException("Кэш используется. Очистка остановлена.");
            File.Delete(path);
        }
    }
    internal static IEnumerable<string> Locations(){
        string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        foreach(string app in new[]{"larp","VODKA"}){
            string path=Path.Combine(local,app,"cache");
            if(Directory.Exists(path))yield return path;
        }
    }
}
public partial class MainWindow
{
    async void CleanVodka(){
        if(trial||launching||checking)return;
        try{await ClearOldCache();}
        catch(Exception e){Alert(e.Message);}
    }
    bool cleaning;
    async Task ClearOldCache(){
        if(cleaning)return;
        if(busy||launching||checking||R4.Busy()){Alert("Сначала закрой игру и VODKA. Дождись окончания проверки.");return;}
        string? folder=null;
        foreach(var path in CacheTool.Locations()){
            var result=MessageBox.Show(this,"Проверить эту папку?\n\n"+path+"\n\nЕё могут использовать несколько сборок. «Нет» — выбрать другую папку. Пока ничего не удаляется.","Кэш VODKA",MessageBoxButton.YesNoCancel,MessageBoxImage.Question);
            if(result==MessageBoxResult.Cancel)return;
            if(result==MessageBoxResult.Yes){folder=path;break;}
        }
        if(folder==null){
            var dialog=new Microsoft.Win32.OpenFolderDialog{Title="Выбери старую папку cache из настроек VODKA",Multiselect=false};
            if(dialog.ShowDialog(this)!=true)return;
            folder=dialog.FolderName;
            if(File.Exists(Path.Combine(folder,"vodka.exe"))&&Directory.Exists(Path.Combine(folder,"cache")))folder=Path.Combine(folder,"cache");
        }
        cleaning=true;
        State();
        Notice.Text="Считаю объём временных файлов…";
        try{
        var plan=await Task.Run(()=>CacheTool.Scan(folder));
        if(plan.Files.Count==0){Alert("Файлы кэша VODKA не найдены. Проверь путь в настройках VODKA. Ничего не удалено.");return;}
        var rows=plan.Files.GroupBy(f=>f.Name.Split('/')[0]).Select(g=>g.Key+"  ·  "+g.Count()+" шт.");
        string prompt="Удалить "+plan.Files.Count+" файлов кэша ("+plan.Size+")?\n\n"+plan.Root+"\n"+string.Join("\n",rows)+
           "\n\nДругие файлы, настройки, игра и сохранения останутся. VODKA создаст кэш заново при следующем запуске. Если папка общая, это затронет и другие сборки. Отменить удаление нельзя.";
        if(MessageBox.Show(this,prompt,"Очистить кэш VODKA",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        try{
            Notice.Text="Удаляю выбранные временные файлы…";
            await Task.Run(()=>CacheTool.Clear(plan));
            Alert("Удалено файлов кэша — "+plan.Files.Count+" ("+plan.Size+").\nСохранения и настройки на месте."+(plan.Unknown>0?"\nНезнакомые файлы и папки оставлены.":""));
        }catch(Exception e){Alert("Очистка остановлена. Некоторые файлы могли быть удалены.\n"+e.Message);}
        }finally{cleaning=false;if(page==2)SystemPage();State();}
    }
}
