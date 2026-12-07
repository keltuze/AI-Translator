using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace control_center;

public class OcrBlockItem
{
    public string OriginalText { get; set; } = "";
    public string TranslatedText { get; set; } = "";
    public Rectangle Rect { get; set; }
    public Color BgColor { get; set; } = Color.FromArgb(240, 24, 26, 32);
    public Color FgColor { get; set; } = Color.White;
    public bool IsSingleLine { get; set; } = false;
}

public static class OcrHelper
{
    private static OcrEngine? _engineEn;
    private static OcrEngine? _engineRu;
    private static bool _initialized;

    public static void EnsureInitialized()
    {
        if (_initialized) return;
        _initialized = true;
        try { _engineEn = OcrEngine.TryCreateFromLanguage(new Language("en-US")); } catch { }
        try { _engineRu = OcrEngine.TryCreateFromLanguage(new Language("ru")); } catch { }
    }

    public static async Task<string> RecognizeTextAsync(Bitmap bmp, string preferredLang = "auto")
    {
        try
        {
            EnsureInitialized();
            if (bmp == null) return string.Empty;

            OcrEngine? primary = null;
            OcrEngine? secondary = null;

            if (preferredLang.StartsWith("ru", StringComparison.OrdinalIgnoreCase))
            {
                primary = _engineRu ?? _engineEn;
                secondary = _engineEn;
            }
            else
            {
                primary = _engineEn ?? _engineRu;
                secondary = _engineRu;
            }

            if (primary == null) return string.Empty;

            using var softwareBmp = await ConvertBitmapToSoftwareBitmapAsync(bmp);
            var ocrResult = await primary.RecognizeAsync(softwareBmp);

            if ((ocrResult == null || ocrResult.Lines.Count == 0) && secondary != null && secondary != primary)
            {
                ocrResult = await secondary.RecognizeAsync(softwareBmp);
            }

            if (ocrResult == null || ocrResult.Lines == null || ocrResult.Lines.Count == 0)
                return string.Empty;

            var sb = new StringBuilder();
            for (int i = 0; i < ocrResult.Lines.Count; i++)
            {
                var line = ocrResult.Lines[i];
                string text = line.Text.Trim();
                if (string.IsNullOrEmpty(text)) continue;

                if (i > 0)
                {
                    var prevLine = ocrResult.Lines[i - 1];
                    if (prevLine.Words.Count > 0 && line.Words.Count > 0)
                    {
                        var prevWord = prevLine.Words[^1];
                        var currWord = line.Words[0];
                        double yGap = currWord.BoundingRect.Y - (prevWord.BoundingRect.Y + prevWord.BoundingRect.Height);
                        double lineHeight = prevWord.BoundingRect.Height;

                        if (yGap > lineHeight * 1.3)
                        {
                            sb.AppendLine();
                            sb.AppendLine();
                        }
                        else if (prevLine.Text.EndsWith("-"))
                        {
                            sb.Length--;
                        }
                        else
                        {
                            sb.Append(" ");
                        }
                    }
                    else
                    {
                        sb.Append(" ");
                    }
                }
                sb.Append(text);
            }

            return sb.ToString().Trim();
        }
        catch
        {
            return string.Empty;
        }
    }

