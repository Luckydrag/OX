using System.Diagnostics;
using System.Windows;
using System.Windows.Media;

namespace OX;

public partial class MainWindow
{
    // An empty address hides the control. This build never requests payment information.
    static readonly string SupportPage = "https://pay.cloudtips.ru/p/7cb3f7b0";
    void SupportRow()
    {
        if (!Uri.TryCreate(SupportPage,UriKind.Absolute,out var link)
            || link.Scheme != "https" || !link.IsDefaultPort || link.UserInfo.Length!=0
            || !(link.Host is "cloudtips.ru" or "pay.cloudtips.ru")
            || link.AbsolutePath.Length<2) return;
        var support=Btn("Поддержать OX ↗",()=>{
            try { Process.Start(new ProcessStartInfo(link.AbsoluteUri){UseShellExecute=true}); }
            catch(Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
            { Alert("Не удалось открыть браузер."); }
        });
        Row("Поддержка проекта",support,"Добровольный перевод автору через CloudTips. Все функции бесплатны.");
    }

    static DrawingImage CoastIllustration(bool night)
    {
        var scene = new DrawingGroup();
        using (var ctx = scene.Open())
        {
            LinearGradientBrush Fade(string from,string to) =>
                new((Color)ColorConverter.ConvertFromString(from),(Color)ColorConverter.ConvertFromString(to),90);
            void Fill(string shade,string path) => ctx.DrawGeometry(Ink(shade),null,Geometry.Parse(path));
            ctx.DrawRectangle(night ? Fade("#152253","#D671A6") : Fade("#326DC8","#F9B8BD"),null,new Rect(0,0,1100,336));
            ctx.DrawEllipse(night ? Ink("#DBF8FF") : Fade("#FFF5BB","#FF887B"),null,new Point(735,210),94,94);
            for (int j=0;j<7;j++)
                ctx.DrawRectangle(Ink(night?"#AAC26AA0":"#AAE4A5BD"),null,new Rect(638,216+j*12,194,1+j));
            Fill(night?"#303173":"#8568A6","M0,314 L220,235 430,287 570,270 728,320 894,277 1100,264 V345 H0Z");
            Fill("#26366C","M0,330 L492,312 598,332 790,330 870,305 942,310 1100,269 V350 H0Z");
            ctx.DrawRectangle(night ? Fade("#725394","#141C54") : Fade("#91CFE1","#224996"),null,new Rect(0,336,1100,162));
            for(int j=0;j<22;j++)
            {
                double d=18+j*2+(j*17)%47;
                ctx.DrawRoundedRectangle(Ink(night?"#55D7D5FF":"#80FFF2CA"),null,
                    new Rect(710+(j*31)%51-d*.5,338+j*7,d,1+j%3),2,2);
            }
            ctx.PushTransform(new TranslateTransform(-100,0));
            Fill("#182853","M1100,356 Q1040,372 985,386 L930,403 1042,407 1200,427 1200,355Z");
            Fill("#14214D","M1100,386 L1034,367 Q1030,245 987,183 Q1024,215 1055,361Z");
            Fill("#14214D","M988,185 Q912,99 855,203 Q925,166 988,185 Q917,182 902,273 Q947,208 988,185 Q1028,94 1099,159 Q1043,142 988,185 Q1072,152 1098,244 Q1032,191 988,185 Q935,98 977,72 Q989,110 988,185Z");
            ctx.Pop();
        }
        var result=new DrawingImage(scene);
        result.Freeze();
        return result;
    }
}
