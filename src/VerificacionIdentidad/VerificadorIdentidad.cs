using SkiaSharp;
using VerificacionIdentidad.Cedula;
using VerificacionIdentidad.Imagenes;
using VerificacionIdentidad.Rostros;
using VerificacionIdentidad.Vida;

namespace VerificacionIdentidad;

/// <summary>Umbrales de la verificación. Los valores por defecto son de partida y deben calibrarse con fotos reales.</summary>
public sealed record OpcionesVerificacion
{
    /// <summary>Similitud mínima para decir que es la misma persona.</summary>
    public float UmbralSimilitud { get; init; } = ReconocedorRostros.UmbralOpenCv;

    /// <summary>Alrededor del umbral el resultado es «no concluyente» y decide una persona.</summary>
    public float MargenDuda { get; init; } = 0.05f;

    public float LadoMinimoCaraSelfie { get; init; } = 120;
    public float LadoMinimoCaraCedula { get; init; } = 50;
    public double NitidezMinima { get; init; } = 15;
    public double BrilloMinimo { get; init; } = 40;
    public double BrilloMaximo { get; init; } = 225;

    /// <summary>Rango aceptado de <see cref="MedidasCara.Frontalidad"/> para la selfie (fuera de él, la cara está de lado).</summary>
    public (double Min, double Max) Frontalidad { get; init; } = (0.25, 0.75);

    /// <summary>Similitud mínima entre la selfie y la mejor cara de la prueba de vida: deben ser la misma persona en la
    /// misma sesión de cámara. En la primera prueba real las caras de frente de una misma toma dieron 0,82 a 0,92.</summary>
    public float SimilitudMinimaSelfieVida { get; init; } = 0.55f;

    /// <summary>Exigir el RUT de la persona y el reverso del carnet, y que el RUT sea válido (<see cref="Rutificador"/>) y
    /// el mismo que trae el QR del reverso.</summary>
    public bool ExigirRutYReverso { get; init; } = true;

    /// <summary>Exigir que la foto del anverso sea un carnet: que se encuentre la tarjeta y que la cara esté donde va la
    /// foto. Sin esto se aceptaba cualquier foto con una cara, incluso la de la persona frente a la webcam (8-dic-2026).</summary>
    public bool ExigirCarnet { get; init; } = true;

    /// <summary>Devolver los recortes alineados en PNG (solo para la página de prueba: son imágenes biométricas).</summary>
    public bool IncluirRecortes { get; init; }
}

public enum Veredicto
{
    /// <summary>La selfie y la cédula son de la misma persona según el modelo.</summary>
    Coincide,
    /// <summary>Son personas distintas según el modelo.</summary>
    NoCoincide,
    /// <summary>No se puede decir: foto mala, falta una cara, el reverso no calza o la similitud está en la zona de duda.</summary>
    NoConcluyente,
}

public sealed record ResultadoVerificacion(
    Veredicto Veredicto,
    float? Similitud,
    float Umbral,
    IReadOnlyList<string> Problemas,
    MedidasCara? MedidasSelfie,
    MedidasCara? MedidasCedula,
    DatosReverso? Reverso,
    bool? ReversoCoincide,
    byte[]? RecorteSelfie,
    byte[]? RecorteCedula,
    ResultadoVida? Vida = null,
    float? SimilitudSelfieVida = null)
{
    /// <summary>true solo si la selfie salió de una prueba de vida superada. Aun así el resultado es una recomendación
    /// para el funcionario, nunca una aprobación automática (ver los límites en <see cref="Vida.PruebaDeVida"/>).</summary>
    public bool PruebaDeVida => Vida?.Superada == true;
}

/// <summary>Revisión inmediata de una foto del carnet, apenas se saca: si no sirve, se pide otra antes de seguir.</summary>
/// <param name="Sirve">true si la foto se puede usar.</param>
/// <param name="Problemas">Qué falló, en palabras para la persona, con lo que debe hacer.</param>
public sealed record RevisionFoto(bool Sirve, IReadOnlyList<string> Problemas, MedidasCara? Medidas = null, DatosReverso? Reverso = null, UbicacionCarnet? Carnet = null);

/// <summary>Compara la cara del anverso de la cédula con una selfie y, si se entrega, lee el reverso y lo cruza con el
/// RUN y el número de documento que escribió la persona. Las imágenes y las huellas faciales solo viven en memoria
/// durante la llamada. Es seguro usar una misma instancia desde varios hilos.</summary>
public sealed class VerificadorIdentidad : IDisposable
{
    private readonly DetectorRostros _detector;
    private readonly ReconocedorRostros _reconocedor;
    private readonly OpcionesVerificacion _op;
    private readonly PruebaDeVida _vida;
    private readonly LectorQrWeChat? _qr;

