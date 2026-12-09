using SkiaSharp;
using VerificacionIdentidad.Rostros;

namespace VerificacionIdentidad.Vida;

/// <summary>Umbrales de la prueba de vida. Valores de partida: se calibran con el registro de pruebas.</summary>
public sealed record OpcionesVida
{
    /// <summary>Cuánto debe alejarse la frontalidad de 0,5 para contar como cabeza girada.</summary>
    public double UmbralGiro { get; init; } = 0.17;

    /// <summary>Hasta cuánto puede alejarse de 0,5 para contar como mirando de frente.</summary>
    public double ToleranciaFrente { get; init; } = 0.09;

    /// <summary>Cuadros seguidos que debe durar una posición para contarla (evita que un cuadro suelto la invente).</summary>
    public int CuadrosMinimosPorPosicion { get; init; } = 2;

    /// <summary>Parte mínima de los cuadros que deben tener exactamente una cara.</summary>
    public double ParteMinimaConCara { get; init; } = 0.6;

    /// <summary>Similitud mínima entre la mejor cara de frente y las otras de frente (misma persona en toda la toma).</summary>
    public float SimilitudMinimaFrente { get; init; } = 0.55f;

    /// <summary>Lo mismo para las caras giradas, que se parecen menos aunque sea la misma persona.</summary>
    public float SimilitudMinimaGiro { get; init; } = 0.25f;

    /// <summary>Solo se comparan las caras giradas con frontalidad hasta esta distancia de 0,5. En la primera prueba
    /// real (8-dic) los giros de perfil completo llegaron a −7,7 y dieron similitud 0,22 siendo la misma persona: de
    /// perfil el modelo ya no reconoce bien.</summary>
    public double GiroMaximoParaComparar { get; init; } = 1.0;

    public int CuadrosMaximos { get; init; } = 60;
}

/// <summary>Resultado de la prueba de vida, sin imágenes.</summary>
/// <param name="Esperado">Posiciones pedidas: «frente», «izquierda», «derecha».</param>
/// <param name="Visto">Posiciones que se vieron, en orden, ya sin repeticiones.</param>
/// <param name="Frontalidades">Frontalidad de cada cuadro (null si no tenía una sola cara), para calibrar.</param>
public sealed record ResultadoVida(
    bool Superada,
    IReadOnlyList<string> Problemas,
    IReadOnlyList<string> Esperado,
    IReadOnlyList<string> Visto,
    int Cuadros,
    int CuadrosConUnaCara,
    IReadOnlyList<double?> Frontalidades,
    float? SimilitudMinimaFrente,
    float? SimilitudMinimaGiro);

/// <summary>Prueba de vida activa: la persona sigue una secuencia de giros al azar mientras la cámara toma cuadros.
/// Detecta una foto impresa o en pantalla (su frontalidad no cambia al girarla), un video grabado antes que no siga la
/// secuencia pedida y que la persona cambie a mitad de la toma. No detecta una máscara 3D ni a alguien que siga la
/// secuencia en vivo por videollamada mostrando una pantalla.</summary>
public sealed class PruebaDeVida(DetectorRostros detector, ReconocedorRostros reconocedor, OpcionesVida? opciones = null)
{
    private readonly OpcionesVida _op = opciones ?? new OpcionesVida();

    public enum Posicion { Frente, Izquierda, Derecha, Intermedia, SinCara }

    private sealed record Cuadro(int Indice, SKBitmap Imagen, Rostro? Cara, double? Frontalidad, Posicion Posicion, bool VariasCaras);

