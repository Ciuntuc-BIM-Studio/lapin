---
title: Skärkroppar
order: 88
summary: En skärkropp är en negativ kropp som borrar, spårar eller hakar ur de andra delarna i sin sammanställning, på samma sätt som en dörr skär sin vägg. Ett justerbart hyllplan som sätts in i ett skåp borrar sina egna hylltapphål, och de följer skåpets mått.
---

## Vad en skärkropp är

En **skärkropp** är en kropp som tar bort material. Den skär de andra delarna i **sin sammanställning**, vilket är den grupp den står i (en komponents instans är också en grupp). Den skär bara de delar den når och aldrig något utanför sin grupp. En dörr skär sin öppning i sin vägg på samma sätt.

- En del kan ha **skärkroppar**: hål för hylltappar, ett spår för en bakpanel, ett urtag, ett hål för en gångjärnskopp.
- En hel Studio-solid eller placerad del kan göras till en skärkropp från dess Egenskaper.
- Skärningen beräknas om så snart något ändras. Flytta skåpet, ändra dess höjd eller skivornas tjocklek, eller ta bort skärkroppen, så följer skivorna efter. Skivorna behåller sin identitet (sina GlobalId).
- En skärkropp ritas som ett **spöke**: dess orangea kanter, utan ytor, synliga genom skivorna den skär i varje visningskvalitet. **Vy → Skärkroppar** döljer spökena i 3D och visar dem igen; när de är dolda skär de fortfarande, och inget tas bort. Den räknas inte i mängder, kollisioner eller modellens vikt, och den exporteras inte som ett element.

## Lapins skåpdelar

Biblioteket har tre delar och ett paket, klara att använda. Deras mått är vägledande (32 mm-systemet: hål 5 mm i diameter och 12 mm djupa, 37 mm in från fram- och bakkant, med 32 mm mellanrum). Ändra dem till dina egna.

| Del | Vad det är |
|---|---|
| **Cabinet carcass** | Två sidor, en botten och en topp mellan dem, en baksida insatt mellan sidorna. Bredd, djup, höjd, skivtjocklek och bakstyckets tjocklek är parametrar. |
| **Shelf pin holes** | En skärkropp: två rader hål längs varje sida av stommen den sätts in i, från det första hålets höjd till det sista hålet under toppen, vid varje hålavstånd. |
| **Adjustable shelf** | En hylla på fyra tappar mellan sidorna, med sina tapphål: de hela 32 mm-raderna, eller bara dess egna fyra. |
| **Cabinet with adjustable shelf** | Ett paket: stommen, placerad med en justerbar hylla redan insatt. |

Hylltapphålen och den justerbara hyllan **följer stommen**: deras bredd, djup, höjd och skivtjocklek är stommens, så hålen ligger alltid i sidorna oavsett vilken storlek skåpet har.

## Ett skåp med en justerbar hylla, steg för steg

1. Öppna projektbläddrarens flik **Bibliotek**, välj **Från biblioteken** och skriv `shelf` i sökrutan (eller välj källan **Lapin**).

   ![Lapins skåpdelar i Biblioteket](shots/cutter-library.webp)

2. Tryck på nålknappen (**Placera**) på **Cabinet with adjustable shelf**. Lapin lägger till stommen och hyllan i projektet och sätter stommen i din hand. **R** vrider den ett kvarts varv och **M** speglar den.
3. Klicka i planen (eller på marken i 3D) där skåpets främre vänstra hörn ska ligga. Stommen placeras med sin hylla insatt, i ett enda steg. Tryck **Ctrl+Z** en gång för att ta bort båda.
4. Titta på det i 3D. Tapphålen går längs insidan av båda sidorna, och hyllan vilar på det hål som ligger närmast dess höjd. Hålen borras bara i sidorna, aldrig i botten, toppen eller baksidan.

   ![Skåpet med sin justerbara hylla: tapphålen borrade i båda sidorna](shots/cutter-cabinet.webp)

   På nära håll är varje hål utskuret i sidan, med skärkroppens orangea spöke runt omkring:

   ![Hålen i höger sida, närbild](shots/cutter-holes.webp)

   ![Hålen i vänster sida, närbild](shots/cutter-holes-left.webp)

