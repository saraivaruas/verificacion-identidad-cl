using SkiaSharp;
using VerificacionIdentidad.Rostros;

namespace VerificacionIdentidad;

/// <summary>Medidas de una cara que sirven para decidir si la foto es usable. Se devuelven para poder calibrar los
/// umbrales con fotos reales (ROADMAP, etapa 8).</summary>
/// <param name="LadoCara">Lado menor de la caja de la cara, en píxeles de la imagen de trabajo.</param>
/// <param name="Nitidez">Varianza del laplaciano del recorte de 112×112: más alto es más nítido; una foto movida da poco.</param>
/// <param name="Brillo">Luminancia promedio del recorte, de 0 (negro) a 255 (blanco).</param>
/// <param name="Frontalidad">Dónde cae la nariz entre los dos ojos: 0,5 es de frente; cerca de 0 o 1, de perfil.</param>
public sealed record MedidasCara(float LadoCara, double Nitidez, double Brillo, double Frontalidad);

public static class Calidad
{
    public static MedidasCara Medir(Rostro rostro, SKBitmap recorte)
    {
        var gris = Gris(recorte);
        return new MedidasCara(Math.Min(rostro.Caja.Width, rostro.Caja.Height), VarianzaLaplaciano(gris, recorte.Width, recorte.Height), gris.Average(), Frontalidad(rostro.Puntos));
    }

    internal static double[] Gris(SKBitmap b)
    {
        var px = b.GetPixelSpan();
        var g = new double[b.Width * b.Height];
        for (var i = 0; i < g.Length; i++) g[i] = 0.299 * px[i * 4] + 0.587 * px[i * 4 + 1] + 0.114 * px[i * 4 + 2];
        return g;
    }

    /// <summary>Varianza del laplaciano (4 vecinos), medida clásica de enfoque. Se mide solo en el centro del recorte
    /// para que el borde negro del alineado no cuente como detalle.</summary>
    internal static double VarianzaLaplaciano(double[] g, int w, int h)
    {
        int x0 = w / 6, x1 = w - w / 6, y0 = h / 6, y1 = h - h / 6;
        double suma = 0, suma2 = 0;
        var n = 0;
        for (var y = y0; y < y1; y++)
            for (var x = x0; x < x1; x++)
            {
                var l = g[(y - 1) * w + x] + g[(y + 1) * w + x] + g[y * w + x - 1] + g[y * w + x + 1] - 4 * g[y * w + x];
                suma += l; suma2 += l * l; n++;
            }
        var media = suma / n;
        return suma2 / n - media * media;
    }

    internal static double Frontalidad(SKPoint[] p)
    {
        // Se toma el ojo que está más a la izquierda en la imagen como origen, sin depender del orden del modelo:
        // 0 = nariz sobre ese ojo, 1 = nariz sobre el otro. Si la persona gira hacia SU izquierda (foto sin espejo),
        // la nariz se corre a la derecha de la imagen y el valor sube; una foto impresa girada no cambia este valor,
        // porque en un plano la nariz y los ojos se achican juntos.
        var (izq, der) = p[0].X <= p[1].X ? (p[0], p[1]) : (p[1], p[0]);
        var dx = der.X - izq.X;
        return dx < 1e-3 ? 0 : (p[2].X - izq.X) / dx;
    }
}
