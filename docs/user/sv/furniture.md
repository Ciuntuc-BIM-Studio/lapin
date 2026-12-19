---
title: Möbler
order: 47
summary: Soffor, hörnsoffor, fåtöljer, stolar, sängar, garderober, byråer, bokhyllor, skänkar, bord, skrivbord, kök i sex planlösningar och sanitetsarmaturer, från parametriska typer, placerade mot väggar med ett klick.
---

<!-- video furniture -->

## Placera möbler

Fliken **Interiör** har, efter ytskikten, ett verktyg, **Placera möbel**, för varje sorts möbel: sorten väljs i kommandoradens fält (grupperat i sittplatser, sängar, förvaring, bord och modeller), och varje sort behåller sina egna bokstäver: **Soffa** (<kbd>SO</kbd>), **Hörnsoffa**, **Fåtölj** (<kbd>AC</kbd>), **Stol**, **Säng** (<kbd>BD</kbd>), **Sängbord**, **Garderob** (<kbd>WD</kbd>), **Byrå**, **Bokhylla**, **Skänk**, **Bord** (<kbd>TB</kbd>), **Soffbord** och **Skrivbord**. Välj sort och klicka i planen.

Klicka nära en vägg så ställer sig möbeln med ryggen mot den. Dess baksida hamnar på väggens yta (på putsen, inte på kärnan), dess framsida vänds mot rummet, och den glider längs väggen tills den inte längre går in i väggen tvärs över ett hörn. Klicka längre från någon vägg så står möbeln där du klickade.

Medan ett verktyg är aktivt visar kommandoradens fält:

- **typen** som verktyget placerar ut, vald bland projektets typer av den sorten (om det inte finns någon ännu skapas den första när du placerar möbeln);
- **vridningen**, 0°, 90°, 180° eller 270°, för en fristående möbel;
- **Mot väggar**, som du kan stänga av för att placera en möbel exakt där du klickar, även intill en vägg.

Egenskapspanelen visar samma typ innan du klickar, med dess storlek och **Redigera typer…**.

![Ett vardagsrum, ett kök och ett sovrum möblerat, i plan](shots/furniture-plan.webp)

Planer ritar möbler med sin symbol, enligt ritkonvention, inte skurna:

- en soffa med ryggstöd, armstöd och kuddar;
- en säng med sänggavel, kuddar och vikt täcke;
- en garderob med klädstång och dörrar;
- ett kök med diskho och spishäll, samt överskåpen streckade.

Elevationer och sektioner ritar kropparna med sina materials skrafferingar. I 3D är möblerna lågpolygonal-kroppar skapade av Lapin.

![Det möblerade huset i 3D](shots/furniture-3d.webp)

## Stolar runt ett bord och köket

**Stolar runt ett bord:** klicka på ett bord eller ett skrivbord. Stolar placeras längs långsidorna, ungefär en var 600 mm, och en vid varje kortsida när änden är tillräckligt bred; ett runt bord får dem i en cirkel. Varje stol vänds mot bordet. Ett skrivbord får bara stolar på sin framsida. Stolarna är av den typ som valts för verktyget **Stol**.

**Kök** (<kbd>KT</kbd>) ritas med två punkter längs en vägg:

- linjens längd är kökets längd, och dess baksida ligger på väggens yta;
- bänkskåpen delas upp jämnt på cirka 600 mm;
- det har en bänkskiva, en diskho och en spishäll (var de står längs raden anges på typen), överskåp ovanför och ett högskåp för kylen i ena änden.

Ett köks **Längd** förblir redigerbar i dess egenskaper; enheterna delas upp på nytt.

### Köksplanlösningar

En kökstyp har en **Planlösning**: **En vägg** (den raka raden), **Parallellkök** (två parallella rader med en gång mellan), **L-format**, **U-format**, **Köksö** (en rad på bakväggen och en separat ö med sin gång) eller **Halvö** (ett L med en rad som sträcker sig ut från dess vinkelben, med utskjutande bänkskiva för barstolar). Att välja en startar typen från den planlösningens mått, och varje mått förblir redigerbart bredvid förhandsgranskningen: vinkelbenens längder från bakväggen, gången mellan raderna, den motsatta radens längd, köksöns längd, djup och läge, halvöns längd och överhäng, och för ett L eller en halvö hörnet till vänster eller höger.

![De sex planlösningarna i plan: en vägg, parallellkök, L-format, U-format, köksö och halvö](shots/kitchen-layouts.webp)

**Diskho på** och **Spishäll på** placerar dem på huvudraden eller på den andra delen (vinkelbenet, motsatt rad, ön, halvön), **Diskho vid** och **Spishäll vid** anger var längs den, och **Högskåpet (kyl)** står vid en fri ände. Hörnskåpen är blinda; överskåp finns bara på rader mot en vägg, inte på en köksö eller en halvö.

![En kökstyp: L-format](shots/kitchen-layout-types.webp)

