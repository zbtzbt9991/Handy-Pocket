using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Media.Imaging;
public sealed class Piece {
    public string Type, Value, Id;
    public long Stamp;
    public bool Loved;
    public string OCR;
    [ScriptIgnore] public bool Text { get { return Type=="text" || Type=="link"; } }
    [ScriptIgnore] public bool Internal { get { return Type=="clip"; } }
    [ScriptIgnore] public bool Picture { get { return Type=="picture" || Internal; } }
    [ScriptIgnore] public string FileName { get { return Internal ? Path.Combine(Shelf.Photos,Id+".png"):Value; } }
    [ScriptIgnore] public string Title { get {
        if(Text) return Value.Trim().Split(new[]{'\r','\n'},2)[0].Trim();
        if(Internal)return Value;
        var s=Path.GetFileName(Value.TrimEnd('\\'));return String.IsNullOrEmpty(s)?Value:s;
    } }
    [ScriptIgnore] public string Category {get {
        switch(Type){case "text":return "文字";case "folder":return "文件夹";case "clip":case "picture":return "图片";case "link":return "链接";default:return "文件";}
    }}
    [ScriptIgnore] public string Time { get {
        DateTime d=new DateTime(Stamp,DateTimeKind.Utc).ToLocalTime();
        return d.ToString(d.Date==DateTime.Today?"HH:mm":"MM/dd HH:mm");
    } }
    [ScriptIgnore] public bool Available { get {return Text || (Type=="folder"?Directory.Exists(FileName):File.Exists(FileName));} }
    [ScriptIgnore] public string Hint { get {
        if(Text)return Category+"  ·  "+Value.Length+" 字  ·  "+Time;
        if(!Available)return "源文件暂不可用";
        if(Internal)return "图片  ·  "+Time;
        return Category+"  ·  "+Path.GetDirectoryName(Value);
    }}
}
internal sealed class Shelf {
    internal static string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Suishoudou");
    internal static string Photos {get{return Path.Combine(Root,"Images");}}
    static string FilePath {get{return Path.Combine(Root,"shelf.json");}}
    public List<Piece> Items=new List<Piece>();
    static JavaScriptSerializer Serializer(){return new JavaScriptSerializer{MaxJsonLength=42*1024*1024,RecursionLimit=10};}
    public void Load(){
        if(!File.Exists(FilePath))return;
        var obj=Serializer().Deserialize<List<Piece>>(File.ReadAllText(FilePath,Encoding.UTF8));
        if(obj==null || obj.Any(i=>i==null || String.IsNullOrEmpty(i.Value) || String.IsNullOrEmpty(i.Id) || !Regex.IsMatch(i.Id,@"\A[0-9a-f_]{16,54}\z") || i.Stamp<=0 || i.Stamp>DateTime.MaxValue.Ticks ||
        !new[]{"text","link","file","folder","clip","picture"}.Contains(i.Type)))throw new InvalidDataException("收纳记录不完整");
        Items=obj;
    }
    public void Save(){
        string json=Serializer().Serialize(Items);
        Directory.CreateDirectory(Root);
        string tmp=FilePath+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllText(tmp,json,new UTF8Encoding(false));
            if(File.Exists(FilePath)) File.Replace(tmp,FilePath,null);
            else File.Move(tmp,FilePath);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    static string NewId(){return DateTime.Now.ToString("yyyyMMdd_HHmmss_")+Guid.NewGuid().ToString("N").Substring(0,8);}
    public void Limit(int n){if(Items.Count+n>500)throw new InvalidOperationException("最多暂存 500 项，请先移除不再需要的内容。");}
    public Piece Add(string value,bool path){
        if(string.IsNullOrWhiteSpace(value))return null;
        if(!path&&value.Length>120000)throw new InvalidOperationException("单条文字请控制在 12 万字以内。");
        var old=Items.FirstOrDefault(i=>path?(!i.Text&&!i.Internal&&String.Equals(i.Value,value,StringComparison.OrdinalIgnoreCase)):i.Text&&i.Value==value);
        if(old!=null){Items.Remove(old);old.Stamp=DateTime.UtcNow.Ticks;Items.Insert(0,old);return old;}
        Limit(1);
        string type;
        if(path){
            if(Directory.Exists(value))type="folder";
            else if(!File.Exists(value))return null;
            else type=Regex.IsMatch(Path.GetExtension(value),@"\A\.(png|jpg|jpeg|bmp|gif|tiff|tif|jfif)\z",RegexOptions.IgnoreCase)?"picture":"file";
        }else{
            Uri uri;
            type=Uri.TryCreate(value.Trim(),UriKind.Absolute,out uri)&&(uri.Scheme=="http"||uri.Scheme=="https")?"link":"text";
        }
        var p=new Piece{Id=NewId(),Type=type,Value=value,Stamp=DateTime.UtcNow.Ticks};
        Items.Insert(0,p);return p;
    }
    public Piece AddPicture(BitmapSource image,string label){
        Limit(1);
        if(image.PixelWidth*(long)image.PixelHeight>45000000)throw new ArgumentException("图片过大，请拖入原始文件。");
        Directory.CreateDirectory(Photos);
        var p=new Piece{Id=NewId(),Type="clip",Value=label+"  "+image.PixelWidth+" × "+image.PixelHeight,Stamp=DateTime.UtcNow.Ticks};
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(image));
        using(var file=new FileStream(p.FileName,FileMode.CreateNew,FileAccess.Write,FileShare.None))enc.Save(file);
        Items.Insert(0,p);return p;
    }
    public void Forget(IEnumerable<Piece> values){
        var before=Items.ToList();var list=values.ToList();
        Items.RemoveAll(i=>list.Contains(i));
        try{Save();}catch{Items=before;throw;}
        foreach(var p in list.Where(x=>x.Internal && !Items.Any(b=>b.Id==x.Id))){
            // Only generated PNGs inside this app's private folder. User file links are never removed.
            if(!Regex.IsMatch(p.Id,@"\A\d{8}_\d{6}_[0-9a-f]{8}\z"))continue;
            if((new DirectoryInfo(Photos).Attributes&FileAttributes.ReparsePoint)!=0)continue;
            if(File.Exists(p.FileName))File.Delete(p.FileName);
        }
    }
    public static BitmapSource Decode(string path,int width=0){
        using(var s=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            var img=new BitmapImage();img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;
            if(width>0)img.DecodePixelWidth=width;img.StreamSource=s;img.EndInit();img.Freeze();return img;
        }
    }
}
