using SkiaSharp;

// Zeichnet das Quizzer-Icon (M40) im Stil des Spielbretts: Lederplatte im Eisenrahmen mit Messingschrauben
// wie CellBackground.png, darauf ein gluehendes Fragezeichen in den Glutfarben von Background.png. Jede
// Groesse einzeln gezeichnet, unter 32 px ohne Funken und Koernung. Aufruf: dotnet run --project tools/AppIcon -- <Ausgabeordner>
// Danach <Ausgabeordner>/Quizzer.ico nach Quizzer/Quizzer.ico kopieren; vorschau.png zeigt alle Groessen.
var ziel = args.Length > 0 ? args[0] : "aus";
Directory.CreateDirectory(ziel);

int[] groessen = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256];
var bilder = new List<(int Groesse, byte[] Png)>();

foreach (var g in groessen)
{
    using var flaeche = SKSurface.Create(new SKImageInfo(g, g, SKColorType.Rgba8888, SKAlphaType.Premul));
    Icon.Zeichne(flaeche.Canvas, g);
    using var bild = flaeche.Snapshot();
    using var daten = bild.Encode(SKEncodedImageFormat.Png, 100);
    var png = daten.ToArray();
    File.WriteAllBytes(Path.Combine(ziel, $"icon-{g}.png"), png);
    bilder.Add((g, png));
}

Ico.Schreibe(Path.Combine(ziel, "Quizzer.ico"), bilder);
Vorschau.Schreibe(Path.Combine(ziel, "vorschau.png"), bilder);
Console.WriteLine($"fertig: {bilder.Count} Groessen nach {Path.GetFullPath(ziel)}");

static class Icon
{
    // Im Stil des Spielbretts (M40, 2026-11-29: „orientieren am fantasyhintergrund meines original spiels"):
    // die Zellenplatte aus CellBackground.png - Leder in dunklem Eisenrahmen mit Messingschrauben - und darauf
    // ein glühendes Fragezeichen in den Glutfarben von Background.png. Nachgezeichnet, nicht eingebettet.
    static readonly SKColor Eisen1 = SKColor.Parse("#2B221C");
    static readonly SKColor Eisen2 = SKColor.Parse("#0E0A08");
    static readonly SKColor Leder1 = SKColor.Parse("#7A4A2C");
    static readonly SKColor Leder2 = SKColor.Parse("#2A170E");
    static readonly SKColor Glut1 = SKColor.Parse("#FFF1B0");
    static readonly SKColor Glut2 = SKColor.Parse("#FFA236");
    static readonly SKColor Glut3 = SKColor.Parse("#C2410C");
    static readonly SKColor Funke = SKColor.Parse("#FF8A2A");

    public static void Zeichne(SKCanvas c, int groesse)
    {
        float k = groesse / 256f;
        c.Clear(SKColors.Transparent);
        c.Scale(k);

        Rahmen(c, groesse);
        Platte(c, groesse);

        if (groesse >= 128)
            FerneFragezeichen(c);
        if (groesse >= 32)
            Funken(c, groesse);
        if (groesse >= 64)
            Schrauben(c);

        GluehendesFragezeichen(c, groesse);
    }

    static readonly SKRect Aussen = new(6, 6, 250, 250);
    static readonly SKRect Innen = new(24, 24, 232, 232);

