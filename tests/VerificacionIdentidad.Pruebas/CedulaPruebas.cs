using SkiaSharp;
using VerificacionIdentidad.Cedula;
using VerificacionIdentidad.Rostros;
using ZXing;

namespace VerificacionIdentidad.Pruebas;

public class RutPruebas
{
    [Theory]
    [InlineData("12.345.678-5", "12345678-5")]
    [InlineData("123456785", "12345678-5")]
    [InlineData("11.111.111-1", "11111111-1")]
    [InlineData("10.000.013-k", "10000013-K")]
    [InlineData("1-9", "1-9")]
    public void Lee_ruts_validos_en_distintas_formas(string texto, string esperado) => Assert.Equal(esperado, Rut.Leer(texto)?.ToString());

    [Theory]
    [InlineData("12.345.678-6")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("abc")]
    [InlineData("1234567890-1")]
    public void Rechaza_ruts_con_digito_malo_o_sin_forma(string? texto) => Assert.Null(Rut.Leer(texto));
}

public class LectorReversoPruebas
{
    private const string Enlace = "https://portal.sidiv.registrocivil.cl/docstatus?RUN=12345678-5&type=CEDULA&serial=123.456.789&mrz=123456789512";

    [Fact]
    public void El_enlace_del_qr_entrega_run_tipo_y_numero_de_documento()
    {
        var d = LectorReverso.InterpretarQr(Enlace);
        Assert.True(d.Interpretado);
        Assert.Equal("12345678-5", d.Run?.ToString());
        Assert.Equal("123456789", d.NumeroDocumento);
        Assert.Equal("CEDULA", d.TipoDocumento);
    }

    [Theory]
    [InlineData("https://sitio-falso.cl/docstatus?RUN=12345678-5&serial=123456789")]
    [InlineData("http://portal.sidiv.registrocivil.cl/docstatus?RUN=12345678-5&serial=123456789")]
    [InlineData("https://registrocivil.cl.sitio-falso.com/docstatus?RUN=12345678-5&serial=123456789")]
    [InlineData("texto cualquiera")]
    public void Un_qr_que_no_es_del_registro_civil_no_se_toma_como_cedula(string texto)
    {
        var d = LectorReverso.InterpretarQr(texto);
        Assert.False(d.Interpretado);
        Assert.Null(d.Run);
    }

    [Fact]
    public void Un_run_con_digito_verificador_malo_no_se_acepta()
    {
        var d = LectorReverso.InterpretarQr(Enlace.Replace("12345678-5", "12345678-4"));
        Assert.False(d.Interpretado);
        Assert.Null(d.Run);
    }

