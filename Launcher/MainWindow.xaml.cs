using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Brush=System.Windows.Media.Brush;

namespace OX;

public partial class MainWindow:Window
{
    static readonly string Desk=R4.Settings;
    static readonly string Choice=Path.Combine(Desk,"background.txt");
    readonly Button[] tabs;
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(2)};
    readonly string version=R4.Version();
    static readonly string ProfileChoice=Path.Combine(Desk,"profile.txt");
    readonly R4.Adapter adapter=R4.Detect();
    R4.Slot slot=new(false);
    string gpu=>adapter.Name;
    int mode;
    bool switching;
    void Choose(int id,bool persist)
    {
        switching=true;
        try{
            mode=id is 1 or 2?id:0;
            slot=R4.Slot.Select(mode,adapter);
            SlotBox.SelectedIndex=mode;
            SlotBox.ToolTip="Авто выбирает профиль по объёму памяти. Для 8 ГБ выбери Series S.\nОбнаружено — "+adapter.Name+" · "+adapter.Memory+
                "\nСейчас: "+slot.Name+" · "+slot.Title+"\nУ каждого профиля свои настройки. Сохранения общие.";
            ConsoleText.Text=slot.Title.ToUpperInvariant();
            if(persist&&!trial)try{
                Directory.CreateDirectory(Desk);
                File.WriteAllText(ProfileChoice,mode switch{1=>"main",2=>"4060",_=>"auto"});
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException){Alert("Выбор действует до закрытия OX.");}
            Reload();
        }
        finally{switching=false;}
    }
    void InitProfiles()
    {
        SlotBox.ItemsSource=new[]{"Авто  ·  "+R4.Slot.Select(0,adapter).Title,"Основной  ·  Series X","RTX 4060 8 ГБ  ·  Series S"};
        // Dedicated 8 GiB distribution. Keep an explicit profile choice on subsequent runs.
        int id=2;
        if(!trial)try{
            id=File.ReadAllText(ProfileChoice).Trim() switch{"main"=>1,"4060"=>2,_=>0};
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException){}
        Choose(id,false);
        SlotBox.SelectionChanged+=SwitchSlot;
    }
    async void SwitchSlot(object sender,SelectionChangedEventArgs e)
    {
        if(switching||SlotBox.SelectedIndex<0||SlotBox.SelectedIndex==mode)return;
        var id=SlotBox.SelectedIndex;
        bool cancel=checking||launching||busy||R4.Busy();
        if(!cancel && profile?.Dirty==true){
            var action=MessageBox.Show(this,"Сохранить изменения в профиле «"+slot.Name+"» перед переключением?","OX Launcher",MessageBoxButton.YesNoCancel,MessageBoxImage.Question);
            cancel=action==MessageBoxResult.Cancel;
            if(action==MessageBoxResult.Yes){
                try{SaveProfile();cancel=profile?.Dirty!=false;}
                catch(Exception ex){Alert(ex.Message);cancel=true;}
            }
        }
        if(cancel){
            switching=true;SlotBox.SelectedIndex=mode;switching=false;return;
        }
        Choose(id,true);
        Go(page);
        await VerifyFiles();
        if(page==1)Go(1);
        if(GuideVisible)ShowGuide(guideStep);
    }

    readonly bool trial;
    int slide, page, group, session;
    bool checking, verified, launching, busy, probing;
    string failure="";
    Profile? profile;
    List<Session> history=[];
    Button? save,undo,restore;

    [STAThread] public static int Main(string[] args)
    {
        try {
            var test=args.SequenceEqual(new[]{"--verify"});
            using var unique=new Mutex(true,test?@"Local\OxPortableCheck":@"Local\OxPortable",out var first);
            if(!first){
                foreach(var p in Process.GetProcessesByName("OX")){
                    using(p)if(p.Id!=Environment.ProcessId && p.MainWindowHandle!=IntPtr.Zero){
                        ShowWindow(p.MainWindowHandle,9); SetForegroundWindow(p.MainWindowHandle);break;
                    }
                }
                return 0;
            }
            var app=new Application();
            var win=new MainWindow(test);
            return app.Run(win);
        }catch(Exception e){
            if(args.Length>0)File.WriteAllText("ox-failure.txt",e.ToString());
            else MessageBox.Show(e.Message,"OX Launcher",MessageBoxButton.OK,MessageBoxImage.Error);
            return 1;
        }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window,int state);

    MainWindow(bool test)
    {
        trial=test;
        InitializeComponent();
        tabs=[HomeTab,SettingsTab,SystemTab,LogTab];
        var area=SystemParameters.WorkArea;
        double scale=Math.Min(1,Math.Min((area.Width-16)/Width,(area.Height-16)/Height));
        Width*=scale;Height*=scale;
        if(trial){ShowInTaskbar=false; ShowActivated=false; WindowStartupLocation=WindowStartupLocation.Manual;Left=-30000;Top=-30000;}
        VersionText.Text="1.0.0   /   "+version;
        if(!trial)try{int.TryParse(File.ReadAllText(Choice),out slide);}catch(IOException){}catch(UnauthorizedAccessException){}
        BackgroundAt(slide,false);
        InitProfiles();
        Loaded+=async (_,_)=>{
            if(trial){await VerifyUI();return;}
            await FirstScreen();
            timer.Tick+=async (_,_)=>await RefreshBusy();
            timer.Start();
        };
        Closing+=ClosingWindow;
        GuideScroll.ScrollChanged+=(_,_)=>MoreBelow.Visibility=
            GuideScroll.ScrollableHeight-GuideScroll.VerticalOffset>2?Visibility.Visible:Visibility.Collapsed;
        PreviewKeyDown+=GuideKeys;
    }
    async Task FirstScreen(){
        if((!R4.GameReady||!SaveImport.Ready)&&!R4.Busy()){
            State();
            ShowGuide(R4.GameReady?2:0);
        }else await VerifyFiles();
    }
    void ClosingWindow(object? s,CancelEventArgs e)
    {
        if(launching){e.Cancel=true;WindowState=WindowState.Minimized;return;}
        if(exporting){e.Cancel=true;return;}
        if(cleaning){e.Cancel=true;Alert("Дождись завершения очистки.");return;}
        if(!trial && profile?.Dirty==true && MessageBox.Show(this,"Закрыть OX без сохранения изменений?","OX",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)e.Cancel=true;
    }
    void DragBar(object s,MouseButtonEventArgs e){if(e.ButtonState==MouseButtonState.Pressed)DragMove();}
    void Minimize(object s,RoutedEventArgs e)=>WindowState=WindowState.Minimized;
    void Quit(object s,RoutedEventArgs e)=>Close();
    void Graphics(object s,RoutedEventArgs e){group=1;Go(1);}
    void Navigate(object s,RoutedEventArgs e){
        if(GuideVisible)CloseGuide();
        if(returnToGuide){returnToGuide=false;GuideTab.Content="Инструкция";}
        Go(Array.IndexOf(tabs,(Button)s));
    }
    void Previous(object s,RoutedEventArgs e)=>BackgroundAt(slide+1,true);
    void Next(object s,RoutedEventArgs e)=>BackgroundAt(slide+1,true);
    void BackgroundAt(int id,bool persist)
    {
        slide=Math.Max(id%2,0);
        Scene.Source=CoastIllustration(slide==1);
        Scene.Width=1100;
        Scene.Height=498;
        Scene.RenderTransformOrigin=new Point(.5,.5);
        var backdrop = new TransformGroup();
        {
            backdrop.Children.Add(new ScaleTransform(1.16,1.16));
            backdrop.Children.Add(new TranslateTransform(65,-29));
        }
        Scene.RenderTransform=backdrop;
        Scene.VerticalAlignment=VerticalAlignment.Center;
        SlideNumber.Text=$"0{slide+1}";
        if(persist&&!trial)try{Directory.CreateDirectory(Desk);File.WriteAllText(Choice,slide.ToString());}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    static Brush Ink(string v)=>(Brush)new BrushConverter().ConvertFromString(v)!;
    static TextBlock Text(string text,double size=15,string color="#213858",bool strong=false)=>new(){
        Text=text,FontSize=size,VerticalAlignment=VerticalAlignment.Center,Foreground=Ink(color),
        FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,TextTrimming=TextTrimming.CharacterEllipsis};
    static TextBlock Symbol(string code,double size)=>new(){
        FontFamily=new FontFamily("Segoe MDL2 Assets"),Text=code,Foreground=Ink("#2551A4"),
        FontSize=size,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
    Button Btn(string label,Action action,bool primary=false)
    {
        var b=new Button{Content=label,Margin=new Thickness(7,0,0,0),Height=42};
        if(primary)b.Style=(Style)FindResource("Primary");
        b.Click+=(_,_)=>{try{action();}catch(Exception e){Alert(e.Message);}};
        return b;
    }
    void Alert(string msg)
    {
        if(trial)throw new InvalidOperationException(msg);
        MessageBox.Show(this,msg,"OX Launcher",MessageBoxButton.OK,MessageBoxImage.Information);
    }
    void Reload()
    {
        try{profile=new Profile(slot.PathName);}
        catch(Exception ex){profile=null;verified=false;failure=ex.Message;}
        Metrics();
    }
    void Metrics()
    {
        Specs.Children.Clear();
        string V(string name)=>profile?.Label(name)??"—";
        string backend=V("graphics.fg_backend"),mult=V("graphics.fg_multiplier");
        string fg=backend=="Выкл."||mult=="Выкл."?"Выкл.":backend+"  "+mult;
        string up=V("graphics.upscaler");if(up!="Выкл.")up+=" · "+V("graphics.upscaler_mode");
        void Add(string glyph,string label,string value,int index)
        {
            var pair=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(17,0,0,0)};
            pair.Children.Add(Text(label,14,"#647894"));
            var v=Text(value,value.Length>19?15:18,"#182F51",true);v.Margin=new Thickness(0,3,0,0);pair.Children.Add(v);
            var row=new DockPanel{Margin=new Thickness(26,0,10,0)};
            row.Children.Add(Symbol(glyph,28));row.Children.Add(pair);
            var line=new Border{Child=row,BorderThickness=new Thickness(index==0?0:1,0,0,0),BorderBrush=Ink("#DEE8F4"),Height=48};
            var button=Btn("",()=>{if(index==3)Go(2);else{group=index==0?0:1;Go(1);}});
            button.Height=80;button.Width=264;button.Padding=new Thickness(0);button.Margin=new Thickness(0);
            button.Content=line;button.ToolTip=value;line.Width=262;
            Specs.Children.Add(button);
        }
        Add("\uE7F4","Разрешение",V("display.resolution"),0);
        Add("\uE740","Масштабирование",up,1);
        Add("\uE81E","Генерация кадров",fg,2);
        Add("\uE950","Видеокарта ПК",gpu,3);
    }
    async Task VerifyFiles()
    {
        if(checking || launching)return;
        checking=true; failure=""; verified=false;State();
        try{
            await R4.Check(slot);
            if(profile?.Dirty!=true)Reload();
            verified=profile!=null;
            busy=R4.Busy();
        }catch(Exception ex){failure=ex.Message;}
        finally{checking=false;State();if(page==2)SystemPage();}
    }
    async Task RefreshBusy()
    {
        if(probing||checking || (launching && busy))return;
        probing=true;
        try{
            bool active=await Task.Run(R4.Busy);
            if(active!=busy){
                if(launching){busy=active;State();return;}
                busy=active;
                if(!busy && profile?.Dirty!=true)Reload();
                State();
                if(page!=0)Go(page);
                if(GuideVisible&&guideStep is 1 or 2)ShowGuide(guideStep);
            }
        } catch {busy=true;State();}
        finally{probing=false;}
    }
    void State()
    {
        string state=launching?(busy?"Игра запущена":"Запуск игры"):busy?"Игра запущена":checking?"Проверка файлов":!verified?(!R4.GameReady||!SaveImport.Ready?"Нужна настройка":"Ошибка проверки"):"Готово к запуску";
        StateLabel.Text=state; StateLabel.ToolTip=failure.Length==0?null:failure;
        StateLight.Fill=Ink(launching||busy||checking?"#2BBACD":verified?"#16B189":"#E86773");
        SlotBox.IsEnabled=!busy&&!launching&&!checking;
        PlayButton.IsEnabled=!cleaning&&!launching&&!checking&&!busy;
        PlayLabel.Text=launching?(busy?"В игре":"Запуск…"):busy?"В игре":checking?"Проверка…":verified?"Играть":!R4.GameReady||!SaveImport.Ready?"Настроить":"Проверить";
        Rows.IsEnabled=page!=1||(!busy&&!launching&&!checking);
        if(page==1)SaveState();
    }
    async void Play(object s,RoutedEventArgs e)
    {
        if(trial||cleaning||checking||busy||launching)return;
        if(!R4.GameReady||!SaveImport.Ready){ShowGuide(R4.GameReady?2:1);return;}
        if(!verified){await VerifyFiles();if(!verified)Go(2);return;}
        if(profile?.Dirty==true){Go(1);Notice.Text="Сначала сохрани или отмени изменения.";return;}
        if(R4.Busy()){busy=true;State();return;}
        launching=true;State();
        try{
            await R4.Run(slot,()=>WindowState=WindowState.Minimized);
        }catch(Exception ex){
            WindowState=WindowState.Normal;Go(3);Alert(ex.Message);
        }
        finally{
            launching=false;busy=R4.Busy();Reload();State();
            if(page!=0)Go(page);
            if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
        }
    }
    void Go(int target)
    {
        if(target<0 || target>=tabs.Length)return;
        if(target==1 && page!=1 && profile?.Dirty!=true)Reload();
        page=target;
        for(int i=0;i<tabs.Length;i++)tabs[i].Tag=!GuideVisible&&page==i?"active":null;
        HomePage.Visibility=page==0?Visibility.Visible:Visibility.Collapsed;
        Inner.Visibility=page==0?Visibility.Collapsed:Visibility.Visible;
        if(page==1)SettingsPage();
        if(page==2)SystemPage();
        if(page==3){history=R4.History();session=0;LogPage();}
        State();
    }
    void NewPage(string heading,string info)
    {
        Heading.Text=heading;Meta.Text=info;
        Menu.Children.Clear();Rows.Children.Clear();Actions.Children.Clear();Notice.Text="";
        PanelScroll.ScrollToTop();
    }
    void MenuItem(string title,string icon,Action click,bool selected)
    {
        var b=Btn("",click);b.Height=52;b.Margin=new Thickness(0,0,0,5);b.Padding=new Thickness(0);
        var row=new StackPanel{Orientation=Orientation.Horizontal,Width=194};
        var glyph=Symbol(icon,18);glyph.Margin=new Thickness(0,0,15,0);row.Children.Add(glyph);
        var text=Text(title,15,"#465E82",true); row.Children.Add(text);
        if(selected){b.Background=Ink("#1F439A");text.Foreground=glyph.Foreground=Brushes.White;}
        b.Content=row;Menu.Children.Add(b);
    }
    void Row(string caption,FrameworkElement control,string? note=null)
    {
        var dock=new DockPanel{MinHeight=55,LastChildFill=true};
        DockPanel.SetDock(control,Dock.Right);control.VerticalAlignment=VerticalAlignment.Center;dock.Children.Add(control);
        var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,12,0)};
        text.Children.Add(Text(caption,15,"#243F67",true));
        if(note!=null){var n=Text(note,12.5,"#546B88");n.ToolTip=note;text.Children.Add(n);}
        dock.Children.Add(text);
        Rows.Children.Add(new Border{Child=dock,BorderThickness=new Thickness(0,Rows.Children.Count==0?0:1,0,0),BorderBrush=Ink("#E4ECF6")});
    }
    void SettingsPage()
    {
        NewPage("Настройки",version+"    /    "+slot.Name+"    /    "+slot.Title);
        string[] icons=["\uE7F4","\uE790","\uE7C1","\uE706","\uE81E"];
        for(int i=0;i<icons.Length;i++){
            int id=i;MenuItem(Field.Groups[id],icons[id],()=>{group=id;SettingsPage();},id==group);
        }
        foreach(var f in Field.All.Where(f=>f.Group==Field.Groups[group]))
        {
            if(profile==null||!profile.Values.TryGetValue(f.Key,out var value)){Row(f.Label,Text("Нет в профиле"));continue;}
            var tokens=f.Values.ToList();if(!tokens.Contains(value))tokens.Add(value);
            var combo=new ComboBox{Width=247,Height=35,FontSize=14,Padding=new Thickness(10,4,0,4),
                ItemsSource=tokens.Select(f.Format).ToList(),SelectedIndex=tokens.IndexOf(value),Foreground=Ink("#203E74"),
                BorderBrush=Ink("#C8D6EA"),Background=Brushes.White,Tag=f.Key};
            System.Windows.Automation.AutomationProperties.SetName(combo,f.Label);
            combo.SelectionChanged+=(_,_)=>{
                if(combo.SelectedIndex<0||profile==null)return;
                profile.Values[f.Key]=tokens[combo.SelectedIndex];
                SaveState();
            };
            combo.ToolTip=f.Hint;
            Row(f.Label,combo,f.Hint);
        }
        restore=Btn("Вернуть прежние",()=>{profile!.ImportLast();SettingsPage();});
        restore.ToolTip="Вернуть предыдущие настройки графики. Прохождение не изменится. Чтобы применить их, нажми «Сохранить».";
        undo=Btn("Обновить",()=>{Reload();SettingsPage();});
        save=Btn("Сохранить",SaveProfile,true);
        Actions.Children.Add(restore);Actions.Children.Add(undo);Actions.Children.Add(save);
        SaveState();
    }
    void CheckGenerator()
    {
        if(profile==null||!slot.Lite)return;
        var v=profile.Values;
        if(v.GetValueOrDefault("graphics.fg_multiplier") is "3x" or "4x" or "5x" or "6x"
            && v.GetValueOrDefault("graphics.fg_backend") is "dlss_streamline" or "dlss_ngx" or "auto")
            throw new InvalidOperationException("Для RTX 4060 выбери ×2 с DLSS. У встроенного MVFG есть другие множители.");
    }
    void SaveState()
    {
        if(save==null||undo==null||restore==null)return;
        bool edit=!busy&&!launching&&!checking&&profile!=null;
        bool dirty=profile?.Dirty==true;
        undo.Content=dirty?"Отменить":"Обновить";
        undo.ToolTip="Загрузить настройки с диска и отменить несохранённые правки.";
        string info=busy||launching?"Во время игры используй F10.":checking?"Проверка сборки…":profile==null?"Профиль недоступен. Перейди в раздел «Система».":dirty?"Изменения вступят в силу при следующем запуске.":slot.Lite?"Для видеокарты на 8 ГБ. В игре настройки открываются по F10.":"Для более мощной видеокарты. В игре нажми F10.";
        bool valid=true;
        if(edit&&dirty)try{profile!.Validate();CheckGenerator();}catch(InvalidOperationException ex){valid=false;info=ex.Message;}
        save.IsEnabled=edit&&dirty&&valid;undo.IsEnabled=!busy&&!launching;
        restore.IsEnabled=edit&&File.Exists(profile?.Backup);
        Notice.Text=info;
    }
    void SaveProfile()
    {
        if(profile==null||busy||launching||checking)return;
        if(!trial&&R4.Busy()){busy=true;State();return;}
        if(trial)throw new InvalidOperationException("Проверка интерфейса не записывает основной профиль.");
        CheckGenerator();
        profile.Save(R4.Lock);
        Reload();SettingsPage();Notice.Text="Сохранено. Предыдущие значения доступны из копии.";
    }
    void SystemPage()
    {
        NewPage("Система",gpu+" · "+adapter.Memory+"    /    "+slot.Title+"    /    "+version);
        MenuItem("Выбрать игру","\uE8B7",async ()=>await Setup(true),false);
        MenuItem("Перенести сохранения","\uE896",async ()=>await Setup(false,true),false);
        MenuItem("Где сохранения?","\uE897",SaveHelp,false);
        MenuItem("Очистить кэш VODKA","\uE74D",CleanVodka,false);
        MenuItem("Как пользоваться","\uE8A5",()=>ShowGuide(0),false);
        string info=verified?$"Проверено файлов: {R4.Count}":checking?"Проверка…":"Ждёт проверки";
        Row("Файлы движка",Text(info,15,verified?"#00846F":"#355D9C",true),version);
        Row("Драйвер",Text(adapter.DriverCode > 0 ? $"{adapter.DriverCode/100}.{adapter.DriverCode%100:00}" : "Не определён"),
            "Тесты только на NVIDIA GeForce RTX. Замеры на RTX 5060 Ti 16 ГБ, драйвер 617.42.");
        SupportRow();
        void Place(string title,string folder,string? file=null)
        {
            var button=Btn("Открыть  ↗",()=>R4.Browse(folder,file));
            button.IsEnabled=Directory.Exists(folder);
            Row(title,button,file==null?folder:Path.Combine(folder,file));
        }
        if(R4.GameReady)Place("Игра",R4.Game);else Row("Папка игры",Btn("Выбрать",async ()=>await Setup(true)),"Укажи папку с "+R4.GameName);Place("Настройки · "+slot.Name,R4.Home,slot.FileName);
        Row("Сохранения OX",Btn("Где искать?",SaveHelp),SaveImport.Target);
        if(Directory.Exists(R4.Saves))Place("Папка с данными",R4.Saves);
        if(Directory.Exists(R4.Cache))Place("Кэш OX",R4.Cache);
        if(Directory.Exists(R4.Logs))Place("Журналы",R4.Logs);
        var drive=new DriveInfo(Path.GetPathRoot(R4.Cache)!);
        Row("Свободно на диске "+drive.Name,Text($"{drive.AvailableFreeSpace/1073741824d:F1} ГиБ",16,"#1F439A",true));
        Notice.Text=failure.Length>0?"Нажми «Подробности», чтобы узнать, что исправить.":"Кэш — временные файлы. Прохождение хранится отдельно.";
        if(failure.Length>0)Actions.Children.Add(Btn("Подробности",()=>Alert(failure)));
        var check=Btn("Проверить файлы",async ()=>await VerifyFiles(),true);
        check.IsEnabled=!checking&&!launching;Actions.Children.Add(check);
    }
    void LogPage()
    {
        NewPage("Журнал заездов","Последние сеансы  /  "+history.Count);
        for(int i=0;i<history.Count;i++){
            int idx=i;
            MenuItem(history[i].Start.ToLocalTime().ToString("dd.MM.yyyy   HH:mm"),"\uE823",()=>{session=idx;LogPage();},i==session);
        }
        if(history.Count>0){
            var record=history[session];
            Row("Сборка",Text(record.Build,16,"#1F439A",true));
            Row("Запуск",Text(record.Start.ToLocalTime().ToString("dd.MM.yyyy   HH:mm:ss")));
            Row("Продолжительность с паузами",Text(record.Elapsed));
            Row("Состояние",Text(record.Exit==null && session==0 && busy?"В игре":record.Status,15,record.Exit is 0?"#098674":"#566F90",true));
            Actions.Children.Add(Btn("Сохранить лог",()=>SaveReport(record),true));
            foreach(string name in new[]{"stderr.log","stdout.log","performance.csv","graphics.json","run.json"}){
                var file=new FileInfo(Path.Combine(record.Folder,name));
                if(file.Exists)Row(name switch {"stderr.log"=>"Сообщения и ошибки","stdout.log"=>"Загрузка игры","performance.csv"=>"Процессор и память","graphics.json"=>"Настройки на старте",_=>"Сведения о запуске"},Btn("Показать в папке  ↗",()=>R4.Browse(record.Folder,name)),file.Length>1048576?$"{file.Length/1048576d:F1} МиБ":$"{Math.Ceiling(file.Length/1024d)} КиБ");
            }
        } else Rows.Children.Add(Text("Сохранённых заездов пока нет."));
        Notice.Text="Лог пишется автоматически. «Сохранить лог» создаёт ZIP выбранного заезда без сохранений игры.";
        Actions.Children.Add(Btn("Обновить",()=>Go(3)));
        if(Directory.Exists(R4.Logs))Actions.Children.Add(Btn("Папка",()=>R4.Browse(R4.Logs)));
    }
    async Task VerifyUI()
    {
        var path=Path.Combine(R4.Root,"qa");
        Directory.CreateDirectory(path);
        string file=Path.Combine(path,"result.txt");
        void Require(bool ok,string msg){if(!ok)throw new InvalidOperationException(msg);}
        async Task Shot(string name)
        {
            await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
            UpdateLayout();
            var root=(FrameworkElement)Content;
            double m=1100/root.ActualWidth;
            var bmp=new RenderTargetBitmap(1100,680,m*96,m*96,PixelFormats.Pbgra32);
            bmp.Render(root);
            using var stream=File.Create(Path.Combine(path,name+".png"));
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));encoder.Save(stream);
        }
        try{
            Require(mode==2 && slot.Lite && slot.Console=="series-s" && R4.Slot.CardMiB=="6656","Стартовый профиль 8 ГБ");
            byte[] original=Profile.Read(R4.Config);
            await VerifyFiles();
            Require(verified,failure);
            Require(R4.Count>0 && profile!.Initial.Count==Field.All.Length,"Проверь поля профиля.");
            byte[] alternate=Profile.Read(new R4.Slot(true).PathName);
            Require(R4.Slot.Select(0,new R4.Adapter("A",8L<<30)).Lite &&
                !R4.Slot.Select(0,new R4.Adapter("B",16L<<30)).Lite &&
                !R4.Slot.Select(1,new R4.Adapter("A",8L<<30)).Lite &&
                R4.Slot.Select(2,new R4.Adapter("B",16L<<30)).Lite,"Автовыбор");
            async Task TestSwitch(int index)
            {
                SlotBox.SelectedIndex=index;
                for(int attempts=0;checking&&attempts<500;attempts++)await Task.Delay(100);
                Require(mode==index && SlotBox.SelectedIndex==index && !checking,"Переключение профиля");
            }
            await TestSwitch(2);
            Require(verified&&profile!.Values.Count==Field.All.Length&&slot.Lite,failure);
            Require(profile!.Encode().SequenceEqual(alternate),"Файл Series S");
            await Shot("series-s");
            Require(!SlotBox.IsDropDownOpen&&PlayButton.IsEnabled,"Доступность запуска");
            var sampleS=Path.Combine(path,"sample-s.toml");
            File.WriteAllBytes(sampleS,alternate);
            var lite=new Profile(sampleS);
            lite.Values["graphics.r4_sun_range"]=lite.Values["graphics.r4_sun_range"]=="1.25"?"1.15":"1.25";
            lite.Save(Path.Combine(path,"sample.lock"));
            var restored=new Profile(sampleS);restored.ImportLast();restored.Save(Path.Combine(path,"sample.lock"));
            Require(Profile.Read(sampleS).SequenceEqual(alternate),"Восстановление Series S");
            profile.Values["graphics.fg_backend"]="auto";
            profile.Values["graphics.fg_multiplier"]="3x";
            bool refused=false;
            try{CheckGenerator();}catch(InvalidOperationException){refused=true;}
            Require(refused,"Проверка DLSS ×3");
            profile.Undo();
            await TestSwitch(1);
            Require(verified&&!slot.Lite,failure);
            Require(!R4.Command(slot,path).Environment.ContainsKey("LARP_SHADER_REPLACE"),"Внешние шейдеры включены");
            Require(SupportPage=="https://pay.cloudtips.ru/p/7cb3f7b0","Ссылка CloudTips");
            Require(Profile.Read(new R4.Slot(true).PathName).SequenceEqual(alternate),"Запись Series S");
            Require(profile!.FileName==R4.Config && profile.Backup!=new Profile(new R4.Slot(true).PathName).Backup,"Общий файл");
            Require(profile!.Encode().SequenceEqual(original),"Потеря параметров");
            var cmdX=R4.Command(new(false),path);
            var cmdS=R4.Command(new(true),path);
            foreach (var feature in new[]{"LARP_R4_INDIRECT_MESH", "LARP_R4_COMPACT_YIELD", "LARP_R4_S29_MENU", "LARP_R4_S29_RETRY"})
                Require(cmdX.Environment[feature]=="1" && cmdS.Environment[feature]=="1", "Профили S29 / "+feature);
            foreach (var feature in new[]{"LARP_R4_TABLE_RESERVE","LARP_R4_S29_CONTACT","LARP_R4_S29_WAVE","LARP_R4_S29_TILES"})
                Require(cmdX.Environment[feature]=="1" && cmdS.Environment[feature]=="0", "Профили S29 / "+feature);
            Require(R4.NextPollMs("id=2,3 seen=10 assigned=4 active=10 failed=0")==30000 &&
                    R4.NextPollMs("id=2,3 seen=10 assigned=0 active=9 failed=1")==4200 &&
                    R4.NextPollMs("id=2,3 seen=3 assigned=0 active=3 failed=0")==4200, "Интервал проверки потоков");
            Require(!cmdX.Environment.ContainsKey("LARP_REFLEX_SLEEP") && !cmdS.Environment.ContainsKey("LARP_REFLEX_SLEEP"),"Ожидание Reflex");
            Require(cmdX.Environment["LARP_LOCAL_SHADOW_ISOLATION"]=="observe" && !cmdS.Environment.ContainsKey("LARP_LOCAL_SHADOW_ISOLATION"),"Профили S29 / LARP_LOCAL_SHADOW_ISOLATION");
            Require(cmdX.Environment["LARP_R4_EARLY_MODELS"]=="1" && !cmdS.Environment.ContainsKey("LARP_R4_EARLY_MODELS"),"Профили S29 / LARP_R4_EARLY_MODELS");
            Require(cmdX.Environment["LARP_R4_CONTINUITY"]=="1" && !cmdS.Environment.ContainsKey("LARP_R4_CONTINUITY"),"Профили S29 / LARP_R4_CONTINUITY");
            Require(cmdX.Environment["LARP_R4_RAY_SPAN"]=="1" && !cmdS.Environment.ContainsKey("LARP_R4_RAY_SPAN"),"Профили S29 / LARP_R4_RAY_SPAN");
            Require(cmdX.Environment["LARP_R4_SHADE_PRECISION"]=="1" && !cmdS.Environment.ContainsKey("LARP_R4_SHADE_PRECISION"),"Профили S29 / LARP_R4_SHADE_PRECISION");
            Require(cmdX.Environment["LARP_SUBMIT_SPARE_PREFILL"]=="1" && !cmdS.Environment.ContainsKey("LARP_SUBMIT_SPARE_PREFILL"),"Профили S29 / LARP_SUBMIT_SPARE_PREFILL");
            Require(cmdX.Environment["LARP_ASYNC_METER"]=="1" && !cmdS.Environment.ContainsKey("LARP_ASYNC_METER"),"Профили S29 / LARP_ASYNC_METER");
            Require(cmdX.Environment["LARP_R4_EDGE_RAYS"]=="1" && !cmdS.Environment.ContainsKey("LARP_R4_EDGE_RAYS"),"Профили S29 / LARP_R4_EDGE_RAYS");
            Require(cmdX.Environment["LARP_R4_KEPT"]=="1" && !cmdS.Environment.ContainsKey("LARP_R4_KEPT"),"Профили S29 / LARP_R4_KEPT");
            Require(cmdX.Environment["LARP_R4_SHADE_PLANE"]=="1" && !cmdS.Environment.ContainsKey("LARP_R4_SHADE_PLANE"),"Профили S29 / LARP_R4_SHADE_PLANE");
            Require(cmdX.Environment["LARP_R4_SOFT_LOD"]=="1" && !cmdS.Environment.ContainsKey("LARP_R4_SOFT_LOD"),"Профили S29 / LARP_R4_SOFT_LOD");
            Require(cmdX.Environment["LARP_R4_SPARE"]=="1" && !cmdS.Environment.ContainsKey("LARP_R4_SPARE"),"Профили S29 / LARP_R4_SPARE");
            Require(cmdX.Environment["LARP_REAP_ASSIST"]=="1" && !cmdS.Environment.ContainsKey("LARP_REAP_ASSIST"),"Профили S29 / LARP_REAP_ASSIST");
            Require(cmdX.Environment["LARP_RR_RAW"]=="1" && !cmdS.Environment.ContainsKey("LARP_RR_RAW"),"Профили S29 / LARP_RR_RAW");
            Require(cmdX.Environment["LARP_RR_RAW_EVEN"]=="1" && !cmdS.Environment.ContainsKey("LARP_RR_RAW_EVEN"),"Профили S29 / LARP_RR_RAW_EVEN");
            Require(cmdX.Environment["LARP_RR_RAW_LIGHT"]=="1" && !cmdS.Environment.ContainsKey("LARP_RR_RAW_LIGHT"),"Профили S29 / LARP_RR_RAW_LIGHT");
            Require(cmdX.Environment["LARP_STREAM_SPEED_RULE"]=="soft" && !cmdS.Environment.ContainsKey("LARP_STREAM_SPEED_RULE"),"Профили S29 / LARP_STREAM_SPEED_RULE");
            Require(!cmdX.ArgumentList.Contains("--card-budget")&&cmdX.ArgumentList[4]=="series-x"&&cmdS.ArgumentList[4]=="series-s"
                 && cmdS.ArgumentList[8]=="6656"&&cmdS.Environment["LARP_ALIAS_SHARE"]=="0"
                 &&cmdS.Environment["LARP_DATA_DIR"]==R4.Saves&&cmdS.Environment["LARP_CACHE_DIR"]==R4.Cache
                 &&cmdX.ArgumentList[1]==Path.Combine(R4.Game,R4.GameName)
                 && !cmdS.Environment.ContainsKey("LARP_INPUT_SCRIPT"),"Параметры запуска");
            for(int i=0;i<2;i++){BackgroundAt(i,false);await Shot("home"+i);}
            Go(1);
            Require(Field.All.All(f=>!string.IsNullOrWhiteSpace(f.Hint)),"Нет подсказки");
            for(int i=0;i<Field.Groups.Length;i++){
                group=i; SettingsPage();await Shot("options"+i);
                Require(PanelScroll.ExtentHeight<=PanelScroll.ViewportHeight+1,"Выход за край "+i);
            }
            GearButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(group==1 && page==1,"Настройки графики");
            var boxes=Rows.Children.OfType<Border>().Select(b=>((DockPanel)b.Child).Children[0]).OfType<ComboBox>();
            var picker=boxes.First(c=>(string)c.Tag=="graphics.sharpen_mode");
            picker.SelectedIndex=1-picker.SelectedIndex;
            Require(profile.Dirty&&save!.IsEnabled,"Выбор значения");
            undo!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(!profile!.Dirty && !save!.IsEnabled,"Отмена изменений");
            var item=Field.All.First(f=>f.Key=="raw_block.vehicle_hd_count");
            var sample=Path.Combine(path,"sample.toml");var guard=Path.Combine(path,"sample.lock");
            File.WriteAllBytes(sample,original);
            var p=new Profile(sample);
            foreach(var field in Field.All) {
                foreach(var choice in field.Values){
                    p.Values[field.Key]=choice;
                    if(field.Key=="graphics.upscaler" && choice!="dlss")p.Values["graphics.ray_reconstruction"]="false";
                    if(field.Key=="graphics.fg_multiplier")p.Values["graphics.fg_backend"]="auto";
                    if(field.Key=="graphics.fg_backend" && choice=="fsr")p.Values["graphics.fg_multiplier"]="2x";
                    if(field.Key=="graphics.ray_reconstruction" && choice=="true")p.Values["graphics.upscaler"]="dlss";
                    Require(new Profile(sample,p.Encode()).Values[field.Key]==choice,field.Key);
                    p.Undo();
                }
            }
            p.Values[item.Key]=item.Values.First(v=>v!=p.Initial[item.Key]);
            using(var locked=new FileStream(guard,FileMode.OpenOrCreate,FileAccess.Write,FileShare.None)){
                try{p.Save(guard);throw new InvalidOperationException("Игнорируется блокировка");}catch(IOException){}
            }
            p.Save(guard);
            Require(Profile.Read(p.Backup).SequenceEqual(original),"Проверка резервной копии");
            var second=new Profile(sample);second.ImportLast();second.Save(guard);
            Require(Profile.Read(sample).SequenceEqual(original),"Откат");
            File.AppendAllText(sample,"\r\n# changed outside");
            try{p.Save(guard);throw new InvalidOperationException("Запись поверх внешних правок");}catch(IOException){}
            busy=true;State();Require(!SlotBox.IsEnabled&&!Rows.IsEnabled&&!PlayButton.IsEnabled,"Блокировка игры");
            busy=false;Go(2);await Shot("system");Go(3);await Shot("journal");
            Require(Topics.Length==13&&Field.All.All(f=>!string.IsNullOrWhiteSpace(f.Hint)),"Все пункты инструкции");
            for(int step=0;step<Topics.Length;step++){
                ShowGuide(step);
                await Shot("guide-"+(step+1).ToString("00"));
                Require(GuideVisible && GuideMenu.Children.Count==Topics.Length && GuideBody.Children.Count>2,"Шаг "+step);
                Require(GuideTab.TranslatePoint(new Point(GuideTab.ActualWidth,0),SlotBox).X<0,"Шапка инструкции");
                Require(GuideScroll.ScrollableWidth==0 && GuideScroll.VerticalOffset==0,"Прокрутка инструкции");
                if(step>=6&&step<=10){
                    int index=step-6;
                    Require(GuideBody.Children.Count==2+2*Field.All.Count(f=>f.Group==Field.Groups[index]),"Пояснения раздела");
                    ((Button)GuideBody.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Require(!GuideVisible&&returnToGuide&&page==1&&group==index,"Переход к параметрам");
                    GuideTab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Require(GuideVisible&&guideStep==step,"Возврат к инструкции");
                }
            }
            GuideNext.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(!GuideVisible&&page==0&&!returnToGuide,"Завершение инструкции");
            Require(Profile.Read(R4.Config).SequenceEqual(original),"Основной профиль изменился");
            File.WriteAllText(file,$"OK files={R4.Count} fields={Field.All.Length} choices={Field.All.Sum(f=>f.Values.Length)} sessions={history.Count} profile=unchanged guide=13 first=series-s 4060=verified auto=verified");
            Application.Current.Shutdown(0);
        } catch(Exception ex){ File.WriteAllText(file,ex.ToString());Application.Current.Shutdown(1); }
    }
}
