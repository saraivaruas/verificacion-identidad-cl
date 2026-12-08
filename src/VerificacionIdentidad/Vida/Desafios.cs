using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace VerificacionIdentidad.Vida;

/// <summary>Hacia dónde debe girar la cabeza la persona, desde su propio punto de vista.</summary>
public enum Giro { Izquierda, Derecha }

/// <summary>Secuencia de giros al azar que la persona debe hacer frente a la cámara. Se usa una sola vez y vence.</summary>
public sealed record Desafio(string Id, IReadOnlyList<Giro> Pasos, DateTime ExpiraUtc);

/// <summary>Entrega desafíos y los consume. Vive en memoria del proceso: sirve para un solo servidor (como la VM del
/// DataHub); con varios servidores habría que guardarlos en la base.</summary>
public sealed class Desafios(TimeSpan? vigencia = null, int pasos = 3)
{
    private readonly ConcurrentDictionary<string, Desafio> _activos = new();
    private readonly TimeSpan _vigencia = vigencia ?? TimeSpan.FromMinutes(2);

    /// <summary>Con 3 pasos hay 8 secuencias posibles: un video grabado antes acierta 1 de cada 8 veces. Por eso esto
    /// no reemplaza la revisión del funcionario.</summary>
    public Desafio Crear()
    {
        Limpiar();
        var d = new Desafio(
            Convert.ToHexString(RandomNumberGenerator.GetBytes(16)),
            Enumerable.Range(0, pasos).Select(_ => RandomNumberGenerator.GetInt32(2) == 0 ? Giro.Izquierda : Giro.Derecha).ToArray(),
            DateTime.UtcNow + _vigencia);
        _activos[d.Id] = d;
        return d;
    }

    /// <summary>Devuelve el desafío y lo borra para que no se pueda volver a usar; null si no existe o venció.</summary>
    public Desafio? Tomar(string? id) =>
        id is not null && _activos.TryRemove(id, out var d) && d.ExpiraUtc > DateTime.UtcNow ? d : null;

    private void Limpiar()
    {
        var ahora = DateTime.UtcNow;
        foreach (var (id, d) in _activos)
            if (d.ExpiraUtc <= ahora) _activos.TryRemove(id, out _);
    }
}
