namespace VerificacionIdentidad.Cedula;

/// <summary>RUN/RUT chileno: cuerpo numérico y dígito verificador (módulo 11).</summary>
public readonly record struct Rut(int Cuerpo, char Verificador)
{
    /// <summary>Lee «12.345.678-5», «12345678-5» o «123456785»; null si no tiene forma de RUT o el dígito no calza.</summary>
    public static Rut? Leer(string? texto)
    {
        var limpio = new string((texto ?? "").Where(c => char.IsAsciiDigit(c) || c is 'k' or 'K').ToArray()).ToUpperInvariant();
        if (limpio.Length is < 2 or > 9) return null;
        if (!int.TryParse(limpio[..^1], out var cuerpo) || cuerpo <= 0) return null;
        var dv = limpio[^1];
        return dv == DigitoVerificador(cuerpo) ? new Rut(cuerpo, dv) : null;
    }

    public static char DigitoVerificador(int cuerpo)
    {
        int suma = 0, factor = 2;
        for (var n = cuerpo; n > 0; n /= 10)
        {
            suma += n % 10 * factor;
            factor = factor == 7 ? 2 : factor + 1;
        }
        return (11 - suma % 11) switch { 11 => '0', 10 => 'K', var d => (char)('0' + d) };
    }

    /// <summary>Forma sin puntos, «12345678-5», la que usa el DataHub para comparar.</summary>
    public override string ToString() => $"{Cuerpo}-{Verificador}";
}
