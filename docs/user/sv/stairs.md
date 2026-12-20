---
title: Trappor och ramper
order: 42
summary: Placera en trappa eller en ramp mellan våningar eller upp till valfri höjd, ställ in den i sin typ och gör de få trappstegen upp till en veranda eller en dörr.
---

<!-- video dogleg-stair -->

## Trappor

Välj **Arkitektur → Trappa** (<kbd>ST</kbd>). Klicka på trappans fot (mitten av dess första sättsteg), sedan på en punkt i den riktning den stiger. För en L- eller U-trappa anger ett tredje klick till vänster eller höger om loppet åt vilket håll den svänger. Trappan stiger från sin våning till våningen ovanför. Lapin räknar ut antalet sättsteg, steghöjden och stegdjupet utifrån höjden och typens regler.

Markera trappan för att ändra den i egenskapspanelen:

- **Trapptyp.** Formen, reglerna, konstruktionen och räcket kommer från typen, som ställs in i **Arkitektur → Trapptyper**.
- **Bredd**, **Sväng**, **Underkantsförskjutning** och **Övre förskjutning.**
- **Stigning.** Lämna den tom så stiger trappan till våningen ovanför. Ett värde ger trappan en egen stigning, oavsett våningarna. Använd det för några få steg mellan två nivåer på samma våning.
- **Låsta.** Antal sättsteg, steghöjd, stegdjup och vilplanslängd, när du vill ha dem låsta. Lämna dem tomma för att låta reglerna bestämma.
- **Kontroller.** Varje tal mot typens regler, i grönt eller rött.
- **Egna regler.** Öppna **Egna regler** för att ge trappan egna regler över typens: steghöjd, stegdjup, steg, bredd, sättsteg i ett trapplopp och fri höjd, fälten på typens flik **Regler**. Ett tomt fält följer typen, vars värde visas i grått; ett tal som skrivs där är trappans eget, och **Använd typens regler** tar tillbaka alla. Varje ändring är ett ångra-steg. Kontrollerna nedan mäter trappan mot de regler som gäller. Om typens regler ändras så att trappans egna inte längre passar (ett lägsta värde över ett högsta) gäller typens regler och en notering säger det; ändra trappans regler eller rensa dem.

![En trapps egna regler: typens värden i grått, det minsta stegdjup som den här trappan anger](shots/stair-own-rules.webp)

![Typens regler ändrades under den: noteringen säger att typens regler gäller](shots/stair-own-rules-set-aside.webp)

En trappa ber bjälklaget ovanför om en öppning över sig själv. Bocka ur **Öppning i bjälklaget ovanför** om bjälklaget ska förbli helt.

## Trappformer och färdiga typer

I **Arkitektur → Trapptyper** erbjuder fliken **Form**: **Rak**, **Rak med vilplan**, **L-form** och **U-form** (var och en svängande på ett vilplan eller med **svängda steg**; en U-trappa utan mellanrum är en halvsvängd trappa med direkt vändning), **Spiraltrappa** (runt en pelare, eller utan en sådan), **Svängd** och **Delad (grenad)**: ett huvudlopp rakt upp i mitten till ett vilplan, sedan två tillbakagående lopp på var sin sida. För en spiraltrappa eller en svängd trappa anger **Svänger (°)** hur långt runt den går; lämnat tomt bestämmer sättstegen och stegdjupet, och angett följer stegdjupet utifrån det. Varje trappa kan ändra det i sina egenskaper också.

Med **Vy → Gränssnitt… → Använd den nya dialogramen** ibockad öppnas **Trapptyper** i dialogramen (se [Gränssnittet och kortkommandon](interface.md)): listan över typer, bibliotekets färdiga och de två **Ny…**-posterna står till vänster, namnet ovanför flikarna, och flikarna är **Form** (formen, **I plan**, **Stiger**), **Regler**, **Konstruktion** (stommen, ytskiktet, räcket) och **Data** (littera och parametrar), var och en med sina grupper som öppnas och stängs och på en rad säger vad som finns inuti. Till höger visas motorns plan och sektion för den höjd som prövas, talen och kontrollerna.

En **U-form** som svänger med **svängda steg** ställer in varje hörn: **Kilsteg vid första hörnet**, **Kilsteg vid andra hörnet** och **Raka steg mellan hörnen**, stegen längs den korta sidan mellan dem. Med raka steg emellan, eller olika antal i varje hörn, svänger varje hörn för sig självt och öppningen mellan loppen är lika bred som de stegen: svängda steg, sedan ett eller två raka steg, sedan svängda steg. Bibliotekets **U-trappa med kilsteg** har två i varje hörn och ett rakt steg emellan. Markerad ändrar en trappa med svängda steg samma antal i sina egenskaper (**Kilsteg, hörn 1**, **Kilsteg, hörn 2**, **Steg emellan**; tomt: typens). Planen ritar varje sättsteg, de svängda stegen och gånglinjen runt båda hörnen; 3D, mängderna och IFC följer med, en IfcStairFlight för varje rakt lopp och de svängda stegen som ett WINDER-lopp.

![En U-trappa med två svängda steg i varje hörn och ett rakt steg mellan dem](shots/stair-winder-u.webp)

![Den svängda U-trappan i plan: svängda steg, det raka steget emellan, svängda steg, gånglinjen runt båda hörnen](shots/stair-winder-u-plan.webp)

![En svängd trappas egenskaper: de svängda stegen i varje hörn och de raka stegen emellan](shots/stair-winder-u-properties.webp)

Biblioteket lägger till färdiga typer i projektet: en halvsvängd trappa, en trappa med svängda steg, en spiraltrappa, en svängd trappa, en fribärande trappa och en tvågrenad trappa.

På fliken **Konstruktion** väljer **Utförd som** en lutande platta under stegen (waist slab), massiva steg på marken, **Öppna steg (fribärande, svävande)** (varje steg en skiva infäst i väggen) eller **Steg på vangstycken**.

**Räcke** har sin **Utförande**: **Stolpar och handledare**, **Spjälor** (högst **Spaljeavstånd** isär), **Glaspaneler**, **Linor** eller ett **Massivt räcke**; en kvadratisk eller rund **Handledare**, dess höjd, **In från kanten**, hur långt den **Går vidare förbi ändarna**, samt dess färg. I egenskapspanelen sätter **Räcke** det på andra sidor än typen för en enskild trappa.

