using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace OX;

public partial class MainWindow
{
    static readonly string[] Topics=[
        "С чего начать", "Папка игры", "Старые сохранения", "Выбор профиля", "Главная",
        "Настройки", "Экран", "Графика", "Дальность", "Освещение", "Детали мира", "Система", "Журнал"
    ];
    int guideStep;
    bool returnToGuide;
    // Keep this overlay separate from the page underneath, including pending edits.
    bool GuideVisible=>Guide.Visibility==Visibility.Visible;
    int TopicForPage()=>page switch {1=>6+group,2=>11,3=>12,_=>4};
    void GuideClicked(object sender,RoutedEventArgs e){
        if(GuideVisible)CloseGuide();
        else ShowGuide(returnToGuide?guideStep:0);
    }
    void HideWalkthrough(object sender,RoutedEventArgs e)=>CloseGuide();
    void GuideBack(object sender,RoutedEventArgs e)=>ShowGuide(guideStep-1);
    void GuideForward(object sender,RoutedEventArgs e){
        if(guideStep<Topics.Length-1)ShowGuide(guideStep+1);
        else {CloseGuide();Go(0);}
    }
    void GuideKeys(object sender,KeyEventArgs e){
        if(e.Key==Key.F1){
            if(GuideVisible)CloseGuide();else ShowGuide(returnToGuide?guideStep:TopicForPage());
            e.Handled=true;
        }else if(e.Key==Key.Escape && !SlotBox.IsDropDownOpen){
            if(GuideVisible)CloseGuide();else if(page!=0)Go(0);
            e.Handled=true;
        }
    }
    void CloseGuide(bool resume=false){
        Guide.Visibility=Visibility.Collapsed;
        HomePage.IsEnabled=Inner.IsEnabled=true;
        returnToGuide=resume;
        GuideTab.Tag=null;
        GuideTab.Content=resume?$"К шагу {guideStep+1}":"Инструкция";
        tabs[page].Tag="active";
        GuideTab.Focus();
    }
    void GuideGo(int destination,int section=0){
        CloseGuide(true);
        if(destination==1)group=section;
        Go(destination);
    }
    void ShowGuide(int step){
        guideStep=Math.Clamp(step,0,Topics.Length-1);
        Guide.Visibility=Visibility.Visible;
        HomePage.IsEnabled=Inner.IsEnabled=false;
        foreach(var tab in tabs)tab.Tag=null;
        GuideTab.Tag="active";
        GuideTab.Content="Инструкция";
        GuideMenu.Children.Clear();
        for(int i=0;i<Topics.Length;i++){
            int id=i;
            var current=i==guideStep;
            var item=Btn("",()=>ShowGuide(id));
            item.Height=37;item.Margin=new Thickness(0,0,0,1);item.Padding=new Thickness(0);
            var label=new StackPanel{Orientation=Orientation.Horizontal,Width=207};
            var number=Text($"{id+1:00}",13,current?"#203E74":"#86CFE7",true);
            number.Width=32;label.Children.Add(number);
            label.Children.Add(Text(Topics[i],15,current?"#122E5B":"#FFFFFF",current));
            if(current)item.Background=Ink("#74F0E3");
            item.Content=label;
            System.Windows.Automation.AutomationProperties.SetName(item,$"{i+1}. {Topics[i]}");
            GuideMenu.Children.Add(item);
        }
        GuidePrev.IsEnabled=guideStep>0;
        GuideNext.Content=guideStep==Topics.Length-1?"Готово  ·  На главную":"Далее  ·  "+Topics[guideStep+1]+"   →";
        GuideKicker.Text=$"ШАГ {guideStep+1:00}  /  {Topics.Length}     ·     "+(guideStep<4?"ПЕРВЫЙ ЗАПУСК":guideStep is >=6 and <=10?"НАСТРОЙКИ":"ЛАУНЧЕР");
        GuideBody.Children.Clear();
        FillGuide(guideStep);
        GuideScroll.ScrollToTop();
        if(!SlotBox.IsDropDownOpen)GuideScroll.Focus();
    }
    static TextBlock GuideText(string message,double size=15,string color="#344F70",bool strong=false){
        var t=Text(message,size,color,strong);
        t.TextTrimming=TextTrimming.None;t.TextWrapping=TextWrapping.Wrap;t.LineHeight=size+6;
        return t;
    }
    void Explain(string heading,string body){
        var h=GuideText(heading,16,"#173E82",true);
        h.Margin=new Thickness(0,GuideBody.Children.Count==0?0:12,0,2);
        GuideBody.Children.Add(h);
        GuideBody.Children.Add(GuideText(body));
    }
    void GuideNote(string text,bool warn=false){
        GuideBody.Children.Add(new Border{
            Margin=new Thickness(0,13,0,2),Padding=new Thickness(14,9,14,9),CornerRadius=new CornerRadius(8),
            Background=Ink(warn?"#FFF3DD":"#E6F8F5"),
            Child=GuideText(text,14,warn?"#76450D":"#115F61",true)
        });
    }
    Button GuideAction(string caption,Action run,bool enabled=true){
        var b=Btn(caption,run);
        b.HorizontalAlignment=HorizontalAlignment.Left;b.Height=37;b.FontSize=14;
        b.Margin=new Thickness(0,9,0,0);b.Background=Ink("#E7EFFE");b.IsEnabled=enabled;
        GuideBody.Children.Add(b);
        return b;
    }
    void GuidePath(string value,bool open=true){
        var panel=new DockPanel{Margin=new Thickness(0,5,0,1)};
        string path=Environment.ExpandEnvironmentVariables(value);
        if(open&&Directory.Exists(path)){
            var b=Btn("Открыть  ↗",()=>R4.Browse(path));
            b.FontSize=13;b.Height=32;b.Padding=new Thickness(8,3,8,3);
            DockPanel.SetDock(b,Dock.Right);panel.Children.Add(b);
        }
        var box=new TextBox{Text=value,FontSize=14,IsReadOnly=true,BorderThickness=new Thickness(0),
            Foreground=Ink("#15457B"),Background=Ink("#F1F5FC"),Padding=new Thickness(9,5,9,5),
            TextWrapping=TextWrapping.Wrap,VerticalContentAlignment=VerticalAlignment.Center};
        box.GotKeyboardFocus+=(_,_)=>box.SelectAll();
        System.Windows.Automation.AutomationProperties.SetName(box,"Путь для копирования");
        panel.Children.Add(box);GuideBody.Children.Add(panel);
    }
    async void PickGameInGuide(){
        if(trial||checking||launching||cleaning||busy||R4.Busy())return;
        try{
            if(!SetLocation())return;
            if(SaveImport.Ready)await VerifyFiles();
            else { verified=false;failure="";State(); }
            ShowGuide(2);
        }catch(Exception e){Alert(e.Message);}
    }
    bool ConfirmNewGame(){
        if(SaveImport.Ready||Directory.Exists(SaveImport.Target)||File.Exists(SaveImport.Target))return false;
        if(MessageBox.Show(this,"Начать новое прохождение в OX? Старые файлы останутся в прежней папке. После создания новых сохранений OX не заменит их автоматически.","Новая игра",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return false;
        if(R4.Busy()||Directory.Exists(SaveImport.Target)||File.Exists(SaveImport.Target))return false;
        SaveImport.EnsureFolder(R4.Settings);
        File.WriteAllText(SaveImport.Marker,"new");
        return true;
    }
    async void StoryInGuide(bool fresh){
        if(trial||checking||launching||cleaning||busy||R4.Busy()||!R4.GameReady)return;
        try{
            bool done=fresh?ConfirmNewGame():SelectStory();
            if(!done)return;
            await VerifyFiles();
            ShowGuide(verified?3:2);
            if(!verified)Alert("Проверь данные в разделе «Система».\n"+failure);
        }catch(Exception e){Alert(e.Message);}
    }
    void FillGuide(int step){
        switch(step){
            case 0:
                GuideTitle.Text="Подготовь отдельную папку OX";
                Explain("Уже есть OX.exe?","Запускай OX.exe из распакованной папки, где рядом лежит R4. Выбери постоянное место со свободным пространством и правом записи, например D:\\Games\\OX. Не помещай OX внутрь папки игры или поверх старой установки.");
                GuidePath(R4.Root);
                Explain("Если скачал исходники с GitHub","В Проводнике выбери ZIP → «Извлечь всё». Открой docs\\BUILD.md в Блокноте. Выполни Build.ps1, Test.ps1 и Stage.ps1 по инструкции. В указанной папке появится OX.exe. Для запуска нужен .NET Desktop Runtime 8 x64.");
                Explain("Сначала сохрани старое прохождение","Закрой игру и прежний лаунчер. Скопируй старую папку data целиком в другое место. Как её найти, смотри в шаге 3.");
                GuideNote("«Далее» только листает инструкцию. Чтобы вернуться к шагу после перехода во вкладку, нажми «К шагу» вверху.");
                break;
            case 1:
                GuideTitle.Text="Где найти установленную игру";
                GuideAction("Выбрать папку игры…",()=>PickGameInGuide(),!busy&&!checking&&!launching&&!cleaning);
                Explain("1. Открой Проводник клавишами Win + E","Нажми правой кнопкой по ярлыку игры и выбери «Расположение файла». Если открылась папка лаунчера, посмотри путь к игре в его настройках.");
                Explain("2. Если путь неизвестен","В разделе «Этот компьютер» открой диск с играми. Скопируй имя ниже в поле поиска справа вверху и нажми Enter. Для поиска по всем дискам начни с «Этот компьютер».");
                GuidePath("game_scarlett_master.exe",false);
                Explain("3. Проверь результат","Правой кнопкой по найденному файлу → «Расположение файла». Нажми Alt + D, затем Ctrl + C. Нужна папка, где сам файл виден сразу. Папки с OX.exe, кэшем или одним ярлыком не подойдут.");
                GuideNote(R4.GameReady?"Папка найдена. Путь указан ниже. Чтобы изменить его, нажми «Выбрать папку игры».":"Вставь путь в адресную строку окна выбора, нажми Enter и «Выбор папки». Игра в OX не входит. Поиск по дискам выполняется в Проводнике.",!R4.GameReady);
                if(R4.GameReady)GuidePath(R4.Game);
                break;
            case 2:
                GuideTitle.Text="Как продолжить старую игру";
                GuideNote(Directory.Exists(SaveImport.Target)?"В OX уже есть папка saves. Замена заблокирована. Для другого прохождения нужна отдельная папка OX.":SaveImport.Ready?"Выбрана новая игра. Пока в OX нет папки saves, ещё можно перенести старый прогресс.":"Если хочешь сохранить прогресс, сначала найди прежний профиль. Кнопка «Далее» не создаёт новую игру.",!SaveImport.Ready);
                if(Directory.Exists(SaveImport.Target)&&!SaveImport.Ready)
                    GuideNote("Не удалось распознать профиль. Проверь, не получилась ли лишняя вложенность saves\\saves. Ничего не удаляй. Проверь старую копию в отдельной установке.",true);
                if(!R4.GameReady)GuideAction("Сначала выбери игру  ↗",()=>ShowGuide(1));
                else if(!Directory.Exists(SaveImport.Target)){
                    GuideAction("Перенести сохранения…",()=>StoryInGuide(false),!busy&&!checking&&!launching&&!cleaning);
                    if(!SaveImport.Ready)GuideAction("Начать новое прохождение…",()=>StoryInGuide(true),!busy&&!checking&&!launching&&!cleaning);
                }
                Explain("1. Закрой игру и проверь старый лаунчер","Путь может быть задан в VODKA → «Настройки» → «Лаунчер» → «Папки». У переносной установки открой data рядом с программой. Сделай резервную копию всей папки data отдельно от OX.");
                Explain("2. Если путь потерялся","Нажми Win + E, затем Alt + D. Вставляй по одному пути и нажимай Enter. Если адрес не открывается, проверь следующий. Кнопка «Открыть» есть у найденных папок.");
                foreach(var path in new[]{@"%LOCALAPPDATA%\larp\data",@"%LOCALAPPDATA%\VODKA\data",@"%LOCALAPPDATA%\LarpMoreBetter\data"})
                    GuidePath(path);
                Explain("3. Сверь структуру","Открой папку data, затем 7952987A → saves. Внутри ищи 0009000000000001. Если папка не нашлась, поищи 7952987A через «Этот компьютер». Папки cache и pipelines содержат временные файлы.");
                Explain("4. Перенеси копию","Нажми «Перенести сохранения». OX проверит стандартные пути и папку data рядом с игрой. Сравни найденный путь, дату изменения и число сюжетных сохранений. «Да» копирует проверенное прохождение, «Нет» ищет дальше, «Отмена» завершает поиск. Оригиналы останутся на месте.");
                Explain("5. Если автоматический поиск ничего не нашёл","Подтверди выбор папки вручную. Укажи старую data, 7952987A или saves. Дождись сообщения о проверке копии. OX переносит последнюю версию каждого распознанного слота. Исходная папка остаётся на месте.");
                Explain("Куда OX записывает копию","После импорта в этой папке будет профиль 0009000000000001. При ручном копировании закрой оба лаунчера и копируй целую папку saves в 7952987A только при отсутствии целевой папки saves. Не объединяй папки.");
                GuidePath(SaveImport.Target);
                GuideNote("Если OX не нашёл сюжетные сохранения SARC или сообщил об ошибке manifest, остановись. Проверь другую резервную копию. Сохрани оригиналы до проверки «Продолжить» в игре.",true);
                if(!SaveImport.Ready&&!Directory.Exists(SaveImport.Target)){
                    Explain("Играешь впервые?","Только если не планируешь переносить прохождение, выбери новую игру. После первого сохранения OX не заменит его автоматически.");
                }
                break;
            case 3:
                GuideTitle.Text="Какой профиль выбрать";
                GuideNote("Видеокарта — "+gpu+" · "+adapter.Memory+". Выбран профиль "+slot.Title+".");
                Explain("Открой список в верхней строке","При первом запуске выбран Series S. Для смены профиля закрой игру. Если есть несохранённые изменения, реши, сохранить ли их перед переключением.");
                Explain("RTX 4060 с 8 ГБ → Series S","Выбери «RTX 4060 8 ГБ · Series S». Начни со штатных настроек. При генерации DLSS на этой карте оставь ×2.");
                Explain("RTX 5060 Ti с 16 ГБ → Series X","Выбери «Основной · Series X». Режим «Авто» выбирает Series S при обнаружении до 10 ГБ включительно, иначе Series X. Если память не определилась, выбери профиль вручную.");
                GuideNote("Настройки графики у профилей раздельные. Сюжет и сохранения общие для этой папки OX.");
                break;
            case 4:
                GuideTitle.Text="Главная · первый запуск";
                GuideAction("Открыть «Главную»  ↗",()=>GuideGo(0));
                Explain("1. Проверь верхнюю строку","Дождись завершения проверки. Если видишь «Настроить», вернись к шагам 2 и 3. При «Ошибка проверки» открой «Система» → «Подробности». Для игры дождись «Готово к запуску».");
                Explain("2. Посмотри на нижнюю полосу","Сверь разрешение, масштабирование, генерацию кадров и видеокарту. Нажми на нужную плитку, чтобы открыть соответствующий раздел. Шестерёнка ведёт в «Графику».");
                Explain("3. Нажми «Играть» один раз","При первом запуске подготовка шейдеров может занять время. Дождись загрузки, не открывай вторую копию. В игре нажми F10 для настроек изображения.");
                GuideNote("Если переносил прогресс, выбери «Продолжить». Проверь персонажа и последнюю миссию. Если игра предлагает только новое прохождение, выйди без сохранения и вернись к шагу 3.",true);
                break;
            case 5:
                GuideTitle.Text="Как менять настройки и отменять их";
                GuideAction("Открыть «Настройки»  ↗",()=>GuideGo(1));
                Explain("1. Закрой игру и выбери профиль","Слева пять разделов. Выбери один параметр, запомни исходное значение и раскрой список справа. На следующих шагах есть объяснение каждой настройки.");
                Explain("2. Сохрани или отмени","«Сохранить» запишет изменения для выбранного профиля. «Отменить» сбросит несохранённые изменения. Если правок нет, «Обновить» перечитает файл.");
                Explain("3. Если стало хуже","При наличии резервной копии нажми «Вернуть прежние», посмотри значения и нажми «Сохранить». Эта кнопка восстанавливает параметры графики. Сюжетные сохранения останутся на месте.");
                GuideNote("Сравни картинку на одном и том же участке. Меняй по одному параметру за раз, чтобы понять, что помогло.");
                break;
            case >=6 and <=10:
                int id=step-6;
                GuideTitle.Text="Настройки · "+Field.Groups[id];
                GuideAction("Открыть раздел «"+Field.Groups[id]+"»  ↗",()=>GuideGo(1,id));
                GuideNote(id switch{
                    0=>"Начни с 1920 × 1080 и режима без рамки. Если мешает статистика в углу, отключи её здесь. Для смены разрешения перезапусти игру.",
                    1=>"Сначала выбери способ масштабирования и его качество. Генерация добавляет промежуточные кадры. Она не исправляет задержки подгрузки.",
                    2=>"Для проверки выбери знакомый маршрут с деревьями и машинами. Повышай дальность по одному делению и проверь плавность при поворотах.",
                    3=>"Сравни тени днём, под фонарями и возле воды. Для ряби в свете фар начни с локальных теней. Меняй по одному параметру.",
                    _=>"Если на скорости появились рывки, сначала проверь подгрузку текстур. На карте с 8 ГБ начни с профиля Series S."
                });
                foreach(var field in Field.All.Where(f=>f.Group==Field.Groups[id])){
                    var value=profile?.Label(field.Key)??"—";
                    Explain(field.Label+"   ·   "+value,field.Hint);
                }
                break;
            case 11:
                GuideTitle.Text="Система · проверка и папки";
                GuideAction("Открыть «Систему»  ↗",()=>GuideGo(2));
                Explain("Проверь файлы движка","Нажми «Проверить файлы» и дождись результата. При ошибке открой «Подробности». Проверь путь игры и наличие всех файлов OX. Проверка не переустанавливает игру и не загружает недостающие файлы.");
                Explain("Открой нужную папку","«Выбрать игру» меняет путь. «Перенести сохранения» копирует старый прогресс. «Где сохранения?» ведёт к шагу 3. Прокрути правый список, чтобы увидеть настройки, данные и журналы. Папки появятся после их создания.");
                Explain("Кэш и драйвер","«Очистить кэш VODKA» нужна только для освобождения места. Сверь папку и объём до подтверждения. Другие сборки могут использовать тот же кэш. После очистки подготовка займёт время. OX показывает версию драйвера и не меняет его.");
                GuideNote("Для запуска не требуется очистка кэша или донат. Не удаляй папки data и saves.",true);
                break;
            case 12:
                GuideTitle.Text="Журнал · как сообщить об ошибке";
                GuideAction("Открыть «Журнал»  ↗",()=>GuideGo(3));
                Explain("1. Запомни момент","Отметь местное время, место в игре и действие перед проблемой. Например, на закате при повороте камеры у воды замерцали тени.");
                Explain("2. Найди нужный запуск","Журнал пишется автоматически. После выхода из игры нажми «Обновить» и выбери слева дату и время старта. До первого запуска список может быть пустым.");
                Explain("3. Сохрани отчёт","Нажми «Сохранить лог», выбери удобную папку и сохрани ZIP. В него попадёт диагностика выбранного заезда без сохранений. Автоматической отправки нет.");
                GuideNote("Перед отправкой открой архив и проверь личные данные. Для отчёта укажи модель RTX, драйвер, профиль, разрешение и время проблемы. Адрес для логов указан в README.md. Не публикуй полный лог в открытом доступе.",true);
                break;
        }
    }
}
