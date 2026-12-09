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
    [InlineData(0.62, P.Frente)]
    [InlineData(0.64, P.Intermedia)]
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

/// <summary>Tomas reales del 8-dic-2026 (frontalidad de cada cuadro, sacada del registro de pruebas; sin imágenes).</summary>
public class TomasRealesPruebas
{
    private static List<double?> F(params double[] v) => v.Select(x => (double?)x).ToList();

    private static bool Pasa(IReadOnlyList<double?> fr, params Giro[] pasos)
    {
        using var det = new DetectorRostros(Modelos.Ruta(Modelos.Detector));
        using var rec = new ReconocedorRostros(Modelos.Ruta(Modelos.Reconocedor));
        var v = new PruebaDeVida(det, rec);
        return PruebaDeVida.SigueLaSecuencia(v.Visto(fr), PruebaDeVida.Esperado(new Desafio("x", pasos, DateTime.UtcNow)));
    }

    [Fact]
    public void Frente_corrido_a_0_42_y_un_cuadro_movido_entre_dos_giros_al_mismo_lado_ahora_pasa()
    {
        // Antes se rechazaba: el frente de la persona era ~0,42 y el regreso al frente entre los dos primeros giros
        // tenía un cuadro en 0,40 que lo cortaba, así que dos giros a la izquierda se contaban como uno.
        var fr = F(0.41, 0.4, 0.42, 0.45, 0.42, 0.41, 0.43, 0.4, 0.44, 0.5, 0.61, 0.48, 0.49, 0.49, 0.54, 1.21, 1.33, 1.46, 1.54, 1.53, 1.25, 1.45, 1.53, 1.07, 0.73, 0.52, 0.4, 0.51, 0.99, 1.53, 1.59, 1.2, 0.46, 0.41, 0.42, 0.49, 0.52, 0.5, 0.51, 0.49, 0.68, 1.36, 2.02, 1.33, 1.96, 1.31, 1.27, 0.89, 0.64, 0.45);
        Assert.True(Pasa(fr, Giro.Izquierda, Giro.Izquierda, Giro.Izquierda));
        Assert.False(Pasa(fr, Giro.Izquierda, Giro.Derecha, Giro.Izquierda));
    }

    [Fact]
    public void Tomas_que_ya_pasaban_siguen_pasando()
    {
        Assert.True(Pasa(F(0.54, 0.54, 0.55, 0.49, 0.47, 0.45, 0.49, 0.4, 0.01, -0.78, -3.79, -5.78, -2.29, -2.21, -2.02, -0.04, 0.37, 0.52, 0.53, -0.08, -0.95, -14.85, -24.43, -2.58, -14.83, -23.52, -0.08, 0.38, 0.53, 0.53, 0.54, 0.52, 1.54, 1.39, 1.16, 1.79, 1.18, 1.85, 1.0, 0.58, 0.45),
            Giro.Derecha, Giro.Derecha, Giro.Izquierda));
        Assert.True(Pasa(F(0.51, 0.5, 0.51, 0.53, 0.47, 0.53, 0.5, 0.49, 0.51, 0.5, 0.53, 0.51, 0.54, 0.59, 0.94, 1.46, 1.75, 1.94, 1.79, 2.05, 2.2, 1.17, 0.78, 0.56, 0.5, 0.87, 1.34, 1.54, 1.53, 1.68, 1.4, 0.49, 0.52, 0.47, 0.46, 0.47, 0.64, 2.12, 1.36, 1.51, 1.88, 1.42, 1.76, 1.63, 1.57, 1.43, 0.78, 0.6),
            Giro.Izquierda, Giro.Izquierda, Giro.Izquierda));
    }

    [Fact]
    public void La_toma_con_el_primer_giro_al_lado_contrario_se_sigue_rechazando()
    {
        var fr = F(0.47, 0.49, 0.45, 0.49, 0.49, 0.49, 0.51, 0.5, 0.51, 0.53, 0.54, 0.52, 0.48, 0.45, 0.41, 0.01, -0.31, -1.5, -3.28, -1.07, -0.62, -1.68, -1.28, -0.64, -0.25, 0.34, 0.5, 0.5, 0.53, -0.16, -7.67, -0.99, -1.7, -0.81, -1.0, -0.05, 0.38, 0.57, 0.62, 1.42, 1.32, 1.37, 1.3, 1.33, 1.42, 1.34, 1.35, 1.41, 1.33);
        Assert.False(Pasa(fr, Giro.Izquierda, Giro.Derecha, Giro.Izquierda));
    }

    [Fact]
    public void Una_foto_que_no_gira_nunca_pasa_aunque_se_mueva_un_poco()
    {
        var azar = new Random(3);
        var fr = Enumerable.Range(0, 48).Select(_ => (double?)(0.47 + azar.NextDouble() * 0.06)).ToList();
        Assert.False(Pasa(fr, Giro.Izquierda, Giro.Derecha, Giro.Izquierda));
    }

    [Fact]
    public void El_frente_propio_se_mide_al_comienzo_y_se_limita_a_un_rango_razonable()
    {
        using var det = new DetectorRostros(Modelos.Ruta(Modelos.Detector));
        using var rec = new ReconocedorRostros(Modelos.Ruta(Modelos.Reconocedor));
        var v = new PruebaDeVida(det, rec);
        Assert.Equal(0.415, v.Referencia(F(0.41, 0.4, 0.42, 0.45, 0.42, 0.41, 1.5, 1.5)), 3);
        Assert.Equal(0.65, v.Referencia(F(1.4, 1.5, 1.3)), 3);
        Assert.Equal(0.5, v.Referencia([null, null]), 3);
    }
}