![Spiraltrappans typ, dess steg numrerade](shots/stair-spiral.webp)

### En spiraltrappa eller svängd trappa: dess storlek, pelare, inre stegdjup och undersida

**Dimensionerad efter** på fliken **Form** anger vilka två mått du ger: **Innerradie och bredd** (som förr), **Ytterradie och bredd** (den inre radien är det som blir över; en trappa som ges en annan bredd i sina egenskaper behåller sin yttre radie) eller **Inner- och ytterradie** (bredden är mellan dem, och en bredd som ställs in i en trappas egenskaper används inte). Det tredje måttet skrivs under fälten. En spiraltrappas **Runt en spindel** är ibockad som standard; bocka ur den för en spiraltrappa utan pelare (dess steg burna av en vägg, ett vangstycke eller plattan): 3D och planen utelämnar pelaren.

På fliken **Regler** har en spiraltrappa eller svängd trappa **Minsta steglängd på insidan**: det smalaste stegdjup som tillåts vid sidan närmast centrum, så som vissa föreskrifter kräver. **Mätt från innerkanten** anger var det mäts: 0 på själva innerkanten, eller så långt in från den som dina föreskrifter anger. Kontrollen *Stegdjup på insidan* ansluter sig till de andra i listan och på trappan; 0 utelämnar den.

På fliken **Konstruktion** kan en spiraltrappa eller svängd trappa byggd som **Trapplöpsplatta under trappan** ha en **Slät undersida (spiralformad platta)**: plattan löper under stegen en plattjocklek under deras inre hörn, en enda skruvformad yta, i stället för att varje steg trappas under nästa. Den tar mindre betong; mängderna mäter den. Öppna steg och steg på vangstycken har ingen platta, så de har inget sådant val.

### Räcken, ett i taget

Varje räcke på en trappa kan markeras för sig: klicka på det i en plan eller i 3D. Egenskapspanelen visar då enbart det räcket: dess **Sida** (vänster eller höger när man går upp), dess **Slag** (ett **Räcke**, eller en **Handledare på väggen**: ledstången på konsoler, utan stolpar, för sidan längs en vägg), dess **Höjd**, dess **Utförande** och dess **Handledare**. Lämnat tomt är vart och ett trapptypens. **Ta bort** (eller **Ta bort räcke**) tar bort den sidans räcke från trappan och lämnar det andra; **Sätt tillbaka** lägger tillbaka det. **Markera trappan** går tillbaka till hela trappan.

Räckets höjd mäts lodrätt från trappstegens noslinje till ledstångens axel, och ledstången löper parallellt med lutningen. Vid foten börjar den ett halvt stegdjup före första nosen, fortfarande i lutningen, och går ner där till sin stolpe på golvet; vid toppen slutar den ett halvt stegdjup förbi sista nosen, vågrätt i sin höjd över golvet. Vid ett vilplan löper den vågrätt i sin höjd över vilplanet, runt utsidan av svängen eller rakt över trapploppet, och stiger upp på nästa lopp ett halvt stegdjup före dess första nos: inget glapp, och aldrig lägre än sin höjd. **Går vidare förbi ändarna** för den vidare, vågrätt, bortom båda ändar.

![En halvsvängd trappa: ett klick på dess högra räcke markerar enbart det räcket](shots/stair-railing-properties.webp)

![Den halvsvängda trappan i plan, det markerade räcket upplyst](shots/stair-dogleg-plan.webp)

![Den halvsvängda trappan i 3D: räcket markerat för sig, en ledstång på väggen på andra sidan](shots/stair-dogleg-3d.webp)

### En halvsvängd trappas platta

En betongtrappa är en enda platta: varje lopps bärplatta löper in i vilplanet, så att loppets undersida möter vilplanets undersida i en enda linje, utan någon skåra vid vilplanets kant, inget steg och ingen betong räknad två gånger. På fliken **Konstruktion** ställer **Sula under första trapplöpet** första loppets fot på en egen grundsula (dess **Sulans djup** under golvet och dess **Sulbredd** under första steget, i liv med första sättsteget), exporterad till IFC som en IfcFooting. I IFC är varje räcke en IfcRailing tillhörande trappan (BALUSTRADE, eller HANDRAIL på väggen) med dess sida, slag och höjd, och behåller sitt GlobalId när trappan ändras.

### Vilplanet

På en L-, U- eller delad trappa, samt en rak trappa med vilplan, är vilplanets plats din att välja. **Vilplan efter steg** (i **Trapptyper**, på fliken **Form**, och i en trappas egna egenskaper) anger efter vilket sättsteg i första loppet vilplanet kommer; tomt kommer det halvvägs. På en **L-form** med vilplan (inte svängda steg) anger **Vilplansbredd** hur långt vilplanet löper tvärs över svängen, för sig självt: tomt eller 0 är det lika brett som trappan. **Vilplanets längd** fortsätter att ange hur långt det löper längs första loppet. En spiraltrappa och en svängd trappa har inget vilplan, så de har ingetdera fältet.

### Vilplanet

På en L-, U- eller delad trappa, samt en rak trappa med vilplan, är vilplanets plats din att välja. **Vilplan efter steg** (i **Trapptyper**, på fliken **Form**, och i en trappas egna egenskaper) anger efter vilket sättsteg i första loppet vilplanet kommer; tomt kommer det halvvägs. På en **L-form** med vilplan (inte svängda steg) anger **Vilplansbredd** hur långt vilplanet löper tvärs över svängen, för sig självt: tomt eller 0 är det lika brett som trappan. **Vilplanets längd** fortsätter att ange hur långt det löper längs första loppet. En spiraltrappa och en svängd trappa har inget vilplan, så de har ingetdera fältet.

### Översta plansteget

