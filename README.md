# 🎮 Soldat Watch

A tiny always-on-top Windows overlay for **Soldat 2** that watches public
servers and tells you the moment someone shows up — with a sound and a
Windows notification.

**Language / Язык:** English · Русский · Français · Polski

---

## What it does

- Watches all public Soldat 2 servers (data: na2.gather.soldat.pl)
- 🔔 Plays a chime + shows a Windows toast when at least one player appears
- Shows a live server list with player counts
- Optional: start with Windows, start hidden, square window (S / M / L)
- Themes (Red / Blue by default), custom background images, button color picker
- Always on top — works over borderless-window games

## Download

Grab `SoldatWatch-1.0.1-win-x64.zip` from the
[**Releases**](../../releases) page, unzip anywhere, run `SoldatWatch.exe`.
No installation, no .NET required — everything is included.

## Hotkeys

| Keys | Action |
|---|---|
| Right Ctrl + Arrow | Show / hide the window |
| Right Ctrl + Space | Show / hide the window |
| Right Ctrl + S | Show the window |
| Esc | Hide the window |

## Settings

Right-click the tray icon (near the clock):

- 🔔 Sound when players appear
- 🚀 Start with Windows · 🙈 Start hidden
- 🔔 Windows notifications
- Language (English / Русский / Français / Polski)
- Theme · Window size · 🎨 Button color
- Exit

Custom themes: `%APPDATA%\SoldatWatch\Themes\<YourTheme>\` — put a
`Фон.png` / `background.png` image for the window background and an optional
`градиент.txt`:

```
кнопка = #2FA8E8        (button color)
шапка  = #29A9E0 -> #E8262D  (header gradient)
фон    = #14141B        (window background)
```

If `кнопка` is omitted, the button color is picked automatically from your
background image.

## Build from source

Requires [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) with
the Windows workload.

```
dotnet build -c Release
```

Self-contained build (no .NET needed on the target machine):

```
dotnet publish -c Release -r win-x64 --self-contained true -o publish
```

## Privacy

The app only **reads** public server data. It sends nothing anywhere and
collects nothing.

---

## RU — кратко

Крошечное окно поверх всех окон для **Soldat 2**: следит за публичными
серверами и сообщает звуком + уведомлением, когда кто-то появился.
Скачайте zip из [Releases](../../releases), распакуйте, запустите
`SoldatWatch.exe` — установка не нужна. Языки: English / Русский /
Français / Polski (меняется в трее). Горячие клавиши: правый Ctrl + стрелка —
показать/скрыть, Esc — скрыть. Данные: только чтение публичных серверов,
ничего не отправляется.

## License

MIT — see [LICENSE](LICENSE).
