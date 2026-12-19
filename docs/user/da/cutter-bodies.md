---
title: Skærelegemer
order: 88
summary: Et skærelegeme er et negativt legeme, der borer, fræser noter eller skærer ud i de øvrige dele af sin samling, ligesom en dør skærer sin væg. En flytbar hylde sat i et skab borer sine egne huller til hyldebærere, og de følger skabets mål.
---

## Hvad et skærelegeme er

Et **skærelegeme** er et legeme, der fjerner materiale. Det skærer i de andre dele i **sin samling**, som er den gruppe, det står i (en forekomst af en komponent er også en gruppe). Det skærer kun de dele, det når, og aldrig noget uden for sin gruppe. En dør skærer sin åbning i sin væg på samme måde.

- En del kan have **skærelegemer**: huller til hyldebærere, en not til en bagplade, en udskæring eller et hul til en hængselkop.
- Et helt Studio-legeme eller en placeret del kan gøres til et skærelegeme fra sine Egenskaber.
- Udskæringen genberegnes, hver gang noget ændrer sig. Flyt skabet, ændr dets højde eller pladetykkelse, eller slet skærelegemet, og pladerne følger med. Pladerne beholder deres identitet (deres GlobalIds).
- Et skærelegeme tegnes som et **spøgelse**: dets orange kanter, uden flader, synlige gennem de plader, det skærer, i enhver visningskvalitet. **Vis → Skærelegemer** skjuler spøgelserne i 3D og viser dem igen; når de er skjult, skærer de stadig, og intet slettes. Det tælles ikke med i mængder, kollisioner eller modellens vægt, og det eksporteres ikke som et element.

## Lapins skabsdele

Biblioteket har tre dele og et sæt, klar til brug. Deres mål er vejledende (32 mm-systemet: huller Ø 5 mm og 12 mm dybe, 37 mm inde fra for- og bagkant, med 32 mm afstand). Ret dem til dine egne.

| Del | Hvad det er |
|---|---|
| **Skabskorpus** | To sider, en bund og en top imellem dem, samt en bagplade indsat mellem siderne. Bredde, dybde, højde, pladetykkelse og tykkelse på bagplade er parametre. |
| **Huller til hyldebærere** | Et skærelegeme: to rækker huller op ad hver side i det korpus, det indsættes i, fra første hulhøjde til sidste hul under toppen med hvert hulmellemrum. |
| **Flytbar hylde** | En hylde på fire bærere mellem siderne, med sine huller til hyldebærere: de fulde 32 mm-rækker, eller kun dens egne fire. |
| **Skab med flytbar hylde** | Et sæt: et korpus placeret med en flytbar hylde allerede indsat. |

Hullerne til hyldebærere og den flytbare hylde **følger korpusset**: deres bredde, dybde, højde og pladetykkelse er korpussets, så hullerne altid sidder i siderne, uanset hvilke mål skabet har.

## Et skab med en flytbar hylde, trin for trin

1. Åbn projektbrowserens fane **Bibliotek**, vælg **Fra bibliotekerne**, og skriv `shelf` i søgefeltet (eller vælg kilden **Lapin**).

   ![Lapins skabsdele i Biblioteket](shots/cutter-library.webp)

2. Tryk på tegnestift-knappen (**Placér**) på **Skab med flytbar hylde**. Lapin tilføjer korpusset og hylden til projektet og lægger korpusset ved din markør. **R** drejer det en kvart omgang, og **M** spejler det.
3. Klik i planen (eller på jorden i 3D), hvor skabets forreste venstre hjørne skal stå. Korpusset placeres med sin hylde indsat i ét trin. Tryk én gang på **Ctrl+Z** for at fjerne begge.
4. Se det i 3D. Hullerne til hyldebærerne går op ad indersiden af begge sider, og hylden hviler på det hul, der er nærmest dens højde. Hullerne bores kun i siderne, aldrig i bunden, toppen eller bagpladen.

   ![Skabet med sin flytbare hylde: hullerne til hyldebærerne boret i begge sider](shots/cutter-cabinet.webp)

   Tæt på er hvert hul skåret i siden, med skærelegemets orange spøgelse omkring sig:

   ![Hullerne i højre side, tæt på](shots/cutter-holes.webp)

   ![Hullerne i venstre side, tæt på](shots/cutter-holes-left.webp)

5. Markér korpusset og ændr dets **Højde** (H) eller **Pladetykkelse** (T) i Egenskaber. Rækkerne af huller vokser eller skrumper med højden og flytter med sidernes indvendige flader. Hylden bliver smallere, når siderne bliver tykkere.

   ![Det samme skab højere og med tykkere plader: hullerne fulgte med](shots/cutter-cabinet-taller.webp)

