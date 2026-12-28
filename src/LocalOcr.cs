using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

public static class LocalOcr
{
    // WinRT inserts a word separator between individual Han characters.
    // Remove these separators without joining English words or numbers.
    private static readonly Regex CjkSpaces = new Regex(
        @"(?<=[\u3400-\u9fff\u3000-\u303f\uff01-\uff65]) +(?=[\u3400-\u9fff\u3000-\u303f\uff01-\uff65])");

    // .NET Framework's AsTask overloads target the optional Windows SDK union
    // metadata. Use the OS WinRT completion callback directly instead.
    private static Task<T> AwaitOperation<T>(IAsyncOperation<T> operation)
    {
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        operation.Completed = (op, status) =>
        {
            try
            {
                if (status == AsyncStatus.Canceled) completion.TrySetCanceled();
                else completion.TrySetResult(op.GetResults());
            }
            catch (Exception e) { completion.TrySetException(e); }
        };
        return completion.Task;
    }

    // The simplified Chinese Windows recognizer also handles Latin text.
    private static OcrEngine Engine()
    {
        var languages = OcrEngine.AvailableRecognizerLanguages;
        var preferred = languages.FirstOrDefault(l =>
            l.LanguageTag.StartsWith("zh-Hans", StringComparison.OrdinalIgnoreCase) ||
            l.LanguageTag.Equals("zh-CN", StringComparison.OrdinalIgnoreCase));
        var engine = preferred == null ? null : OcrEngine.TryCreateFromLanguage(preferred);
        return engine ?? OcrEngine.TryCreateFromUserProfileLanguages() ??
            (languages.Count == 0 ? null : OcrEngine.TryCreateFromLanguage(languages[0]));
    }

    public static string Status()
    {
        try
        {
            var engine = Engine();
            return engine == null ? "未安装 Windows 文字识别语言" :
                "本机识别 · " + engine.RecognizerLanguage.DisplayName;
        }
        catch (Exception) { return "Windows 文字识别不可用"; }
    }

    public static async Task<string> ReadAsync(string absolutePngPath)
    {
        if (String.IsNullOrWhiteSpace(absolutePngPath) || !Path.IsPathRooted(absolutePngPath))
            throw new ArgumentException("请提供图像的完整路径。");
        var engine = Engine();
        if (engine == null) throw new InvalidOperationException("未安装 Windows 文字识别语言。");
        using (var stream = new InMemoryRandomAccessStream())
        {
            // Use a normal read-only handle. No shell broker or file association is needed.
            using (var input = new FileStream(absolutePngPath, FileMode.Open, FileAccess.Read,
                FileShare.Read | FileShare.Delete, 65536, true))
            using (var writer = new DataWriter(stream))
            {
                if (input.Length <= 0 || input.Length > 128L * 1024 * 1024)
                    throw new InvalidDataException("请使用不超过 128 MB 的非空图像。");
                byte[] data = new byte[(int)input.Length];
                for (int offset = 0; offset < data.Length; )
                {
                    int n = await input.ReadAsync(data, offset, data.Length - offset).ConfigureAwait(false);
                    if (n == 0) throw new EndOfStreamException("图像尚未写入完成。");
                    offset += n;
                }
                writer.WriteBytes(data);
                await AwaitOperation(writer.StoreAsync()).ConfigureAwait(false);
                writer.DetachStream();
            }
            stream.Seek(0);
            var decoder = await AwaitOperation(BitmapDecoder.CreateAsync(stream)).ConfigureAwait(false);
            double w = decoder.PixelWidth, h = decoder.PixelHeight;
            if (w < 1 || h < 1) throw new InvalidDataException("图像尺寸无效。");
            // Limit temporary pixel memory on long screenshots and high-DPI monitors.
            double scale = Math.Min(1.0, Math.Min(OcrEngine.MaxImageDimension / Math.Max(w, h),
                                                Math.Sqrt(16000000.0 / (w * h))));
            var transform = new BitmapTransform();
            if (scale < 1)
            {
                transform.ScaledWidth = (uint)Math.Max(1, Math.Floor(w * scale));
                transform.ScaledHeight = (uint)Math.Max(1, Math.Floor(h * scale));
            }
            using (var bitmap = await AwaitOperation(decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8,
                BitmapAlphaMode.Ignore, transform, ExifOrientationMode.IgnoreExifOrientation,
                ColorManagementMode.DoNotColorManage)).ConfigureAwait(false))
            {
                var result = await AwaitOperation(engine.RecognizeAsync(bitmap)).ConfigureAwait(false);
                return String.Join(Environment.NewLine,
                    result.Lines.Select(line => CjkSpaces.Replace(line.Text, ""))).Trim();
            }
        }
    }
}
