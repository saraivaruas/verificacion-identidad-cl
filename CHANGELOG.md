# Registro de cambios — VerificacionIdentidad

Librería en C# (.NET 10) para comprobar que la persona de una selfie es la misma de la foto de su cédula de identidad.
Se prueba aparte, con una página de prueba propia, antes de usarse en un sistema real.

## 2026-12-15

- `CONTRIBUTING.md`: cómo contribuir, con la regla de no subir fotos de cédulas ni datos de personas reales y la licencia de los aportes.
- `CODE_OF_CONDUCT.md`: código de conducta del proyecto.
- Plantillas de *issue* (error y mejora, con el aviso de no adjuntar fotos de cédulas) y de *pull request*.
- README: invitación a colaborar, con enlaces a los issues para una primera contribución y a los que piden ayuda.

## 2026-12-08

- **Municipalidad de Providencia** (`581234c`): con su autorización, el README y el plan nombran a Invest HUB como la
  plataforma de apoyo a emprendedores de la Municipalidad de Providencia, de la que el autor es el desarrollador.
- **Colaboración con Invest HUB** (`8b4e55b`): el README suma la sección «Origen» y el plan nombra a Invest HUB (plataforma
  municipal de apoyo a emprendedores, del mismo autor) como el proyecto con el que nació la librería y donde está en
  evaluación. No se dice que esté integrada, porque aún no lo está.
- **Textos de uso general** (`8981d32`): al publicarse el repositorio se quitaron de la documentación y de los comentarios
  del código las referencias al sistema y a la institución para los que se empezó a desarrollar; el objetivo y la
  etapa 9 del plan se describen para cualquier sistema que la use. Las versiones anteriores siguen en el historial.
- **Licencia** (`c4ada1f`): el proyecto se publica como repositorio propio de Jorge bajo **PolyForm Noncommercial 1.0.0**
  (texto oficial en `LICENSE.md`): uso, cambios y distribución gratis solo para fines no comerciales (incluye
  organismos públicos como municipalidades), y toda copia debe llevar la línea `Required Notice` de `NOTICE` con el
  nombre del autor. Se eligió en vez de «MIT con cláusula no comercial» porque la MIT permite el uso comercial y
  agregarle una restricción la contradice. `TERCEROS.md` lista las licencias de las bibliotecas y modelos (MIT y
  Apache 2.0; el runtime completo de OpenCV trae además FFmpeg LGPL, que no se usa: la versión slim no sirve porque no
  trae el lector de WeChat). README con la sección de licencia y el proyecto con autor y licencia en sus datos.
- **Rutificador en la página** (`9caf0d1`): el campo «Tu RUT» es obligatorio y se revisa en el servidor mientras se
  escribe (`POST /revisar-rut`, la misma regla de la librería): ✔ y se reescribe con puntos, o ✘ con el motivo. El
  reverso pasa a ser obligatorio; al cambiar el RUT se vuelve a revisar la última foto del reverso y se avisa si su
  QR trae otro RUT. La prueba de vida no parte sin RUT válido y reverso ✔. Comprobado en el navegador: dígito malo,
  RUT de ejemplo, RUT de otra persona (rechazado contra el QR) y el propio (✔).
- **Rutificador** (`18db95e`): `Rutificador.Revisar` dice si el RUT escrito es verdadero en lo que se puede comprobar
  sin consultar al Registro Civil: solo números, puntos, guion y K; de 6 a 8 dígitos más el verificador; dígito
  verificador correcto (módulo 11); y que no sea un RUT de ejemplo (todos los dígitos iguales, 12.345.678-5,
  98.765.432-1…). Cada caso con su mensaje para la persona. Con `ExigirRutYReverso` (activado por defecto) la
  verificación exige un RUT válido y la foto del reverso, y que el RUT del QR sea el escrito («El RUT escrito no es el
  del carnet…»); si no, queda «no concluyente». La revisión inmediata del reverso también avisa si el RUT está mal
  escrito. No consulta servicios externos. 95 pruebas.
