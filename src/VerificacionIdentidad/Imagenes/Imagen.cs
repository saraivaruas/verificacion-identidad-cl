using SkiaSharp;

namespace VerificacionIdentidad.Imagenes;

/// <summary>La imagen no se pudo leer (formato desconocido, archivo dañado o demasiado grande).</summary>
public sealed class ImagenInvalidaException(string mensaje) : Exception(mensaje);

/// <summary>Carga fotos tal como llegan desde un teléfono: respeta la orientación EXIF y limita el tamaño.</summary>
public static class Imagen
{
    /// <summary>Límite de lo que se acepta decodificar, para que un archivo pequeño no pida gigabytes de memoria.</summary>
    public const int MaxMegapixeles = 50;

    /// <summary>Lado mayor con que se trabaja: más resolución no mejora la detección y hace todo más lento.</summary>
    public const int LadoMaximo = 1600;

    public static SKBitmap Cargar(byte[] datos, int ladoMaximo = LadoMaximo)
    {
        using var flujo = new SKMemoryStream(datos);
        using var codec = SKCodec.Create(flujo) ?? throw new ImagenInvalidaException("No es una imagen que se pueda leer (se aceptan JPG, PNG y WebP).");
        var (ancho, alto) = (codec.Info.Width, codec.Info.Height);
        if (ancho <= 0 || alto <= 0 || (long)ancho * alto > MaxMegapixeles * 1_000_000L)
            throw new ImagenInvalidaException($"La imagen es demasiado grande (máximo {MaxMegapixeles} megapíxeles).");

        var info = new SKImageInfo(ancho, alto, SKColorType.Rgba8888, SKAlphaType.Premul);
        var original = SKBitmap.Decode(codec, info) ?? throw new ImagenInvalidaException("La imagen está dañada.");
        var derecha = AplicarOrientacion(original, codec.EncodedOrigin);
        if (!ReferenceEquals(derecha, original)) original.Dispose();
        return Reducir(derecha, ladoMaximo);
    }

    /// <summary>Gira o refleja la imagen según la marca EXIF que dejan las cámaras de los teléfonos.</summary>
    internal static SKBitmap AplicarOrientacion(SKBitmap src, SKEncodedOrigin origen)
    {
        if (origen is SKEncodedOrigin.TopLeft) return src;
        float w = src.Width, h = src.Height;
        var transpuesta = origen is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        // Cada matriz lleva el punto (x, y) de la imagen guardada al lugar donde debe verse.
        var m = origen switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
            _ => SKMatrix.Identity,
        };
        var destino = new SKBitmap(new SKImageInfo(transpuesta ? src.Height : src.Width, transpuesta ? src.Width : src.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var lienzo = new SKCanvas(destino);
        lienzo.SetMatrix(m);
        using var img = SKImage.FromBitmap(src);
        lienzo.DrawImage(img, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest));
        return destino;
    }

    /// <summary>Achica la imagen si su lado mayor pasa de <paramref name="ladoMaximo"/>; si no, la devuelve tal cual.</summary>
    public static SKBitmap Reducir(SKBitmap src, int ladoMaximo)
    {
        var mayor = Math.Max(src.Width, src.Height);
        if (mayor <= ladoMaximo) return src;
        var escala = (float)ladoMaximo / mayor;
        var info = new SKImageInfo(Math.Max(1, (int)MathF.Round(src.Width * escala)), Math.Max(1, (int)MathF.Round(src.Height * escala)), SKColorType.Rgba8888, SKAlphaType.Premul);
        var chica = src.Resize(info, new SKSamplingOptions(SKCubicResampler.Mitchell)) ?? throw new ImagenInvalidaException("No se pudo achicar la imagen.");
        src.Dispose();
        return chica;
    }
}
