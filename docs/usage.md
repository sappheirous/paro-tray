# Paro Tray user guide

[Русский](usage.ru.md) · [Back to the README](../README.md)

## Battery and connection status

Hover over the tray icon to see the battery level and active profile. Left-click or right-click the icon to open the settings menu. Both actions refresh the readings. In the background, Paro Tray checks the battery about every 30 seconds and whenever the connection changes.

| Tray icon | Meaning |
| --- | --- |
| White or dark battery | The mouse is running on battery power. The icon color follows the taskbar theme. |
| Yellow battery | 11–20% remaining. |
| Red battery | 10% or less remaining. |
| Blue battery with a lightning bolt | Windows has detected a USB connection. |
| Green battery with a lightning bolt | The mouse has confirmed that it is charging. |
| Dimmed icon | The connection was lost. The icon shows the last known battery level. |
| Dash | The app is waiting for its first battery reading. |

Paro Tray uses the wired connection whenever it detects one, even if the receiver is plugged in. Use a USB data cable connected to your computer or a USB hub. Windows cannot detect a mouse connected only to a wall charger.

With **Show percentage** enabled, the number changes color instead of the battery. If Windows High Contrast is on when Paro Tray starts, a standard tooltip replaces the hover card.

## Profiles and DPI

**Profile** switches between the three profiles stored on the mouse. Switching profiles can change sensitivity and button assignments. Paro Tray reads the settings again after each switch.

**DPI** shows the active sensitivity stage. If the profile has a single stage with linked axes, you can choose 400, 800, 1,200, 1,600 or 3,200 DPI. If it has several stages, selecting one activates it without changing its saved values.

**DPI → Custom DPI…** edits only the active stage. Enter a value from 100 to 30,000 in steps of 50. Use ↑ and ↓ to adjust it one step at a time. Click **Apply** or press Enter to save, or press Esc to cancel. If **X-Y Split** is enabled in Aurora, you can edit the X and Y values separately. Paro Tray checks all DPI stages before and after saving.

## Other menu settings

| Setting | What it does |
| --- | --- |
| **Mode** | Choose High-Speed, Competition or 20K FPS. Paro Tray enables Competition before switching to 20K FPS. Higher performance can shorten battery life. |
| **Polling Rate** | The 8K receiver supports 500, 1,000, 2,000, 4,000 and 8,000 Hz. A USB cable or 1K receiver offers 125, 250, 500 and 1,000 Hz. |
| **Debounce Time** | Set the button debounce delay from 0 to 15 ms. Try increasing it if single clicks sometimes register as double clicks. |
| **LOD** | Set the lift-off distance at which the sensor stops tracking. Choose 0.7, 1 or 2 mm. |
| **Motion Sync** | Synchronize sensor readings with the polling cycle. |
| **Ripple Control** | Smooth out small fluctuations in the pointer path. |
| **Angle Snap** | Help the pointer follow a straight line. |
| **Sleep Time** | Put the mouse to sleep after 10 or 30 seconds, or 1, 5, 10 or 30 minutes of inactivity. |

When you select a value, the submenu closes and the main menu stays open. Wait for the confirmed value to replace the ellipsis before changing another setting. Use the arrow keys to navigate and Enter to select. Press Esc or click outside the menu to close it.

## Troubleshooting

- **No signal** means the app has no recent reading. Move the mouse, wait up to 10 seconds and reopen the menu. The hover card shows the time of the last successful reading.
- If you see a **USB error**, check the receiver and close other apps that access the mouse. Connect only one receiver of each type at a time.
- If Paro Tray **cannot confirm a change**, reopen the menu and check the active profile and setting. If [LAMZU Aurora](https://www.lamzu.net/#/project/items) is open, refresh the page to see the latest values.
- A **dash** in place of a setting means that option is unavailable. You can still change the other settings.

## Updating or removing Paro Tray

To update in place, select **Exit**, replace `paro-tray.exe` in the same folder and run the new file. To move or remove the app, first turn off **Start with Windows**, then select **Exit**. You can now move or delete the executable.

Paro Tray stores the icon preference in `HKCU\Software\ParoTray`. Enabling startup adds the `LamzuParoTray` value to `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. The mouse stores its own profile settings.

## Protocol

Paro Tray requests the battery level with command `0x83` on HID interface `MI_02` (Usage Page `FFFF`, Usage `0000`). See the [Paro device IDs](https://github.com/OpenMouse-Project/mouse-protocol/issues/167) and an [example battery request](https://github.com/HeyOkay/HaloBattery/blob/main/docs/protocols.md#lamzu-maya-x).
