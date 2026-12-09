using SkiaSharp;
using VerificacionIdentidad.Rostros;
using VerificacionIdentidad.Vida;
using P = VerificacionIdentidad.Vida.PruebaDeVida.Posicion;

namespace VerificacionIdentidad.Pruebas;

public class DesafiosPruebas
{
    [Fact]
    public void Un_desafio_se_usa_una_sola_vez()
    {
        var d = new Desafios();
        var desafio = d.Crear();
        Assert.Equal(3, desafio.Pasos.Count);
        Assert.Equal(32, desafio.Id.Length);
        Assert.Same(desafio, d.Tomar(desafio.Id));
        Assert.Null(d.Tomar(desafio.Id));
        Assert.Null(d.Tomar("inventado"));
        Assert.Null(d.Tomar(null));
    }

    [Fact]
    public void Un_desafio_vencido_no_sirve()
    {
        var d = new Desafios(vigencia: TimeSpan.FromMilliseconds(-1));
        Assert.Null(d.Tomar(d.Crear().Id));
    }

    [Fact]
    public void Los_desafios_salen_al_azar()
    {
        var d = new Desafios();
        var distintos = Enumerable.Range(0, 200).Select(_ => string.Join(",", d.Crear().Pasos)).Distinct().Count();
        Assert.Equal(8, distintos);
    }
}

public class PruebaDeVidaPruebas
{
    private static PruebaDeVida Nueva(out DetectorRostros det, out ReconocedorRostros rec)
    {
        det = new DetectorRostros(Modelos.Ruta(Modelos.Detector));
        rec = new ReconocedorRostros(Modelos.Ruta(Modelos.Reconocedor));
        return new PruebaDeVida(det, rec);
    }

    [Theory]
    [InlineData(0.50, P.Frente)]
    [InlineData(0.58, P.Frente)]
    [InlineData(0.62, P.Intermedia)]
    [InlineData(0.70, P.Izquierda)]
    [InlineData(0.30, P.Derecha)]
    [InlineData(0.36, P.Intermedia)]
    public void Clasifica_la_posicion_de_la_cabeza_por_la_frontalidad(double f, P esperada)
    {
        var v = Nueva(out var det, out var rec);
        using (det) using (rec) Assert.Equal(esperada, v.Clasificar(f));
    }

    [Fact]
    public void Un_cuadro_suelto_no_cuenta_como_giro_y_las_repeticiones_se_unen()
    {
        P[] cuadros = [P.Frente, P.Frente, P.Izquierda, P.Frente, P.Frente, P.Intermedia, P.Izquierda, P.Izquierda, P.Izquierda, P.SinCara, P.Frente, P.Frente, P.Derecha, P.Derecha];
        Assert.Equal([P.Frente, P.Izquierda, P.Frente, P.Derecha], PruebaDeVida.Secuencia(cuadros, 2));
    }

    [Fact]
    public void La_secuencia_debe_seguir_los_giros_pedidos_y_el_ultimo_regreso_al_frente_es_opcional()
    {
        var esperado = PruebaDeVida.Esperado(new Desafio("x", [Giro.Izquierda, Giro.Derecha, Giro.Izquierda], DateTime.UtcNow));
        Assert.Equal(["frente", "izquierda", "frente", "derecha", "frente", "izquierda", "frente"], esperado);
        Assert.True(PruebaDeVida.SigueLaSecuencia(esperado, esperado));
        Assert.True(PruebaDeVida.SigueLaSecuencia(esperado.Take(6).ToList(), esperado));
        Assert.False(PruebaDeVida.SigueLaSecuencia(["frente", "derecha", "frente", "izquierda", "frente", "derecha", "frente"], esperado));
        Assert.False(PruebaDeVida.SigueLaSecuencia(["frente"], esperado));
    }

    [Fact]
    public void Se_puede_pasar_de_un_lado_al_otro_sin_detenerse_al_frente()
    {
        // Caso real del 8-dic: pedido izquierda, derecha, izquierda; la persona cruzó el frente en un solo cuadro.
        var esperado = PruebaDeVida.Esperado(new Desafio("x", [Giro.Izquierda, Giro.Derecha, Giro.Izquierda], DateTime.UtcNow));
        Assert.True(PruebaDeVida.SigueLaSecuencia(["frente", "izquierda", "derecha", "frente", "izquierda"], esperado));
    }

    [Fact]
    public void Dos_giros_al_mismo_lado_exigen_volver_al_frente_entre_ellos_y_hay_que_empezar_de_frente()
    {
        var esperado = PruebaDeVida.Esperado(new Desafio("x", [Giro.Izquierda, Giro.Izquierda, Giro.Derecha], DateTime.UtcNow));
        Assert.True(PruebaDeVida.SigueLaSecuencia(["frente", "izquierda", "frente", "izquierda", "derecha"], esperado));
        Assert.False(PruebaDeVida.SigueLaSecuencia(["frente", "izquierda", "derecha"], esperado));
        Assert.False(PruebaDeVida.SigueLaSecuencia(["izquierda", "frente", "izquierda", "derecha"], esperado));
    }

    [Fact]
    public void Un_primer_giro_al_lado_contrario_se_sigue_rechazando()
    {
        // Segundo intento del 8-dic: pedido I, D, I; se vio D, D, I (el primer giro fue al lado contrario).
        var esperado = PruebaDeVida.Esperado(new Desafio("x", [Giro.Izquierda, Giro.Derecha, Giro.Izquierda], DateTime.UtcNow));
        Assert.False(PruebaDeVida.SigueLaSecuencia(["frente", "derecha", "frente", "derecha", "izquierda"], esperado));
    }

    [Fact]
    public void Sin_caras_la_prueba_no_se_supera_y_no_entrega_selfie()
    {
        var v = Nueva(out var det, out var rec);
        using (det) using (rec)
        {
            var cuadros = Enumerable.Range(0, 10).Select(_ => { var b = new SKBitmap(320, 240); b.Erase(SKColors.Gray); return b; }).ToList();
            var r = v.Evaluar(new Desafio("x", [Giro.Izquierda, Giro.Derecha, Giro.Izquierda], DateTime.UtcNow.AddMinutes(1)), cuadros, out var mejor);
            Assert.False(r.Superada);
            Assert.Null(mejor);
            Assert.Equal(0, r.CuadrosConUnaCara);
            Assert.Contains(r.Problemas, p => p.StartsWith("La cara no se vio"));
            Assert.Contains("No hubo ningún momento mirando de frente.", r.Problemas);
            cuadros.ForEach(c => c.Dispose());
        }
    }

    [Fact]
    public void Demasiados_cuadros_se_rechazan()
    {
        var v = Nueva(out var det, out var rec);
        using (det) using (rec)
        {
            var r = v.Evaluar(new Desafio("x", [Giro.Izquierda], DateTime.UtcNow), Enumerable.Range(0, 61).Select(_ => new SKBitmap(2, 2)).ToList(), out _);
            Assert.False(r.Superada);
        }
    }
}

public class FrontalidadPruebas
{
    [Fact]
    public void La_frontalidad_no_depende_del_orden_en_que_vienen_los_ojos()
    {
        SKPoint[] a = [new(40, 50), new(70, 50), new(64, 70), new(45, 90), new(65, 90)];
        SKPoint[] b = [new(70, 50), new(40, 50), new(64, 70), new(45, 90), new(65, 90)];
        Assert.Equal(0.8, Calidad.Frontalidad(a), 3);
        Assert.Equal(Calidad.Frontalidad(a), Calidad.Frontalidad(b), 6);
    }
}
