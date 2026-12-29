using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace OX;

public partial class MainWindow
{
    bool SetLocation(){
        var dialog=new OpenFolderDialog{Title="Где установлена игра? Выбери папку с "+R4.GameName,Multiselect=false};
        if(dialog.ShowDialog(this)!=true)return false;
        R4.SetGame(dialog.FolderName);
        return true;
    }
    void SaveHelp()=>ShowGuide(2);
    bool Offer(SaveImport.Export found,out bool stop){
        var result=MessageBox.Show(this,"Скопировать это прохождение в OX?\n\n"+found.PathName+
           "\n\nСюжетных сохранений — "+found.Slots+". Последнее изменение на диске — "+found.Latest.ToString("dd.MM.yyyy HH:mm")+
           "\n\n«Да» — перенести копию. «Нет» — поискать в другой папке. Оригиналы останутся на месте.",
            "Подтверждение переноса",MessageBoxButton.YesNoCancel,MessageBoxImage.Question);
        stop=result==MessageBoxResult.Cancel;
        if(result!=MessageBoxResult.Yes)return false;
        SaveImport.Copy(found);
        Alert("Сохранения скопированы и проверены. Выбери «Продолжить» в игре.\n\nКопия OX\n"+SaveImport.Target+"\n\nДальше прогресс в двух лаунчерах сохраняется отдельно.");
        return true;
    }
    bool SelectStory(){
        if(Directory.Exists(SaveImport.Target)){
            Alert("В OX уже есть папка saves. Подмена прохождения заблокирована. Для другого прохождения собери OX в отдельную папку по инструкции docs/BUILD.md.\n\n"+SaveImport.Target);
            return false;
        }
        foreach(var folder in SaveImport.Defaults()){
            SaveImport.Export? found;
            try{found=SaveImport.Find(folder);}catch(IOException){continue;}catch(UnauthorizedAccessException){continue;}
            if(found==null)continue;
            if(Offer(found,out bool stop))return true;
            if(stop)return false;
        }
        while(true){
            var pick=MessageBox.Show(this,"Выбрать папку с прежними сохранениями?\n\n"+
                "Ищи data рядом с vodka.exe или в папке другого лаунчера. Можно вставить в адресную строку окна выбора\n%LOCALAPPDATA%\\larp\\data\nили %LOCALAPPDATA%\\VODKA\\data\n\n"+
                "Копия появится в папке\n"+SaveImport.Target+"\nСтарые файлы останутся на месте.\n\n"+
                "«Да» — выбрать папку. «Нет» — выйти без изменений.",
                "Перенос сохранений",MessageBoxButton.YesNo,MessageBoxImage.Question);
            if(pick!=MessageBoxResult.Yes)return false;
            var dialog=new OpenFolderDialog{Title="Выбери папку старого лаунчера, data, 7952987A или saves",Multiselect=false};
            if(dialog.ShowDialog(this)!=true)return false;
            var found=SaveImport.Find(dialog.FolderName);
            if(found==null){Alert("В этой папке не нашла data\\7952987A\\saves с профилем игры. Проверь путь в настройках старого лаунчера. Папка cache не подходит.");continue;}
            if(Offer(found,out bool stop))return true;
            if(stop)return false;
        }
    }
    async Task Setup(bool changeGame=false,bool import=false){
        if(cleaning||launching||checking||R4.Busy()){Alert("Закрой игру и другие лаунчеры. Затем повтори настройку.");return;}
        try{
            if(changeGame||!R4.GameReady){
                if(!R4.GameReady)Alert("Укажи папку самой игры с файлом "+R4.GameName+".\n\nУстанавливать игру заново не нужно. Затем OX предложит скопировать старое прохождение.");
                if(!SetLocation())return;
            }
            if(import)SelectStory();
            if(!SaveImport.Ready)ShowGuide(2);
        }catch(Exception e){Alert(e.Message);}
        finally{await VerifyFiles();if(!verified&&!GuideVisible)Go(2);}
    }
}
