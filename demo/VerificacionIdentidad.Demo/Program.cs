// Página de prueba de la librería. Recibe las fotos, las verifica en memoria y responde. No guarda fotos; solo anota
// los números de cada prueba en registros-prueba/ (ver RegistroPruebas).
// Ley 21.719 (datos biométricos, sensibles): las imágenes solo sirven para esta verificación. No tocan el disco (el
// formulario se lee entero en memoria), no vuelven al navegador (sin recortes de la cara) y apenas hay resultado se
// sobrescriben con ceros. Lo único que queda es la constancia: fecha, veredicto y si pasó la prueba de vida. Solo para el equipo de desarrollo: no tiene
// sesión ni protección para exponerla en internet.
using Microsoft.AspNetCore.Http.Features;
using VerificacionIdentidad;
using VerificacionIdentidad.Cedula;
using VerificacionIdentidad.Vida;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 40 * 1024 * 1024);
// Por defecto ASP.NET pasa a un archivo temporal todo archivo subido de más de 64 KB: aquí todo queda en memoria.
builder.Services.Configure<FormOptions>(o => { o.MemoryBufferThreshold = 40 * 1024 * 1024; o.MultipartBodyLengthLimit = 40 * 1024 * 1024; });
builder.Services.AddSingleton(_ => new VerificadorIdentidad());
builder.Services.AddSingleton(new Desafios());

var app = builder.Build();
// Que ni el navegador ni un proxy guarden copia de las respuestas.
app.Use(async (ctx, next) => { ctx.Response.Headers.CacheControl = "no-store"; await next(); });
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

// Sobrescribe con ceros las imágenes recibidas, para que no queden en la memoria del proceso esperando al recolector.
static void Borrar(IEnumerable<byte[]?> imagenes) { foreach (var b in imagenes) if (b is not null) Array.Clear(b); }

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
    // Lo único que guardaría el sistema en la cuenta de la persona: sin imágenes, sin huella de la cara, sin RUN.
    constancia = new
    {
        fechaUtc = DateTime.UtcNow,
        verificada = r.Veredicto == Veredicto.Coincide && r.PruebaDeVida,
        veredicto = r.Veredicto.ToString(),
        pruebaDeVida = r.PruebaDeVida,
        metodo = "cédula + selfie + prueba de vida",
        imagenesBorradas = true,
    },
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

    var reverso = await Leer(form, "reverso");
    var cronometro = System.Diagnostics.Stopwatch.StartNew();
    try
    {
        var r = verificador.VerificarConVida(anverso, desafio, cuadros, selfie, reverso, Texto(form, "run"), Texto(form, "documento"));
        await RegistroPruebas.Anotar(r, cronometro.ElapsedMilliseconds, r.Vida);
        return Results.Ok(Respuesta(r, cronometro.ElapsedMilliseconds));
    }
    finally { Borrar([anverso, selfie, reverso, .. cuadros]); }
}).DisableAntiforgery();

// Rutificador: la página revisa el RUT mientras se escribe, con la misma regla que la verificación.
app.MapPost("/revisar-rut", async (HttpRequest req) =>
{
    var form = await req.ReadFormAsync();
    var r = Rutificador.Revisar(Texto(form, "rut"));
    return Results.Ok(new { valido = r.Valido, r.Problema, conPuntos = r.Rut is { } x ? Rutificador.ConPuntos(x) : null });
}).DisableAntiforgery();

// Revisión inmediata de una foto del carnet: si no sirve, la página pide otra antes de seguir.
app.MapPost("/revisar-carnet", async (HttpRequest req, VerificadorIdentidad verificador) =>
{
    var form = await req.ReadFormAsync();
    var foto = await Leer(form, "foto");
    var lado = Texto(form, "lado");
    if (foto is null || lado is not ("anverso" or "reverso")) return Results.BadRequest(new { error = "Falta la foto o el lado del carnet." });
    var cronometro = System.Diagnostics.Stopwatch.StartNew();
    RevisionFoto r;
    try
    {
        r = lado == "anverso" ? verificador.RevisarAnverso(foto)
            : verificador.RevisarReverso(foto, Texto(form, "run"), Texto(form, "documento"), rapido: Texto(form, "rapido") == "1");
    }
    finally { Array.Clear(foto); }
    var camara = new { automatico = Texto(form, "automatico") == "1", videoAncho = Texto(form, "videoAncho"), videoAlto = Texto(form, "videoAlto"), bytes = foto.Length };
    await RegistroPruebas.AnotarRevision(lado, r, cronometro.ElapsedMilliseconds, camara);
    return Results.Ok(new { r.Sirve, r.Problemas, codigoLeido = r.Reverso?.Formato is not null, milisegundos = cronometro.ElapsedMilliseconds });
}).DisableAntiforgery();

app.Run();
