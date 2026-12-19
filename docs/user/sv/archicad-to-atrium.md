---
title: Archicad till CDE
order: 128
summary: Skicka modellen som är öppen i Archicad till ditt CDE-projekt som referensdokument med ett enda kommando, utan att Lapin är öppet, med hjälp av Tapir och en personlig åtkomsttoken.
---

Om kontoret ritar i Archicad och lagrar sina dokument på en CDE-server (Atrium Server, till exempel cde.lapinbim.com) kan ett litet skript spara den öppna modellen som en IFC-fil och lägga till den i ett projekt som ett **referensdokument av typen Model**, direkt från terminalen och med Lapin stängt. Skriptet heter `scripts/archicad-to-atrium.mjs` i Lapins kodarkiv. Det kräver Node 22 och inget annat (inga paket).

Med Lapin öppet är den andra vägen **Arkiv → Archicad → Ta emot…** och sedan **Spara till server**; den här sidan gäller fallet då du bara vill ha in filen i CDE:n.

## Engångsinställning

1. **Installera Tapir** i Archicad: ladda ned tillägget för din Archicad-version från [Tapirs utgåvor](https://github.com/ENZYME-APD/tapir-archicad-automation/releases) (MIT-licens), lägg det i Archicads tilläggsmapp och starta om Archicad. Skriptet kräver **Tapir 2.0 eller nyare**; det säger till om versionen är äldre.
2. **Skapa en åtkomsttoken** i CDE:n: logga in på servern, öppna **Åtkomsttoken**, välj **Ny token**, ge den ett namn, omfånget **läs+skriv** och en giltighetstid, och kopiera den när den visas (den visas bara en gång).
3. **Lägg token i din miljö**, aldrig på kommandoraden, i ett projekt eller i en chatt:

   ```sh
   export ATRIUM_TOKEN=atrium_pat_…
   ```

   I Windows PowerShell: `$env:ATRIUM_TOKEN = "atrium_pat_…"`. En token upphör att gälla vid utgångsdatumet, och du kan när som helst återkalla den i samma panel.

## Kör skriptet

Öppna projektet i Archicad och kör sedan från Lapins mapp:

```sh
node scripts/archicad-to-atrium.mjs --project <projektets id>
```

Det letar upp den Archicad-instans som körs (portarna 19723–19744), sparar IFC-filen till en temporär fil med den exportöversättare som Archicads egen Spara-dialog skulle använda, skickar den till servern och skriver ut vad som lades till: filens storlek och SHA-256, dokumentets id och dess mapp. Den temporära filen tas bort efteråt. Utan `--project` använder det ditt enda projekt, eller listar dem.

| Flagga | Vad den gör |
|---|---|
| `--server <url>` | CDE-serverns adress; `https://cde.lapinbim.com` som standard. För en server på din egen dator, `http://127.0.0.1:5280`. |
| `--project <id>` | Projektet; om den utelämnas och du har flera projekt listar skriptet dem. |
| `--title`, `--discipline`, `--phase`, `--folder` | Dokumentets fält. Mappen är mappen för typen Model som standard. |
| `--port <n>` | Vilken Archicad-instans, när flera är öppna; `--list-instances` visar dem med deras projektnamn. |
| `--translator <name>` | En IFC-exportöversättare angiven med namn; `--list-translators` visar dem. `--elements` väljer sedan vad som exporteras. |
| `--ifczip` | Sparar en komprimerad `.ifczip` (Archicad skriver den), betydligt mindre. |
| `--out <file>` | Behåller IFC-filen på den angivna sökvägen. |
| `--no-project-info` | Föreslår inte Archicads Projektinformation (se nedan). |
| `--dry-run` | Exporterar filen och stannar; inget skickas till servern. |

Slutkoder: 0 klart, 1 misslyckades, 2 felaktig användning, 3 Archicad eller Tapir, 4 servern (token, rättigheter, avslag).

Efter modellen läser skriptet Archicads **Projektinformation** och föreslår den för projektinformationen på servern (MCP-verktyget `cde_project_info_propose`, källa Archicad, med namnet på det dokument som just lades till). Det skriver ut förslagets nummer och hur många ändringar det innehåller, eller att inget skiljer sig. En ägare tillämpar det i CDE:ns flik **Publicering → Projektinformation**; inget ändras på servern förrän dess. Om Archicad har en öppen dialogruta, eller om servern är äldre än denna funktion, meddelar skriptet detta och modellen förblir tillagd. `--no-project-info` hoppar över detta.

## Bra att veta

- Skriptet **läser** bara från Archicad och sparar en enda fil i den temporära mappen. Det sparar, ändrar eller stänger inte ditt projekt.
- Archicad svarar "ongoing user input" medan ett kommando eller en dialogruta är öppen; skriptet väntar tills den blir ledig.
- Archicads **demoläge** exporterar modellen som vanligt. En namngiven översättare kan nekas (exporten säger då "Failed to save the project as IFC"); utelämna `--translator` för att använda Archicads standard.
- En fil på upp till 12 MiB skickas direkt i anropet; en större fil går via serverns återupptagningsbara uppladdning, i delar, och fortsätter där den slutade när skriptet körs igen.
- Din token når bara serverns MCP-adress; den skrivs aldrig till disk av skriptet.

## Från Archicads Python-palett

Skriptet är ett kommandoradsprogram. Om din Python-palett kör vanlig Python kan den starta det med `subprocess.run(["node", "scripts/archicad-to-atrium.mjs", "--project", "<id>"], env={**os.environ, "ATRIUM_TOKEN": token})` och hämta token från miljön. Vi har inte testat detta från paletten, så kör det från en terminal om det inte fungerar där.
