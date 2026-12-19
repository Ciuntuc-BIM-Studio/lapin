---
title: Skissbegränsningar
order: 88
summary: Håll ihop en skiss former med begränsningar (horisontell, tangent, lika, låst…) och mått, se hur fri den fortfarande är och låt ett ändrat mått flytta den solid som byggts utifrån den.
---

## Vad begränsningar är

En skiss är den uppsättning former som ritats i en vy: en plan, en sektion, en fasad eller ett referensplan. En **begränsning** (constraint) är en regel om dessa former som förblir sann medan du redigerar: *den här sidan är horisontell*, *de här två är lika långa*, *den här punkten ligger på den där cirkeln*. Ett **mått** är en begränsning med ett tal: *den här sidan är 4 m*. Skissen löses av motorn varje gång något ändras, så det som reglerna binder samman flyttas tillsammans, och en solid, en svepning eller en del som byggts från skissen följer med.

Begränsningar tillhör skissen och sparas med projektet. De skrivs inte till IFC; formerna, så som de lösts, gör det.

## Begränsningsverktygen

**Studio → Begränsningar**, och samma grupp på fliken **Rita**, har ett verktyg för varje slag, i två listor: **Geometriska** ▾ och **Mått** ▾; deras bokstäver (CNC, CNH…) startar dem som förr. Vart och ett ber om det som det behöver i vyn: klicka på en punkt, en kant, en cirkel eller en båge. Den del som ligger under markören lyses upp och namnges (*brytpunkt*, *start*, *ände*, *centrum*, *kant*, *kurva*), och den snäpper som när du ritar. När valen är klara skapas begränsningen och verktyget förblir aktivt för nästa; **Esc** avslutar det.

![Ett verktyg lyser upp kanten under markören och namnger den](shots/sketch-constraints-pick.webp)

![Gruppen Begränsningar på fliken Studio](shots/sketch-constraints-ribbon.webp)

| Verktyg | Du väljer | Resultat |
|---|---|---|
| Sammanfallande | två punkter | en punkt |
| Punkt på objekt | en punkt, sedan en linje, cirkel eller båge | punkten stannar på den |
| Horisontell, Vertikal | en linje, eller två punkter | vågrät, lodrät |
| Parallell, Vinkelrät | två linjer | |
| Tangent | en linje och en båge, två bågar, eller två ändar (en bågsida av en polylinje räknas som en båge här och för Lika, Punkt på objekt, Radie och Diameter) | tangerar, korsar inte |
| Lika | två linjer, eller två cirklar eller bågar | samma längd eller radie |
| Symmetrisk | två punkter, sedan en linje eller en punkt | speglad om den |
| Mittpunkt | en punkt, sedan en linje | i dess mitt |
| Lås | en punkt, en linje, en cirkel eller en hel polylinje | hålls kvar där den är |

Om det andra valet kan tolkas på fler än ett sätt (två former möts i ett hörn) avser klicket den första formens del som passar; klicka igen på den andra för att ta den. Ett val som inte kan skapa begränsningen nekas på kommandoraden med vad den kräver.

Att skriva ett kommando fungerar också: `CNHORIZONTAL`, `CNFIX`, `CDIM`… står i varje verktygs verktygstips.

Gruppen har också **Gör styrande**, **Gör styrd**, **EQ** och **Spela in begränsningar** (nedan). De fungerar på samma sätt på en plans, en sektions, en fasads eller ett referensplans ritningar, på en skiss på en yta i 3D och i en dels skiss:

| Var | Begränsningar | Styrande mått | Formler | EQ | Lås |
|---|---|---|---|---|---|
| En plans, sektions, fasads eller referensplans ritningar | sparas | ja | tal | sparas (Lika på måttkedjan) | ja |
| En skiss på en yta i 3D | sparas | ja | tal | sparas | ja |
| En dels skiss | sparas i delen | ja | delens parametrar (`=W/2`) | sparas | ja |
| Kontur-, trapp- och väggprofilkort | hjälper under ritning, släpps vid Slutför | ja | nej | ja | ja |

![Gruppen Begränsningar på fliken Rita](shots/sketch-constraints-draft-ribbon.webp)

## Ett ritmått som styr

Ett mått ritat med Ritas verktyg (`DIMLINEAR`, `DIMALIGNED`) vars båda ändar håller fast i ritade punkter (en linjes ändar, en polylinjes hörn) kan göras till ett mått i skissen: markera det och tryck på **Gör styrande** (finns även i högerklicksmenyn, eller skriv `DRIVING` och välj det). Det blir skissens styrande mått med det värde det mäter, ritat där det stod (horisontella och vertikala förblir horisontella och vertikala); dubbelklicka på dess värde för att ändra det, så följer formen med. Ett mått på en vägg eller ett annat element förblir elementets.

