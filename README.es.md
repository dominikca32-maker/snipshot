# Snipshot

[English](README.md) · [Deutsch](README.de.md) · **Español**

**Una herramienta de capturas de pantalla para Windows, ligera y mejor.**

Pulsa Impr Pant, desplázate hasta el momento exacto y copia. Sin cuenta atrás.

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
- **Cambia de ventana sin salir.** Mantén pulsado Espacio, cambia de ventana y suelta.
- **Región, ventana o pantalla completa**, como en la herramienta Recortes de Windows.
- **Anota.** Lápiz, flecha, elipse, resaltador, pasos numerados y pixelado para ocultar nombres.
- **Historial.** Tus últimas 100 capturas están a una tecla de distancia.

![El modo ventana resalta la ventana bajo el ratón](docs/window.png)

![Ventana del historial](docs/history.png)

## Acerca de Snipshot

Un solo exe de menos de 100 KB. Sin instalador, sin dependencias y con unos 30 MB de memoria en reposo.
Un único archivo de C# que se compila con el compilador incluido en Windows.
Interfaz en español, inglés y alemán.

## Descarga

Descarga `Snipshot.exe` de la [última versión](../../releases/latest) y ejecútalo.
Windows 10 (2004 o posterior) o Windows 11.

El exe no está firmado, así que Windows SmartScreen puede pedir confirmación la primera vez.

## Ajustes

Haz clic derecho en el icono de la bandeja:

- **Duración de la captura**: inmediata (una sola imagen) o 1, 2, 3, 5 o 10 segundos
- **Imágenes por segundo**: 5, 10, 15 o 20
- **Idioma**: automático, español, inglés o alemán
- **Iniciar con Windows**
- **Abrir carpeta de imágenes**

Los ajustes se guardan en `snipshot.ini`, junto al exe, así que la herramienta sigue siendo portátil:

```ini
Seconds=3
Fps=10
Language=auto
SaveDir=C:\Users\you\Pictures\Snipshot
```

Las capturas guardadas van a `Pictures\Snipshot` y el historial a `Pictures\Snipshot\Verlauf`.

## Teclas

| Tecla | Acción |
| --- | --- |
| `Impr Pant` | Iniciar la grabación; púlsala de nuevo para detenerla antes |
| `Ctrl` + `Impr Pant` | Abrir el historial |
| Rueda del ratón, `←` `→` | Imagen anterior / siguiente |
| Arrastrar | Seleccionar una región |
| `R`, `F`, `V` | Región, ventana, pantalla completa |
| `1` a `8` | Selección, lápiz, elipse, rectángulo, flecha, resaltador, pixelar, número |
| `Ctrl` + `Z`, `Ctrl` + `Y` | Deshacer, rehacer |
| Clic con la rueda | Marcar esta imagen y continuar |
| Mantener `Espacio` | Ocultar la captura para cambiar de ventana |
| `Ctrl` + `C`, `Intro`, doble clic | Copiar y cerrar |
| `Ctrl` + `S` | Guardar como PNG, copiar y cerrar |
| `Esc`, clic derecho | Cerrar |

`Alt` + `Impr Pant` y `Win` + `Impr Pant` se dejan a Windows.

## Compilar

No hace falta Visual Studio. En PowerShell, dentro de la carpeta del repositorio:

```powershell
.\build.ps1
```

Usa el compilador de C# incluido en Windows y crea `Snipshot.exe` junto al código fuente.

## Licencia

[MIT](LICENSE)