Där det övre bjälklaget har en tjock uppbyggnad (golvvärme, stegljudsisolering) som inte kan bära det sista sättsteget kan trappan sluta med ett eget plansteg på det golvets nivå. På fliken **Konstruktion**, under **Stegbeklädnad**, bockar du i **Översta steget i nivå med våningen ovanför**: förbi sista sättsteget kommer ytterligare ett plansteg, dess ovansida i liv med det övre golvet, av samma beläggning och tjocklek som de andra planstegen, på trappans betong. Sättstegen förblir desamma; trappan är ett plansteg längre i plan, dess ankomst och öppningen i bjälklaget ovanför ett stegdjup längre fram. Planen ritar plansteget och dess bakkant, där golvet börjar; sista stegets siffra står på det. Mängderna räknar med det (ett plansteg till i loppet, gångsträckan och stegbeläggningen längre), och IFC:s Pset_StairCommon har ett plansteg till. Det avslutar sista loppet på en rak, L-, U- eller delad trappa; en spiraltrappa, en svängd trappa och en skissad trappa har inget.

![En trapptyp som slutar med ett översta plansteg vid övre bjälklag](shots/stair-top-tread-type.webp)

![Trappan i plan: det översta plansteget förbi sista sättsteget, stegen numrerade under snittet, dess etikett och en trapptagg](shots/stair-top-tread-plan.webp)

### Trappnos, sättstegsbeläggning och sättbruk

Trappans steghöjd och stegdjup mäts på de färdiga stegen, det som människor går på. På fliken **Konstruktion** anger du hur beläggningen byggs, och betongen följer med:

- **Modellera nosen på stegbeläggningen**: varje planstegs beläggning löper förbi sin sättstegslinje med **Stegkant**, så att skivan är stegdjupet plus trappnosen djup (plus nästa sättstegsbeläggnings tjocklek: skivan stannar vid den beläggningens baksida). Av skrivs trappnosen bara in i egenskaperna, som förr.
- **Sättstegsbeläggning**: en egen tjocklek och ett eget material (som standard planstegets). Varje sättstegs beläggning står på steget nedanför, med sin framsida på sättstegslinjen, upp under sitt planstegs beläggning.
- **Sättbädd (bruk eller fix)**: en tjocklek (och ett material, Bruk som standard) under stegbeläggningen och bakom sättstegsbeläggningen, ner till betongen: stegbeläggningen stannar vid baksidan av den sättstegsbeläggning som står på den, och mellanrummet bakom är sättbruk.

Betongen sänks ner med stegbeläggningen och dess bädd, och dras tillbaka med sättstegsbeläggningen och dess bädd, så att de färdiga stegen behåller den steghöjd och det stegdjup du ser i kontrollerna, från första steget på golvet till det sista upp på bjälklaget ovanför. Ett vilplans platta trappas tillbaka där ett lopp anländer, medan dess beläggning löper ut över sista sättsteget med trappnosen. Sektioner och 3D visar skikten; planen ritar varje planstegs framkant vid dess nos. Mängderna lägger till stegbeläggningens djup att tillverka, trappnosen, sättstegsbeläggningens höjd och area samt sättbrukets volym, skilt från betongen; IFC exporterar sättstegsbeläggningen som en IfcCovering (CLADDING), sättbruket som en egen IfcCovering, och trappnosen i Pset_StairCommon. Sättstegsbeläggningen gäller för betonglopp och vilplan (lutande platta eller massiv); svängda steg, en spiraltrappa, en svängd trappa och en skissad trappa får sättbruket enbart under sin stegbeläggning. Allt är av som standard, så en tidigare ritad trappa förblir som den var.

![En trapptyp med trappnosen på stegbeläggningen, en sättstegsbeläggning och en bädd av bruk](shots/stair-finish-layers-type.webp)

![En sektion längs trappan: de färdiga stegen, sättstegsbeläggningen, sättbruket och betongen indragen](shots/stair-finish-layers-section.webp)

### Förteckning över plansteg och sättsteg

Plansteg och sättsteg tillverkas styckvis för att passa trappan, inte köpta per kvadratmeter. **Arkitektur → Förteckning över plan- och sättsteg** (under **Kommunikation**) skapar en fältförteckning från den medföljande mallen **Trappsteg och sättsteg**: för varje trappa (efter dess littera) en rad för varje slag av stycke av en storlek och beläggning, styckena så som de tillverkas: ett plansteg lika långt som loppet är brett och lika djupt som stegdjupet plus den trappnos som modellerats på det och nästa sättstegsbeläggnings tjocklek som det löper in under, en sättstegsbeläggning lika hög som steghöjden minus stegbeläggningen, det översta plansteget, samt de svängda stegens och spiraltrappornas formade plansteg (dimensionerade efter den skiva de skärs ur). Varje rad har det första och sista stegnummer den omfattar, så som planen numrerar stegen, så att ett stycke hittas på ritningen; dess tjocklek, trappnos, beläggning, antal och area. **Konfigurera…** ändrar den som vilken fältförteckning som helst; dess rader är **Trappans trappsteg och sättsteg**-delarna (**Rader** i redigeraren), var och en med sina fält: **stairPiece**, **stairPieceStep**, **stairPieceFlight**, **stairPieceLength**, **stairPieceDepth**, **stairPieceThickness**, **stairPieceMaterial**, **stairPieceNosing**, **stairPieceArea**, **stairPieceShaped**, **stairPieceCount** och **stairPieceRef** (trappans littera och stegnumret, såsom *ST1/7*). En trappa utan stegbeläggning listar inget.

![Planstegen och sättstegen att beställa, per trappa, stycke, storlek och beläggning](shots/stair-pieces-schedule.webp)

### Numrerade steg

Under **I plan** på fliken **Form**: **Numrera stegen** skriver varje stegs nummer i en cirkel, från första sättsteget och uppåt; **Etikett** skriver antalet sättsteg, steghöjd och stegdjup, samt bredden vid foten; **”UP” vid pilens fot** markerar var den börjar. Planer och ritningsblad visar dem. Pilens ord, **UP** vid dess fot och **DN** där en plan för våningen ovanför ser den gå neråt, skrivs på projektets ritningsspråk (**Hantera → Ritstandarder → Ritningsspråk**: **SUBE** och **BAJA** på spanska, **URCĂ** och **COBOARĂ** på rumänska); skriv in egna ord för typen i **Ord för upp** och **Ord för ned** för att skriva dem i stället, och lämna dem tomma för att följa språket. Numren står bredvid gånglinjen, aldrig på den: till höger när man går uppför en rak trappa, på utsidan av en sväng, utåt på en spiraltrappa.

