using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Windows.Data.Pdf;
using Windows.Storage.Streams;

// Keep WinRT projections isolated so index previews still work without the PDF renderer.
internal static class PdfPageView
{
    [System.Runtime.InteropServices.DllImport("d3d11.dll")]
    static extern int D3D11CreateDevice(IntPtr adapter, int driver, IntPtr software, uint flags,
        IntPtr levels, uint levelCount, uint sdk, out IntPtr device, out int featureLevel, IntPtr context);

    // Keep one graphics device alive until process teardown. Releasing the last D3D
    // reference before WinRT finishes shutting down can crash the Intel display driver.
    // The OS reclaims this process-lifetime handle. Never allocate one per page.
    static readonly Lazy<IntPtr> Graphics = new Lazy<IntPtr>(() => {
        const int hardware = 1;
        const uint bgraSupport = 0x20, sdk = 7;
        IntPtr device;
        int level;
        int result = D3D11CreateDevice(IntPtr.Zero, hardware, IntPtr.Zero, bgraSupport,
            IntPtr.Zero, 0, sdk, out device, out level, IntPtr.Zero);
        return result < 0 ? IntPtr.Zero : device;
    });

    // A positive width renders a small thumbnail of that many pixels across.
    internal static async Task<Tuple<BitmapSource,int>> Render(byte[] bytes, int number, int width = 0)
    {
        // WinRT also supports software rendering on machines without a hardware device.
        _ = Graphics.Value;
        using (var input = new MemoryStream(bytes, false))
        using (var source = input.AsRandomAccessStream())
        using (var output = new InMemoryRandomAccessStream()) {
            var document = await PdfDocument.LoadFromStreamAsync(source);
            using (var page = document.GetPage((uint)(number - 1))) {
                double scale = width > 0 ? Math.Min(width / page.Size.Width, 2.0 * width / page.Size.Height) :
                    Math.Min(1200 / page.Size.Width, 1800 / page.Size.Height);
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
