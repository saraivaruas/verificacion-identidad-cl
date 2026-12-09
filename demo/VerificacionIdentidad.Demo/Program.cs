// Página de prueba de la librería. Recibe las fotos, las verifica en memoria y responde. No guarda fotos; solo anota
// los números de cada prueba en registros-prueba/ (ver RegistroPruebas). Solo para el equipo de desarrollo: no tiene
// sesión ni protección para exponerla en internet.
using VerificacionIdentidad;
using VerificacionIdentidad.Vida;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 40 * 1024 * 1024);
builder.Services.AddSingleton(_ => new VerificadorIdentidad(opciones: new OpcionesVerificacion { IncluirRecortes = true }));
builder.Services.AddSingleton(new Desafios());

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();

static async Task<byte[]> Bytes(IFormFile f)
{
    using var ms = new MemoryStream();
    await f.CopyToAsync(ms);
    return ms.ToArray();
}

static async Task<byte[]?> Leer(IFormCollection form, string nombre) =>
    form.Files.GetFile(nombre) is { Length: > 0 } f ? await Bytes(f) : null;

static string? Texto(IFormCollection form, string nombre) => string.IsNullOrWhiteSpace(form[nombre]) ? null : form[nombre].ToString();

static object Respuesta(ResultadoVerificacion r, long ms) => new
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
    vida = r.Vida,
    similitudSelfieVida = r.SimilitudSelfieVida,
    milisegundos = ms,
    recorteSelfie = r.RecorteSelfie is null ? null : "data:image/png;base64," + Convert.ToBase64String(r.RecorteSelfie),
    recorteCedula = r.RecorteCedula is null ? null : "data:image/png;base64," + Convert.ToBase64String(r.RecorteCedula),
};

// Se exigen prueba de vida y selfie: primero se pide un desafío (la secuencia de giros) y después se mandan los cuadros
// de la cámara junto con la selfie quieta que se saca al final. No hay ruta para verificar con una selfie subida.
app.MapPost("/desafio", (Desafios desafios) =>
{
    var d = desafios.Crear();
    return Results.Ok(new { d.Id, pasos = d.Pasos.Select(p => p == Giro.Izquierda ? "izquierda" : "derecha"), d.ExpiraUtc });
}).DisableAntiforgery();

app.MapPost("/verificar-vivo", async (HttpRequest req, VerificadorIdentidad verificador, Desafios desafios) =>
{
    var form = await req.ReadFormAsync();
    var anverso = await Leer(form, "anverso");
    var selfie = await Leer(form, "selfie");
    if (anverso is null || selfie is null) return Results.BadRequest(new { error = "Falta la foto del anverso de la cédula o la selfie." });
    var desafio = desafios.Tomar(Texto(form, "desafio"));
    if (desafio is null) return Results.BadRequest(new { error = "El desafío no existe, ya se usó o venció: repita la prueba de vida." });
    var cuadros = new List<byte[]>();
    foreach (var f in form.Files.GetFiles("cuadros")) cuadros.Add(await Bytes(f));

    var cronometro = System.Diagnostics.Stopwatch.StartNew();
    var r = verificador.VerificarConVida(anverso, desafio, cuadros, selfie, await Leer(form, "reverso"), Texto(form, "run"), Texto(form, "documento"));
    await RegistroPruebas.Anotar(r, cronometro.ElapsedMilliseconds, r.Vida);
    return Results.Ok(Respuesta(r, cronometro.ElapsedMilliseconds));
}).DisableAntiforgery();

// Revisión inmediata de una foto del carnet: si no sirve, la página pide otra antes de seguir.
app.MapPost("/revisar-carnet", async (HttpRequest req, VerificadorIdentidad verificador) =>
{
    var form = await req.ReadFormAsync();
    var foto = await Leer(form, "foto");
    var lado = Texto(form, "lado");
    if (foto is null || lado is not ("anverso" or "reverso")) return Results.BadRequest(new { error = "Falta la foto o el lado del carnet." });
    var cronometro = System.Diagnostics.Stopwatch.StartNew();
    var r = lado == "anverso" ? verificador.RevisarAnverso(foto)
        : verificador.RevisarReverso(foto, Texto(form, "run"), Texto(form, "documento"), rapido: Texto(form, "rapido") == "1");
    var camara = new { automatico = Texto(form, "automatico") == "1", videoAncho = Texto(form, "videoAncho"), videoAlto = Texto(form, "videoAlto"), bytes = foto.Length };
    await RegistroPruebas.AnotarRevision(lado, r, cronometro.ElapsedMilliseconds, camara);
    return Results.Ok(new { r.Sirve, r.Problemas, codigoLeido = r.Reverso?.Formato is not null, milisegundos = cronometro.ElapsedMilliseconds });
}).DisableAntiforgery();

app.Run();
