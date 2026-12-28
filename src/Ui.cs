using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using System.Reflection;
using System.IO;
using Shape=System.Windows.Shapes;
using Align=System.Windows.HorizontalAlignment;
internal static class U{
    public const string Blue="#3165EF",Ink="#1A2A46",Slate="#54637B",Faint="#75849C",Line="#E2E7F0",Pale="#EBF2FF",White="#FFFFFF",Bg="#F6F8FC",Clear="#00FFFFFF",Red="#CE4B56";
    public static readonly FontFamily Font=new FontFamily("Segoe UI, Microsoft YaHei UI, Microsoft YaHei");
    public static Brush B(string color){var x=(SolidColorBrush)new BrushConverter().ConvertFrom(color);x.Freeze();return x;}
    static ControlTemplate btnTemplate=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
    <Grid>
     <Border x:Name='base' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='9'/>
     <Border x:Name='hover' Background='#0E3567F5' CornerRadius='9' Opacity='0'/>
     <ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/>
    </Grid>
    <ControlTemplate.Triggers>
      <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='hover' Property='Opacity' Value='1'/></Trigger>
      <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='base' Property='BorderBrush' Value='#5786FA'/><Setter TargetName='base' Property='BorderThickness' Value='1'/></Trigger>
      <Trigger Property='IsPressed' Value='True'><Setter TargetName='hover' Property='Background' Value='#237499F5'/></Trigger>
      <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.45'/></Trigger>
    </ControlTemplate.Triggers></ControlTemplate>");
    static Dictionary<string,string> paths=new Dictionary<string,string>{
     {"compact","M4 3H20Q22 3 22 5V12Q22 15 19 17L14 20Q12 21.5 10 20L5 17Q2 15 2 12V5Q2 3 4 3ZM8 10L12 14L16 10"},
     {"help","M22 12A10 10 0 1 1 2 12A10 10 0 1 1 22 12M9 9C9 5 15 5 15 9C15 11 12 11 12 13.5M12 17v.15"},
     {"power","M12 2V12M6 5Q2 8 3 14A9.3 9.3 0 0 0 21 14Q22 8 18 5"},
     {"layers","M2 7L12 2L22 7L12 12ZM2 12L12 17L22 12M2 17L12 22L22 17"},
     {"image","M5 3H19Q21 3 21 5V19Q21 21 19 21H5Q3 21 3 19V5Q3 3 5 3ZM4 18L10 12L14 16L17 13L21 17M17 8A1.6 1.6 0 1 1 13.8 8A1.6 1.6 0 1 1 17 8"},
     {"select","M8 3H4Q3 3 3 4V8M16 3H20Q21 3 21 4V8M3 16V20Q3 21 4 21H8M16 21H20Q21 21 21 20V16M7.5 12L11 15.5L16.5 9"},
     {"tray","M5 5H19L22 13V19Q22 20 21 20H3Q2 20 2 19V13ZM2 13H8L10 16H14L16 13H22"},
     {"fade","M21 12A9 9 0 1 1 3 12A9 9 0 1 1 21 12M12 3V21M15 6V18M18 9V15"},
     {"reset","M4 5V11H10M4 11A8.5 8.5 0 1 1 6 18"},
     {"save","M12 3V15M7 10L12 15L17 10M4 16V20H20V16"},
     {"cut","M9 7A3.2 3.2 0 1 1 2.6 7A3.2 3.2 0 1 1 9 7M9 17A3.2 3.2 0 1 1 2.6 17A3.2 3.2 0 1 1 9 17M8 9L20 21M8 15L20 3"},
     {"undo","M8 4L3 9L8 14M4 9H15A5.5 5.5 0 0 1 15 20H9"},
     {"redo","M16 4L21 9L16 14M20 9H9A5.5 5.5 0 0 0 9 20H15"},
     {"pin","M9 3H15M10 3V10L6 14V16H18V14L14 10V3M12 16V22"},
     {"min","M5 12H19"},{"x","M6 6L18 18M18 6L6 18"},
     {"dots","M5 12h.6M12 12h.6M19 12h.6"},
     {"copy","M9 8H19Q21 8 21 10V19Q21 21 19 21H10Q8 21 8 19V10Q8 8 9 8Z M5 16Q3 16 3 14V5Q3 3 5 3H14Q16 3 16 5"},
     {"text","M4 6V4H20V6M12 4V20M8 20H16"},
     {"screen","M4 9V5Q4 4 5 4H9M15 4H19Q20 4 20 5V9M20 15V19Q20 20 19 20H15M9 20H5Q4 20 4 19V15M8 9H16V15H8Z"},
     {"paste","M9 5H6Q4 5 4 7V19Q4 21 6 21H18Q20 21 20 19V7Q20 5 18 5H15M9 3H15V7H9Z M9 12H15M9 16H13"},
     {"note","M12 4H5Q3 4 3 6V19Q3 21 5 21H18Q20 21 20 19V12M10 14L11 10L19 2L22 5L14 13Z"},
     {"folder","M3 8V6Q3 4 5 4H10L12 7H19Q21 7 21 9V18Q21 20 19 20H5Q3 20 3 18V8Z M3 10H21"},
     {"search","M17 10A7 7 0 1 1 3 10A7 7 0 1 1 17 10M15 15L21 21"},
     {"star","M12 2.5L15.1 8.6L22 9.6L17 14.4L18.2 21.2L12 18L5.8 21.2L7 14.4L2 9.6L8.9 8.6Z"},
     {"file","M6 3H14L19 8V21H5V3Z M14 3V8H19M9 12H15M9 16H13"},
     {"link","M9 14L15 8M14 4L15 3A4.8 4.8 0 0 1 22 10L18 14A5 5 0 0 1 11 14 M10 20L9 21A5 5 0 0 1 2 14L6 10A5 5 0 0 1 13 10"},
     {"check","M4 12L9 17L20 6"},
     {"ocr","M3 8V3H8M16 3H21V8M21 16V21H16M8 21H3V16 M8 8H16M12 8V16M10 16H14"},
     {"add","M4 12H20M12 4V20"},
     {"trash","M3 6H21M9 6V3H15V6M6 6L7 21H17L18 6M10 10V17M14 10V17"},
     {"filter","M3 6H21M6 12H18M10 18H14"},{"more","M9 6L15 12L9 18"},
     {"lock","M6 10H18Q20 10 20 12V19Q20 21 18 21H6Q4 21 4 19V12Q4 10 6 10Z M8 10V7A4 4 0 1 1 16 7V10M12 14V17"},
     {"keys","M4 5H20Q22 5 22 7V17Q22 19 20 19H4Q2 19 2 17V7Q2 5 4 5Z M6 9H6.2M10 9H10.2M14 9H14.2M18 9H18.2 M6 12H6.2M10 12H10.2M14 12H14.2M18 12H18.2 M8 15H16"},
     {"eye","M2 12Q12 -3 22 12Q12 27 2 12 M15 12A3 3 0 1 1 9 12A3 3 0 1 1 15 12"}
    };
    public static Geometry IconData(string name){var g=Geometry.Parse(paths[name]);g.Freeze();return g;}
    public static Style ScrollStyle(){
        return (Style)XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>
          <Setter Property='Width' Value='9'/><Setter Property='MinWidth' Value='0'/>
          <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
           <Grid Background='Transparent'>
             <Track x:Name='PART_Track' Orientation='Vertical' IsDirectionReversed='True'>
               <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>
               <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border Margin='4,2,0,2' CornerRadius='3' Background='#C1CCDC'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
               <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>
             </Track>
           </Grid>
          </ControlTemplate></Setter.Value></Setter>
        </Style>");
    }
    public static FrameworkElement Icon(string id,string fg=Slate,double size=17,bool fill=false){
        var g=new Grid{Width=24,Height=24};
        var path=new Shape.Path {Data=Geometry.Parse(paths[id]),Stroke=B(fg),StrokeThickness=id=="dots"?3:1.9,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
        if(fill)path.Fill=B(fg);
        g.Children.Add(path);return new Viewbox{Width=size,Height=size,Child=g,VerticalAlignment=VerticalAlignment.Center};
    }
    public static BitmapSource Art(string name){
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name)){
            var p=new BitmapImage();p.BeginInit();p.StreamSource=stream;p.CacheOption=BitmapCacheOption.OnLoad;p.EndInit();p.Freeze();return p;
        }
    }
    public static Image Img(BitmapSource src,double w,double h){
        var c=new Image{Source=src,Width=w,Height=h,Stretch=Stretch.Uniform};RenderOptions.SetBitmapScalingMode(c,BitmapScalingMode.HighQuality);return c;
    }
    public static TextBlock T(string text,double size=14,string color=Ink,bool bold=false){
        return new TextBlock{Text=text,FontFamily=Font,FontSize=size,Foreground=B(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    }
    public static T Margin<T>(T a,double l,double t=0,double r=0,double b=0)where T:FrameworkElement{a.Margin=new Thickness(l,t,r,b);return a;}
    public static Border Box(UIElement c,string bg,double radius=10,string stroke=Clear,double pad=0){
        return new Border{Child=c,Background=B(bg),CornerRadius=new CornerRadius(radius),BorderBrush=B(stroke),BorderThickness=new Thickness(stroke==Clear?0:1),Padding=new Thickness(pad)};
    }
    public static StackPanel H(params UIElement[] a){var p=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};foreach(var c in a)if(c!=null)p.Children.Add(c);return p;}
    public static StackPanel V(params UIElement[] a){var p=new StackPanel{Orientation=Orientation.Vertical};foreach(var c in a)if(c!=null)p.Children.Add(c);return p;}
    public static DockPanel Dock(UIElement left,UIElement right,UIElement center){
        var p=new DockPanel();if(left!=null){DockPanel.SetDock(left,System.Windows.Controls.Dock.Left);p.Children.Add(left);}
        if(right!=null){DockPanel.SetDock(right,System.Windows.Controls.Dock.Right);p.Children.Add(right);}
        p.Children.Add(center??new Grid());return p;
    }
    public static Button Btn(UIElement child,string hint,Action cb,string bg=Clear,double h=32){
        var b=new Button{Content=child,Template=btnTemplate,Background=B(bg),BorderThickness=new Thickness(0),Padding=new Thickness(8,0,8,0),Cursor=Cursors.Hand,Height=h,HorizontalContentAlignment=Align.Center};
        if(!String.IsNullOrEmpty(hint)){b.ToolTip=hint;System.Windows.Automation.AutomationProperties.SetName(b,hint);}
        b.Click+=(s,e)=>{e.Handled=true;cb();};return b;
    }
    public static Button IB(string id,string hint,Action cb,string color=Slate,double size=17,bool fill=false){
        var b=Btn(Icon(id,color,size,fill),hint,cb);b.Width=31;b.Padding=new Thickness(0);return b;
    }
    public static Button Label(string icon,string text,string tip,Action clicked,string color=Blue,string bg=White,string fg=Ink,double h=38){
        var b=Btn(H(Icon(icon,color,17),Margin(T(text,13,fg,true),6)),tip,clicked,bg,h);return b;
    }
    public static void Outline(Button x){x.BorderBrush=B(Line);x.BorderThickness=new Thickness(1);}
    public static void Decorate(Window w){
        w.FontFamily=Font;w.UseLayoutRounding=true;w.SnapsToDevicePixels=true;
        TextOptions.SetTextFormattingMode(w,TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(w,TextRenderingMode.ClearType);
        w.Background=B(Bg);w.Icon=Art("logo.png");
    }
}
