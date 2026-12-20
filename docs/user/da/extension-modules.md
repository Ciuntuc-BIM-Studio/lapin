---
title: Udvidelsesmoduler
order: 126.5
summary: Installér et udvidelsesmodul fra Lapin Extensions i skrivebordsprogrammet: hvad det må, dets licens og licensaftale, genstarten, at slå det fra, opdatere og fjerne det, og hvorfor Lapin kan nægte at indlæse et.
---

## Hvad et udvidelsesmodul er

Et **udvidelsesmodul** tilføjer værktøjer til selve Lapin, ikke kun indhold til dine biblioteker: faner og knapper i båndet, visninger, dialoger og kommandoer, med koden bag dem. Et modul har en kernedel (kompileret .NET-kode), en brugerfladedel (et plug-in) eller begge dele. Indholdspakker (møbler, typer, skraveringsmønstre…) bliver kun læst af Lapin; et modul **kører**.

Et modul kan derfor gøre **alt, hvad du selv kan** på din computer: læse og ændre dine filer, bruge netværket, starte programmer. Lapin siger det, overalt hvor det viser et: **Kører kode med fuld adgang**. Derfor behandles moduler anderledes end alt andet i kataloget:

- kun forfattere, som katalogets vedligeholder opfører, må udgive et, og dets **fulde kildekode** læses af en bedømmer og godkendes, før det opføres;
- kataloget **genopbygger pakken ud fra den kildekode** og opfører den kun, hvis resultatet er helt ens, byte for byte, med den indsendte pakke;
- kataloget **signerer** den, og Lapin tjekker signaturen og **hver fil** i et installeret modul, hver gang det starter.

Moduler kører **kun i skrivebordsprogrammet**. Lapin i browseren viser dem i kataloget, men tilbyder intet **Installér**.

## Før du installerer

Åbn **Filer → Udvidelser…**, find modulet under **Gennemse**, og klik på det. Dets detaljer oplyser, ud over forfatteren, licensen og de Lapin-versioner, det virker med:

- at *et udvidelsesmodul kører kode med alt, hvad du kan gøre på denne computer*, at Lapin Extensions har gennemgået dets kildekode og signeret det, og at det kun er til skrivebordet;
- **Det beder om at**: hvad det gør med den adgang, som forfatteren angiver det (ændre det åbne projekt, gå på internettet…);
- hvad det indeholder, når forfatteren oplister det.

Dets side i butikken, [store.lapinbim.com](https://store.lapinbim.com), siger det samme med flere ord: hvilke moduler i Lapin det kræver (en udgave uden dem kan ikke indlæse det), det kildekode-commit, pakken er bygget fra, dens licenstekst og dens **licensaftale**. Henter du filen der, bliver du bedt om at acceptere aftalen først; du behøver ikke filen, Lapin henter den for dig.

## Installér

1. Klik på **Installér**. Lapin henter pakken og tjekker dens størrelse, dens SHA-256 og katalogets signatur; en fil ændret undervejs afvises, og intet installeres.
2. Lapin viser **Kører kode med fuld adgang** med modulets licens: **OK** fortsætter, **Annuller** stopper.
3. Når modulet har en **licensaftale**, viser Lapin den næste gang med dens version: acceptér den for at installere. Annullerer du en af delene, bliver modulet ikke installeret (*Ikke installeret: vilkårene blev ikke accepteret.*).
4. **Installeret** opfører det nu med *Indlæses, når Lapin genstarter.*, og toppen af listen siger *Ændringer i udvidelsesmoduler træder i kraft, når Lapin genstarter.* Klik på **Genstart nu**: Lapin gemmer dit arbejde (eller spørger), lukker og starter igen.

Efter genstarten ligger modulets værktøjer der, hvor dets forfatter har placeret dem (sin egen gruppe på en fane i båndet, et panel, en dialog). Lapin husker den version af aftalen, du accepterede; en opdatering, hvis aftale har en ny version, spørger dig igen.

## Installeret: til, fra, opdatér, afinstallér

Hvert modul under **Installeret** viser **Kører kode med fuld adgang**, en **Til**-knap og, hvad denne opstart gjorde ved det. Hver ændring træder i kraft ved næste opstart, og **Genstart nu** vises, så snart en ændring venter:

- **Til** slået fra: *Slås fra, når Lapin genstarter.*, derefter *Fra.* Modulet forbliver installeret og indlæses ikke. Slå det til igen på samme måde.
- **Opdatér**, når kataloget har en nyere version: den nye version hentes og tjekkes ved siden af den, der kører (*Den nye version indlæses, når Lapin genstarter:* med dens nummer); den gamle fjernes ved opstarten derefter.
- **Afinstallér**: *Fjernes, når Lapin genstarter.* Dets filer slettes ved næste opstart, før noget indlæses.

Et projekt, hvor du har brugt et modul, åbner stadig uden det, i en udgave uden det eller efter at du har afinstalleret det: Lapin beholder det, modulet lavede i projektet, som det er, og gemmer det uændret tilbage, så intet går tabt, når modulet installeres igen.

## Når Lapin ikke indlæser et modul

Lapin tjekker hvert installeret modul ved hver opstart, og et, der fejler et tjek, indlæses ikke: Lapin starter uden det, og **Installeret** siger *Ikke indlæst:* med begrundelsen. De sædvanlige årsager:

| Hvad den siger | Hvad du skal gøre |
|---|---|
| en fil i det *blev ændret*, eller *mangler* | installér det igen (afinstallér, genstart, installér) |
| det *kræver* et modul, *som denne udgave ikke har* | brug en udgave af Lapin med det modul (Planlægning og Pris for et planlægningsmodul) |
| det er lavet til en nyere Lapin | opdatér Lapin (Hjælp → Søg efter opdateringer) |
| *Det kunne ikke indlæses* eller *Det kunne ikke starte*, med en fejl | det blev bygget mod en version af Lapins beregningskerne, der har ændret sig: vent på en opdatering, eller giv forfatteren besked |

Når dets brugerfladedel ikke kan køre (den kræver en nyere Lapin, eller den fejler under indlæsningen), starter Lapin uden den del, siger *Udvidelser: deres brugerflader blev ikke indlæst:* med deres navne, og **Installeret** viser *Dets brugerflade blev udeladt:* med hvorfor.

En version, som Lapin Extensions trækker tilbage efter udgivelsen, tilbydes ikke længere i kataloget, og Lapin vil ikke installere den. Lapin læser listen over tilbagetrukne versioner sammen med kataloget, tjekker at Lapin Extensions har signeret den, og beholder den på denne computer, så den også gælder offline. Et udvidelsesmodul, der er trukket tilbage, siger *Trukket tilbage af Lapin Extensions; det slås fra, når Lapin genstarter:* med begrundelsen, og fra næste opstart *Trukket tilbage af Lapin Extensions:* (det indlæses ikke længere). En indholdspakke, der er trukket tilbage, forbliver installeret og siger det med begrundelsen.

Hvis du åbner et projekt, der indeholder data fra en udvidelse, du ikke har installeret (eller har slået fra), siger Lapin det én gang: *Dette projekt bruger … (udvidelse), som ikke er installeret. Dets data er bevaret og urørte.* Dets data forbliver i projektet og gemmes tilbage, som de var; **Åbn Udvidelser** fører dig til kataloget (eller til **Installeret**, når du kun har slået den fra) for at installere eller slå den til. Luk meddelelsen med ✕.

Se også [Udvidelser](extensions.md) om kataloget, indholdspakker, scripts og betalte udvidelser.