- **Prueba de vida y selfie en una ventana modal** (`cc2ca4b`): el botón abre una ventana con la cámara, el guion de
  giros y la selfie; el resultado y la constancia salen ahí mismo. La cámara se apaga apenas se saca la selfie.
  Cancelar (o Esc) cierra la ventana, apaga la cámara y descarta lo tomado sin enviar nada. Con el resultado se
  borran de la página las fotos del carnet y sus vistas previas, y los cuadros y la selfie se sueltan siempre, salga
  bien o mal. Comprobado en el navegador con una cámara simulada (verificación completa y cancelación a mitad).
- **Las imágenes solo sirven para verificar** (`224c028`, Ley 21.719: biometría = dato sensible): el formulario se lee
  entero en memoria (ASP.NET pasaba a un archivo temporal todo lo de más de 64 KB), las fotos, cuadros y selfie se
  sobrescriben con ceros apenas hay resultado (también en la revisión de cada lado del carnet), ya no se devuelven al
  navegador los recortes de la cara y todas las respuestas llevan `Cache-Control: no-store`. La respuesta trae una
  `constancia` (fecha, verificada sí/no, veredicto, prueba de vida, método) que es lo único que guardaría el sistema que la use.
  Límite honesto: .NET puede dejar copias intermedias en memoria hasta que pasa el recolector; nunca en disco ni en
  el registro.
- **Vuelve el escaneo automático del carnet** (`0dc8f95`), a pedido de Jorge («crear un escáner bueno»), con las piezas
  nuevas: el anverso manda el cuadro entero de la cámara para que el servidor encuentre la tarjeta por sus bordes, y
  se acepta recién con dos cuadros buenos seguidos; el reverso manda el recuadro guía y el servidor lo lee con WeChat. (Estos ajustes de la página quedaron en `beffb52`: el commit anterior solo traía de vuelta el escáner.)
  Comprobado en el navegador con una cámara simulada: sin código sigue buscando, y con un QR de 2,5 px por módulo
  algo desenfocado lo captura en menos de 1 s (cada lectura en el servidor tarda ~15 ms). Falta la prueba con la
  webcam y un carnet reales.
- **El anverso tiene que ser un carnet** (`ad52577`): `DetectorCarnet` busca con OpenCV un cuadrilátero grande con la
  proporción de la cédula (85,6 × 54 mm, se admite de 1,30 a 1,90 por la perspectiva; también girado o parado) y
  `RevisarAnverso` exige que la cara quede en el 45 % izquierdo de la tarjeta y mida entre el 18 % y el 65 % de su
  alto. Si no hay tarjeta pero la foto misma tiene proporción de carnet (1,45 a 1,70) se toma como ya recortada; el
  16:9 de la webcam queda fuera. Se rechaza al tiro con «No se ve el carnet completo…» o «La cara no está donde va en
  un carnet…». Se puede apagar con `ExigirCarnet = false`. El registro de pruebas anota si la tarjeta se encontró por
  sus bordes (corregido en `36700d7`: también se había puesto en el registro de verificaciones y la página no compilaba). 79 pruebas (con tarjetas sintéticas: falta calibrar con fotos reales).
- **Lector de QR de WeChat** (`31910fb`): se agrega OpenCvSharp 4.14 (con su runtime oficial para Linux x64) y el
  lector de QR de WeChat de OpenCV, que usa una red para encontrar el código y otra para agrandarlo. Sus 4 modelos
  (opencv_3rdparty, Apache 2.0, ~1 MB) se bajan con `scripts/descargar-modelos.sh` y se comprueba su huella. Banco de
  80 fotos simuladas de webcam (QR de 1,6 a 4 px por módulo, desenfoque, JPEG al 40 % e inclinación): ZXing.Net leyó
  23, el lector clásico de OpenCV 12, WeChat 45, y WeChat con realce de bordes y contraste 49. `LectorReverso.Leer`
  prueba primero WeChat y después ZXing.Net (que sigue reconociendo el PDF417). Se probó y se descartó zxing-cpp: su
  biblioteca para Linux exige glibc 2.38 (Ubuntu 24.04) y este equipo tiene 2.35. Lo que ninguno lee son códigos de
  menos de ~2 px por módulo o muy desenfocados. 75 pruebas.