**Kök** (<kbd>KT</kbd>) ritar valfri planlösning med två punkter längs väggen som huvudraden står mot: linjen är dess längd, med baksidan på väggens yta, och ett L, en halvö, ett U eller ett parallellkök skjuts in i hörnet eller mellan väggarna det ritas nära. **Spegelvänd** ger ett L eller en halvö sitt hörn på andra sidan. Möbelförteckningen namnger planlösningen och anger fotavtryckets djup. I IFC förblir det en IfcFurniture av en användardefinierad typ Kitchen.

### Köksenheter och vitvaror

En kökstyp kan lista sina egna **enheter** under sina parametrar i **Möbeltyper**, på två rader:

- **Bänkraden**: huvudradens enheter från vänster sett framifrån (efter ett blindhörn);
- **Överskåpsraden**: enheterna som hänger ovanför den.

**Lägg till** lägger en enhet av vald sort i slutet av en rad. **Typisk rad** startar bänkraden med en diskbänk, en diskmaskin, en lådhurts och en spishäll över en ugn. Pilarna flyttar en enhet åt vänster eller höger, och papperskorgen tar bort den.

Varje enhet har en **bredd**. Ett skåp tar valfri bredd från 100 till 800 mm: välj 150, 200, 300, 400, 450, 500, 600 eller 800, eller skriv in ett annat mått. En vitvara tar de storlekar den finns i. Enheterna på bänkraden är:

- **Bänkskåp**, vars **Front** är en låda över en lucka, luckor (en eller två, med den sida en enkel lucka är **hängd på**), lådor (1 till 4), kastrullådor (en grund låda över två djupa) eller öppna hyllor;
- **Diskbänksskåp**: en enkel ho, en 1½-ho, en dubbelho (från 800) eller en hörnho, med en standardblandare, en utdragbar blandare eller ingen. En hörnho når in i blindhörnet när den står bredvid det.
- **Spishäll över ugn**, 600, 800 eller 900 bred, induktion eller gas, med eller utan ugnen under den;
- **Fristående spis**, 500, 600 eller 900 bred, induktion eller gas. Bänkskivan stannar på ömse sidor om den.
- **Diskmaskin**, integrerad, 450 eller 600 bred, bakom en fullhöjdsfront som matchar de andra;
- **Kylskåp**: under bänken, högt och integrerat (en kyldörr över en frysdörr) eller fristående;
- **Högskåp med ugn**, med lådor under ugnen och en lucka ovanför den;
- **Högskåp**, med luckor eller öppna hyllor;
- **Passbit** och **Mellanrum**.

Ett högskåp, ett kylskåp eller en ugnsenhet har sin egen **Höjd**. På överskåpsraden har ett **Överskåp** luckor, vitrinluckor eller öppna hyllor, sin egen **Höjd** och sin egen höjd **Från golvet**. Lämna endera tom för att ta radens värden. En **Köksfläkt** är en skorstensfläkt (650 över bänkskivan, med sin kanal upp till överskåpens ovankant) eller en integrerad fläkt i ett överskåp. Ett **Mellanrum** lämnar väggen bar. Överskåp kliver förbi ett högskåp.

Utan någon överskåpsrad listad får varje bänkskåp ett överskåp med samma bredd, och en spishäll eller spis får en skorstensfläkt. På en köksö eller en halvö hänger **Fläkt över spishällen där** en fläkt över den spishäll som står där.

Det som enheterna lämnar av raden delas upp jämnt som förut, och mindre än 100 mm blir en passbit. Enheter som inte ryms i raden utelämnas, och förhandsgranskningen och elementet anger detta. **Anpassa till enheter** i ett köks egenskaper sätter dess längd till vad dess enheter behöver: deras bredd, plus ett blindhörn och högskåpet i änden. En typ utan egna enheter byggs som förut.

I plan har varje enhet sin egen symbol:

- bänkluckornas slagningar, streckade och endast i den finaste detaljnivån;
- diskhons hoar och blandare;
- spishällens zoner eller brännare;
- högskåp överkryssade;
- **DW** på diskmaskinen, **F** på ett kylskåp och **OV** på en ugnsenhet;
- överskåp och fläktar som överliggande.

Elevationer och 3D visar varje front, handtag och vitvara.

Materialen har ytterligare två roller: **Sockel** och **Handtag**, utöver fronterna, stommen (kroppen), bänkskivan (ovansidan), metall och glas. En kökstyp som skapats tidigare tar sin kropps material för sockeln och sin metalls material för handtagen.

![En kökstyp med sina enheter: bänkraden och överskåpsraden, med motorns förhandsgranskning](shots/kitchen-units-types.webp)

![Ett kök med blandade enheter och vitvaror, i 3D](shots/kitchen-units-3d.webp)

**Interiör → Köksenheter** skapar en förteckning över varje köks enheter, från vänster, bänkraden sedan överskåpsraden, med bredd, höjd och front eller vitvara. I IFC förblir köket en IfcFurniture av sin typ, och enheterna följer med typen så att Lapin läser tillbaka dem.