    public VerificadorIdentidad(string? carpetaModelos = null, OpcionesVerificacion? opciones = null, OpcionesVida? opcionesVida = null)
    {
        var carpeta = carpetaModelos ?? Modelos.Carpeta();
        _detector = new DetectorRostros(Path.Combine(carpeta, Modelos.Detector));
        _reconocedor = new ReconocedorRostros(Path.Combine(carpeta, Modelos.Reconocedor));
        _op = opciones ?? new OpcionesVerificacion();
        _vida = new PruebaDeVida(_detector, _reconocedor, opcionesVida);
        _qr = LectorQrWeChat.SiHayModelos(carpeta);
    }

    /// <summary>true si está el lector de QR de WeChat (sus modelos están en la carpeta).</summary>
    public bool LectorQrFuerte => _qr is not null;

    /// <summary>Verificación con una selfie suelta, SIN prueba de vida: solo para pruebas y calibración. El registro real
    /// debe usar <see cref="VerificarConVida"/>, que exige las dos cosas.</summary>
    public ResultadoVerificacion Verificar(byte[] anverso, byte[] selfie, byte[]? reverso = null, string? runEsperado = null, string? documentoEsperado = null)
    {
        var problemas = new List<string>();
        using var imgSelfie = Cargar(selfie, "selfie", problemas);
        var self = imgSelfie is null ? null : Cara(imgSelfie, "la selfie", unaSola: true, _op.LadoMinimoCaraSelfie, problemas);
        return Comparar(anverso, imgSelfie, self, reverso, runEsperado, documentoEsperado, problemas, null);
    }

    /// <summary>Verificación completa, que exige prueba de vida y selfie: <paramref name="cuadros"/> son las fotos que tomó
    /// la cámara mientras la persona seguía el <paramref name="desafio"/>, y <paramref name="selfie"/> la foto quieta y
    /// nítida que se saca al terminar, en la misma sesión de cámara. La selfie debe ser de la misma persona de la prueba
    /// de vida y es la que se compara con la cédula. Si falta algo o la prueba de vida no se supera, el veredicto es
    /// «no concluyente».</summary>
    public ResultadoVerificacion VerificarConVida(byte[] anverso, Desafio desafio, IReadOnlyList<byte[]> cuadros, byte[] selfie, byte[]? reverso = null, string? runEsperado = null, string? documentoEsperado = null)
    {
        var problemas = new List<string>();
        var imagenes = new List<SKBitmap>();
        try
        {
            foreach (var c in cuadros.Take(new OpcionesVida().CuadrosMaximos + 1))
            {
                try { imagenes.Add(Imagen.Cargar(c, ladoMaximo: 640)); }
                catch (ImagenInvalidaException) { problemas.Add("Un cuadro de la cámara no se pudo leer."); break; }
            }
            var vida = _vida.Evaluar(desafio, imagenes, out var mejor);
            problemas.AddRange(vida.Problemas);

            using var imgSelfie = Cargar(selfie, "selfie", problemas);
            var self = imgSelfie is null ? null : Cara(imgSelfie, "la selfie", unaSola: true, _op.LadoMinimoCaraSelfie, problemas);
            float? selfieVida = null;
            if (self is not null && mejor is { } m)
            {
                using var recSelfie = Alineador.Recortar(imgSelfie!, self);
                using var recVida = Alineador.Recortar(m.Imagen, m.Cara);
                selfieVida = ReconocedorRostros.Similitud(_reconocedor.Huella(recSelfie), _reconocedor.Huella(recVida));
                if (selfieVida < _op.SimilitudMinimaSelfieVida)
                    problemas.Add("La selfie no parece ser de la misma persona que hizo la prueba de vida.");
            }
            return Comparar(anverso, imgSelfie, self, reverso, runEsperado, documentoEsperado, problemas, vida) with { SimilitudSelfieVida = selfieVida };
        }
        finally
        {
            foreach (var i in imagenes) i.Dispose();
        }
    }