- **Se quita la cámara del carnet** (`5eb5aca`): en la cuarta prueba real el escaneo del anverso aceptó al instante la
  cara de la persona que tenía delante la webcam (caras de 211 y 223 px muy nítidas; la del carnet mide ~140 px) y el
  del reverso hizo 50 intentos sin leer el QR con una cámara de 1280×720. Por decisión de Jorge el carnet vuelve a
  subirse solo como archivo, manteniendo la revisión inmediata (✔ o ✘ con qué hacer). La librería conserva
  `rapido` en la lectura del QR. **Pendiente:** el anverso acepta cualquier foto con una cara, también una que no sea
  de un carnet; hay que comprobar que la foto sea de un documento.
- **Escaneo automático de las dos caras del carnet** (`c5ce5ca`): ya no hay botón «Capturar». Al abrir la cámara, la
  página manda una foto del recuadro al servidor cada ~0,5 s (`rapido=1` para el QR) y se queda con la primera que
  sirve: la cara del carnet bien visible o el QR leído. Muestra los intentos y el motivo del último rechazo; a los
  15 s sin éxito sugiere seguir sin el reverso (es opcional) o subir una foto del teléfono. Si el QR se lee pero no
  calza con el RUN o el documento escritos, se detiene y lo dice. Para el reverso el recuadro es un cuadrado del 65 %
  del alto, para que el QR llene la imagen. El registro anota en cada revisión si fue automática, la resolución real
  de la cámara y el tamaño de la foto (sin la foto). Probado en el navegador con una cámara simulada que el escaneo
  corre, muestra los intentos y se detiene al cancelar; **falta probarlo con la cámara y el carnet reales**.
- **Lectura rápida del QR** (`b9ff60f`): en la tercera prueba real el reverso sacado con la cámara del computador se
  rechazó 6 veces seguidas (cada revisión completa tardaba ~1,2 s). `LectorReverso.Leer(img, rapido: true)` y
  `RevisarReverso(…, rapido: true)` hacen solo los intentos baratos (dos formas de blanco y negro y, si la imagen es
  chica, agrandarla), para revisar varias fotos por segundo con el código ya llenando la imagen. 72 pruebas.
- **Revisión inmediata de las fotos del carnet** (`cf3a52b`): `RevisarAnverso` comprueba apenas se saca la foto que se
  vea una cara de buen tamaño, nítida, sin oscuridad ni reflejo; `RevisarReverso`, que se lea el QR del Registro Civil
  y que coincida con el RUN y el número de documento si ya se escribieron. La página llama a `POST /revisar-carnet`
  al sacar o subir cada foto: si sirve muestra ✔; si no, la descarta, dice qué falló y qué hacer, y pide otra. La
  prueba de vida no se puede iniciar sin un anverso con ✔ (ni con un reverso aún sin revisar). La foto con la cámara
  se recorta al recuadro guía (con un margen), para que el carnet llene la imagen. El registro de pruebas anota cada
  revisión (sin la foto ni los datos del QR). 71 pruebas; probado en el navegador que una foto sin cara se descarta.
- **Lectura del QR más robusta** (`9753b19`): en la segunda prueba real el reverso fotografiado con la cámara del
  computador no se leyó. `LectorReverso.Leer` ahora prueba, en orden y hasta que uno funcione: la imagen completa con
  dos formas de pasar a blanco y negro, achicada a la mitad, agrandada 1,6 veces, cada cuadrante agrandado al doble y
  el centro agrandado. Nueva prueba con un QR chico y algo borroso en una esquina de una foto de 1920×1080. 68 pruebas;
  falta confirmarlo con la foto real del reverso.
- **Segunda prueba real y ajuste de la prueba de vida** (`660969d`): de dos intentos, uno superó la prueba de vida (selfie
  vs. toma 0,885; cara vs. cédula 0,666) y quedó «no concluyente» solo porque no se leyó el QR; el otro se rechazó sin
  motivo: el frente de la persona era 0,42 y no 0,50, y un cuadro movido cortaba el regreso al frente, con lo que dos
  giros al mismo lado se contaron como uno. Cambios: los giros se miden desde el frente propio (mediana de los 6
  primeros cuadros, entre 0,35 y 0,65); los cuadros intermedios se descartan antes de contar cuántos dura cada
  posición; tolerancia del frente 0,12 (antes 0,09); similitud mínima entre caras de frente 0,40 (antes 0,55; un
  cuadro tomado en movimiento dio 0,47). Las cuatro tomas reales quedaron como pruebas: las tres buenas pasan y la del
  primer giro al lado contrario se sigue rechazando. 67 pruebas.
