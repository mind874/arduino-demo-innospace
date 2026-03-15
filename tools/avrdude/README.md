# Bundled avrdude

Place these files here when packaging the desktop app:

- `avrdude.exe`
- `avrdude.conf`
- any companion DLLs that `avrdude.exe` requires

The app first looks in this folder and then falls back to searching `avrdude.exe` on `PATH`.
