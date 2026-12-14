using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// The Quick Starts mark, drawn as vectors and rendered at every size the apps need.
//   dotnet run --project tools/IconGen -- preview <file.png>
//   dotnet run --project tools/IconGen -- apply <repository folder>

var background = new LinearGradientBrush(Rgb("#6366F1"), Rgb("#4338CA"), new Point(0, 0), new Point(1, 1));
var arrow = new SolidColorBrush(Rgb("#34D399"));
background.Freeze();   // used from the rendering thread
arrow.Freeze();

var thread = new Thread(() =>
{
    if (args is ["preview", var file]) Preview(file);
    else if (args is ["apply", var root]) Apply(root);
    else Console.WriteLine("usage: preview <file.png> | apply <repository folder>");
});
thread.SetApartmentState(ApartmentState.STA);
thread.Start();
thread.Join();

static Color Rgb(string hex) => (Color)ColorConverter.ConvertFromString(hex);

// Three app tiles and, top right, a play arrow in place of the fourth. Drawn in a 100 x 100 square.
void Mark(DrawingContext dc, Brush tiles, Brush play)
{
    const double size = 25, gap = 7, left = 21.5, top = 21.5, round = 6.5;
    foreach (var (col, row) in new[] { (0, 0), (0, 1), (1, 1) })
        dc.DrawRoundedRectangle(tiles, null, new Rect(left + col * (size + gap), top + row * (size + gap), size, size), round, round);

    var x = left + size + gap;
    var triangle = new StreamGeometry();
    using (var g = triangle.Open())
    {
        g.BeginFigure(new Point(x + 3, top + 1), isFilled: true, isClosed: true);
        g.LineTo(new Point(x + size + 2, top + size / 2), true, true);
        g.LineTo(new Point(x + 3, top + size - 1), true, true);
    }
    // A round-joined outline in the same colour gives the arrow the soft corners of the tiles.
    dc.DrawGeometry(play, new Pen(play, 5) { LineJoin = PenLineJoin.Round }, triangle);
}

BitmapSource Render(int width, int height, Action<DrawingContext> draw)
{
    var visual = new DrawingVisual();
    using (var dc = visual.RenderOpen()) draw(dc);
    var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
    bitmap.Render(visual);
    return bitmap;
}

// The mark on its background. corner is a fraction of the width; scale shrinks the mark (round and adaptive icons).
BitmapSource Icon(int px, double corner = 0.23, double scale = 1) => Render(px, px, dc =>
{
    dc.DrawRoundedRectangle(background, null, new Rect(0, 0, px, px), px * corner, px * corner);
    Scaled(dc, px, scale, () => Mark(dc, Brushes.White, arrow));
});

void Scaled(DrawingContext dc, int px, double scale, Action draw)
{
    dc.PushTransform(new ScaleTransform(px / 100.0, px / 100.0));
    dc.PushTransform(new ScaleTransform(scale, scale, 50, 50));
    draw();
    dc.Pop();
    dc.Pop();
}

byte[] Png(BitmapSource bitmap)
{
    var encoder = new PngBitmapEncoder();
    encoder.Frames.Add(BitmapFrame.Create(bitmap));
    using var stream = new MemoryStream();
    encoder.Save(stream);
    return stream.ToArray();
}

void Save(string path, BitmapSource bitmap)
{
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllBytes(path, Png(bitmap));
}

FormattedText Text(string text, double size, Brush brush, FontWeight weight) =>
    new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
        new Typeface(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, weight, FontStretches.Normal), size, brush, 1);

void Feature(string path) => Save(path, Render(1024, 500, dc =>
{
    dc.DrawRectangle(new SolidColorBrush(Rgb("#101117")), null, new Rect(0, 0, 1024, 500));
    dc.DrawImage(Icon(240), new Rect(90, 130, 240, 240));
    dc.DrawText(Text("Quick Starts", 82, Brushes.White, FontWeights.Bold), new Point(380, 165));
    dc.DrawText(Text("Start and close your PC's apps from your phone", 29, new SolidColorBrush(Rgb("#A5A9BD")), FontWeights.Normal), new Point(384, 285));
}));

