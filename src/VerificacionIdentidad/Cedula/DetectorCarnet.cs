using OpenCvSharp;
using SkiaSharp;
using VerificacionIdentidad.Rostros;

namespace VerificacionIdentidad.Cedula;

/// <summary>Dónde está el carnet en la foto.</summary>
/// <param name="Esquinas">Superior izquierda, superior derecha, inferior derecha, inferior izquierda, en píxeles de la imagen.</param>
/// <param name="PorBordes">true si se encontraron sus cuatro bordes; false si se asumió que la imagen entera es el carnet
/// (foto ya recortada al carnet).</param>
public sealed record UbicacionCarnet(SKPoint[] Esquinas, bool PorBordes);

/// <summary>Encuentra la tarjeta en la foto y comprueba que la cara esté donde va en un carnet. Sirve para no aceptar
/// una foto cualquiera con una cara: el 8-dic el escaneo con la webcam aceptó la cara de la persona que tenía delante.
/// La cédula chilena (y la de extranjero) mide 85,6 × 54 mm (proporción 1,585) y lleva la foto a la izquierda.</summary>
public static class DetectorCarnet
{
    public const double Proporcion = 85.6 / 54;

    /// <summary>Busca un cuadrilátero convexo grande con la proporción de una tarjeta (admite algo de perspectiva). Si no
    /// lo encuentra y la imagen misma tiene esa proporción (1,45 a 1,70: deja fuera el 16:9 de la webcam, 1,78), supone que la foto ya viene recortada al carnet.</summary>
    public static UbicacionCarnet? Buscar(SKBitmap img)
    {
        using var gris = LectorQrWeChat.Gris(img);
        var escala = Math.Min(1.0, 800.0 / Math.Max(gris.Width, gris.Height));
        using var chica = new Mat();
        Cv2.Resize(gris, chica, new OpenCvSharp.Size(), escala, escala, InterpolationFlags.Area);
        using var suave = new Mat();
        Cv2.GaussianBlur(chica, suave, new OpenCvSharp.Size(5, 5), 0);
        using var bordes = new Mat();
        Cv2.Canny(suave, bordes, 30, 90);
        using var nucleo = Cv2.GetStructuringElement(MorphShapes.Rect, new OpenCvSharp.Size(3, 3));
        Cv2.Dilate(bordes, bordes, nucleo, iterations: 2);
        Cv2.FindContours(bordes, out var contornos, out _, RetrievalModes.External, ContourApproximationModes.ApproxSimple);

        var areaImagen = (double)chica.Width * chica.Height;
        Point2f[]? mejor = null;
        double mejorArea = 0;
        foreach (var c in contornos)
        {
            var area = Cv2.ContourArea(c);
            if (area < 0.12 * areaImagen || area > 0.98 * areaImagen || area <= mejorArea) continue;
            var aprox = Cv2.ApproxPolyDP(c, 0.02 * Cv2.ArcLength(c, true), true);
            Point2f[] cuatro;
            if (aprox.Length == 4 && Cv2.IsContourConvex(aprox)) cuatro = aprox.Select(p => new Point2f(p.X, p.Y)).ToArray();
            else
            {
                // Esquinas redondeadas o un borde tapado por los dedos: el rectángulo mínimo, si el contorno lo llena.
                var rect = Cv2.MinAreaRect(c);
                if (area < 0.85 * rect.Size.Width * rect.Size.Height) continue;
                cuatro = rect.Points();
            }
            var orden = Ordenar(cuatro);
            if (!ProporcionDeTarjeta(orden)) continue;
            mejor = orden;
            mejorArea = area;
        }
        if (mejor is not null)
            return new UbicacionCarnet(mejor.Select(p => new SKPoint((float)(p.X / escala), (float)(p.Y / escala))).ToArray(), true);

        var proporcionImagen = (double)Math.Max(img.Width, img.Height) / Math.Min(img.Width, img.Height);
        return proporcionImagen is > 1.45 and < 1.70 && img.Width > img.Height
            ? new UbicacionCarnet([new(0, 0), new(img.Width, 0), new(img.Width, img.Height), new(0, img.Height)], false)
            : null;
    }

    /// <summary>¿La cara está donde va la foto de un carnet? Su centro en el 45 % izquierdo de la tarjeta y su alto entre
    /// el 18 % y el 65 % del alto de la tarjeta (en la cédula la foto ocupa ~65 % del alto y la cara, algo menos).</summary>
    public static bool CaraEnSuLugar(UbicacionCarnet carnet, Rostro cara)
    {
        var (u, v, alto) = EnCoordenadasDelCarnet(carnet, cara);
        return u is >= 0.03 and <= 0.45 && v is >= 0.15 and <= 0.85 && alto is >= 0.18 and <= 0.65;
    }

    /// <summary>Centro de la cara (0 a 1 a lo ancho y a lo alto del carnet) y su alto relativo al del carnet.</summary>
    internal static (double U, double V, double Alto) EnCoordenadasDelCarnet(UbicacionCarnet carnet, Rostro cara)
    {
        var e = carnet.Esquinas.Select(p => new Point2f(p.X, p.Y)).ToArray();
        Point2f[] plano = [new(0, 0), new(1, 0), new(1, 1), new(0, 1)];
        using var h = Cv2.GetPerspectiveTransform(e, plano);
        var c = cara.Caja;
        var puntos = Cv2.PerspectiveTransform([new Point2f(c.MidX, c.MidY), new Point2f(c.MidX, c.Top), new Point2f(c.MidX, c.Bottom)], h);
        return (puntos[0].X, puntos[0].Y, Math.Abs(puntos[2].Y - puntos[1].Y));
    }

    /// <summary>Ordena las esquinas: la de arriba a la izquierda primero y en sentido horario, con el lado largo arriba
    /// (si la tarjeta está parada, se toma como horizontal girándola).</summary>
    internal static Point2f[] Ordenar(Point2f[] p)
    {
        var centro = new Point2f(p.Average(q => q.X), p.Average(q => q.Y));
        var o = p.OrderBy(q => Math.Atan2(q.Y - centro.Y, q.X - centro.X)).ToArray();   // horario en coordenadas de imagen
        var inicio = Array.IndexOf(o, o.OrderBy(q => q.X + q.Y).First());
        o = Enumerable.Range(0, 4).Select(i => o[(inicio + i) % 4]).ToArray();
        return Distancia(o[0], o[1]) >= Distancia(o[1], o[2]) ? o : [o[1], o[2], o[3], o[0]];
    }

    internal static bool ProporcionDeTarjeta(Point2f[] o)
    {
        var ancho = (Distancia(o[0], o[1]) + Distancia(o[2], o[3])) / 2;
        var alto = (Distancia(o[1], o[2]) + Distancia(o[3], o[0])) / 2;
        return alto > 0 && ancho / alto is > 1.30 and < 1.90;
    }

    private static double Distancia(Point2f a, Point2f b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
}
