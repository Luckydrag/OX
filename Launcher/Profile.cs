using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace OX;

internal record Field(string Group, string Key, string Label, string Tokens)
{
    public string[] Values => Tokens.Split(' ');
    public static readonly string[] Groups = ["Экран", "Графика", "Дальность", "Освещение", "Детали мира"];
    const string Flag = "true false", Level = "low medium high ultra", Inherit = "default "+Level;

    public static readonly Field[] All = [
        new(Groups[0],"display.resolution","Разрешение","match_monitor 1280x720 1664x936 1920x1080 1920x1200 2560x1080 2560x1440 2560x1600 3440x1440 3840x1600 3840x2160 5120x1440 5120x2160"),
        new(Groups[0],"display.window_mode","Режим экрана","borderless fullscreen windowed"),
        new(Groups[0],"display.hdr","Яркие цвета и свет (HDR)",Flag),
        new(Groups[0],"display.vsync","Синхронизация с монитором",Flag),
        new(Groups[0],"ui.perf_overlay","Статистика в углу","off mini medium"),
        new(Groups[0],"graphics.motion_blur","Размытие при движении",Flag),
        new(Groups[1],"graphics.upscaler","Улучшение чёткости","dlss fsr xess off"),
        new(Groups[1],"graphics.upscaler_mode","Качество масштабирования","native ultra-quality quality balanced perf ultra-perf"),
        new(Groups[1],"graphics.dlss_preset","Вариант сглаживания DLSS","default j k l m"),
        new(Groups[1],"graphics.fg_backend","Генерация кадров","auto dlss_streamline dlss_ngx fsr xess mvfg off"),
        new(Groups[1],"graphics.fg_multiplier","Во сколько раз больше кадров","off 2x 3x 4x 5x 6x"),
        new(Groups[1],"graphics.sharpen_mode","Резкость картинки","nis cas"),
        new(Groups[1],"graphics.latency_mode","Отклик управления","off reflex reflex_boost"),
        new(Groups[2],"graphics.r4_tree_extra_m","Дальность деревьев","0 100 110 120 130 140 150"),
        new(Groups[2],"graphics.r4_sun_range","Дальность солнечных теней","1.00 1.05 1.10 1.15 1.20 1.25 1.30 1.35 1.40 1.45 1.50"),
        new(Groups[2],"raw_block.vehicle_hd_count","Число детальных машин","0 1 2 3 4 6 8"),
        new(Groups[2],"raw_block.vehicle_lod_bias","Смена деталей машин","-1 -0.5 0 0.5 1"),
        new(Groups[2],"raw_block.small_cull_threshold","Когда скрывать мелкие детали","0 0.5 1 2 4"),
        new(Groups[2],"raw_block.max_tex_upgrades_per_frame","Обновления текстур за кадр","1 2 5 10 20 40"),
        new(Groups[3],"graphics.ray_reconstruction","Очистка отражений и теней",Flag),
        new(Groups[3],"graphics.rr_mode","Качество очистки","default native quality balanced perf ultra-perf"),
        new(Groups[3],"graphics.directional_shadow_quality","Тени от солнца",Inherit),
        new(Groups[3],"graphics.local_shadow_quality","Тени от фонарей",Inherit),
        new(Groups[3],"graphics.soft_shadows","Мягкие края теней",Inherit),
        new(Groups[3],"raw_block.lighting_quality","Освещение мира",Level),
        new(Groups[3],"raw_block.shadow_long_shadows","Длинные тени",Flag),
        new(Groups[4],"raw_block.texture_quality","Чёткость текстур",Level),
        new(Groups[4],"raw_block.texture_streaming_quality","Подгрузка текстур",Level),
        new(Groups[4],"raw_block.ped_max_texture_quality","Лица и одежда",Level),
        new(Groups[4],"raw_block.ped_prop_max_texture_quality","Аксессуары персонажей",Level),
        new(Groups[4],"raw_block.vehicle_max_texture_quality","Текстуры машин",Level),
        new(Groups[4],"graphics.tree_tessellation","Объёмные деревья",Flag),
        new(Groups[4],"graphics.water_quality","Вода и волны",Inherit),
    ];
    public string Hint=>Key switch {
        "display.resolution"=>"Размер картинки. Больше пикселей — чётче, но тяжелее.",
        "display.window_mode"=>"Без рамки удобно переключаться между окнами.",
        "display.hdr"=>"Для экрана с HDR. Сначала включи HDR в Windows.",
        "display.vsync"=>"Убирает разрывы кадра. Может добавить задержку.",
        "ui.perf_overlay"=>"Показывает частоту кадров и расход памяти. Клавиша F9.",
        "graphics.motion_blur"=>"Смягчает движение камеры. Выкл. — детали виднее.",
        "graphics.upscaler"=>"Собирает чёткий кадр из меньшего. Для RTX начни с DLSS.",
        "graphics.upscaler_mode"=>"«Качество» для деталей, «Баланс» для плавности.",
        "graphics.dlss_preset"=>"Влияет на тонкие линии и мерцание. Начни с «Как в игре».",
        "graphics.fg_backend"=>"Добавляет промежуточные кадры. Начни с «Авто».",
        "graphics.fg_multiplier"=>"Для RTX 4060 выбери ×2 — один дополнительный кадр.",
        "graphics.sharpen_mode"=>"Два способа подчеркнуть контуры. CAS — альтернатива NIS.",
        "graphics.latency_mode"=>"Reflex ускоряет отклик. Boost может повысить нагрев.",
        "graphics.r4_tree_extra_m"=>"Сколько метров добавить для ранней загрузки крон.",
        "graphics.r4_sun_range"=>"×1,15 — тени видны на 15 % дальше базовой настройки.",
        "raw_block.vehicle_hd_count"=>"Больше машин с мелкими деталями требует больше памяти.",
        "raw_block.vehicle_lod_bias"=>"Меняет момент упрощения модели. 0 — обычный переход.",
        "raw_block.small_cull_threshold"=>"Меньше порог — дольше видны небольшие предметы.",
        "raw_block.max_tex_upgrades_per_frame"=>"Больше — быстрее растёт чёткость, возможны рывки.",
        "graphics.ray_reconstruction"=>"DLSS убирает шум в отражениях и тенях при трассировке.",
        "graphics.rr_mode"=>"Для отражений и теней. Начни с режима «Баланс».",
        "graphics.directional_shadow_quality"=>"Чёткость теней от солнца на земле и зданиях.",
        "graphics.local_shadow_quality"=>"Детали теней в свете фар, ламп и фонарей.",
        "graphics.soft_shadows"=>"Сглаживает края теней. Выше — больше нагрузка.",
        "raw_block.lighting_quality"=>"Качество света на зданиях, машинах и предметах.",
        "raw_block.shadow_long_shadows"=>"Особенно заметны на рассвете и перед закатом.",
        "raw_block.texture_quality"=>"Чёткость поверхностей. Выше — больше видеопамяти.",
        "raw_block.texture_streaming_quality"=>"Как подробно загружаются поверхности во время езды.",
        "raw_block.ped_max_texture_quality"=>"Чёткость кожи и одежды крупным планом.",
        "raw_block.ped_prop_max_texture_quality"=>"Чёткость аксессуаров и предметов в руках людей.",
        "raw_block.vehicle_max_texture_quality"=>"Влияет на кузов, надписи и детали машин.",
        "graphics.tree_tessellation"=>"Добавляет объём стволам и ветвям. Нагружает видеокарту.",
        "graphics.water_quality"=>"Детали поверхности воды. Выше — тяжелее у берега.",
        _=>""
    };
    public string Format(string token)
    {
        if (Key=="graphics.r4_sun_range") return "×"+token.Replace('.',',');
        if (Key=="graphics.r4_tree_extra_m") return (token=="0"?"":"+")+token+" м";
        if (Key=="ui.perf_overlay" && token=="medium") return "Расширенный";
        if (Key=="graphics.fg_multiplier" && token.EndsWith('x')) return "×"+token.TrimEnd('x');
        if (Key=="display.resolution" && token.Contains('x')) return token.Replace("x"," × ");
        return token switch {
            "true"=>"Вкл.", "false" or "off"=>"Выкл.", "auto"=>"Авто", "default"=>"Как в игре",
            "match_monitor"=>"Как у монитора", "borderless"=>"Без рамки","fullscreen"=>"Во весь экран",
            "windowed"=>"В окне", "mini"=>"Компактный", "native"=>"Исходное",
            "ultra-quality"=>"Ультракачество", "quality"=>"Качество", "balanced"=>"Баланс",
            "perf"=>"Производительность","ultra-perf"=>"Максимум FPS",
            "reflex"=>"Reflex", "reflex_boost"=>"Reflex + Boost", "dlss_streamline"=>"DLSS Streamline",
            "dlss_ngx"=>"DLSS NGX", "xess"=>"XeSS","low"=>"Низкое","medium"=>"Среднее","high"=>"Высокое",
            "ultra"=>"Ультра", _=>token.ToUpperInvariant()
        };
    }
}

