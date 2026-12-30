# YT Music Widget para Xbox Game Bar (No oficial)

> Widget no oficial de YouTube Music para Xbox Game Bar en Windows, hecho para usar con mando de Xbox y teclado porque no había nada parecido, me niego a usar Spotify y YouTube Music todavía no tiene una app decente para Game Bar.

Widget nativo en UWP / XAML para **Xbox Game Bar** (`Win + G`) diseñado para usarse cómodamente con **mando de Xbox**, teclado y mouse mientras juegas.

> **Aviso:** Este es un proyecto comunitario **no oficial**, gratuito y de código abierto. No está afiliado, patrocinado ni respaldado por Google LLC ni por YouTube. Todas las marcas registradas pertenecen a sus respectivos propietarios.

## Características

- **Interfaz 100% nativa en XAML** con motor oculto de YouTube Music (WebView2) que nunca roba el foco del mando.
- **Control total con mando**: navegación por cruceta/stick, teclado en pantalla de Windows automático al pulsar `A` sobre buscador/correo/contraseña.
- **Barra de reproducción superior** + **Modo Compacto delgado (`L3`)** con **Cola de reproducción** autoexpandible.
- **Inicio, Explorar y Biblioteca** con sus categorías en vivo y navegación SPA sin cortar la música.
- **Inicio de sesión nativo** con cuenta de Google y panel de Cuenta (sin congelar el mando).
- **Modo Aleatorio automático** (1 toque en `🔀`) y **¡Sorpréndeme ahora!** (doble toque rápido en `🔀`).

## Controles del mando (Xbox)

| Botón | Acción |
| --- | --- |
| **Cruceta / Stick izq.** | Navegar por menús, categorías y canciones |
| **`A`** | Seleccionar / Reproducir / Abrir teclado en cuadros de texto |
| **`B`** | Cerrar Cola / Cerrar panel / Volver atrás / Salir de Modo Compacto |
| **`Y`** | Ir al buscador |
| **`X`** | Silenciar / Quitar silencio (Mute) |
| **`L3` (hundir stick izq.)** | Entrar / Salir del **Modo Compacto** |
| **`R3` (hundir stick der.)** | **Play / Pausa** |
| **Stick der. Arriba / Abajo** | Subir / Bajar volumen |
| **Stick der. Izq. / Der.** | Canción anterior / siguiente |

## Instalación rápida (Windows 10 / 11)

1. Descarga **`Instalar YouTube Music Game Bar.exe`** desde la sección **Releases** (o genera uno ejecutando `.\build-widget.ps1`).
2. Haz doble clic en el instalador y pulsa **Instalar** (acepta el permiso de Administrador para instalar el certificado local y registrar el paquete MSIX).
3. Pulsa **`Win + G`** y abre **YouTube Music Nativo** desde la barra de widgets.

## Compilar desde el código fuente

La compilación de Release desactiva los símbolos de depuración para evitar distribuir rutas locales de compilación.

Requisitos:
- Windows 10/11 x64 con Xbox Game Bar.
- Visual Studio Build Tools con carga de trabajo **Universal Windows Platform (UWP)** y **.NET 8 SDK**.

```powershell
.\build-widget.ps1
```

El instalador firmado quedará en `artifacts\Instalar YouTube Music Game Bar.exe`.
