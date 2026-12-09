# VerificacionIdentidad

Comprueba que la persona de una selfie es la titular de la cédula de identidad chilena que presenta.

**Estado: en pruebas, fuera del DataHub.** Ver `ROADMAP.md`.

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
var r = verificador.Verificar(anverso, selfie, reverso, run: "12.345.678-5", documento: "123.456.789");
// r.Veredicto: Coincide | NoCoincide | NoConcluyente; r.Problemas explica por qué.
```

Con prueba de vida: `Desafios.Crear()` entrega la secuencia de giros; la cámara toma los cuadros mientras la persona
la sigue, al final se saca la selfie, y `verificador.VerificarConVida(anverso, desafio, cuadros, selfie, …)` evalúa
todo junto. Aun así el resultado es una
recomendación para el funcionario, no una aprobación automática.