Markera ett skissmått och tryck på **Gör styrt** (eller **D**, eller **D**-brickan bredvid det): ett som kom från ett ritmått blir det måttet igen, mätande, samma objekt som förr; vilket annat som helst blir en referens, visad inom parentes. **D** på ett styrt mått gör det styrande igen med det värde det mäter. Vart och ett är ett ångringssteg.

![Ett ritmått gjort styrande, satt till 3 m](shots/sketch-constraints-driving.webp)

## EQ i en skiss

**EQ** på en måttkedja från Rita vars alla punkter håller fast i ritade punkter (högerklicksmenyns **EQ: fördela jämnt**, knappen **EQ** eller `EQ` med kedjan markerad) fördelar dess punkter jämnt, med ändarna kvar på plats, och håller dem så: skissen får en Lika-begränsning på varje tre punkter i rad, mätt längs kedjan, och varje senare redigering behåller delningen. **EQ: visa värdena** tar bort dem. På en kedja som håller fast i väggar eller andra element fördelar EQ dem en gång, som förr. Utan någon kedja markerad är **EQ** verktyget Lika: två linjer, eller två cirklar eller bågar, som hålls till samma längd eller radie.

## Mått

**Mått** är det smarta verktyget: det du väljer avgör vad det mäter. Två punkter, eller en punkt och en linje: avståndet. En linje: dess längd (tryck på **Enter**), eller en andra linje för vinkeln mellan dem. En cirkel eller en båge: dess radie. Skriv sedan in värdet:

- ett tal, med sin enhet om du vill (`4 m`, `250 mm`, `45°`);
- `=formel`, i parametrarna för den del vars recept använder skissen (`=W / 2`);
- `Namn = värde` (`Slot = 400`), i en skiss för en del i Delredigeraren: delen får en parameter med det namnet och det värdet, och måttet binds till den, i ett ångringssteg. Om delen redan har en parameter med det namnet tar den värdet;
- **Enter** för att behålla den storlek formen har nu;
- `Driven`, för en **referens**: den mäter och styr inte.

Nyckelord efter ett val ändrar slaget: `X` och `Y` för horisontellt eller vertikalt avstånd, `D` för diametern. **Horisontellt avstånd**, **Vertikalt avstånd**, **Radie**, **Diameter** och **Vinkel** är samma verktyg för ett slag vardera.

Ett mått ritas som ett ritmått, med sitt värde. Ett **styrt** mått står inom parentes och är streckat. En formels mått visar sitt värde, och sin formel när du pekar på det. Vinklar har tecken, moturs, i grader.

## Symboler, markera och redigera

Varje annan begränsning har en liten symbol nära det den håller: **H**, **V**, **∥**, **⊥**, ett hänglås för låst, samt tecken för sammanfallande, punkt på objekt, tangent och symmetrisk. Symboler som står tillsammans sprider ut sig som en solfjäder så att ingen döljer en annan.

- Klicka på en symbol eller ett mått för att markera den (Shift lägger till); **Delete** tar bort markeringen, som ett ångringssteg.
- **Dubbelklicka** på ett mått för att redigera dess värde på plats, i fältet som öppnas: ett tal eller `=formel`. Ett styrt mått blir styrande när du ger det ett värde, om inte det skulle överbestämma skissen.
- **Dra** ett mått i dess värde eller dess linje för att placera det: det följer markören och stannar där du släpper, som ett ångringssteg. Ett mått som du inte placerat står utanför sina former, på sidan bort från dem. Ett placerat mått behåller sin plats i förhållande till det som det mäter, och flyttas, vrids och speglas med sina former.
- Ett mått du placerat kan gå tillbaka: markera det och tryck på **A**, eller klicka på den lilla **A**-knappen bredvid dess värde (*Automatisk placering*); det står utanför sina former igen, som ett ångringssteg.
- Ögat på brickan nedanför döljer begränsningarna i den här vyn och visar dem igen. Det sparas för vyn.

![Ett mått redigerat på plats](shots/sketch-constraints-edit.webp)

## Hur fri skissen är

En bricka längst ner i vyn talar om vad lösaren fann, medan vyn har begränsningar eller ett begränsningsverktyg är på:

- **N frihetsgrader**: skissen kan fortfarande flyttas eller ändras på N sätt. Dess former som fortfarande kan röra sig är blå, och deras fria punkter har en blå prick.
- **Fullt bestämd**: ingenting rör sig. Formerna ritas i bläck.
- **Motstridiga begränsningar**: två regler kan inte gälla samtidigt. De inblandade formerna och symbolerna är röda, och den sista begränsning du försökte med nekades med ett meddelande som namnger dem.
- **Överflödiga begränsningar**: en regel som en annan redan gör sann; dess symbol är bärnstensgul. Den gör ingen skada och kan tas bort.

