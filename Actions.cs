using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Diagnostics;
using Align=System.Windows.HorizontalAlignment;

internal sealed partial class Pocket{
    void Store(){
        shelf.Save();ResetFilters();
    }
    void Paste(){
        if(busy)return;
        try{
            var input=Clipboard.GetDataObject();
            if(input==null||!Accept(input))Flash("请先复制文字、图片或文件");
        }catch(Exception e){Flash("未收下 · "+e.Message);}
    }
    void Browse(){
        if(busy)return;
        var picker=new Microsoft.Win32.OpenFileDialog{Title="选择要收进兜里的文件",Multiselect=true,CheckFileExists=true};
        if(picker.ShowDialog(this)==true)AddFiles(picker.FileNames);
    }
    void AddFiles(string[] files){
        try{
            var paths=files.Where(x=>!String.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            shelf.Limit(paths.Count(s=>!shelf.Items.Any(i=>!i.Internal&&!i.Text&&String.Equals(i.Value,s,StringComparison.OrdinalIgnoreCase))));
            int n=0;
            foreach(string path in paths.Reverse())if(shelf.Add(path,true)!=null)n++;
            if(n==0){Flash("没有可用的本地文件");return;}
            Store();Flash("收下 "+n+" 项 · 只记位置，不复制原件");
        }catch(Exception ex){Flash("无法收取 · "+ex.Message);}
    }
    bool Accept(IDataObject input){
        if(input.GetDataPresent(DataFormats.FileDrop)){
            var files=input.GetData(DataFormats.FileDrop) as string[];
            if(files!=null&&files.Length>0){AddFiles(files);return true;}
        }
        if(input.GetDataPresent("PNG")){
            var stream=input.GetData("PNG") as Stream;
            if(stream!=null&&stream.CanSeek&&stream.Length>0){
                stream.Position=0;
                var image=BitmapFrame.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                shelf.AddPicture(image,"图片");Store();Flash("图片已收下");return true;
            }
        }
        if(input.GetDataPresent(DataFormats.Bitmap)){
            var img=input.GetData(DataFormats.Bitmap) as BitmapSource;
            if(img!=null){
                if(img.Format==PixelFormats.Bgra32||img.Format==PixelFormats.Pbgra32)
                    img=new FormatConvertedBitmap(img,PixelFormats.Bgr32,null,0);
                shelf.AddPicture(img,"图片");Store();Flash("图片已收下");return true;
            }
        }
        if(input.GetDataPresent(DataFormats.UnicodeText)){
            string s=input.GetData(DataFormats.UnicodeText) as string;
            if(!string.IsNullOrWhiteSpace(s)){
                var item=shelf.Add(s,false);Store();Flash(item.Category+"已收下");return true;
            }
        }
        return false;
    }
    void Over(object sender,DragEventArgs e){
        bool ok=!dragging&&(e.AllowedEffects&DragDropEffects.Copy)!=0&&
            (e.Data.GetDataPresent(DataFormats.FileDrop)||e.Data.GetDataPresent(DataFormats.UnicodeText)||e.Data.GetDataPresent(DataFormats.Bitmap)||e.Data.GetDataPresent("PNG"));
        e.Effects=ok?DragDropEffects.Copy:DragDropEffects.None;Glow(ok);e.Handled=true;
    }
    void DropIn(object sender,DragEventArgs e){
        Glow(false);e.Handled=true;e.Effects=DragDropEffects.None;
        if(dragging||(e.AllowedEffects&DragDropEffects.Copy)==0)return;
        try{if(Accept(e.Data))e.Effects=DragDropEffects.Copy;else Flash("请拖入文件、图片或文字");}
        catch(Exception err){Flash(err.Message);}
    }
    List<Piece> Selected(){return shelf.Items.Where(x=>checkedItems.Contains(x.Id)).ToList();}
    internal static DataObject Package(List<Piece> list,bool drag){
        if(list.Count==0)throw new InvalidOperationException("请先选择内容");
        var obj=new DataObject();
        if(list.All(p=>p.Text)){
            obj.SetText(String.Join(Environment.NewLine,list.Select(p=>p.Value)),TextDataFormat.UnicodeText);
        }else if(list.All(p=>!p.Text)){
            if(list.Any(p=>!p.Available))throw new FileNotFoundException("有源文件暂不可用，请检查路径。");
            if(list.Count==1&&list[0].Internal&&!drag){
                obj.SetImage(Shelf.Decode(list[0].FileName));
                obj.SetData("PNG",new MemoryStream(File.ReadAllBytes(list[0].FileName)));
            }else{
                var files=new StringCollection();files.AddRange(list.Select(p=>p.FileName).ToArray());
                obj.SetFileDropList(files);
                obj.SetData("Preferred DropEffect",new MemoryStream(BitConverter.GetBytes(1)));
            }
        }else throw new InvalidOperationException("请分开选择文件和文字。多份同类内容可以一起复制。");
        return obj;
    }
    void DragOut(Piece item,UIElement source){
        try{
            var list=checkedItems.Contains(item.Id)?Selected():new List<Piece>{item};
            var packet=Package(list,true);
            dragging=true;
            DragDrop.DoDragDrop(source,packet,DragDropEffects.Copy);
        }catch(Exception e){Flash(e.Message);}
        finally{dragging=false;Glow(false);}
    }
    void CopyOne(Piece p){CopySet(new List<Piece>{p});}
    void CopySelection(){CopySet(Selected());}
    void CopySet(List<Piece> list){
        try{
            Clipboard.SetDataObject(Package(list,false),true);
            Flash(list.Count>1?"已复制 "+list.Count+" 项":list[0].Internal?"已复制图片":list[0].Text?"已复制文字":"已复制文件，可直接粘贴");
        }catch(Exception e){Flash(e.Message);}
    }
    void CopyPlain(string s){
        try{if(!String.IsNullOrEmpty(s)){Clipboard.SetText(s);Flash("已复制");}}catch(Exception e){Flash(e.Message);}
    }
    void Stick(Piece p){
        try{
            if(p.Picture&&new FileInfo(p.FileName).Length>128L*1024*1024)throw new Exception("图片过大，无法贴屏");
            var win=new FloatNote(p.Text?p.Value:null,p.Picture?Shelf.Decode(p.FileName):null,p.Text?"随手兜 · 便签":p.Title);
            win.Show();win.Activate();
        }catch(Exception e){Flash(e.Message);}
    }
    void Love(Piece p){
        p.Loved=!p.Loved;
        try{shelf.Save();Render(true);Flash(p.Loved?"已收藏，清理时会保留":"已取消收藏");}
        catch(Exception ex){p.Loved=!p.Loved;Flash(ex.Message);}
    }
    void Reveal(Piece p){
        if(!p.Available){Flash("文件不在原位置，可能已移动或所在磁盘未连接");return;}
        try{Process.Start("explorer.exe","/select,\""+p.FileName+"\"");}catch(Exception ex){Flash(ex.Message);}
    }
    async void ScreenShot(){
        if(busy)return;
        bool show=IsVisible,wasSmall=little!=null&&little.IsVisible;
        try{
            BitmapSource img;
            busy=true;
            try{
                Hide();
                if(wasSmall)little.Hide();
                if(toast!=null)toast.Hide();
                await Task.Delay(165);
                img=await Snip.CaptureAsync();
            }finally{busy=false;}
            if(img==null){if(show)Present();else if(wasSmall)little.Show();return;}
            Present();shelf.AddPicture(img,"截图");Store();Flash("截图已收下 · 点文字图标提取内容");
        }catch(Exception ex){Present();Flash("截图失败 · "+ex.Message);}
    }
    async void Recognize(Piece p){
        if(working){Flash("上一张图片还在识别");return;}
        if(!p.Available){Flash("找不到原图");return;}
        working=true;
        try{
            Flash("正在本机提取文字…");
            string text=await LocalOcr.ReadAsync(p.FileName);
            if(!shelf.Items.Contains(p))return;
            if(String.IsNullOrWhiteSpace(text)){Flash("没有识别到文字，试试放大区域后再截取");return;}
            if(text.Length>120000){Flash("识别结果过长，请分两次截取");return;}
            p.OCR=text;shelf.Save();banner.Visibility=Visibility.Collapsed;
            if(IsVisible&&!busy)Editor(text,null,"识别结果 · 请核对");
        }catch(Exception e){Flash("无法识别 · "+e.Message);}
        finally{working=false;}
    }
    ContextMenu ItemList(Piece p){
        var m=PocketMenus.Create(202);
        PocketMenus.Add(m,"选择此项","select",()=>Select(p),tick:checkedItems.Contains(p.Id));
        PocketMenus.Add(m,p.Loved?"取消收藏":"收藏","star",()=>Love(p));
        PocketMenus.Line(m);
        if(p.Text)PocketMenus.Add(m,"查看或编辑","note",()=>Editor(p.Value,p));
        if(p.Text||p.Picture)PocketMenus.Add(m,"贴在屏幕上","pin",()=>Stick(p));
        if(p.Picture){
            PocketMenus.Add(m,"提取文字","ocr",()=>Recognize(p));
            if(!String.IsNullOrWhiteSpace(p.OCR))PocketMenus.Add(m,"查看已识别的文字","text",()=>Editor(p.OCR,null,"识别结果 · 请核对"));
            PocketMenus.Add(m,"复制图像像素","copy",()=>{try{Clipboard.SetImage(Shelf.Decode(p.FileName));Flash("已复制图片");}catch(Exception e){Flash(e.Message);}});
        }
        if(!p.Text){
            if(p.Picture)PocketMenus.Line(m);
            PocketMenus.Add(m,"在文件夹中显示","folder",()=>Reveal(p));
            PocketMenus.Add(m,"复制完整路径","link",()=>CopyPlain(p.FileName));
            if(p.Internal)PocketMenus.Add(m,"另存图片","save",()=>SavePhoto(p));
        }
        PocketMenus.Line(m);
        PocketMenus.Add(m,"移出随手兜","trash",()=>Forget(new List<Piece>{p}),danger:true);
        return m;
    }
    void Actions(Piece p,Button anchor=null){
        var m=ItemList(p);
        if(anchor!=null)PocketMenus.Open(m,anchor);
        else {m.PlacementTarget=this;m.IsOpen=true;}
    }
    void SavePhoto(Piece p){
        var dialog=new Microsoft.Win32.SaveFileDialog{Title="另存图片",Filter="PNG 图片|*.png",FileName="随手兜_"+p.Id.Substring(0,15)+".png",OverwritePrompt=true};
        if(dialog.ShowDialog(this)==true){
            try{File.Copy(p.FileName,dialog.FileName,true);Flash("图片已保存");}catch(Exception e){Flash(e.Message);}
        }
    }
    void ForgetSelected(){Forget(Selected());}
    void Clear(){Forget(shelf.Items.Where(p=>!p.Loved).ToList(),true);}
    void Forget(List<Piece> list,bool clear=false){
        if(busy||closing)return;
        if(!list.Any()){Flash("没有可清理的内容");return;}
        int hidden=clear ? list.Except(Visible()).Count() : 0;
        var dialog=new RemovalDialog(this,list,clear,hidden);
        var shade=new Border{Background=U.B(RemovalDialog.Scrim)};
        busy=true;
        root.Children.Add(shade);
        try{
            if(dialog.ShowDialog()!=true)return;
        }finally{
            root.Children.Remove(shade);
            busy=false;
        }
        try{shelf.Forget(list);foreach(var p in list)thumbs.Remove(p.Id);Flash((clear?"已清理 ":"已移出 ")+list.Count+" 项");}
        catch(Exception e){Flash("部分操作未完成 · "+e.Message);}
        checkedItems.Clear();Render();
    }
    void Editor(string value,Piece current,string label=null){
        var w=new Window{Title=label??(current==null?"新便签":"编辑文字"),Width=420,Height=345,MinWidth=344,MinHeight=245,Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false};
        U.Decorate(w);
        var area=new TextBox{Text=value??"",FontSize=15,TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,AcceptsTab=true,Padding=new Thickness(11),Background=U.B(U.White),Foreground=U.B(U.Ink),BorderThickness=new Thickness(0),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxLength=120000};
        PocketMenus.ForText(area);
        var dock=new DockPanel{Margin=new Thickness(14)};
        var box=U.Box(area,U.White,10,U.Line,3);
        Action save=()=>{
            if(String.IsNullOrWhiteSpace(area.Text)){area.Focus();return;}
            try{
                if(current==null)shelf.Add(area.Text,false);
                else{
                    Uri url;current.Type=Uri.TryCreate(area.Text.Trim(),UriKind.Absolute,out url)&&(url.Scheme=="http"||url.Scheme=="https")?"link":"text";
                    current.Value=area.Text;current.Stamp=DateTime.UtcNow.Ticks;shelf.Items.Remove(current);shelf.Items.Insert(0,current);
                }
                Store();w.Close();Flash("已放进随手兜");
            }catch(Exception e){MessageBox.Show(w,e.Message);}
        };
        var cp=U.Label("copy","复制","复制全部",()=>{if(String.IsNullOrEmpty(area.Text))return;try{Clipboard.SetText(area.Text);w.Close();Flash("已复制文字");}catch(Exception ex){MessageBox.Show(w,ex.Message);}},U.Blue);
        var sticky=U.Label("pin","贴屏","仅贴在屏幕上",()=>{if(String.IsNullOrWhiteSpace(area.Text))return;new FloatNote(area.Text,null,"随手兜 · 便签").Show();w.Close();});
        var yes=U.Label("check",current==null?"收进兜里":"保存","Ctrl + Enter",save,U.White,U.Blue,U.White);
        var row=U.Margin(U.Dock(U.H(cp,U.Margin(sticky,7)),yes,null),0,12);
        DockPanel.SetDock(row,Dock.Bottom);dock.Children.Add(row);dock.Children.Add(box);w.Content=dock;
        w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;w.Close();}if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;save();}};
        w.Loaded+=delegate{area.Focus();area.CaretIndex=area.Text.Length;};
        busy=true;try{w.ShowDialog();}finally{busy=false;}
    }
}
