---
title: MEP-system
order: 57
summary: Rita värme-, vatten-, avlopps-, el-, ventilations-, gas- och oljesystem som scheman på planen, med källor, ändpunkter och dragningarna mellan dem, gasförsörjningen i gatan, och exportera dem som ett IFC-nätverk.
---

Fliken **MEP** ritar byggnadens installationer på det sätt en projektör skissar dem: ett system per installationstyp, dess **källa** (en panna, en vattenmätare, en stam, en elcentral, en fläkt), dess **ändpunkter** (radiatorer, tvättställ, WC, vägguttag, belysning, don) och **dragningarna** mellan dem. Varje nod är ett verkligt IFC-element med sina portar; varje dragning är ett rör-, kanal- eller kabelsegment; kopplingarna håller när du flyttar saker.

![Fliken MEP](shots/ribbon-mep.webp)

## Ett system med ett klick

Fliken MEP samlar sina verktyg i tre grupper: **System** (**Nytt system** ▾ med installationstyperna, **Redigera system**, **System…**, **MEP-plan**, **Öppna portar**, **Etikettera system** och **Förteckningar** ▾), **Dragningar** (**Dragning**, **Placera nod**, redigeringarna av dragningar, **Sluta slingan** och **Gata** ▾) samt **Bärare och solfjädrar** (**Kabelränna**, **Fläktar** ▾, **Lägg i bärare**, **Kanal till utblås**, **Fläkttyper**). En knapp med ▾ öppnar sin lista; varje verktyg behåller sina bokstäver, och **Kommandon…** och **Mina verktyg** hittar det som förut.

Under **Nytt system** väljer du installationstyp (**Värme**, **Vatten**, **Varmvatten**, **Avlopp**, **El**, **Ventilation**) och klickar i planen. Lapin placerar ut hela systemet: källan där du klickade, en första ändpunkt några meter bort och dragningen mellan dem. Systemet öppnas för redigering.

![Ett värmesystem på bottenvåningens plan: pannan, två radiatorer under fönstren och dragningarna mellan dem](shots/mep-plan.webp)

I redigeringsläget tonas allt som inte tillhör systemet ner, och bara systemets noder och dragningar kan väljas. Dra källan och ändpunkten dit de ska: deras dragning följer med. Lägg till ändpunkter med **+ Radiator**, **+ Tvättställ**… i egenskapspanelen, eller med **Noder → Placera nod**, som placerar valfri roll du väljer i kommandoradens fält (värme, VVS, el, luft, rördelar, gas, eldningsolja, brandlarm, brandposter; varje roll behåller sina egna bokstäver, som <kbd>RA</kbd> för en radiator): varje ny ändpunkt ansluter till systemet med en egen dragning, från närmaste lediga port på källan eller från närmaste dragning (ett T-rör). Ett vägguttag eller en armatur slingas vidare från närmaste redan anslutna av samma sort (eller från elcentralen eller en strömställare, beroende på vad som är närmast), aldrig med ett T-rör: en eldosa tar emot flera kablar. **Klar** (eller <kbd>Esc</kbd>) lämnar redigeringsläget och talar om hur många böjar och T-rör systemet bildar samt vad som fortfarande är öppet. **Redigera system** (<kbd>ES</kbd>) öppnar det igen.

## Dragningar

**Dragning** (<kbd>RN</kbd>) ritar en dragning punkt för punkt; tryck på <kbd>Enter</kbd> för att avsluta. En ände som landar på en port som kan ta emot den ansluts till den; en ände som landar på en dragning i samma system grenar av från den. Där två portar på en nod ligger ungefär lika nära (en strömställares *in* och *ut*) tar dragningen nodens första lediga port i rätt riktning: en dragning som lämnar en nod tar en port som ger ut, en dragning som anländer tar en som tar in.

### Flera dragningar på en nod

En rör- eller kanalport tar en dragning: en avgrening blir ett T-rör. En **elport** (en elcentrals, ett vägguttags, en armaturs, en strömställares) tar **flera dragningar**, på samma sätt som en dosa tar emot flera rör genom sina stansningar: dra matningen in i ett uttag och sedan nästa dragning ut från samma uttag till nästa, så slingas uttagen vidare ett efter ett utan T-rör. En elcentrals *ut* tar emot varje grupp som lämnar den. I egenskapspanelen markeras en sådan port med ⧉ och visar hur många dragningar som sitter på den (**ansluten ×3**). En brandlarmsslinga förblir en dragning in och en ut ur varje enhet.

### Rita i höjdled

En dragning ligger i ett av sitt systems plan: golvet, taket eller väggen, vart och ett på den höjd som **System…** anger för det (som standard 0,20 m, 2,40 m och 1,10 m över våningsplanet). Medan du ritar visar rutan bredvid markören längd och vinkel för sträckan och därefter planet och dess höjd (**tak +2400**); på ett våningsplan som inte ligger på projektets nollpunkt visas även höjden över noll (**±0 +5400**). Kommandoradens fält anger vilket plan en ny dragning börjar på (**enligt systemet**, **golv**, **tak**, **vägg** eller en **höjd** du skriver in).

När den första punkten är placerad trycker du på en tangent för att byta plan för den sträcka du håller på att rita:

| Tangent | Sträckan från den senaste punkten |
|---|---|
| <kbd>F</kbd> | på golvet |
| <kbd>C</kbd> | i taket |
| <kbd>W</kbd> | på väggen |
| <kbd>E</kbd> | på en höjd du skriver in, sedan <kbd>Enter</kbd> (<kbd>Esc</kbd> avbryter) |

Dessa bokstäver är verktygets alternativ medan det ritar, precis som ett kommandos alternativ: de startar inte något annat verktyg då (före den första punkten är de de vanliga kortkommandona). Efter en inskriven längd behåller en enhetsbokstav sin betydelse: 2400c är 2400 cm.

När planet ändras efter att några sträckor har ritats stiger eller faller dragningen vid den senaste punkten du placerade: en lodrät sträcka där, med en böj i varje ände. Rutan visar steget (**↑ +2200**). Det är fortfarande en enda dragning, skapad i ett ångra-steg, och planen markerar platsen med symbolen för stig/fall: en ring med en punkt där dragningen går uppåt, ett kryss där den går nedåt. **Rita om vägen** tar samma tangenter för den nya vägen.

![Rita en dragning: efter den andra punkten tar C nästa sträcka till taket; rutan visar planet, dess höjd och stigningen](shots/mep-run-heights.webp)

![Samma dragning i 3D: på golvet, rakt upp vid hörnet, vidare längs taket](shots/mep-run-rise-3d.webp)

En dragnings sträckor hålls rätvinkliga mot planens axlar om inte dess material har förläggningsregler (med MEP Pro: koppar i 45°-steg, PVC som svänger högst 45°). Slå av **Orto** i fältet för att rita i valfri vinkel. En längd eller vinkel som skrivs i rutan används exakt som den skrevs, precis som för väggar.

En dragning ligger i sitt plan (golv, tak, vägg) eller på sin höjd och går upp eller ner till en port i varje ände. Kryssa i **Port till port** i fältet för att i stället rita den **rakt från port till port**: dess ändar går till sina portar som de är och dess höjd löper jämnt från den ena porten till den andra, utan avsteg till planet, så att två dosor i en vägg på samma höjd förbinds med ett vågrätt rör (slå av **Orto** också för ett lutande). En redan ritad dragning ändras på samma sätt med **Rakt från port till port** i sina egenskaper.

### Öppna ändar

**Anslut** kopplar ihop en dragnings ände med en nod eller med en annan dragning; **Koppla från** frigör den. På en nod väljer Anslut dess första lediga port. **Öppna portar** markerar allt som fortfarande är oanslutet.

För att flytta en dragnings ände till en **annan port** på samma nod markerar du dragningen: i egenskapspanelen har varje ände på en nod en lista över nodens portar som den kan gå till (de lediga, och de som tar flera dragningar); välj en så följer dragningen efter, i ett ångra-steg. Skript gör samma sak med `mep.connect` och namnet på porten.

Medan ett system är i redigeringsläge har varje ledig port och varje oansluten dragningsände ett litet rött märke. Redigeringsfältet räknar dem (**2 öppna ändar**); klicka på antalet för att markera dem. Andra systems öppna ändar markeras inte i dina planer, så att ofärdigt arbete på andra håll inte skräpar ner dem; **Markeringar för öppna ändar** (gruppen System) växlar till att visa alla systems märken i MEP-disciplinens planer, och tillbaka. Märkena visas bara på skärmen. Ritningsblad, PDF och exporter visar dem aldrig.

![Ett system i redigeringsläge: dess två öppna ändar markerade, deras antal i fältet](shots/mep-open-ends.webp)

## Omforma en dragning

Markera en dragning: dess handtag sitter längs linjen så som den är ritad, även efter att du flyttat noderna den förbinder.

- **Dra ett handtag** för att flytta det hörnet fritt.
- **Dra mitten på en sträcka** för att skjuta sträckan i sidled; de intilliggande sträckorna sträcks ut, så att en rätvinklig väg förblir rätvinklig. Om du skjuter den första eller sista sträckan lägger Lapin till en krok där, så att änden stannar på sin port.
- **Ctrl-klicka** på ett handtag för att ta bort det, eller på mitten av en sträcka för att lägga till ett; **Lägg till handtag** sätter ett där du klickar.
- **Omväg** (<kbd>DU</kbd>) leder en dragning runt något som står i vägen: klicka på dragningen där omvägen börjar, klicka där den slutar på samma sträcka, flytta åt det håll den ska gå och klicka (eller skriv avståndet). Dragningen går ut, längs med och tillbaka, med fyra nya hörn; den behåller sina kopplingar.
- **Rita om vägen** (<kbd>RP</kbd>) ger en dragning en ny väg: markera den (eller börja på den) och rita vägen punkt för punkt, <kbd>Enter</kbd> för att avsluta. Dragningen behåller sitt system, sin dimension och sina kopplingar, och dess ändar går tillbaka till sina portar.
- **Ändra → Dela element** kapar en dragning i två delar där du klickar: en **koppling** (en rak rördel, IfcPipeFitting CONNECTOR) förenar de två delarna vid snittet, med deras ändar i dess mitt, så att deras längder tillsammans blir dragningens längd. Den andra delen tar över det som dragningens ände satt på, och varje avgrening stannar kvar på den del den ansluter till. En pardragning (tillopp och retur) lämnas med två öppna ändar där. **Ändra → Trimma/Förläng element** drar en dragnings ände till en gräns (änden släpper porten den satt på), och **Förskjut** kopierar en dragning parallellt. En avgrening på den del en trimning klipper bort tillåts inte.
- **Fortsätt väg.** Högerklicka på handtaget i änden på ett räcke, en MEP-dragning, en gång, en väg eller en stödmur → **Fortsätt dragning** (eller skriv **CONTINUE** med den markerad och klicka nära en ände): nästa klick lägger till punkter bortom den änden, med inskrivna längder och vinklar på vanligt sätt, och **A** ritar nästa punkter som bågar som fortsätter tangentiellt från linjen (**L** tillbaka till raka linjer, **U** tar tillbaka den senaste punkten). **Enter** lägger till alla på en gång i ett ångra-steg; **Esc** avbryter dem. Elementet behåller sin identitet: ett räckes stolpar läggs ut längs hela linjen, en dragnings avgreningar stannar kvar där de var längs den (dess ände släpper porten den satt på), en gångs sektioner fortsätter (fortsatt från början börjar den tidigare). Väggar, balkar och andra element av ett enda segment ritas vidare från en ände med sitt eget verktyg, som förut.

