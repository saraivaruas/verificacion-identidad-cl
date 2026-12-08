using Microsoft.ML.OnnxRuntime;

namespace VerificacionIdentidad;

/// <summary>Dónde están los modelos ONNX y cómo se abren.</summary>
public static class Modelos
{
    public const string Detector = "face_detection_yunet_2023mar.onnx";
    public const string Reconocedor = "face_recognition_sface_2021dec.onnx";

    /// <summary>Variable de entorno para indicar la carpeta de los modelos (en producción).</summary>
    public const string VariableCarpeta = "VERIFICACION_MODELOS";

    /// <summary>Busca la carpeta «modelos»: primero la variable de entorno; si no, subiendo desde donde corre el programa.</summary>
    public static string Carpeta()
    {
        var env = Environment.GetEnvironmentVariable(VariableCarpeta);
        if (!string.IsNullOrWhiteSpace(env)) return env;
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidato = Path.Combine(dir.FullName, "modelos");
            if (File.Exists(Path.Combine(candidato, Detector))) return candidato;
        }
        throw new FileNotFoundException($"No se encontró la carpeta «modelos». Ejecute scripts/descargar-modelos.sh o defina {VariableCarpeta}.");
    }

    public static string Ruta(string archivo) => Path.Combine(Carpeta(), archivo);

    /// <summary>Sesión silenciosa: SFace declara sus pesos como entradas y ONNX Runtime avisa por cada uno.</summary>
    internal static SessionOptions OpcionesSesion() => new()
    {
        LogSeverityLevel = OrtLoggingLevel.ORT_LOGGING_LEVEL_ERROR,
        GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
        IntraOpNumThreads = Math.Clamp(Environment.ProcessorCount / 2, 1, 4),
    };
}