void Preview(string file) => Save(file, Render(900, 520, dc =>
{
    dc.DrawRectangle(new SolidColorBrush(Rgb("#F5F6FA")), null, new Rect(0, 0, 900, 260));
    dc.DrawRectangle(new SolidColorBrush(Rgb("#101117")), null, new Rect(0, 260, 900, 260));
    foreach (var offset in new[] { 0.0, 260.0 })
    {
        dc.DrawImage(Icon(180), new Rect(40, offset + 40, 180, 180));
        dc.DrawImage(Icon(180, corner: 0.5, scale: 0.92), new Rect(260, offset + 40, 180, 180));   // round launcher mask
        double x = 490;
        foreach (var px in new[] { 64, 48, 32, 24, 16 })
        {
            dc.DrawImage(Icon(px), new Rect(x, offset + 130 - px / 2.0, px, px));
            x += px + 32;
        }
    }
}));

// A .ico is a small directory followed by one PNG per size.
void Ico(string path, params int[] sizes)
{
    var images = sizes.Select(s => Png(Icon(s))).ToArray();
    using var file = new BinaryWriter(File.Create(path));
    file.Write((short)0);
    file.Write((short)1);
    file.Write((short)sizes.Length);
    var offset = 6 + 16 * sizes.Length;
    for (var i = 0; i < sizes.Length; i++)
    {
        file.Write((byte)(sizes[i] % 256));
        file.Write((byte)(sizes[i] % 256));
        file.Write((byte)0);
        file.Write((byte)0);
        file.Write((short)1);
        file.Write((short)32);
        file.Write(images[i].Length);
        file.Write(offset);
        offset += images[i].Length;
    }
    foreach (var image in images) file.Write(image);
}

void Apply(string root)
{
    Ico(Path.Combine(root, "pc", "app.ico"), 16, 20, 24, 32, 40, 48, 64, 128, 256);

    var res = Path.Combine(root, "app", "android", "app", "src", "main", "res");
    foreach (var (density, factor) in new[] { ("mdpi", 1.0), ("hdpi", 1.5), ("xhdpi", 2.0), ("xxhdpi", 3.0), ("xxxhdpi", 4.0) })
    {
        var legacy = (int)(48 * factor);
        var layer = (int)(108 * factor);   // adaptive layers: the launcher shows the middle 72 and may mask to a circle
        Save(Path.Combine(res, $"mipmap-{density}", "ic_launcher.png"), Icon(legacy));
        Save(Path.Combine(res, $"mipmap-{density}", "ic_launcher_foreground.png"), Render(layer, layer, dc => Scaled(dc, layer, 0.8, () => Mark(dc, Brushes.White, arrow))));
        Save(Path.Combine(res, $"mipmap-{density}", "ic_launcher_monochrome.png"), Render(layer, layer, dc => Scaled(dc, layer, 0.8, () => Mark(dc, Brushes.White, Brushes.White))));
    }
    Directory.CreateDirectory(Path.Combine(res, "mipmap-anydpi-v26"));
    File.WriteAllText(Path.Combine(res, "mipmap-anydpi-v26", "ic_launcher.xml"), """
        <?xml version="1.0" encoding="utf-8"?>
        <adaptive-icon xmlns:android="http://schemas.android.com/apk/res/android">
            <background android:drawable="@drawable/ic_launcher_background" />
            <foreground android:drawable="@mipmap/ic_launcher_foreground" />
            <monochrome android:drawable="@mipmap/ic_launcher_monochrome" />
        </adaptive-icon>
        """);
    File.WriteAllText(Path.Combine(res, "drawable", "ic_launcher_background.xml"), """
        <?xml version="1.0" encoding="utf-8"?>
        <shape xmlns:android="http://schemas.android.com/apk/res/android">
            <gradient android:angle="315" android:startColor="#6366F1" android:endColor="#4338CA" />
        </shape>
        """);

    Save(Path.Combine(root, "app", "assets", "logo.png"), Icon(256));
    Save(Path.Combine(root, "docs", "play", "icon-512.png"), Icon(512, corner: 0));   // Play rounds it itself
    Feature(Path.Combine(root, "docs", "play", "feature-graphic-1024x500.png"));
    Console.WriteLine("Applied.");
}
