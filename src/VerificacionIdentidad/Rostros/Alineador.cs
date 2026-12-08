using SkiaSharp;

namespace VerificacionIdentidad.Rostros;

/// <summary>Recorta la cara a 112×112 con los ojos, la nariz y la boca siempre en el mismo lugar, que es como la espera
/// el modelo de reconocimiento. Sin este paso una cara inclinada o más lejos da números distintos aunque sea la misma
/// persona.</summary>
public static class Alineador
{
    public const int Lado = 112;

    /// <summary>Dónde deben quedar los cinco puntos en el recorte de 112×112 (plantilla de ArcFace que usa OpenCV).</summary>
    internal static readonly SKPoint[] Plantilla =
    [
        new(38.2946f, 51.6963f), new(73.5318f, 51.5014f), new(56.0252f, 71.7366f), new(41.5493f, 92.3655f), new(70.7299f, 92.2041f),
    ];

    public static SKBitmap Recortar(SKBitmap imagen, Rostro rostro)
    {
        var m = Similitud(rostro.Puntos, Plantilla);
        var recorte = new SKBitmap(new SKImageInfo(Lado, Lado, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var lienzo = new SKCanvas(recorte);
        lienzo.Clear(SKColors.Black);
        lienzo.SetMatrix(m);
        using var img = SKImage.FromBitmap(imagen);
        lienzo.DrawImage(img, 0, 0, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        return recorte;
    }

    /// <summary>Transformación de semejanza (girar, escalar y mover, sin deformar) que mejor lleva <paramref name="origen"/>
    /// a <paramref name="destino"/> por mínimos cuadrados: x' = a·x − b·y + tx; y' = b·x + a·y + ty.</summary>
    internal static SKMatrix Similitud(IReadOnlyList<SKPoint> origen, IReadOnlyList<SKPoint> destino)
    {
        if (origen.Count != destino.Count || origen.Count < 2) throw new ArgumentException("Se necesitan al menos dos pares de puntos.");
        int n = origen.Count;
        double mox = 0, moy = 0, mdx = 0, mdy = 0;
        for (var i = 0; i < n; i++) { mox += origen[i].X; moy += origen[i].Y; mdx += destino[i].X; mdy += destino[i].Y; }
        mox /= n; moy /= n; mdx /= n; mdy /= n;
        double num_a = 0, num_b = 0, den = 0;
        for (var i = 0; i < n; i++)
        {
            double sx = origen[i].X - mox, sy = origen[i].Y - moy, dx = destino[i].X - mdx, dy = destino[i].Y - mdy;
            num_a += sx * dx + sy * dy;
            num_b += sx * dy - sy * dx;
            den += sx * sx + sy * sy;
        }
        if (den < 1e-9) throw new ArgumentException("Los puntos de la cara coinciden; no se puede alinear.");
        double a = num_a / den, b = num_b / den;
        double tx = mdx - (a * mox - b * moy), ty = mdy - (b * mox + a * moy);
        return new SKMatrix((float)a, (float)-b, (float)tx, (float)b, (float)a, (float)ty, 0, 0, 1);
    }
}
