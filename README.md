# Orbit Terminal

Animated planets and galaxies inside the Codex CLI `/model` menu on Windows.

**[Download for Windows x64](https://github.com/Spoopyhvh/orbit-terminal/releases/latest/download/Orbit-Terminal-windows-x64.zip)** · [Release notes and SHA-256](https://github.com/Spoopyhvh/orbit-terminal/releases/latest) · [Source](#build-from-source)

![Orbit cycling through Astra, Sol, Terra and Luna, then changing reasoning levels](docs/orbit.gif)

*Slowed replay of a real 80 × 24 Codex CLI session. The artwork changes with the highlighted row. Codex still owns the controls and the current selection.*

## Try it

Extract the [portable ZIP](https://github.com/Spoopyhvh/orbit-terminal/releases/latest/download/Orbit-Terminal-windows-x64.zip). Open PowerShell in that folder. Use Windows x64 with .NET Framework 4.8 and a truecolor terminal. The portable executable is unsigned.

```powershell
.\codex-orbit.exe --orbit-preview
```

The **offline preview** works without Codex or an account. Use Left and Right to switch scenes, Up and Down to change phases, and Escape to close. Its phases are illustrations. Your actual model list and choices come from Codex.

## Open the real picker

Start the launcher from the extracted folder, or use its full path from your project directory.

```powershell
.\codex-orbit.exe
```

In Codex, enter **`/model`** with no spaces. Move the highlight with the arrow keys. Enter and Escape keep their native meanings. Follow the picker footer for the distinction between default and session choices. Already-running sessions keep their original picker.

Orbit looks for the standalone Windows CLI under `%USERPROFILE%\.codex\packages\standalone\current\bin` and then `%LOCALAPPDATA%\Programs\OpenAI\Codex\bin`. For another installation set `CODEX_ORBIT_CLI` to the absolute path to the real `codex.exe`. Node shims and shell scripts are unsupported. Use your existing Codex sign-in.

| Scene | What changes |
| --- | --- |
| Luna | Moving shadows reveal crater rims across the lunar surface. |
| Terra | An ocean planet turns through daylight, clouds and polar light. |
| Sol | An eclipse recedes through a moving corona. |
| Astra | A star gathers dust and spiral arms. Persistent draws two intersecting orbits. |

## Optional default command

Running Orbit directly leaves your PATH alone. To make `codex` launch Orbit, run `.\codex-orbit.exe --make-default` once from a normal user PowerShell. It copies the launcher as `codex.exe` in `%USERPROFILE%\.local\orbit-terminal\bin` and prepends only that folder to your **user PATH**. This affects other programs that resolve the command through PATH too. No administrator rights are needed.

Save your work and fully exit Windows Terminal before reopening it. New tabs in an old process can inherit an old PATH. In a fresh shell, verify `(Get-Command codex).Source` ends in `.local\orbit-terminal\bin\codex.exe`. If an alias or an earlier system entry wins, use the explicit launcher path. A working first session alone does not prove the default changed.

**Undo before upgrading** with `.\codex-orbit.exe --restore-default` from the same build. Restart the terminal. Orbit removes its PATH entry and deletes its copy only when the bytes match. The portable version can then be removed by deleting its folder. The official executable stays in place.

## Compatibility and privacy

- Tested on Windows 11 x64, Codex CLI 0.180.0, English menus, 80 × 24. Use at least 68 columns. New layouts, localization, resized windows or unsupported model names may disable or temporarily misplace artwork.
- Orbit runs beside its child in the same console. It checks the bottom two visible rows, then reads the visible console buffer when a picker footer matches. It paints the art and repeats the highlighted description. Text resembling a picker can cause a false match. Terminal output stays in memory and is never logged or uploaded by Orbit.
- In live sessions the launcher does not read keystrokes, send prompts, change models, patch Codex, or access credentials. Only the offline preview reads navigation keys. Normal Codex network traffic and account usage still apply.
- The default renderer fits four samples into a two-color quadrant glyph. Set `CODEX_ORBIT_GRAPHICS` to `blocks` for half blocks or `sixel` for experimental high-resolution output. Some hosts discard SIXEL. Remove the variable to return to quadrants. `NO_COLOR`, `CODEX_ORBIT_OFF` or redirected I/O suppress live decoration.
- The 180 checks cover menu recognition, caption handling, argument forwarding, PATH ordering and reversal, animation changes, and decoding every SIXEL scene. The live test used an isolated offline provider and exited without accepting an effort or submitting a prompt. Real SIXEL display and persistent PATH changes on other accounts remain host-dependent.

## Build from source

[Download the source ZIP](https://github.com/Spoopyhvh/orbit-terminal/archive/refs/heads/main.zip), extract it and open PowerShell in the extracted folder. The build uses the Windows C# compiler, generates all artwork locally and runs the tests. It needs no additional packages or network access.

```powershell
.\build.ps1
.\out\codex-orbit.exe --orbit-preview
```

- [Offline renderer](art/Sky.cs) generates 800 frames in 25 states without external textures. [Palette packing](art/Pack.cs) compresses each state independently.
- [Console integration](src/OrbitConsole.cs) identifies menus and restores replaced cells. [Graphics output](src/Sixel.cs) renders terminal glyphs and SIXEL.
- [Checks](tests/Checks.cs) run on every build. Use `.\build.ps1 -RebuildArt` for a fresh render. [Packaging](package.ps1) produces a portable ZIP and its SHA-256 checksum in `out`.

Unofficial Windows project. No affiliation with OpenAI. The Codex CLI is installed separately.