**Etikett** skriver vad projektets taggtyp **Trappa** anger, som standard `Risers {stairRisers} × {stairRiserHeight}|Tread {stairTread}|Width {stairWidth}`: samma rader som alltid. Ändra den mallen i **Hantera → Ritstandarder → Taggar** så följer varje trappas etikett med. Samma taggtyp taggar en trappa i vilken vy som helst: **Annotera → Tagg**, med **Trappa** vald i fältets lista, skriver de raderna i en ruta med en hänvisningslinje. Dess fält räknas ut från trappan så som den är nu: `{stairRisers}`, `{stairRiserHeight}`, `{stairTread}` (stegdjupet), `{stairTreads}`, `{stairWidth}` och `{stairHeight}`, längder i millimeter; dess brandklass är `{Pset_StairCommon.FireRating}` (eller din egen parameter **Brandklass**, `{FireRating}`), och varje annan parameter eller formel läses som i vilken tagg som helst. Ett projekt vars taggtyper ändrats tidigare har ingen taggtyp **Trappa**: lägg till en för **IfcStair** med den mallen.

![Numrerade steg i plan, en tvågrenad trappa och en fribärande trappa](shots/stair-numbers-plan.webp)

![En spiraltrappa, en tvågrenad och en fribärande trappa i 3D](shots/stair-shapes-3d.webp)

### Trappan i plan: skuren vid snittplanet

En plan skär en trappa där dess snittplan korsar den (1,20 m över våningen, om inte vyn ställer in en annan snitthöjd), så som ritstandarder gör. Stegen under snittet ritas som synliga; en brytlinje korsar loppet, snett, där trappnosarna når snitthöjden; stegen ovanför den är streckade, i stilen för det som ligger ovanför snittet. Gånglinjen fortsätter upp till toppen, streckad förbi brottet, med sin pil vid toppen. Där snittet faller på svängda steg eller på en spiraltrappa går brottet rakt tvärs över gånglinjen där. En trappa helt under snittet (entrésteg) ritas hel.

Under **I plan** väljer **Över snittplanet** **Streckad**, **Ritas inte** (trappan stannar vid brytlinjen, med pilen på den, och numren ovanför snittet utelämnas) eller **Hela trappan, inget snitt**; **Brytlinje** är ett **Sicksack** eller **Två parallella linjer**. Med **Streckad** och numrerade steg bockar du ur **Numrera även stegen ovanför snittplanet** för att bara numrera stegen under snittet: stegen över det ritas fortfarande, streckade, utan nummer. Planen på skärmen, ritningsbladen och deras PDF ritas av samma motor, så de visar samma trappa. **Lopp från våningen under i planer ovanför** anger hur en plan för våningen ovanför ritar en trappa som kommer upp nerifrån: den del som ligger under dess egen vånings snitt (loppet före brytlinjen, det som redan ritats i planen under) **Kontinuerlig** (som resten, hela trappan som förr), **Streckad** eller **Halvton** (projektets halvtonsgrå); den del som ligger över brottet, stegen som anländer till den här våningen, förblir heldragen, och räckena följer samma uppdelning. En ny trapptyp är **Streckad**; trapptyper skapade tidigare behåller **Kontinuerlig**, så att ingen plan ändras av sig själv. **Använd för alla trapptyper** sätter det val som visas på varje trapptyp i projektet på en gång (ramper lämnas orörda), ett steg att ångra. Som resten av typen följer det med vid **Spara i bibliotek**.

![Typen som bara numrerar stegen under snittet](shots/stair-numbers-under-cut-type.webp)

### Trappan på våningen ovanför

En plan för den våning en trappa anländer till visar den också: den del av trappan som når den våningen, så som planen skär den, med stegen, vilplanet och gånglinjen, och pilen slutar i **DN** (ner) vid översta steget i stället för **UP** vid foten. **Etikett** med trappans mått skrivs bara på planen för den våning den startar från. Numrerade steg och övriga **I plan**-val följer trappans typ, som på dess egen våning.

### Trappan på våningen ovanför

En plan för den våning en trappa anländer till visar den också: den del av trappan som når den våningen, så som planen skär den, med stegen, vilplanet och gånglinjen, och pilen slutar i **DN** (ner) vid översta steget i stället för **UP** vid foten. **Etikett** med trappans mått skrivs bara på planen för den våning den startar från. Numrerade steg och övriga **I plan**-val följer trappans typ, som på dess egen våning.

### Där en trappa möter en balk, ett bjälklag eller en vägg

En trappa eller en ramp viker undan för den stomme den löper in i. Där dess lutande platta går upp i den balk som bär upp den, där ett vilplan når in i ett bjälklag, eller där ett lopp löper in i en vägg eller en pelare, stannar trappan vid det elementets yta: balken, bjälklaget eller väggen förblir hel. En sektion ritar då de två betongdelarna som en enda yta när de är av samma material (ingen linje mellan dem, och trappans lutande undersida stannar vid balken), och behåller linjen mellan dem när materialen skiljer sig åt. Trappans betongvolym, i dess mängder och i kalkylen, utelämnar det som ligger inuti balken eller bjälklaget, så att det räknas en gång. Trappor och ramper har rang 45 i **Hantera → Projektinställningar… → Skärningsordning**, under väggar (50), bjälklag (60), balkar (80) och pelare (90), och de skär ingenting själva. En balk, ett bjälklag eller en vägg av ett material vars **Förenas med andra element** är ur bockat skär inte trappan.

![En sektion genom en betongtrappa som löper in i balken som bär upp den: en enda betong, ingen linje mellan dem](shots/stair-meets-beam-section.webp)

## Trappa efter skiss

När ingen färdig form passar ritar du trappan så som Revit gör. **Arkitektur → Kommunikation → Trappa efter skiss** (eller skriv `STS`) öppnar ett eget ritbord: en plan av våningen, med trappans sidoformulär bredvid. Rita med Ritas verktyg linjer i tre roller, valda med knapparna överst i sidoformuläret:

- **Gräns** (ritad grön): trappans två sidor, en linje eller bågar ände mot ände på varje sida. En linje utan roll räknas som en gräns.
- **Sättsteg**: en linje för varje sättsteg, från ena sidan till den andra. Om du inte ritar några avgör typens regler hur många det blir, och de fördelas jämnt längs linjen mitt emellan sidorna.
- **Bana**: anger bara åt vilket håll trappan stiger, från banans start. **Stiger åt andra hållet** vänder på den.

![Trappans ritbord: två gröna gränslinjer, sidoformuläret med de tal de ger](shots/stair-sketch-board.webp)

Medan du ritar visar sidoformuläret vad linjerna ger: sättstegen (de ritade, och hur många höjden kräver), steghöjden och stegdjupet, bredden och vilplanen, eller vad som är fel. Ett stort mellanrum mellan två sättsteg blir ett **vilplan**; krökta sidor (bågar) ger svängda steg som solfjäderformat följer kurvan. Om några tal hamnar utanför trapptypens regler talar trappans **Kontroller** om vilka.

**Slutför skiss** skapar trappan i ett ångringssteg, eller talar om varför det inte går (ritbordet stannar öppet); **Avbryt** släpper skissen. Trappan är sedan som vilken annan som helst: dess plansymbol skärs vid snittplanet, den får sina räcken, öppningen i bjälklaget ovanför, sina mängder och sin IFC. Byggd som en **Trapplöpsplatta under trappan** (dess typs **Konstruktion**) står den på en lutande platta med plattjockleken under stegen, så som ett lopp av dess typs form gör; dess vilplan är plana plattor.

![Trappan i plan](shots/stair-sketch-plan.webp)

![Trappan i 3D](shots/stair-sketch-3d.webp)

För att ändra den markerar du trappan och väljer **Redigera skiss** (högerklick, eller i egenskaperna), vilket öppnar ritbordet igen med trappans linjer. För en trappa av sin typs form startar **Rita efter skiss** en skiss där; **Använd typens form** tar bort skissen från trappan igen. En trappa ritad efter skiss visar sina sättsteg, steghöjd, stegdjup och längd i egenskaperna i stället för typens låsta tal.

![En trappa ritad efter skiss i egenskaperna](shots/stair-sketch-properties.webp)

## Entrésteg (en veranda)

Stegen upp till en ytterdörr har en egen stigning: från marken, några steg under bottenvåningen, upp till ±0.00. Lapin har en färdig trapptyp för dem, **Entrétrappa**: 2 m bred, tre sättsteg på 150 mm, massiv betong gjuten på marken, utan räcke.

![Entrésteg framför en veranda, i plan](shots/entrance-steps-plan.webp)

1. **Verandan.** Rita vilplanet som ett bjälklag: välj **Arkitektur → Bjälklag** (<kbd>SB</kbd>) och klicka dess kontur utanför väggen, framför dörren. Ett bjälklags ovansida ligger på sin vånings nivå (±0.00 på bottenvåningen) och dess typ ger dess tjocklek. För att ändra tjockleken gör du en bjälklagstyp för verandor i **Arkitektur → Bjälklagstyper**, till exempel 150 mm betong.
2. **Stegen.** Välj **Arkitektur → Entrésteg**. Klicka på mitten av verandans kant, klicka sedan på den sida dit stegen går ut. Stegen går upp till verandakanten och slutar på ±0.00. De börjar 450 mm lägre: deras **Underkantsförskjutning** är −450 mm.
3. **Höjden.** Markera stegen. I **Stighöjd** skriver du in den verkliga skillnaden mellan marken och verandan, till exempel 300. Toppen stannar vid verandan och foten flyttar upp: den nedre förskjutningen blir −300 mm och stegen har två sättsteg. **Bredd** gör dem lika breda som verandan, till exempel 2400.

![Entréstegens egenskaper: stigning, nedre förskjutning, nivåer](shots/entrance-steps-properties.webp)

**Nivåer** visar var stegen börjar och slutar, till exempel −0.45 → ±0.00. Med ett enda sättsteg (en stigning på 150 mm) är steget själva verandakanten och det finns inget plansteg att bygga. Ge stegen två sättsteg eller fler för att ha plansteg framför verandan.

Typen läggs till i projektet första gången du använder den. För att ändra den öppnar du **Arkitektur → Trapptyper** och väljer **Entrétrappa**:

- **Form → Stiger → En egen höjd.** Typens stigning, stigande **Upp till sin vånings nivå, underifrån (en entré)**; varje trappa kan fortfarande ändra den med **Stighöjd**.
- **Regler → Regelset → entrésteg.** Sättsteg på 120–170 mm och plansteg på 300–400 mm, med ett enda sättsteg tillåtet.
- **Konstruktion → Byggd som.** **Massiv, gjuten på marken** fyller stegen ner till deras bas. **Trapplöpsplatta under trappan** bygger dem som en inomhustrappa.

![Typen Entrésteg i trappkonfiguratorn](shots/stair-types.webp)

För att få vilken annan trapptyp som helst att stiga till en egen höjd väljer du **Stiger → Upp till → En egen höjd** på dess flik **Form** (se nästa avsnitt). För att ändra en placerad trappa till entrésteg väljer du **Entrétrappa** som dess **Trapptyp**: den flyttas ner så att dess topp hamnar på sin vånings nivå.

![Huset med sin veranda och entrésteg i 3D](shots/entrance-steps-3d.webp)

I IFC är stegen en IfcStair av typen STRAIGHT_RUN_STAIR. Dess lopp är en IfcStairFlight med sina NumberOfRisers, NumberOfTreads, RiserHeight och TreadLength, och Pset_StairCommon bär samma tal. Verandan är en IfcSlab.

## En trappa till valfri höjd

En trappa behöver inte gå från en våning till nästa. På en typs flik **Form** väljer **Stiger → Upp till** **Våningen ovanför** eller **En egen höjd**, med dess **Stighöjd**, och **Börjar** anger var den börjar:

- **Upp till sin vånings nivå, nerifrån (en entré).** Den slutar på våningens nivå och börjar stigningen lägre, som entrésteg gör.
- **Från sin vånings nivå uppåt (en terrass, en plattform).** Den börjar på våningens nivå och stiger stigningen: 1,20 m upp till en terrass eller en lastkaj, till exempel.

Varje placerad trappa kan stiga till en annan höjd: skriv in den i **Stighöjd** i dess egenskaper (tom: typens). När den stiger från nivån behåller en ny stigning foten där den är; när den kommer upp nerifrån behåller den toppen.

## Utrymmet under en trappa

Utrymmet under ett trapplopp kan inredas: ett förvaringsskåp, ett litet kontor, en läshörna, en entré med bänk och klädkrokar, en lekstuga för småbarn eller en hundkoja. Markera en rak trappa och klicka på **Utrymme under trappan…** längst ner i dess egenskaper (eller **Arkitektur → Utrymme under trappa**).

![Konfiguratorn för utrymme under trappa: läshörnan under loppet](shots/under-stair-dialog.webp)

Konfiguratorn listar de färdiga stilarna till vänster: **Förvaringsskåp**, **Garderobskontor**, **Läshörna**, **Entré och tambur**, **Lekstuga för småbarn** och **Hundkoja**, samt projektets egna stilar ovanför dem. Välj en och ändra den i mitten:

- **Placering.** **Under trapplöpet** (på en L- eller U-trappa), den **Öppen sida** (som standard sidan bort från svängen), var den **Börjar vid** och **Slutar vid** längs loppet (tomt: från där undersidan är 300 mm över golvet, till sista sättsteget) samt dess **Djup** (tomt: lika brett som trappan).
- **Framsidan.** Den **Låg del** stängd med **Skåpluckor** (ungefär **Dörrbredd** vardera, med **Hyllor bakom luckorna**), en **Sluten panel** eller **Lämnas öppen**; en **Bokhylla vid den höga änden**.
- **Inslag.** Ett **Skrivbord med hylla** (och en lampa), en **Bänk med kuddar** (lådor i dess front), en **Hallbänk med klädkrokar** (fack för skor under den), en **Lekstugedörr** (och ett **Fönster bredvid dörren**) eller en **Hundbädd** bakom en inramad öppning, vart och ett med sina mått.
- **Material.** **Skivtjocklek** samt materialen **Stomme**, **Fronter** och **Tyg**, från projektets.

Till höger visar förhandsvisningen utrymmet sett från sin öppna sida under loppets undersida och uppifrån, dess längd, djup och höjder samt dess delar. Varje del skärs av lutningen; en del utan plats under sig (ett skrivbord där trappan är för låg) utelämnas och förhandsvisningen talar om det. **Skapa** eller **Tillämpa** är ett ångringssteg. **Spara som stil…** sparar det som fyller utrymmet som en stil i projektet; **Uppdatera stil** sparar det på nytt, och varje utrymme av den stilen följer med.

![Utrymme under trappa i egenskapspanelen](shots/under-stair-properties.webp)

Utrymmet är ett eget element, buret av sin trappa. När trappan ändras (bredd, rotation, sättsteg, typ) byggs utrymmet om under den, och det tas bort tillsammans med trappan. Dess placeringsfält finns i egenskapspanelen, och **Konfigurera…** öppnar konfiguratorn igen.

![De sex stilarna, under sex trappor](shots/under-stair-3d.webp)

Planer, sektioner, fasader och ritningsblad ritar det som vilket annat element som helst: skuret där planen skär det, sett nedanför.

![Läshörnan i plan, de övriga bredvid den](shots/under-stair-plan.webp)

![En sektion längs loppet genom läshörnan](shots/under-stair-section.webp)

**Arkitektur → Förteckning utrymme under trappa** listar varje utrymmes delar, med deras stycken, material och volym, samt summor per material. I IFC är utrymmet en IfcElementAssembly (”Under-stair space”) av IfcFurniture (hyllor, skrivbord, bänk, dynor, bädd), IfcDoor, IfcPlate, IfcDiscreteAccessory (handtag, klädkrokar) och IfcLightFixture, kopplad till sin IfcStair.

## Ramper

Välj **Arkitektur → Ramp** (<kbd>RU</kbd>). Klicka på mitten av rampens nedre ände, sedan på en punkt i den riktning den stiger; för en L-ramp eller en motgående ramp anger ett tredje klick till vänster eller höger om loppet åt vilket håll den svänger. Första gången får projektet bibliotekets **Ramp 6 %**: 1,20 m bred i 6 %, i lopp på högst 9 m med vilplan på 1,50 m mellan dem, en platta av armerad betong under ett ytskikt, med ledstänger på båda sidor. Den stiger till våningen ovanför om inte dess typ eller dess **Stighöjd** säger annat.

**Arkitektur → Entréramp** placeras som entrésteg: klicka på mitten av verandakanten, sedan på den sida dit rampen går ut. Den kommer upp 450 mm från marken till ±0.00, massiv på marken, och **Stighöjd** ändrar den som den gör för stegen.

Ramptyper skapas i samma konfigurator, **Arkitektur → Trapptyper**, med **Ny ramptyp**, eller från bibliotekets **Motgående ramp** och **Entréramp**:

- **Form.** **Rak**, **Rak, med vilplan**, **L-form** eller **Sicksack (fram och tillbaka)** med dess **Avstånd mellan trapplöp**; **Bredd**, **Lutning** i procent, **Längsta lopp** (längre delas rampen i lika långa lopp med vilplan mellan dem) samt **Vilplanets längd**. Längden i plan är höjden delad med lutningen: 3 m vid 6 % är 50 m. **Stiger** fungerar som för trappor.
- **Regler.** **Största lutning** (8 % som standard), **Minsta bredd** och **Fri höjd**. Kontrollerna visar i rött en lutning brantare än reglerna tillåter, ett lopp längre än det längsta och ett vilplan kortare än 1,50 m eller rampens bredd.
- **Konstruktion.** **En lutande platta av armerad betong** med sin **Plattjocklek**, eller **Massiv, gjuten på marken**; ytskikt och räcke som för trappor.

![Den motgående rampen i konfiguratorn](shots/ramp-types.webp)