    /// <summary>Evalúa los cuadros. Si la prueba se supera, <paramref name="mejorCuadro"/> es la imagen más de frente,
    /// que se usa como selfie (así la selfie sale de la misma toma y no se puede cambiar por otra foto).</summary>
    public ResultadoVida Evaluar(Desafio desafio, IReadOnlyList<SKBitmap> imagenes, out (SKBitmap Imagen, Rostro Cara)? mejorCuadro)
    {
        mejorCuadro = null;
        var problemas = new List<string>();
        var esperado = Esperado(desafio);
        if (imagenes.Count == 0 || imagenes.Count > _op.CuadrosMaximos)
        {
            problemas.Add($"Se esperaban entre 1 y {_op.CuadrosMaximos} cuadros de la cámara.");
            return new ResultadoVida(false, problemas, esperado, [], imagenes.Count, 0, [], null, null);
        }

        var cuadros = imagenes.Select((img, i) =>
        {
            var caras = detector.Detectar(img);
            if (caras.Count != 1) return new Cuadro(i, img, null, null, Posicion.SinCara, caras.Count > 1);
            var f = Calidad.Frontalidad(caras[0].Puntos);
            return new Cuadro(i, img, caras[0], f, Clasificar(f), false);
        }).ToList();

        var conCara = cuadros.Count(c => c.Cara is not null);
        if (cuadros.Any(c => c.VariasCaras)) problemas.Add("Apareció más de una cara durante la prueba.");
        if (conCara < _op.ParteMinimaConCara * cuadros.Count) problemas.Add("La cara no se vio en buena parte de la toma: acérquese y mantenga la cara en el cuadro.");

        var visto = Secuencia(cuadros.Select(c => c.Posicion).ToList(), _op.CuadrosMinimosPorPosicion).Select(Nombre).ToList();
        if (!SigueLaSecuencia(visto, esperado))
            problemas.Add(visto.Count(v => v != "frente") == 0
                ? "No se vio girar la cabeza (una foto o una pantalla no cambian al girarlas)."
                : "Los giros no siguieron la secuencia pedida.");

        float? minFrente = null, minGiro = null;
        var frentes = cuadros.Where(c => c.Posicion == Posicion.Frente).ToList();
        if (frentes.Count > 0)
        {
            var mejor = frentes.OrderBy(c => Math.Abs(c.Frontalidad!.Value - 0.5)).ThenByDescending(c => c.Cara!.Area).First();
            var huellaMejor = Huella(mejor);
            minFrente = Muestra(frentes.Where(c => c != mejor), 4).Select(c => ReconocedorRostros.Similitud(huellaMejor, Huella(c))).DefaultIfEmpty(1f).Min();
            minGiro = Muestra(cuadros.Where(c => c.Posicion is Posicion.Izquierda or Posicion.Derecha && Math.Abs(c.Frontalidad!.Value - 0.5) <= _op.GiroMaximoParaComparar), 4)
                .Select(c => ReconocedorRostros.Similitud(huellaMejor, Huella(c))).Cast<float?>().DefaultIfEmpty(null).Min();
            if (minFrente < _op.SimilitudMinimaFrente || minGiro < _op.SimilitudMinimaGiro)
                problemas.Add("La cara no parece ser la misma durante toda la toma.");
            mejorCuadro = (mejor.Imagen, mejor.Cara!);
        }
        else problemas.Add("No hubo ningún momento mirando de frente.");

        var superada = problemas.Count == 0;
        if (!superada) mejorCuadro = null;
        return new ResultadoVida(superada, problemas, esperado, visto, cuadros.Count, conCara, cuadros.Select(c => c.Frontalidad).ToList(), minFrente, minGiro);
    }

    internal Posicion Clasificar(double f)
    {
        var d = f - 0.5;
        if (Math.Abs(d) <= _op.ToleranciaFrente) return Posicion.Frente;
        if (d >= _op.UmbralGiro) return Posicion.Izquierda;   // nariz a la derecha de la imagen: giró hacia SU izquierda
        if (d <= -_op.UmbralGiro) return Posicion.Derecha;
        return Posicion.Intermedia;
    }

    /// <summary>Lo que se pide: de frente, y después cada giro seguido de volver al frente (el último regreso es opcional).</summary>
    internal static List<string> Esperado(Desafio d)
    {
        var r = new List<string> { "frente" };
        foreach (var g in d.Pasos) { r.Add(g == Giro.Izquierda ? "izquierda" : "derecha"); r.Add("frente"); }
        return r;
    }

    /// <summary>Convierte las posiciones de cada cuadro en la secuencia de posiciones sostenidas: descarta las
    /// intermedias y los cuadros sin cara, exige que cada posición dure <paramref name="minimo"/> cuadros seguidos y une
    /// las repetidas.</summary>
    internal static List<Posicion> Secuencia(IReadOnlyList<Posicion> posiciones, int minimo)
    {
        var tramos = new List<(Posicion P, int N)>();
        foreach (var p in posiciones)
        {
            if (tramos.Count > 0 && tramos[^1].P == p) tramos[^1] = (p, tramos[^1].N + 1);
            else tramos.Add((p, 1));
        }
        var r = new List<Posicion>();
        foreach (var (p, n) in tramos)
        {
            if (p is Posicion.Intermedia or Posicion.SinCara || n < minimo) continue;
            if (r.Count == 0 || r[^1] != p) r.Add(p);
        }
        return r;
    }

    /// <summary>Debe empezar de frente y los giros deben ir en el orden pedido. Entre dos giros a lados distintos no se
    /// exige ver el frente sostenido: en la primera prueba real la persona pasó de izquierda a derecha de una vez,
    /// cruzando el frente en un solo cuadro. Entre dos giros al mismo lado sí, porque si no es un solo giro.</summary>
    internal static bool SigueLaSecuencia(IReadOnlyList<string> visto, IReadOnlyList<string> esperado) =>
        visto.Count > 0 && visto[0] == "frente"
        && visto.Where(v => v != "frente").SequenceEqual(esperado.Where(v => v != "frente"));

    private static string Nombre(Posicion p) => p switch { Posicion.Izquierda => "izquierda", Posicion.Derecha => "derecha", _ => "frente" };

    private float[] Huella(Cuadro c)
    {
        using var recorte = Alineador.Recortar(c.Imagen, c.Cara!);
        return reconocedor.Huella(recorte);
    }

    /// <summary>Hasta <paramref name="n"/> cuadros repartidos a lo largo de la toma (no todos: cada huella cuesta tiempo).</summary>
    private static IEnumerable<Cuadro> Muestra(IEnumerable<Cuadro> cuadros, int n)
    {
        var lista = cuadros.ToList();
        if (lista.Count <= n) return lista;
        return Enumerable.Range(0, n).Select(i => lista[i * (lista.Count - 1) / (n - 1)]).Distinct();
    }
}
