using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Shell;
using System.Windows.Threading;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Align=System.Windows.HorizontalAlignment;
using Media=System.Windows.Media;
internal sealed partial class Pocket : Window {
    readonly Shelf shelf=new Shelf();
    readonly HashSet<string> checkedItems=new HashSet<string>();
    readonly Dictionary<string,BitmapSource> thumbs=new Dictionary<string,BitmapSource>();
    readonly Dictionary<int,string> keys=new Dictionary<int,string>{{1,"Ctrl + Alt + D"},{2,"Ctrl + Alt + Q"},{3,"Ctrl + Alt + S"}};
    Grid root;
    StackPanel cards;
    ScrollViewer scroll;
    TextBlock prompt,titleAll,footText;
    TextBox search;
    Border hero,banner,footer;
    Button favTab,allTab,pin,mark,goSearch,optionsButton,filterButton;
    bool onlyFav=false,busy=false,dragging=false,working=false;
    Point down;
    Piece pressed;
    DispatcherTimer flash=new DispatcherTimer();
    public Pocket(){
        Title="随手兜";Width=446;Height=642;MinWidth=405;MaxWidth=720;MinHeight=460;
        var area=SystemParameters.WorkArea;
        Height=Math.Min(Height,area.Height-22);
        Left=area.Right-Width-36;Top=area.Top+Math.Max(8,(area.Height-Height)/2);
        U.Decorate(this);
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.CanResize;
        WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(5),GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(14),UseAeroCaptionButtons=false});
        shelf.Load();
        flash.Interval=TimeSpan.FromMilliseconds(2150);
        flash.Tick+=delegate{flash.Stop();banner.Visibility=Visibility.Collapsed;};
        root=new Grid{Background=U.B(U.Bg)};Content=root;
        var dock=new DockPanel{Margin=new Thickness(16,5,16,12)};
        root.Children.Add(dock);
        var top=U.V(Header(),Hero(),Tools(),Tabs());
        DockPanel.SetDock(top,Dock.Top);dock.Children.Add(top);
        footer=new Border{Margin=new Thickness(0,8,0,0)};
        DockPanel.SetDock(footer,Dock.Bottom);dock.Children.Add(footer);
        cards=new StackPanel();
        scroll=new ScrollViewer{Content=cards,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,PanningMode=PanningMode.VerticalOnly,CanContentScroll=false};
        scroll.Resources.Add(typeof(ScrollBar),U.ScrollStyle());
        dock.Children.Add(scroll);
        banner=U.Box(null,U.Ink,11);banner.Padding=new Thickness(16,10,16,10);
        banner.HorizontalAlignment=Align.Center;banner.VerticalAlignment=VerticalAlignment.Bottom;
        banner.Margin=new Thickness(20,0,20,51);banner.Visibility=Visibility.Collapsed;banner.IsHitTestVisible=false;
        root.Children.Add(banner);
        AllowDrop=true;
        PreviewDragOver+=Over;PreviewDrop+=DropIn;DragLeave+=delegate{Glow(false);};
        PreviewKeyDown+=HandleKey;
        SizeChanged+=delegate{bool compact=ActualHeight<570;hero.Height=compact?99:127;};
        Render();
    }
    UIElement Header(){
        var logo=U.Btn(U.Img(U.Art("logo.png"),31,30),"缩成桌面小兜",Little);logo.Padding=new Thickness(0);
        var title=U.H(logo,U.Margin(U.T("随手兜",18,U.Ink,true),8));
        pin=U.IB("pin","窗口置顶",ToggleTop);
        var compact=U.Btn(U.T("小兜",12,U.Blue,true),"缩成悬浮小兜，方便跨窗口拖放",Little,U.Pale,27);
        optionsButton=U.IB("dots","更多操作",Options,U.Slate,19);
        var buttons=U.H(U.Margin(compact,0,0,5),pin,U.IB("keys","快捷键与使用说明",Help,U.Slate,19),optionsButton,
            U.Margin(new Border{Width=1,Height=14,Background=U.B(U.Line)},6,0,6),
            U.IB("min","收起到系统托盘  Esc",HidePanel),U.IB("x","退出随手兜",ExitApp));
        var row=U.Dock(title,buttons,null);row.Background=U.B(U.Clear);row.Height=54;
        row.MouseLeftButtonDown+=(s,e)=>{if(!IsButton(e.OriginalSource as DependencyObject)){try{DragMove();}catch{}}};
        return row;
    }
    static bool IsButton(DependencyObject item){
        while(item is Visual){if(item is ButtonBase)return true;item=VisualTreeHelper.GetParent(item);}return false;
    }
    void ToggleTop(){
        Topmost=!Topmost;pin.Content=U.Icon("pin",Topmost?U.Blue:U.Slate,17,Topmost);
        pin.Background=U.B(Topmost?U.Pale:U.Clear);
        Flash(Topmost?"已置顶，可跨窗口拖入内容":"已取消置顶");
    }
    UIElement Hero(){
        var pic=U.Img(U.Art("hero.png"),164,113);
        pic.HorizontalAlignment=Align.Right;pic.Margin=new Thickness(0,2,1,0);
        var text=U.V(U.T("把东西拖到这里",20,"#1A366D",true),U.Margin(U.T("文件、图片、文字或链接",13,"#53709B"),0,5),
            U.Margin(U.H(U.T("也可以按",12,"#5475A8"),U.Margin(Keycap("Ctrl + V"),7),U.Margin(U.T("收下",12,"#5475A8"),7)),0,11));
        text.VerticalAlignment=VerticalAlignment.Center;text.Margin=new Thickness(21,0,0,0);text.HorizontalAlignment=Align.Left;
        var a=new Grid();a.Children.Add(pic);a.Children.Add(text);
        hero=U.Box(a,U.Pale,15);hero.Height=127;
        var shape=new System.Windows.Shapes.Rectangle{RadiusX=15,RadiusY=15,Stroke=U.B("#AEC6FE"),StrokeThickness=1.3,StrokeDashArray=new DoubleCollection{4,4},IsHitTestVisible=false};
        a.Children.Add(shape);hero.ToolTip="拖入内容，或点击选择文件。文件仅保存路径。";hero.Cursor=Cursors.Hand;
        hero.MouseLeftButtonUp+=(s,e)=>{if(!dragging)Browse();};
        return hero;
    }
    void Glow(bool on){hero.Background=U.B(on?"#CCE1FF":U.Pale);}
    Border Keycap(string label){
        var x=U.Box(U.T(label,12, label=="已占用"?U.Red:"#355487",true),U.White,5,"#D8E2F4");
        x.Padding=new Thickness(7,2,7,2);x.VerticalAlignment=VerticalAlignment.Center;return x;
    }
    UIElement Tools(){
        var box=new UniformGrid{Columns=4,Margin=new Thickness(-4,11,-4,0)};
        foreach(var b in new[]{
            U.Label("paste","收剪贴板","收下当前剪贴板内容",Paste,U.Blue),
            U.Label("screen","截图","框选屏幕并保存到兜里",ScreenShot,"#8650DD"),
            U.Label("note","便签","写下一条文字，可贴在桌面上",()=>Editor(null,null),"#D38513"),
            U.Label("folder","选文件","添加文件引用，不复制原件",Browse,"#0B997E")
        }){U.Outline(b);b.Padding=new Thickness(2,0,2,0);box.Children.Add(U.Margin(b,4,0,4));}
        return box;
    }
    UIElement Tabs(){
        titleAll=U.T("全部",14,U.Blue,true);
        allTab=U.Btn(titleAll,"全部内容",()=>{onlyFav=false;Render();});
        favTab=U.Btn(U.T("收藏"),"只看收藏",()=>{onlyFav=true;Render();});
        filterButton=U.IB("filter","按类型筛选",FilterMenu,U.Slate,15);
        var left=U.H(allTab,U.Margin(favTab,3),U.Margin(filterButton,1));
        search=new TextBox{BorderThickness=new Thickness(0),FontSize=13,Background=U.B(U.Clear),Padding=new Thickness(0,1,0,1),VerticalContentAlignment=VerticalAlignment.Center,Foreground=U.B(U.Ink),CaretBrush=U.B(U.Blue)};
        PocketMenus.ForText(search);
        prompt=U.T("搜索",13,U.Faint);prompt.IsHitTestVisible=false;
        var layer=new Grid();layer.Children.Add(prompt);layer.Children.Add(search);
        goSearch=U.IB("x","清除搜索",()=>{search.Clear();search.Focus();},U.Faint,14);goSearch.Width=21;goSearch.Height=24;goSearch.Visibility=Visibility.Collapsed;
        search.TextChanged+=delegate{prompt.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;goSearch.Visibility=search.Text.Length>0?Visibility.Visible:Visibility.Collapsed;if(cards!=null)Render();};
        var field=U.Box(U.Dock(U.Margin(U.Icon("search",U.Faint,16),8,0,6),goSearch,layer),"#EDF0F6",9);
        field.Height=32;field.Width=144;
        var row=U.Dock(left,field,null);row.Height=56;return row;
    }
    string kind="";
    ContextMenu FilterList(){
        var c=PocketMenus.Create(161);
        var types=new[]{"","文件","文件夹","图片","文字","链接"};
        var icons=new[]{"layers","file","folder","image","text","link"};
        for(int j=0;j<types.Length;j++){
            if(j==1)PocketMenus.Line(c);
            string category=types[j];
            PocketMenus.Add(c,category==""?"所有类型":category,icons[j],()=>{kind=category;Render();},tick:kind==category);
        }
        return c;
    }
    void FilterMenu(){PocketMenus.Open(FilterList(),filterButton,false);}
    IEnumerable<Piece> Visible(){
        var q=search.Text.Trim();
        return shelf.Items.Where(i=>(!onlyFav||i.Loved)&&(kind==""||i.Category==kind)&&(q==""||i.Value.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0||(i.OCR??"").IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0));
    }
    public void Render(bool keep=false){
        if(pocketCount!=null)pocketCount.Text=shelf.Items.Count.ToString();
        var list=Visible().ToList();double pos=keep?scroll.VerticalOffset:0;
        checkedItems.RemoveWhere(id=>!list.Any(i=>i.Id==id));
        titleAll.Text=(kind==""?"全部":kind)+" "+(kind==""?shelf.Items.Count:shelf.Items.Count(i=>i.Category==kind));
        titleAll.Foreground=U.B(onlyFav?U.Slate:U.Blue);
        allTab.Background=U.B(!onlyFav?"#E5EDFF":U.Clear);
        favTab.Content=U.H(U.Icon("star",onlyFav?"#E29A28":U.Slate,15,onlyFav),U.Margin(U.T("收藏",13,onlyFav?U.Blue:U.Slate,true),4));
        favTab.Background=U.B(onlyFav?"#E5EDFF":U.Clear);
        cards.Children.Clear();
        if(!list.Any()){
            if(shelf.Items.Count==0&&!onlyFav&&kind==""&&search.Text=="")cards.Children.Add(Guide());
            else {
                var t=U.V(U.T(onlyFav?"没有符合条件的收藏":"没有找到匹配的内容",14,U.Slate),U.Margin(U.Btn(U.T("返回全部",13,U.Blue),"清除筛选",ResetFilters),0,8));
                t.HorizontalAlignment=Align.Center;cards.Children.Add(U.Margin(t,0,42));
            }
        }
        foreach(var i in list)cards.Children.Add(Card(i));
        scroll.ScrollToVerticalOffset(pos);
        DrawFooter();
    }
    void ResetFilters(){onlyFav=false;kind="";search.Clear();checkedItems.Clear();Render();}
    UIElement Guide(){
        var a=U.V(U.Margin(U.H(U.Icon("keys",U.Slate,18),U.Margin(U.T("在任何窗口都能用",14,U.Ink,true),7)),0,0,0,9));
        string[] titles={"呼出或收起随手兜","把刚复制的内容收进来","框选屏幕，随后可提取文字"};
        string[] ids={"folder","paste","screen"};string[] colors={U.Blue,"#0B967D","#8250D5"};
        for(int j=0;j<3;++j){
            int n=j+1;
            var b=U.Btn(U.Dock(U.Margin(U.Icon(ids[j],colors[j],17),1,0,9),Keycap(keys[n]),U.T(titles[j],13,U.Slate)),
                "点击执行",()=>Hot(n),U.Clear,44);b.HorizontalContentAlignment=Align.Stretch;b.Padding=new Thickness(0);
            a.Children.Add(b);
        }
        var border=U.Box(a,U.White,13,U.Line,15);
        var bottom=U.Margin(U.T("拖进来暂存，拖出去使用。单击一项即可复制。",12,U.Faint),0,16);
        bottom.HorizontalAlignment=Align.Center;return U.V(border,bottom);
    }
    FrameworkElement Thumb(Piece p){
        if(p.Picture&&p.Available){
            try{
                BitmapSource src;
                if(!thumbs.TryGetValue(p.Id,out src)){
                    if(thumbs.Count>120)thumbs.Clear();
                    src=Shelf.Decode(p.FileName,110);thumbs[p.Id]=src;
                }
                var frame=new Border{Width=46,Height=46,CornerRadius=new CornerRadius(8),Background=new ImageBrush(src){Stretch=Stretch.UniformToFill}};
                return frame;
            }catch{}
        }
        string icon=p.Type=="folder"?"folder":p.Text?p.Type:"file";
        string color=p.Type=="folder"?"#B57414":p.Type=="text"?"#8551CB":p.Type=="link"?"#0F9076":U.Blue;
        string bg=p.Type=="folder"?"#FFF2D7":p.Type=="text"?"#F3ECFF":p.Type=="link"?"#E0F7F0":U.Pale;
        var pic=U.Box(U.Icon(icon,color,23),bg,9);pic.Width=pic.Height=46;pic.VerticalAlignment=VerticalAlignment.Center;return pic;
    }
    Border Card(Piece p){
        bool selected=checkedItems.Contains(p.Id);
        var tick=U.IB(selected?"check":"star",selected?"点击取消选择":"收藏",()=>{if(selected)Select(p);else Love(p);},selected?U.Blue:p.Loved?"#EBA332":"#A6B0C1",16,p.Loved&&!selected);
        tick.Width=24;
        var name=U.T(p.Title,14,U.Ink,true);var hint=U.T(p.Hint,12,p.Available?U.Faint:U.Red);
        var labels=U.V(name,U.Margin(hint,0,4));labels.VerticalAlignment=VerticalAlignment.Center;
        var right=U.H();
        if(p.Picture)right.Children.Add(U.IB("ocr","提取图片中的文字",()=>Recognize(p),U.Blue));
        if(p.Picture||p.Text)right.Children.Add(U.IB("pin","贴在屏幕上",()=>Stick(p)));
        right.Children.Add(U.IB("copy",p.Internal?"复制图片":p.Text?"复制文字":"复制文件",()=>CopyOne(p)));
        Button more=null;
        more=U.IB("dots","更多",()=>Actions(p,more));
        right.Children.Add(more);
        var inner=U.Dock(U.H(tick,U.Margin(Thumb(p),3,0,10)),right,labels);
        var card=U.Box(inner,selected?"#EEF4FF":U.White,12,selected?"#80A7FF":U.Line);
        card.Height=69;card.Padding=new Thickness(5,0,6,0);card.Margin=new Thickness(0,0,1,8);
        card.MouseEnter+=(s,e)=>card.BorderBrush=U.B("#99B9FF");
        card.MouseLeave+=(s,e)=>card.BorderBrush=U.B(selected?"#80A7FF":U.Line);
        card.MouseRightButtonUp+=(s,e)=>{e.Handled=true;Actions(p);};
        card.MouseLeftButtonDown+=(s,e)=>{
            if(IsButton(e.OriginalSource as DependencyObject))return;
            if(e.ClickCount==2){pressed=null;return;}
            down=e.GetPosition(this);pressed=p;card.CaptureMouse();
        };
        card.MouseLeftButtonUp+=(s,e)=>{
            if(pressed!=p)return;pressed=null;card.ReleaseMouseCapture();
            if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control)||checkedItems.Count>0)Select(p);
            else CopyOne(p);
        };
        card.MouseMove+=(s,e)=>{
            if(pressed!=p||e.LeftButton!=MouseButtonState.Pressed||dragging)return;
            if((e.GetPosition(this)-down).Length<6)return;pressed=null;card.ReleaseMouseCapture();
            DragOut(p,card);
        };
        card.LostMouseCapture+=(s,e)=>{if(pressed==p)pressed=null;};
        return card;
    }
    void Select(Piece p){if(!checkedItems.Add(p.Id))checkedItems.Remove(p.Id);Render(true);}
    void DrawFooter(){
        int count=checkedItems.Count;
        if(count>0){
            var cancel=U.Btn(U.T("取消",13,U.Slate),"取消选择",()=>{checkedItems.Clear();Render(true);});
            footer.Child=U.Dock(U.H(cancel,U.T("已选 "+count+" 项",13,U.Blue,true)),
                U.H(U.IB("trash","移除所选",ForgetSelected,U.Red),U.Margin(U.Label("copy","复制所选","多条文字合并为一段。多份文件可一次粘贴。",CopySelection,U.White,U.Blue,U.White),5)),null);
        }else{
            footText=U.T(shelf.Items.Count==0?"仅主动收取 · 保存在本机":"Ctrl + 单击多选 · 拖出即可用",12,U.Faint);
            mark=U.Btn(U.T("全选",12,U.Slate),"选择当前所有可见条目",SelectAll);mark.Height=29;
            var b=U.IB("trash","清理未收藏的暂存内容",Clear,U.Faint,16);
            footer.Child=U.Dock(U.H(U.Icon("lock",U.Faint,14),U.Margin(footText,6)),shelf.Items.Count>0?(UIElement)U.H(mark,b):U.Btn(U.T("使用说明",12,U.Blue),"快捷键和说明",Help),null);
        }
    }
    void SelectAll(){foreach(var p in Visible())checkedItems.Add(p.Id);Render(true);}
    void Flash(string msg){
        if(hwnd!=IntPtr.Zero&&(!IsVisible||!IsActive)){Notify(msg);return;}
        var t=U.T(msg,13,U.White);t.TextWrapping=TextWrapping.Wrap;banner.Child=t;banner.Visibility=Visibility.Visible;
        flash.Stop();flash.Start();
    }

}
