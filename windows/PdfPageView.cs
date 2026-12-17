using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Windows.Data.Pdf;
using Windows.Storage.Streams;

// Keep WinRT projections isolated so index previews still work without the PDF renderer.
internal static class PdfPageView
{
    internal static async Task<Tuple<BitmapSource,int>> Render(byte[] bytes, int number)
    {
        using (var input = new MemoryStream(bytes, false))
        using (var source = input.AsRandomAccessStream())
        using (var output = new InMemoryRandomAccessStream()) {
            var document = await PdfDocument.LoadFromStreamAsync(source);
            using (var page = document.GetPage((uint)(number - 1))) {
                double scale = Math.Min(1200 / page.Size.Width, 1800 / page.Size.Height);
                await page.RenderToStreamAsync(output, new PdfPageRenderOptions {
                    DestinationWidth = (uint)Math.Max(1, page.Size.Width * scale),
                    DestinationHeight = (uint)Math.Max(1, page.Size.Height * scale)
                });
                output.Seek(0);
                using (var png = output.AsStreamForRead()) {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.StreamSource = png;
                    bitmap.EndInit();
                    bitmap.Freeze();
                    return Tuple.Create<BitmapSource,int>(bitmap, (int)document.PageCount);
                }
            }
        }
    }
}
