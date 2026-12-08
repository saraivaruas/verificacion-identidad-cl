using SkiaSharp;
using VerificacionIdentidad.Imagenes;
using VerificacionIdentidad.Rostros;

namespace VerificacionIdentidad.Pruebas;

public class DetectorRostrosPruebas
{
    [Fact]
    public void Una_imagen_sin_caras_no_devuelve_ninguna()
    {
        using var detector = new DetectorRostros(Modelos.Ruta(Modelos.Detector));
        using var gris = new SKBitmap(800, 600);
        gris.Erase(new SKColor(128, 128, 128));
        Assert.Empty(detector.Detectar(gris));
    }

    [Fact]
    public void Cajas_casi_iguales_quedan_como_una_sola_cara_y_gana_la_de_mayor_confianza()
    {
        var puntos = new SKPoint[5];
        var candidatos = new List<Rostro>
        {
            new(new SKRect(10, 10, 110, 110), 0.85f, puntos),
            new(new SKRect(12, 12, 112, 112), 0.95f, puntos),
            new(new SKRect(300, 300, 400, 400), 0.90f, puntos),
        };
        var quedan = DetectorRostros.SuprimirRepetidos(candidatos, 0.3f);
        Assert.Equal(2, quedan.Count);
        Assert.Contains(quedan, r => r.Confianza == 0.95f);
        Assert.DoesNotContain(quedan, r => r.Confianza == 0.85f);
    }

    [Fact]
    public void La_superposicion_es_cero_sin_contacto_y_uno_para_la_misma_caja()
    {
        var a = new SKRect(0, 0, 10, 10);
        Assert.Equal(1f, DetectorRostros.Superposicion(a, a), 3);
        Assert.Equal(0f, DetectorRostros.Superposicion(a, new SKRect(20, 20, 30, 30)));
        Assert.Equal(25f / 175f, DetectorRostros.Superposicion(a, new SKRect(5, 5, 15, 15)), 3);
    }
}

public class ImagenPruebas
{
    /// <summary>Imagen de 3×2 con la esquina superior izquierda roja y la superior derecha azul.</summary>
    private static SKBitmap Muestra()
    {
        var b = new SKBitmap(new SKImageInfo(3, 2, SKColorType.Rgba8888, SKAlphaType.Premul));
        b.Erase(SKColors.White);
        b.SetPixel(0, 0, SKColors.Red);
        b.SetPixel(2, 0, SKColors.Blue);
        return b;
    }

    [Fact]
    public void Una_foto_de_telefono_girada_90_grados_se_endereza()
    {
        // RightTop: la cámara guardó la foto acostada; para verla derecha hay que girarla 90° a la derecha.
        using var src = Muestra();
        using var r = Imagen.AplicarOrientacion(src, SKEncodedOrigin.RightTop);
        Assert.Equal((2, 3), (r.Width, r.Height));
        Assert.Equal(SKColors.Red, r.GetPixel(1, 0));
        Assert.Equal(SKColors.Blue, r.GetPixel(1, 2));
    }

    [Theory]
    [InlineData(SKEncodedOrigin.TopRight, 2, 0)]
    [InlineData(SKEncodedOrigin.BottomRight, 2, 1)]
    [InlineData(SKEncodedOrigin.BottomLeft, 0, 1)]
    [InlineData(SKEncodedOrigin.LeftTop, 0, 0)]
    [InlineData(SKEncodedOrigin.RightBottom, 1, 2)]
    [InlineData(SKEncodedOrigin.LeftBottom, 0, 2)]
    public void Cada_orientacion_exif_lleva_la_esquina_roja_a_su_lugar(SKEncodedOrigin origen, int x, int y)
    {
        using var src = Muestra();
        using var r = Imagen.AplicarOrientacion(src, origen);
        Assert.Equal(SKColors.Red, r.GetPixel(x, y));
    }

    [Fact]
    public void Un_archivo_que_no_es_imagen_se_rechaza_con_un_mensaje_claro()
    {
        var ex = Assert.Throws<ImagenInvalidaException>(() => Imagen.Cargar("esto no es una foto"u8.ToArray()));
        Assert.Contains("JPG", ex.Message);
    }

    [Fact]
    public void Una_foto_grande_se_achica_manteniendo_la_proporcion()
    {
        using var grande = new SKBitmap(4000, 3000);
        grande.Erase(SKColors.Gray);
        using var png = SKImage.FromBitmap(grande).Encode(SKEncodedImageFormat.Png, 100);
        using var r = Imagen.Cargar(png.ToArray());
        Assert.Equal((1600, 1200), (r.Width, r.Height));
    }
}
