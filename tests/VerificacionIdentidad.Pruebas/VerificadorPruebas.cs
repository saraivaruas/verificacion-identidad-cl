using SkiaSharp;
using VerificacionIdentidad.Cedula;

namespace VerificacionIdentidad.Pruebas;

public class VerificadorPruebas
{
    private static byte[] Png(int w, int h, SKColor color)
    {
        using var b = new SKBitmap(w, h);
        b.Erase(color);
        using var img = SKImage.FromBitmap(b);
        return img.Encode(SKEncodedImageFormat.Png, 100).ToArray();
    }

    [Fact]
    public void Sin_caras_el_resultado_es_no_concluyente_y_dice_por_que()
    {
        using var v = new VerificadorIdentidad();
        var r = v.Verificar(Png(800, 500, SKColors.LightBlue), Png(600, 800, SKColors.Gray));
        Assert.Equal(Veredicto.NoConcluyente, r.Veredicto);
        Assert.Null(r.Similitud);
        Assert.Contains("No se encontró una cara en la cédula.", r.Problemas);
        Assert.Contains("No se encontró una cara en la selfie.", r.Problemas);
        Assert.False(r.PruebaDeVida);
    }

    [Fact]
    public void Un_archivo_danado_no_lanza_error_y_queda_anotado()
    {
        using var v = new VerificadorIdentidad();
        var r = v.Verificar("dañado"u8.ToArray(), Png(10, 10, SKColors.Gray));
        Assert.Equal(Veredicto.NoConcluyente, r.Veredicto);
        Assert.Contains(r.Problemas, p => p.StartsWith("No se pudo leer el anverso"));
    }

    [Fact]
    public void Un_reverso_sin_codigo_se_informa()
    {
        using var v = new VerificadorIdentidad();
        var r = v.Verificar(Png(10, 10, SKColors.Gray), Png(10, 10, SKColors.Gray), reverso: Png(900, 560, SKColors.White));
        Assert.False(r.ReversoCoincide);
        Assert.Contains("No se encontró el código del reverso de la cédula.", r.Problemas);
    }

    private static readonly DatosReverso Leido = LectorReverso.InterpretarQr("https://portal.sidiv.registrocivil.cl/docstatus?RUN=12345678-5&type=CEDULA&serial=123456789");

    [Fact]
    public void El_reverso_coincide_con_lo_escrito_aunque_venga_con_puntos_y_guion()
    {
        var problemas = new List<string>();
        Assert.True(VerificadorIdentidad.CruzarReverso(Leido, "12.345.678-5", "123.456.789", problemas));
        Assert.Empty(problemas);
    }

    [Fact]
    public void Un_reverso_de_otra_persona_se_detecta()
    {
        var problemas = new List<string>();
        Assert.False(VerificadorIdentidad.CruzarReverso(Leido, "11.111.111-1", "987654321", problemas));
        Assert.Contains("El RUT escrito no es el del carnet: revise el RUT o use su propia cédula.", problemas);
        Assert.Contains("El número de documento del reverso no es el que escribió la persona.", problemas);
    }
}

public class CalidadPruebas
{
    [Fact]
    public void Una_imagen_plana_tiene_nitidez_cero_y_un_tablero_tiene_mucha()
    {
        var plana = Enumerable.Repeat(128.0, 112 * 112).ToArray();
        Assert.Equal(0, Calidad.VarianzaLaplaciano(plana, 112, 112), 6);
        var tablero = Enumerable.Range(0, 112 * 112).Select(i => (i % 112 + i / 112) % 2 == 0 ? 0.0 : 255.0).ToArray();
        Assert.True(Calidad.VarianzaLaplaciano(tablero, 112, 112) > 1000);
    }

    [Fact]
    public void La_nariz_al_medio_de_los_ojos_es_mirar_de_frente()
    {
        SKPoint[] frente = [new(40, 50), new(70, 50), new(55, 70), new(45, 90), new(65, 90)];
        SKPoint[] lado = [new(40, 50), new(70, 50), new(42, 70), new(45, 90), new(65, 90)];
        Assert.Equal(0.5, Calidad.Frontalidad(frente), 3);
        Assert.True(Calidad.Frontalidad(lado) < 0.25);
    }
}

public class VerificarConVidaPruebas
{
    private static byte[] Gris(int w, int h)
    {
        using var b = new SKBitmap(w, h);
        b.Erase(SKColors.Gray);
        using var img = SKImage.FromBitmap(b);
        return img.Encode(SKEncodedImageFormat.Png, 100).ToArray();
    }

