# Registro de cambios — VerificacionIdentidad

Librería en C# (.NET 10) para comprobar que la persona de una selfie es la misma de la foto de su cédula de identidad.
Se prueba aparte del DataHub; si los resultados son buenos se integra al registro de emprendedores.

## 2026-12-08

- **Estructura inicial** (`cf91573`): solución con la librería (`src/`), las pruebas (`tests/`) y una página de prueba
  (`demo/`). Usa ONNX Runtime, SkiaSharp 4.154 (la misma versión del DataHub) y ZXing.Net. Los modelos de OpenCV Zoo
  (YuNet, MIT; SFace, Apache 2.0) no se versionan: `scripts/descargar-modelos.sh` los baja y rechaza el archivo si su
  huella SHA-256 no coincide.