    public static async Task<(Bitmap? translatedBmp, string originalText, string translatedText)> TranslateImageOverlayAsync(
        Bitmap originalBmp,
        string preferredLang,
        Func<string, Task<string>> translateFunc)
    {
        Bitmap? resultBmp = null;
        try
        {
            EnsureInitialized();
            if (originalBmp == null) return (null, "", "");

            OcrEngine? primary = preferredLang.StartsWith("ru", StringComparison.OrdinalIgnoreCase)
                ? (_engineRu ?? _engineEn)
                : (_engineEn ?? _engineRu);
            OcrEngine? secondary = primary == _engineEn ? _engineRu : _engineEn;

            if (primary == null) return (null, "", "");

            using var softwareBmp = await ConvertBitmapToSoftwareBitmapAsync(originalBmp);
            var ocrResult = await primary.RecognizeAsync(softwareBmp);

            if ((ocrResult == null || ocrResult.Lines.Count == 0) && secondary != null && secondary != primary)
            {
                ocrResult = await secondary.RecognizeAsync(softwareBmp);
            }

            if (ocrResult == null || ocrResult.Lines == null || ocrResult.Lines.Count == 0)
                return (null, "", "");

            // 1. Collect raw lines with bounding boxes
            var rawLines = new List<(string text, Rectangle rect)>();
            foreach (var l in ocrResult.Lines)
            {
                if (string.IsNullOrWhiteSpace(l.Text) || l.Words.Count == 0) continue;
                int x1 = (int)l.Words.Min(w => w.BoundingRect.X);
                int y1 = (int)l.Words.Min(w => w.BoundingRect.Y);
                int x2 = (int)l.Words.Max(w => w.BoundingRect.X + w.BoundingRect.Width);
                int y2 = (int)l.Words.Max(w => w.BoundingRect.Y + w.BoundingRect.Height);
                rawLines.Add((l.Text.Trim(), new Rectangle(x1, y1, Math.Max(1, x2 - x1), Math.Max(1, y2 - y1))));
            }

            if (rawLines.Count == 0) return (null, "", "");

            // 2. Group close lines into coherent paragraph blocks
            var blocks = new List<OcrBlockItem>();
            var curText = new StringBuilder(rawLines[0].text);
            var curRect = rawLines[0].rect;
            int countInGroup = 1;

            for (int i = 1; i < rawLines.Count; i++)
            {
                var prevRect = rawLines[i - 1].rect;
                var thisRect = rawLines[i].rect;
                double yGap = thisRect.Y - prevRect.Bottom;
                double avgH = (prevRect.Height + thisRect.Height) / 2.0;

                bool isCloseVertical = yGap >= -4 && yGap <= avgH * 1.5;
                bool overlapsHorizontal = Math.Max(curRect.Left, thisRect.Left) < Math.Min(curRect.Right, thisRect.Right) + 30;

                if (isCloseVertical && overlapsHorizontal)
                {
                    if (rawLines[i - 1].text.EndsWith("-"))
                        curText.Length--;
                    else
                        curText.Append(" ");

                    curText.Append(rawLines[i].text);
                    curRect = Rectangle.Union(curRect, thisRect);
                    countInGroup++;
                }
                else
                {
                    blocks.Add(new OcrBlockItem
                    {
                        OriginalText = curText.ToString(),
                        Rect = curRect,
                        IsSingleLine = countInGroup == 1
                    });

                    curText = new StringBuilder(rawLines[i].text);
                    curRect = rawLines[i].rect;
                    countInGroup = 1;
                }
            }

            blocks.Add(new OcrBlockItem
            {
                OriginalText = curText.ToString(),
                Rect = curRect,
                IsSingleLine = countInGroup == 1
            });

            // 3. Sample colors & translate each block
            var fullOrigSb = new StringBuilder();
            var fullTransSb = new StringBuilder();

            foreach (var b in blocks)
            {
                b.BgColor = SampleBgColor(originalBmp, b.Rect);
                double brightness = (b.BgColor.R * 0.299 + b.BgColor.G * 0.587 + b.BgColor.B * 0.114);
                b.FgColor = brightness > 128 ? Color.FromArgb(20, 20, 25) : Color.FromArgb(248, 248, 252);

                try
                {
                    b.TranslatedText = await translateFunc(b.OriginalText);
                }
                catch
                {
                    b.TranslatedText = b.OriginalText;
                }

                fullOrigSb.AppendLine(b.OriginalText);
                fullTransSb.AppendLine(b.TranslatedText);
            }

            // 4. Render overlay copy of the bitmap
            resultBmp = new Bitmap(originalBmp.Width, originalBmp.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(resultBmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

                g.DrawImage(originalBmp, 0, 0, originalBmp.Width, originalBmp.Height);

                foreach (var b in blocks)
                {
                    if (string.IsNullOrWhiteSpace(b.TranslatedText)) continue;

                    var rect = b.Rect;
                    int padX = Math.Max(2, (int)(rect.Height * 0.08f));
                    int padY = Math.Max(2, (int)(rect.Height * 0.06f));

                    int drawX = Math.Max(0, rect.X - padX);
                    int drawY = Math.Max(0, rect.Y - padY);
                    var drawRect = new Rectangle(
                        drawX,
                        drawY,
                        Math.Max(1, Math.Min(originalBmp.Width - drawX, rect.Width + padX * 2)),
                        Math.Max(1, Math.Min(originalBmp.Height - drawY, rect.Height + padY * 2))
                    );

                    using (var brushBg = new SolidBrush(b.BgColor))
                    {
                        using var path = GetRoundedRect(drawRect, 3);
                        g.FillPath(brushBg, path);
                    }

                    using var brushFg = new SolidBrush(b.FgColor);

                    if (b.IsSingleLine)
                    {
                        float fontSize = Math.Max(8f, drawRect.Height * 0.65f);
                        Font font = new Font("Segoe UI", fontSize, FontStyle.Bold);
                        var size = g.MeasureString(b.TranslatedText, font);
                        while (size.Width > drawRect.Width && fontSize > 7.5f)
                        {
                            fontSize -= 0.5f;
                            font.Dispose();
                            font = new Font("Segoe UI", fontSize, FontStyle.Bold);
                            size = g.MeasureString(b.TranslatedText, font);
                        }

                        using var sf = new StringFormat
                        {
                            Alignment = StringAlignment.Center,
                            LineAlignment = StringAlignment.Center,
                            Trimming = StringTrimming.EllipsisCharacter
                        };
                        g.DrawString(b.TranslatedText, font, brushFg, drawRect, sf);
                        font.Dispose();
                    }
                    else
                    {
                        // Paragraph block with word wrap
                        float fontSize = Math.Max(8.5f, Math.Min(14f, (float)Math.Sqrt((drawRect.Width * drawRect.Height) / (b.TranslatedText.Length * 1.5))));
                        Font font = new Font("Segoe UI", fontSize, FontStyle.Regular);
                        using var sf = new StringFormat
                        {
                            Alignment = StringAlignment.Near,
                            LineAlignment = StringAlignment.Near,
                            Trimming = StringTrimming.EllipsisWord
                        };

                        var size = g.MeasureString(b.TranslatedText, font, drawRect.Width, sf);
                        while (size.Height > drawRect.Height && fontSize > 7.5f)
                        {
                            fontSize -= 0.5f;
                            font.Dispose();
                            font = new Font("Segoe UI", fontSize, FontStyle.Regular);
                            size = g.MeasureString(b.TranslatedText, font, drawRect.Width, sf);
                        }

                        g.DrawString(b.TranslatedText, font, brushFg, drawRect, sf);
                        font.Dispose();
                    }
                }
            }

            return (resultBmp, fullOrigSb.ToString().Trim(), fullTransSb.ToString().Trim());
        }
        catch
        {
            resultBmp?.Dispose();
            return (null, "", "");
        }
    }

    private static async Task<SoftwareBitmap> ConvertBitmapToSoftwareBitmapAsync(Bitmap bmp)
    {
        using var ms = new MemoryStream();
        bmp.Save(ms, ImageFormat.Bmp);
        ms.Position = 0;

        using var ras = ms.AsRandomAccessStream();
        var decoder = await BitmapDecoder.CreateAsync(ras);
        return await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
    }

    private static Color SampleBgColor(Bitmap bmp, Rectangle rect)
    {
        try
        {
            long r = 0, g = 0, b = 0;
            int count = 0;
            void S(int x, int y)
            {
                if (x >= 0 && x < bmp.Width && y >= 0 && y < bmp.Height)
                {
                    var p = bmp.GetPixel(x, y);
                    r += p.R; g += p.G; b += p.B; count++;
                }
            }
            int top = rect.Top - 2;
            int bot = rect.Bottom + 2;
            int left = rect.Left - 2;
            int right = rect.Right + 2;
            int midY = rect.Top + rect.Height / 2;

            S(left, top);
            S(right, top);
            S(left, bot);
            S(right, bot);
            S(left, midY);
            S(right, midY);

            if (count > 0)
                return Color.FromArgb(245, (int)(r / count), (int)(g / count), (int)(b / count));
        }
        catch { }
        return Color.FromArgb(245, 24, 26, 32);
    }

    private static GraphicsPath GetRoundedRect(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        int maxRadius = Math.Min(bounds.Width, bounds.Height) / 2;
        int effectiveRadius = Math.Min(radius, maxRadius);
        if (effectiveRadius <= 0)
        {
            path.AddRectangle(bounds);
            return path;
        }

        int diameter = effectiveRadius * 2;
        var arc = new Rectangle(bounds.Location, new Size(diameter, diameter));
        path.AddArc(arc, 180, 90);
        arc.X = bounds.Right - diameter;
        path.AddArc(arc, 270, 90);
        arc.Y = bounds.Bottom - diameter;
        path.AddArc(arc, 0, 90);
        arc.X = bounds.Left;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }
}