    static void Rahmen(SKCanvas c, int groesse)
    {
        // Dunkles Eisen mit einer hellen Kante oben - wie der Rahmen der Spielfeldzellen.
        var rr = new SKRoundRect(Aussen, 46, 46);
        using var f = new SKPaint { IsAntialias = true };
        f.Shader = SKShader.CreateLinearGradient(new SKPoint(0, 6), new SKPoint(0, 250), [Eisen1, Eisen2], SKShaderTileMode.Clamp);
        c.DrawRoundRect(rr, f);

        if (groesse >= 32)
        {
            using var kante = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 3, Color = SKColor.Parse("#5A4636") };
            c.DrawRoundRect(new SKRoundRect(new SKRect(Aussen.Left + 3, Aussen.Top + 3, Aussen.Right - 3, Aussen.Bottom - 3), 43, 43), kante);
        }
    }

    static void Platte(SKCanvas c, int groesse)
    {
        // Leder, in der Mitte heller - darüber eine feine Körnung, ab 48 px.
        var rr = new SKRoundRect(Innen, 30, 30);
        using (var f = new SKPaint { IsAntialias = true })
        {
            f.Shader = SKShader.CreateRadialGradient(new SKPoint(128, 112), 150, [Leder1, Leder2], SKShaderTileMode.Clamp);
            c.DrawRoundRect(rr, f);
        }

        if (groesse >= 48)
        {
            c.Save();
            c.ClipRoundRect(rr, antialias: true);
            using var korn = new SKPaint { IsAntialias = true, BlendMode = SKBlendMode.Overlay, Color = SKColors.White.WithAlpha(70) };
            korn.Shader = SKShader.CreatePerlinNoiseFractalNoise(0.09f, 0.09f, 4, 7);
            c.DrawRect(Innen, korn);
            c.Restore();
        }

        // Die eingelassene Kante zwischen Platte und Rahmen.
        using var fuge = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = groesse >= 32 ? 5 : 8, Color = SKColor.Parse("#080504") };
        c.DrawRoundRect(rr, fuge);
    }

    static void Schrauben(SKCanvas c)
    {
        // Messingschrauben mit Kreuzschlitz in den Ecken, wie auf den Zellen.
        foreach (var (x, y) in new[] { (40f, 40f), (216f, 40f), (40f, 216f), (216f, 216f) })
        {
            using var kopf = new SKPaint { IsAntialias = true };
            kopf.Shader = SKShader.CreateRadialGradient(new SKPoint(x - 2.5f, y - 2.5f), 10, [SKColor.Parse("#F2DFA8"), SKColor.Parse("#8A6A2C"), SKColor.Parse("#3B2A10")], [0f, 0.55f, 1f], SKShaderTileMode.Clamp);
            c.DrawCircle(x, y, 8.5f, kopf);
            using var schlitz = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.8f, Color = SKColor.Parse("#2A1D0A"), StrokeCap = SKStrokeCap.Round };
            c.DrawLine(x - 4, y - 4, x + 4, y + 4, schlitz);
            c.DrawLine(x - 4, y + 4, x + 4, y - 4, schlitz);
        }
    }

    static void FerneFragezeichen(SKCanvas c)
    {
        // Wie im Hintergrund des Spiels: blasse Fragezeichen in der Platte.
        using var schrift = Schrift();
        using var p = new SKPaint { IsAntialias = true, Color = SKColor.Parse("#E8B48A").WithAlpha(38) };
        foreach (var (x, y, s, w) in new[] { (58f, 92f, 34f, -14f), (190f, 196f, 28f, 12f), (196f, 82f, 22f, 8f) })
        {
            using var font = new SKFont(schrift, s);
            c.Save();
            c.RotateDegrees(w, x, y);
            c.DrawText("?", x, y, SKTextAlign.Center, font, p);
            c.Restore();
        }
    }

    static void Funken(SKCanvas c, int groesse)
    {
        // Glutfunken, die vom Fragezeichen aufsteigen.
        var funken = groesse >= 96
            ? new[] { (76f, 70f, 3.2f), (182f, 58f, 2.6f), (196f, 118f, 2.2f), (64f, 150f, 2.4f), (170f, 178f, 1.8f), (98f, 44f, 1.8f), (150f, 36f, 2.0f) }
            : new[] { (74f, 70f, 5f), (184f, 60f, 4.5f), (196f, 132f, 4f) };
        using var schein = new SKPaint { IsAntialias = true, Color = Funke.WithAlpha(150), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 4) };
        using var kern = new SKPaint { IsAntialias = true, Color = Glut1 };
        foreach (var (x, y, r) in funken)
        {
            c.DrawCircle(x, y, r * 2.2f, schein);
            c.DrawCircle(x, y, r, kern);
        }
    }

    static void GluehendesFragezeichen(SKCanvas c, int groesse)
    {
        using var schrift = Schrift();
        // Unter 32 px größer und ohne Feinheiten - dort trägt nur die Form.
        var hoehe = groesse >= 32 ? 168f : 196f;
        using var font = new SKFont(schrift, hoehe) { Edging = SKFontEdging.Antialias };
        using var pfad = font.GetTextPath("?", new SKPoint(0, 0));
        var b = pfad.Bounds;
        pfad.Transform(SKMatrix.CreateTranslation(128 - b.MidX, 132 - b.MidY));
        var r = pfad.Bounds;

        // Glühen: erst weit und tief orange, dann eng und hell.
        if (groesse >= 32)
        {
            using var weit = new SKPaint { IsAntialias = true, Color = Glut3.WithAlpha(210), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 24) };
            c.DrawPath(pfad, weit);
        }
        using (var gluehen = new SKPaint { IsAntialias = true, Color = Glut2.WithAlpha(groesse >= 32 ? (byte)220 : (byte)110), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, groesse >= 32 ? 10 : 9) })
            c.DrawPath(pfad, gluehen);

        using var f = new SKPaint { IsAntialias = true };
        f.Shader = SKShader.CreateLinearGradient(new SKPoint(0, r.Top), new SKPoint(0, r.Bottom), [Glut1, Glut2, Glut3], [0f, 0.45f, 1f], SKShaderTileMode.Clamp);
        c.DrawPath(pfad, f);

        if (groesse >= 48)
        {
            using var rand = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2.5f, Color = SKColor.Parse("#5A1A05").WithAlpha(200) };
            c.DrawPath(pfad, rand);
        }
    }

    static SKTypeface Schrift()
        => SKTypeface.FromFamilyName("Georgia", SKFontStyleWeight.Bold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright)
           ?? SKTypeface.Default;
}

