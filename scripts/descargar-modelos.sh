#!/usr/bin/env bash
# Descarga los modelos de OpenCV Zoo que usa la librería y comprueba que no fueron alterados (huella SHA-256).
#   - YuNet 2023mar (MIT): encuentra caras y cinco puntos (ojos, nariz, comisuras).
#   - SFace 2021dec (Apache 2.0): convierte una cara en 128 números para compararla con otra.
#   - Lector de QR de WeChat (opencv_3rdparty, Apache 2.0): red que encuentra el QR y otra que lo agranda.
# Uso: scripts/descargar-modelos.sh   (deja los archivos en modelos/; si ya están y la huella coincide, no baja nada)
set -euo pipefail
destino="$(cd "$(dirname "$0")/.." && pwd)/modelos"
mkdir -p "$destino"
while read -r url huella; do
  nombre="${url##*#}"; [[ "$nombre" == "$url" ]] && nombre="$(basename "$url")"
  url="${url%%#*}"
  archivo="$destino/$nombre"
  if [[ -f "$archivo" ]] && echo "$huella  $archivo" | sha256sum -c --status; then
    echo "Ya está: $(basename "$archivo")"; continue
  fi
  echo "Descargando $(basename "$archivo")..."
  curl -sSL --fail -o "$archivo.tmp" "$url"
  if ! echo "$huella  $archivo.tmp" | sha256sum -c --status; then
    rm -f "$archivo.tmp"; echo "ERROR: la huella de $(basename "$archivo") no coincide; no se usa." >&2; exit 1
  fi
  mv "$archivo.tmp" "$archivo"
done <<'LISTA'
https://github.com/opencv/opencv_zoo/raw/main/models/face_detection_yunet/face_detection_yunet_2023mar.onnx 8f2383e4dd3cfbb4553ea8718107fc0423210dc964f9f4280604804ed2552fa4
https://github.com/opencv/opencv_zoo/raw/main/models/face_recognition_sface/face_recognition_sface_2021dec.onnx 0ba9fbfa01b5270c96627c4ef784da859931e02f04419c829e83484087c34e79
https://raw.githubusercontent.com/opencv/opencv_3rdparty/wechat_qrcode_20210119/detect.prototxt#wechat_detect.prototxt e8acfc395caf443a47f15686a9b9207b36cb8f7e6ceb8fbaf6466665e68a9466
https://raw.githubusercontent.com/opencv/opencv_3rdparty/wechat_qrcode_20210119/detect.caffemodel#wechat_detect.caffemodel cc49b8c9babaf45f3037610fe499df38c8819ebda29e90ca9f2e33270f6ef809
https://raw.githubusercontent.com/opencv/opencv_3rdparty/wechat_qrcode_20210119/sr.prototxt#wechat_sr.prototxt 8ae41acba97e8b4a8e741ee350481e49b8e01d787193f470a4c95ee1c02d5b61
https://raw.githubusercontent.com/opencv/opencv_3rdparty/wechat_qrcode_20210119/sr.caffemodel#wechat_sr.caffemodel e5d36889d8e6ef2f1c1f515f807cec03979320ac81792cd8fb927c31fd658ae3
LISTA
echo "Modelos listos en $destino"
