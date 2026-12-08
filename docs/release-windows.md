# Build-urile Windows

Două drumuri, cu același rezultat: installer-ul NSIS (`Lapin_<versiune>_x64-setup.exe`, pentru utilizatorul curent, fără drepturi de administrator, aduce WebView2 dacă lipsește) și un zip portabil (`Lapin_<versiune>_x64-portable.zip`: `Lapin/Lapin.exe`, `lapin-host.exe`, `resources/`). Amândouă nesemnate (Authenticode); pagina de descărcări explică SmartScreen. Updater-ul le semnează separat, la publicare, pe Mac (`scripts/publish-update.mjs`).

## De pe Mac (compilare încrucișată)

```sh
pnpm build:product lapin --target windows
```

Rezultatul e în `build/lapin/bundle/nsis/`. Urcarea pe site, ca până acum:

```sh
W=build/lapin/bundle/nsis
~/Documents/GitHub/ciuntucbimstudio-site/deploy/upload-downloads.sh lapin \
  $W/Lapin_*_x64-setup.exe=Lapin-Windows-x64-setup.exe $W/Lapin_*_x64-portable.zip=Lapin-Windows-x64-portable.zip
```

Ce face:
- motorul: `dotnet publish -r win-x64 --self-contained`, un singur `lapin-host.exe`, cu `engine/native/win-x64/manifoldc.dll` în el (`Lapin.Booleans` alege biblioteca nativă după ținta build-ului, nu după sistemul pe care rulează);
- aplicația Tauri: compilată pentru `x86_64-pc-windows-msvc` cu `cargo-xwin` (descarcă headerele și bibliotecile MSVC de la Microsoft, sub licența lor; scriptul o acceptă cu `XWIN_ACCEPT_LICENSE=1`), legată cu `lld-link`;
- installer-ul: NSIS (`makensis`), cu plugin-urile Tauri descărcate de Tauri;
- zip-ul portabil: făcut de script din aplicație, motor și resurse.

Uneltele, o singură dată:

```sh
brew install llvm lld nsis
rustup target add x86_64-pc-windows-msvc
cargo install --locked cargo-xwin
```

`clang-cl`, `llvm-rc` și `llvm-lib` vin cu `llvm` (scriptul îl găsește în `/opt/homebrew/opt/llvm/bin` dacă e pe PATH). Tauri numește acest drum experimental: build-ul se pornește pe un Windows înainte de publicare.

## Pe Windows

Din „x64 Native Tools Command Prompt for VS”: `node scripts/build-manifold.mjs` (doar când se schimbă manifold), apoi `pnpm build:product lapin`. Zip-ul portabil îl face scriptul și acolo.

## manifoldc.dll

`engine/native/win-x64/manifoldc.dll` (manifold v3.2.1, Apache-2.0, cu Clipper2 și runtime-ul C legate static; depinde doar de KERNEL32) e scos din build-ul Windows de pe 27.10.2026 (`lapin-host.exe`, pachetul .NET single-file) și ținut în repo, ca biblioteca macOS. Se reface pe Windows cu `node scripts/build-manifold.mjs`.

## Fără drepturi de administrator (forum, subiectul 406; decizia 1850)

Lapin nu are nevoie de administrator nici la instalare, nici la pornire. Tot ce scrie e în folderele utilizatorului, niciodată lângă `Lapin.exe` sau `lapin-host.exe`:
- `%APPDATA%\ro.ciuntucbimstudio.lapin\`: `settings.json`, starea ferestrei, folderul utilizatorului al motorului (`--user-dir`: `recovery\`, `templates\`, `extensions\`, `PointClouds\`, `hosts\`, `host.json`);
- `%LOCALAPPDATA%\ro.ciuntucbimstudio.lapin\`: datele WebView2 (`EBWebView\`), `runtime\` (bibliotecile native ale motorului, despachetate de .NET din `lapin-host.exe`, prin `DOTNET_BUNDLE_EXTRACT_BASE_DIR`; înainte în `%TEMP%\.net\`) și `logs\` (`lapin-host.log`, `lapin-desktop.log`);
- installer-ul e `currentUser` și pune aplicația în `%LOCALAPPDATA%\Lapin\`. Zip-ul portabil poate sta oriunde, și sub Program Files, pentru că nu scrie nimic lângă el.

Manifestul aplicației (`desktop/src-tauri/windows-app-manifest.xml`, din `build.rs`) spune `asInvoker`. Fără el, Windows trata `Lapin.exe` ca pe un program de dinainte de UAC: Program Compatibility Assistant îl putea marca „rulează ca administrator” după o pornire eșuată. În 0.1.2686, verificat pe zip-ul portabil, `Lapin.exe` avea doar Common Controls. `lapin-host.exe` avea deja `asInvoker`, din resursele apphost-ului .NET.

Când pornirea eșuează, utilizatorul vede de ce:
- dacă fereastra sau WebView2 nu se pot crea, apare o casetă de mesaj, iar motivul se scrie și în `lapin-desktop.log`;
- dacă motorul e blocat, splash-ul arată cauza după codul de eroare Windows: Smart App Control sau politică (4551, 1260), antivirus (225, 226), „rulează ca administrator” bifat în Compatibilitate (740), acces refuzat (5), fișier lipsă (2, 3);
- dacă motorul se oprește înainte să fie gata, splash-ul arată ultima lui linie `lapin: error: …`.

`lapin-host.log` notează și o pornire „ca administrator”. Build-urile Windows sunt încă nesemnate (Authenticode). Smart App Control le refuză, iar acolo nici „Run as administrator” nu ajută: utilizatorul trebuie să oprească Smart App Control, sau build-urile trebuie semnate.
