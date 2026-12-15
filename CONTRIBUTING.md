# Cómo contribuir

VerificacionIdentidad está **en pruebas** y se agradece la ayuda. Los cambios entran por *pull request* y los revisa el mantenedor.

## Antes de abrir un pull request

1. **Abra primero un issue** si el cambio es grande (un detector nuevo, un umbral, un cambio de comportamiento), para acordar el enfoque.
2. Haga un *fork* y una rama propia.
3. Prepare el entorno y corra las pruebas:

   ```bash
   scripts/descargar-modelos.sh
   dotnet test
   ```

4. Todo cambio de comportamiento debe traer pruebas en `tests/VerificacionIdentidad.Pruebas`.

## Datos personales: regla estricta

Esta librería trabaja con cédulas, caras y RUN. Por eso:

- **Nunca** suba a un *issue*, a un *pull request* ni al repositorio fotos de cédulas, selfies, RUN, números de documento ni datos de personas reales, ni propios ni ajenos.
- Las pruebas usan imágenes sintéticas. Si necesita contar el resultado de una prueba con una cédula real, descríbalo (por ejemplo: «la cédula nueva se leyó» o «no se leyó») sin adjuntar la imagen.
- Los modelos de terceros no se versionan: se bajan con `scripts/descargar-modelos.sh` (ver [TERCEROS.md](TERCEROS.md)).

## Estilo

- Mensajes de commit claros, en español, en tiempo presente («Agrega…», «Corrige…»).
- Los comentarios explican el **porqué**, no repiten el código.

## Licencia de las contribuciones

Al enviar un pull request usted acepta que su contribución se publica bajo la licencia [PolyForm Noncommercial 1.0.0](LICENSE.md) del proyecto, que no permite uso comercial. Si su interés es comercial, escriba antes al autor.
