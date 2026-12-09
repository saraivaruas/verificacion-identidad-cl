using OpenCvSharp;
using SkiaSharp;

namespace VerificacionIdentidad.Cedula;

/// <summary>Lector de QR de WeChat que trae OpenCV: una red neuronal encuentra el código y otra lo agranda antes de
/// leerlo. En un banco de 80 fotos simuladas de webcam (8-dic, chicas, borrosas, comprimidas e inclinadas) leyó 45,
/// contra 23 de ZXing.Net; con el realce de bordes y contraste de <see cref="Leer"/> llegó a 49. Lo que no lee son
/// códigos de menos de ~2 píxeles por módulo o muy desenfocados: ahí la imagen ya no contiene el código.</summary>
public sealed class LectorQrWeChat : IDisposable
{
    public static readonly string[] Archivos = ["wechat_detect.prototxt", "wechat_detect.caffemodel", "wechat_sr.prototxt", "wechat_sr.caffemodel"];

    private readonly WeChatQRCode _lector;
    private readonly Lock _candado = new();   // la instancia de OpenCV no es segura entre hilos

    public LectorQrWeChat(string carpetaModelos)
    {
        var r = Archivos.Select(a => Path.Combine(carpetaModelos, a)).ToArray();
        _lector = new WeChatQRCode(r[0], r[1], r[2], r[3]);
    }

    /// <summary>null si en la carpeta faltan los modelos (la librería sigue funcionando con ZXing.Net).</summary>
    public static LectorQrWeChat? SiHayModelos(string carpetaModelos) =>
        Archivos.All(a => File.Exists(Path.Combine(carpetaModelos, a))) ? new LectorQrWeChat(carpetaModelos) : null;

    /// <summary>Textos de todos los QR que encuentre. Primero la imagen tal cual; si no hay nada y no es
    /// <paramref name="rapido"/>, la imagen agrandada al doble con realce de bordes (dos fuerzas) y con contraste local.</summary>
    public IReadOnlyList<string> Leer(SKBitmap imagen, bool rapido = false)
    {
        using var gris = Gris(imagen);
        var r = Decodificar(gris);
        if (r.Count > 0 || rapido) return r;

        using var grande = new Mat();
        Cv2.Resize(gris, grande, new Size(), 2, 2, InterpolationFlags.Cubic);
        using var suave = new Mat();
        Cv2.GaussianBlur(grande, suave, new Size(0, 0), 3);
        foreach (var fuerza in new[] { 1.0, 2.0 })
        {
            using var realzada = new Mat();
            Cv2.AddWeighted(grande, 1 + fuerza, suave, -fuerza, 0, realzada);
            r = Decodificar(realzada);
            if (r.Count > 0) return r;
        }
        using var clahe = Cv2.CreateCLAHE(3, new Size(8, 8));
        using var contraste = new Mat();
        clahe.Apply(gris, contraste);
        return Decodificar(contraste);
    }

    private List<string> Decodificar(Mat m)
    {
        lock (_candado) return _lector.DetectAndDecode(m, out _).Where(t => !string.IsNullOrEmpty(t)).ToList();
    }

    internal static Mat Gris(SKBitmap b)
    {
        using var rgba = b.ColorType == SKColorType.Rgba8888 ? null : b.Copy(SKColorType.Rgba8888);
        var fuente = rgba ?? b;
        using var color = Mat.FromPixelData(fuente.Height, fuente.Width, MatType.CV_8UC4, fuente.GetPixels(), fuente.RowBytes);
        var gris = new Mat();
        Cv2.CvtColor(color, gris, ColorConversionCodes.RGBA2GRAY);
        return gris;
    }

    public void Dispose() => _lector.Dispose();
}
