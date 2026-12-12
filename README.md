# Tray Icon Manager

Utilidad para Windows 11 que lista los iconos del área de notificación (junto al reloj).

## Acciones
- **Mover a la flecha ^ / Mostrar en la barra**: cambia `IsPromoted` en
  `HKCU\Control Panel\NotifyIconSettings`.
- **Quitar icono y recordarlo**: pide a Explorer que borre el icono (NIM_DELETE) y guarda la app
  en `%AppData%\TrayIconManager\hidden.txt`. La app sigue funcionando.
- **Volver a mostrar icono**: la saca de la lista y le envía `TaskbarCreated` para que vuelva a
  registrar su icono. Si no aparece, cierra y abre la app.
- **Cerrar aplicación**: termina el proceso.
- **Ajustes de inicio** (cuadro abajo a la derecha):
  - *Iniciar con Windows*: al iniciar sesión se ejecuta `TrayIconManager.exe --startup`, que NO abre
    ventana: espera, quita los iconos de la lista (reintenta ~16 s) y se cierra solo.
  - *Espera (segundos)*: tiempo que espera antes de quitarlos (0-3600, por defecto 60).
    Se guarda en `%AppData%\TrayIconManager\settings.txt`.

Pon el .exe en una carpeta fija antes de activar "Iniciar con Windows".

## Compilar
Instala el .NET 8 SDK y ejecuta `publish-x64.bat`.
Resultado: `TrayIconManager\bin\Release\net8.0-windows\win-x64\publish\TrayIconManager.exe`
