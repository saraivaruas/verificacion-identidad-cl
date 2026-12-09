using SkiaSharp;
using ZXing;
using ZXing.Common;

namespace VerificacionIdentidad.Cedula;

/// <summary>Lo que se pudo leer del código del reverso de la cédula.</summary>
/// <param name="Formato">«QR» (cédulas desde 2013) o «PDF417» (cédulas anteriores); null si no se encontró código.</param>
/// <param name="Run">RUN leído, ya validado con su dígito verificador; null si no venía o no calzaba.</param>
/// <param name="NumeroDocumento">Número de documento (serie) normalizado como lo guarda el DataHub (sin puntos, en mayúsculas).</param>
/// <param name="Interpretado">true si el contenido tenía la forma conocida del Registro Civil.</param>
public sealed record DatosReverso(string? Formato, Rut? Run, string? NumeroDocumento, string? TipoDocumento, bool Interpretado)
{
    public static readonly DatosReverso SinCodigo = new(null, null, null, null, false);
}

/// <summary>Lee el código del reverso. El QR de la cédula chilena es un enlace a la consulta de vigencia del Registro
/// Civil con el RUN y el número de documento (por ejemplo
/// <c>https://portal.sidiv.registrocivil.cl/docstatus?RUN=12345678-5&amp;type=CEDULA&amp;serial=123456789&amp;mrz=…</c>).
/// Sirve para comprobar que la cédula fotografiada es la del RUN y número que la persona escribió; no comprueba que la
/// cédula esté vigente (eso lo sigue haciendo el funcionario en el Registro Civil).</summary>
public static class LectorReverso
{
    /// <summary>Busca el código con varios intentos, de más barato a más caro, y se detiene en el primero que lo lee:
    /// la imagen completa con dos formas de pasar a blanco y negro, achicada, agrandada y por cuadrantes agrandados.
    /// Una foto sacada con la cámara de un computador (8-dic) no se leyó con un solo intento sobre la imagen completa.</summary>
    /// <param name="rapido">Solo los intentos baratos (imagen completa con las dos formas de blanco y negro, y agrandada si es
    /// chica): para el escaneo continuo de la cámara, que manda varias fotos por segundo con el código ya llenando la
    /// imagen.</param>
    /// <param name="wechat">Lector de WeChat (OpenCV), que se prueba primero; si no lee nada se sigue con ZXing.Net, que
    /// además reconoce el PDF417 de las cédulas antiguas.</param>
    public static DatosReverso Leer(SKBitmap reverso, bool rapido = false, LectorQrWeChat? wechat = null)
    {
        if (wechat is not null)
        {
            var textos = wechat.Leer(reverso, rapido);
            var cedula = textos.Select(InterpretarQr).FirstOrDefault(d => d.Interpretado);
            if (cedula is not null) return cedula;
            if (textos.Count > 0) return InterpretarQr(textos[0]);
        }
        var intentos = rapido ? IntentosRapidos(reverso) : Intentos(reverso);
        var r = intentos.Select(Decodificar).FirstOrDefault(x => x is not null);
        if (r is null) return DatosReverso.SinCodigo;
        return r.BarcodeFormat == BarcodeFormat.QR_CODE ? InterpretarQr(r.Text) : new DatosReverso("PDF417", null, null, null, false);
    }

    private static IEnumerable<(SKBitmap Imagen, bool Histograma)> IntentosRapidos(SKBitmap img)
    {
        yield return (img, false);
        yield return (img, true);
        if (Math.Max(img.Width, img.Height) < 900)
        {
            using var grande = Escalar(img, new SKRectI(0, 0, img.Width, img.Height), 2f);
            if (grande is not null) yield return (grande, false);
        }
    }

