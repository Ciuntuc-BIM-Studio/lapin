---
title: Rumsdisponering
order: 46
summary: Skissa ett hus rum på stommens axlar med snitt, block och en pensel, kontrollera dem mot dina krav, räta upp dem mot sina målareor och bygg sedan väggar, bjälklag, rum, dörrar, fönster, trappan och taket i ett steg.
---

En rumsdisponering (space layout) är ett hus plan innan någon vägg existerar: stommens axlar, de rum du vill ha med deras målareor, och varje vånings kontur skuren i rum. Du ritar den grovt, som med klossar; Lapin läser vem som rör vid vem, kontrollerar den mot dina krav, rätar upp den på begäran och bygger den. Disponeringen sparas som en kort text, densamma i planverktyget och i en anteckningsboks disponeringscell, så att en lokal AI-modell kan skriva en första åt dig.

Den fungerar på två ställen:

- **Arkitektur → Rumsdisponering** (<kbd>SY</kbd>) i en planvy, för att rita med musen;
- en **disponeringscell** i Python-anteckningsboken, där samma ritning ligger under sin text, bredvid beräkningar och kod (se [Python-skript](python.md#rumsplaneringsceller)).

## Rita rummen

**Arkitektur → Rumsdisponering** bleker ner planen och sätter disponeringens reglage i stället för Egenskaper; **Klar** (eller <kbd>Esc</kbd>) lämnar den. **Ny rumsplanering** börjar från tre fack gånger två (axlarna A–D, 1–3), ett litet hus rumsprogram och bottenvåningen som ett enda rum att skära upp. Varje gest är ett steg som **Ångra** tar tillbaka.

![Rumsdisponeringsverktyget: ett tvåvåningshus på sina axlar, programmet och kraven bredvid](shots/space-layout-tool.webp)

- **Skär**: rita en linje tvärs över ett rum. Den snäpper till närmaste axel eller till 10 cm-modulen och delar rummet; den mindre delen blir det rum som valts i programmet (välj *Kök*, skär sedan loss det från vardagsrummet) eller ett nytt rum.
- **Arrangera**: dra en linje mellan två rum för att flytta den (det ena växer, det andra krymper, och den stannar där ett tredje rum börjar); dra ett rum till ett annat av liknande storlek för att byta plats på dem; klicka på ett rum för att markera det.
- **Måla** och **Radera**: pensla kvadrater på 0,30 till 1,20 m in i det markerade rummet eller ut ur varje rum, för L- och T-former.
- **Placera**: den fyrkantiga knappen bredvid en programpost placerar dess block, anpassat efter dess målarea, på de fria celler där du klickar; dess sidor snäpper till en axel eller en rumslinje i närheten. En terrass bredvid huset placeras på det här sättet.
- **Lås**: hänglåset håller kvar ett rum där det är: ingen gest flyttar det, och inte heller Justera.
- **Våningar**: en flik per våning; **+ Våning** lägger till en ovanpå med trappan där den är och resten som ett enda rum att skära. Våningen under visas som en streckad skugga, för att stapla badrum och väggar. Trappan är ett enda block genom varje våning: flyttad på en våning flyttas den på alla.

![Övervåningen ritad över bottenvåningens skugga; terrassen är ett uterum](shots/space-layout-storeys.webp)

## Linjer och deras roller

Linjerna mellan rummen är väggarnas referenslinjer. Varje linjebit har en roll, som bygget förvandlar till ett element:

| Roll | Ritad | Blir |
|---|---|---|
| Yttervägg (Shell wall) | tjock, svart | en yttervägg, med dess isolering utåt |
| Bärande | tjock, grå | en bärande innervägg |
| Lättvägg | tunn | en innervägg |
| Öppen | prickad | ingen vägg: en rumsavgränsningslinje (kök och vardagsrum) |
| Glaserad | dubbel, blå | en utfackningsvägg |
| Räcke | med streck | ett räcke |

Som standard är byggnadens kontur (dess **silhuett**) yttervägg, en linje på en axel bärande och de övriga lättväggar. **Linjer** målar undantagen: välj en roll, klicka på en linje (med <kbd>Shift</kbd>, hela gränsen mellan dess två rum); *Från kod* ger den sitt standardvärde tillbaka.

## Krav

Under programmet listar **Krav** vad planen måste uppfylla, ✓ uppfyllt eller ✗ inte med anledning, efter varje gest. Peka på ett för att lysa upp dess rum i ritningen.

![Ett krav under pekaren: badrummet på övervåningen ovanför duschrummet nedanför](shots/space-layout-checks.webp)

Listan innehåller `need`-raderna i disponeringens text (ett kök öppet mot vardagsrummet, ett sovrum med dörr mot hallen, vardagsrummet mot söder, badrummet ovanför det nedanför, en minsta bredd, ett areaintervall: se [Python-skript](python.md#krav-vad-planlosningen-maste-uppfylla)), varje rums målarea (uppfylld inom 10 %, räknad **netto**, innanför väggarna), trappan på samma plats på varje våning samt, märkta *vägledande*, de mått som ett rum understiger enligt Lapins egna grova minimivärden: dessa är bara varningar, aldrig en norm. När disponeringen har `brief`-rader (en anteckningsboks prompt skriver dem: se [nedan](#the-brief-checked)) börjar listan med briefens kontroller, märkta *brief*.

## Justera

**Justera** rätar upp en grov ritning. Det flyttar linjerna mot varje rums mål-nettoarea, samtidigt som det behåller vem som rör vid vem: väggar på axlar stannar på sina axlar, de andra linjerna går till 10 cm-steg, rum behåller en rimlig minsta bredd och proportion samt en dörrbredd på sin vägg mot hallen, och låsta rum stannar på plats. Förslaget ritas streckat i orange över din disponering, med de linjer som flyttas tjockare, tillsammans med det som inte kunde uppfyllas och varför. **Godkänn** skriver in det i disponeringen; **Förkasta** lämnar den som den var.

Justera siktar också mot de **krav** som flyttande av linjer kan uppfylla: en dörrs 0,90 m mellan två rum (`need wc door hall`), en minsta bredd (avläst på varje del av ett L-format rum, så att en smal skänkel breddas också), ett areaintervall, en proportion, en gemensam sida hållen tillräckligt lång för att användas, en fasadsida, ett rum hållet ovanför det nedanför; samt mot varje rums mål inom 10 % och Lapins vägledande minimivärden. Under förslaget anges hur många krav som brister som ritat och med förslaget, vilka det åtgärdar och, för vart och ett det inte kan uppfylla, varför: **Kräver ett annat snitt** (två rum som inte borde röra vid varandra, eller borde och inte gör det, ett rum utan sida mot den begärda fasaden: att flytta linjer behåller vem som rör vid vem, så skär på nytt eller flytta ett block), **Kräver en annan roll på en sida** (en `edge`-rad ger den), eller **Hålls tillbaka av de andra kraven**. Ett krav som uppfylls som ritat bryts aldrig av förslaget.

![Justeras förslag över bottenvåningen: linjen mellan köket och vardagsrummet flyttad mot deras mål](shots/space-layout-adjust.webp)

## Bygg

**Bygg** skapar huset i ett ångringssteg:

- väggarna efter roll, med sin axel på disponeringens linjer, ytterväggarna vända utåt;
- ett bjälklag på varje våning på ytterväggens kontur, med trappans öppning;
- rummen innanför sina väggar, med sina namn och funktioner;
- trappan i sitt block, från sin våning till nästa: rak i ett långt, smalt block, en U-trappa annars;
- dörrarna och fönstren efter varje rums funktion, så som rummets [egna dörrar och fönster](rooms.md#dorrar-och-fonster-fran-rummet): ett sovrum en dörr mot hallen och fönster på sina ytterväggar tills de når en åttondel av dess golv, ett vardagsrum fönster på sina fasader, ett badrum en smal dörr och ett litet högt fönster, hallen entrén;
- uterum (en terrass, en loggia, en balkong, en veranda) som [uterum](rooms.md#uteutrymmen), med eget bjälklag och ett bröstningsvärn eller räcke på sina öppna sidor;
- taket, valt bredvid Bygg (*Inget tak*, valmat, sadeltak, pulpettak eller platt), på översta våningens kontur.

![Det byggda huset: väggar, bjälklag, rum, dörrar, fönster, trappan och terrassen](shots/space-layout-built.webp)

Ändra disponeringen och klicka på **Bygg** igen: huset byggs om och dess element behåller sina ID:n, så förteckningar, taggar och länkar till dem stannar kvar. En dörr du flyttat eller vänt för hand stannar där du satte den.

![Samma hus i 3D, under sitt valmade tak](shots/space-layout-3d.webp)

Andelar, höjder och uppbyggnader som bygget använder är vägledande: kontrollera dem mot din egen norm. Från en anteckningsbok tar bygget regler (väggtyper och tjocklekar, vilket rum som får vilken dörr eller fönster, entréns sida, trappans form, terrassens räcke och fall, takets lutning och taksprång): se [Python-skript](python.md#rumsplaneringsceller).

## I en anteckningsbok: från en brief till ett hus

Exempelanteckningsboken `python/examples/house_p1e.py` går hela vägen för en bottenvåning, en våning och ett tak (P+1E):

1. en **beräkningscell** med axlarnas fackbredder, våningshöjden och väggarnas tjocklekar;
2. en **promptcell** med briefen; **Generera** ber en lokal Ollama-modell om en disponeringscell och en cell som bygger den (`gemma4:12b` skrev de bästa disponeringarna i våra försök);
3. **disponeringscellen**: programmet, kraven och varje vånings snitträd, ritat under den med samma verktyg som planverktyget;
4. **Justera**, i cellen eller i kod;
5. **bygget** med sina regler;
6. en **resultatcell** med nettoareorna mot sina mål, varje rums fönsterarea och kraven, sparad med projektet.

### Briefen, kontrollerad

En liten lokal modell kan skriva en disponering som låter bra och ändå struntar i briefen: sovrummen på nedervåningen, ingen trappa, ett rum hämtat från Lapins eget exempel. Så innan den skriver disponeringen sammanfattar modellen briefen i några `brief`-rader, en per våning, och Lapin kontrollerar disponeringen mot dem:

```
brief P: living, kitchen, bath, hall, stair
brief E: 2 bedroom, bath, hall, stair, terrace
```

En post är ett antal (när fler än ett), ett rums funktion (living, kitchen, dining, bedroom, bath, wc, hall, storage, office, technical, stair, terrace…) och, när briefen anger en sådan, en area i m². Där briefen anger ett tal tydligt (P+1E, ett enplanshus, tre sovrum, *trei dormitoare*) rättar Lapin sammanfattningen efter det, och lägger till trappan och en hall på varje våning i ett hus med flera våningar. Raderna läggs överst i disponeringscellen, där du läser och redigerar dem som vilken annan rad som helst.

Kravlistan börjar sedan med briefens kontroller, märkta *brief*: våningarna, varje rum som briefen begär på sin våning (och dess nettoarea inom 15 % när briefen anger en), inget på en våning som briefen inte begärde (hallar undantagna), samt trappan på varje våning. Peka på en för att lysa upp de rum den gäller. När modellens disponering missar dem frågar Lapin den en gång till, och talar om vad briefen bad om och vad disponeringen har (”the brief asks for 2 bedroom on E; the layout has none there; on P: bed1, bed2”), och behåller det svar som missar färre. Små modeller missar ändå några: rätta snitträden för hand, eller skriv en prompt nedanför som ber om att rätta de fallerande kontrollerna.

![Exemplets disponeringscell: bottenvåningen ritad under sin text, kraven uppfyllda](shots/space-layout-cell.webp)

Ändra en axel eller en tjocklek i beräkningen, klicka på **Kör alla**, så följer huset med och behåller sina ID:n.

![Resultatcellen: nettoareor mot sina mål, fönsterarea, krav](shots/space-layout-result.webp)
