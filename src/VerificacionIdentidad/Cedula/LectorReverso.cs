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
    public static DatosReverso Leer(SKBitmap reverso)
    {
        var px = reverso.Copy(SKColorType.Rgba8888) ?? throw new ArgumentException("No se pudo leer la imagen del reverso.");
        using (px)
        {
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
            var r = lector.Decode(fuente);
            if (r is null) return DatosReverso.SinCodigo;
            return r.BarcodeFormat == BarcodeFormat.QR_CODE ? InterpretarQr(r.Text) : new DatosReverso("PDF417", null, null, null, false);
        }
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