    private static IEnumerable<(SKBitmap Imagen, bool Histograma)> Intentos(SKBitmap img)
    {
        yield return (img, false);
        yield return (img, true);
        foreach (var escala in new[] { 0.5f, 1.6f })
        {
            using var otra = Escalar(img, new SKRectI(0, 0, img.Width, img.Height), escala);
            if (otra is not null) yield return (otra, false);
        }
        int w = img.Width, h = img.Height;
        foreach (var r in new[] { new SKRectI(0, 0, w / 2, h / 2), new SKRectI(w / 2, 0, w, h / 2), new SKRectI(0, h / 2, w / 2, h), new SKRectI(w / 2, h / 2, w, h),
                                  new SKRectI(w / 4, h / 4, w * 3 / 4, h * 3 / 4) })
        {
            using var parte = Escalar(img, r, 2f);
            if (parte is not null) yield return (parte, false);
        }
    }

    /// <summary>Recorta <paramref name="zona"/> y la escala, sin pasar de 3.000 píxeles por lado.</summary>
    private static SKBitmap? Escalar(SKBitmap img, SKRectI zona, float escala)
    {
        escala = Math.Min(escala, 3000f / Math.Max(zona.Width, zona.Height));
        int w = (int)(zona.Width * escala), h = (int)(zona.Height * escala);
        if (w < 100 || h < 100) return null;
        var destino = new SKBitmap(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var lienzo = new SKCanvas(destino);
        using var imagen = SKImage.FromBitmap(img);
        lienzo.DrawImage(imagen, zona, new SKRect(0, 0, w, h), new SKSamplingOptions(SKCubicResampler.Mitchell));
        return destino;
    }

    private static Result? Decodificar((SKBitmap Imagen, bool Histograma) intento)
    {
        using var px = intento.Imagen.Copy(SKColorType.Rgba8888);
        if (px is null) return null;
        var fuente = new RGBLuminanceSource(px.GetPixelSpan().ToArray(), px.Width, px.Height, RGBLuminanceSource.BitmapFormat.RGBA32);
        var lector = new BarcodeReaderGeneric
        {
            AutoRotate = true,
            Options = new DecodingOptions
            {
                TryHarder = true,
                TryInverted = true,
                PossibleFormats = [BarcodeFormat.QR_CODE, BarcodeFormat.PDF_417],
            },
        };
        if (intento.Histograma) lector = new BarcodeReaderGeneric(null, l => new GlobalHistogramBinarizer(l), null) { AutoRotate = true, Options = lector.Options };
        return lector.Decode(fuente);
    }

    /// <summary>Saca RUN, tipo y número de documento del enlace del QR. Acepta solo enlaces https a registrocivil.cl:
    /// un QR cualquiera con «RUN=…» no se toma como cédula.</summary>
    public static DatosReverso InterpretarQr(string? texto)
    {
        if (!Uri.TryCreate(texto?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps
            || !(uri.Host.Equals("registrocivil.cl", StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith(".registrocivil.cl", StringComparison.OrdinalIgnoreCase)))
            return new DatosReverso("QR", null, null, null, false);

        var parametros = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split('=', 2))
            .Where(p => p.Length == 2)
            .GroupBy(p => p[0], StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => Uri.UnescapeDataString(g.First()[1]), StringComparer.OrdinalIgnoreCase);

        var run = Rut.Leer(parametros.GetValueOrDefault("RUN"));
        var serie = NormalizarDocumento(parametros.GetValueOrDefault("serial"));
        var tipo = parametros.GetValueOrDefault("type");
        return new DatosReverso("QR", run, serie, tipo, run is not null && serie is not null);
    }

    /// <summary>Misma regla que <c>CedulaHelper.Normalizar</c> del DataHub: sin espacios, puntos ni guiones, en mayúsculas,
    /// de 6 a 15 letras o números con al menos un número.</summary>
    public static string? NormalizarDocumento(string? texto)
    {
        var n = new string((texto ?? "").Where(c => !char.IsWhiteSpace(c) && c is not ('.' or '-')).ToArray()).ToUpperInvariant();
        return n.Length is >= 6 and <= 15 && n.All(char.IsAsciiLetterOrDigit) && n.Any(char.IsAsciiDigit) ? n : null;
    }
}
