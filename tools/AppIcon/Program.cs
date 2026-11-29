using SkiaSharp;

// Zeichnet das Quizzer-Icon (M40): ein Quiz-Buzzer von der Seite - Kuppel in Okabe-Ito-Orange wie die
// Telefonseite, Kachel dunkel wie die App. Jede Groesse einzeln gezeichnet, unter 32 px ohne Striche
// und Fragezeichen. Aufruf: dotnet run --project tools/AppIcon -- <Ausgabeordner>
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
    static readonly SKColor Kachel1 = SKColor.Parse("#2A2A2A");
    static readonly SKColor Kachel2 = SKColor.Parse("#0F0F0F");
    static readonly SKColor Rand = SKColor.Parse("#3A3A3A");
    static readonly SKColor Hell = SKColor.Parse("#F5F5F5");      // WhiteSmoke wie die Oberflaeche
    static readonly SKColor Orange = SKColor.Parse("#E69F00");    // Okabe-Ito, wie die Telefonseite
    static readonly SKColor OrangeHell = SKColor.Parse("#FFD066");
    static readonly SKColor OrangeDunkel = SKColor.Parse("#B06F00");
    static readonly SKColor Schrift = SKColor.Parse("#161616");

    // Alle Masse auf einer 256er-Flaeche. Sockel oben bei y=176, Kuppel darauf.
    const float Mx = 128, Oben = 176, SockelRx = 92, SockelRy = 22, SockelH = 30, KuppelR = 70;

    public static void Zeichne(SKCanvas c, int groesse)
    {
        float k = groesse / 256f;
        c.Clear(SKColors.Transparent);
        c.Scale(k);

        var kachel = new SKRoundRect(new SKRect(6, 6, 250, 250), 54, 54);
        using (var f = new SKPaint { IsAntialias = true })
        {
            f.Shader = SKShader.CreateLinearGradient(new SKPoint(0, 6), new SKPoint(0, 250), [Kachel1, Kachel2], SKShaderTileMode.Clamp);
            c.DrawRoundRect(kachel, f);
        }
        using (var r = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, Color = Rand, StrokeWidth = Math.Max(4f, 1f / k) })
            c.DrawRoundRect(kachel, r);

        if (groesse >= 32)
            BuzzStriche(c);
        else
        {
            // Ohne Striche stuende der Knopf klein in der unteren Haelfte: mittig setzen und groesser.
            c.Translate(Mx, 128);
            c.Scale(1.17f);
            c.Translate(-Mx, -167);
        }

        Sockel(c);
        Kuppel(c, groesse);
    }

    static void Sockel(SKCanvas c)
    {
        // Zylinder: Mantel mit Licht in der Mitte, oben eine hellere Ellipse.
        using var mantel = new SKPaint { IsAntialias = true };
        mantel.Shader = SKShader.CreateLinearGradient(new SKPoint(Mx - SockelRx, 0), new SKPoint(Mx + SockelRx, 0),
            [SKColor.Parse("#2C2C2C"), SKColor.Parse("#6E6E6E"), SKColor.Parse("#2C2C2C")], [0f, 0.4f, 1f], SKShaderTileMode.Clamp);
        c.DrawOval(new SKRect(Mx - SockelRx, Oben + SockelH - SockelRy, Mx + SockelRx, Oben + SockelH + SockelRy), mantel);
        c.DrawRect(new SKRect(Mx - SockelRx, Oben, Mx + SockelRx, Oben + SockelH), mantel);
        using var deckel = new SKPaint { IsAntialias = true, Color = SKColor.Parse("#808080") };
        c.DrawOval(new SKRect(Mx - SockelRx, Oben - SockelRy, Mx + SockelRx, Oben + SockelRy), deckel);
    }

    static void Kuppel(SKCanvas c, int groesse)
    {
        // Halbkugel auf dem Deckel: oben ein Halbkreis, unten die Deckelellipse etwas kleiner.
        var pfad = new SKPath();
        pfad.AddArc(new SKRect(Mx - KuppelR, Oben - KuppelR, Mx + KuppelR, Oben + KuppelR), 180, 180);
        pfad.ArcTo(new SKRect(Mx - KuppelR, Oben - SockelRy * 0.8f, Mx + KuppelR, Oben + SockelRy * 0.8f), 0, 180, false);
        pfad.Close();
        using var f = new SKPaint { IsAntialias = true };
        f.Shader = SKShader.CreateRadialGradient(new SKPoint(Mx - 26, Oben - 52), KuppelR * 1.5f,
            [OrangeHell, Orange, OrangeDunkel], [0f, 0.5f, 1f], SKShaderTileMode.Clamp);
        c.DrawPath(pfad, f);

        if (groesse >= 32)
        {
            // Glanzlicht links oben.
            using var glanz = new SKPaint { IsAntialias = true, Color = Hell.WithAlpha(150) };
            c.Save();
            c.RotateDegrees(-35, Mx - 34, Oben - 44);
            c.DrawOval(new SKRect(Mx - 50, Oben - 52, Mx - 18, Oben - 36), glanz);
            c.Restore();
        }

        if (groesse >= 40)
        {
            using var schrift = SKTypeface.FromFamilyName("Segoe UI", SKFontStyleWeight.Black, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright)
                ?? SKTypeface.Default;
            using var font = new SKFont(schrift, 74) { Edging = SKFontEdging.Antialias, Subpixel = true };
            using var p = new SKPaint { IsAntialias = true, Color = Schrift };
            font.MeasureText("?", out var grenzen, p);
            c.DrawText("?", Mx + 6 - grenzen.MidX, Oben - 30 - grenzen.MidY, SKTextAlign.Left, font, p);
        }
    }

    static void BuzzStriche(SKCanvas c)
    {
        // Drei kurze Striche ueber der Kuppel: es hat gebuzzert.
        using var s = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round, StrokeWidth = 12, Color = Hell };
        c.DrawLine(Mx, 38, Mx, 66, s);
        c.DrawLine(Mx - 62, 58, Mx - 46, 78, s);
        c.DrawLine(Mx + 62, 58, Mx + 46, 78, s);
    }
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
