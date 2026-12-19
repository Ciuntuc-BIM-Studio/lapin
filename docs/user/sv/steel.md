---
title: Stål
order: 56
summary: Stålstänger med konfigurerbara ändar — förlängda eller indragna, kapade med plan, gerade, inpassade mot en annan stång, urtagna — även skapade från ritade konturer; hålprofiler och kallformade profiler; avsmalnande stänger; ramhallar med vouter, deras förband och sekundärstål.
---

## Fliken Stål

![Fliken Stål](shots/ribbon-steel.webp)

- **Ramhall…**: en hel stålhall utifrån några få mått i hallkonfiguratorn (nedan).
- **Pelare**: en pelare i stommen, placerad med ett klick på våningsplanet, av en stålprofil: en **HEB 200** som standard, ur den inbyggda EN-katalogen (dess pelartyp skapas första gången och återanvänds). Ändra profilen i Egenskaper eller i **Konstruktion → Konstruktionstyper**; Konstruktionsflikens eget Pelare-verktyg placerar projektets aktuella pelartyp som tidigare.
- **Stång** (SM): en stålstång mellan två punkter, på våningsplanets ovansida med profilens ovansida längs axeln, som en balk. Typen väljs i Egenskaper före första klicket, eller från fliken **Bibliotek**, där varje ståltyp ritas med sitt tvärsnitt.
- **Fackverksbalk**: en lätt fackverksbalk mellan två punkter, av en fackverksbalkstyp (nedan).
- **Omvandla till stång**: de markerade ritade konturerna görs till stänger (nedan).
- **Gera** och **Passa in**: två stänger förenade i sina ändar (nedan).
- **Ståltyper**: projektets stångtyper, samt nya typer.
- **Hitta förband**, **Förankringsplan**, **Ramsektion**, **Stålstänger** och **Ståldelar**: förband, ritningar och förteckningar (nedan).

En stång är en IfcMember: dess axel kan löpa fritt i rummet (ett stag, en takbalk, en stolpe), dess tvärsnitt hämtas från dess typ, den kan vridas kring sin axel (**Vridning**) och axeln kan gå genom tvärsnittets centrum, ovankant eller underkant (**Insättningspunkt**). Stommens balkar och pelare av stålprofil tar samma ändar.

## Ändar

Markera en stång, eller en rak balk eller pelare av en stålprofil: avsnittet **Stål** i Egenskaper visar dess två ändar, **Start** och **Slut**. Varje ände är en uppsättning regler; kroppen följer dem.

![En stångs ändar i Egenskaper](shots/steel-ends.webp)

- **Förlängning**: hur långt änden når förbi sin punkt; negativt värde drar in den (ett montagemellanrum).
- **Kapning**: **Vinkelrätt mot axeln**; **Med plan**, vriden från rät vinkel **I plan** (kring tvärsnittets uppåtriktning) och **I elevation** (kring dess sida), i grader; **Gera** med en annan stång, i det plan som halverar vinkeln mellan dem; **Passa in mot stång**, mot sidan av den andra stången den möter (en pelares fläns, eller dess livsida när pelaren är vriden).
- **Urtag**: flänsarna urtagna vid **Ovankant** och/eller **Underkant**, med **Urtagslängd** inåt från änden och **Urtagsdjup** från tvärsnittets kant, som när en balk ansluter mot en huvudbalk.

En gering och en inpassning namnger den andra stången: flytta den så följer änden med; radera den så blir änden rät igen och talar om det. **Gera** på fliken gerar de två markerade stängerna i hörnet där de möts; **Passa in** passar in den först markerade mot den andra.

## Avsmalnande stänger

En stång, eller en rak balk eller pelare av en stålprofil, kan ändra höjd längs sin längd, som de svetsade pelarna och takbalkarna i en prefabricerad stålhall. Dess avsnitt **Stål** i Egenskaper har **Avsmalning** med **Höjd vid start** och **Höjd vid slut**. Höjden löper jämnt från den ena till den andra; ett tomt fält tar tvärsnittets egen höjd. **Rak sida** anger vilken sida som löper rakt längs stången: **övre fläns** (standard, exempelvis för en takbalk under åsar), **undre fläns**, eller **ingendera: båda lutar**, jämnt kring mitten. Flänsarna behåller sin bredd och tjocklek; bara livet blir högre eller lägre. I-, U- och T-profiler samt rektangulära hålprofiler kan smalna av; en vinkelprofil, ett runt rör eller en kallformad profil kan det inte.

