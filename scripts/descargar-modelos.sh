#!/usr/bin/env bash
# Descarga los dos modelos de OpenCV Zoo que usa la librería y comprueba que no fueron alterados (huella SHA-256).
#   - YuNet 2023mar (MIT): encuentra caras y cinco puntos (ojos, nariz, comisuras).
#   - SFace 2021dec (Apache 2.0): convierte una cara en 128 números para compararla con otra.
# Uso: scripts/descargar-modelos.sh   (deja los archivos en modelos/; si ya están y la huella coincide, no baja nada)
set -euo pipefail
destino="$(cd "$(dirname "$0")/.." && pwd)/modelos"
mkdir -p "$destino"
base="https://github.com/opencv/opencv_zoo/raw/main/models"
while read -r ruta huella; do
  archivo="$destino/$(basename "$ruta")"
  if [[ -f "$archivo" ]] && echo "$huella  $archivo" | sha256sum -c --status; then
    echo "Ya está: $(basename "$archivo")"; continue
  fi
  echo "Descargando $(basename "$archivo")..."
  curl -sSL --fail -o "$archivo.tmp" "$base/$ruta"
  if ! echo "$huella  $archivo.tmp" | sha256sum -c --status; then
    rm -f "$archivo.tmp"; echo "ERROR: la huella de $(basename "$archivo") no coincide; no se usa." >&2; exit 1
  fi
  mv "$archivo.tmp" "$archivo"
done <<'LISTA'
face_detection_yunet/face_detection_yunet_2023mar.onnx 8f2383e4dd3cfbb4553ea8718107fc0423210dc964f9f4280604804ed2552fa4
face_recognition_sface/face_recognition_sface_2021dec.onnx 0ba9fbfa01b5270c96627c4ef784da859931e02f04419c829e83484087c34e79
LISTA
echo "Modelos listos en $destino"
