<div align="center">

<img src="docs/icon-snipshot.png" width="96" alt="">

# Snipshot

[English](README.md) · [Deutsch](README.de.md) · **Español**

**Una herramienta de capturas de pantalla para Windows, ligera y mejor.**

Pulsa Impr Pant, desplázate hasta el momento exacto y copia. Sin cuenta atrás.

### [⬇ Descargar para Windows](https://github.com/dominikca32-maker/snipshot/releases/latest/download/Snipshot.exe)

Un solo exe de unos 284 KB, sin instalación. Windows 10 (2004 o posterior) o Windows 11.

</div>

![Seleccionar una región y anotarla](docs/annotate.png)

## ¿Qué falla en las capturas normales?

- **Te pierdes el momento.** Un menú se cierra, una ayuda emergente desaparece y la imagen que querías ya no está.
- **Las cuentas atrás estorban.** 3, 2, 1, y aun así tienes que prepararlo todo a tiempo.
- **Una pulsación, una imagen.** ¿Necesitas tres capturas? Empieza de cero tres veces.
- **Con la captura abierta, no puedes hacer nada más.** ¿La ventana equivocada está delante? Cancela y vuelve a empezar.

## Con Snipshot

- **Una grabación corta en lugar de una sola imagen.** Impr Pant graba unos segundos. No aparece nada y no hay cuenta atrás.
- **Desplázate hasta la imagen exacta.** La rueda del ratón recorre lo grabado.
- **Varias capturas de una sola grabación.** Haz clic con la rueda en cada imagen que quieras conservar y pégalas todas a la vez.
- **Reúne imágenes de varias ventanas y pestañas.** Mantén pulsado Espacio, cambia de ventana o pestaña y suelta. Lo que cambie en la pantalla se añade a la línea de tiempo, tantas veces como quieras.

## Snipshot, Recortes y Greenshot

| | Snipshot | Recortes | Greenshot |
| --- | --- | --- | --- |
| **Elegir el momento después** | 🟢 Sí, con la rueda del ratón | 🔴 No, solo un retraso de 1 a 5 s | 🔴 No, solo un retraso |
| **Varias imágenes de una captura** | 🟢 Sí, también entre pestañas | 🔴 No | 🔴 No |
| **Grabar un GIF** | 🟢 Sí | 🟢 Sí, hasta 30 s | 🔴 No |
| **Vídeo con sonido** | 🔴 No | 🟢 Sí | 🔴 No |
| **Recorte a mano alzada** | 🔴 No | 🟢 Sí | 🔴 No |
| **Anotar** | 🟢 Flechas, texto, pasos numerados y más | 🟡 Lápiz, resaltador, formas | 🟢 Flechas, texto, pasos numerados y más |
| **Ocultar** | 🟢 Pixelar, desenfocar | 🟡 Solo correos y números de teléfono | 🟢 Pixelar, desenfocar |
| **Copiar el texto de la imagen** | 🟢 Sí, sin conexión | 🟢 Sí, sin conexión, también como tabla | 🟢 Sí, con el reconocimiento de Windows |
| **Encontrar capturas antiguas** | 🟢 Historial con búsqueda y categorías | 🟡 Se guardan en una carpeta | 🟡 Se pueden guardar en una carpeta |
| **Enviar a otros** | 🟡 Compartir de Windows, Discord (extra) | 🟡 Compartir de Windows, Paint, Clipchamp | 🟢 Office, Jira, Dropbox, correo, Compartir de Windows y más |
| **Idiomas** | 🟡 3 | 🟢 Como Windows | 🟢 Más de 30 |
| **Obtenerlo** | 🟢 Un exe, 284 KB | 🟢 Incluido en Windows 11 | 🟢 Unos 4 MB, también portátil |
| **Código abierto** | 🟢 Sí, MIT | 🔴 No | 🟢 Sí, GPL |

🟢 sí · 🟡 en parte · 🔴 no, o no documentado

