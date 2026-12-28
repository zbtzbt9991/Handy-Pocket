using System;
using System.IO;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Reflection;
using System.Diagnostics;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Linq;
using Forms=System.Windows.Forms;

[assembly: AssemblyTitle("随手兜")]
[assembly: AssemblyProduct("随手兜")]
[assembly: AssemblyDescription("桌面浮动收纳和贴屏工具")]
[assembly: AssemblyVersion("1.0.3.0")]
internal sealed partial class Pocket{
    [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr h,int id,uint modifiers,uint key);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int code,ref int value,int size);
    IntPtr hwnd;
    HwndSource source;
    Forms.NotifyIcon tray;
    ContextMenu trayPopup;
    System.Drawing.Icon trayIcon;
    bool closing;
    void Install(){
        hwnd=new WindowInteropHelper(this).Handle;
        source=HwndSource.FromHwnd(hwnd);source.AddHook(Messages);
        int round=2;try{DwmSetWindowAttribute(hwnd,33,ref round,4);}catch{}
        var letters=new uint[]{0x44,0x51,0x53};
        for(int j=0;j<letters.Length;++j){
            if(!RegisterHotKey(hwnd,j+1,0x4003,letters[j])){
                keys[j+1]=RegisterHotKey(hwnd,j+1,0x4006,(uint)(0x77+j))?"Ctrl + Shift + F"+(8+j):"已占用";
            }
        }
        trayIcon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
        tray=new Forms.NotifyIcon{Icon=trayIcon,Text="随手兜 · "+keys[1],Visible=true};
        tray.MouseClick+=(s,e)=>{
            if(e.Button==Forms.MouseButtons.Left)Present();
            if(e.Button==Forms.MouseButtons.Right&&!busy)Dispatcher.BeginInvoke(new Action(TrayMenu));
        };
        Closed+=delegate{
            closing=true;
            for(int j=1;j<=3;j++)UnregisterHotKey(hwnd,j);
            source.RemoveHook(Messages);if(trayPopup!=null)trayPopup.IsOpen=false;tray.Visible=false;tray.Dispose();trayIcon.Dispose();
        };
        Render();
    }
    IntPtr Messages(IntPtr h,int msg,IntPtr a,IntPtr b,ref bool handled){
        if(msg==0x0312){int id=(int)a;handled=true;Dispatcher.BeginInvoke(new Action(()=>Hot(id)));}
        return IntPtr.Zero;
    }
    void Hot(int id){
        if(busy||closing||!IsEnabled)return;
        if(id==1){if(IsVisible&&IsActive)HidePanel();else Present();}
        if(id==2)Paste();
        if(id==3)ScreenShot();
    }
    public void Present(){
        if(closing||busy)return;
        if(little!=null)little.Hide();if(toast!=null)toast.Hide();
        if(!IsVisible)Show();
        if(WindowState!=WindowState.Normal)WindowState=WindowState.Normal;
        Activate();SetForegroundWindow(hwnd);
    }
    void HidePanel(){if(tray!=null)Hide();else WindowState=WindowState.Minimized;}
    void ExitApp(){if(!busy&&IsEnabled)Close();}
    void HandleKey(object sender,KeyEventArgs e){
        if(e.Key==Key.Escape){
            if(search.Text.Length>0)search.Clear();
            else if(checkedItems.Count>0){checkedItems.Clear();Render(true);}
            else HidePanel();
            e.Handled=true;return;
        }
        if(Keyboard.Modifiers==ModifierKeys.Control){
            if(e.Key==Key.F){search.Focus();search.SelectAll();}
            else if(e.Key==Key.N)Editor(null,null);
            else if(search.IsKeyboardFocusWithin)return;
            else if(e.Key==Key.V)Paste();
            else if(e.Key==Key.A)SelectAll();
            else if(e.Key==Key.C&&checkedItems.Count>0)CopySelection();
            else return;
            e.Handled=true;
        }
        if(e.Key==Key.Delete&&!search.IsKeyboardFocusWithin&&checkedItems.Count>0){e.Handled=true;if(!e.IsRepeat)ForgetSelected();}
    }
    ContextMenu OptionsList(){
        var m=PocketMenus.Create(204);
        PocketMenus.Add(m,"缩成桌面小兜","compact",Little);
        PocketMenus.Add(m,"使用说明","help",Help);
        PocketMenus.Line(m);
        PocketMenus.Add(m,"打开本机数据目录","folder",()=>{try{Directory.CreateDirectory(Shelf.Root);Process.Start("explorer.exe","\""+Shelf.Root+"\"");}catch(Exception e){Flash(e.Message);}});
        PocketMenus.Add(m,"清理未收藏的内容","trash",Clear,danger:true);
        PocketMenus.Line(m);
        PocketMenus.Add(m,"退出随手兜","power",ExitApp);
        return m;
    }
    void Options(){PocketMenus.Open(OptionsList(),optionsButton);}
    ContextMenu QuickList(bool mini){
        var m=PocketMenus.Create(215);
        PocketMenus.Add(m,mini?"打开随手兜":"显示随手兜","compact",Present,keys[1]);
        PocketMenus.Add(m,"收下剪贴板","paste",()=>Hot(2),keys[2]);
        PocketMenus.Add(m,"框选截图","screen",ScreenShot,keys[3]);
        PocketMenus.Line(m);
        if(mini)PocketMenus.Add(m,"收进托盘","tray",()=>little.Hide());
        PocketMenus.Add(m,"退出","power",ExitApp);
        return m;
    }
    void TrayMenu(){
        if(closing||!IsEnabled)return;
        if(trayPopup!=null)trayPopup.IsOpen=false;
        trayPopup=QuickList(false);
        // The tray can be the only visible surface. Foreground its popup,
        // not the hidden main window, so outside clicks dismiss it.
        trayPopup.Opened+=delegate{
            var src=PresentationSource.FromVisual(trayPopup) as HwndSource;
            if(src!=null)SetForegroundWindow(src.Handle);
        };
        trayPopup.PlacementTarget=null;
        trayPopup.IsOpen=true;
    }
    void Help(){
        string status;try{status=LocalOcr.Status();}catch{status="本机文字识别不可用";}
        var w=new Window{Title="随手兜  ·  使用说明",Width=410,Height=565,MaxHeight=SystemParameters.WorkArea.Height-15,ResizeMode=ResizeMode.NoResize,Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false};
        U.Decorate(w);
        w.Content=new ScrollViewer{Content=U.Margin(HelpContent(status,Snip.LastDisplays),19,20,19,20),VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)w.Close();};
        busy=true;try{w.ShowDialog();}finally{busy=false;}
    }
    StackPanel HelpContent(string status,string displays){
        string version=Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
        var a=U.V(U.H(U.Img(U.Art("logo.png"),42,41),U.Margin(U.T("随手兜",21,U.Ink,true),9),U.Margin(U.T(version,12,U.Faint),10,3)));
        var names=new[]{"呼出或收起","收下当前剪贴板","框选截图"};
        for(int j=0;j<3;j++)a.Children.Add(U.Margin(U.Dock(U.T(names[j]),Keycap(keys[j+1]),null),0,11));
        foreach(string t in new[]{
            "点「小兜」缩成悬浮口袋，拖入即可收下，单击展开。在其他窗口复制后按收取快捷键也能收下。单击条目复制，拖到聊天框或文件夹使用。按住 Ctrl 单击多选，多条文字按列表顺序合并。",
            "点图片的文字图标提取文字，点图钉把便签或图片贴在屏幕上。右键条目可以编辑、定位或移出。Ctrl + N 写便签，Ctrl + F 搜索，Esc 收起。",
            "只保存你主动加入的内容。原始文件只记路径，文字和截图以普通文件保存在本机，退出后保留。请勿存放密码。清理会移除未收藏的内容。",
            "减号收进托盘，点托盘图标可恢复。关闭按钮会退出并关闭所有贴屏窗口。显示“已占用”时，请用托盘菜单或面板按钮。",status}){
            var tx=U.T(t,13,U.Slate);tx.TextWrapping=TextWrapping.Wrap;tx.LineHeight=21;tx.TextTrimming=TextTrimming.None;a.Children.Add(U.Margin(tx,0,14));
        }
        if(!string.IsNullOrEmpty(displays)){
            var label=U.T("复制屏幕参数",13,U.Blue,true);
            var copy=U.Btn(U.H(U.Icon("copy",U.Blue,15),U.Margin(label,6)),
                "复制软件版本、屏幕尺寸、缩放与坐标，不包含截图内容",()=>{
                    try{Clipboard.SetText("随手兜 "+version+Environment.NewLine+displays);label.Text="已复制";}
                    catch{label.Text="请重试";}
                },U.Pale);
            var details=U.T(displays,13,U.Slate);
            details.TextWrapping=TextWrapping.Wrap;details.LineHeight=21;
            var info=U.V(U.Dock(U.T("上次截图",14,U.Ink,true),copy,null),U.Margin(details,0,7));
            a.Children.Add(U.Margin(U.Box(info,U.White,10,U.Line,12),0,14));
        }
        return a;
    }
    [STAThread]public static int Main(string[] args){
#if QA
        return Verify();
#else
        bool first;
        using(var gate=new Mutex(true,@"Local\Suishoudou.Native.v1",out first))
        using(var wake=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\Suishoudou.Wake.v1")){
            if(!first){wake.Set();return 0;}
            try{
                var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
                PocketMenus.ConfigureToolTips();
                var win=new Pocket();app.MainWindow=win;
                win.SourceInitialized+=delegate{win.Install();};
                var r=ThreadPool.RegisterWaitForSingleObject(wake,(x,timedout)=>win.Dispatcher.BeginInvoke(new Action(()=>win.Present())),null,-1,false);
                app.DispatcherUnhandledException+=(s,e)=>{e.Handled=true;win.Flash("未完成 · "+e.Exception.Message);};
                int result=app.Run(win);r.Unregister(null);return result;
            }catch(Exception ex){MessageBox.Show("启动遇到问题，已有记录保持原样。\n"+ex.Message,"随手兜");return 1;}
            finally{gate.ReleaseMutex();}
        }
#endif
    }
}
