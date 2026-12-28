#if QA
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows.Controls;
internal sealed partial class Pocket {
    static void Assert(bool ok,string test){if(!ok)throw new Exception(test);}
    static void Snap(FrameworkElement el,int width,int height,string name){
        el.Measure(new Size(width,height));el.Arrange(new Rect(0,0,width,height));el.UpdateLayout();
        var bmp=new RenderTargetBitmap(width*2,height*2,192,192,PixelFormats.Pbgra32);bmp.Render(el);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
        using(var file=File.Create(name+".png"))png.Save(file);
    }
    static void CheckMenu(ContextMenu m,string name){
        m.Measure(new Size(520,800));
        int width=(int)Math.Ceiling(m.DesiredSize.Width),height=(int)Math.Ceiling(m.DesiredSize.Height);
        Assert(width>120&&height>60,"invalid menu bounds: "+name);
        Snap(m,width,height,name);
        foreach(var row in m.Items.OfType<MenuItem>()){
            Assert(row.ActualHeight>=35 && row.ActualWidth>110,"menu row size "+name);
            Assert(row.Icon!=null,"menu row missing icon "+name);
        }
        Console.WriteLine(name+" "+width+" x "+height);
    }
    static void MenuPreview(Pocket w) {
        var c=w.OptionsList();
        CheckMenu(c,"menu-options");
        var filter=w.FilterList();
        CheckMenu(filter,"menu-filter");
        CheckMenu(w.QuickList(false),"menu-tray");
        CheckMenu(w.QuickList(true),"menu-mini");
        CheckMenu(w.search.ContextMenu,"menu-edit");
        var note=new FloatNote("测试贴条",null,"便签");
        CheckMenu(note.ContextMenu,"menu-note");
        CheckMenu(note.Menu(false),"menu-fade");
        note.Close();
        var overlay=new Grid{Width=446,Height=642,Background=new VisualBrush(w.root)};
        // Render the actual WPF options list against the empty window without
        // capturing any desktop pixels or the user's local content.
        var brush=new VisualBrush(c){Stretch=Stretch.None};
        var size=c.RenderSize;
        var anchor=w.optionsButton.TranslatePoint(new Point(w.optionsButton.ActualWidth,w.optionsButton.ActualHeight),w.root);
        overlay.Children.Add(new Border{Width=size.Width,Height=size.Height,HorizontalAlignment=HorizontalAlignment.Left,
            VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(anchor.X-size.Width+11,anchor.Y-3,0,0),Background=brush});
        Snap(overlay,446,642,"menu-preview");
        ((MenuItem)filter.Items[2]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert(w.kind=="文件","filter command");w.ResetFilters();
    }
    static void DriveRemoval(Pocket w,Action command,string name,string route,string title,string detail){
        int before=w.root.Children.Count;
        Exception issue=null;
        bool seen=false;
        w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{
            var d=Application.Current.Windows.OfType<RemovalDialog>().Single();
            seen=true;
            try{
                Assert(w.busy && w.root.Children.Count==before+1 && d.Owner==w, "modal state");
                Assert(d.Title.Contains(title) && d.Description.Contains(detail),name+" "+d.Title+" "+d.Description);
                Assert(d.Back.IsCancel && d.Back.IsDefault && !d.Confirm.IsDefault,"default action must be cancel");
                Assert(d.Surface.ActualWidth<=400 && d.Surface.ActualHeight<420 && d.Surface.ActualHeight>180,"fit smallest panel");
                var viewport=new Grid{Width=446,Height=642,Background=new VisualBrush(w.root)};
                viewport.Children.Add(new Border{Background=new VisualBrush(d.Surface),Width=d.Surface.ActualWidth,
                    Height=d.Surface.ActualHeight,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center});
                Snap(viewport,446,642,"menu-remove-"+name);
                if(name=="text"){
                    // Render the centered dialog over just the middle of the synthetic window.
                    var brush=new VisualBrush(viewport){ViewboxUnits=BrushMappingMode.Absolute,
                        Viewbox=new Rect(0,174,446,294),Stretch=Stretch.Fill};
                    Snap(new Grid{Background=brush},446,294,"menu-remove-preview");
                }
                if(route=="escape"){
                    var key=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(d),Environment.TickCount,Key.Escape);
                    key.RoutedEvent=Keyboard.PreviewKeyDownEvent;
                    d.RaiseEvent(key);Assert(key.Handled,"escape handled");
                }else if(route=="close")d.Close();
                else{
                    Button button=route=="ok"?d.Confirm:route=="x"?d.Dismiss:d.Back;
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                Assert(!d.IsVisible,"dialog closed");
            }catch(Exception ex){issue=ex;if(d.IsVisible)d.Close();}
        }));
        command();
        if(issue!=null)throw issue;
        Assert(seen&&!w.busy&&w.root.Children.Count==before,name+" overlay cleanup");
        Console.WriteLine("PASS removal "+name+" / "+route);
    }
    static void TryRemoval(Pocket w,Piece text,Piece disk,Piece img){
        var before=File.ReadAllText(Path.Combine(Shelf.Root,"shelf.json"));
        Action<Piece> menu=p=>w.ItemList(p).Items.OfType<MenuItem>().Last().RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        DriveRemoval(w,()=>menu(text),"text","cancel","移出这条文字","无法撤销");
        DriveRemoval(w,()=>menu(img),"image","escape","截图","从本机删除");
        DriveRemoval(w,()=>menu(disk),"file","x","文件","原文件会保留");
        w.Select(disk);w.Select(text);w.Select(img);
        DriveRemoval(w,w.ForgetSelected,"mixed","cancel","3 项","原文件会保留");
        Assert(w.checkedItems.Count==3,"cancel preserves checked items");
        w.search.Text="取件";
        DriveRemoval(w,()=>((MenuItem)w.OptionsList().Items[4]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)),
            "clear","close","清理 4 项","3 项不在当前列表");
        Assert(w.search.Text=="取件"&&w.shelf.Items.Count==5,"cancel preserves filtered view");
        Assert(File.ReadAllText(Path.Combine(Shelf.Root,"shelf.json"))==before&&File.Exists(img.FileName)&&File.Exists(disk.FileName),"no side effects on cancel");
        w.ResetFilters();
        var demo=Enumerable.Range(0,500).Select(i=>new Piece{Type=new[]{"folder","picture","clip","file","link","text"}[i%6],
            Value="临时条目",Loved=true}).ToList();
        DriveRemoval(w,()=>w.Forget(demo),"max","escape","500 项","原文件和文件夹会保留");
        var longTitle=new Piece{Type="text",Value=new string('字',120000)};
        DriveRemoval(w,()=>w.Forget(new List<Piece>{longTitle}),"long","cancel","文字","无法撤销");
    }
    static int Verify(){
        try{
            var app=new Application();Shelf.Root=Path.GetFullPath("qa_"+Guid.NewGuid().ToString("N").Substring(0,7));
            SnipPixels.Run();
            Assert(SnipWindows.Run()==0,"screen window tests");
            Assert(Snip.LastDisplays.Contains("3840 × 2160") && Snip.LastDisplays.Contains("(-3840, -500)"), "display info");
            PocketMenus.ConfigureToolTips();
            var w=new Pocket();w.Opacity=0;w.ShowActivated=false;w.ShowInTaskbar=false;w.Show();w.UpdateLayout();w.Hide();
            Snap(w.root,446,642,"empty");Console.WriteLine("empty layout rendered");
            MenuPreview(w);
            var help=w.HelpContent("本机识别 · 简体中文","主屏  1920 × 1080 · 100% · (0, 0)\n副屏  3840 × 2160 · 150% · (-3840, -500)");
            var info=(Border)help.Children[help.Children.Count-1];
            info.Measure(new Size(334,400));
            Snap(info,334,(int)Math.Ceiling(info.DesiredSize.Height),"menu-display-info");
            var text="周末去山里走走，记得带相机。";
            var body=new DataObject();body.SetText(text);Assert(w.Accept(body),"text input");
            Assert(w.Accept(body)&&w.shelf.Items.Count==1,"duplicate text");
            var msg=w.shelf.Items.First();
            var extra=w.shelf.Add("https://example.com",false);Assert(extra.Type=="link","link");
            var home=Path.Combine(Shelf.Root,"一日游清单.txt");
            File.WriteAllText(home,"日常测试");
            var paths=new DataObject(DataFormats.FileDrop,new[]{home});Assert(w.Accept(paths),"file input");
            var disk=w.shelf.Items.First();
            w.Love(disk);
            var png=Shelf.Decode("empty.png");
            var img=w.shelf.AddPicture(png,"截图");
            var t=w.shelf.Add("快递取件码  3-12-8062",false);
            w.Store();w.banner.Visibility=Visibility.Collapsed;
            CheckMenu(w.ItemList(img),"menu-photo");
            Snap(w.root,446,642,"full");
            Assert(w.shelf.Items.Count==5,"expected five items");
            TryRemoval(w,msg,disk,img);
            Assert(Package(new List<Piece>{msg,extra},false).GetText()==text+Environment.NewLine+extra.Value,"multi-text");
            Assert(Package(new List<Piece>{disk,img},true).GetFileDropList().Count==2,"multi-file");
            Assert(Package(new List<Piece>{img},false).GetImage()!=null,"bitmap");
            var newShelf=new Shelf();newShelf.Load();Assert(newShelf.Items.Count==5&&newShelf.Items[2].Loved,"restore");
            w.Select(disk);w.Select(img);Snap(w.root,420,572,"selected");
            w.search.Text="取件";Assert(w.Visible().Count()==1,"query");w.ResetFilters();w.onlyFav=true;w.Render();Assert(w.Visible().Count()==1,"star");
            var result=Task.Run(async()=>await LocalOcr.ReadAsync(img.FileName)).GetAwaiter().GetResult();
            Console.WriteLine(result.Replace(Environment.NewLine," / "));
            Assert(result.Contains("文件")||result.Contains("截图"),"local OCR");
            w.ResetFilters();w.Select(img);w.Select(disk);
            DriveRemoval(w,w.ForgetSelected,"confirmed","ok","2 项","无法撤销");
            Assert(File.Exists(home)&&File.ReadAllText(home)=="日常测试"&&!File.Exists(img.FileName),"cleanup guard");
            var reopened=new Shelf();reopened.Load();Assert(reopened.Items.Count==3,"persistence after cleanup");
            w.Love(msg);w.search.Text="取件";
            DriveRemoval(w,w.Clear,"confirmed-clear","ok","清理 2 项","1 项不在当前列表");
            var clean=new Shelf();clean.Load();
            Assert(clean.Items.Count==1&&clean.Items[0].Id==msg.Id&&clean.Items[0].Loved,"clear preserves favorites");
            w.Clear();Assert(!w.busy && w.shelf.Items.Count==1,"nothing to clear");
            Console.WriteLine("PASS "+LocalOcr.Status());return 0;
        }catch(Exception ex){Console.WriteLine(ex.ToString());return 1;}
    }
}
#endif