5. Markera stommen och ändra dess **Höjd** (H) eller **Skivtjocklek** (T) i Egenskaper. Raderna med hål växer eller krymper med höjden och flyttar med sidornas insidor. Hyllan blir smalare när sidorna blir tjockare.

   ![Samma skåp högre, med tjockare skivor: hålen följde med](shots/cutter-cabinet-taller.webp)

6. Markera hyllan (dubbelklicka på skåpet för att öppna dess grupp och klicka sedan på hyllan). Dess Egenskaper har **Hyllhöjd**. Med hela rader hoppar hyllan till närmaste hål, 32 mm i taget. Stäng av **Full rows (32 mm system)** för att bara borra de fyra hålen under hyllan.

   ![Hyllans Egenskaper: avsnittet Skärkropp, vad den skär och vad den följer](shots/cutter-properties.webp)

## Sätta in en hylla eller tapphål i ett skåp

En insats är en del med en skärkropp, eller en del som följer en stomme. Den sätts in i ett skåp på samma sätt som en dörr sätts i en vägg:

1. I Biblioteket trycker du på **Placera** på **Adjustable shelf** (eller **Shelf pin holes**).
2. Klicka **inuti** skåpets kontur i planen. Hyllan tar skåpets plats, vridning och mått, går med i dess grupp och borrar sina hål. Ett klick utanför alla skåp placerar den för sig själv, och Lapin talar om det.

Lägg till så många hyllor du vill: var och en borrar sina egna hål. För att flytta en hylla som redan är placerad till ett annat skåp använder du **Sätt in i** i dess Egenskaper.

## Avsnittet Skärkropp i Egenskaper

Varje Studio-solid och placerad del har ett avsnitt **Skärkropp**:

- **Gör till skärkropp** / **Skär sin sammanställning**: hela objektet blir en skärkropp, eller slutar vara en. En del vars kroppar är skärkroppar visar *Delens skärkroppar skär dess sammanställning*.
- **Sammanställning**: gruppen den skär i, och hur många delar gruppen har.
- **Skär**: vad den skär nu. **Skuren av**: på en skuren del, dess skärkroppar, var och en med en knapp för att markera den.
- **Endast**: de delar i sammanställningen den får skära. Utan något ikryssat skär den allt den når.
- **Kroppar med namn**: ett ord som de kroppar den skär måste ha i sitt namn, sin dels namn, sitt materials namn eller sin klass. Lapins tapphål skär bara kroppar som heter *side*.
- **Följer**: de värden en insats hämtar från sin stomme.
- **Sätt in i**: de stommar den här insatsen kan sättas in i.

## Egna skärkroppar

I **Deleditorn** kan vilken kropp som helst vara en skärkropp. Välj **Operation: Skärkropp (skär sammanställningen)** när du extruderar, roterar, sveper eller gör en övergång på den. Bläddraren märker den *Skärkropp*, och delens egen volym räknar inte med den. Steg fungerar på den som på vilken kropp som helst. Lapins tapphål är en enda cirkel extruderad som skärkropp, sedan upprepad längs sidan, över till andra sidan och till den bakre raden.

För att få en insats att följa sin stomme öppnar du en parameters **⋯**-meny och slår på **Följer sammanställningen**. Ge parametern samma nyckel som stommens parameter (W, D, H, T). När den placerade delen står i en grupp tar den det värdet från den första placerade delen i gruppen som själv inte följer något. Ett värde du skriver direkt på den placerade delen vinner fortfarande.

Vanliga Studio-solider fungerar också. Rita en cylinder, gruppera den med skivorna den ska borra i och kryssa i **Gör till skärkropp**.

## I IFC

Varje del som en skärkropp skär skrivs hel. Varje skärning blir ett **IfcOpeningElement** som gör hål i delen (IfcRelVoidsElement), på samma sätt som en vägg får öppning av sin dörr. Dess GlobalId är densamma vid varje export. Själva skärkroppen skrivs inte ut. En hylla med tapphål skrivs bara som sin skiva.

## Begränsningar

- Bara Studio-solider och placerade delar skärs: väggar, bjälklag och Interiörs skåpinredning gör det inte.
- Grupper kan inte nästlas, så en insats går med i stommens grupp i stället för att behålla en egen grupp.
- Att flytta bara stommen, inuti sin grupp, lämnar hyllorna där de var. Flytta hela gruppen.
- Spöket av en del som har en egen kropp (hyllans hål) kan ännu inte döljas för sig: Vy → Skärkroppar döljer varje skärkropps spöke på en gång.
