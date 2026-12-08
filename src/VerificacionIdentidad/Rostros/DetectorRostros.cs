using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SkiaSharp;

namespace VerificacionIdentidad.Rostros;

/// <summary>Una cara encontrada en la imagen, en píxeles de la imagen original.</summary>
/// <param name="Caja">Rectángulo que encierra la cara.</param>
/// <param name="Confianza">0 a 1: qué tan seguro está el modelo de que es una cara.</param>
/// <param name="Puntos">Cinco puntos en este orden: ojo derecho, ojo izquierdo, punta de la nariz, comisura derecha y
/// comisura izquierda («derecho» es el de la persona, que en la foto queda a la izquierda).</param>
public sealed record Rostro(SKRect Caja, float Confianza, SKPoint[] Puntos)
{
    public float Area => Caja.Width * Caja.Height;
}

/// <summary>Encuentra caras con YuNet (OpenCV Zoo, licencia MIT). El modelo recibe 640×640 píxeles en BGR sin normalizar
/// y entrega, para cada celda de tres rejillas (pasos 8, 16 y 32), una probabilidad, una caja y cinco puntos.</summary>
public sealed class DetectorRostros : IDisposable
{
    private const int Lado = 640;
    private static readonly int[] Pasos = [8, 16, 32];

    private readonly InferenceSession _sesion;
    private readonly float _umbralConfianza;
    private readonly float _umbralSuperposicion;

    /// <param name="umbralConfianza">Bajo este puntaje no se considera cara (OpenCV usa 0,9; la foto de la cédula es
    /// chica y a veces queda bajo eso, por eso 0,8).</param>
    /// <param name="umbralSuperposicion">Dos cajas que se superponen más que esto son la misma cara.</param>
    public DetectorRostros(string rutaModelo, float umbralConfianza = 0.8f, float umbralSuperposicion = 0.3f)
    {
        _sesion = new InferenceSession(rutaModelo, Modelos.OpcionesSesion());
        _umbralConfianza = umbralConfianza;
        _umbralSuperposicion = umbralSuperposicion;
    }

    /// <summary>Devuelve las caras ordenadas de la más grande a la más chica.</summary>
    public IReadOnlyList<Rostro> Detectar(SKBitmap imagen)
    {
        var escala = (float)Lado / Math.Max(imagen.Width, imagen.Height);
        var entrada = PrepararEntrada(imagen, escala);
        using var resultados = _sesion.Run([NamedOnnxValue.CreateFromTensor("input", entrada)]);
        var salida = resultados.ToDictionary(r => r.Name, r => r.AsTensor<float>().ToArray());

        var candidatos = new List<Rostro>();
        foreach (var paso in Pasos)
        {
            var (cls, obj, caja, pts) = (salida[$"cls_{paso}"], salida[$"obj_{paso}"], salida[$"bbox_{paso}"], salida[$"kps_{paso}"]);
            var columnas = Lado / paso;
            for (var i = 0; i < cls.Length; i++)
            {
                var puntaje = MathF.Sqrt(Math.Clamp(cls[i], 0f, 1f) * Math.Clamp(obj[i], 0f, 1f));
                if (puntaje < _umbralConfianza) continue;
                int fila = i / columnas, col = i % columnas;
                var cx = (col + caja[i * 4]) * paso;
                var cy = (fila + caja[i * 4 + 1]) * paso;
                var w = MathF.Exp(caja[i * 4 + 2]) * paso;
                var h = MathF.Exp(caja[i * 4 + 3]) * paso;
                var puntos = new SKPoint[5];
                for (var n = 0; n < 5; n++)
                    puntos[n] = new SKPoint((pts[i * 10 + 2 * n] + col) * paso / escala, (pts[i * 10 + 2 * n + 1] + fila) * paso / escala);
                var rect = new SKRect((cx - w / 2) / escala, (cy - h / 2) / escala, (cx + w / 2) / escala, (cy + h / 2) / escala);
                rect.Intersect(new SKRect(0, 0, imagen.Width, imagen.Height));
                if (rect.Width > 1 && rect.Height > 1) candidatos.Add(new Rostro(rect, puntaje, puntos));
            }
        }
        return SuprimirRepetidos(candidatos, _umbralSuperposicion).OrderByDescending(r => r.Area).ToList();
    }

    /// <summary>Dibuja la imagen achicada en la esquina superior izquierda de un cuadro negro de 640×640 (sin deformarla)
    /// y la pasa al formato del modelo: canales B, G, R separados, valores 0 a 255.</summary>
    private static DenseTensor<float> PrepararEntrada(SKBitmap imagen, float escala)
    {
        using var cuadro = new SKBitmap(new SKImageInfo(Lado, Lado, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var lienzo = new SKCanvas(cuadro))
        {
            lienzo.Clear(SKColors.Black);
            using var img = SKImage.FromBitmap(imagen);
            lienzo.DrawImage(img, new SKRect(0, 0, imagen.Width * escala, imagen.Height * escala), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        }
        var tensor = new DenseTensor<float>([1, 3, Lado, Lado]);
        var px = cuadro.GetPixelSpan();
        var plano = Lado * Lado;
        var datos = tensor.Buffer.Span;
        for (var i = 0; i < plano; i++)
        {
            datos[i] = px[i * 4 + 2];             // B
            datos[plano + i] = px[i * 4 + 1];     // G
            datos[2 * plano + i] = px[i * 4];     // R
        }
        return tensor;
    }

    /// <summary>Supresión de no máximos: de cada grupo de cajas que se superponen deja la de mayor puntaje.</summary>
    internal static List<Rostro> SuprimirRepetidos(List<Rostro> candidatos, float umbral)
    {
        var quedan = new List<Rostro>();
        foreach (var r in candidatos.OrderByDescending(c => c.Confianza))
            if (quedan.All(q => Superposicion(q.Caja, r.Caja) <= umbral)) quedan.Add(r);
        return quedan;
    }

    /// <summary>Intersección sobre unión: 0 si no se tocan, 1 si son la misma caja.</summary>
    internal static float Superposicion(SKRect a, SKRect b)
    {
        var i = SKRect.Intersect(a, b);
        if (i.IsEmpty) return 0;
        var inter = i.Width * i.Height;
        return inter / (a.Width * a.Height + b.Width * b.Height - inter);
    }

    public void Dispose() => _sesion.Dispose();
}