    /// <summary>Revisa la foto del anverso apenas se saca: que se vea una cara, de buen tamaño, nítida y sin reflejo.
    /// Así la persona repite la foto de inmediato y no después de la prueba de vida.</summary>
    public RevisionFoto RevisarAnverso(byte[] foto)
    {
        var problemas = new List<string>();
        using var img = Cargar(foto, "anverso de la cédula", problemas);
        if (img is null) return new RevisionFoto(false, problemas);
        var caras = _detector.Detectar(img);
        if (caras.Count == 0)
            return new RevisionFoto(false, ["No se ve la cara del carnet. Saque otra foto: más cerca, enfocada y sin reflejos sobre la foto."]);
        var cara = caras[0];
        UbicacionCarnet? carnet = null;
        if (_op.ExigirCarnet)
        {
            carnet = DetectorCarnet.Buscar(img);
            if (carnet is null)
                return new RevisionFoto(false, ["No se ve el carnet completo. Saque otra foto con el carnet entero sobre una mesa de otro color, sin cortarle los bordes."]);
            if (!DetectorCarnet.CaraEnSuLugar(carnet, cara))
                return new RevisionFoto(false, ["La cara no está donde va en un carnet. Saque una foto solo del anverso del carnet, entero y derecho."], Carnet: carnet);
        }
        using var recorte = Alineador.Recortar(img, cara);
        var m = Calidad.Medir(cara, recorte);
        if (m.LadoCara < _op.LadoMinimoCaraCedula) problemas.Add("La foto del carnet salió muy lejos. Saque otra con el carnet llenando el recuadro.");
        if (m.Nitidez < _op.NitidezMinima) problemas.Add("La foto del carnet salió borrosa. Saque otra con el carnet quieto un segundo.");
        if (m.Brillo < _op.BrilloMinimo) problemas.Add("La foto del carnet salió muy oscura. Saque otra con más luz.");
        if (m.Brillo > _op.BrilloMaximo) problemas.Add("La foto del carnet tiene reflejo o demasiada luz. Saque otra inclinándolo un poco.");
        return new RevisionFoto(problemas.Count == 0, problemas, m, Carnet: carnet);
    }

    /// <summary>Revisa la foto del reverso apenas se saca: que se lea el QR del Registro Civil y, si la persona ya
    /// escribió su RUN o su número de documento, que coincidan.</summary>
    /// <param name="rapido">Para el escaneo continuo de la cámara: solo los intentos baratos de lectura.</param>
    public RevisionFoto RevisarReverso(byte[] foto, string? runEsperado = null, string? documentoEsperado = null, bool rapido = false)
    {
        var problemas = new List<string>();
        using var img = Cargar(foto, "reverso", problemas, ladoMaximo: 2400);
        if (img is null) return new RevisionFoto(false, problemas);
        var d = LectorReverso.Leer(img, rapido, _qr);
        if (d.Formato is null)
            return new RevisionFoto(false, ["No se pudo leer el código QR. Saque otra foto: más cerca, con el código enfocado y sin reflejos."], Reverso: d);
        if (runEsperado is not null && Rutificador.Revisar(runEsperado) is { Valido: false } rut) problemas.Add(rut.Problema!);
        else CruzarReverso(d, runEsperado, documentoEsperado, problemas);
        return new RevisionFoto(problemas.Count == 0, problemas, Reverso: d);
    }

    private ResultadoVerificacion Comparar(byte[] anverso, SKBitmap? imgSelfie, Rostro? self, byte[]? reverso, string? runEsperado, string? documentoEsperado, List<string> problemas, ResultadoVida? vida)
    {

        DatosReverso? datosReverso = null;
        bool? reversoCoincide = null;
        if (_op.ExigirRutYReverso)
        {
            if (Rutificador.Revisar(runEsperado) is { Valido: false } rut) problemas.Add(rut.Problema!);
            if (reverso is null) { problemas.Add("Falta la foto del reverso del carnet: con su código QR se comprueba que el RUT es el de la cédula."); reversoCoincide = false; }
        }
        if (reverso is not null)
        {
            using var imgReverso = Cargar(reverso, "reverso", problemas, ladoMaximo: 2400);
            if (imgReverso is not null)
            {
                datosReverso = LectorReverso.Leer(imgReverso, wechat: _qr);
                reversoCoincide = CruzarReverso(datosReverso, runEsperado, documentoEsperado, problemas);
            }
        }

        using var imgCedula = Cargar(anverso, "anverso de la cédula", problemas);
        var cedula = imgCedula is null ? null : Cara(imgCedula, "la cédula", unaSola: false, _op.LadoMinimoCaraCedula, problemas);

        float? similitud = null;
        MedidasCara? medSelfie = null, medCedula = null;
        byte[]? pngSelfie = null, pngCedula = null;
        if (cedula is not null && self is not null)
        {
            using var recCedula = Alineador.Recortar(imgCedula!, cedula);
            using var recSelfie = Alineador.Recortar(imgSelfie!, self);
            medCedula = Calidad.Medir(cedula, recCedula);
            medSelfie = Calidad.Medir(self, recSelfie);
            RevisarCalidad(medSelfie, "selfie", problemas, revisarPose: true);
            RevisarCalidad(medCedula, "foto de la cédula", problemas, revisarPose: false);
            similitud = ReconocedorRostros.Similitud(_reconocedor.Huella(recCedula), _reconocedor.Huella(recSelfie));
            if (_op.IncluirRecortes) { pngSelfie = Png(recSelfie); pngCedula = Png(recCedula); }
        }

        var veredicto = Decidir(similitud, problemas);
        return new ResultadoVerificacion(veredicto, similitud, _op.UmbralSimilitud, problemas, medSelfie, medCedula, datosReverso, reversoCoincide, pngSelfie, pngCedula, vida);
    }

