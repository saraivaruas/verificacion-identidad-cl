using SkiaSharp;
using VerificacionIdentidad.Rostros;

namespace VerificacionIdentidad.Pruebas;

public class AlineadorPruebas
{
    [Fact]
    public void Si_la_cara_ya_esta_en_su_lugar_la_transformacion_no_la_mueve()
    {
        var m = Alineador.Similitud(Alineador.Plantilla, Alineador.Plantilla);
        Assert.Equal(1f, m.ScaleX, 4);
        Assert.Equal(0f, m.SkewY, 4);
        Assert.Equal(0f, m.TransX, 3);
        Assert.Equal(0f, m.TransY, 3);
    }

    [Fact]
    public void Una_cara_al_doble_de_tamano_girada_y_desplazada_vuelve_a_la_plantilla()
    {
        // Se fabrica la cara: plantilla girada 30°, al doble y movida; la transformación debe deshacerlo.
        var (cos, sin) = (MathF.Cos(MathF.PI / 6), MathF.Sin(MathF.PI / 6));
        var cara = Alineador.Plantilla.Select(p => new SKPoint(2 * (cos * p.X - sin * p.Y) + 300, 2 * (sin * p.X + cos * p.Y) + 150)).ToArray();
        var m = Alineador.Similitud(cara, Alineador.Plantilla);
        for (var i = 0; i < 5; i++)
        {
            var r = m.MapPoint(cara[i]);
            Assert.Equal(Alineador.Plantilla[i].X, r.X, 2);
            Assert.Equal(Alineador.Plantilla[i].Y, r.Y, 2);
        }
    }

    [Fact]
    public void El_recorte_mide_112_por_112()
    {
        using var img = new SKBitmap(400, 400);
        img.Erase(SKColors.Bisque);
        var puntos = Alineador.Plantilla.Select(p => new SKPoint(p.X * 2 + 50, p.Y * 2 + 50)).ToArray();
        using var r = Alineador.Recortar(img, new Rostro(new SKRect(50, 50, 274, 274), 0.99f, puntos));
        Assert.Equal((112, 112), (r.Width, r.Height));
        Assert.Equal(SKColors.Bisque, r.GetPixel(56, 56));
    }
}

public class ReconocedorRostrosPruebas
{
    private static SKBitmap Ruido(int semilla)
    {
        var azar = new Random(semilla);
        var b = new SKBitmap(new SKImageInfo(112, 112, SKColorType.Rgba8888, SKAlphaType.Premul));
        for (var y = 0; y < 112; y++)
            for (var x = 0; x < 112; x++)
                b.SetPixel(x, y, new SKColor((byte)azar.Next(256), (byte)azar.Next(256), (byte)azar.Next(256)));
        return b;
    }

    [Fact]
    public void La_misma_imagen_da_la_misma_huella_y_similitud_uno()
    {
        using var rec = new ReconocedorRostros(Modelos.Ruta(Modelos.Reconocedor));
        using var img = Ruido(1);
        var a = rec.Huella(img);
        var b = rec.Huella(img);
        Assert.Equal(128, a.Length);
        Assert.Equal(1f, ReconocedorRostros.Similitud(a, b), 4);
        Assert.Equal(1f, ReconocedorRostros.Similitud(a, a), 4);
    }

    [Fact]
    public void Una_imagen_que_no_esta_alineada_a_112_se_rechaza()
    {
        using var rec = new ReconocedorRostros(Modelos.Ruta(Modelos.Reconocedor));
        using var img = new SKBitmap(100, 100);
        Assert.Throws<ArgumentException>(() => rec.Huella(img));
    }

    [Fact]
    public void La_similitud_coseno_es_uno_para_iguales_cero_para_perpendiculares_y_menos_uno_para_opuestos()
    {
        float[] x = [1, 0], y = [0, 1], menosX = [-1, 0];
        Assert.Equal(1f, ReconocedorRostros.Similitud(x, x));
        Assert.Equal(0f, ReconocedorRostros.Similitud(x, y));
        Assert.Equal(-1f, ReconocedorRostros.Similitud(x, menosX));
        Assert.Equal(1f, ReconocedorRostros.Normalizar([3, 4]).Sum(v => v * v), 5);
    }
}