![Skissen efter Horisontell och Vertikal: fyra frihetsgrader återstår, och dess fria former är blå](shots/sketch-constraints-free.webp)

![Brickan](shots/sketch-constraints-chip.webp)

![Fullt bestämd: symbolerna, de två måtten och brickan](shots/sketch-constraints-fixed.webp)

I Delredigerarens utforskare (**Studio → Delar → Delredigeraren**) visar varje skiss sitt antal begränsningar och samma ord.

## Ett mått styr soliden

Ändra ett mått så följer skissen med, och så gör allt som byggts från den: här går bredden från 4 m till 6 m, och det extruderade blocket med den.

![Samma skiss, 6 m bred](shots/sketch-constraints-wide.webp)

![Soliden byggd utifrån den](shots/sketch-constraints-3d.webp)

## Dra

Dra en punkt på en begränsad form med dess grepp: resten av skissen följer reglerna medan du flyttar, visad medan du drar, och resultatet blir ett ångringssteg när du släpper. Om reglerna inte tillåter att den punkten går dit (en låst punkt, ett mått som skulle brytas) visas dragningen i rött med anledningen och nekas. Andra redigeringar (flytta, trimma, förläng, förskjut, avrunda) löses på samma sätt. En regel som inte kan följa en redigering (dess form skars bort) tas bort med en notis som anger vilken och varför; den behålls aldrig felaktig.

**Dra fritt**: håll ner **Alt** medan du drar en punkt så utförs dragningen även där reglerna skulle neka den. De regler som står i vägen släpps (förhandsvisningen namnger dem: *Dra fritt släpper: avstånd, lås*), och en notis talar om vilka; de andra gäller fortfarande, så resten av skissen behåller sin form. Ett **Ångra** tar tillbaka punkten och reglerna.

## Begränsningar medan du ritar

I en skiss (en vy vars former bygger en Studio-solid, en vy som redan har begränsningar, en dels skiss, eller när du ritar med en roll såsom *profil*) sparas det som härledningen hittar när du klickar som begränsningar, på som standard. På vanlig ritning (en plan, en sektion eller en fasad som ännu inte är en skiss) är det av som standard, så att en CAD-ritning inte fylls med begränsningar: slå på **Spela in begränsningar** (i gruppen Begränsningar, eller växeln **CNSTR** på kommandoraden) för att spara dem där också. Växeln läses för den vy du ritar i: en skiss och vanlig ritning är åtskilda. Det som sparas:

- ett **ändpunkt**- eller **centrum**-snäpp gör punkten sammanfallande med den; ett **mittpunkt**-snäpp gör den till mittpunkten på den kanten; **på kant**, **kvadrant** och **skärningspunkt** sätter punkten på objektet; **vinkelrät** sätter den på kanten och gör sidan vinkelrät mot den;
- en sida dragen längs **orto**- eller en **polär** linje är horisontell eller vertikal;
- en linje dragen nära en annan ritad linje, i en riktning inom några grader från den, låser till den och visar ledtråden **Parallell**: de två sidorna görs parallella. En linje påbörjad på en båge eller en cirkel och dragen längs dess tangent, eller som slutar där den precis skulle nudda en, visar ledtråden **Tangent** och görs tangent till den (ände mot ände när den börjar vid en ände av bågen). Ingendera erbjuds med orto på;
- en längd eller vinkel du skriver in blir ett styrande mått; en inskriven radie en radie; en rektangel inskriven som `@bredd,höjd` behåller båda måtten som styrande avstånd;
- **Båge → Tangent** (eller Enter vid första frågan) fortsätter från änden av den sista linjen eller bågen du ritade: bara slutpunkten väljs, tangenten den lämnar längs visas, och skarven görs sammanfallande och tangent ände mot ände;
- en regel som lösaren nekar medan du ritar utelämnas ur ritningen, inte själva ritningen, och en notis talar om vilken och varför (*2 begränsningar utelämnade: horisontell — …*);
- en rektangel görs av två horisontella och två vertikala sidor, och en linje som börjar där den förra slutade förenas med den.

Håll ner **Ctrl** (⌘ på Mac) vid ett klick för att placera den punkten utan begränsningar. Växeln **CNSTR** på kommandoraden (Spela in begränsningar) slår av och på den för platsen du ritar i. Formen och dess begränsningar är ett steg: ett **Ångra** tar bort båda. En begränsning som skulle komma i konflikt med skissen utelämnas; formen ritas ändå.

![En linje dragen från hörnet längs ortolinjen](shots/sketch-constraints-drawing.webp)

## Vart du går härnäst

Sidan Delar berättar hur en skiss blir en del med parametrar, som formlerna i mått använder.
