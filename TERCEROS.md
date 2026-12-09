# Software y modelos de terceros

VerificacionIdentidad no incluye en el repositorio ni binarios ni modelos de terceros: las bibliotecas se descargan con
NuGet al compilar y los modelos con `scripts/descargar-modelos.sh` (que comprueba su huella SHA-256). Cada uno conserva
su licencia, que permite usarlo dentro de este proyecto. Quien distribuya el programa compilado debe incluir también
los avisos de estas licencias.

## Bibliotecas (NuGet)

| Paquete | Para qué | Licencia |
|---|---|---|
| Microsoft.ML.OnnxRuntime 1.32.0 | Ejecutar los modelos de caras | MIT (Microsoft) |
| OpenCvSharp4 4.14.0.20261127 | Acceso a OpenCV desde .NET | Apache 2.0 |
| OpenCvSharp4.official.runtime.linux-x64 4.14.0.20261127 | OpenCV compilado para Linux (detector del carnet y lector de QR de WeChat) | Apache 2.0; incluye FFmpeg (LGPL 2.1) y Tesseract (Apache 2.0) enlazados, que este proyecto no usa |
| SkiaSharp 4.154.0 y SkiaSharp.NativeAssets.Linux.NoDependencies | Leer y transformar imágenes | MIT |
| ZXing.Net 0.16.11 | Lector de QR y PDF417 de respaldo | Apache 2.0 |

La versión «slim» del runtime de OpenCV (sin FFmpeg) no sirve: no trae los módulos `contrib`, donde está el lector de
WeChat.

## Modelos (se descargan aparte)

| Modelo | Origen | Licencia |
|---|---|---|
| YuNet 2023mar (detector de caras) | [OpenCV Zoo](https://github.com/opencv/opencv_zoo/tree/main/models/face_detection_yunet) | MIT |
| SFace 2021dec (reconocimiento de caras) | [OpenCV Zoo](https://github.com/opencv/opencv_zoo/tree/main/models/face_recognition_sface) | Apache 2.0 |
| Lector de QR de WeChat (detect y sr, 2021-01-19) | [opencv_3rdparty](https://github.com/opencv/opencv_3rdparty/tree/wechat_qrcode_20210119) | Apache 2.0 |
