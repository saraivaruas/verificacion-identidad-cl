# VerificacionIdentidad

Comprueba que la persona de una selfie es la titular de la cédula de identidad chilena que presenta: detecta el
carnet en la foto, compara su cara con una selfie tomada al final de una prueba de vida (giros de cabeza al azar), lee
el QR del reverso y comprueba que el RUT escrito sea válido y el mismo del carnet. Todo corre en el propio servidor,
sin servicios externos, y las imágenes se usan solo para la verificación.

Autor: **Jorge Luis Saraiva Ruas** ([@saraivaruas](https://github.com/saraivaruas)).

## Origen: colaboración con Invest HUB

Nació como colaboración con **Invest HUB**, la plataforma de apoyo a emprendedores de la **Municipalidad de
Providencia**, de la que el autor es el desarrollador, para comprobar en línea que quien se registra es el titular de la cédula que presenta. En Invest HUB está **en
evaluación**: se integrará si las pruebas con personas reales dan buenos resultados y se aprueba el tratamiento de
datos biométricos. Se publica aparte para que cualquier sistema sin fines comerciales pueda usarla.

**Estado: en pruebas.** Ver `ROADMAP.md` y `CHANGELOG.md`.

> **Se buscan colaboradores.** Puede ayudar con pruebas, calibración y documentación; nunca publique fotos de cédulas ni datos de personas reales. Si desea empezar, vea los [issues para una primera contribución](https://github.com/saraivaruas/verificacion-identidad-cl/issues?q=is%3Aissue+is%3Aopen+label%3A%22good+first+issue%22) o los que [piden ayuda](https://github.com/saraivaruas/verificacion-identidad-cl/issues?q=is%3Aissue+is%3Aopen+label%3A%22help+wanted%22); si tiene una idea o encontró un error, [abra un issue](https://github.com/saraivaruas/verificacion-identidad-cl/issues/new/choose). Los cambios entran por *pull request* (guía en [CONTRIBUTING.md](CONTRIBUTING.md)).

## Preparar

```bash
scripts/descargar-modelos.sh
dotnet test
```

## Probar con fotos reales

```bash
dotnet run --project demo/VerificacionIdentidad.Demo --launch-profile http
```

Abrir `http://localhost:5095`. Para usar la cámara desde un teléfono la página tiene que abrirse con https (perfil
`https`, puerto 7240, con el certificado de desarrollo de .NET). Las fotos no se guardan.

## Uso desde código

```csharp
using var verificador = new VerificadorIdentidad();          // busca la carpeta «modelos» o VERIFICACION_MODELOS
var rut = Rutificador.Revisar("16.543.210-K");               // forma, dígito verificador y que no sea de ejemplo
var r = verificador.Verificar(anverso, selfie, reverso, run: "16.543.210-K", documento: "123.456.789");
// r.Veredicto: Coincide | NoCoincide | NoConcluyente; r.Problemas explica por qué.
```

Con prueba de vida: `Desafios.Crear()` entrega la secuencia de giros; la cámara toma los cuadros mientras la persona
la sigue, al final se saca la selfie, y `verificador.VerificarConVida(anverso, desafio, cuadros, selfie, …)` evalúa
todo junto. Aun así el resultado es una
recomendación para el funcionario, no una aprobación automática.

## Licencia

[PolyForm Noncommercial 1.0.0](LICENSE.md). En resumen (el texto que vale es el de la licencia):

- **Se puede** usar, copiar, modificar y distribuir **gratis para fines no comerciales**: uso personal, estudio e
  investigación, y en organizaciones benéficas, establecimientos educacionales, organismos públicos y de gobierno
  (por ejemplo, municipalidades), sin importar cómo se financien.
- **No se puede** usar con fines comerciales (venderlo, incluirlo en un producto o servicio pagado, etc.) sin un
  permiso aparte del autor.
- **Hay que nombrar al autor:** toda copia debe llevar la licencia y la línea `Required Notice` del archivo
  [NOTICE](NOTICE).
- Se entrega tal cual, sin garantías.

Para un uso comercial, escribir al autor. Las bibliotecas y modelos de terceros tienen sus propias licencias:
ver [TERCEROS.md](TERCEROS.md).