// Read only scalar keys managed by OX. Keep all other bytes, section order and comments.
internal sealed class Profile
{
    internal string FileName { get; }
    internal string Backup => FileName+".ox.bak";
    readonly byte[] snapshot;
    readonly string source;
    readonly Dictionary<string,(int Start,int Length,bool Quoted)> locations = new();
    public Dictionary<string,string> Initial {get;} = new();
    public Dictionary<string,string> Values {get;} = new();
    public bool Dirty => Values.Any(k=>k.Value!=Initial[k.Key]);
    static readonly UTF8Encoding Utf8 = new(false,true);

    public static byte[] Read(string file)
    {
        var info = new FileInfo(file);
        if (!info.Exists || info.LinkTarget!=null || info.Length>1024*1024)
            throw new IOException("Проверь файл настроек R4.");
        return File.ReadAllBytes(file);
    }
    public Profile(string path, byte[]? data=null)
    {
        FileName=path;
        snapshot=data??Read(path);
        source=Utf8.GetString(snapshot);
        var allowed=Field.All.Select(f=>f.Key).ToHashSet();
        var section="";
        foreach(Match row in Regex.Matches(source,@"(?m)^[^\r\n]+"))
        {
            var header=Regex.Match(row.Value,@"^\uFEFF?\s*\[([\w.]+)\]\s*(?:#.*)?$");
            if(header.Success){ section=header.Groups[1].Value; continue; }
            var m=Regex.Match(row.Value,"^\\s*([\\w-]+)\\s*=\\s*(\"[^\"\\r\\n]*\"|false|true)\\s*(?:#.*)?$");
            if(!m.Success)continue;
            var key=section+"."+m.Groups[1].Value;
            if(!allowed.Contains(key))continue;
            var g=m.Groups[2];
            if(!locations.TryAdd(key,(row.Index+g.Index,g.Length,g.Value.StartsWith('"'))))
                throw new InvalidDataException("Параметр встречается дважды: "+key);
            Values[key]=Initial[key]=g.Value.Trim('"');
        }
        if(!Values.ContainsKey("display.resolution") || !Values.ContainsKey("graphics.upscaler"))
            throw new InvalidDataException("Профиль R4 не распознан.");
    }
    public string Label(string key) => Values.TryGetValue(key,out var v)?Field.All.First(f=>f.Key==key).Format(v):"—";
    public void Undo() { foreach(var pair in Initial) Values[pair.Key]=pair.Value; }
    public void ImportLast()
    {
        var previous=new Profile(Backup);
        foreach (var f in Field.All)
            if(Values.ContainsKey(f.Key) && previous.Values.TryGetValue(f.Key,out var value) && f.Values.Contains(value))
                Values[f.Key]=value;
    }
    public void Validate()
    {
        string V(string name)=>Values.GetValueOrDefault("graphics."+name,"");
        bool changed(params string[] keys)=>keys.Any(k=>V(k)!=Initial.GetValueOrDefault("graphics."+k,""));
        if(changed("ray_reconstruction","upscaler") && V("ray_reconstruction")=="true" && V("upscaler")!="dlss")
            throw new InvalidOperationException("Для реконструкции лучей выбери DLSS или выключи реконструкцию в разделе «Освещение».");
        if(changed("fg_backend","fg_multiplier") && V("fg_backend")=="fsr" && V("fg_multiplier") is not ("2x" or "off"))
            throw new InvalidOperationException("В этой сборке для FSR выбери множитель ×2.");
    }
    public byte[] Encode()
    {
        Validate();
        var text=new StringBuilder(source);
        foreach(var f in Field.All.Where(f=>Values.ContainsKey(f.Key)).OrderByDescending(f=>locations[f.Key].Start))
        {
            var value=Values[f.Key];
            if(Initial[f.Key]==value)continue;
            var field=locations[f.Key];
            if(!f.Values.Contains(value) || field.Quoted==(value=="true"||value=="false"))
                throw new InvalidDataException("Неверное значение: "+f.Label);
            text.Remove(field.Start,field.Length).Insert(field.Start,field.Quoted?"\""+value+"\"":value);
        }
        return Utf8.GetBytes(text.ToString());
    }
    public void Save(string lockFile)
    {
        if(!Dirty)return;
        var output=Encode();
        using var guard=new FileStream(lockFile,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        if(!Read(FileName).SequenceEqual(snapshot))throw new IOException("Профиль изменён извне. Обнови настройки, чтобы сохранить правки из F10.");
        if(new FileInfo(Backup).LinkTarget!=null)throw new IOException("Резервная копия является ссылкой.");
        var temp=FileName+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                file.Write(output); file.Flush(true);
            }
            var check=new Profile(temp);
            if(!Values.All(pair=>check.Values[pair.Key]==pair.Value))throw new IOException("Не удалось проверить сохранение.");
            File.Replace(temp,FileName,Backup);
        }
        finally { if(File.Exists(temp))File.Delete(temp); }
    }
}
