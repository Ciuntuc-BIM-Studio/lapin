---
title: Archicad til CDE
order: 128
summary: Send den model, der er åben i Archicad, til dit CDE-projekt som et referencedokument med én kommando, uden at Lapin er åben, ved hjælp af Tapir og et personligt adgangstoken.
---

Hvis tegnestuen tegner i Archicad og opbevarer sine dokumenter på en CDE-server (Atrium Server, f.eks. cde.lapinbim.com), kan et lille script gemme den åbne model som en IFC-fil og tilføje den til et projekt som et **referencedokument af typen Model**, fra terminalen og med Lapin lukket. Scriptet ligger i `scripts/archicad-to-atrium.mjs` i Lapins repository. Det kræver kun Node 22 og intet andet (ingen pakker).

Med Lapin åben er den anden vej **Filer → Archicad → Modtag…** og derefter **Gem på serveren**; denne side er til det tilfælde, hvor du kun vil have filen ind i CDE'en.

## Opsætning, én gang

1. **Installér Tapir** i Archicad: Hent tilføjelsen til din Archicad-version fra [Tapirs udgivelser](https://github.com/ENZYME-APD/tapir-archicad-automation/releases) (MIT-licens), læg den i Archicads mappe til tilføjelser (Add-Ons), og genstart Archicad. Scriptet kræver **Tapir 2.0 eller nyere**; det giver besked, hvis den er ældre.
2. **Opret et adgangstoken** i CDE'en: Log ind på serveren, åbn **Adgangstokens**, **Nyt token**, giv det et navn, omfanget **read+write** og en udløbsdato, og kopiér det, når det vises (det vises kun én gang).
3. **Læg tokenet i dit miljø**, aldrig på kommandolinjen, i et projekt eller i en chat:

   ```sh
   export ATRIUM_TOKEN=atrium_pat_…
   ```

   I Windows PowerShell: `$env:ATRIUM_TOKEN = "atrium_pat_…"`. Et token udløber ved sin udløbsdato, og du kan til enhver tid tilbagekalde det fra det samme panel.

## Kør det

Åbn projektet i Archicad, og kør derefter fra Lapins mappe:

```sh
node scripts/archicad-to-atrium.mjs --project <the project's id>
```

Det finder den kørende Archicad (porte 19723–19744), gemmer IFC'en i en midlertidig fil med den eksportoversætter, Archicads egen Gem-dialog ville bruge, sender den til serveren og udskriver, hvad det tilføjede: filens størrelse og SHA-256, dokumentets id og dets mappe. Den midlertidige fil fjernes bagefter. Uden `--project` bruger det dit eneste projekt, eller lister dem.

| Tilvalg | Hvad det gør |
|---|---|
| `--server <url>` | CDE'ens adresse; `https://cde.lapinbim.com` som standard. Til en server på din egen computer: `http://127.0.0.1:5280`. |
| `--project <id>` | Projektet; hvis det udelades, og du har flere, lister scriptet dem. |
| `--title`, `--discipline`, `--phase`, `--folder` | Dokumentets felter. Mappen er som standard mappen for typen Model. |
| `--port <n>` | Hvilken Archicad, når flere er åbne; `--list-instances` viser dem med deres projektnavne. |
| `--translator <name>` | En IFC-eksportoversætter efter navn; `--list-translators` viser dem. `--elements` vælger derefter, hvad der eksporteres. |
| `--ifczip` | Gemmer en komprimeret `.ifczip` (Archicad skriver den), som er meget mindre. |
| `--out <file>` | Beholder IFC'en på denne sti. |
| `--no-project-info` | Foreslår ikke Archicads Project Info (se nedenfor). |
| `--dry-run` | Eksporterer filen og stopper; intet sendes til serveren. |

Afslutningskoder: 0 udført, 1 fejlet, 2 forkert brug, 3 Archicad eller Tapir, 4 serveren (token, rettigheder, afvisning).

Efter modellen læser scriptet Archicads **Project Info** og foreslår det til projektets oplysninger på serveren (MCP-værktøjet `cde_project_info_propose`, kilde Archicad, med henvisning til det dokument, der lige er tilføjet). Det udskriver forslagets nummer og hvor mange ændringer det indeholder, eller at intet er anderledes. En ejer anvender det under CDE'ens fane **Udgivelse → Projektinformation**; intet ændres på serveren før da. Hvis Archicad har en dialog åben, eller serveren er ældre end denne funktion, siger scriptet det, og modellen forbliver tilføjet. `--no-project-info` springer det over.

## Godt at vide

- Scriptet **læser** kun fra Archicad og gemmer én fil i den midlertidige mappe. Det gemmer, ændrer eller lukker ikke dit projekt.
- Archicad svarer "ongoing user input", mens en kommando eller dialog er åben; scriptet venter på, at den bliver ledig.
- Archicads **demotilstand** eksporterer modellen som normalt. En navngivet oversætter kan blive afvist (eksporten siger så "Failed to save the project as IFC"); udelad `--translator` for at bruge Archicads standard.
- En fil på op til 12 MiB sendes i selve kaldet; en større fil går gennem serverens genoptagelige upload i bidder og fortsætter, hvor den slap, når scriptet køres igen.
- Tokenet når kun serverens MCP-adresse; det bliver aldrig skrevet til disk af scriptet.

## Fra Archicads Python-palet

Scriptet er et kommandolinjeprogram. Hvis din Python-palet kører en almindelig Python, kan den starte det med `subprocess.run(["node", "scripts/archicad-to-atrium.mjs", "--project", "<id>"], env={**os.environ, "ATRIUM_TOKEN": token})`, idet den tager tokenet fra miljøet. Vi har ikke testet dette fra paletten, så kør det fra en terminal, hvis det ikke virker derfra.