    [Fact]
    public void Lee_el_qr_dentro_de_una_foto_mas_grande_del_reverso()
    {
        using var foto = new SKBitmap(new SKImageInfo(1200, 760, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var lienzo = new SKCanvas(foto))
        {
            lienzo.Clear(new SKColor(225, 230, 235));
            using var qr = Qr(Enlace, 260);
            using var img = SKImage.FromBitmap(qr);
            lienzo.DrawImage(img, 860, 420, new SKSamplingOptions(SKFilterMode.Nearest));
        }
        var d = LectorReverso.Leer(foto);
        Assert.Equal("QR", d.Formato);
        Assert.True(d.Interpretado);
        Assert.Equal("12345678-5", d.Run?.ToString());
    }

    [Fact]
    public void Sin_codigo_lo_dice_en_vez_de_inventar_datos()
    {
        using var foto = new SKBitmap(600, 400);
        foto.Erase(SKColors.White);
        Assert.Equal(DatosReverso.SinCodigo, LectorReverso.Leer(foto));
    }

    private static SKBitmap Qr(string texto, int lado)
    {
        var matriz = new ZXing.QrCode.QRCodeWriter().encode(texto, BarcodeFormat.QR_CODE, lado, lado);
        var b = new SKBitmap(new SKImageInfo(matriz.Width, matriz.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
        for (var y = 0; y < matriz.Height; y++)
            for (var x = 0; x < matriz.Width; x++)
                b.SetPixel(x, y, matriz[x, y] ? SKColors.Black : SKColors.White);
        return b;
    }
}

public class LectorReversoRobustoPruebas
{
    private const string Enlace = "https://portal.sidiv.registrocivil.cl/docstatus?RUN=12345678-5&type=CEDULA&serial=123456789";

    [Fact]
    public void Lee_un_qr_chico_y_borroso_en_una_esquina_de_una_foto_grande()
    {
        // Simula una foto de cámara de computador: el QR ocupa poco y está algo desenfocado.
        using var foto = new SKBitmap(new SKImageInfo(1920, 1080, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var lienzo = new SKCanvas(foto))
        {
            lienzo.Clear(new SKColor(200, 205, 210));
            var m = new ZXing.QrCode.QRCodeWriter().encode(Enlace, ZXing.BarcodeFormat.QR_CODE, 0, 0);
            using var qr = new SKBitmap(m.Width, m.Height);
            for (var y = 0; y < m.Height; y++) for (var x = 0; x < m.Width; x++) qr.SetPixel(x, y, m[x, y] ? new SKColor(40, 40, 50) : new SKColor(235, 235, 230));
            using var img = SKImage.FromBitmap(qr);
            using var desenfoque = new SKPaint { ImageFilter = SKImageFilter.CreateBlur(1.2f, 1.2f) };
            lienzo.DrawImage(img, new SKRect(1500, 700, 1500 + 150, 700 + 150), new SKSamplingOptions(SKFilterMode.Linear), desenfoque);
        }
        var d = LectorReverso.Leer(foto);
        Assert.True(d.Interpretado);
        Assert.Equal("12345678-5", d.Run?.ToString());
    }
}

public class LecturaRapidaPruebas
{
    [Fact]
    public void La_lectura_rapida_lee_un_qr_que_llena_la_imagen_aunque_sea_chico()
    {
        // Así llega en el escaneo continuo: recortado al recuadro cuadrado, a la resolución de una webcam.
        var m = new ZXing.QrCode.QRCodeWriter().encode("https://portal.sidiv.registrocivil.cl/docstatus?RUN=12345678-5&type=CEDULA&serial=123456789&mrz=123456789512345", ZXing.BarcodeFormat.QR_CODE, 0, 0);
        using var qr = new SKBitmap(m.Width, m.Height);
        for (var y = 0; y < m.Height; y++) for (var x = 0; x < m.Width; x++) qr.SetPixel(x, y, m[x, y] ? SKColors.Black : SKColors.White);
        using var foto = new SKBitmap(new SKImageInfo(360, 360, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var lienzo = new SKCanvas(foto))
        {
            lienzo.Clear(SKColors.White);
            using var img = SKImage.FromBitmap(qr);
            lienzo.DrawImage(img, new SKRect(20, 20, 340, 340), new SKSamplingOptions(SKFilterMode.Linear));
        }
        Assert.True(LectorReverso.Leer(foto, rapido: true).Interpretado);
    }
}

public class LectorQrWeChatPruebas
{
    private const string Enlace = "https://portal.sidiv.registrocivil.cl/docstatus?RUN=12345678-5&type=CEDULA&serial=123456789&mrz=123456789512345";

    /// <summary>Foto gris de 1280×720 con el QR a <paramref name="pxPorModulo"/> píxeles por módulo y desenfocado.</summary>
    private static SKBitmap Foto(double pxPorModulo, float desenfoque)
    {
        var m = new ZXing.QrCode.QRCodeWriter().encode(Enlace, ZXing.BarcodeFormat.QR_CODE, 0, 0);
        using var qr = new SKBitmap(m.Width, m.Height);
        for (var y = 0; y < m.Height; y++) for (var x = 0; x < m.Width; x++) qr.SetPixel(x, y, m[x, y] ? new SKColor(30, 30, 30) : new SKColor(225, 225, 225));
        var foto = new SKBitmap(new SKImageInfo(1280, 720, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var lienzo = new SKCanvas(foto);
        lienzo.Clear(new SKColor(170, 170, 170));
        var lado = (float)(m.Width * pxPorModulo);
        using var img = SKImage.FromBitmap(qr);
        using var pincel = new SKPaint { ImageFilter = desenfoque > 0 ? SKImageFilter.CreateBlur(desenfoque, desenfoque) : null };
        lienzo.DrawImage(img, new SKRect(600, 250, 600 + lado, 250 + lado), new SKSamplingOptions(SKFilterMode.Linear), pincel);
        return foto;
    }

    [Fact]
    public void WeChat_lee_un_qr_chico_y_desenfocado_que_ZXing_no_lee()
    {
        using var lector = new LectorQrWeChat(Modelos.Carpeta());
        using var foto = Foto(2.5, 0.8f);
        Assert.False(LectorReverso.Leer(foto).Interpretado);                 // solo ZXing.Net
        var d = LectorReverso.Leer(foto, wechat: lector);
        Assert.True(d.Interpretado);
        Assert.Equal("12345678-5", d.Run?.ToString());
    }

    [Fact]
    public void Sin_codigo_WeChat_no_inventa_nada()
    {
        using var lector = new LectorQrWeChat(Modelos.Carpeta());
        using var gris = new SKBitmap(800, 600); gris.Erase(SKColors.Gray);
        Assert.Empty(lector.Leer(gris));
        Assert.Equal(DatosReverso.SinCodigo, LectorReverso.Leer(gris, wechat: lector));
    }

    [Fact]
    public void Sin_los_modelos_no_hay_lector_WeChat_y_todo_sigue_con_ZXing()
    {
        Assert.Null(LectorQrWeChat.SiHayModelos(Path.GetTempPath()));
        using var v = new VerificadorIdentidad();
        Assert.True(v.LectorQrFuerte);
    }
}

public class DetectorCarnetPruebas
{
    /// <summary>Foto de 1280×960 con una tarjeta clara de <paramref name="ancho"/> px (proporción de cédula) sobre una mesa
    /// oscura, girada <paramref name="grados"/>.</summary>
    private static SKBitmap Mesa(float ancho, float grados = 0)
    {
        var b = new SKBitmap(new SKImageInfo(1280, 960, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var c = new SKCanvas(b);
        c.Clear(new SKColor(70, 55, 40));
        c.Translate(640, 480); c.RotateDegrees(grados);
        var alto = ancho / (float)DetectorCarnet.Proporcion;
        using var tarjeta = new SKPaint { Color = new SKColor(215, 225, 235), IsAntialias = true };
        c.DrawRoundRect(new SKRect(-ancho / 2, -alto / 2, ancho / 2, alto / 2), 18, 18, tarjeta);
        using var foto = new SKPaint { Color = new SKColor(150, 140, 130) };
        c.DrawRect(new SKRect(-ancho / 2 + ancho * 0.05f, -alto / 2 + alto * 0.2f, -ancho / 2 + ancho * 0.32f, alto / 2 - alto * 0.12f), foto);
        return b;
    }

    private static Rostro CaraEn(float x, float y, float lado) => new(new SKRect(x - lado / 2, y - lado / 2, x + lado / 2, y + lado / 2), 0.9f, new SKPoint[5]);

    [Fact]
    public void Encuentra_la_tarjeta_sobre_la_mesa_aunque_este_girada()
    {
        foreach (var grados in new[] { 0f, 12f, -25f, 90f })
        {
            using var foto = Mesa(800, grados);
            var u = DetectorCarnet.Buscar(foto);
            Assert.NotNull(u);
            Assert.True(u.PorBordes, $"girada {grados}°");
        }
    }

    [Fact]
    public void La_cara_a_la_izquierda_y_del_tamano_de_la_foto_del_carnet_esta_en_su_lugar()
    {
        using var foto = Mesa(800);
        var u = DetectorCarnet.Buscar(foto)!;
        // Tarjeta de 800×505 centrada: va de x 240 a 1040 y de y 228 a 732. La foto ocupa x 280–496.
        Assert.True(DetectorCarnet.CaraEnSuLugar(u, CaraEn(390, 470, 170)));
        Assert.False(DetectorCarnet.CaraEnSuLugar(u, CaraEn(800, 470, 170)));     // a la derecha: no es el anverso
        Assert.False(DetectorCarnet.CaraEnSuLugar(u, CaraEn(390, 470, 450)));     // más grande que la foto del carnet
        Assert.False(DetectorCarnet.CaraEnSuLugar(u, CaraEn(120, 470, 170)));     // fuera de la tarjeta
    }

    [Fact]
    public void Una_cara_frente_a_la_webcam_sin_tarjeta_no_es_un_carnet()
    {
        // Escena de webcam 16:9 sin ninguna tarjeta: no hay borde rectangular y la imagen no tiene proporción de carnet.
        using var b = new SKBitmap(new SKImageInfo(1280, 720, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var c = new SKCanvas(b))
        {
            c.Clear(new SKColor(120, 110, 100));
            using var p = new SKPaint { Color = new SKColor(200, 160, 130), IsAntialias = true };
            c.DrawOval(new SKRect(500, 150, 780, 520), p);
        }
        Assert.Null(DetectorCarnet.Buscar(b));
    }

    [Fact]
    public void Una_foto_ya_recortada_al_carnet_se_toma_entera()
    {
        using var b = new SKBitmap(856, 540); b.Erase(new SKColor(215, 225, 235));
        var u = DetectorCarnet.Buscar(b);
        Assert.NotNull(u);
        Assert.False(u.PorBordes);
        Assert.True(DetectorCarnet.CaraEnSuLugar(u, CaraEn(200, 290, 180)));
    }
}

public class RutificadorPruebas
{
    [Theory]
    [InlineData("16.543.210-K")]
    [InlineData("16543210-k")]
    [InlineData("16543210K")]
    [InlineData(" 7.003.457-3 ")]
    public void Un_rut_bien_escrito_y_con_su_digito_es_valido(string texto)
    {
        var r = Rutificador.Revisar(texto);
        Assert.True(r.Valido, r.Problema);
        Assert.NotNull(r.Rut);
    }

    [Theory]
    [InlineData(null, "Escriba su RUT.")]
    [InlineData("   ", "Escriba su RUT.")]
    [InlineData("16.543.210-4", "dígito verificador")]
    [InlineData("16543210/K", "solo puede tener")]
    [InlineData("1-9", "no tiene forma")]
    [InlineData("1234567890-1", "no tiene forma")]
    [InlineData("12.345.678-5", "de ejemplo")]
    [InlineData("11.111.111-1", "de ejemplo")]
    [InlineData("1K2.345-6", "no tiene forma")]
    public void Un_rut_invalido_o_de_ejemplo_se_rechaza_diciendo_por_que(string? texto, string motivo)
    {
        var r = Rutificador.Revisar(texto);
        Assert.False(r.Valido);
        Assert.Contains(motivo, r.Problema);
    }

    [Fact]
    public void Todo_rut_que_acepta_tiene_digito_correcto()
    {
        for (var cuerpo = 1_000_000; cuerpo < 1_000_400; cuerpo++)
        {
            var bueno = Rut.DigitoVerificador(cuerpo);
            Assert.True(Rutificador.Revisar($"{cuerpo}-{bueno}").Valido || Rutificador.EsDeEjemplo(cuerpo));
            foreach (var malo in "0123456789K".Where(c => c != bueno))
                Assert.False(Rutificador.Revisar($"{cuerpo}-{malo}").Valido);
        }
    }

    [Fact]
    public void Se_muestra_con_puntos()
    {
        Assert.Equal("16.543.210-K", Rutificador.ConPuntos(Rutificador.Revisar("16543210k").Rut!.Value));
        Assert.Equal("7.003.457-3", Rutificador.ConPuntos(Rutificador.Revisar("7003457-3").Rut!.Value));
    }
}