Markera en ramp för att se dess typ, **Bredd**, **Sväng**, **Underkantsförskjutning** och **Stighöjd**, en egen **Lutning** och **Vilplanets längd** (tomt: typens), dess lopps längder och dess kontroller. Planer ritar dess lopp och vilplan, pilen uppåt och lutningen i procent längs varje lopp. En ramp som stiger till våningen ovanför ber det bjälklaget om en öppning, som en trappa gör.

![Den motgående rampen och entrérampen i plan, lutningen längs varje lopp](shots/ramps-plan.webp)

![Ramperna i 3D](shots/ramps-3d.webp)

I IFC är en ramp en IfcRamp (STRAIGHT_RUN_RAMP, TWO_STRAIGHT_RUN_RAMP, QUARTER_TURN_RAMP eller HALF_TURN_RAMP) typad av en IfcRampType, uppbyggd av IfcRampFlights, vilplan (IfcSlab LANDING) och IfcRailings.

## Räcken

**Arkitektur → Räcke** (<kbd>RL</kbd>) ritar ett eget räcke längs kanten av en balkong, en terrass eller en loftgång: klicka på dess punkter, Enter avslutar. Det tar trappräckenas utformningar (stolpar och ledstång, ståndare, glas, vajrar eller en tät skiva), sin höjd (1 m som standard), nedre förskjutning, ledstångsprofil och dimensioner samt stolpavstånd i sina egenskaper; dess punkter dras i sina grepp (Ctrl/⌘-klick på en kants mitt lägger till en). I IFC är det en IfcRailing (GUARDRAIL).

Ett räckes segment kan vara bågar. Högerklicka nära ett segment på ett markerat räcke för **Gör till båge** (eller **Gör rak**), dra sedan det runda greppet i bågens mitt för att böja den genom en punkt; högerklicka på ett hörns grepp för **Runda av hörn…** eller **Fasa hörn…**. **Avrunda** och **Fasning** (FILLET, CHAMFER) tar räcken också: klicka på ett räcke på de två segmenten på var sin sida om ett hörn, eller klicka på två räcken vars ändar möts, eller skulle mötas förlängda: de blir ett enda räcke, det första, runt bågen. Dess ledstång, följare och glas följer bågen i korta raka bitar som inte avviker mer än en millimeter från den, dess stolpar och ståndare fördelas längs bågen som längs ett rakt segment, och dess längd är bågens egen. **Rita → Konvertera → Räcke** behåller en avrundnings båge: linjer, bågar och polylinjer som möts ände mot ände blir ett enda räcke (bocka ur **Ett räcke där de möts ände mot ände** för ett var). I IFC är den sanna kurvan dess Axis. Trapp- och balkongräcken följer sin trappa eller balkong.

Ett räcke delas, trimmas, förlängs och förskjuts med väggarnas verktyg: **Ändra → Dela element** skär det i två delar där du klickar (en båge i två bågar på samma cirkel; den första behåller ID:t), **Ändra → Trimma/Förläng element** drar tillbaka änden bortom en gräns till den eller för den närmare änden vidare längs sitt ändsegment (en båge runt sin cirkel), och **Förskjut** kopierar det parallellt, bågar koncentriska, med dess hörn där de flyttade segmenten möts. Deras längder summerar till räckets.

**Fortsätt bana.** Högerklicka på greppet vid en ände av ett räcke, en installationssträcka, en gångväg, en väg eller en stödmur → **Fortsätt dragning** (eller skriv **CONTINUE** med det markerat och klicka nära en ände): nästa klick lägger till punkter bortom den änden, med inskrivna längder och vinklar som vilken punkt som helst tar, och **A** ritar nästa som bågar som fortsätter i tangent med linjen (**L** tillbaka till raka linjer, **U** tar tillbaka senaste punkten). **Enter** lägger till alla på en gång, ett ångringssteg; **Esc** släpper dem. Elementet behåller sin identitet: ett räckes stolpar placeras längs hela linjen, en sträckas avgreningar stannar där de var längs den (dess ände släpper den port den satt på), en gångvägs längdmätning fortsätter (fortsatt från sin start börjar den tidigare). Väggar, balkar och andra element av ett segment ritas vidare från en ände med sitt eget verktyg, som tidigare.

![Ett räcke med en båge delad i två på sin båge](shots/railing-split.webp)

![Ett räcke med ett avrundat hörn](shots/railing-fillet.webp)

## Balkonger

**Arkitektur → Balkong** (<kbd>BY</kbd>) hänger en balkong på en vägg: välj dess stil i kommandoradens fält och klicka utanför väggens yta, där den går ut; den står på den sidan av väggen på våningens golvnivå. En **Fransk balkong** klickad vid en dörr eller ett fönster centreras på den, 200 mm bredare. Där ingen vägg är nära står balkongen där du klickar. **Balkong efter kontur** ritar vilken form som helst: klicka på dess hörn, där den första kanten ligger mot byggnaden. **Gallerikant** ritar en mezzanins kant över ett utrymme i dubbel takhöjd med två punkter (tomrummet till vänster, loftgången till höger).

En ritad balkongs kanter kan också vara bågar: **Balkong efter kontur** har samma former som Bjälklagsverktygets fält, och den markerade balkongens hörn och kanter tar **Runda av hörn…**, **Fasa hörn…** och **Gör till båge** från högerklick; dess platta byggs längs bågarna och dess area mäts på dem. Dess räcke följer en bågkant (och en svängd eller rundad framkant) med sina stolpar eller ståndare på stolpavståndet längs bågen, som längs en rak kant: i hörnen, ändarna och delningen däremellan, inte vid varje kort rak bit som kurvan ritas i.

De inbyggda stilarna täcker de slag som brukar efterfrågas:

- **Fransk balkong**: ett ståndarräcke framför en altandörr över en liten stenkant på två konsoler.
- **Fribärande platta, glas**: en betongplatta utkragad från bjälklaget genom en köldbryggeisolering, klinker med fall, en droppnäsa under kanten, glas på tre sidor.
- **Staplad, på stolpar**: en platta på stålpelare i framkant, som står på balkongen nedanför (eller marken); upprepad våning över våning.
- **På stålkonsoler**, **Upphängd i dragstag** (stag från de främre hörnen upp till väggen), **Rundade hörn**, **Böjd front** med ett tätt bröstningsräcke.
- **Loggia**: indragen i fasaden. Den skär ut sin nisch genom sin vägg (en öppning lika bred som loggian och lika hög som dess **Nischens höjd**), bygger sina sidoväggar och ett innertak bakom fasaden, och ställer upp sin egen **Bakvägg** (av väggens typ, lika hög) på loggians djup inuti, där dörren sitter. Räcket står vid fasadlivet.
- **Hörnbalkong**: längs väggen och runt byggnadens hörn, tillbaka längs sidoväggen; klickad nära en väggs ände omsluter den änden.
- **Entresolgalleriets kant**: loftgångens platta bakom sin kant, en sarg över kanten och ett stångräcke.

![Balkonger på första våningen: en fransk balkong vid dörren, en på pelare, en hörnbalkong, en loggia, en svängd och en rundad och en hängande i stag; andra våningens balkong ovanför, streckad](shots/balconies-plan.webp)

En plan ritar en balkongs platta, beläggning och räcke så som den skär eller ser dem, och balkongerna på våningen ovanför streckade, ovanför. Sektioner och fasader ritar dess platta, räcke, pelare och konsoler.

### Konfiguratorn

**Arkitektur → Balkongkonfigurator** (eller kugghjulet bredvid **Stil** i en balkongs egenskaper) fungerar som takkonfiguratorn gör: stilarna till vänster (projektets egna, sedan de inbyggda), balkongens fält i flikar till höger, över dess plan eller en sektion genom dess mitt så som ritningen skulle bygga:

- **Form**: **Slag** (fransk, utkragad, pelare, konsoler, loggia, hörn, mezzanin), **Kontur** (rektangulär, rundade hörn med sin **Hörnradie**, en svängd framkant med sin **Frontutbuktning**, eller den ritade polygonen), **Bredd** och **Djup**, en hörnbalkongs **Återvändning längs sidan**, en loftgångs platta och **Fasciahöjd**.
- **Platta och ytskikt**: **Plattjocklek** och material, **Kant** (rak, en **droppnäsa** under den, en **trappnos** av beläggningen förbi den, eller **avsmalnande** till sin **Kanttjocklek**), beläggningens tjocklek och material samt dess **Fall (%)** mot framkanten (beläggningen tjockare vid väggen), **Undersida**, och **Köldbryggeavbrott** (80 mm mellan plattan och bjälklaget innanför; förteckningen och IFC anger det).
- **Räcke**: räckenas utformningar (stolpar och ledstång, ståndare, glas, vajrar, en tät skiva) eller ett **bröstningsvärn** med egen tjocklek och material, eller inget; dess höjd, på framkanten ensam eller sidorna också, hur långt in från kanten, ledstång och stolpar, färgen.
- **Stöd**: **Buren av** inget (en utkragning), **pelare** (runda eller kvadratiska, deras storlek och delning), **konsoler** (deras djup, höjd och delning) eller **hängare** (höjden där dragstagen fästs över plattan), samt deras material.
- **Loggia**: nischhöjden, sidoväggarnas tjocklek, plattan förbi fasaden, innertaket och bakväggen.

![Balkongkonfiguratorn: stilarna, formen och planen](shots/balcony-configurator.webp)

![Dess stöd, över en sektion genom balkongen](shots/balcony-configurator-section.webp)

**Tillämpa** ändrar balkongen i ett steg. **Spara som stil…** sparar den som en av projektets stilar (en balkongtyp), som verktygets fält och egenskaperna erbjuder; **Uppdatera stil** sparar den på nytt i sin stil, och varje balkong av stilen tar emot den; en stil byter namn eller tas bort (dess balkonger behåller hur de ser ut) bredvid sitt namn. En stil är en typ: dess kalkylartiklar (Bygg → Koppla artiklar) mäter dess balkonger.

![En balkongs egenskaper: dess stil och varje fält för dess slag](shots/balcony-properties.webp)

I egenskapspanelen visar en balkong bara de fält som dess slag använder (en loggias nisch, en konsols djup bara på konsoler). Dess grepp drar den längs dess vägg, dess framkants mitt ställer in djupet (en loggias: hur djupt nischen går), dess sidors mittpunkter bredden; en ritad dras i sina hörn. En loggias nisch och bakvägg följer den, och försvinner när den tas bort.

**Stapla på våningarna ovanför** (i konfiguratorn, egenskaperna eller **Arkitektur → Stapla på våningar ovanför**) kopierar de markerade balkongerna till varje våning ovanför sin egen i ett steg, med Kopiera till våningar: en kopia hänger på den vägg på sin våning som står där dess vägg gör, en staplad loggia skär den våningens vägg, pelare står på balkongen nedanför.

![Södra fasaden i 3D: den franska balkongen, balkongerna staplade på pelare, hörnbalkongen och den som hänger i dragstag](shots/balconies-3d.webp)

![Norrifrån: loggian utskuren i väggen, den svängda balkongen med sitt bröstningsvärn och den rundade](shots/balconies-3d-north.webp)

**Arkitektur → Balkongförteckning** listar varje balkong med dess våning, stil, slag, bredd, djup, area, räckeslängd och utformning, vad som bär den och dess köldbryggeisolering, med summorna. I IFC är en balkong en IfcElementAssembly (USERDEFINED, ”Balcony”) av en IfcElementAssemblyType, uppbyggd av sina delar: plattan en IfcSlab (FLOOR), beläggning och undersida IfcCoverings (FLOORING, CEILING), räcket en IfcRailing (GUARDRAIL) eller ett bröstningsvärn en IfcWall (PARAPET), pelare IfcColumns, konsoler IfcDiscreteAccessories (BRACKET), dragstag IfcMembers, köldbryggeisoleringen en IfcBuildingElementPart; en loggias nisch är en IfcOpeningElement i dess vägg. Lapin läser tillbaka sina egna som balkonger.

De gränser som en trappa kontrolleras mot (sättsteg, plansteg, bredd, fri höjd, lutning) är projektets **Trappor**-regler: se [Regler](rules.md), där **Tillämpa på trapptyper** kopierar ett ändrat paket till de typer som redan skapats.
