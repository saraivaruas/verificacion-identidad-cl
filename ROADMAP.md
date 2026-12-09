# Plan — VerificacionIdentidad

## Objetivo
Comprobar en línea que quien se registra con un RUN y un número de documento es el titular de esa cédula, no solo
que los datos calcen entre sí. Nació como colaboración con Invest HUB, la plataforma de emprendedores de la Municipalidad de
Providencia (registro de emprendedores), donde está en evaluación. La librería compara la cara de la cédula con una
selfie y lee el código del reverso para cruzar RUN y número de documento.

## Etapas
1. **Estructura y modelos:** HECHO (8-dic-2026).
2. **Detectar caras** (YuNet): HECHO en código (8-dic-2026, `2215dae`); falta probarlo con fotos reales.
3. **Comparar caras** (alineado + SFace): HECHO en código (8-dic-2026, `1f8140a`); falta medir con fotos reales.
4. **Leer el reverso de la cédula** (QR: RUN y número de documento; dígito verificador del RUT): HECHO en código (8-dic-2026, `4d64721`); falta probar con cédulas reales (la nueva de 2025 incluida) e interpretar el PDF417 de las antiguas.
5. **Verificador completo** con controles de calidad (una sola cara, tamaño, nitidez, luz, cara de frente): HECHO en código (8-dic-2026, `b748886`); umbrales por calibrar.
6. **Página de prueba** con cámara, sin guardar las imágenes: HECHO (8-dic-2026, `8cee506`).
7. **Prueba de vida** (que la selfie no sea una foto de una pantalla o impresión): HECHA en código como prueba activa
   de giros al azar (8-dic-2026, `a38bcca`); falta probarla con personas y calibrar. Una prueba pasiva (modelo
   antisuplantación) o certificada (iBeta) queda para después.
8. **Medir con personas reales** (aciertos y falsos aceptados) y fijar el umbral: EN CURSO; primera persona el 8-dic (similitud 0,786 con su cédula). Falta probar con otras personas para medir los falsos aceptados.
8b. **Comprobar que el anverso es un carnet** y no otra foto con una cara: hecho con tarjetas sintéticas (8-dic-2026);
   falta calibrarlo con fotos reales de cédulas sobre distintas mesas. El escaneo automático con la cámara volvió con
   el detector de carnet y el lector de QR de WeChat; falta probarlo con la webcam y un carnet reales, y desde el
   teléfono (necesita https y abrir la página en la red local). La captura con la
   webcam se probó y se quitó; si se retoma, que sea con la cámara del teléfono (https) o un lector de QR más fuerte.
9. **Usarla en un sistema real (primero, Invest HUB):** solo si la etapa 8 da buenos resultados y el responsable de los datos aprueba el
   tratamiento de datos biométricos (dato sensible, Ley 21.719: consentimiento expreso, plazo de conservación,
   registro de actividades de tratamiento y política de privacidad).
