---
title: Användarguide för Lapin
order: 0
summary: Hur du modellerar, ritar och publicerar en byggnad med Lapin, steg för steg, med bilder tagna direkt från appen.
---

# Användarguide för Lapin

Lapin är ett BIM-modelleringsprogram för arkitekter och ingenjörer. Du ritar väggar, bjälklag, tak, dörrar och fönster i en plan. Lapin bygger 3D-modellen utifrån dem och ritar sektionerna, fasaderna och ritningsbladen som du skriver ut. Varje element är ett verkligt IFC-element, så modellen går vidare till andra BIM-verktyg precis som den är.

Lapin körs på två ställen:

- **På din dator.** Skrivbordsappen för Windows, macOS och Linux är snabbast. Den uppdaterar sig själv.
- **I webbläsaren.** [lapinbim.com/app](https://lapinbim.com/app/) kör samma app utan att något behöver installeras. Den är något långsammare.

Skrivbordsappen laddas ner från [lapinbim.com/download](https://lapinbim.com/download/); samma filer finns på [GitHub Releases](https://github.com/Ciuntuc-BIM-Studio/lapin/releases). På Linux lägger `.deb`-paketet Lapin i programmenyn (under Grafik), med en ikon som ditt ikontema kan ersätta, och öppnar `.lapin`-projekt med ett dubbelklick. `.rpm`-paketet gör samma sak på Fedora, RHEL och openSUSE. AppImage innehåller samma menypost för de verktyg som lägger till AppImage-filer i menyn (AppImageLauncher, Gear Lever).

Vilket Linux-paket ska du välja: Fedora, RHEL, openSUSE och deras släktingar väljer `.rpm`; Ubuntu, Debian, Linux Mint och deras släktingar väljer `.deb`; allt annat väljer AppImage. `.deb` och `.rpm` använder systemets eget WebKitGTK, som är nyare och uppdateras med systemet; AppImage har med sig en äldre egen WebKitGTK, och 3D-vyn kan vara långsammare med den, särskilt på NVIDIA-grafik under Wayland. `.deb` och `.rpm` frågar efter administratörens lösenord när Lapin uppdaterar sig själv; AppImage uppdaterar sig själv utan det.

På NVIDIA-grafik startar Lapin WebKitGTK med de växlar som får fönstret att ritas korrekt där: `WEBKIT_DISABLE_DMABUF_RENDERER=1` på den öppna drivrutinen `nouveau` och på NVIDIAs egen drivrutin, i en X11- eller Wayland-session, samt `__NV_DISABLE_EXPLICIT_SYNC=1` också med NVIDIAs egen drivrutin under Wayland; Hjälp → Om listar dem under ”Set by Lapin”. Ett eget värde för någon av dem (satt innan Lapin startas, även `0`) behålls, och `LAPIN_NO_GPU_SWITCHES=1` stänger av dem alla. Om fönstret ritas med ränder eller förblir tomt på ett annat grafikkort, starta Lapin med `WEBKIT_DISABLE_DMABUF_RENDERER=1` och tala om vilket kort det gäller i en rapport. Om gränssnittet ändå laggar, prova en X11-session (Xorg) och bifoga uppgifterna från Hjälp → Om i din rapport.

![Lapins arbetsyta med ett litet hus på bottenvåningens plan](shots/workspace.webp)

> Bilderna i den här guiden tas från Lapin självt varje gång en ny version publiceras, så de visar appen så som den ser ut idag.

## Var du ska börja

Ny på Lapin? Läs [Kom igång](getting-started.md) och sedan [Väggar](walls.md). Övriga sidor kan läsas i valfri ordning. Föredrar du att titta? [Videor](videos.md) har en kort genomgång för varje del av Lapin.

<!-- pages -->

## Fri, öppen källkod och helpware

Lapin är fritt och har öppen källkod under MIT-licensen; koden finns på [GitHub](https://github.com/Ciuntuc-BIM-Studio/lapin). Det är också **helpware**: om Lapin hjälper dig på något sätt uppmuntrar vi dig, utan något tvång, att hjälpa någon som behöver hjälp, på det sätt du kan: din tid, dina kunskaper, en handräckning till någon i närheten, en gåva till människor eller en sak du tror på. Lapin begär ingenting för egen del och tar inte emot donationer.

## När du kör fast

Klicka på **Fråga mig**, kaninen längst upp till höger i appen, eller tryck på <kbd>F1</kbd>, och skriv din fråga med egna ord. Om den inte har något svar skickar den din fråga till oss. Se [Hjälp och återkoppling](help.md).