## Snickerier och moderna möbler

**Interiör → Placera möbel**, med sorten satt till **Snickerier** (under Förvaring), placerar möbler byggda av skivor: garderober, bokhyllor, skänkar, TV-bänkar, byråer, kommoder, skrivbord, hallmöbler, sängar och sängbord. Du konfigurerar var och en i **Möbeltyper**. Välj **Snickerier** och ett **Förval** där, sedan **Ny typ**. Förvalet anger måtten, underredet, toppskivan och stommarna, och varje värde förblir redigerbart. Att välja ett annat förval senare startar om typen från det förvalets värden och behåller dess material.

En snickerimöbel består av en eller flera **stommar** sida vid sida, listade från vänster sett framifrån:

- **Stomme** lägger till en i slutet, delningsknappen delar upp en i två halvor, pilarna flyttar en och papperskorgen tar bort den.
- En stomme med en **Bredd** behåller den. Stommar utan bredd delar på det som de andra lämnar av möbelns bredd. **Anpassa bredd** gör möbeln lika bred som sina stommar när alla har bredder. Stommar som inte får plats utelämnas, och förhandsgranskningen anger det.
- En stomme med en egen **Höjd** är lägre än möbeln, som den låga delen av en hallmöbel.
- Ett **Knäutrymme** är en stomme utan låda, såsom utrymmet under ett skrivbord. Toppskivan löper över det, och en gavel håller upp toppskivan i änden av möbeln.

Varje stomme rymmer **zoner** staplade nerifrån och upp, med en skiljevägg mellan varannan. Listan visar dem som de står, med den översta först. Pilen lägger till en zon ovanför den översta. En zon har en egen **Höjd**, eller en **Andel av resten**, och sin **Front**:

- **Öppen**;
- **Luckor**: 1 till 4, en enkel lucka **Hängd på** vänster eller höger, **Vitrinskiva** eller ej;
- **Lådor**: 1 till 6, var och en med sin låda bakom sig. **Höjder efter förhållande, uppifrån** anger deras höjder: 1:1:2 gör den nedersta lådan dubbelt så hög som de andra. Tomt gör alla lika höga.
- **Klaff**, som **fälls uppåt** eller **fälls nedåt**.

Bakom öppna fronter, luckor eller en klaff kan en zon ha **Hyllplan** (flyttbara om du inte avmarkerar **Flyttbara hyllplan**) och en **Klädstång**. Bakom luckor kan den också ha **Innerlådor** längst ner. Lådor under luckor är två zoner i en stomme: lådor längst ner med sin höjd och luckor ovanför dem.

Avsnitten under förvalet anger resten:

- **Konstruktion**: tjockleken på stommens skivor, bakstycket, hyllplanen och fronterna; topp och botten **mellan sidorna** eller **över sidorna**; bakstycket **infällt** (10 mm in från baksidan) eller **lagt på baksidan**.
- **Underrede**: en **Sockel**, med sin höjd och hur långt indragen den är; **Ben** (smala metallben, avsmalnande träben eller en medram), med sin höjd; **Vägghängd**, med höjden på undersidan; eller **Inget**. På en sockel eller på ben mäts möbelns höjd upp till dess ovansida. När den är vägghängd är möbelns höjd dess egen och **Hängd på** anger var dess undersida sitter.
- **Toppskiva**: **Ingen** (stommarnas egna toppar), **Utskjutande** (förbi framsidan och gavlarna med sitt överhäng) eller en **Bänkskiva** (endast förbi framsidan), med sin tjocklek. **Urtag för tvättställ i toppen** skär ut en platshållare för en kommods tvättställ och ritar det med sin blandare.
- **Fronter**: **Släta**, **Ramlucka** (ramstycken runt en infälld spegel) eller **Räfflade** (lodräta spår frästa i fronten). Handtagen är **Inga** (tryck för att öppna), ett **J-greppsprofil** fräst i fronternas kant, en **Bygel**, en **Knopp** eller ett **Kantgrepp**. **Skjutdörrar tvärs över** sätter så många skjutdörrar på två spår framför alla stommarna, som på en garderob.

En säng skapad från förvalet **Säng** har en ram, en sänggavel så hög som typen, en bottenskiva, madrassen och kuddarna. Den har **Madrassens ovansida** och lådor under den på båda sidor, till vänster eller till höger.

Knapparna under **Stilar** lägger ett modernt utseende över typens värden i ett enda steg:

- **Handtagslös, tryck för att öppna**;
- **J-greppsprofil**;
- **Smala metallben**;
- **Svävande, vägghängd**;
- **Räfflade fronter**;
- **Tvåtonad, trä och färg**: en stomme och toppskiva i ek med salviagröna fronter;
- **Ramluckor, knoppar**.