<sub>A 26 de diciembre de 2026: Snipshot 1.3.0, Recortes en Windows 11, Greenshot 1.3.328. Comparado a partir de la documentación y, en Greenshot, también del código fuente, no en una prueba directa. Fuentes: [Microsoft](https://support.microsoft.com/en-us/windows/use-snipping-tool-to-capture-screenshots-00246869-1843-655f-f220-97299b865f6b), [ayuda de Greenshot](https://getgreenshot.org/help/), [código fuente de Greenshot](https://github.com/greenshot/greenshot/tree/v1.3.328). ¿Algo no es correcto o está anticuado? [Avísanos](../../issues).</sub>

## El primer inicio, en 40 segundos

![La configuración inicial: diseño, teclas, prueba guiada, extras y página final](docs/setup.es.gif)

Elige un diseño, revisa las teclas y pruébalo todo una vez en la prueba guiada. O haz clic en **I'm a pro, I don't need reading** y sáltatela.

## Todos los detalles

Haz clic en una línea para abrirla.

<details>
<summary><b>Todas las funciones</b></summary>

- **Región, ventana o pantalla completa**, como en la herramienta Recortes de Windows.
- **Anota.** Lápiz, flecha, elipse, resaltador, texto, pasos numerados y pixelado o desenfoque para ocultar nombres.
- **Copia como GIF.** Las imágenes ya están grabadas; una tecla las convierte en un GIF pequeño para chats.
- **Copia el texto de la imagen.** Usa el reconocimiento de texto integrado en Windows, en tu PC y sin conexión. Las partes pixeladas o desenfocadas quedan fuera.
- **Déjala abierta y reúne más.** Si desmarcas «Cerrar tras la acción», la captura sigue abierta después de copiar, guardar, etc. «Añadir al portapapeles» suma más imágenes y texto a lo que ya contiene.
- **Fija en pantalla.** Un recorte queda flotando sobre las demás ventanas.
- **Comparte.** `S` abre la ventana Compartir de Windows con tu recorte. Las aplicaciones y los dispositivos que ofrece dependen de lo que tengas instalado. Snipshot no envía nada; de eso se encarga la aplicación que elijas.
- **Abre una imagen existente** y anótala de la misma forma.
- **Historial.** Tus últimas 100 capturas están a una tecla de distancia. Selecciona varias (círculo, Ctrl o Mayús + clic, o arrastrando un marco) para copiarlas, leer su texto, fijarlas, compartirlas, guardarlas, eliminarlas o convertirlas en un GIF. Ordénalas en tus propias categorías: esas se conservan más allá de las 100. El texto leído de la pantalla tiene su propia tarjeta (los últimos 100) y `Ctrl` + `F` lo busca. Las imágenes, los GIF y los textos se pueden excluir del historial por separado en los ajustes.

![El modo ventana resalta la ventana bajo el ratón](docs/window.png)

![Ventana del historial](docs/history.png)

</details>

<details>
<summary><b>Todas las teclas</b></summary>

| Tecla | Acción |
| --- | --- |
| `Impr Pant` | Iniciar la grabación; púlsala de nuevo para detenerla antes |
| `Ctrl` + `Impr Pant` | Abrir el historial |
| Rueda del ratón, `←` `→` | Imagen anterior / siguiente |
| Arrastrar | Seleccionar una región |
| `R`, `F`, `V` | Región, ventana, pantalla completa |
| `1` a `9`, `0` | Selección, lápiz, elipse, rectángulo, flecha, resaltador, pixelar, número, texto, desenfocar |
| Al escribir texto | `Intro` termina, `Mayús` + `Intro` nueva línea, la rueda cambia el tamaño, `Esc` descarta |
| `Ctrl` + `Z`, `Ctrl` + `Y` | Deshacer, rehacer |
| Clic con la rueda | Marcar esta imagen y continuar |
| Mantener `Espacio` | Ocultar la captura para cambiar de ventana; la grabación sigue mientras tanto (5 imágenes por segundo, solo cambios, hasta que el archivo temporal llegue a 2 GB). Al soltar siempre se añade la imagen actual |
| `Ctrl` + `C`, `Intro`, doble clic | Copiar y cerrar |
| `Ctrl` + `S` | Guardar como PNG, copiar y cerrar |
| `T` | Leer el texto de la selección (o de toda la pantalla) y copiarlo |
| `Ctrl+Mayús+C` / `Mayús+T` | Añadir la imagen / el texto reconocido al portapapeles en lugar de reemplazarlo |
| `G` | Copiar todas las imágenes como GIF (o las que hay entre la primera y la última marcada) |
| `P` | Fijar el recorte en pantalla; arrastrar lo mueve, la rueda hace zoom, clic derecho cierra |
| `S` | Compartir el recorte y todas las imágenes marcadas a través de Windows |
| `Mayús` + `S` | Copiar para Discord, reducido si hace falta (con el extra) |
| `Esc`, clic derecho | Cerrar |

En el historial, `T`, `G`, `P`, `S`, `Ctrl` + `C`, `Ctrl` + `S` y `Supr` actúan sobre la selección, `Ctrl` + `A` selecciona todo y `Ctrl` + `F` busca en los textos.

`Alt` + `Impr Pant` y `Win` + `Impr Pant` se dejan a Windows.

</details>

<details>
<summary><b>Configuración inicial</b></summary>

En el primer inicio, eliges el diseño y revisas las teclas. Después, una prueba guiada te deja practicar las más importantes, o puedes omitirla. Luego vienen los extras: el historial del portapapeles está recomendado y ya marcado, y solo se descarga al pulsar **Descargar y seguir**. En la última página también está marcado **Iniciar con Windows**, pero no **Buscar actualizaciones al iniciar**. Quita la marca de lo que no quieras. Puedes volver a abrirla en los ajustes, en **General**.

</details>

<details>
<summary><b>Ajustes</b></summary>

![Ajustes](docs/settings.es.png)

Haz clic derecho en el icono de la bandeja y abre **Ajustes**. Cada cambio se aplica al momento.

- **Captura**: duración (una imagen o 1, 2, 3, 5 o 10 segundos), imágenes por segundo (5, 10, 15 o 20), incluir el puntero del ratón (desactivado al principio) y la tecla de captura (cualquier tecla o combinación en lugar de Impr Pant)
- **Aspecto**: tema (Oscuro, Luz de día, Terminal, Neón o Windows, que sigue el modo claro/oscuro y el color de énfasis del PC) e idioma (automático, español, inglés o alemán)
- **Extras**: descargar, activar o desactivar y ajustar el historial del portapapeles y el reductor
- **General**: iniciar con Windows, qué se guarda en el historial (imágenes, GIF, textos), la carpeta de imágenes y la configuración inicial
- **Ayuda y versión**: guía, informar de un problema, pedir una función y **Buscar actualizaciones**

</details>

<details>
<summary><b>Diseños</b></summary>

![Diseños](docs/themes.es.png)

Oscuro, Luz de día, Terminal, Neón y Windows. El último sigue el modo claro u oscuro y el color de énfasis de tu PC, y cambia con ellos. Eliges el diseño en la configuración inicial o en los ajustes, en **Aspecto**; se aplica al momento, también en los extras.

</details>

<details>
<summary><b>Extras: historial del portapapeles y Reducir para Discord</b></summary>

Los dos son opcionales y solo se descargan si los marcas. Snipshot funciona sin ellos.

- **Historial del portapapeles** (38 KB): `Win` + `V` muestra lo último que copiaste, con búsqueda y fragmentos propios. Sustituye al historial de Windows mientras Snipshot está abierto; puedes elegir otra tecla en la configuración inicial o en los ajustes. [Más información](https://github.com/dominikca32-maker/snipshot-clipboard)
- **Reducir para Discord** (85 KB): crea una copia que cabe en el límite gratuito de 20 MB, al compartir en Snipshot o con clic derecho en un vídeo o imagen. [Más información](https://github.com/dominikca32-maker/snipshot-shrink)

</details>

<details>
<summary><b>Privacidad e internet</b></summary>

- **Tus capturas se quedan en tu PC.** Snipshot no tiene cuenta, publicidad ni estadísticas, y no sube nada. Si compartes una captura, la envía la aplicación que elijas.
- **Solo se conecta en dos casos:** cuando descargas o actualizas un extra y cuando busca actualizaciones. En ambos se dirige a GitHub por HTTPS, que ve tu dirección IP, como cualquier sitio web. Snipshot solo añade su nombre.
- **Los extras se comprueban.** Snipshot solo acepta archivos cuya suma de comprobación (SHA-256) está incluida en el exe.
- **OneDrive:** si Windows guarda una copia de tu carpeta Imágenes en OneDrive, las capturas guardadas y todo el historial, incluidos los textos reconocidos, acaban también en tu nube. Para evitarlo, cierra Snipshot y pon otra carpeta en `SaveDir`, en `snipshot.ini`.
- **Los textos reconocidos** se guardan en archivos de texto sin cifrar. Para evitarlo, desmarca **Textos** en **Guardar en el historial**, en los ajustes.
- **El historial del portapapeles** (extra) está cifrado con tu cuenta de Windows y omite lo que los gestores de contraseñas marcan como confidencial. Tus fragmentos son un archivo de texto legible, así que no pongas contraseñas ahí.
- **¿Quieres ocultar algo?** Para contraseñas y otros textos delicados, usa el pixelado en lugar del desenfoque, o tápalos con una forma sólida en otro programa.

</details>

<details>
<summary><b>Actualizaciones</b></summary>

En los ajustes, en **Ayuda y versión**, **Buscar actualizaciones** pregunta a GitHub el número de la última versión. Si hay una más nueva, un botón te lleva a la página de descarga.

**Buscar actualizaciones al iniciar** está desactivado hasta que lo actives. Entonces Snipshot te avisa una vez por cada versión nueva.

Nada se reemplaza por sí solo. Para actualizar, cierra Snipshot en la bandeja y reemplaza el exe antiguo; los ajustes, los extras y el historial se conservan. Si un Snipshot más nuevo trae extras más nuevos, te avisa una vez y solo los reemplaza si pulsas **Actualizar**.

</details>

<details>
<summary><b>Dónde están tus archivos</b></summary>

Las capturas guardadas van a `Pictures\Snipshot` y el historial a `Pictures\Snipshot\History`. Las categorías están en `Categories.txt`, en esa carpeta; las imágenes nunca se mueven. Las capturas eliminadas van a la papelera de reciclaje.

Los ajustes se guardan en `snipshot.ini`, junto al exe, así que la herramienta sigue siendo portátil:

```ini
Seconds=3
Fps=10
Language=auto
Theme=dark
Setup=1
Cursor=0
Updates=0
CloseAfter=1
KeepImages=1
KeepGifs=1
KeepTexts=1
Hotkey=PrintScreen
SaveDir=C:\Users\you\Pictures\Snipshot
```

</details>

<details>
<summary><b>Ayuda e ideas</b></summary>

**Ayuda e ideas**, en el menú de la bandeja y en los ajustes, abre esta guía, un informe de problema o una petición de función en GitHub. Cada extra tiene su propio botón en los ajustes. La página se abre en tu navegador; para informar necesitas una cuenta de GitHub.

</details>

<details>
<summary><b>Compilar</b></summary>

Un pequeño proyecto de C# que se compila con el compilador incluido en Windows.

No hace falta Visual Studio. En PowerShell, dentro de la carpeta del repositorio:

```powershell
.\build.ps1
```

Usa el compilador de C# incluido en Windows y crea `Snipshot.exe` junto al código fuente.

</details>

## Descarga

El exe no está firmado, así que Windows SmartScreen puede pedir confirmación la primera vez. Todas las versiones están en la [página de versiones](../../releases).

Un solo exe pequeño (unos 284 KB). Sin instalador, sin dependencias y con unos 30 MB de memoria en reposo.
Interfaz en español, inglés y alemán.

## Licencia

[MIT](LICENSE)