6. Markér hylden (dobbeltklik på skabet for at åbne dets gruppe, og klik derefter på hylden). Dens Egenskaber har **Hyldehøjde**. Med fulde rækker springer hylden til det nærmeste hul, 32 mm ad gangen. Slå **Fulde rækker (32 mm-system)** fra for kun at bore de fire huller under hylden.

   ![Hyldens Egenskaber: dens Skærelegeme-sektion, hvad den skærer, og hvad den følger](shots/cutter-properties.webp)

## Indsæt en hylde eller huller til hyldebærere i et skab

En indsats er en del med et skærelegeme, eller en del der følger et korpus. Den sættes i et skab på samme måde, som en dør sættes i en væg:

1. Tryk i Biblioteket på **Placér** på **Flytbar hylde** (eller **Huller til hyldebærere**).
2. Klik **inde i** skabets omrids på planen. Hylden overtager skabets placering, drejning og mål, bliver medlem af dets gruppe og borer sine huller. Et klik uden for ethvert skab placerer den for sig selv, og Lapin giver dig besked.

Tilføj så mange hylder du vil: hver enkelt borer sine egne huller. For at flytte en hylde, der allerede er placeret, over i et andet skab skal du bruge **Sæt ind i** i dens Egenskaber.

## Sektionen Skærelegeme i Egenskaber

Hvert Studio-legeme og hver placeret del har en sektion **Skærelegeme**:

- **Gør det til skærelegeme** / **Skærer sin samling**: hele objektet bliver et skærelegeme eller holder op med at være det. En del, hvis legemer er skærelegemer, siger *Delens skærelegemer skærer dens samling*.
- **Samling**: den gruppe, det skærer i, og hvor mange dele gruppen har.
- **Skærer**: hvad det skærer nu. **Skåret af**: på en skåret del, dens skærelegemer, hver med en knap til at markere det.
- **Kun**: de dele i samlingen, som det må skære. Uden noget afkrydset skærer det alt, hvad det når.
- **Legemer ved navn**: et ord, som de legemer, det skærer, skal have i deres navn, deres dels navn, deres materiales navn eller deres klasse. Lapins huller til hyldebærere skærer kun de legemer, der hedder *side*.
- **Følger**: de værdier, en indsats tager fra sit korpus.
- **Sæt ind i**: de korpusser, denne indsats kan gå ind i.

## Dine egne skærelegemer

I **Deleditor** kan ethvert legeme være et skærelegeme. Vælg **Operation: Skærelegeme (skærer samlingen)**, når du ekstruderer, drejer, sweeper eller lofter det. Browseren markerer det som *Skærelegeme*, og delens eget volumen tæller det ikke med. Trin virker på det som på ethvert legeme. Lapins huller til hyldebærere er en enkelt cirkel ekstruderet som et skærelegeme og derefter gentaget i række op ad siden, over på den anden side og til den bageste række.

For at få en indsats til at følge sit korpus skal du åbne en parameters **⋯**-menu og slå **Følger samlingen** til. Giv parameteren samme nøgle som korpussets parameter (W, D, H, T). Når den placerede del står i en gruppe, henter den værdien fra den første placerede del i gruppen, som ikke selv følger noget. En værdi, du skriver direkte på den placerede del, vinder stadig.

Almindelige Studio-legemer virker også. Tegn en cylinder, gruppér den med de plader, den skal bore i, og sæt flueben ved **Gør det til skærelegeme**.

## I IFC

Hver del, som et skærelegeme skærer i, skrives hel. Hver udskæring bliver til et **IfcOpeningElement**, der udhuler delen (IfcRelVoidsElement), ligesom en væg udhules af sin dørs åbning. Dens GlobalId er det samme ved hver eksport. Selve skærelegemet skrives ikke ud. En hylde med huller til hyldebærere skrives kun som selve hyldepladen.

## Begrænsninger

- Kun Studio-legemer og placerede dele skæres: vægge, dæk og Interiørs skabsmoduler gør ikke.
- Grupper kan ikke indlejres i hinanden, så en indsats slutter sig til korpussets gruppe i stedet for at beholde sin egen gruppe.
- Flytter du korpusset alene inde i dets gruppe, bliver hylderne stående, hvor de var. Flyt hele gruppen.
- Spøgelset for en del, der har sit eget legeme (hyldens huller), kan endnu ikke skjules særskilt: Vis → Skærelegemer skjuler alle skærelegemers spøgelser på én gang.