![En stång 700 mm hög vid start och 300 mm vid slut, med sin avsmalning i Egenskaper](shots/steel-taper-props.webp)

Allt som skapas utifrån kroppen följer avsmalningen: ändarnas kapningar, geringar och inpassningar (en stång inpassad mot en avsmalnande pelare möter dess lutande yta), urtag, vouter, hål, förbandens plåtar, planen, ritningarna och vikten. En avsmalning som förs förbi en ände genom en förlängning eller en inpassning måste ändå lämna tvärsnittet högre än dess två flänsar; annars ritas inte stången och Problem-panelen säger varför. Två höjder lika med profilens egen innebär ingen avsmalning.

Vad som ännu inte är exakt:
- Förteckningen **Stålstänger** anger en avsmalnande stång med sin profil och båda höjderna (`IPE 400 700→300`) och väger den efter tvärsnittet halvvägs längs stången.
- Konstruktionsanalysen tar varje avsmalnande stång som en enda stav med sitt tvärsnitt halvvägs längs den, och anger detta i analysmodellens anteckningar.

## Från en skiss till en stång

Rita stångens kontur som en sluten polylinje eller en rektangel (**Rita**) och välj sedan **Stål → Omvandla till stång** med en eller flera konturer markerade. Det öppnar **Rita → Omvandla till…** på *Stålstänger från konturer* ([Omvandla ritning till element](drafting.md#converting-drafting-to-elements)), som visar vad varje kontur skapar, eller varför den inte är ett band, innan du trycker på **Omvandla**; där kan du också välja en stångtyp att prova först, eller behålla ritningen. I ett enda steg läses varje kontur av och ersätts av en stång:

![Två konturer skissade i planen](shots/steel-sketch.webp)

![Omvandla till stång öppnar Omvandla till… för konturerna](shots/steel-convert-dialog.webp)

- dess **två långa parallella kanter** (inom en halv grad) ger axeln, deras mittlinje från ände till ände, samt **bredden** mellan dem;
- **kanten tvärs över varje ände** ger den ändens kapning: rätvinklig, eller ett plan med kantens lutning.

I en **plan** är konturen stången sedd uppifrån: dess bredd är flänsarnas bredd, och en profil med den bredden söks bland projektets stångtyper och katalogen (annars den typ som valts för Stång); stången ligger på våningsplanets ovansida. I en **sektion** eller en **fasad** är konturen stången sedd från sidan: dess bredd är tvärsnittets höjd, en sned ände är en kapning i elevation, och ett rätvinkligt **urtag** vid en ände är ett **urtag** i ovankant eller underkant; stången ligger där den är ritad. Ett urtag ritat i en plan nekas (ett urtag ses från sidan). En kontur som inte är ett band (en triangel, ett L, kanter som inte är parallella) lämnas som den är, och Lapin talar om det.

## Ståltyper

**Stål → Ståltyper** listar projektets stångtyper med deras vikt per meter och skapar nya: en profil från katalogen (IPE, HEA, HEB, UPN, L, **RHS**, **CHS** samt de generiska kallformade **C**, **Z** och **Σ**) eller en hålprofil eller kallformad profil **med egna mått** (höjd, bredd, tjocklek, flänsvik). Den nya typen kan vara en stångtyp, eller en **balktyp** eller **pelartyp** i stommen, så att verktygen Balk och Pelare också placerar stål. Ett klick på en typ i listan gör den till den typ som Stång placerar.

![Dialogrutan Ståltyper](shots/steel-types.webp)

Alla andra profiler kommer från biblioteken: **Från ett profilbibliotek…** söker igenom alla (se [Profilbibliotek](profiles.md)).

Hålprofiler är ihåliga inuti, i 3D-vyn, sektionerna och mängderna. De kallformade profilerna är generiska former med mått, med skarpa bockningar, utan tillverkarkatalog.

![Stänger i 3D](shots/steel-3d.webp)

## Ramhallar

**Stål → Ramhall…** öppnar hallkonfiguratorn. Precis som takkonfiguratorn har den stilarna till vänster, hallens fält i flikar i mitten och, till höger, hallen så som Lapin kommer att bygga den: en typisk ram sedd längs hallen, med sina vouter, och en sammanställning av vad den väger.

![Hallkonfiguratorn](shots/steel-hall.webp)

- **Stilar**: katalogens typhallar (**Hall 20 m**, **Hall 30 m**, ett pulpettak **Skärmtak 10 m**) och projektets egna. En vald stil fyller i alla fält; varje fält kan sedan ändras. **Spara som stil…** sparar hallen så som den är inställd som en stil i projektet; **Uppdatera stil** sparar om den till sin stil, och varje hall av den stilen följer efter.
- **Ram**: **Spännvidden** (pelaraxel till pelaraxel), **Facken**, från ram till ram, i projektets enhet (lika långa som `5 × 6000`, eller varje fack listat: `6000, 6000, 7500`; en längd kan bära sin egen enhet, `6m`, och ett tal utan enhet under en meter läses som meter, så `5 × 6` betyder fortfarande fem 6 m-fack), hallens **Längd** (skriven behåller den antalet fack och gör dem lika), **Takfotshöjden** (takbalkarnas ovankant över pelarens utsida), **Tak** (sadeltak eller pulpettak) och dess **Lutning**, **Pelarnas** och **Takbalkarnas** profiler. För avsmalnande ramar gör **Pelarhöjd vid fot** rampelarna lägre vid foten än vad deras profil är upptill, med den yttre flänsen lodrät, så att väggreglarna håller linjen. **Takbalkshöjd vid nock** (på ett pulpettak, **vid höga änden**) får takbalkarna att smalna av från profilens höjd vid takfoten, med övre flänsen rak under takåsarna. Lämnas de tomma behåller pelare och takbalkar sin profil längs hela längden; gavelstolparna och gavelbalkarna smalnar aldrig av ([Avsmalnande stänger](#tapered-members)).
- **Vouter**: **Vout vid takfot** och **Vout vid nock**, var och en med sin **Längd** längs takbalken från pelarens yta (eller nocken) och sitt **Djup** under takbalken där, samt hur den **Tillverkas**: **kapad ur takbalkens profil** (en I-profil snedkapad längs livet, där ena halvan svetsas under takbalken: takbalkens eget liv och fläns) eller **svetsad av plåtar** (en **Livplåt** och en **Flänsplåt** med sin egen tjocklek, och flänsens bredd).

![Vouter svetsade av plåtar](shots/steel-hall-haunches.webp)

![En hall med avsmalnande pelare och takbalkar i konfiguratorn](shots/steel-hall-taper.webp)

![De avsmalnande ramarna i 3D](shots/steel-taper-3d.webp)

- **Gavlar**: **gavelstolpar under en enkel takbalk** (hörnstolpar och stolpar på **Stolpavståndet**, med sin styva axel tvärs gavelväggen, under en lättare takbalk som löper ut till väggarnas ytterlinje, med stolparna inpassade mot dess undersida), eller **en vanlig ram** i vardera änden.

![En gavel med stolpar](shots/steel-hall-gable.webp)

- **Sekundärstål**: takåsar, väggreglar, vindstag, takfotsbalk och trycksträvor (nedan).
- **Placering**: var axel A och axel 1 korsas, samt spännviddens riktning i plan (**Vridning**); förhandsvisningen visar hallens axelnät uppifrån.

**Skapa hall** skapar den i ett enda steg, som ett ångrasteg tar tillbaka: ett eget **axelnät** (axlarna 1, 2… vid ramarna, A och B vid pelarna), och vid varje ram två **pelare** (stommens pelare av stålprofil, med livet i ramens plan och ovankanten kapad längs takets lutning) samt två **takbalkar** gerade vid nocken (en, från den låga pelaren till den höga, på ett pulpettak): stålstänger inpassade mot pelarnas ytor, med sina vouter. Hallen står på det aktuella våningsplanet; takfoten och nocken är höjder på dess ramar, inte nya våningsplan. Sammanställningen anger ramarna, höjderna och stålet per sort: pelare, takbalkar, vouter, gavelstolpar, totalt och per m² golvyta.

![Hallen i 3D](shots/steel-hall-3d.webp)

Hallen förblir redigerbar. Markera en av dess stänger: dess avsnitt **Stål** visar dess hall och **Redigera hall…**, som öppnar konfiguratorn på den; **Verkställ** bygger om hallen över samma stänger, som behåller sin identitet (en stång som inte längre behövs tas bort, en ny läggs till). En takbalks vouter listas också där, var och en ändrad för sig (dess typ, längd, djup, plåtar): en vout som ställts in så förblir som den är när hallen byggs om; **×** tar bort den.

![En takbalks vouter i Egenskaper](shots/steel-hall-props.webp)

## Förband

En halls ramar kommer med sina **förband** (Stål → Ramhall…, fliken **Knutar**): en **pelarfot** under varje pelare och gavelstolpe, ett **takfotsförband** där varje takbalk möter sin pelare, ett **nockförband** där två takbalkar möts, och en livplåt under takbalken över varje gavelstolpe. Varje förband är ett eget element som känner till stängerna det förenar; dess plåtar, bultar och förankringsbultar skapas utifrån dess parametrar och stängerna så som de ser ut, så att de följer med när hallen ändras.

![Fliken Knutar](shots/steel-nodes-hall.webp)

- **Förband**: på eller av för hela hallen.
- **Pelarfötter**: **ledad** (en fotplåt, två förankringsbultar på vardera sidan om livet eller fyra innanför flänsarna) eller **fast inspänd** (en längre, tjockare plåt, fyra till åtta förankringsbultar utanför flänsarna, livavstyvningar i livets plan). **Förankringsbultarna** är **raka**, **bockade (krok)** eller **med ankarbricka** vid foten; **Antal förankringsbultar** och **Förankringslängd** (under betongens ovankant) väljs efter profilen om de lämnas tomma. När en grundplatta i stommen står under pelaren går förankringsbultarna ner i den (och stannar 50 mm över dess underkant); annars går de sin längd ner under undergjutningen.
- **Takfotsförband**: en förlängd ändplåt på takbalken bultad mot pelarens fläns: dess **Plåttjocklek**, **Bultdiameter** och **Bultkvalitet**, hur långt den sticker upp **Ovanför takbalken** (en skruvrads placering där), samt **Pelaravstyvningar** i linje med takbalkens övre fläns och dess vouts fläns.
- **Nockförband**: de två takbalkarnas ändplåtar bultade samman i geringen, med sina vouter.

Det som lämnas tomt väljs utifrån profilerna: M16 till M27-bultar efter höjden på den bultade stången, en plåt lika tjock som sina bultar, kant- och delningsavstånd utifrån hålen. Ett förband drar in ändarna på sina stänger med det som hamnar mellan dem (en takbalk med sin ändplåt, en pelare med sin fotplåt, en gavelstolpe med ett 20 mm spelrum) genom stängernas egna ändregler.

![Ett takfotsförband](shots/steel-nodes-eaves.webp)

![En fast inspänd pelarfot med bockade förankringsbultar](shots/steel-nodes-base.webp)

Markera ett förband för att se det i Egenskaper: de stänger det förenar, varje parameter så som den är just nu (ett mått valt efter profilen visas som sådant), och dess delar: plåtar, bultar och förankringsbultar per storlek och kvalitet, svetsarna per a-mått med deras längd, dess vikt, samt den grundplatta förankringsbultarna går ner i. En parameter som ändras där gäller bara för det förbandet, och en ombyggd hall behåller den. **Redigera hall…** öppnar dess hall.

![Ett förband i Egenskaper](shots/steel-nodes-props.webp)

Stänger ritade för hand får sina förband via **Stål → Hitta förband**: en pelarfot under varje vertikal stång, ett takfotsförband där en stång är inpassad mot en pelare, ett gavelstolpsförband där en stolpe är inpassad under en stång, ett nockförband där två stänger är gerade mot varandra, en skarv där två löper i linje ände mot ände; för de markerade stängerna, eller hela modellen när inget är markerat. **Stål → Ståldelar** skapar förteckningen över förbandens plåtar, bultar, förankringsbultar och svetsar. Att radera ett förband ger stängerna tillbaka sina ändar; att radera en stång tar dess förband med sig; **Ta bort hall** i konfiguratorn tar bort hallen med dess stänger, förband och axelnät i ett enda steg.

## Sekundärstål

En hall kommer med sitt **sekundärstål** (Stål → Ramhall…, fliken **Sekundärstål**), som byggs med den och på nytt när den ändras, där varje stång behåller sin identitet:

![Fliken Sekundärstål](shots/steel-secondary-hall.webp)

- **Sekundärstål**: på eller av för hela hallen.
- **Takåsar**: deras **Profil** (kallformade Z, C och Σ, U-profil eller lätt I-profil), **Takåsavstånd** längs takfallet, hur långt de löper **Förbi gavlarna**, och deras **Längder**: **en per fack** (ram till ram) eller **kontinuerlig** (hallens längd). De står på takbalkarnas ovankant, med livet vinkelrätt mot taket, från 150 mm innanför pelarnas yta till 200 mm före nocken, i så många rader som avståndet kräver.
- **Väggreglar**: deras **Profil** och **Väggregelavstånd**, från **Första regel vid** upp till under takfoten, en per fack på pelarnas yttersida, med livet horisontellt och skänklarna nedåt; på gavlarna från stolpe till stolpe (eller pelare till pelare i en gavelram), så högt upp som takbalken ovanför dem tillåter. En **Takfotsbalk** tar överkanten av långväggarna (med sin egen **Profil**), med reglarna ett regelavstånd under den.
- **Vindstag**: de **Fack med vindstag** (deras nummer, från det första), stagens **Profil** (rundstål från Ø16 till Ø30, vinkelprofiler eller rör), och var: **I taket** (ett X i takets plan, under takbalkarnas övre fläns, i fält ungefär lika långa som facket) och **I långväggarna** (ett X i väggarnas plan genom pelarnas axlar, från första väggregelns höjd upp till under vouten).
- **Trycksträvor (gaffelstag)**: från varannan takås och väggregel ner till takbalkens undre fläns och pelarens inre fläns, på endera sidan, fria från vouterna.

![Sekundärstålet i 3D](shots/steel-secondary-3d.webp)

Varje takås och väggregel vilar på en **vinkelkonsol** på varje takbalk, pelare eller stolpe den korsar: en plåt svetsad mot stångens yta, intill takåsens liv (utanför en C-profils, på den sida av en Z-profil som vetter bort från dess undre fläns), bultad genom livet, två bultar per åsände (M12 på en ås upp till 250 mm hög, M16 över). En hörnstolpe som är smalare än pelarna får en högre konsol, upp till väggregeln. Varje X sitter på **knutplåtar** svetsade mot takbalkarnas eller pelarnas liv, en diagonal på vardera sidan; en vinkelprofil eller ett rör bultas fast med två bultar, och ett rundståls gängade ände tar sin mutter. En trycksträva bultas i båda ändar. De är förband precis som ramarnas: markera ett för att se dess plåt och bultar i Egenskaper, och ändra dem där. Konfiguratorns sammanställning räknar och väger takåsar, väggreglar, takfotsbalk, vindstag och trycksträvor; förteckningen **Ståldelar** innehåller deras konsoler, knutplåtar och bultar.

![En takås på sin konsol, en trycksträva under den](shots/steel-secondary-cleat.webp)

![Takets vindstag på sina knutplåtar](shots/steel-secondary-bracing.webp)

## Förteckningar och ritningar

**Stål → Stålstänger** skapar listan över projektets stål: stängerna, samt balkarna och pelarna av stålprofil, per hall (de utan hall sist), varje **Littera** för stänger av samma slag med lika profil, längd och ändkapningar (C pelare, R takbalkar, GP gavelstolpar, P takåsar, SR väggreglar, EB takfotsbalkar, B vindstag, FB trycksträvor, M övriga stänger, BM balkar), numrerade från den tyngsta profilen och den längsta. En rad anger **Profil**, **Längd**, **Startkapning** och **Slutkapning** (hur långt ändens plan vrids från rät vinkel, samt ett urtag: kaplistans vinklar), **Antal**, vikt per meter, **Styck** och totalt, samt yta att **Måla**; en summa under varje hall, och en för allt. **Ståldelar** listar förbandens plåtar, bultar, förankringsbultar och svetsar, samt konsoler och knutplåtar.

![Förteckningen Stålstänger](shots/steel-members.webp)

**Stål → Förankringsplan** ritar hallens pelarfötter för grundläggningen: en plan av hallens våningsplan i 1:50, skuren strax ovanför fotplåtarna, med varje förankringsbult inringad, dess avstånd till axelnätets axel (± när bultarna står symmetriskt kring den), varje fot märkt med sin typ (**B1**, **B2**…: samma plåt, förankringsbultar, kvalitet och undergjutning), axelnätets fack och spännvidd, samt typtabellen bredvid hallen: antal, typ, plåt, förankringsbultar (antal, storlek, form), kvalitet och undergjutning. **Stål → Ramsektion** ritar en ram (den typiska, eller ramen för den markerade stången) sedd längs hallen i 1:50, med spännvidd, takfotshöjd och nockhöjd. Båda är vyer av hallen (begärs de igen öppnas samma vy) och läggs på ritningsblad som vilken vy som helst; de följer hallen när den ändras.

![En förankringsplan](shots/steel-anchor-plan.webp)

![En ramsektion](shots/steel-frame-view.webp)

## Fackverksbalkar

**Stål → Fackverksbalk** placerar en lätt fackverksbalk mellan två punkter: ett lätt fackverk av två flänsar förenade med livstänger, så som stålplåtstak och lättbjälklag bärs. Liksom stången ligger den på våningsplanets ovansida, dess **axel är fackverksbalkens övre (upplags-)linje**, och ett klick och ett andra klick skapar en balk; verktyget upprepar sig. Typen väljs i Egenskaper före första klicket.

![En fackverksbalk i 3D](shots/steel-joists.webp)

![En fackverksbalk i Egenskaper](shots/steel-joist-props.webp)

En fackverksbalks **typ** innehåller dess regler, och egenskapspanelen redigerar dem som fält när du markerar typen (**Redigera typen** i balkens eget avsnitt, eller fliken **Bibliotek**):

- **Höjd**, samt **mellanrummet** mellan flänsarnas vinkelstål;
- **överflänsen** och **underflänsen**: vardera ett par vinkelstål (skänkel, höjd, tjocklek), med flänsen vänd uppåt eller nedåt, överflänsens **sänkning** under axeln och underflänsens **indragning** från ändarna;
- **upplagsändarna**: **upplagshöjd** och **upplagslängd**;
- **liven**: **stång** (rundstål), **vinkel** (vinkelstål) eller **linjer** (liven ritade enbart som sina axlar, utan kropp, så som fackverksfamiljer ritas i Revit), deras dimension och tjocklek, sicksackmönstrets **fältlängd** och om det har **vertikaler**.

**Ny typ från förval** i verktygets egenskaper skapar en typ från ett förval: **OWJ 300**, **OWJ 400** (standard), **OWJ 500** eller **OWJ 600**. Förvalen är Lapins egna runda dimensioner och **vägledande**: dina egna normer och tillverkarens tabeller avgör dimensionerna. Markera en fackverksbalk så visar dess avsnitt dess typ, höjd, flänsar (exempelvis *2L 40×40×4*) och liv; **Ange typ** ändrar typen på det som är markerat. Dra i dess två ändar i plan för att flytta dem; en längdändring ritar liven på nytt enligt typens mönster.

I plan ritas en fackverksbalk som en **enkel linje längs sin axel med typens namn över mitten**, så som sådana balkar ritas på en konstruktionsplan; i 3D har den sina flänsar, upplag och liv. Dess mängder anger längd, nettovolym och nettovikt (**Qto_BeamBaseQuantities**) samt höjd, antal livstänger och livlängd (**Lapin_JoistQuantities**).

### Fackverksbalkar från andra program

En **Speckle**-mottagning och en **IFC**-import av en fackverksbalk uppbyggd av trianglar gör om en *K-Series* eller *LH-Series Bar Joist* från Revit (eller valfri balk vars familj, typ eller namn säger joist, eller en typ namngiven som *16K2* eller *18LH04*) till en nativ fackverksbalk när dess kropp består av två par raka flänsar av vinkelstål. Liven är de linjer Revit skickade bredvid den, bevarade så som de kom (balkens avsnitt säger **Liv så som den importerade filen ritade dem**; **Återskapa liv** ersätter dem med typens eget mönster). Som för varje igenkänt element måste den nativa fackverksbalken stämma med den mottagna kroppen inom 1 mm eller 0,5 %; en balk som avviker mer förblir en referens. Se [Ta emot från Speckle](import-export.md#receiving-from-speckle).

## IFC och mängder

En stång exporteras som en **IfcMember** med sin **IfcMemberType**. Dess kropp skrivs ut så som andra program skriver stål (Tekla, Advance Steel, Revit): dess tvärsnitt **extruderat** (IfcExtrudedAreaSolid), **beskuret** av ändarnas plan (IfcBooleanClippingResult med IfcHalfSpaceSolid), och varje urtag som ett **IfcOpeningElement** som tar bort det. En stålbalk eller stålpelare med ändar skrivs på samma sätt. En avsmalnande stång skrivs som en **avsmalnande extrudering** (IfcExtrudedAreaSolidTapered): dess tvärsnitt vid start och dess tvärsnitt vid slut, vart och ett med sin höjd, med slutprofilen förskjuten så att den raka sidan förblir rak. Dess avsmalning lagras också i `Lapin_Intent`, så Lapin läser in den igen som samma avsmalnande stång, och Lapin läser andra programs avsmalnande extruderingar med deras verkliga form. Varje stångs mängder anger dess längd mellan kapningarna, tvärsnittsarea, volym och nettovikt (7850 kg/m³).

En hall exporteras som ett **IfcBuildingSystem** (LOADBEARING) som dess stänger och förband tillhör: dess takåsar **IfcMember** PURLIN, dess vindstag och trycksträvor BRACE, dess väggreglar och takfotsbalk USERDEFINED (**Side rail**, **Eaves beam**); dess specifikation som egenskapsuppsättningen `Lapin_SteelHall`, med sitt eget **IfcGrid**. En takbalk med vouter är en **IfcElementAssembly** av takbalken och dess vouter: en vout kapad ur profilen är en **IfcMember**, en svetsad av plåtar två **IfcPlate**, var och en svept (IfcExtrudedAreaSolid). Vouterna utelämnas ur takbalkens egna mängder; konfiguratorns sammanställning väger dem.

Ett förband exporteras som en **IfcElementAssembly** av sina plåtar (**IfcPlate**), bultar (**IfcMechanicalFastener** BOLT), förankringsbultar (ANCHORBOLT) och ankarbrickor (**IfcDiscreteAccessory** ANCHORPLATE), var och en med sin storlek och kvalitet i `Lapin_SteelPart`; det realiserar förbindelsen mellan stängerna det förenar (**IfcRelConnectsWithRealizingElements**; en pelarfot mellan grundplattan och dess pelare). Svetsarna sparas som data, inte som kroppar.

De bultkvaliteter ett förband kan använda är projektets **Bultar**-regler: se [Regler](rules.md).

En fackverksbalk exporteras som en **IfcBeam** med den fördefinierade typen **JOIST** och sin **IfcBeamType** JOIST, ett enda element så som balktillverkarna levererar den (dess flänsar, upplagsändar och liv utgör en gemensam kropp, inte separata stänger).
