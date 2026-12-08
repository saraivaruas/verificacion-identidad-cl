using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SkiaSharp;

namespace VerificacionIdentidad.Rostros;

/// <summary>Convierte una cara alineada en 128 números (su «huella facial») con SFace (OpenCV Zoo, Apache 2.0) y compara
/// dos huellas. Las huellas son datos biométricos: no se guardan ni salen de este proceso.</summary>
public sealed class ReconocedorRostros : IDisposable
{
    /// <summary>Umbral de similitud coseno que publica OpenCV para SFace (≈99,6 % de aciertos en LFW). Con fotos de cédula,
    /// que son pequeñas y viejas, hay que medirlo con personas reales antes de usarlo (ROADMAP, etapa 8).</summary>
    public const float UmbralOpenCv = 0.363f;

    private readonly InferenceSession _sesion;

    public ReconocedorRostros(string rutaModelo) => _sesion = new InferenceSession(rutaModelo, Modelos.OpcionesSesion());

    /// <summary>Huella de una cara ya recortada por <see cref="Alineador"/> (112×112). Sale normalizada (largo 1).</summary>
    public float[] Huella(SKBitmap caraAlineada)
    {
        if (caraAlineada.Width != Alineador.Lado || caraAlineada.Height != Alineador.Lado)
            throw new ArgumentException($"La cara debe venir alineada a {Alineador.Lado}×{Alineador.Lado}.");
        var tensor = new DenseTensor<float>([1, 3, Alineador.Lado, Alineador.Lado]);
        var px = caraAlineada.GetPixelSpan();
        var plano = Alineador.Lado * Alineador.Lado;
        var datos = tensor.Buffer.Span;
        for (var i = 0; i < plano; i++)
        {
            datos[i] = px[i * 4];                 // R (OpenCV invierte BGR→RGB para este modelo)
            datos[plano + i] = px[i * 4 + 1];     // G
            datos[2 * plano + i] = px[i * 4 + 2]; // B
        }
        using var resultados = _sesion.Run([NamedOnnxValue.CreateFromTensor("data", tensor)]);
        return Normalizar(resultados.First().AsTensor<float>().ToArray());
    }

    /// <summary>Similitud coseno entre dos huellas normalizadas: 1 es idéntica; cerca de 0, personas distintas.</summary>
    public static float Similitud(float[] a, float[] b)
    {
        if (a.Length != b.Length) throw new ArgumentException("Las huellas no tienen el mismo largo.");
        double suma = 0;
        for (var i = 0; i < a.Length; i++) suma += a[i] * b[i];
        return (float)suma;
    }

    internal static float[] Normalizar(float[] v)
    {
        var largo = Math.Sqrt(v.Sum(x => (double)x * x));
        return largo < 1e-12 ? v : v.Select(x => (float)(x / largo)).ToArray();
    }

    public void Dispose() => _sesion.Dispose();
}