static class Ico
{
    // ICO mit PNG-Eintraegen (ab Windows Vista fuer alle Groessen zulaessig).
    public static void Schreibe(string pfad, List<(int Groesse, byte[] Png)> bilder)
    {
        using var s = File.Create(pfad);
        using var w = new BinaryWriter(s);
        w.Write((ushort)0);
        w.Write((ushort)1);
        w.Write((ushort)bilder.Count);
        int versatz = 6 + 16 * bilder.Count;
        foreach (var (g, png) in bilder)
        {
            w.Write((byte)(g >= 256 ? 0 : g));
            w.Write((byte)(g >= 256 ? 0 : g));
            w.Write((byte)0);
            w.Write((byte)0);
            w.Write((ushort)1);
            w.Write((ushort)32);
            w.Write(png.Length);
            w.Write(versatz);
            versatz += png.Length;
        }
        foreach (var (_, png) in bilder)
            w.Write(png);
    }
}

static class Vorschau
{
    // Alle Groessen in Originalgroesse auf dunklem und hellem Grund, dazu 16/24/32 achtfach vergroessert.
    public static void Schreibe(string pfad, List<(int Groesse, byte[] Png)> bilder)
    {
        const int B = 1000, H = 870;
        using var flaeche = SKSurface.Create(new SKImageInfo(B, H));
        var c = flaeche.Canvas;
        c.Clear(SKColor.Parse("#202020"));
        using (var hell = new SKPaint { Color = SKColor.Parse("#F3F3F3") })
            c.DrawRect(0, 290, B, 286, hell);

        foreach (var y0 in new[] { 20, 305 })
        {
            float x = 20;
            foreach (var (g, png) in bilder.OrderByDescending(b => b.Groesse))
            {
                using var bild = SKImage.FromEncodedData(png);
                c.DrawImage(bild, x, y0 + (256 - g) / 2f);
                x += g + 18;
            }
        }

        // Unten: 16, 24 und 32 je achtfach, Pixel fuer Pixel, auf gemeinsamer Unterkante.
        float vx = 20;
        foreach (var g in new[] { 16, 24, 32 })
        {
            using var bild = SKImage.FromEncodedData(bilder.First(b => b.Groesse == g).Png);
            var rechteck = new SKRect(vx, 850 - g * 8, vx + g * 8, 850);
            c.DrawImage(bild, rechteck, new SKSamplingOptions(SKFilterMode.Nearest));
            vx += rechteck.Width + 30;
        }

        using var snap = flaeche.Snapshot();
        using var daten = snap.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(pfad, daten.ToArray());
    }
}
