namespace VerificacionIdentidad.Cedula;

/// <summary>Resultado de revisar un RUT escrito por la persona.</summary>
/// <param name="Rut">El RUT leído, si es válido.</param>
/// <param name="Problema">Qué está mal, en palabras para la persona; null si es válido.</param>
public sealed record RevisionRut(Rut? Rut, string? Problema)
{
    public bool Valido => Problema is null;
}

/// <summary>Revisa que un RUT escrito sea verdadero en lo que se puede comprobar sin consultar al Registro Civil: que
/// tenga forma de RUT, que su dígito verificador calce (módulo 11) y que no sea uno de los RUT de ejemplo que se usan
/// para llenar formularios. Que corresponda a la persona se comprueba después, cruzándolo con el QR del carnet
/// (<see cref="VerificadorIdentidad"/>). No consulta servicios externos: la vigencia del documento la sigue revisando
/// un funcionario en el sitio del Registro Civil.</summary>
public static class Rutificador
{
    /// <summary>Cuerpos con dígito verificador correcto que se escriben para salir del paso (todos los dígitos iguales,
    /// 12.345.678-5, 98.765.432-1…).</summary>
    public static bool EsDeEjemplo(int cuerpo)
    {
        var s = cuerpo.ToString();
        return s.Distinct().Count() == 1 || "123456789".Contains(s) || "987654321".Contains(s);
    }

    public static RevisionRut Revisar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return new(null, "Escriba su RUT.");
        var t = texto.Trim();
        if (t.Any(c => !(char.IsAsciiDigit(c) || c is 'k' or 'K' or '.' or '-' or ' ')))
            return new(null, "El RUT solo puede tener números, puntos, guion y la letra K.");
        var limpio = new string(t.Where(c => char.IsAsciiDigit(c) || c is 'k' or 'K').ToArray()).ToUpperInvariant();
        if (limpio.Length is < 2 or > 9 || limpio[..^1].Contains('K'))
            return new(null, "Eso no tiene forma de RUT. Escríbalo así: 12.345.678-9.");
        var cuerpo = int.Parse(limpio[..^1]);
        if (cuerpo < 100_000) return new(null, "Eso no tiene forma de RUT. Escríbalo así: 12.345.678-9.");
        if (Rut.DigitoVerificador(cuerpo) != limpio[^1])
            return new(null, "El dígito verificador no corresponde a ese RUT: revise que esté bien escrito.");
        if (EsDeEjemplo(cuerpo)) return new(null, "Ese es un RUT de ejemplo: escriba el suyo.");
        return new(new Rut(cuerpo, limpio[^1]), null);
    }

    /// <summary>Forma con puntos, «12.345.678-5», para mostrar.</summary>
    public static string ConPuntos(Rut r) => $"{r.Cuerpo:#,0}".Replace(",", ".").Replace(" ", ".") + "-" + r.Verificador;
}