    [Fact]
    public void Exige_la_selfie_ademas_de_la_prueba_de_vida()
    {
        using var v = new VerificadorIdentidad();
        var desafio = new VerificacionIdentidad.Vida.Desafio("x", [VerificacionIdentidad.Vida.Giro.Izquierda], DateTime.UtcNow.AddMinutes(1));
        var r = v.VerificarConVida(Gris(400, 300), desafio, Enumerable.Range(0, 8).Select(_ => Gris(320, 240)).ToList(), selfie: Gris(400, 300));
        Assert.Equal(Veredicto.NoConcluyente, r.Veredicto);
        Assert.False(r.PruebaDeVida);
        Assert.Null(r.SimilitudSelfieVida);
        Assert.Contains("No se encontró una cara en la selfie.", r.Problemas);
        Assert.Contains("No hubo ningún momento mirando de frente.", r.Problemas);
    }
}

public class RevisionFotoPruebas
{
    private static byte[] Png(SKBitmap b) { using var i = SKImage.FromBitmap(b); return i.Encode(SKEncodedImageFormat.Png, 100).ToArray(); }

    [Fact]
    public void Un_anverso_sin_cara_se_rechaza_de_inmediato_pidiendo_otra_foto()
    {
        using var v = new VerificadorIdentidad();
        using var b = new SKBitmap(800, 500); b.Erase(SKColors.LightBlue);
        var r = v.RevisarAnverso(Png(b));
        Assert.False(r.Sirve);
        Assert.Contains("Saque otra foto", r.Problemas.Single());
    }

    [Fact]
    public void Un_archivo_danado_se_rechaza_sin_error()
    {
        using var v = new VerificadorIdentidad();
        Assert.False(v.RevisarAnverso("x"u8.ToArray()).Sirve);
        Assert.False(v.RevisarReverso("x"u8.ToArray()).Sirve);
    }

    [Fact]
    public void Un_reverso_sin_qr_se_rechaza_y_uno_con_qr_de_otra_persona_tambien()
    {
        using var v = new VerificadorIdentidad();
        using var blanco = new SKBitmap(900, 560); blanco.Erase(SKColors.White);
        var sinQr = v.RevisarReverso(Png(blanco));
        Assert.False(sinQr.Sirve);
        Assert.Contains("código QR", sinQr.Problemas.Single());

        var m = new ZXing.QrCode.QRCodeWriter().encode("https://portal.sidiv.registrocivil.cl/docstatus?RUN=16543210-K&type=CEDULA&serial=123456789", ZXing.BarcodeFormat.QR_CODE, 300, 300);
        using var qr = new SKBitmap(m.Width, m.Height);
        for (var y = 0; y < m.Height; y++) for (var x = 0; x < m.Width; x++) qr.SetPixel(x, y, m[x, y] ? SKColors.Black : SKColors.White);
        Assert.True(v.RevisarReverso(Png(qr), "16.543.210-K", "123.456.789").Sirve);
        var otro = v.RevisarReverso(Png(qr), "7.003.457-3");
        Assert.False(otro.Sirve);
        Assert.Contains("El RUT escrito no es el del carnet: revise el RUT o use su propia cédula.", otro.Problemas);
        var falso = v.RevisarReverso(Png(qr), "16.543.210-4");
        Assert.False(falso.Sirve);
        Assert.Contains("dígito verificador", falso.Problemas.Single());
    }

    [Fact]
    public void Sin_rut_valido_ni_reverso_la_verificacion_no_se_da_por_buena()
    {
        using var v = new VerificadorIdentidad();
        var desafio = new VerificacionIdentidad.Vida.Desafio("x", [VerificacionIdentidad.Vida.Giro.Izquierda], DateTime.UtcNow.AddMinutes(1));
        var gris = Png(new SKBitmap(400, 300));
        var r = v.VerificarConVida(gris, desafio, [gris], gris, reverso: null, runEsperado: "11.111.111-1");
        Assert.Equal(Veredicto.NoConcluyente, r.Veredicto);
        Assert.Contains("Ese es un RUT de ejemplo: escriba el suyo.", r.Problemas);
        Assert.Contains(r.Problemas, p => p.StartsWith("Falta la foto del reverso"));
        Assert.False(r.ReversoCoincide);
    }
}
