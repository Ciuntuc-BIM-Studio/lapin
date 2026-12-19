---
title: Værkstedstegninger
order: 105
summary: Lav et elements eget tegningsark i én dialog: dets visninger tegnet fra dets egne akser, med dets overordnede mål og dets data, altid opdateret direkte.
---

<!-- video shop-drawings -->

## Hvad en værkstedstegning er

En værkstedstegning er tegningen af **ét element**: en stålstang, en Studio-del, en plade. Den har sit eget tegningsark med tegningshovedet, de visninger, du har sat flueben ved, tegnet ud fra elementets **egne akser** (X langs delen, Y på tværs af den, Z opad) og ikke fra projektets, elementets overordnede mål og en tabel med dets data (navn, materiale, profil, vægt og lignende) over tegningshovedet.

Hver visning tages i den **samme ramme**, så forside, top, side og iso altid stemmer overens, uanset hvordan elementet er drejet i bygningen. Et møbels akser er dem, det blev placeret med: X langs det, dets **forside** den flade, forfra-visningen ser, Z opad. Et element uden egne akser (et importeret) står lodret, medmindre det faktisk hælder, som et spær. For i stedet at tegne det, som planen ser det, vælges **Akser → Projektets UCS**.

Tegningen er altid **levende**. Visningerne er visninger af modellen som alle andre, så når du ændrer elementet, ændrer arket sig med det; intet er en kopi.

## Lav en tegning

Markér **ét** element, højreklik derefter på det og vælg **Lav tegning…**, eller klik på **Værkstedstegning** på fanen **Annotér**. Hvis intet er markeret, eller mere end ét element, beder Lapin dig om at markere et enkelt.

![Dialogen Lav tegning: delen med afkrydsningsfelt på hver flade, snittene, valgene og det levende ark](shots/shop-drawing-dialog.webp)

Til venstre ses selve elementet, tegnet af motoren i iso med sine akser: **X** rød, **Y** grøn, **Z** blå. Hver af dets seks flader har et afkrydsningsfelt: **Forfra**, **Bagfra**, **Oppefra**, **Nedefra**, **Venstre** og **Højre**. Sæt flueben ved en flade for at lægge visningen af den flade på arket. Feltet **Isometri** tilføjer iso-visningen.

Derunder er **Snit** snit parallelt med fladerne. Hver akse har en knap **Tilføj**, og hvert snit, du tilføjer, har en skyder langs den akse, fra den ene ende af delen til den anden, med sin placering i millimeter fra delens origo. Tilføj så mange, du har brug for; krydset for enden af en række fjerner ét.

Til højre vælger du, hvordan arket laves:

- **Regel**: det sæt af visninger, mål og snit, som elementets slags starter ud fra. Reglen for dets slags kommer først; en anden regel udfylder felterne igen.
- **Skala**: **Auto**, eller 1:1 til 1:100.
- **Papir**: **Auto**, eller A4 til A0. Med **Auto** vælger Lapin det mindste papir, visningerne kan være på.
- **Projektion**: **ISO E (første kvadrant)** er den europæiske metode: oppefra-visningen tegnes **under** forfra-visningen, venstre-visningen til højre for den. **Tredje kvadrant** lægger hver visning på den side, den ses fra. Projektets projektion er startvalget.
- **Mål**: **Samlet** giver delens længde, bredde og højde på visningerne; **Ingen** udelader dem.
- **Akser**: **Elementets egne akser** (den sædvanlige metode for en del) eller **Projektets UCS**: X langs UCS'ens X-akse i plan, Z opad, boksen rundt om elementet i de akser. Når ingen UCS er sat, er det planens egne akser.
- **Foretræk**: når begge dele ikke kan holdes, om det er papiret eller skalaen, du valgte, der vinder.

**Forhåndsvisningen** under valgene er det rigtige ark, sat op af motoren, hver gang du ændrer noget. Under den læser du det papir og den skala, den valgte. Hvis visningerne ikke kan være der, siger en advarsel det: vælg et større papir eller en mindre skala.

Valgene starter ud fra reglen, så det meste af tiden kan du klikke på **Opret** med det samme.

## Arket

**Opret** laver tegningen i ét trin og åbner dens ark.

![Delens ark: tre visninger, de overordnede mål og datatabellen over tegningshovedet](shots/shop-drawing-sheet.webp)

Visningerne er almindelige visninger på et almindeligt ark: flyt dem, ændr deres skala, redigér tegningshovedet. Visningerne **viser kun deres element**: resten af modellen tegnes ikke bag det.

### Drej en visning

