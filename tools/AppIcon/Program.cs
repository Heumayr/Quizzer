using SkiaSharp;

// Zeichnet das Quizzer-Icon (M40): ein verzauberter Quiz-Buzzer von der Seite - Bernstein-Kuppel (Okabe-Ito-Orange wie die
// Telefonseite), goldener Sockel, Nachthimmel. Jede Groesse einzeln gezeichnet, unter 32 px ohne Funken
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
    // Fantasy-Fassung (M40, 2026-11-29: „etwas mehr fantasylastig"): ein verzauberter Buzzer - Kuppel als
    // leuchtender Bernstein, goldener Sockel mit Steinen, Nachthimmel statt grauer Kachel, Funken statt Strichen.
    static readonly SKColor Nacht1 = SKColor.Parse("#2E1C55");
    static readonly SKColor Nacht2 = SKColor.Parse("#0C0A1C");
    static readonly SKColor Rahmen = SKColor.Parse("#B8913A");
    static readonly SKColor Funke = SKColor.Parse("#FFF2C2");
    static readonly SKColor Bernstein = SKColor.Parse("#E69F00");  // Okabe-Ito, wie die Telefonseite
    static readonly SKColor BernsteinHell = SKColor.Parse("#FFF0B8");
    static readonly SKColor BernsteinMitte = SKColor.Parse("#FFC233");
    static readonly SKColor BernsteinDunkel = SKColor.Parse("#9A5800");
    static readonly SKColor Gold1 = SKColor.Parse("#5C3D0E");
    static readonly SKColor Gold2 = SKColor.Parse("#F0CD6A");
    static readonly SKColor Stein = SKColor.Parse("#9D6BFF");
    static readonly SKColor Schrift = SKColor.Parse("#2A1746");

    // Alle Masse auf einer 256er-Flaeche. Sockel oben bei y=176, Kuppel darauf.
    const float Mx = 128, Oben = 176, SockelRx = 92, SockelRy = 22, SockelH = 30, KuppelR = 70;

    public static void Zeichne(SKCanvas c, int groesse)
    {
        float k = groesse / 256f;
        c.Clear(SKColors.Transparent);
        c.Scale(k);

        Kachel(c, k, groesse);

        if (groesse >= 32)
            Funken(c, groesse);
        else
        {
            // Ohne Funken stuende der Knopf klein in der unteren Haelfte: mittig setzen und groesser.
            c.Translate(Mx, 128);
            c.Scale(1.17f);
            c.Translate(-Mx, -167);
        }

        if (groesse >= 24)
            Schein(c);

        Sockel(c, groesse);
        Kuppel(c, groesse);
    }

    static void Kachel(SKCanvas c, float k, int groesse)
    {
        var kachel = new SKRoundRect(new SKRect(6, 6, 250, 250), 54, 54);
        using (var f = new SKPaint { IsAntialias = true })
        {
            f.Shader = SKShader.CreateRadialGradient(new SKPoint(128, 60), 260, [Nacht1, Nacht2], SKShaderTileMode.Clamp);
            c.DrawRoundRect(kachel, f);
        }

        // Ein paar Sterne im Hintergrund - erst ab 48 px, darunter waeren sie Rauschen.
        if (groesse >= 48)
        {
            using var stern = new SKPaint { IsAntialias = true };
            foreach (var (x, y, r, a) in new[] { (40f, 46f, 2.2f, 200), (214f, 40f, 2.6f, 220), (30f, 120f, 1.6f, 150), (226f, 128f, 1.8f, 160), (92f, 26f, 1.4f, 140), (170f, 24f, 1.5f, 150) })
            {
                stern.Color = Funke.WithAlpha((byte)a);
                c.DrawCircle(x, y, r, stern);
            }
        }

        using var rand = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, Color = Rahmen.WithAlpha(200), StrokeWidth = Math.Max(5f, 1f / k) };
        c.DrawRoundRect(kachel, rand);
    }

    static void Schein(SKCanvas c)
    {
        // Das Leuchten der Kuppel auf dem Nachthimmel.
        using var f = new SKPaint { IsAntialias = true };
        f.Shader = SKShader.CreateRadialGradient(new SKPoint(Mx, Oben - 30), 120,
            [Bernstein.WithAlpha(150), Bernstein.WithAlpha(40), Bernstein.WithAlpha(0)], [0f, 0.55f, 1f], SKShaderTileMode.Clamp);
        c.DrawCircle(Mx, Oben - 30, 120, f);
    }

    static void Sockel(SKCanvas c, int groesse)
    {
        // Goldener Zylinder: Mantel mit Licht in der Mitte, oben eine hellere Ellipse.
        using var mantel = new SKPaint { IsAntialias = true };
        mantel.Shader = SKShader.CreateLinearGradient(new SKPoint(Mx - SockelRx, 0), new SKPoint(Mx + SockelRx, 0),
            [Gold1, Gold2, Gold1], [0f, 0.42f, 1f], SKShaderTileMode.Clamp);
        c.DrawOval(new SKRect(Mx - SockelRx, Oben + SockelH - SockelRy, Mx + SockelRx, Oben + SockelH + SockelRy), mantel);
        c.DrawRect(new SKRect(Mx - SockelRx, Oben, Mx + SockelRx, Oben + SockelH), mantel);
        using var deckel = new SKPaint { IsAntialias = true, Color = SKColor.Parse("#F6DB8C") };
        c.DrawOval(new SKRect(Mx - SockelRx, Oben - SockelRy, Mx + SockelRx, Oben + SockelRy), deckel);

        // Steine im Band - erst ab 64 px.
        if (groesse >= 64)
        {
            using var stein = new SKPaint { IsAntialias = true };
            foreach (var dx in new[] { -60f, -30f, 0f, 30f, 60f })
            {
                // Auf der Rundung: aussen etwas tiefer, wie die untere Ellipse.
                var y = Oben + SockelH / 2 + 8 + (float)(SockelRy * (1 - Math.Sqrt(1 - Math.Pow(dx / SockelRx, 2))) * -0.6);
                stein.Shader = SKShader.CreateRadialGradient(new SKPoint(Mx + dx - 2, y - 2), 7, [SKColor.Parse("#E4D2FF"), Stein], SKShaderTileMode.Clamp);
                c.DrawCircle(Mx + dx, y, 5.5f, stein);
            }
        }
    }

    static void Kuppel(SKCanvas c, int groesse)
    {
        var pfad = new SKPath();
        pfad.AddArc(new SKRect(Mx - KuppelR, Oben - KuppelR, Mx + KuppelR, Oben + KuppelR), 180, 180);
        pfad.ArcTo(new SKRect(Mx - KuppelR, Oben - SockelRy * 0.8f, Mx + KuppelR, Oben + SockelRy * 0.8f), 0, 180, false);
        pfad.Close();
        using var f = new SKPaint { IsAntialias = true };
        f.Shader = SKShader.CreateRadialGradient(new SKPoint(Mx - 22, Oben - 50), KuppelR * 1.45f,
            [BernsteinHell, BernsteinMitte, Bernstein, BernsteinDunkel], [0f, 0.25f, 0.6f, 1f], SKShaderTileMode.Clamp);
        c.DrawPath(pfad, f);

        if (groesse >= 32)
            Stern4(c, Mx - 36, Oben - 46, 13, SKColors.White.WithAlpha(230));

        if (groesse >= 40)
        {
            using var schrift = SKTypeface.FromFamilyName("Segoe UI", SKFontStyleWeight.Black, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright)
                ?? SKTypeface.Default;
            using var font = new SKFont(schrift, 74) { Edging = SKFontEdging.Antialias, Subpixel = true };
            using var p = new SKPaint { IsAntialias = true, Color = Schrift };
            font.MeasureText("?", out var grenzen, p);
            c.DrawText("?", Mx + 8 - grenzen.MidX, Oben - 30 - grenzen.MidY, SKTextAlign.Left, font, p);
        }
    }

    static void Funken(SKCanvas c, int groesse)
    {
        // Funken statt Buzz-Strichen: es hat gebuzzert - mit etwas Magie.
        Stern4(c, Mx, 44, 24, Funke);
        Stern4(c, Mx - 66, 74, 15, Funke);
        Stern4(c, Mx + 66, 70, 17, Funke);
        if (groesse >= 64)
        {
            Stern4(c, Mx - 34, 30, 7, Funke.WithAlpha(210));
            Stern4(c, Mx + 36, 34, 8, Funke.WithAlpha(210));
        }
    }

    /// <summary>Ein vierzackiger Funke mit eingezogenen Seiten.</summary>
    static void Stern4(SKCanvas c, float x, float y, float r, SKColor farbe)
    {
        using var pfad = new SKPath();
        pfad.MoveTo(x, y - r);
        pfad.QuadTo(x, y, x + r, y);
        pfad.QuadTo(x, y, x, y + r);
        pfad.QuadTo(x, y, x - r, y);
        pfad.QuadTo(x, y, x, y - r);
        pfad.Close();
        using var p = new SKPaint { IsAntialias = true, Color = farbe };
        c.DrawPath(pfad, p);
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
