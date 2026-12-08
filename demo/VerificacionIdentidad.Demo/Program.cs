// Página de prueba de la librería. Recibe las fotos, las verifica en memoria y responde; no guarda nada en disco ni
// en registros. Solo para probar en el equipo de desarrollo: no tiene sesión ni protección para exponerla en internet.
using VerificacionIdentidad;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 30 * 1024 * 1024);
builder.Services.AddSingleton(_ => new VerificadorIdentidad(opciones: new OpcionesVerificacion { IncluirRecortes = true }));

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapPost("/verificar", async (HttpRequest req, VerificadorIdentidad verificador) =>
{
    var form = await req.ReadFormAsync();
    async Task<byte[]?> Leer(string nombre)
    {
        if (form.Files.GetFile(nombre) is not { Length: > 0 } f) return null;
        using var ms = new MemoryStream();
        await f.CopyToAsync(ms);
        return ms.ToArray();
    }

    var anverso = await Leer("anverso");
    var selfie = await Leer("selfie");
    if (anverso is null || selfie is null) return Results.BadRequest(new { error = "Falta la foto del anverso de la cédula o la selfie." });

    var cronometro = System.Diagnostics.Stopwatch.StartNew();
    var r = verificador.Verificar(anverso, selfie, await Leer("reverso"),
        string.IsNullOrWhiteSpace(form["run"]) ? null : form["run"].ToString(),
        string.IsNullOrWhiteSpace(form["documento"]) ? null : form["documento"].ToString());

    await RegistroPruebas.Anotar(r, cronometro.ElapsedMilliseconds);

    return Results.Ok(new
    {
        veredicto = r.Veredicto.ToString(),
        similitud = r.Similitud,
        umbral = r.Umbral,
        problemas = r.Problemas,
        medidasSelfie = r.MedidasSelfie,
        medidasCedula = r.MedidasCedula,
        reverso = r.Reverso is null ? null : new { r.Reverso.Formato, run = r.Reverso.Run?.ToString(), r.Reverso.NumeroDocumento, r.Reverso.TipoDocumento, r.Reverso.Interpretado },
        reversoCoincide = r.ReversoCoincide,
        pruebaDeVida = r.PruebaDeVida,
        milisegundos = cronometro.ElapsedMilliseconds,
        recorteSelfie = r.RecorteSelfie is null ? null : "data:image/png;base64," + Convert.ToBase64String(r.RecorteSelfie),
        recorteCedula = r.RecorteCedula is null ? null : "data:image/png;base64," + Convert.ToBase64String(r.RecorteCedula),
    });
}).DisableAntiforgery();

app.Run();
