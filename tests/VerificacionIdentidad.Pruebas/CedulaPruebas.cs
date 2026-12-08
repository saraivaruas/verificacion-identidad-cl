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