Materialen har sina roller: kropp (stommen), fronter, toppskiva, bakstycke, sockel, ben, handtag, glas, metall (stången, blandaren) och linne (en sängs madrass). De material Lapin börjar med är vägledande: ange dina egna.

Varje skiva är en solid av sitt material. I plan visar möbeln sin kontur, fronternas linje, skarvarna mellan sina stommar och, i den finaste detaljnivån, sina luckors slagningar streckade. En möbel som hänger över 1,2 m ritas som överliggande. Elevationer och 3D visar skivor, fronter och handtag.

Förteckningen i förhandsgranskningen visar typens **Kapningslista**: varje del (sidor, botten, topp, bakstycke, skiljeväggar, hyllplan, sockel, lådor, därefter fronterna separat) med sin stomme, sin längd längs fiberriktningen × bredd × tjocklek och antal. **Interiör → Kapningslista** skapar kapningslistan för varje snickerityp i projektet, multiplicerat med dess möbler. Den listar endast skivor: gejdrar, gångjärn, ben och handtag är beslag. Fiberriktningen för snickeriernas skivor kommer från konfiguratorn: sidor, gavlar och bakstycken löper uppåt, bottnar, toppar, hyllplan och socklar löper tvärs över skåpet, lådsidor längs sidorna och varje front enligt sin stil. **Rotera fiberriktning** fungerar på Studio-delar och solider, inte på konfiguratorns skivor: för ett skåp vars skivor du vill vrida en och en, använd en del från **Studio → Delar** (till exempel bibliotekets skåpstomme) och se [Rotera fiberriktning](studio-parts.md#rotate-grain-turn-a-boards-grain-with-a-click).

![Snickerikonfiguratorn: ett förval, stilarna, konstruktionen, stommarna och deras zoner, bredvid motorns förhandsgranskning och kapningslista](shots/casework-types.webp)

![Snickerier i 3D: en skänk på avsmalnande ben, en räfflad vägghängd TV-bänk, en garderob och ett skrivbord](shots/casework-3d.webp)

I IFC är en snickerimöbel en IfcFurniture av sin typ, med sitt förvals fördefinierade typ (SHELF för en bokhylla, DESK, BED, eller USERDEFINED med Wardrobe, Sideboard, TV unit, Bathroom vanity…). Dess stommar följer med typen, så Lapin läser tillbaka dem. De garderobs-, skänk- och byråsorter som skapats tidigare förblir som de var.

## Möbler från modeller

**Interiör → Från en modell** placerar mjuka och formade möbler skapade från färdiga modeller: soffor, en soffa med schäslong, hörnsoffsektioner, en sittpuff, fåtöljer, en vilfåtölj, stolar, en kontorsstol, barstolar, bänkar, matbord, runda bord och soffbord, ett sidobord, golv-, bords-, pendel- och vägglampor, krukväxter och mattor. Modellerna är lågpolygonala mesh-modeller under CC0-licens (Kenney's Furniture Kit), som levereras med Lapin med källa och licens registrerade.

En modell **sträcks efter zoner**: varje modell har ett band längs varje axel som sträcker sig, medan det som ligger före och efter behåller sin storlek. Gör en soffa bredare så förblir dess armstöd och ben som de är medan sitsen växer, så att en tvåsitssoffa blir en tresitssoffa; gör ett bord högre så växer bara benen, medan bordsskivan behåller sin tjocklek. Runda bord, lampskärmar och växter skalas som en helhet. Varje modell har en minsta och en största storlek den kan ta; en storlek utanför dem stannar vid gränsen.

Det snabbaste sättet att hitta en är [Placera katalog](interface.md#the-place-catalogue) (**Interiör → Mina möbler…**): varje modell finns där för sig, med sin bild, i sin grupp (soffor, fåtöljer, stolar, bord, lampor, växter, mattor). Klicka på en så placerar **Placera möbel** ut den; den första möbeln skapar projektets typ av den, och nästa använder den typen.

I **Möbeltyper**, välj **Från en modell** och en modell, och sedan **Ny typ**. En typ av en modell har:

- **galleriet** med modeller per grupp (soffor, fåtöljer, stolar, bord, lampor, växter, mattor): klicka på en annan för att byta typens modell, så tar den den modellens storlek och material;
- dess **bredd**, **djup** och **höjd**, vart och ett inom modellens intervall (hovra över ett fält för att se det). Förhandsgranskningen bredvid är motorns, så den visar sträckningen medan du skriver: planen sedd uppifrån och framsidan i typens färger;
- **Hängd på**, för en pendel, en vägglampa eller en bordslampa, höjden till dess undersida;
- **Utseenden** (Nordisk, Mörk, Varm, Mjuk), som ställer in materialen för varje del i ett steg, samt en rad färger för varje del: klädsel, accent (en mattas bård, ett andra tyg), kropp, ovansida, ben, metall, glas, skärm, bladverk och kruka. Materialen är vägledande: skriv dina egna i materialen nedan.

I plan ritas en möbel från en modell som sin kropp sedd uppifrån, ritad av motorn med dolda linjer borttagna; en soffa visar också sina sittplatser i 1:50 och finare. En lampa som hänger över 1,2 m ritas som överliggande. Bord, stolar, mattor och fristående lampor står där du klickar; soffor, fåtöljer och sidobord ställer sig med ryggen mot närmaste vägg precis som övriga möbler.

En lampa lyser upp 3D-vyerna Mellan och Realistisk så snart den har ljusdata: markera den och välj **Gör den till en ljuskälla** i dess avsnitt **Ljus** (på dess typ, så att varje lampa av typen lyser), och ställ sedan in lumen och färgtemperatur samt **Från** nära dess topp för en lampskärm. Se [Ljus och natt](views.md#lights-and-the-night).

![Dialogrutan Möbeltyper med en soffa från en modell: galleriet, dess storlek, utseenden och färger, bredvid motorns förhandsgranskning](shots/furniture-models-types.webp)

![Ett vardagsrum möblerat från modeller: en soffa sträckt till 2,6 m, fåtöljer, ett soffbord på en matta, en golvlampa och växter](shots/furniture-models-3d.webp)

I IFC är en möbel från en modell en IfcFurniture av sin typ med modellens fördefinierade typ (SOFA, CHAIR, TABLE, eller USERDEFINED med Floor lamp, Plant, Rug…), och dess kropp är det sträckta meshet, som en facetterad B-rep eller en face set enligt exportens önskemål. Modellen och storleken följer med typen, så Lapin läser tillbaka dem. Möbelförteckningen listar dem efter grupp och modell.

## Egna modeller

En modell du har skapat, köpt eller laddat ner (en soffa från en tillverkares katalog, en lampa du modellerat) kan användas som Lapins egna, om den är en **GLB** (binär glTF). I **Möbeltyper** öppnar **Importera modell (GLB)…** **Dina möbelmodeller**: dess lista till vänster och **Tillbaka till möbeltyperna** (stängningsknappen) uppe till höger.

**Importera.** Välj filen. Lapin läser in dess storlek och material från den och frågar efter:

- ett **Namn**;
- **Licensen**: vems modellen är och på vilka villkor (CC0-1.0, CC-BY-4.0, din egen…). Den är obligatorisk, så **Importera** förblir grå utan den: en modell kommer in med sina villkor, och de följer med den vart den än tar vägen;
- **Källan**: tillverkaren, webbplatsen, adressen den laddades ner från;
- **Gruppen** den ska listas under i galleriet (**Mina modeller** om du lämnar den tom).

![Importera en GLB: namn, licens, källa och grupp](shots/furniture-model-import.webp)

**Modellens inställningar.** Välj den i listan för att ändra:

- **Storlek (bredd, djup, höjd)**: vad en ny typ av den börjar med, samt **Minsta storlek** och **Största storlek** den kan anta;
- **Hängd på**: höjden på dess undersida, för en vägglampa eller en pendel (0: på golvet);
- **Står mot en vägg** och **Sittplatser**, som för Lapins soffor och fåtöljer;
- **Filens material → roller**: varje material i filen ges en roll (klädsel, accent, kropp, ovansida, ben, metall, glas, skärm, bladverk, kruka). En typ av modellen ger ett material till varje roll, så att varje material med samma roll tar samma färg, och utseendena och färgerna i typdialogrutan når modellen;
- **Sträckzoner**: kryssa i för varje axel och dra de två reglagen för att ange vilket band som sträcker sig. Utanför bandet behåller modellen sin storlek (en soffas armstöd, ett bords ben); innanför det växer den med möbeln. En axel utan zon **skalas som helhet**.

**Spara** sparar ändringarna, och de typer som skapats av modellen följer efter. **Ta bort** tar bort modellen så snart ingen typ är skapad av den.

![En modells inställningar: dess storlekar, rollerna för dess material och dess sträckzoner](shots/furniture-model-editor.webp)

Tillbaka i **Möbeltyper** ligger modellerna i galleriet efter Lapins, i sin grupp; skapa en typ av en med **Från en modell**, som för de andra, och ge den storlek och färg. Dina modeller följer med projektet och med de typer du sparar i **Mina möbler**.

### En symbol för planen

Som standard ritar en plan en möbel som dess kropp sedd uppifrån. En typ kan använda en egen symbol av dig i stället (se [Rita](drafting.md), Symboler): i **Möbeltyper** listar **Plansymbol** symbolerna i kategorin **Möbler** först och sedan övriga; **Ritad uppifrån** återgår till kroppen. Symbolen skalas till möbelns storlek, så varje möbel av typen följer med när typen eller symbolen ändras. Den gäller planen; **Symboler per vy** nedan ger de andra nivåerna och elevationerna sina.

![En typ av en egen modell med sin plansymbol](shots/furniture-plan-symbol-field.webp)

![En soffa av en egen modell i plan, ritad med sin symbol](shots/furniture-plan-symbol.webp)

### Symboler per vy

En typ kan rymma varje ritning av ett objekt: en enkel kontur i grova planer, en detaljerad i fina planer, rena linjer i elevationer och sin kropp i 3D. Rita var och en och spara den med **Spara som symbol…**: en plansymbol med infogningspunkten i möbelns mitt, en elevationssymbol med infogningspunkten mitt under möbelns fot. Ange dem sedan i **Möbeltyper**, under **Symboler per vy**:

- **Plan i LOD 100**, **Plan i LOD 200** och **Plan i LOD 300**: symbolen som en plan på den detaljeringsgraden ritar (Vyinställningar eller Synlighet / Grafik → detaljeringsgrad). En plan i LOD 350 eller 400 ritar LOD 300-symbolen. En nivå utan angiven symbol tar den grövre nivåns symbol, sedan **Plansymbol**, sedan kroppen sedd uppifrån.
- **Framsida (elevation)**, **Sida (elevation)** och **Baksida (elevation)**: det som elevationer och sektioner ritar i stället för kroppen, utifrån vilken sida de ser. Sidosymbolen ritas sedd från möbelns högra sida, och speglas från dess vänstra sida. En sida utan angiven symbol visar kroppen projicerad, som förut.

En sektion vars plan skär igenom möbeln skär fortfarande dess kropp. 3D-vyer och tillverkningsritningar visar kroppen. Förhandsgranskningen visar framsidans symbol i stället för kroppens framsida. Ritblad och PDF skriver ut det varje vy visar, och varje möbel av typen följer en ändring av den. En typ utan något av detta angett ritas som förut.

![En sofftyps symboler per vy: en kontur för LOD 100-planer och dess framsida för elevationer](shots/furniture-symbols-by-view.webp)

### En mask under möbeln

En möbel eller en sanitetsarmatur döljer det som ligger under den i plan: rummets golvbeläggningsskraffering och golvens ytskraffering stannar vid dess kontur i stället för att löpa rakt igenom sängen, bordet eller WC-stolen. Konturen är möbelns egen, från dess plansymbol (dess kropp sedd uppifrån, eller din symbol): den yttre linjen när en enda håller hela symbolen, annars den minsta formen runt den. Ritblad, PDF och DXF skriver ut den likadant, eftersom motorn ritar dem alla. Ett rums färgfyllning ligger kvar under möbeln.

Det är vystilens **Mask under möbler** (**Vy → Vyinställningar** för en vy, **Hantera → Vystilar** för alla vyer av en stil): påslagen i varje stil i ett nytt projekt. Ett projekt som skapats före det här alternativet behåller sina planer som de var, med masken avstängd i varje stil: kryssa i den för att maskera. I **Möbeltyper** stänger **Mask i plan** av den för en typ (dess skraffering lyser igenom, som förut), och **Planfyllning** fyller möbelns kontur med en valfri färg, under dess linjer.

## Sanitetsarmaturer

Fliken **Interiör**s grupp **Sanitet** har **Sanitetsarmatur**: samma Placera-verktyg, inställt på armaturerna, som fältet listar under **Sanitet**:

- en **WC**, vägghängd eller golvstående, med inbyggd cistern (spolknappen på väggen) eller synlig cistern;
- en **bidé**, vägghängd eller golvstående, med eller utan blandare;
- ett **tvättställ**, rektangulärt eller ovalt, på vägg, med pelare eller halvpelare, med blandare på porslinet, ut ur väggen eller ingen;
- en **kommod**: ett skåp med lådor, på vägg eller på sockel, med tvättstället nedsänkt i skivan;
- en **dusch**: ett rektangulärt eller kvartscirkelformat kar, dess höjd och dess duschvägg: slagdörr, skjutpartier, duschskärm eller ingen; blandare, stång och duschsil på väggen bakom den;
- ett **badkar**, med eller utan frontpanel (utan står det på fötter), med blandare på kanten, ut ur väggen eller ingen;
- en **diskbänk**, nedsänkt i en bänkskiva: en eller två hoar, avrinningsplan till vänster eller höger, en blandare;
- **badrumstillbehör**: en handdukstork/-hängare, ett stödhandtag, en spegel och en toalettpappershållare, var och en hängd på sin höjd.

Klicka nära en vägg så ställer sig armaturen mot den, precis som möbler gör: baksidan av en WC eller ett tvättställ mot väggens yta, framsidan mot rummet, inskjuten fritt från väggen tvärs över ett hörn. En hörndusch som klickas vid ett hörn tar det hörnet.

Planer ritar varje armatur med sin vanliga symbol: en WC-skål och sits med cistern; ett tvättställs skål, bottenventil och blandare; en duschkarskant, krysset som faller mot golvbrunnen och dörrens slagning (från 1:200 och finare); ett badkars kar, avlopp och blandare; en diskbänks hoar och avrinningsplan. Sektioner, elevationer och 3D visar deras kroppar med sina material.

![Ett badrum och en diskbänk i plan](shots/furniture-sanitary-plan.webp)

![Badrummet i 3D](shots/furniture-sanitary-3d.webp)

I **Möbeltyper** ligger armaturerna i sin egen grupp **Sanitet**. Utöver bredd, djup och höjd (en WC:s höjd är dess sits, ett tvättställs eller en diskbänks är dess kant, ett badkars är dess ovankant, en duschs är dess sil) har en armaturtyp **Vanlig storlek**: de storlekar dessa armaturer vanligtvis finns i, som ställer in typens storlek (och monteringen som hör till) i ett enda val. De är **vägledande**: en tillverkares egna mått finns i dess katalog, och en typ kan anta valfri storlek. **Egen** betyder att typens storlek inte är en av de listade. Materialen är per roll: porslinet, en WC-sits, blandare och beslag, duschens glas, en diskbänks stål, en spegels glas.

**Plansymbol** listar symbolerna i kategorin **Sanitet** först: en typ kan ritas med en symbol du ritat, som vilken möbel som helst.

![En duschtyp: dess vanliga storlekar och förhandsgranskning](shots/furniture-sanitary-types.webp)

I IFC är en armatur en **IfcSanitaryTerminal** av sin **IfcSanitaryTerminalType**, med sin fördefinierade typ: TOILETPAN, BIDET, WASHHANDBASIN (ett tvättställ och en kommod), SHOWER, BATH eller SINK. Den bär sina anslutningspunkter som **IfcDistributionPort**: kall- och varmvatten in (en WC endast kallt, till sin cistern), spillvatten ut, in i väggen eller ner genom golvet, med den dimension den vanligtvis har (110 mm för en WC). Ett installationsprogram, eller Lapins VVS längre fram, kan ansluta sina rör till dem. Tillbehören är **IfcFurniture**, USERDEFINED med sitt föremål (Towel rail, Grab bar, Mirror, Toilet roll holder). Lapin läser tillbaka sina armaturer som inbyggda, redigerbara objekt; Egenskapspanelen visar klassen som ett objekt skrivs som.

Armaturerna räknas in i möbelförteckningarna tillsammans med resten.

## En möbels egenskaper

Markera en möbel för att se:

- **Typ**, dess sort och storlek;
- **Rotation**;
- **Över golvet**, för en möbel upphöjd på ett podium;
- **Längd**, för ett kök.

**Spegelvänd** ger en möbel dess andra sida där den står: schäslongen på andra sidan, kylen i andra änden, hörnsoffans hörn på andra sidan. Dess framsida stannar där den var. **Ändra → Spegla** gör samma sak.

**Rotera 90°** (bredvid Spegelvänd i Egenskaper) vrider de markerade möblerna ett kvarts varv där de står; håll ner <kbd>Shift</kbd> för att vrida dem åt andra hållet. Fältet **Rotation** tar valfri vinkel.

Dra greppet i mitten av en möbel för att flytta den; dra greppet framför den för att vrida dess framsida mot markören.

![En soffas egenskaper](shots/furniture-properties.webp)

## Möbeltyper

**Interiör → Möbeltyper** listar projektets typer per grupp (sittplatser, sängar, förvaring, bord, kök), var och en med hur många möbler som använder den. Välj en sort och **Ny typ**, eller **Duplicera** en typ för att ändra en kopia. En typ innehåller:

Klicka på en grupps rubrik för att fälla ihop den, och igen för att fälla ut den, så att en lång lista bara visar den grupp du letar efter; Lapin kommer ihåg vilka som är hopfällda tills du stänger appen.

- dess **namn**, **bredd**, **djup** och **höjd** (en soffas höjd är dess ryggs, en sängs är dess sänggavels, ett köks är dess bänkskivas);
- dess sorts egna parametrar:
  - soffor och fåtöljer: sittplatser, armstöd, armstödsbredd, sitthöjd, en schäslong till vänster eller höger och dess längd, ben;
  - en hörnsoffa: vilken sida hörnet är på och den sidans längd;
  - en säng: madrassens ovansida, huvudgavel, fotgavel, kuddar, ett vikt täcke;
  - en garderob: luckor, hängda eller skjutdörrar, lådor längst ner, sockel;
  - en byrå: rader och kolumner av lådor;
  - en bokhylla: hyllplan, och luckor längst ner upp till en höjd;
  - en skänk: luckor och lådor;
  - ett bord: rektangulärt, runt eller ovalt, på fyra ben eller en pelarfot;
  - ett skrivbord: en hurts till vänster eller höger;
  - ett kök: bänkskåpsbredd, sockel, bänkskiva, var diskho och spishäll sitter, överskåp, högskåp samt egna enheter (ovan);
- dess **material** per roll: kropp, klädsel, ovansida, fronter, linne, metall, glas samt ett köks sockel och handtag. Skriv in valfritt materialnamn; ett som projektet inte har skapas, och **Hantera → Material** ställer in dess färg och skrafferingar.

Förhandsgranskningen bredvid fälten visar typens plansymbol och dess framsida medan du ändrar den. Varje möbel av en typ följer varje ändring av den.

![Dialogrutan Möbeltyper med en soffa och dess schäslong](shots/furniture-types.webp)

## Mitt möbelbibliotek

En typ du har konfigurerat väl (ett kök, en garderob, ett skrivbord av skivor, en soffa) kan sparas för alla projekt i **Mina möbler**, ditt eget bibliotek på den här datorn.

**Spara i mitt bibliotek…** i **Möbeltyper** sparar den valda typen. Ge den:

- ett **namn**;
- en **kategori**: kök, vardagsrum, sovrum, badrum, kontor, förvaring eller övrigt;
- **taggar**, åtskilda av kommatecken (ek, modern…);
- en **artikelkod** och ett **riktpris**, om du vill ha dem. Båda är dina egna: Lapin levereras utan priser.

Dess miniatyrbild ritas från typens förhandsgranskning. Typen följer med tillsammans med allt den behöver: sin konfiguration och sina material, med deras färger, skrafferingar och bilder.

![Spara i mitt bibliotek: namn, kategori, taggar, artikelkod och pris bredvid miniatyrbilden](shots/furniture-save-library.webp)

**Interiör → Mina möbler…** öppnar [Placera katalog](interface.md#the-place-catalogue) på möblerna (projektets typer, biblioteket, Lapins sorter och varje modell, sökta tillsammans); knappen **Mina möbler…**, eller **Mina möbler…** i Möbeltyper, visar biblioteket som miniatyrbilder. Sök i det efter namn, tagg, artikel eller sort, och filtrera efter kategori och tagg. För varje objekt:

- **Infoga** lägger in typen i det öppna projektet och väljer den för sitt verktyg. Ett material som projektet redan har med det namnet används som det är, och de andra skapas. Om projektet redan har en identisk typ används den och ingen kopia görs. Varje infogning är ett ångra-steg.
- **Placera** infogar den och startar dess verktyg, så nästa klick placerar en möbel. Ett kök ritas längs en vägg.
- **Byt namn**, **Taggar**, **Duplicera** och **Ta bort** ändrar endast biblioteket. Projekt som redan har typen behåller den.
- **Exportera** skriver objektet som en `.lapinlib`-fil. **Exportera alla…** skriver hela biblioteket, och **Importera…** läser tillbaka en. Ett objekt som redan finns i biblioteket oförändrat lämnas som det är. När filen har ett objekt som du redan har men ändrat sedan dess (samma id), eller ett annat objekt med samma namn som ett av dina, frågar importförhandsgranskningen först: **Ersätt** (standard för samma objekt), **Behåll båda** (standard för samma namn: *Stol (2)*) eller **Hoppa över**; se [Importera en biblioteksfil](interface.md#importing-a-library-file-one-preview-the-same-choices).
- **Lägg till i en mall…** lägger typen i en av dina projektmallar, så att varje projekt som startas från den har typen.

![Mina möbler: bibliotekets miniatyrbilder, sökta och filtrerade, var och en redo att infogas eller placeras](shots/furniture-library.webp)

På skrivbordet sparas biblioteket i din Lapin-mapp, en fil per objekt. I webbläsaren sparas det av webbläsaren. För att flytta det mellan de två, eller till en annan dator, exportera det och importera filen. En projektmall sparar möbeltyperna från det projekt den sparas från. **Spara som mall…** kan också lägga till varje typ i Mina möbler (**Lägg till varje typ i Mina möbler**).

I skrivbordsappen har **Mina möbler** också ett block för **Företagsmappar**: `.lapinlib`-filerna i ditt företags mappar, där ett klick lägger till deras objekt i ditt bibliotek genom samma importförhandsgranskning, och **Spara i företagsmapp…** skriver hela biblioteket eller ett objekt till en skrivbar mapp.

![Mina möbler: företagsmappens fil](shots/furniture-firm-folder.webp)

## Förteckningar och IFC

**Möbelförteckning** listar varje typ med dess sort, storlek, hur många möbler som använder den och de rum de står i, med summan. **Möbler per rum** listar varje rum med det som står i det. Båda finns i projektbläddraren under **Förteckningar**, och skrivs ut och exporteras som vilken förteckning som helst. En möbeltyp med en kostnadsartikel prissätts per styck i kalkylen.

I IFC är en möbel en **IfcFurniture**, med den fördefinierade typen för sin sort (SOFA, CHAIR, BED, TABLE, DESK, SHELF, eller USERDEFINED med Wardrobe, Kitchen…). Dess **IfcFurnitureType** kopplas med IfcRelDefinesByType, och dess kroppar bär sina material. Lapin läser tillbaka sina egna möbler som inbyggda, redigerbara objekt. Möbler från andra program kommer in som referenser.