![En radiatordragning ledd runt ett hinder med Omväg: ut, längs med och tillbaka](shots/mep-detour.webp)

## Noder

Varje nod har en **roll**: panna, radiator, fördelare, vattenmätare, tvättställ, diskbänk, WC, dusch, badkar, stam, renslucka, elcentral, vägguttag, armatur, strömställare, fläkt, tilluftsdon, frånluftsdon, ventil, stig/fall, propp. Rollen ger den dess IFC-klass, dess portar, dess storlek och dess symbol på planen. En ventil, en mätare eller en strömställare som släpps på en dragning delar den och sätter sig i mitten. En **stig/fall** tar en dragning till en annan höjd eller till våningsplanet ovanför.

![En radiators egenskaper: dess system, roll och effekt, dess portar och deras kopplingar](shots/mep-radiator-properties.webp)

I egenskapspanelen visar en nod sitt system, sin roll och sina portar (öppna eller anslutna, och hur många dragningar där en port tar flera); en dragning visar sina två ändar med vilken port vardera sitter på. Båda hämtar systemets standardvärden om du inte anger ett eget värde på dem: dimension, höjd, det plan de går i (golv, tak, vägg), par eller enkel, material, lutning.

En **armatur** som placeras lyser nu upp 3D-vyerna Medium och Realistisk, 1000 lm vid 3500 K från sin undersida; dess avsnitt **Ljus** ställer in lumen, färgtemperatur, typ (punkt, spotlight, panel) och ljusfördelning, däribland en IES-fil. Se [Ljus och natt](views.md#ljus-och-natten).

### Egna noder: en detalj med sina portar

En nod är inte begränsad till Lapins rollers lådor. Modellera dess kropp i **Deleditor** (ett skåp, en kopplingsdosa, en tillverkares fördelare), och välj sedan i **MEP → Enhetstyper…**, under **Från en detalj**, detaljen och den **roll** den spelar (elcentral, vägguttag, ventil, panna…: rollen ger dess IFC-klass och vad den är i sitt system) samt **Ny nodtyp**. Typen tar detaljen som sin kropp, sin storlek från detaljen och sin rolls portar flyttade till detaljens låda; **Kropp** byter detalj för valfri enhetstyp senare.

Portar kan sitta **var som helst på kroppen**: markera en nod i en 3D-vy, välj **Lägg till port** i dess egenskaper (eller **MEP → Lägg till port**) och klicka på den yta där röret eller kanalen går in; porten pekar utåt från den ytan, tar systemets media och fungerar åt båda hållen. På en nod av en typ hamnar den på **typen**, placerad en gång för alla noder av den typen; på en nod utan typ, enbart på den noden. I **Enhetstyper…** redigerar listan **Portar** varje port (nyckel, media, in, ut eller båda, dess läge i sidled, bakåt och uppåt från underkanten, åt vilket håll den pekar, dess dimension och **⧉**, flera dragningar på den); **Egna portar** börjar typens lista utifrån dess rolls, **Rollens** går tillbaka till dem. En port som tas bort släpper de dragningar som sitter på den (deras ändar förblir öppna); allt är ett enda ångra-steg. En nod som får en egen storlek (**Bredd**, **Djup**, **Höjd**) tar med sig sina portar i kroppen: en port på en yta stannar kvar på den ytan proportionellt (en elcentral som görs högre behåller sin toppport på ovansidan), en port utanför kroppen behåller sitt avstånd till den, och dragningarna på dem följer med.

Dina nodtyper är ditt **bibliotek**: **Hantera → Projektinställningar… → Typpaket…** exporterar de valda typerna till en `.lapintypes`-fil, inklusive deras detaljer och portar, och tar in dem i vilket annat projekt som helst.

### Egna data på en nod

En nod bär dina egna data för laster, materialförteckningar eller ett insticksprograms beräkning: i dess egenskapspanel, **Parametrar** → lägg till en parameter (ett namn, dess typ: tal, längd, text, ja/nej, val) och skriv in vilket **property set** den ska ligga i, såsom `Acme_Electrical` med *Märkström* och *Grupper*. En egen uppsättning börjar aldrig med `Pset_` (IFC reserverar det prefixet för sina standarduppsättningar); utan uppsättning hamnar den i `Lapin_Parameters`. På en **enhetstyp** (markera en enhet, sedan dess typs parametrar) gäller en parameter för typen för varje enhet av den, eller, med **Instansstandardvärde** ikryssad, det värde som varje enhet som placeras med typen börjar med och sedan behåller som sitt eget (ett uttags effekt, ändrat på ett enda uttag). En formel räknar ut den från nodens övriga värden.

IFC-exporten skriver varje uppsättning med sitt namn på elementet (typens på IfcOutletType…), och det nätverk som skript, MCP-klienter och insticksprogram läser (`mep.network`) ger varje nod dess `properties` per uppsättning och dess `typeId`, så att ett insticksprogram kan summera en grupps laster eller räkna artiklarna utan att öppna filen.

### IFC-klassen och property sets

Varje nod, apparatdosa, elcentral, dragning, kabelränna och detalj använd som nod skrivs till IFC som sin rolls klass (en dosa som IfcJunctionBox, en kabeldragning som IfcCableSegment). För att skriva den som en annan, markera den och öppna **Data / Info** → **IFC**: **IFC-klass** erbjuder de av IFC4:s distributionselement som passar för den (för en nod: IfcOutlet, IfcSwitchingDevice, IfcElectricDistributionBoard, IfcProtectiveDevice, IfcLightFixture, IfcSensor, rördelar…; för en dragning eller bärare: IfcCableSegment, IfcCableCarrierSegment, IfcPipeSegment, IfcDuctSegment), **Fördefinierad typ** klassens egna (POWEROUTLET, CONDUITSEGMENT…), och *USERDEFINED* frågar efter den **Objekttyp** som namnger den. Elementet förblir vad det är i Lapin: dess roll, portar, system, kropp och GlobalId ändras inte, bara filen anger den klass du valde; **Tillbaka till egen klass** ångrar det. En enhet av en typ tar sin typs klass: ändra den i typens parametrar (eller på typen markerad i projektbläddraren), så följer varje enhet av typen efter; dess fördefinierade typ kan fortfarande vara dess egen. **Parametrar** erbjuder sedan standardegenskaperna för den valda klassen (*Lägg till en standardegenskap…*: Pset_OutletTypeCommon:s NumberOfSockets, Pset_SwitchingDeviceTypeCommon:s NumberOfGangs…), bara med de namn IFC ger dem; ett standardvärde som den nya klassen inte tar emot tas bort när klassen ändras (Ångra tar tillbaka det). Pennan bredvid en parameter byter namn på den, pennan bredvid en uppsättning byter namn på uppsättningen eller flyttar dess parametrar till en annan (till en standarduppsättning bara när varje parameter är en av dess egenskaper), och fältet **Uppsättning** för en ny parameter skapar en egen uppsättning. IFC-exporten skriver klassen, fördefinierad typ, objekttyp och uppsättningar på elementet och på dess typ (en IfcOutletType för ett uttags typ), och en fil som läses tillbaka in i Lapin behåller dem. Varje standardvärde skrivs med den datatyp IFC4 ger sin egenskap: antal uttag som ett heltal, effekt i watt, ja eller nej som ett booleskt värde, och **Status** eller monteringstyp som ett av IFC:s listade värden (*NEW*, *EXISTING*…; ett eget ord som IFC inte listar skrivs som *OTHER*, med ditt ord bredvid). Den klass du valt är också den som 3D-exporterna (glTF, GLB, OBJ, COLLADA, USD, Fragments, BOS) och **Lager efter IFC-klass** använder, och den klass som en DXF-lagermappning läser.

![IFC-gruppen i Data / Info för en apparatdosas typ: skriven som en IfcOutlet, POWEROUTLET](shots/mep-ifc-class.webp)

![Typens Parametrar: Pset_OutletTypeCommon, en standarduppsättning för den valda klassen, med ett värde](shots/mep-ifc-params.webp)

## Belysning, strömställare och uttag

En armatur, en strömställare, ett uttag, ett don, en sprinkler eller en detektor kan sitta **på en värd**: en väggs sida, ett undertak eller ett bjälklag. **MEP → Enheter → Enhet** (DV) placerar en med ett klick: i dess fält väljer du vad den placerar, dess **Värd** (Auto placerar en armatur, ett don eller en detektor under undertaket ovanför klicket, och varje annan enhet på den väggsida som ligger närmast klicket, inom 0,6 m), dess **Höjd**, samt **Infälld dosa** för en dosa utskuren i väggen bakom den. Utan värd står den fritt.

![En strömställare vid dörren och uttag på väggarnas sidor, två armaturer under vardagsrummets undertak, med tändtråd ritad till dem](shots/mep-devices-plan.webp)

En enhet på en vägg behåller sin baksida mot väggytan och sin framsida mot rummet, på sin **monteringshöjd**: till dess centrum över färdigt golv i det rum den befinner sig i (uttag 0,30 m, strömställare 1,10 m som standard; **Höjd från** kan ange våningsplanets nivå, **Höjd till** dess underkant). Under ett undertak hänger den mot undertakets undersida, eller så långt under det som monteringshöjden anger (en pendelarmatur). Den följer sin värd: flytta eller vrid väggen så följer den med, gör väggen tjockare så stannar den på dess yta, dela väggen så stannar den på sin del, trimma väggen så stannar den där den är. Flytta själva enheten så glider den längs sin vägg; flytta den upp eller ner så ändras dess monteringshöjd. Ta bort värden så stannar enheten kvar där den var, utan värd.

På planen vidrör en väggenhets symbol väggytan och öppnar sig in mot rummet, lika stor på papper i varje skala. En speglad takplan visar armaturerna och donen under undertaket samt de strömställare som styr dem, men inte vägguttagen.

**Väggdon och galler.** Ett tilluftsdon eller ett frånluftsgaller **monteras på** undertaket (nedåtriktat, anslutningen upptill), en **vägg** (upprätt riktat mot rummet, anslutningen baktill) eller ett **golv** (uppåtriktat, anslutningen under). Placera ett med verktyget Enhet och **Värd: Vägg** (eller klicka på en väggs yta i 3D), eller ändra **Monterad på** i Egenskaper: det flyttar till närmaste väggyta, med ovankanten 150 mm under undertaket om du inte anger en höjd, och följer väggen som ett uttag. På en vägg går **Bredd** längs väggytan, **Höjd** uppåt längs den och **Djup** in i väggen (ett 600 × 150 takdon som vänds till väggen förblir 600 × 150). Planen ritar det mot väggytan med en pil i luftens riktning (ut ur ett tilluftsdon, in i ett frånluftsgaller); en egen uppsättning installationssymboler kan ge väggdonen sina egna symboler (**Väggmonterat tilluftsdon**, **Väggmonterat frånluftsgaller**). I IFC är ett tilluftsdon på en vägg en IfcAirTerminal REGISTER, ett frånluftsgaller en GRILLE och ett takdon en DIFFUSER.

**Styr armaturer** (SWL) ritar en **tändtråd**: klicka på en strömställare och sedan på de armaturer den styr (Esc avslutar). Planen ritar en streckad båge från strömställaren till närmaste armatur, och sedan från armatur till armatur, med tändgruppens bokstav vid varje (2,5 mm på papper, 2 mm uppåt och åt höger; markera strömställaren och ställ in **Bokstavens storlek** och **Bokstavens förskjutning** i Egenskaper: ett tomt fält är det standardvärdet, visat i grått, och pilen bredvid återställer bokstaven); flytta en armatur så följer bågen med. I Egenskaper visar en enhet vad den är **monterad på** (Vänd sida, Lossa från värd, eller Välj värd när den saknar en) och en strömställare sin tändtråd (Koppla loss tändning).

**Enhetstyper.** Det som verktyget Enhet placerar ut är en typ: Lapins vägguttag, dubbeluttag, enpolig, tvåpolig, växel- och korsströmställare, tryckknapp, dimmer, downlight, LED-spotlight, pendelarmatur, linjär armatur, skenarmatur, LED-takpanel, väggarmatur, nödutgångsarmatur och utomhusstrålkastare (vägledande), eller en av projektets egna. **Enhetstyper…** listar projektets typer: en ny från en sort, en dubblett, och för varje dess montering (vägg, tak, golv), storlek, monteringshöjd och vad den mäts från, infälld dosa, vippor, effekt samt en egen **symbol** (rita den, **Spara som symbol**, välj den här) som ritar typen på planer i stället för installationssymbolerna. En enhets eget värde går före typens; ändra typen så flyttar varje enhet av den. Varje sort har sin kropp i 3D (en ram med sina brunnar eller vippor, en downlights kant, en pendelarmaturs sladd och skärm) och sin symbol på planer.

![Dialogrutan Enhetstyper: ett dubbeluttags montering, storlek, höjd, infällda dosa och vippor](shots/mep-device-types.webp)

**Enhet på en yta** placerar genom att klicka på en väggs yta, ett undertak eller ett bjälklag i 3D-vyn: enheten hamnar på det du klickade på, med höjden där du klickade (på 5 mm när). I 3D har en markerad enhet ett **höjdhandtag**: dra det upp eller ner för att ändra dess monteringshöjd. **Märk enheter** sätter etikett på varje enhet på planen med dess höjd, alla utom de som ligger platt mot ett undertak eller golv ("h=1.10 FFL", etikettypen *MEP-enhetshöjd*, fri att ändra; `{mepMountLevel}` skriver den över ±0.00). **Trappomkopplare**: välj en strömställare och sedan en andra; båda styr tändtrådens armaturer och en båge förenar dem.

**Placering** innehåller **Enheter längs en vägg** (välj en vägg på den sida de ska sitta: ett antal fördelat jämnt, eller @ och ett c/c-avstånd), **Armaturer i ett rum** (klicka i ett rum: rader × kolumner under dess undertak) och **Enheter över snittet** (varje klick: ritade hela, streckade eller dolda på den här planen). Synlighet / Grafik har MEP-underkategorier, **Belysning**, **Kraft**, **Styrning** och **Brytarkretsar**, så att en kraftplan kan dölja armaturerna och en belysningsplan vägguttagen.

**Förteckningar → Armaturer, strömställare och uttag** listar varje enhet med dess rum, vad den är monterad på, dess höjd ("1.10 FFL") och dess tändgrupp. I IFC behåller en enhet sin klass (IfcOutlet, IfcSwitchingDevice, IfcLightFixture…), anger vad den är monterad på med en IfcRelConnectsElements med namnet "Mounted on", och varje tändtråd är en IfcDistributionCircuit av typen LIGHTING som grupperar strömställaren och dess armaturer; en Lapin-fil som läses tillbaka har sina enheter fästa på sina värdar igen.

### Apparatdosor först, apparater efteråt

En elektrikers ritning för byggaren visar det som byggs in i väggarna: **apparatdosorna** (infällda dosor, väggdosor, monteringsramar) och rören mellan dem. Det som sitter i varje dosa är en andra ritning eller en lista. Lapin arbetar på samma sätt:

1. Placera ut dosorna med **Enheter → Apparatdosa** (MB): det startar **Enhet** inställd på en dosa (projektets dostyp om en sådan finns, annars Lapins 3-modulers infällda dosa), vilket du kan ändra i fältet. **Enhet** (DV) placerar fortfarande också en sådan, genom att välja **Apparatdosa** eller en av Lapins infällda dosor (rund, 3, 4 eller 7 moduler; vägledande). På en vägg sänks en dosa in i den, med framsidan i liv med väggytan och sitt urtag så djupt som den är.
2. Förbind dosorna med rör: **Dragning** med **Port till port** ger ett vågrätt rör mellan två dosor på deras höjd. En dosas **topp**- och **botten**portar tar vardera valfritt antal rör.
3. Markera en dosa: Egenskaper visar dess **Moduler** (använda / tillgängliga) och dess **Utrustning**. **Lägg till apparat…** sätter in ett uttag, en strömställare, en dimmer eller en armatur (en typ i projektet, en av Lapins, eller en enkel) i den. Varje enhet tar sin plats längs dosan, vrids och flyttas med den, och försvinner när dosan tas bort; **Ta ut ur dosan** (krysset) låter den stå för sig själv igen. En dosa som får fler moduler än den har säger **över**.
![En apparatdosa markerad: dess använda moduler och uttaget och strömställaren monterade i den](shots/mep-frame-properties.webp)

4. **Placering → Apparatplan** skapar en plan för våningsplanet som ritar varje dosas apparater på rad framför den; de planer du redan hade visar fortfarande bara dosorna och rören. **Dosor eller apparater** växlar planen framför dig mellan de två. **Förteckningar → Ramar och deras apparater** listar varje dosa med dess rum, höjd och moduler, och enheterna i den.

![Ett apparatplan: dosorna på framväggen med röret mellan dem, uttaget och strömställaren ritade framför den första dosan](shots/mep-equipment-plan.webp)

Att placera en enhet fristående fungerar som förut; en sådan enhet ritas på varje plan och kan monteras i en dosa senare (`mep.fitDevice` med dess id flyttar dess dragningar till dosan). I IFC är en dosa en IfcJunctionBox (POWER) och dess enheter är dess delar (IfcRelAggregates).

### Elberäkning: laster, strömmar och spänningsfall

Lapin beräknar varje elektrisk grupp ur modellen varje gång du tittar, aldrig lagrat: ändra en dragning, en last eller ett värde så följer siffrorna med.

- En **central** är en elcentral (eller en egen nod med den rollen). Varje dragning som lämnar den startar en **grupp**: allt som nås från den dragningen via dragningar, avgreningar, apparatdosor och strömställare, fram till en annan central (en undercentral räknas som en enda last, dess eget effektbehov).
- En enhets **last** är dess Effekt (Duty), annars dess typs effekt, annars dess rolls; en dosas last är dess enheters.
- Markera gruppens första dragning (dess *stigare/matning*) för att se gruppen i Egenskaper: ansluten effekt, effektbehov (× dess **sammanlagringsfaktor**), ström, dess **spänningsfall** vid den mest avlägsna lasten samt kontrollen mot dess **gräns** (visas i rött vid överskridande). Där anger du dess **namn**, **användning** (belysning, kraft, övrigt; Auto: belysning när varje last är en armatur), enfas eller trefas, **cos φ**, sammanlagringsfaktor, **area (tvärsnitt)** och ledare (koppar, aluminium), samt dess egen gräns. Varje annan dragning visar sin ström, längd och sitt fall, och kan ha egen ledararea. En central visar sina grupper och sitt effektbehov med sin **sammanlagring** (sin egen, annars efter antalet grupper). En dosa eller en enhet visar sin last, sin grupp och spänningsfallet där den sitter. Att ange en grupps data på dess första dragning gör den till en egen grupp (nedan), med oförändrade siffror.
- **Linor**: varje grupp och varje dragning kontrollerar sin ström mot vad dess ledararea tål (systemets kabeltabell, koppar eller aluminium; en area mellan två rader använder raden under) och anger den minsta area som klarar den: *10 A ≤ 20 A · 1,5 mm² räcker*, eller i rött *30,4 A > 20 A · 6 mm² krävs*. En central har en **Märkström** (dess huvudbrytare eller inkommande apparat): en behovsström över den visar **överbelastad**. Förslaget tittar bara på strömmen; spänningsfallet kontrolleras för sig.
- **Förläggning och skydd**: det en kabel tål i sitt förläggningssätt, **Iz**, är tabellens ström × **förläggningssättets** faktor × **grupperings**-faktorn (de grupper som ligger samlade med den) × omgivningsfaktorn √((θmax − θa) / (θmax − θref)). Ställ in dem på gruppens matning (**Förläggningssätt**: sättet, antal grupperade kretsar, omgivningstemperatur), eller på valfri dragning som lagts annorlunda; lämnas de tomma behåller systemets första sätt, en krets och dess omgivningstemperatur tabellens ström som den är. Under **Enhet** anger du gruppens skydd: en **dvärgbrytare (MCB)**, en **personskyddsautomat (RCBO)** eller en **säkring**, dess märkström **In** (platshållaren är den minsta av systemets märkströmmar som klarar strömmen), dess utlösningskurva eller klass (B, C, D, K, Z, gG, aM), dess brytförmåga (kA) och märkutlösningsström (mA). **Skydd** kontrollerar sedan *Ib ≤ In ≤ Iz* mot gruppens svagaste kabel och *I2 ≤ 1,45 Iz* (I2 = 1,45 In för dvärgbrytare, 1,6 In för säkring), samt brytförmågan mot centralens **Felström** (kA, den förväntade kortslutningsström du anger på centralen); med ett skydd klarar den föreslagna arean även In. I IFC är skyddsapparaten en IfcProtectiveDevice i sin central (`Lapin_ProtectiveDevice`).
- Formlerna: I = P / (U₀ cos φ), trefas P / (√3 U cos φ); ΔU = b (ρ₁ L / S cos φ + λ L sin φ) I med b = 2 enfas och 1 trefas (IEC 60364-5-52, bilaga G), L varje dragnings längd som den är byggd. Varje del av en dragning bär strömmen för det som ligger bortom den.
- **MEP → Elberäkning…** innehåller systemets värden: U₀ 230 V, U 400 V, cos φ 0,9, ρ₁ 0,0225 (koppar) och 0,036 (aluminium) Ω mm²/m, λ 0,08 mΩ/m, gränser 3 % belysning och 5 % övrigt, sammanlagringsfaktorer (belysning 1, kraft 0,5, övrigt 1), standardareor, centralens sammanlagringstabell (1:1, 2:0,9, 4:0,8, 6:0,7, 10:0,6) och kabelströmmarna (skrivna area:ström; Lapins är en egen försiktig stege, koppar 1,5:16, 2,5:20, 4:25, 6:32, 10:50…, inte standardens tabell: skriv in din anläggnings värden från normen för aktuellt förläggningssätt, gruppering och temperatur); **förläggningssätten** (namn:faktor, det första är standard: klamrad 1, i rör 0,85, isolerad vägg 0,7, stege eller fri luft 1, förlagd i markrör 0,85), **grupperingsfaktorerna** (1:1, 2:0,75, 3:0,65, 4:0,6, 6:0,5, 9:0,45, 12:0,4), omgivning 30 °C mot tabellernas 30 °C och ledarens 70 °C, skyddsapparaternas märkströmmar (6, 10, 13, 16, 20, 25, 32, 40, 50, 63, 80, 100, 125 A) samt I2 / In (1,45 dvärgbrytare, 1,6 säkringar, högst 1,45 Iz). Lapins metoder och grupperingsfaktorer är försiktiga runda egna värden, inte standardens tabeller. Lapins värden är markerade **vägledande**: det är du som kontrollerar och ändrar normer och faktorer för projektet.
- **Förteckningar → Elgrupper** listar varje grupp under sin central med dess laster, effektbehov, ström, area, strömkapacitet, föreslagen area, längd, ΔU och kontrollen (ΔU, kabel eller båda överskridna), och varje centrals summor med dess märkström; därefter förläggningssättet, korrigeringsfaktorn, Iz, skyddsapparaten, föreslaget In och kontrollen *Ib ≤ In ≤ Iz*. I IFC är varje grupp en IfcDistributionCircuit, och resultaten följer med som Lapins egna property sets (`Lapin_ElectricalCircuit`, `Lapin_ElectricalRun`, `Lapin_ElectricalBoard`, `Lapin_ElectricalFrame`).

![En dragning markerad: de två grupper den bär, var och en med sin ström där och sitt spänningsfall, och hur dragningen är förlagd](shots/mep-circuit-properties.webp)

#### Egna grupper: flera på en dragning

En **grupp** kan vara en egen post, skild från dragningarna: en IfcDistributionCircuit med sitt namn, det **elsystem** den tillhör (ett system som *Kök* rymmer flera grupper: kökets belysning, ugnens ledning), den **central** den utgår från samt egna data (användning, faser, **märkspänning**, cos φ, sammanlagringsfaktor, kabel, spänningsfallsgräns, förläggning, skyddsapparat). En **dragning bär flera grupper**, var som helst, inte bara där den lämnar en central; en **enhet** (eller en apparatdosa, vars enheter då övertar den) tilldelas en grupp.

- **MEP → Grupper…** listar grupperna per system: **Ny grupp** (C1, C2… eller ett namn du skriver in, i det aktuella elsystemet), byt namn på en på plats, flytta den till ett annat elsystem, **Markera** den eller ta bort den (dess dragningar och enheter släpper den).
- Markera en dragning: **Grupper** listar varje grupp den bär, var och en med den ström den bär där och dess ΔU; **Lägg till en grupp…** lägger till ytterligare en på dragningen (eller **Ny grupp**), krysset tar bort en. En dragning som lämnar en central och inte bär någon av dina grupper startar fortfarande en grupp beräknad från den, som förut; **Gör till grupp** omvandlar den till en post med dess data och GlobalId bevarade.
- Markera en enhet eller en dosa: **Tilldelad grupp** väljer dess grupp. En enhet utan tilldelning räknas till den grupp vars dragningar ensamma når den.
- Markera en grupp (via dess namn i en dragnings lista eller **Markera** i Grupper…): dess **last** är dess enheters summerade, dess **längd** är längderna av de dragningar som bär den summerade, dess ström och spänningsfall längs **dess egna dragningar** från dess central; en enhet som tilldelats den men som dess dragningar inte når räknas in i lasten och anges (*inte på dess dragningar*). Dess data anges där, vart och ett framför systemets värden; dess märkspänning är, om den lämnas tom, systemets (U₀, eller U trefas).
- En dragning som bär flera grupper samförlägger dem: kabelns grupperingsfaktor blir minst antalet grupper på den. Dess egen area gäller bara så länge den bär en enda grupp.
- **Förteckningar → Elgrupper** ger även varje grupps system, antal dragningar och spänning. I IFC är varje grupp en IfcDistributionCircuit under sitt eget GlobalId, med sina dragningar, enheter och sin skyddsapparat som medlemmar, **aggregerad av sitt system**, med `Lapin_ElectricalCircuit` på den; en dragning med flera grupper skriver en `Lapin_ElectricalRun` som namnger dem. Kablar som konverterats från en IFC-fil (**Konvertera till MEP-dragningar**) tar med sig de grupper filen tilldelar dem, med deras GlobalId:n.
- Ett projekt sparat med ett äldre bygge öppnas med varje grupp vars data var angivna på dess första dragning omvandlad till en egen grupp, med samma siffror och GlobalId:n.

![En grupp markerad: dess last, längd, ström och spänningsfall längs sina egna dragningar, sitt system, sin central och sina data](shots/mep-circuit-record.webp)

### Vattenförsörjning och avlopp: flöden, dimensioner, tryck och lutning

Lapin beräknar varje kallvatten-, varmvatten- och avloppssystem ur modellen varje gång du tittar, aldrig lagrat. **MEP → VVS-beräkning…** innehåller systemets värden; Lapins är egna och markerade **vägledande**: normer och faktorer är dina.

- **Vatten**: matningen är systemets källa, annars en nod som ger ut vatten (en varmvattenberedare i varmvatten), annars en mätare vars inlopp är fritt, annars en dragning som börjar på ingenting. En armaturs **belastningsenheter** (LU) är dess egna, annars dess flöde delat med en enhets 0,1 L/s (ett tvättställ 1, en diskbänk eller dusch 2, ett badkar 3, en WC 1). Varje del av en dragning bär **dimensionerande flöde** för armaturerna bortom den, avläst ur systemets kurva för ΣLU (Lapins: summan av deras flöden upp till 4 enheter, sedan 0,2 √ΣLU: 1:0,1, 4:0,4, 10:0,63, 100:2 L/s…), aldrig över deras summerade flöden och aldrig under den största. En varmvattenberedare tar från kallvattnet det dess varmvattenarmaturer tar.
- Markera en vattendragning: dess LU, flöde, dimension, **hastighet** mot gränsen (2 m/s kallvatten, 1,5 m/s varmvatten), friktionsfallet R (Darcy–Weisbach, Colebrook–White, plaströr 0,007 mm) och dess tryckförluster (friktion plus engångsmotstånd: ζ 0,5 per hörn, 1,5 per avgrening), samt den minsta dimensionen ur systemets lista inom hastighetsgränsen. En tappventil visar det tryck den behöver vid matningen: förlusterna längs vägen + ρ g Δz + dess lägsta tryck (100 kPa); den som kräver mest är den kritiska tapppunkten (★). Ange **tillgängligt tryck vid matningen** på systemet så kontrolleras det.
- **Avlopp**: en tappventils **avloppsenheter** (DU, L/s) är dess egna, annars efter dess avloppsanslutnings dimension (40 mm 0,5, 50 mm 0,8, 75 mm 1,5, 110 mm 2,5). En avloppsledning bär Q = K √ΣDU av det som rinner genom den (K 0,5), aldrig under dess största tappventils. Dess **kapacitet** vid dess lutning, halvfylld, beräknas enligt Manning (n 0,010); dess lutning kontrolleras mot minsta lutning för dimensionen (75 mm 2 %, 110 mm 1 %, större 0,5 %), en ledning mindre än ett avlopp den tar emot flaggas, och den minsta dimension som bär flödet föreslås. En **stam** visar sitt flöde mot sin kapacitet (Lapins tabell: 75 mm 1,2, 110 mm 3, 125 mm 4,5, 160 mm 7,5, 200 mm 12 L/s) och sin luftningsdimension (stammens).
- En armaturs egna LU, DU och minsta tryck ställs in i dess Egenskaper (**Armaturenheter**).
- **Förteckningar → Vattenförsörjning** och **Förteckningar → Avlopp och stammar** listar varje dragning med dess enheter, flöde, dimension och kontroll; IFC bär Lapins egna uppsättningar (`Lapin_WaterRun`, `Lapin_WaterFixture`, `Lapin_DrainageRun`, `Lapin_DrainageStack`).

![En vattendragning markerad: dess belastningsenheter, flöde, hastighet, friktion och den dimension som räcker](shots/mep-plumbing-properties.webp)

![VVS-beräkning…: vattensystemets värden, Lapins markerade vägledande](shots/mep-plumbing-settings.webp)

### Ventilation: rumsluft, kanaler och fläkten

Lapin beräknar rummens luftflöden och varje tillufts- och frånluftssystem ur modellen varje gång du tittar, aldrig lagrat. **MEP → Ventilationsberäkning…** innehåller det aktuella luftsystemets kanalvärden och projektets tabell över vad varje rumsanvändning behöver; Lapins värden är egna, försiktiga och markerade **vägledande**: normerna är dina.

- **Rum**: ett rum tar raden i tabellen för sin funktion, annars sitt namn, annars *All annan användning*. Det behöver som tilluft det största av antal personer × tilluft per person, golvarea × tilluft per m² och volym × luftomsättningen, och som frånluft det största av användningens frånluft och dess volym × frånluftomsättningen (Lapins: vardagsrum och matsalar 7 L/s per person vid 10 m² vardera, sovrum 7 L/s per person vid 6 m² vardera, kontor 10 L/s per person vid 10 m² vardera, minst 0,5 omsättningar; ett köks frånluft 30 L/s eller 6 omsättningar, ett badrums 15 L/s eller 8, en WC:s 7 L/s eller 6). Lägg till en egen användning (ett klassrum) och ge valfri rad egna värden. Det dess don och frånluftsfläktar ger ställs mot behovet; rummen i en **avdelning** (en lägenhet) kontrolleras för balans mellan tilluft och frånluft (inom 10 %).
- Markera ett rum: dess användning, personer och volym, den tilluft och frånluft det behöver och får, samt dess avdelnings balans. Dess egna personer, tilluft och frånluft ställs in där (**Rummets egna värden**).
- **Kanaler**: donens flöden summeras längs kanalerna från fläkten (annars från den fria kanalände som når flest don). Markera en kanal: dess flöde, dimension, **hastighet** mot gränsen (3 m/s i avstick, 5 m/s i huvudkanal som matar flera don), friktionsfallet R (Darcy–Weisbach, Colebrook–White på hydraulisk diameter, galvaniserad plåt 0,15 mm) mot **friktionsgränsen** (1 Pa/m; 0 dimensionerar enbart efter hastighet), dess tryckförluster (friktion plus engångsmotstånd: ζ 0,3 per hörn, 0,7 per avgrening) och den minsta dimensionen ur listan inom båda (en rektangulär kanal behåller sin höjd och bredden väljs). Ett don visar det tryck det behöver vid fläkten (förlusterna dit plus dess egna 30 Pa); det som kräver mest är det kritiska donet (★).
- **Fläkten** visar sin arbetspunkt: systemets flöde mot sitt eget, det kritiska donets tryck med 10 % reserv, och effekten den drar (Q Δp / η, η 0,5). En fläkt placerad i ett frånluftssystem suger frånluften.
- **Förteckningar → Kanaler** och **Förteckningar → Rums luftflöden** listar varje kanal och rum med sina kontroller och varje avdelnings balans; IFC bär Lapins egna uppsättningar (`Lapin_DuctRun`, `Lapin_AirTerminal`, `Lapin_Fan`, `Lapin_SpaceVentilation`).

![En tilluftskanal markerad: dess flöde, dimension, hastighet, friktion och den dimension som räcker](shots/mep-ventilation-properties.webp)

![Ett rum markerat: dess användning och personer, tilluft och frånluft det behöver och får, samt lägenhetens balans](shots/mep-ventilation-room.webp)

![Ventilationsberäkning…: kanalvärdena och rumstabellen, Lapins markerade vägledande](shots/mep-ventilation-settings.webp)

### Värme: rums värmeförlust, värmegivare, rör och pumpen

Lapin beräknar varje rums värmeförlust och varje värmesystem ur modellen varje gång du tittar, aldrig lagrat. **MEP → Värmeberäkning…** innehåller det aktuella värmesystemets värden, projektets värmevärden och varje rumsanvändnings dimensionerande temperatur; Lapins är egna, försiktiga och markerade **vägledande**: normerna är dina.

- **Ett rums värmeförlust** (i andan av EN 12831): genom varje del av klimatskalet, U × A × (θi − temperaturen på andra sidan), där delarna är energimodellens (samma som **Arkiv → Exportera → Energimodell…**: väggar utifrån vad som finns på andra sidan, bjälklag, tak, fönster och dörrar, med U från deras skikt eller fönstrets eget); ett lutande tak med sin lutande area (taktäckningens lutning över rummet, inte rummets planarea), markens del med **markfaktorn** (0,5), det som vetter mot utomhus eller mark med 0,1 W/m²K extra för köldbryggor, och inget räknas mot ett varmare rum. Luften: 0,34 × (n × V + dess tilluftsflöde från don, minus vad **värmeåtervinning** ger tillbaka) × (θi − θe), n 0,5 luftomsättningar. Rum håller 20 °C (ett badrum 24, kommunikation 18, förråd 15, garage 5; en balkong värms inte), utomhus −15 °C. En del vars skikt saknar λ namnges och räknas inte (**U saknas**).
- Markera ett rum: dess temperatur, transmissions- plus ventilationsförlust och effekten från radiatorerna i det. Dess egen temperatur och luftomsättning ställs in där (**Rummets egen värme**).
- **En värmegivare** ger sin märkeffekt (sin Duty, annars radiatorns 1200 W vid 75/65/20 °C) multiplicerad med (ΔTlm / ΔTlm,rated)^1,3 vid systemets 70/55 °C i sitt rum. Dess flöde bär dess andel av rummets behov (annars dess egen effekt) vid ΔT 15 K.
- **Rör**: flödena summeras från pannan; markera ett rör: dess värme, flöde, dimension, hastighet mot 0,7 m/s, R mot 200 Pa/m (Colebrook–White, både tillopp och retur), dess tryckförluster och den minsta dimensionen inom båda. En värmegivare behöver sin krets tryckförluster plus 10 kPa för sig själv och sin ventil; den som kräver mest är den kritiska värmegivaren (★), och **pumpen** tar dess krets med 10 % reserv. Varje annan värmegivares ventil tar upp det tryck som blir över: dess tryckfall och det **Kv**-värde den ska förinställas på.
- Pannan visar den värme den avger mot sin effekt, flödet och pumpens tryckhöjd.
- **Förteckningar → Rums värmeförlust**, **Värmerör** och **Värmeelement och ventiler** listar rummen, rören och värmegivarna med sina kontroller; IFC bär Lapins egna uppsättningar (`Lapin_SpaceHeatLoss`, `Lapin_HeatingRun`, `Lapin_SpaceHeater`, `Lapin_HeatSource`).

![Ett värmerör markerat: dess värme, flöde, hastighet, friktion och den dimension som räcker](shots/mep-heating-properties.webp)

![Ett rum markerat: dess temperatur, transmissions- och ventilationsförluster mot sin radiator](shots/mep-heating-room.webp)

![Värmeberäkning…: systemets värden, projektets och rummens temperaturer, Lapins markerade vägledande](shots/mep-heating-settings.webp)

## System

**System…** listar projektets system och standardinställningarna för det aktuella: dimension, plan och höjder för varje plan, lutning (avlopp), om dragningar ritas parvis (värme: tillopp och retur) och med vilket avstånd, material och isolering. Ändra en standardinställning så följer varje nod och dragning utan eget värde med.

**Isolering.** En dragning omsluts av sitt systems isolering, eller sin egen: en markerad dragnings **Isolering** i egenskapspanelen anger tjockleken runt vart och ett av dess rör eller kanaler (0: ingen; tom igen: systemets). Isoleringen är en egen kropp runt röret, ihålig, som följer dess böjar, och runt en rektangulär kanal en låda utökad åt alla håll: 3D-vyn, sektioner och kollisionskontrollen ser dragningens verkliga yttermått, snittordningen skär öppningen runt den, och IFC-exporten skriver den som en **IfcCovering** (WRAPPING). Dragningens mängder ger dess **InsulationThickness** och **InsulationLength**. Ett oljerör får ingen isolering (det går i skyddsrör), och en dragning utan system får ingen.

Varje system har också sin **plangrafik**: färg och linjetyp för sin linje (**Tilledning** och **Returledning** för ett parsystem), samt den linjetyp dess dragningar tar **ovanför snittet**, i taket. Varje installationstyp börjar med de gängse, valda så att en plan fortfarande går att läsa vid utskrift i svartvitt:

| Installationstyp | Färg | Linje | Ovanför snittet |
|---|---|---|---|
| Värme tillopp / retur | röd / blå | heldragen / streckad | streckad ovanför / punktstreckpunkt |
| Kallvatten | grön | centrumlinje | prickad |
| Varmvatten | magenta | streck-punkt | prickad |
| Avlopp | brun, tjockare | heldragen | streckad ovanför |
| Gas | gul | streck-punkt-punkt | prickad |
| Eldningsolja | brun | streck-punkt-punkt | prickad |
| El | orange | kortstreckad | prickad |
| Tilluft / frånluft | blå / grön, tjockare | heldragen / streckad | streckad ovanför / punktstreckpunkt |
| Brandlarm | röd | streck-punkt | prickad |
| Brandposter | mörkröd, tjockare | centrumlinje | prickad |

**Mediets färger** återställer dem. En vys **Synlighet / Grafik** vinner fortfarande: en färg eller linje som angetts på MEP-kategorin, ett filter eller ett element där ritas över systemets.

![Dialogrutan System](shots/mep-systems.webp)

## Planer, listor och IFC

**MEP-plan** skapar en plan för MEP-disciplinen för våningsplanet, sorterad under MEP-uppsättningen i bläddraren. I den ritas väggar, dörrar, möbler och allt annat som inte är MEP i grått (halvton), med installationerna ovanpå i sina färger. Slå av det med **Övriga discipliner i halvton** i vyns inställningar (eller för varje MEP-vy i **Vystilar**); en färg du ger en kategori i **Synlighet / Grafik** vinner över det grå.

På varje plan ritas en dragning som ligger helt ovanför planens snitt (i taket) streckad, liksom överliggande element, med sitt systems linjetyp ovanför snittet; en dragning under våningsplanet (under golvet) ritas som det som ligger bortom. Utrustning och rördelar ovanför snittet streckas på samma sätt; don och armaturer i taket (armaturer, don, detektorer) behåller sina symboler hela, så som MEP-planer ritar dem. En plan skuren högre upp (**Vyintervall…**) ritar dragningarna i taket som synliga.

Symboler för ventiler, mätare, strömställare, vägguttag, armaturer, detektorer, sprinklers, stig och fall, samt markeringar för T-rör och genomföringshylsor storlekssätts på papper, precis som text: en plan i 1:100 skriver ut dem i samma storlek som en i 1:50 (de ritas i sin 1:50-storlek och växer med skalan). Det en plan ritar i sin verkliga storlek förblir så i alla skalor: pannor, radiatorer, fördelare, sanitetsporslin, spisar, varmvattenberedare, mätarskåp och gasmätare, centraler, don och galler, tankar, pumpar och brandpostskåp, samt flexibla anslutningar längs sin längd.

**Etikettera system** sätter etikett på planen framför dig: varje dragning med sitt material och sin dimension, och sin lutning där den faller (`PP-R 20`, `PVC 110` / `i=2 %`), varje stig eller fall med den höjd den går till (`↑ +2.40`), varje radiator, don eller apparat med sin effekt eller sitt flöde (`P=1200 W`). Den etiketterar det system du redigerar (annars det aktuella; med ingetdera, alla system), hoppar över det som redan har en etikett på den här planen, och är ett enda ångra-steg. Varje etikett placeras där dess text, och en nods hänvisningslinje, korsar minst av planen: väggar, fönster, dragningar, symboler och andra etiketter; dra en dit du vill ha den. Etiketterna hör till Anteckna, av tre etikettyper som läggs till i projektet, **Installationssträcka**, **Installationsstigning / -fall** och **Installationsterminal**: ändra deras text i **Ritningsstandarder → Etikettyper** med fälten `{mepSize}`, `{mepSlope}`, `{mepRise}` och `{mepDutyText}` eller valfritt annat. Precis som alla etiketter följer de sitt element när det flyttas.

![En MEP-plan: huset i halvton, värmetilloppet rött och returen blå streckad, varje dragning etiketterad med sin dimension och varje radiator med sin effekt](shots/mep-plan-tags.webp) **Utrustningslista** och **Dragningslista** under **System → Förteckningar** är förteckningar precis som alla andra: de läggs på ritningsblad och exporteras med dem.

### Installationssymboler

**Installationssymboler…** (gruppen System) väljer den uppsättning som varje plan i projektet ritar sina installationssymboler med. Lapins uppsättning följer ISO 4067 för rör och kanaler samt IEC 60617 för elapparater; den är standard och ritar det som planerna ritade tidigare.

För att rita en roll med en egen symbol ritar du den med Ritverktygen (i sin utskriftsstorlek, eller i verklig storlek för en apparat), markerar den och väljer **Spara som symbol…** i högerklicksmenyn: dess baspunkt är där noden står, dess vinkel nodens riktning och dess skala anger om den storlekssätts på papper (**Anteckning**) eller på modellen (**Modell**). Sedan väljer du den i **Installationssymboler…** på rollens rad. Projektet får en egen uppsättning, **Projektsymboler**, som faller tillbaka på Lapins för varje roll du lämnar som den är. Planerna ritar din symbol i dess systems färg, precis som de ritar Lapins; att välja **som den uppsättning den faller tillbaka på** igen, eller ta bort symbolen, tar tillbaka Lapins. En stigning och ett fall har varsin symbol, för stignoderna och för stigningar och fall inuti dragningar.

**Ny uppsättning** skapar en ny uppsättning; **Faller tillbaka på** väljer vilken uppsättning den lånar de roller den inte ritar från. **Exportera…** skriver uppsättningen med sina symboler som en `.lapinsymbols`-fil, som ett annat projekt eller kontor tar in med **Importera…** (Hantera → Projektinställningar… → Symboler… läser samma fil för enbart symbolerna).

Lapin ritar ännu inte de rumänska STAS-symbolerna. **Starta en rumänsk (STAS) uppsättning** skapar en uppsättning med det namnet som faller tillbaka på ISO, så att du kan ge varje roll den symbol ditt kontor ritar enligt standarden.

![Installationssymboler: ventilen ritad med en av projektets egna symboler, alla andra roller med Lapins ISO-uppsättning](shots/mep-symbols.webp)

### VVS- och installationsförklaring

**VVS- och installationsförklaring** (gruppen System) placerar ut en teckenförklaring där du klickar, på en plan eller på ett ritningsblad: linjen för varje installationstyp som vyn ritar, i sitt systems färg och linjetyp (en pardragnings tillopp och retur var för sig), därefter symbolen för varje roll som den ritar, så som projektets uppsättning ritar den (en stigning och ett fall var för sig). Den listar bara det vyn visar och ändras i takt med modellen. På ett ritningsblad listar den ritningsbladets vyer; **För vyn** i dess egenskaper anger en enskild vy i stället. Dess ord skrivs på gränssnittets språk när den placeras; **Språk** i dess egenskaper ändrar dem. **Listor** omvandlar också ett ritningsblads förklaring av material eller linjer till en VVS- och installationsförklaring.

![En MEP-plan med sin förklaring: värmens tillopp och retur, kallvattnet, radiatorerna, mätaren och ventilen ritad med projektets symbol](shots/mep-legend.webp)

I en IFC-export är varje system en IfcDistributionSystem, varje nod och dragning har sina IfcDistributionPorts och kopplingarna skrivs mellan portarna, så att nätverket anländer till ett annat program sammankopplat från källan till sista ändpunkt. En port med flera dragningar skrivs som en IfcDistributionPort per dragning (den första dragningen på portens egen, de andra på `in/<run>`), eftersom IFC kopplar en port till en enda annan port.

### Kanaler och rör från en IFC-fil

Kanaler och rör som ett annat program skrivit (FreeCAD, en tillverkares modell) kommer in som referenser: de ser rätt ut i 3D men har ingen väg att redigera. **Konvertera till MEP-dragningar…** (gruppen System) gör dem till dragningar: de markerade, eller varje kanal-, rör- och kabelsegment som projektet håller som referens när inget är markerat.

Den listar först vad den läst in och ritar varje centrumlinje i 3D-vyn (grön: konverteras; orange: att granska): varje segments tvärsnitt (ett runds diameter, ett rektangulärts bredd och höjd), höjden på varje ände över sitt våningsplan (en vågrät dragning, en lutande, en lodrät stam), det system filen lägger den i samt dess tagg. Segment som är hopkopplade genom sina portar, direkt eller via en rördel, delar ett kedjenummer. Det den inte kan göra en dragning av förblir en referens och anger varför: en övergång (dess ändar har två dimensioner), en böj eller någon kropp som inte är rak, ett håltvärsnitt (ett rör ritat med sin vägg), en rektangulär kanal vriden runt sin axel, en kabelbärare (gjord med **Kabelränna**) eller en rördel. En port vars andra sida inte finns i projektet flaggas; dess segment konverteras ändå.

**Konvertera** gör de listade till dragningar i ett enda steg (ett ångra-steg). Var och en förblir samma element: dess GlobalId, namn, klass, våningsplan och grupp, dess Tag som beteckning, dess property sets, typ och material så som filen skrev dem. Dess system blir filens, gjort till ett Lapin-system med filens namn och GlobalId (ventilation som tilluft, frånluft som frånluft, spillvatten som avlopp…; en fil utan system får ett per installationstyp, namngivet `… (from IFC)`). Dess portar behåller sina GlobalId:n i ändarna, så att IFC-exporten skriver filens kopplingar igen, även till rördelarna som lämnats kvar som referenser. Varje dragning mäts mot filens kropp precis som en import gör: en som skulle avvika med mer än 1 mm eller 0,5 % läggs tillbaka som den referens den var och listas under **Lämnade som referenser**. En dragning som skapats på det här sättet redigeras som vilken annan som helst: dra dess ändar, lägg till handtag, anslut den till utrustning.

![Konvertera till MEP-dragningar: huvudledningen, stammen och avgreningen konverteras, övergången ska granskas](shots/mep-convert-runs.webp)

![De inlästa centrumlinjerna, ritade över referenserna i 3D-vyn](shots/mep-convert-runs-3d.webp)

Samma funktion är öppen för skript och för assistenten: `mep.convertPreview` listar vad den läser, `mep.convertToRuns` konverterar (`ids`, annars alla; `systemId` för att lägga alla i ett av dina egna system).

## Gas och eldningsolja

**Gas** och **Eldningsolja** är egna installationstyper under **Nytt system**. Ett gassystem anger sin gas (**Naturgas** eller **Gasol (LPG)**) och sin **Tryckklass** (lågt inne i huset, medel i gatan) i **System…**; dess rör är som standard svart stål på väggarna på 2,1 m, och kan vara koppar, flerskiktsrör eller **PE 100** för det som grävs ner. Eldningsolja dras i koppar.

Ett hus gasinstallation börjar vid **mätarskåpet** på fasaden. Klicka på **Nytt system → Gas**: mätarskåpet placeras där du klickar och en **gaspanna** inuti, förbundna med en dragning. Längs vägen släpper verktygen under **Gas** ner **gasregulatorn**, **gasmätaren**, **huvudavstängningsventilen för gas**, **apparatventilerna för gas** och **flexibla anslutningar** på dragningen, som de delar precis som vilken rördel som helst; **gasspisen** och **gasvarmvattenberedaren** ansluter till installationen med egna dragningar. Där ett gas- eller oljerör korsar en vägg går det genom en **skyddshylsa**, som ritas och räknas med dragningen. En gaspanna som ritats i värmesystemet som dess källa ansluter till gasinstallationen från sina egenskaper (knappen **+** med gassystemets namn).

![Ett hus gasinstallation: mätarskåp, regulator och mätare utvändigt, panna och spis i köket](shots/mep-gas-plan.webp)

Varje apparat behåller sin **förbrukning** (m³/h) och sin **apparattyp** efter rökkanal (A utan rökkanal, B öppen rökkanal, C sluten förbränning), för listorna och dimensioneringen.

**Eldningsolja** placerar en **oljetank** (inomhus, utomhus eller nedgrävd) och en **oljepanna**; **påfyllningspunkten** och **avluftningshuven** ansluter till tankens egen påfyllning och avluftning, och **oljefiltret** sitter på tilloppet.

### Försörjningen i gatan

Under **Dragningar → Gata** lägger **Gasledning längs…** (<kbd>GM</kbd>) en gasledning längs det du klickar på — en väg, en väglinje, en ritad linje, en vägg — med det **avstånd** från den och det **djup (täckning)** som angetts i kommandoradens fält; under en terräng tas djupet från marken, annars från våningsplanet. **Gasledning** ritar en punkt för punkt. Ledningen läggs i ett medeltrycksgassystem av PE-rör, med sitt **varningsband**.

**Serviceanslutning** (<kbd>GS</kbd>): klicka på huvudledningen och sedan på mätarskåpet. Lapin sätter ett **anborrnings-T** på huvudledningen, lägger servisröret vinkelrätt ut från den på dess täckningsdjup och vidare till skåpet, och stiger in i skåpet där.

![Servisanslutningen från gatans huvudledning till mätarskåpet, markerad](shots/mep-gas-street.webp)

![Huvudledningen och servisanslutningen under mark, installationen på fasaden](shots/mep-gas-3d.webp)

![En servisanslutnings egenskaper: dess system, från anborrnings-T till mätarskåpet](shots/mep-gas-service-properties.webp)

![Ett gassystems standardvärden: dess gas och dess tryckklass](shots/mep-gas-systems.webp)

**Materialförteckning för gas och eldningsolja** under **System → Förteckningar** listar, system för system, rören efter material och dimension med deras längd (och av den stigarledningarna), böjar, T-rör och vägghylsor, varningsband, ventiler, mätare och skåp samt apparaterna med sin installerade förbrukning och värmeeffekt. I IFC är ett gassystem en IfcDistributionSystem av typen GAS och ett oljesystem FUEL; mätarskåpet är en IfcDistributionChamberElement, mätaren en IfcFlowMeter GASMETER, ventilerna IfcValve, spisen en IfcBurner och tanken en IfcTank.

![Materialförteckningen för gas och eldningsolja](shots/mep-gas-list.webp)

Att dimensionera rören utifrån apparaternas förbrukning och kontrollera tryckfallet är ingenjörsberäkningar i utgåvan **Lapin MEP**.

## Brandskydd

**Brandlarm** och **Brandposter** är egna installationstyper under **Nytt system**, vars enheter placeras ut med **Placera nod** och slingan sluts med **Sluta slingan** i gruppen **Dragningar**.

**Nytt system → Brandlarm** placerar **brandlarmscentralen** där du klickar och en första **rökdetektor** bredvid den, förbundna med slingans kabel. Varje enhet du placerar därefter (**Rökdetektor** <kbd>SD</kbd>, **Värmedetektor** <kbd>HD</kbd>, **Manuell brandlarmsknapp** <kbd>MC</kbd>, **Ljudgivare**, **Ljudgivare med blixtljus**) ansluter till slingans öppna ände, den enhet som placerades före den. Kabeln går från en enhet till nästa i den ordning du placerar dem. **Sluta slingan** för kabeln från den sista enheten tillbaka till centralens retur, så att slingan matas från båda hållen. Kabeln är en brandresistent kabel i taket.

![En brandlarmsslinga: centralen vid entrén, detektorer med sin täckning, en larmtryckknapp och en siren, slingan sluten tillbaka till centralen](shots/mep-fire-plan.webp)

Varje detektor har sin **täckning**, en blek cirkel runt den. Som standard visar bara de markerade detektorerna den, på skärmen, så att planen förblir läsbar; **System… → Täckningscirklar** ritar den på varje enhet i systemet (även vid utskrift) eller på ingen, och **Denna plan → Täckningscirklar** ställer in det för en enskild plan framför systemens. Som standard kommer radien från planeringstabellen för ett plant tak upp till 6 m: 5,8 m för en rökdetektor, 3,6 m för en värmedetektor. Ange en detektors egen **Täckningsradie** i dess egenskaper när rummet, dess höjd eller dess tak kräver ett annat värde.

**Nytt system → Brandposter** placerar ett **brandpumpsaggregat** och en första **inomhusbrandpost** förbunden med det genom ett galvaniserat stålrör (DN 50 som standard). Varje brandpost som placeras efteråt grenar av på nätet med T-rör. **Släckvattenreservoaren** matar pumpen via pumpens egen sugport, och **brandkårens anslutning** kopplas ihop för hand med **Dragning**. **Utvändig brandpost** och **Sprinkler** kompletterar nätet. En inomhusbrandpost har sin räckvidd, en täckningscirkel likt en detektors (här inställd på varje enhet): dess **Slanglängd** (20 m som standard) plus dess **Kompaktstråle** (6 m). Ställ in båda så som normen kräver för byggnaden.

![Inomhusbrandposter matade från pumpsaggregatet, deras räckvidd ritad på planen](shots/mep-fire-hydrants.webp)

![Brandlarmsslingan och brandposterna i 3D](shots/mep-fire-3d.webp)

**Materialförteckning för brandskydd** under **System → Förteckningar** listar, system för system:

- centraler, detektorer, larmtryckknappar och sirener;
- slingans kabel med dess längd och om varje slinga är sluten;
- reservoar, pumpsaggregat, brandposter och sprinklers;
- rören efter material och dimension, med deras böjar och T-rör.

I IFC är båda systemen av typen FIREPROTECTION. Centralen är en IfcUnitaryControlElement ALARMPANEL, detektorerna IfcSensor (SMOKESENSOR, HEATSENSOR), larmtryckknappar och sirener IfcAlarm, brandposter och sprinklers IfcFireSuppressionTerminal, och slingans kabel IfcCableSegment.

![Materialförteckningen för brandskydd](shots/mep-fire-list.webp)

Att placera ut detektorerna rum för rum utifrån planeringstabellen och kontrollera att varje rum täcks av detektorer och brandposter är ingenjörsberäkningar i utgåvan **Lapin MEP**.

## Frånluftsfläktar

**Fläktar** (i gruppen **Bärare och solfjädrar** under fliken MEP) placerar ut badrums- och köksfläktar som egna element, var och en av en typ du ställer in:

- **Väggfläkt** (<kbd>VF</kbd>): en axialfläkt på en vägg som blåser rakt ut genom den;
- **Takfläkt**: en fläkt under taket med en kanal ut från sidan;
- **Kanalfläkt**: en rörfläkt i undertaksutrymmet, på kanalen;
- **Fönsterfläkt**: en fläkt monterad i ett fönsters glas;
- **Takfläkt med belysning**: en takfläkt med en lampa i sitt galler;
- **Fläkt med lamellpanel**: en väggpanel med jalusi bredvid fläkten och ett lock under den.

Välj ett verktyg och klicka. En vägg-, fönster- eller jalusipanelfläkt hamnar på den väggsida som ligger närmast klicket (inom 600 mm), med framsidan mot rummet och mitten 2,1 m över golvet (en fönsterfläkt 1,9 m). En takfläkt hamnar där du klickar, under rummets undertak; en kanalfläkt 250 mm ovanför det. Kommandoradens fält väljer den typ som verktyget placerar ut, från projektets typer eller Lapins inbyggda (en väggfläkt Ø100 med fuktsensor, en takfläkt med belysning och rörelsesensor, en kanalfläkt för två badrum…).

En väggfläkt skär ut en rund öppning genom sin vägg, 20 mm vidare än dess kanal: väggens förberedelse, precis som en MEP-dragnings (den visas som en håltagning på planer och går till IFC som en öppning i väggen). Den hittas där fläkten står, så en fläkt som flyttas längs väggen tar sin öppning med sig. En fönsterfläkt sitter i glaset och skär inget.

![Ett badrum med en väggfläkt, en takfläkt med belysning dragen ut genom väggen, och en fläkt med jalusipanel](shots/fans-plan.webp)

Planer ritar en fläkt med dess installationssymbol: en cirkel med sina blad, dess yta mot väggen, dess hylsa streckad genom väggen och en pil i luftens riktning; en takfläkts galler streckat, eftersom den ligger ovanför snittet. Takplaner, sektioner, elevationer och 3D ritar kropparna.

**Kanal till utblås** leder ut en tak- eller kanalfläkts luft: klicka på fläkten och sedan där kanalen går ut. Kanalen är en dragning i projektets system **Badrumsfrånluft** (skapat med den första kanalen; den skär de väggar den går igenom), lika vid som fläktens kanal, på höjden för dess stuts. Den slutar i en huv på väggens utsida eller, med **Genom taket** påslaget i fältet, i ett rör som stiger upp till en takhuv. Om fläkten flyttas eller höjs tar den kanalens start med sig.

![Fläktarna i 3D: kanalen till huven utvändigt, väggfläktens galler på fasaden](shots/fans-3d.webp)

### Fläkttyper

**Fläkttyper** öppnar typerna: projektets egna samt de inbyggda att lägga till med ett klick. En typ anger:

- dess **montering** (de alternativ dess sort tar) och dess **kanaldimension** (Ø100, 125, 150 eller 200 mm);
- dess gallers **form** (rund eller kvadratisk), **storlek**, **mönster** (lameller, spår, ringar eller slätt) och **ytbehandling** (vit, silver, svart, rostfritt eller krom);
- dess **luftflöde** (m³/h) och **effekt** (W);
- dess **styrning**: strömställare, fuktsensor, timer, båda eller rörelsesensor;
- ett **kallrasskydd**, samt en takfläkts **belysning**, en kanalfläkts kroppslängd eller en jalusipanels bredd och höjd, som bara visas där de gäller.

Förhandsgranskningen bredvid är motorns egen: plansymbolen ovanför, framsidan nedanför. Varje fläkt av en typ följer en ändring.

![Fläkttyperna med förhandsgranskning av en jalusipanel](shots/fans-types.webp)

Markera en fläkt för att ändra dess typ, dess **höjd över golv**, dess vridning och, när den väl har en kanal, dess **utblås** (vägg eller tak) samt hur högt utblåset stiger över kanalen. Dra handtaget i dess mitt för att flytta den, och det framför den för att vrida den.

![En takfläkts egenskaper](shots/fans-properties.webp)

### Förteckningar, kostnad och IFC

**Fläktförteckning** listar varje fläkt med dess rum, sort, dimension, luftflöde, montering, styrning, höjd och utblås, samt det totala luftflödet. **Kontroll av rumsfrånluft** listar varje rum vars användning kräver frånluft (och varje rum med en fläkt) med dess volym, den frånluft det behöver och det dess fläktar ger. Behovet hämtas från rumstabellen i **MEP → Ventilationsberäkning…**, samma värden som ventilationen läser (ett rums egen frånluft först): Lapins är ett badrum 8 luftomsättningar i timmen och minst 15 L/s (54 m³/h), en WC 6 och 7 L/s (25,2 m³/h), ett kök 6 och 30 L/s (108 m³/h). Dessa är vägledande värden; kontrollera dem mot den norm du projekterar efter.

En ny typ har kostnadsposten `LAP-FAN`, räknad per fläkt (Konstruktion → Koppla artiklar… ändrar den).

IFC skriver en fläkt som en **IfcFan** av en **IfcFanType** med dess fördefinierade typ (PROPELLORAXIAL för en vägg- eller fönsterfläkt, CENTRIFUGALRADIAL för en takfläkt, TUBEAXIAL för en kanalfläkt) och **Pset_FanTypeCommon** (NominalAirFlowRate, NominalPowerRate); väggens öppning som en IfcOpeningElement. Lapin läser tillbaka dem som sina egna fläktar.

## Kabelrännor och kanaler

Gruppen **Bärare och solfjädrar** på fliken MEP ritar det som kablar ligger i: **kabelstegar**, **perforerade** och **heldragna rännor**, **installationskanaler** (en sluten låda med lock) och **elrör**.

**Kabelränna** (<kbd>CT</kbd>) ritar en bärare på samma sätt som en dragning ritas: klicka dess punkter på planen, Enter (eller ett klick på den sista punkten) avslutar den. Dess sträckor läggs i 45°-steg, så den svänger med 45° eller 90°. Kommandoradens fält väljer dess typ och dess **höjd** (2,4 m över våningsplanet som standard). Typerna är projektets egna och Lapins inbyggda, grupperade efter sort: rännor 100×60, 200×60, 300×60 och 400×100, en heldragen ränna 200×60, stegar 300×100 och 600×100, installationskanaler 40×40, 60×40 och 100×60, elrör Ø20, Ø25 och Ø32. De inbyggda dimensionerna och gränserna är vägledande: kontrollera dem mot tillverkarens.

En ände som landar på en annan bärare ansluter till den: inuti dess längd ett **T-stycke** (ett **kors** där två möter den mitt emot varandra), vid dess ände en **förminskning** när dimensionerna skiljer sig åt. Varje hörn är en **böj** med typens innerradie. Formdelar beräknas utifrån bärarna och ritas aldrig för hand: flytta en bärare så följer de med.

![En ränna längs korridoren som svänger norrut, en avgrening från den in i det östra rummet, en installationskanal längs norra väggen](shots/mep-carriers-plan.webp)

Planer ritar en bärares kontur och dess streckprickade centrumlinje; en lodrät sträckas snitt korsmärks. Etiketter (Anteckna → Etikett) namnger dess typ, som för vilket element som helst.

Markera en bärare för att ändra dess typ, dess **höjd**, eller en egen storlek (**Bredd** och **Höjd**, ett elrörs **Diameter**); **Spara storleken som typ** behåller den storleken som en egen typ. Dra dess handtag för att omforma den. En punkt kan få en egen höjd (`mep.setCarrierLevels`): bäraren går upp eller ner där i en lodrät sträcka, med en böj åt vart håll.

**Kablar i en bärare.** En kabeldragning anger vilken bärare den ligger i: välj den under **Bärare** i dragningens egenskaper, eller markera kabeldragningarna och använd **Lägg i bärare** och klicka sedan på bäraren. Bäraren visar sin **fyllnadsgrad**: kablarnas tvärsnittsarea (varje dragnings dimension är dess kabels diameter) delad med bärarens användbara area, mot dess typs gräns (vägledande: 50 % för rännor och stegar, 45 % för installationskanaler, 40 % för elrör). En fyllnadsgrad över gränsen markeras.

![En rännas egenskaper: dess typ, storlek och fyllnadsgrad](shots/mep-carriers-properties.webp)

![Rännorna och installationskanalen i 3D: det öppna U:et på rännorna med deras böjar och T-stycke, installationskanalens lock](shots/mep-carriers-3d.webp)

**Förteckning över kabelbärare** listar varje bärare med dess typ, sort, dimension, våningsplan, längd, böjar, T-stycken, kors och förminskningar samt dess fyllnadsgrad, med summor per typ. IFC skriver en bärare som en **IfcCableCarrierSegment** (CABLELADDERSEGMENT, CABLETRAYSEGMENT, CABLETRUNKINGSEGMENT eller CONDUITSEGMENT) av en **IfcCableCarrierSegmentType**, dess formdelar som **IfcCableCarrierFitting**s (BEND, TEE, CROSS, REDUCER) aggregerade i den, dess portar (CABLECARRIER) och deras kopplingar. Kollisionskontrollerna och håltagningarna ser bärare på samma sätt som övriga MEP-element.

## Samordning: håltagningar och kollisionskontroller

Varje öppning i en vägg, ett bjälklag eller ett tak kan vara en egen **håltagning (void)**: en solid lika stor som öppningen, genom hela sin värds tjocklek inklusive ytskikt. Kollisionsprogram (Navisworks, Solibri, BIMcollab) testar MEP mot sådana håltagningar med "helt inuti": ett rör, en kanal eller en kabelränna som ligger helt inuti en håltagning går igenom, en som sticker ut utanför den eller korsar en vägg där det saknas öppning är en kollision. Lapin kör samma kontroll självt.

**Hantera → Kollisionskontroll → Öppningar för MEP** (samma fönster som kollisionstesterna) kör kontrollen bara när du begär det: inget kör den av sig självt, varken en redigering eller **Hantera → Kontrollera**. Dess flik **Inställningar** anger vad håltagningarna skapas för (öppningar i vägg, dörr, fönster, bjälklag och tak), hur mycket större eller mindre än sina öppningar de är (**Håltagningens övermått**) och det **Spelrum** ett MEP-element måste hålla till håltagningens sidor. **Kör kollisionskontroll** går en gång igenom varje rör, kanal och kabelbärare — både Lapins dragningar och segmenten i en importerad MEP-modell, liksom en MEP-modells egna håltagningsförslag — och sparar det den hittat som projektets **kollisionsrapport**, med datumet då den kördes, tills den körs igen. När modellen ändras efteråt säger rapporten att den är **inaktuell**. Dess problem grupperas efter slag och numreras, där varje nummer behålls från en körning till nästa:

- **Ingen öppning**: den går genom värden där det inte finns någon öppning;
- **Inte genomskuren: bärande eller skärordning**: ingen öppning, eftersom dragningarnas egna öppningar (nedan) inte skär den värden;
- **Öppningen för liten**: den går genom en öppning men sticker ut ur den, medräknat spelrummet; **Saknas** anger hur många millimeter som fattas på den sämsta sidan;
- **Tom håltagning** (med **Tomma håltagningar** ikryssat i **Inställningar**): en vägg- eller bjälklagsöppning som ingenting går igenom (ett trapphus är aldrig en sådan).

![Kollisionsrapporten: ingen öppning, en för liten öppning och en tom håltagning, var och en numrerad](shots/mep-voids-check.webp)

Varje problem är **Att åtgärda**, **Löst** eller **Ignorerad**, med en kommentar. Ett klick på en rad visar paret i 3D, båda markerade (**ensamma i 3D** döljer resten tills vidare); pilarna går till föregående och nästa. **Markera i vyn** (även **Vy → Kollisionsmarkeringar**) ritar varje öppet problem i planen, sektionen eller elevationen framför dig som ett rött moln med sitt nummer, enbart på skärmen.

![Planen med kollisionerna markerade: röda moln med sina nummer](shots/mep-voids-clouds.webp)

**Gör öppning** skär ut en ren öppning runt elementet i väggen (rund för ett rör eller en kabel, rektangulär för en kanal) eller i bjälklaget, med sidorna på spelrummets avstånd och storleken avrundad uppåt enligt snittordningens MEP-regel; **Förstora öppning** ökar den öppning som är för liten. **Åtgärda markerade** gör det för varje ikryssad rad, **Ignorera** och **Öppna igen** anger deras status; varje åtgärd är ett enda ångra-steg. Rapporten säger då att den är inaktuell: kör den igen, så listas det som åtgärdats som **Löst** (**visa lösta**). Dess rad anger då vid vilken körning det befanns löst och hur det ser ut nu: den öppning den går igenom och dragningens dimension i den (**Löst vid körningen 04.11.2026 15:20: öppning V1 200 mm, dragning 160 mm.**), eller att dragningen inte längre går igenom; varje körning efter det uppdaterar dimensionerna.

![Körd igen efter åtgärderna: de två kollisionerna lösta](shots/mep-voids-fixed.webp)

**BCF** omvandlar de öppna kollisionerna till anmärkningar av typen **Kollision** med deras vyer (**Hantera → Modellanmärkningar…**) och sparar dem som en BCF-fil; kör igen så uppdateras samma anmärkningar. **CSV** och **PDF** sparar rapporten som en lista. **Hantera → Kontrollera** läser bara rapporten: dess öppna kollisioner blir varningar, och det blir även en inaktuell rapport.

### Dragningar som skär sina egna öppningar

Snittordningen (**Hantera → Projektinställningar… → Snittordning**) innehåller även MEP-dragningar, över väggar, bjälklag och tak. Med **Dragningar skär väggar, bjälklag och tak** påslaget skär en dragning som korsar en vägg, ett bjälklag eller ett tak sin egen öppning där: rund för ett rör eller en kabel som går vinkelrätt igenom, rektangulär för en kanal eller en dragning i sned vinkel, lika stor som dragningens utsida (dess isolering, ett gasrörs skyddshylsa) plus **Spelrum** runt den, avrundad uppåt till steget och aldrig mindre än **Minsta öppning**. Öppningen hålls inte separat: den flyttar och växer med dragningen, och försvinner när dragningen tas bort eller inte längre korsar. Den är en håltagning som vilken öppning som helst (ritad, listad, kontrollerad), och IFC-exporten skriver den som en **IfcOpeningElement** med **Lapin_ProvisionOpening** (samt som ett håltagningsförslag med **Håltagningar** ikryssat), så en ny körning av kontrollen hittar inget att rapportera. En vägg, ett bjälklag eller ett tak som står högre än dragningarna i snittordningen (efter sin klass eller sitt material) skärs inte, och inte heller en bärande sådan (LoadBearing i sin Pset_…Common) om inte **skär dem också** är ikryssat: kollisionskontrollen rapporterar dem som **Ej utskuren**. En riven dragning skär ingenting, och där en dragning redan går genom en öppning skärs ingen ny. Ett system kan ange annat i **MEP → System…** (**Dragningar skär väggar, bjälklag och tak**: som snittordningen, ja, nej). Det är påslaget i ett nytt projekt; ett projekt skapat tidigare behåller det avstängt tills det slås på.

I en böjd vägg hittas öppningen där dragningen möter bågen, med sin bredd mätt längs den; en rektangulär har radiella sidor, precis som en dörrs eller ett fönsters. I ett tak skärs den i det takfall dragningen passerar: lodrätt för ett rör som står rakt upp (en avluftning), utdragen längs sin väg för en i sned vinkel, precis som i ett bjälklag; åsarna och nockbalken under takfallet skärs inte, och kollisionskontrollen rapporterar en dragning som går genom dem. Att flytta eller ändra dimension på en dragning bygger bara om de väggar, bjälklag och tak som den korsade eller korsar nu, hur stor modellen än är. När Lapins egen IFC läses tillbaka tar den inte in dessa öppningar på nytt när deras dragningar följer med (dragningarna skär dem på nytt, aldrig dubbelt); utan sin dragning (utelämnad ur importen, eller ett projekt vars dragningar inte skär något) kommer varje öppning in som en öppning i sin värd, så att inget går förlorat.

![MEP-dragningar i snittordningen](shots/mep-voids-cut-order.webp)

Fliken **Håltagningar** listar varje håltagning med sin beteckning (V1, V2… våningsplan för våningsplan), sin värd, dörren eller fönstret i den, sin storlek och sitt djup; ett klick markerar dess öppning.

![Håltagningarna listade med sina beteckningar och storlekar](shots/mep-voids-list.webp)

**Vy → Håltagningar** med 3D-vyn längst fram ritar dem i 3D, halvgenomskinligt violetta med sina beteckningar; ett klick på en markerar dess öppning.

![Håltagningarna i innerväggen och bjälklaget, med rören genom dem](shots/mep-voids-3d.webp)

Med en plan, sektion eller elevation längst fram ritar **Vy → Håltagningar** dem i den vyn i stället, så som en samordningsritning visar håltagningsförslag: skurna där vyn skär dem (en väggs öppning genom väggens tjocklek, ett bjälklags genom plattan), sedda där den ser dem (en bjälklagsöppning under planens snitt, en väggöppning på den yta en elevation tittar på), streckade när en väggs öppning ligger under snittet eller ett bjälklags ovanför det; var och en korsad hörn till hörn, med sin beteckning och under den sin storlek samt en väggöppnings underkantshöjd (**400×200 +0.90**, **Ø200**). Motorn ritar dem med resten av ritningen, så ritningsblad, PDF och DXF (lager **VOIDS**) skriver ut dem som skärmen visar dem.

![Planen med håltagningarna: skurna genom väggarna, bjälklagsöppningen sedd, var och en korsad och betecknad](shots/mep-voids-plan.webp)

En håltagnings etikett står bredvid den tvärs över dess vägg, fritt från det som redan är ritat där: en dörrs slaglinje, dörrens eller fönstrets markör, andra etiketter. Där båda sidorna av väggen är upptagna flyttar den längs väggen förbi öppningen, annars längre ut.

![En dörrs håltagning: dess etikett fri från slaglinjen och dörrens markör](shots/void-label.webp)

För att flytta en etikett klickar du på den (eller på håltagningen): det markerar öppningen, vars etikett visar ett kvadratiskt handtag för att flytta den och ett runt för att vrida den. Ctrl/⌘-klicka på ett handtag för att sätta tillbaka etiketten där den står som standard, eller göra den vågrät igen. En flyttad etikett sparas i den vyn, längs och tvärs över väggen från håltagningens mitt, så att den följer öppningen när väggen flyttas; ritningsblad och PDF skriver ut den där du placerade den.

![Håltagningens etikett flyttad med sitt handtag](shots/void-label-moved.webp)

Det är en inställning för vyn, även i dess egenskaper (**Vy → Vyinställningar**): **Håltagningar**, och **Håltagningsmått** för storleken under beteckningen. Vyer ritar inga som standard; vystilen **Samordning** (**Hantera → Vystilar**, vald som vyns **Stil**) ritar dem i varje vy som använder den. Deras linjer tillhör kategorin **Håltagningar**: deras pennor och färger finns i **Hantera → Objektstilar** (snitt, projektion, dolda, överliggande linjer), visade eller dolda per vy i **Vy → Synlighet / Grafik…**.

För att lämna över håltagningarna till ett kollisionsprogram kryssar du i **Håltagningar** i **Arkiv → Exportera → Exportera IFC, Fragments eller BOS…** (eller **Exportera 3D…**). I IFC är varje håltagning en **IfcBuildingElementProxy** av typen **PROVISIONFORVOID** med **Pset_ProvisionForVoid** (Shape, Width, Height, Diameter för en rund, Depth) och Lapins **Lapin_OpeningVoid** (dess beteckning, sort, värd, öppning och övermått), relaterad till sin värd; själva öppningarna förblir IfcOpeningElements som alltid. Varje håltagning behåller sitt GlobalId från en export till nästa, så att kollisionsprogrammet följer den. I en nätexport bildar de en egen grupp, **Håltagningar**. Utan rutan ikryssad är exporterna som tidigare.

## MEP Pro

Ingenjörsberäkningarna på nätverket — belastningen varje dragning bär och den dimension som tar den, kontrollerna (öppna ändar, snäva böjar, fall i avlopp, överbelastade källor), förläggningsreglerna per material (koppar i 45°-steg, PVC som svänger högst 45°), radiatorer föreslagna under fönster, föreslagna dragningar runt väggarna, en dragnings profil och ett systems isometri — ingår i utgåvan **Lapin MEP**, som lägger till grupperna **Teknik** och **Stöd** till denna flik.