- **Foto del carnet con la cámara** (`ae7a87a`): junto a cada lado del carnet hay un botón «Sacar foto con la cámara»
  para quien no tiene la foto guardada. Abre la cámara trasera del teléfono (o la del computador), sin espejo, a la
  mayor resolución disponible y con un recuadro del tamaño de una cédula como guía; la foto queda como si se hubiera
  subido. Probado en el navegador que la foto elegida se usa y se muestra; **falta probar la captura con una cámara
  real** (el navegador de pruebas no tiene cámara).
- **Prueba de vida y selfie obligatorias** (`da726d3`): `VerificarConVida` ahora exige también la selfie, una foto
  quieta y nítida que la cámara saca al terminar los giros (cuenta 3, 2, 1), en la misma sesión. La selfie debe ser
  de la misma persona que hizo la prueba de vida (similitud mínima 0,55; las caras de frente de una misma toma dieron
  0,82 a 0,92) y es la que se compara con la cédula, a mejor resolución que los cuadros de la prueba. La página de
  prueba ya no permite verificar con una selfie subida (se quitó `POST /verificar`); `Verificar` sin prueba de vida
  queda en la librería solo para pruebas. 61 pruebas.
- **Primera prueba con una persona real** (8-dic, 3 intentos, registro local): un intento superó la prueba de vida y dio
  «es la misma persona» con similitud 0,786 (umbral 0,363), cédula con QR leído y coincidente, unos 2 segundos por
  verificación. La orientación izquierda/derecha resultó correcta. Ajustes (`da430e4`): (1) entre dos giros a lados
  distintos ya no se exige ver el frente sostenido (en un intento la persona cruzó el frente en un solo cuadro y se
  rechazó); entre dos giros al mismo lado sigue exigiéndose. (2) La comparación de caras giradas solo usa giros
  moderados (frontalidad a no más de 1,0 de 0,5) con mínimo 0,25: de perfil completo la similitud bajó a 0,22 siendo
  la misma persona. Un intento cuyo primer giro fue al lado contrario se sigue rechazando. 60 pruebas.
- **Prueba de vida en la página de prueba** (`2a86923`): «Iniciar prueba de vida» enciende la cámara (vista en espejo),
  pide al servidor un desafío (`POST /desafio`), muestra en pantalla «mira de frente», «gira hacia tu izquierda o
  derecha» y «vuelve al frente» según el desafío, toma 4 cuadros por segundo durante unos 12 segundos y los manda a
  `POST /verificar-vivo`, que usa el cuadro más de frente como selfie. El resultado muestra los giros pedidos y los
  vistos, y el registro de pruebas anota las frontalidades de cada cuadro para calibrar. La selfie suelta sin prueba
  de vida sigue disponible. Probado con el servidor: desafío nuevo, rechazo del desafío reutilizado y registro.
- **Prueba de vida** (`a38bcca`): `Desafios` entrega una secuencia al azar de tres giros de cabeza (izquierda o derecha;
  8 combinaciones), de un solo uso y con 2 minutos de vigencia. `PruebaDeVida` revisa los cuadros que toma la cámara:
  la cabeza debe pasar por frente, giro, frente… en el orden pedido, sosteniendo cada posición al menos 2 cuadros.
  Una foto impresa o en pantalla no supera el giro, porque al girarla la nariz no se corre respecto de los ojos. Además
  exige una sola cara y que sea la misma persona en toda la toma. `VerificadorIdentidad.VerificarConVida` usa como
  selfie el cuadro más de frente de esa toma; si la prueba falla, el veredicto es «no concluyente». La frontalidad ya no
  depende del orden en que el modelo entrega los ojos. **Límites:** no detecta máscaras 3D ni una videollamada que siga
  la secuencia en vivo; un video grabado acierta 1 de 8 veces. Los umbrales (giro 0,17, frente 0,09) son de partida.
  57 pruebas; **falta probarla con personas**.
