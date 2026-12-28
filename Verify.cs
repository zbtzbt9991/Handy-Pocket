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
    static int Verify(){
        try{
            var app=new Application();Shelf.Root=Path.GetFullPath("qa_"+Guid.NewGuid().ToString("N").Substring(0,7));
            var w=new Pocket();w.Opacity=0;w.ShowActivated=false;w.ShowInTaskbar=false;w.Show();w.UpdateLayout();w.Hide();
            Snap(w.root,446,642,"empty");Console.WriteLine("empty layout rendered");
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
            Snap(w.root,446,642,"full");
            Assert(w.shelf.Items.Count==5,"expected five items");
            Assert(Package(new List<Piece>{msg,extra},false).GetText()==text+Environment.NewLine+extra.Value,"multi-text");
            Assert(Package(new List<Piece>{disk,img},true).GetFileDropList().Count==2,"multi-file");
            Assert(Package(new List<Piece>{img},false).GetImage()!=null,"bitmap");
            var newShelf=new Shelf();newShelf.Load();Assert(newShelf.Items.Count==5&&newShelf.Items[2].Loved,"restore");
            w.Select(disk);w.Select(img);Snap(w.root,420,572,"selected");
            w.search.Text="取件";Assert(w.Visible().Count()==1,"query");w.ResetFilters();w.onlyFav=true;w.Render();Assert(w.Visible().Count()==1,"star");
            var result=Task.Run(async()=>await LocalOcr.ReadAsync(img.FileName)).GetAwaiter().GetResult();
            Console.WriteLine(result.Replace(Environment.NewLine," / "));
            Assert(result.Contains("文件")||result.Contains("截图"),"local OCR");
            w.shelf.Forget(new[]{img,disk});
            Assert(File.Exists(home)&&File.ReadAllText(home)=="日常测试"&&!File.Exists(img.FileName),"cleanup guard");
            var reopened=new Shelf();reopened.Load();Assert(reopened.Items.Count==3,"persistence after cleanup");
            Console.WriteLine("PASS "+LocalOcr.Status());return 0;
        }catch(Exception ex){Console.WriteLine(ex.ToString());return 1;}
    }
}
#endif
