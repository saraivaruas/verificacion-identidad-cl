using SkiaSharp;
using VerificacionIdentidad.Cedula;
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
