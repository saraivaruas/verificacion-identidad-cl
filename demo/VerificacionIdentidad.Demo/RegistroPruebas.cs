using System.Text.Json;
using VerificacionIdentidad;

/// <summary>Anota los números de cada verificación en <c>registros-prueba/verificaciones.jsonl</c> (una línea JSON por
/// prueba) para calibrar los umbrales. Nunca anota fotos, caras recortadas, huellas faciales, RUN ni número de documento:
/// solo el veredicto, la similitud, los problemas y las medidas. La carpeta está en .gitignore.</summary>
static class RegistroPruebas
{
    private static readonly SemaphoreSlim Candado = new(1, 1);
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static string Archivo { get; } = Path.Combine(CarpetaRaiz(), "registros-prueba", "verificaciones.jsonl");

    public static async Task Anotar(ResultadoVerificacion r, long milisegundos, object? vida = null)
    {
        var linea = JsonSerializer.Serialize(new
        {
            fechaUtc = DateTime.UtcNow,
            veredicto = r.Veredicto.ToString(),
            r.Similitud,
            r.Umbral,
            r.Problemas,
            r.MedidasSelfie,
            r.MedidasCedula,
            carnet = r.Carnet is null ? null : new { r.Carnet.PorBordes },
        reverso = r.Reverso is null ? null : new { r.Reverso.Formato, r.Reverso.Interpretado, r.Reverso.TipoDocumento },
            r.ReversoCoincide,
            r.PruebaDeVida,
            r.SimilitudSelfieVida,
            vida,
            milisegundos,
        }, Json);
        await Escribir(linea);
    }

    /// <summary>Anota la revisión inmediata de una foto del carnet (sin la foto ni los datos del QR).</summary>
    public static Task AnotarRevision(string lado, RevisionFoto r, long milisegundos, object? camara = null) => Escribir(JsonSerializer.Serialize(new
    {
        fechaUtc = DateTime.UtcNow,
        revision = lado,
        r.Sirve,
        r.Problemas,
        r.Medidas,
        camara,
        carnet = r.Carnet is null ? null : new { r.Carnet.PorBordes },
        reverso = r.Reverso is null ? null : new { r.Reverso.Formato, r.Reverso.Interpretado, r.Reverso.TipoDocumento },
        milisegundos,
    }, Json));

    private static async Task Escribir(string linea)
    {
        await Candado.WaitAsync();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Archivo)!);
            await File.AppendAllTextAsync(Archivo, linea + Environment.NewLine);
        }
        finally { Candado.Release(); }
    }

    /// <summary>Raíz del repositorio (donde está la carpeta «modelos»), para que el archivo no quede dentro de bin/.</summary>
    private static string CarpetaRaiz() => Path.GetDirectoryName(Modelos.Carpeta())!;
}