- **Registro de las pruebas** (`edc060d`): la página de prueba anota cada verificación en
  `registros-prueba/verificaciones.jsonl` (una línea por prueba, fuera de git) con el veredicto, la similitud, los
  problemas y las medidas, para calibrar los umbrales. No anota fotos, caras, huellas faciales, RUN ni número de
  documento.
- **Página de prueba** (`8cee506`): `demo/` levanta en `http://localhost:5095` una página para subir el anverso y el
  reverso del carnet, escribir el RUN y el número de documento y sacar la selfie con la cámara del navegador (o subir
  una foto). Muestra el veredicto, la similitud, los problemas, las medidas y las dos caras alineadas. Las fotos se
  procesan en memoria y no se guardan; es solo para el equipo de desarrollo (sin sesión). Probada en el navegador
  con imágenes sin caras.
- **Verificador completo** (`b748886`): `VerificadorIdentidad.Verificar(anverso, selfie, reverso?, run?, documento?)`
  entrega un veredicto (`Coincide`, `NoCoincide` o `NoConcluyente`), la similitud, la lista de problemas en español y
  las medidas de cada foto. Exige una sola cara en la selfie; en la cédula toma la más grande (la foto chica de
  seguridad se ignora). Revisa tamaño de la cara, nitidez, luz y que la selfie mire de frente; cerca del umbral (±0,05)
  responde «no concluyente» para que decida una persona. Si llega el reverso, cruza su RUN y número de documento con
  lo escrito. **No hay prueba de vida** (`PruebaDeVida` es siempre false): el resultado es una recomendación para el
  funcionario, no una aprobación automática. Los umbrales de calidad son de partida y deben calibrarse. 43 pruebas.
- **Reverso de la cédula** (`4d64721`): `LectorReverso` busca el QR (o el PDF417 de las cédulas anteriores a 2013) y del
  enlace del Registro Civil saca el RUN, validado con su dígito verificador (`Rut`), el tipo y el número de documento,
  normalizado sin espacios, puntos ni guiones y en mayúsculas. Solo acepta enlaces https a `registrocivil.cl`; el
  PDF417 se reconoce pero aún no se interpreta. No comprueba la vigencia. 36 pruebas, incluida la lectura de un QR
  generado dentro de una imagen del tamaño de un reverso; **falta probarlo con el reverso de una cédula real**,
  sobre todo la cédula nueva de 2025, cuyo QR podría tener otra forma.
- **Comparación de caras** (`1f8140a`): `Alineador` gira, escala y recorta la cara a 112×112 dejando ojos, nariz y boca
  en el lugar de la plantilla de ArcFace (semejanza por mínimos cuadrados con los cinco puntos). `ReconocedorRostros`
  saca con SFace una huella de 128 números normalizada y compara dos huellas por similitud coseno; el umbral publicado
  por OpenCV es 0,363 y hay que medirlo con fotos de cédulas reales. Las huellas no se guardan. 18 pruebas.
- **Detector de caras** (`2215dae`): `DetectorRostros` usa YuNet (640×640, BGR) y devuelve cada cara con su caja, su
  confianza y cinco puntos (ojos, nariz y comisuras), de la más grande a la más chica; las cajas repetidas se unen.
  `Imagen.Cargar` endereza las fotos según la marca EXIF del teléfono, rechaza archivos que no son imagen o de más de
  50 megapíxeles y trabaja con un lado mayor de 1.600 píxeles. 12 pruebas; **falta probar el detector con fotos de
  caras reales** (no hay fotos de prueba en el repositorio).
- **Estructura inicial** (`cf91573`): solución con la librería (`src/`), las pruebas (`tests/`) y una página de prueba
  (`demo/`). Usa ONNX Runtime, SkiaSharp 4.154 y ZXing.Net. Los modelos de OpenCV Zoo
  (YuNet, MIT; SFace, Apache 2.0) no se versionan: `scripts/descargar-modelos.sh` los baja y rechaza el archivo si su
  huella SHA-256 no coincide.
