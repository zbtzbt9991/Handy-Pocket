using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
internal sealed partial class Pocket{
    Window little,toast;
    TextBlock pocketCount;
    Border tileFace;
    DispatcherTimer notifyTimer=new DispatcherTimer();
    void Little(){
        if(busy)return;
        if(little==null){
            little=new Window{Width=84,Height=84,ShowInTaskbar=false,ShowActivated=false,Topmost=true,AllowsTransparency=true,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Background=Brushes.Transparent,AllowDrop=true,Title="随手兜 · 迷你模式",Left=Left+ActualWidth-85,Top=Top+65};
            var g=new Grid();
            tileFace=U.Box(U.Img(U.Art("logo.png"),47,46),U.White,20,"#D8E6FF");
            tileFace.Margin=new Thickness(10);
            tileFace.Effect=new DropShadowEffect{Color=Color.FromRgb(19,48,120),BlurRadius=14,Opacity=.22,ShadowDepth=3,Direction=280};
            pocketCount=U.T("0",12,U.White,true);pocketCount.TextAlignment=TextAlignment.Center;
            var counter=U.Box(pocketCount,U.Blue,12,U.White);
            counter.Margin=new Thickness(0,6,5,0);counter.HorizontalAlignment=HorizontalAlignment.Right;counter.VerticalAlignment=VerticalAlignment.Top;
            counter.MinWidth=23;counter.Height=23;counter.Padding=new Thickness(4,0,4,0);counter.IsHitTestVisible=false;
            g.Children.Add(tileFace);g.Children.Add(counter);little.Content=g;
            tileFace.Cursor=Cursors.Hand;
            tileFace.ToolTip="拖入收纳 · 单击展开 · 按住移动 · 右键更多";
            bool click=false;Point start=new Point();
            tileFace.MouseLeftButtonDown+=(s,e)=>{click=true;start=e.GetPosition(tileFace);tileFace.CaptureMouse();};
            tileFace.MouseMove+=(s,e)=>{
                if(!click||e.LeftButton!=MouseButtonState.Pressed||(e.GetPosition(tileFace)-start).Length<5)return;
                click=false;tileFace.ReleaseMouseCapture();
                try{little.DragMove();}catch{}
            };
            tileFace.MouseLeftButtonUp+=(s,e)=>{tileFace.ReleaseMouseCapture();if(click)Present();click=false;};
            tileFace.MouseRightButtonUp+=delegate{
                var m=Menu();MenuAction(m,"打开随手兜",Present);MenuAction(m,"收下剪贴板",()=>Hot(2));MenuAction(m,"框选截图",ScreenShot);
                MenuAction(m,"收进托盘",()=>little.Hide());MenuAction(m,"退出",ExitApp);
                m.PlacementTarget=tileFace;m.IsOpen=true;
            };
            little.PreviewDragOver+=(s,e)=>{Over(s,e);tileFace.Background=U.B(e.Effects==DragDropEffects.Copy?"#DCE9FF":U.White);};
            little.PreviewDragLeave+=delegate{tileFace.Background=U.B(U.White);};
            little.PreviewDrop+=(s,e)=>{tileFace.Background=U.B(U.White);DropIn(s,e);};
            little.Closed+=delegate{little=null;};
        }
        pocketCount.Text=shelf.Items.Count.ToString();little.Show();Hide();
        Notify("拖到小兜就能收下 · 单击展开");
    }
    void Notify(string msg){
        if(toast==null){
            toast=new Window{Width=305,Height=68,WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,ResizeMode=ResizeMode.NoResize,ShowActivated=false,ShowInTaskbar=false,Topmost=true,IsHitTestVisible=false};
            notifyTimer.Interval=TimeSpan.FromMilliseconds(1550);notifyTimer.Tick+=delegate{notifyTimer.Stop();if(toast!=null)toast.Hide();};
            toast.Closed+=delegate{toast=null;};
        }
        var area=SystemParameters.WorkArea;toast.Left=area.Right-322;toast.Top=area.Bottom-85;
        var t=U.T(msg,13,U.White);t.TextWrapping=TextWrapping.Wrap;
        var frame=U.Box(U.Dock(U.Margin(U.Img(U.Art("logo.png"),29,28),0,0,8),null,t),U.Ink,12,U.Clear,12);
        frame.VerticalAlignment=VerticalAlignment.Center;toast.Content=frame;toast.Show();notifyTimer.Stop();notifyTimer.Start();
    }
}