    private Veredicto Decidir(float? similitud, List<string> problemas)
    {
        if (similitud is not { } s || problemas.Count > 0) return Veredicto.NoConcluyente;
        if (Math.Abs(s - _op.UmbralSimilitud) < _op.MargenDuda)
        {
            problemas.Add("La similitud quedó muy cerca del umbral: que la revise una persona.");
            return Veredicto.NoConcluyente;
        }
        return s >= _op.UmbralSimilitud ? Veredicto.Coincide : Veredicto.NoCoincide;
    }

    private static SKBitmap? Cargar(byte[] datos, string nombre, List<string> problemas, int ladoMaximo = Imagen.LadoMaximo)
    {
        try { return Imagen.Cargar(datos, ladoMaximo); }
        catch (ImagenInvalidaException e) { problemas.Add($"No se pudo leer el {nombre}: {e.Message}"); return null; }
    }

    /// <summary>En la selfie se exige una sola cara. En la cédula se toma la más grande: la cédula chilena trae además
    /// una foto chica de seguridad, que el detector a veces también encuentra.</summary>
    private Rostro? Cara(SKBitmap img, string donde, bool unaSola, float ladoMinimo, List<string> problemas)
    {
        var caras = _detector.Detectar(img);
        if (caras.Count == 0) { problemas.Add($"No se encontró una cara en {donde}."); return null; }
        if (unaSola && caras.Count > 1) { problemas.Add($"Hay más de una cara en {donde}."); return null; }
        var cara = caras[0];
        if (Math.Min(cara.Caja.Width, cara.Caja.Height) < ladoMinimo)
            problemas.Add($"La cara de {donde} es muy chica: acerque la cámara.");
        return cara;
    }

    private void RevisarCalidad(MedidasCara m, string nombre, List<string> problemas, bool revisarPose)
    {
        if (m.Nitidez < _op.NitidezMinima) problemas.Add($"La {nombre} está borrosa.");
        if (m.Brillo < _op.BrilloMinimo) problemas.Add($"La {nombre} está muy oscura.");
        if (m.Brillo > _op.BrilloMaximo) problemas.Add($"La {nombre} tiene demasiada luz o reflejo.");
        if (revisarPose && (m.Frontalidad < _op.Frontalidad.Min || m.Frontalidad > _op.Frontalidad.Max))
            problemas.Add($"En la {nombre} la cara no mira de frente.");
    }

    internal static bool CruzarReverso(DatosReverso d, string? runEsperado, string? documentoEsperado, List<string> problemas)
    {
        if (d.Formato is null) { problemas.Add("No se encontró el código del reverso de la cédula."); return false; }
        if (!d.Interpretado) { problemas.Add("El código del reverso no tiene la forma conocida del Registro Civil."); return false; }
        var ok = true;
        if (runEsperado is not null && Rut.Leer(runEsperado) is var esperado && esperado != d.Run)
        { problemas.Add("El RUT escrito no es el del carnet: revise el RUT o use su propia cédula."); ok = false; }
        if (documentoEsperado is not null && LectorReverso.NormalizarDocumento(documentoEsperado) != d.NumeroDocumento)
        { problemas.Add("El número de documento del reverso no es el que escribió la persona."); ok = false; }
        return ok;
    }

    private static byte[] Png(SKBitmap b)
    {
        using var img = SKImage.FromBitmap(b);
        using var datos = img.Encode(SKEncodedImageFormat.Png, 100);
        return datos.ToArray();
    }

    public void Dispose()
    {
        _qr?.Dispose();
        _detector.Dispose();
        _reconocedor.Dispose();
    }
}