En visning af delen (ikke iso) kan drejes på papiret, for eksempel for at stille en lang stang opret. Åbn visningen og klik på drejepilen i dens bjælke, eller højreklik på visningen på arket, og vælg **Drej visningen 90° mod uret**, **Drej visningen 90° med uret**, **Drej visningen 180°** eller **Drej visningen en vinkel…**; **Visning ikke drejet** sætter den tilbage. Med visningen åben beder kommandoen **PLAN** også om vinklen. Visningen drejer på skærmen, på arket, i PDF'en og i DXF'en, dens mål følger med, og arket sættes op på ny omkring den. Drejningen bevares, når du opdaterer tegningen.

### Snitmarkører

De snit, en tegning laver, markeres kun i tegningens egne visninger, aldrig på projektets planer. For at vise ét et andet sted markeres det, og **Markør vist i** sættes til **alle** i dets egenskaber.

## Stålstænger: huller, udklinkninger og skrå ender

En stålstang (en stang, eller en stålbjælke eller søjle) tegnes efter reglen **Stålstang**: forfra- og oppefra-visningen, en iso samt dens **detaljer** målsat. En stålplade tegnes efter reglen **Stålplade**: dens flade og dens kant.

- **Huller** set lige på målsættes i rækker: en kæde fra stangens ende gennem det første og sidste hul i hver række til den anden ende, hvor en række med ens deling skrives **4×80 = 320**; over den står **koordinaterne** for hvert hul fra stangens start; til venstre hvor rækkerne af huller ligger på tværs af stangen; ved hver række dens antal og diameter (**5× Ø22**).
- En **udklinkning** (en ende skåret ind) får sin længde og dybde, og **Snit gennem udskæringerne** tilføjer et snit gennem midten af hver af dem.
- En ende, der **ikke er skåret vinkelret**, viser sin vinkel i den visning, der ser den: om siden set forfra, om op-aksen set oppefra.

Vælg **Mål → Detaljer (huller, udklinkninger)** for ethvert element; den enkle **Samlet** giver kun længde og højde. En plades og en Studio-dels huller findes ud fra dens krop.

Huller bores i en række med kommandoen `steel.addHoles` (station, antal, deling, diameter, gennem krop eller flange), fra Python eller assistenten; en SDNF-fils huller kommer ind sammen med deres stænger.

Målene beregnes på ny, hver gang visningen tegnes, så de følger stangen: bor et hul et andet sted, gør den længere, og arket viser det. En målkæde, du flytter, bliver stående der, hvor du lagde den, når stangen ændres (`drawing.moveDimension`).

## Mærker: identiske dele

Identiske dele deler et **mærke** (P12, C3, PL4…), og en tegning fortæller, hvor mange der er. To dele er identiske, når de har samme form i deres egne akser, inden for en halv millimeter, samme materiale og samme overfladebehandling, uanset hvordan de ligger i bygningen: en kopi, der er drejet eller flyttet, eller en stang tegnet fra den anden ende, er den samme del. Et **spejlbillede** er ikke: det får sit eget mærke.

**Annotér → Nummerér dele** nummererer projektets ståldele og enhver del, der har en værkstedstegning; **Lav tegning…** nummererer selv sin del. Arkets nummer er mærket, dets navn er delens slags og mærke, og datatabellen viser mærket og **antallet**. Mærker, skemaer og filtre læser dem som felterne `{mark}` og `{qty}`.

Mærker flytter sig ikke, når de først er givet, ligesom delenes id'er:

- en ny slags del tager det næste nummer under sit præfiks (de største dele først);
- en del, du redigerer, beholder sit mærke, når den var den eneste med det; når mærket har andre dele, får den redigerede et nyt mærke, og de andre beholder deres;
- når en dels ark er sendt ud i en udgivelse, er dens mærke **frosset**: en redigeret del får et nyt mærke;
- et mærke, hvis dele alle blev slettet, forbliver ledigt, indtil du nummererer på ny (kommandoen `marks.renumber`, som kun værten i en delt session kan køre).

Et stålprojekt, der nummereres første gang, beholder de mærker, dets stålstangsskema viste (C1, R1, P1…), undtagen hvor ét mærke der indeholdt spejlbilleder: den anden får et nyt nummer.

Hvilken side af en del der er dens forside, beregnes ud fra delen; for at dreje den for alle dele med dens mærke bruges `marks.setFrame` (en kvart omdrejning om højden, eller på hovedet). Det gemmes med mærket, aldrig på delen, så en del fra en IFC-fil skrives der aldrig til.

## At lave den igen

Åbn **Lav tegning…** på det samme element, og knappen viser **Opdatér**. En opdatering beholder arket og dets visninger samt dine egne rettelser på dem (en omdøbt visning, en linje eller note tegnet på en visning, elementer skjult i den); visningerne sættes op på arket igen. Én **Fortryd** fjerner hele tegningen: arket, dets visninger og selve tegningen.

> Tegninger af samlinger med deres styklister, og alle projektets dele på én gang, kommer i en senere version.
