---
title: Archicad
order: 128
summary: Hent modellen fra en kørende Archicad ind i Lapin via det gratis Tapir-tilføjelsesprogram – som native elementer, hvor Lapin genskaber Archicads egne legemer, og som referencer for resten – og send Archicads IFC til dit projekts Atrium-server.
---

**Filer → Samarbejd → Archicad: Modtag…** henter elementerne fra en Archicad, der kører på den samme computer, direkte ind i projektet uden nogen IFC-fil imellem. **Hent seneste fra Archicad** henter derefter kun det, der er ændret i Archicad siden sidst, og statuslinjen fortæller, hvornår den er ændret. **Archicad: Send til Atrium…** får Archicad til at gemme en IFC og lægger den på projektets server som en referencemodel. Begge findes i desktop-appen, ikke i Lapin til browseren, og begge kræver, at Archicad kører. **Filer → Importér → Archicad-biblioteksobjekt…** kræver ikke Archicad: den læser biblioteksobjekter (`.gsm`) og gør deres døre, vinduer, søjler og bjælker til projektets typer ([Biblioteksobjekter](#library-parts)).

## Opsætning

Lapin taler med Archicad gennem **Tapir**, et gratis tilføjelsesprogram (MIT-licens), der tilføjer kommandoer til Archicads eget JSON-API.

1. Hent Tapir fra dets [udgivelsesside](https://github.com/ENZYME-APD/tapir-archicad-automation/releases): version 2.0 eller nyere til din Archicad (25 til 30) på Mac eller Windows. Installér det som beskrevet på siden.
2. Åbn Archicad med det projekt, du vil hente.
3. Vælg **Filer → Samarbejd → Archicad: Modtag…** i Lapin. Lapin leder efter Archicad-instanser på portene 19723 til 19744 (en anden Archicad tager den næste port) og lister hver enkelt med dens projekt, version og port.

En Archicad uden Tapir eller med en for gammel version vises med det, der er galt, og kan ikke modtage fra, før det er rettet. Hvis ingen bliver fundet, siger dialogen det og linker til denne side.

## Modtag

Vælg Archicad-instansen, så læser dialogen dens model og fortæller, hvad en modtagelse vil gøre: elementerne efter type, etagerne, hvor mange der vil blive tilføjet, opdateret eller fjernet, og hvad der udelades. Vælg derefter:

- **Etager**: **Opret de manglende etager** (standard) opretter en Lapin-etage for hver Archicad-etage, projektet mangler, og lægger hvert element på sin egen; **Kun projektets etager** lægger alt på de etager, projektet allerede har.
- **Origo**: **Archicads projektorigo** (standard) eller **Archicads målepunkt (Survey Point)**, hvor koordinaterne starter.
- **Genkend elementer** (slået til som standard): vægge (også buede og skrå), dæk, tage, søjler, bjælker, åbninger og zoner bliver til native Lapin-elementer, hvor de matcher Archicads eget 3D-legeme inden for 1 mm eller 0,5 %; resten kommer ind som referencer. Slå den fra for at modtage alt som referencer.
- **Georeferér projektet fra Archicads placering** (slået til som standard): se [Georeferering](#georeferencing).
- **Tegn Archicads 2D på hver etages plan** (slået til som standard): se [2D-tegningen](#the-2d-drawing).
- **Modtag som kopi**, som kun vises, når Archicad-modellen selv er sendt fra dette projekt: elementerne kommer ind med deres egne id'er ved siden af de elementer, der allerede er her, som aldrig røres.

**Modtag** kører som ét fortrydelsestrin, med sin statuslinje og en Annullér-knap. Rapporten fortæller, hvor mange elementer der kom ind som native og hvor mange som referencer, hvad der blev tilføjet, opdateret, uændret og fjernet, hvilke etager der blev oprettet, og hvorfor elementer forblev referencer (f.eks. en væg, Lapin ikke kunne genskabe inden for tolerancen).

For at beholde den modtagne model på serveren: modtag den, og vælg derefter **Filer → Samarbejd → Gem til server**.

### Projektinformationen

En modtagelse læser også Archicads **Project Info** (File → Info → Project Info…) og lægger den i Lapins projektinformation (**Manage → Projektinformation…**) i samme fortrydelsestrin:

- Et **tomt** felt i projektet udfyldes: projektets navn fra *Project Name*, dets nummer fra *Project Number* (ellers *Project Code*, ellers *Project ID*), fasen fra *Project Status*, når den er en af Lapins faser (DTAC, PT…; ellers er det fasenavnet), bygherren og dennes adresse, grundens adresse (den fulde adresse, ellers dens linjer, by, amt/region, postnummer og land sat sammen), rådgiveren (Archicads *Company*) med adresse, registreringsnummer, telefon og e-mail, projektlederen (firmaets kontaktperson) og hvem der tegnede det (*CAD Technician*).
- Et felt, projektet **allerede har** med en anden værdi, **overskrives aldrig**. Rapporten lister det med begge værdier (I Lapin, I Archicad); sæt flueben ved dem, der skal overtages, og klik på **Overtag de markerede værdier** (ét fortrydelsestrin mere).
- Det, Archicad angiver, som intet felt optager (projektets beskrivelse, nøgleord, grundens navn, egne autotekster…), opbevares separat og skrivebeskyttet: Projektinformation viser det under **Fra Archicad**. Det erstattes ved hver modtagelse.

Før du modtager, siger dialogen, hvor mange felter Archicad vil udfylde, og hvor mange der afviger. Hvis Archicad har en dialog åben (for eksempel dialogen Project Info), svarer Archicad ikke, før den lukkes: Lapin siger, at Archicad er optaget, og hvilken dialog der er åben; luk den og prøv igen.

Lapin og Atrium Server mapper Archicads felter med den samme tabel, så en værdi lander under det samme felt på begge sider.

### Georeferering

Når projektet endnu ikke har en georeferering (**Manage → Placering**), overtager en modtagelse Archicads placering (Options → Project Preferences → Location Settings i Archicad):

- Archicads **Survey Point**, når det er sat (kortkoordinater eller et navngivet koordinatsystem), binder projektet til kortet: øst- og nordkoordinater samt kote, koordinatsystemet når Lapin kender det (Stereo 70, UTM, Lambert-93…; et andet beholder koordinaterne uden system, og rapporten siger det), og vinklen mellem projektets X-akse og kortet som vinklen til geografisk nord. Et Survey Point drejet i forhold til projektorigo tages med sin drejning.
- Ellers placerer Archicads **længde- og breddegrad** projektets basispunkt.
- Archicads **urørte standard** overtages aldrig: et nyt Archicad-projekt står i Budapest (længdegrad 19,05477, breddegrad 47,5597) med sit Survey Point i origo og intet koordinatsystem, hvilket intet siger om din model.

Et projekt, der allerede er georefereret, beholder sin egen placering. Dialogen siger før modtagelsen, hvad den vil gøre med Archicads placering; fjern fluebenet ved **Georeferér projektet fra Archicads placering** for at lade projektets placering være i fred. **Origo: Archicads målepunkt (Survey Point)** flytter kun modellen til Survey Point, når det ikke er drejet; ved et drejet Survey Point skal du modtage fra projektorigo (projektets placering bærer så drejningen).

### Hvad der bliver nativt

- **Vægge**: lige vægge, både simple og sammensatte; **buede** vægge (på deres bue, med Lapins akse som den koncentriske bue gennem kernens midte) og **skrå** vægge (hældende som deres legeme), når de ikke har døre eller vinduer. En væg, som Archicad **tilskærer under et tag**, beholder sin top, som Archicads legeme har den: dens egne topplaner, hældende langs med den (en gavl) eller på tværs (under et udhæng), hvor hvert lag i en sammensat væg ligger under sit eget og skæres gennem sin tykkelse, som Archicad skærer det; den beholder sin højde, og planerne skærer det bort, der rager over dem. Vægge kommer ind **samlet, hvor de mødes**, som Archicad efterlader dem: en væg stødt op mod en andens flade samles med den, så hvert lag ender, hvor samlingen skærer hele væggen (Archicads egne legemer ender således vinkelret mod den anden vægs flade), og vægge tegnet ende mod ende i et hjørne samles, som Archicad vender hjørnet (den ene løber videre til hjørnet, den anden stopper ved dens flade); en sammensat væg tegnet ende mod ende, hvis lag Archicad vender hvert på sin måde (murstenen ud til hjørnet, pudsen kort før), beholder hvert lags ender, som Archicads legeme har dem, uden en samling. En buet væg sammenlignes med Archicads legeme som to facetteringer af én bue: Archicad tegner buen i flade facetter, Lapin i sine egne finere facetter, og kontrollen tager højde for, hvor meget facetterne i Archicads legeme afviger fra buen (et legeme, der ikke følger buen, får ingen tolerance). En væg, der hælder forskelligt på sine to sider (Archicads Trapez-profil), en polygonal væg eller en kompleks-profilvæg forbliver en reference. En sammensat væg bliver til en vægtype med sine lag. Typen beholder den sammensatte vægs Archicad-GUID: en senere modtagelse finder den ved det, og når den sammensatte væg er ændret i Archicad (dens lag, deres materialer, dens navn), opdateres typen på stedet, og dens vægge genopbygges på den og måles igen, i stedet for at der oprettes endnu en type. Et byggemateriale omdøbt i Archicad omdøber sit Lapin-materiale på samme måde.
- **Dæk**: med deres huller; et sammensat dæk bliver til en dæktype. Hvor vægge står i et dæk, skærer den højeste byggemateriale-prioritet den lavere, som i Archicad: et dæk, hvis øverste lag rangerer under væggenes materialer (en gulvbelægning under mursten), skæres af de vægge, der står i det.
- **Tage**: et flersidet tag i ét niveau bliver til et Lapin-tag: dets hovedpolygon er tagets omrids, hver kants hældning og udhæng sin egen (en tagfod eller en gavl), tagfoden skåret lodret eller vinkelret på hældningen, som Archicads kanter er (Vertical eller Perpendicular), dets lag dets egne, uden spær, tagrender eller snefang (intet som Archicad ikke tegnede). Et enkeltsidet tag bliver til et pulttag, når dets lave kant løber langs dets omdrejningslinje. Et tag i flere niveauer, med huller eller buede kanter, eller med en kant skåret i en anden vinkel, forbliver en reference.
- **Søjler og bjælker** med rektangulært eller rundt tværsnit (en bjælke løber gennem søjlerne, som Archicads gør). En med et profil eller flere segmenter læses fra sit legeme og bliver nativ, når Lapin har dens profil.
- **Døre og vinduer**: deres åbninger bliver native i deres værtsvægge, i deres brystningshøjde over væggens bund, som Archicad måler den, uanset hvad brystning eller overkant er knyttet til (et vindue i en væg sat under sin etage står, hvor Archicad viser det), og lige så dybe som Archicads hul: en dør på færdigt gulv i en skillevæg, der står i dækket, har sit hul helt ned til skillevæggens bund, som Archicad skærer det. Selve døren eller vinduet læses fra sit legeme: Lapin finder dens karm, dens ramme eller dørblad og dens glas og laver en dør eller et vindue fra sin egen konfigurator, der åbner som biblioteksobjektets parametre siger (sidehængt, dreje-kip, fast, tophængt…, med sin slagretning og sit greb; Archicads GDL-parametre bevares blandt dens egenskaber), med samme karm (bredde, dybde, hvor langt inde fra væggens flade), rammen stående hvor Archicads gør (forskudt fra karmens midte og ud over dens kant, hvis Archicads er det), samme glas og uden greb, hvis legemet ikke har et. Det bliver nativt, når hver af disse dele står inden for 1 mm af Archicads; de finere profiler kan afvige, og modtagelsesrapporten siger, hvor meget volumenet afviger. En dørs foring gennem væggen, dens indfatninger på begge sider og en glasfyldning sat længere ind forneden end i siderne kommer også med, og det samme gør et vindues bundstykker ude og inde (så tykke og så lave som Archicads), indfatninger på sider og overkant kun dér, hvor Archicad ikke har nogen del under vinduet, et dørbundstykke med dørbladet stående på det, og plader skudt eller foldet op ved siden af et vindue på facaden (Lapins skodder, af brædder, så brede og så høje som Archicads). Et grebs roset på den fjerne side er beslag, ikke en indfatning. Hvor en del ikke er en, Lapin laver, forbliver døren eller vinduet en reference i sin native åbning, og rapporten navngiver delen.
- **Objekter** og **lamper** (møbler, inventar, udstyr, lysarmaturer): hvert bliver til et stykke af Lapins egne møbler, lavet ud fra sit legeme: en møbelmodel i projektets eget bibliotek (listet sammen med dine modeller), en møbeltype af den i dens størrelse, og møblet dér hvor Archicad har det, drejet som det er, i sin højde. Objekter fra ét biblioteksobjekt med samme form deler én model og én type. De flyttes, kopieres og skifter type som ethvert andet møbel, og en IFC-eksport skriver dem som Archicads IFC-klasse (IfcFurnishingElement, eller hvilken klasse Archicad nu giver det; en lampe som IfcLightFixture). Et produkt uden møbelmodul beholder dem som referencer.
- **Morphs** (lukkede): hver bliver til et af dine egne Studio-legemer: en almindelig kasse, der står lodret, som Studios kasse (dens bredde, længde, højde og drejning kan redigeres som enhver kasse), en ekstrudering (et L, en ramme med hul, en skrå stang, et liggende prisme eller et med ensartet koniske sider) som Studios ekstrudering, hvor dens omrids og huller tegnes på et vandret plan for sig med navnet "Sketches – <etage>" (under Referenceplaner), når den står lodret, og ellers på et plan vinkelret på den med navnet "Sketch – <navn>" (redigér dem dér, samt dens dybde og konicitet, som ved enhver ekstrudering), en form drejet om en akse, lodret eller skrå, en hel omgang eller en del af en (en vase, en kegle, en buet bænk), som Studios omdrejning med den vinkel, hvor dens profil og akse tegnes på et plan gennem aksen med navnet "Sketch – <navn>" (Lapin drejer den glat, så en med få facetter, hvis volumen afviger med mere end 0,5 %, forbliver en reference), enhver anden form som et legeme af sin krop, som Studios trin, booleske operationer og skub/træk derefter kan redigere. Den beholder Archicads byggemateriale og IFC-klasse og bliver nativ, når den står inden for 1 mm af Archicads legeme. Kræver Studio-modulet.
- **Facadeglasvægge** (lige og lodrette): Lapins facadeglasvæg med Archicads gitter (de linjer, dens rammer står på), et profil for dens randrammer, dens poster og dens sprosser (hver så bred og dyb som Archicads og placeret lige så langt fra panelerne), samt dens paneler så tykke og gående lige så langt ind i rammerne. Den bliver nativ, når dens paneler og rammer står inden for 1 mm af Archicads; hvordan delene mødes i et kryds, er hvert programs egen måde.
- **Trapper** (lige, ét løb, med en betonplade under sig): Lapins betontrappe med Archicads stigninger, grund, bredde, højde og plade, beklædt som Archicads: trinflader med trinforkant, stødtrin, mørtellaget mellem dem og betonen samt et sidste trin ved øverste gulv. Den bliver nativ, når dens plade, dens trinflader og dens stødtrin hver står inden for 1 mm af Archicads, i samme antal som Archicads.
- **Zoner** bliver til rum.
- **Rækværk** (lige, ét segment, stående på gulvet): Lapins rækværk bygget af Archicads dele: dets håndliste øverst, gribeliste (ved siden af, på konsoller) og bundskinne med deres mål og højder, skinnerne løbende forbi enderne som Archicads gør, stolper og balustre så tykke og med samme afstand. Det bliver nativt, når hver slags del står inden for 1 mm af Archicads, med samme antal stolper og balustre som Archicads; konsollerne er Lapins egne.
- Alt andet kommer ind som referencer med Archicads overflader som materialer.

Hvor Lapins skæringsrækkefølge tager mere ud af et element, end Archicad gør (et tag rangeret over vægge tager de lag, som Archicad lader løbe op i det), måles elementet op imod Archicads legeme skåret på samme måde, så modellen kun tæller det, de to deler, én gang – i det højest rangerede.

En væg, et dæk, en søjle, en bjælke eller et tag, der forbliver en reference, **skærer de native elementer, det overlapper, som dets Archicad-legeme står**. Archicad afgør, hvor dets elementer mødes, lag for lag efter prioriteterne for deres byggematerialer, så dets legemer aldrig overlapper: et fundament, der skærer en vægs isolering ned til sig, eller et dæk, der skærer toppen af en vægs mursten, gør det samme mod den native væg i Lapin, selv mens fundamentet eller dækket selv stadig er Archicads. Elementer, der kan skære vægge (tage, dæk, bjælker, søjler), måles først, så en væg måles, som den står imellem dem; et element målt før noget, det er samlet med eller overlapper, faldt tilbage til en reference, måles igen, så det, rapporten kalder nativt, også er nativt i den modtagne model. Objekter, trapper, døre og vinduer skærer intet. Mellem native elementer skærer Lapin **efter lag** med **Archicads byggematerialeprioriteter** (en modtagelse kopierer dem ind i **Manage → Projektindstillinger… → Skæringsrækkefølge** og slår **Skær efter lag** til): et dæks beton skærer en vægs fod, og væggen skærer dækkets afretningslag og gulvbelægning, hvert lag som Archicad skærer det. En væg, der løber videre ind i et møde i Archicad (gennem den anden væg eller ind i dens hjørne), løber også videre i Lapin, idet dens ender læses fra dens legeme i hver højde, og de andre elementer tager fra den, hvad Archicad tager; når en væg, den var samlet med, forbliver Archicads, går dens ende tilbage til, hvor dens eget legeme ender.

Elementerne beholder **Archicads egne IFC-id'er** som deres GlobalIds, så det er de samme id'er som i Archicads IFC-eksport. Modtager du igen, forbliver det, der ikke ændrede sig, som det er, det ændrede opdateres på stedet (det beholder sit GlobalId og måles igen), og det, der er forsvundet fra Archicad, fjernes. Hvert element beholder sin Archicad-GUID, sit lag og sit ID i egenskabssættet **Archicad**, Archicads egne egenskaber i sæt navngivet som deres grupper, de IFC-egenskabssæt Archicad mapper til det under deres IFC-navne samt sin klassifikation.

### 2D-tegningen

Med **Tegn Archicads 2D på hver etages plan** afkrydset bliver Archicads 2D-elementer til Lapins egen 2D-tegning på deres etages plan, lige så redigerbare som alt andet tegnet i Lapin:

| Archicad | Lapin |
|---|---|
| Linje, polylinje, bue, cirkel, ellipse | linje, polylinje (dens buede segmenter som buer), bue, cirkel, ellipse |
| Fill (skravering) | en skravering med projektets nærmeste mønster efter fillens navn (mursten, beton, isolering, jord…; en massiv fill som massiv; ellers 45°-linjer), med kontur når Archicad tegner en |
| Tekst | en tekst med sin højde på papiret og sin justering bevaret |
| Etiket med en tekst | dens tekst og dens henvisningslinje |
| Lineært mål | et mål gennem dets målepunkter |

Hvert element beholder sin **pens farve og bredde** samt sin **linjetype** (den nærmeste af Lapins: fuldt optrukket, stiplet, prikket, streg-prik). Archicads **lag** bliver til tegnelag med samme navne, og hvert element beholder sit Archicad-lag i sine egenskaber. Splines (Tapir giver deres punkter, ikke den kurve Archicad tegner gennem dem), symboletiketter samt radial-, vinkel- og kotemål udelades og tælles op i rapporten. Hent seneste fra Archicad opdaterer også 2D'en på stedet via dens Archicad-GUID og fjerner det, der blev slettet.

## Hent seneste fra Archicad

Efter en modtagelse gemmer Lapin et mærke over Archicads tilstand sammen med projektet (i dets historik, aldrig i modellen eller i et commit). **Filer → Samarbejd → Hent seneste fra Archicad** spørger Archicad, hvad der er ændret siden det mærke, og læser kun de elementer, der er oprettet eller ændret siden da (sammen med en vægs døre og vinduer og en dørs eller et vindues væg), fjerner dem, der er slettet i Archicad, og opdaterer resten på stedet med bevarede GlobalIds, målt efter samme nøjagtighedskrav som ved en modtagelse. Det er ét fortrydelsestrin. Elementer, der ikke ændrede sig, røres ikke. Flytter du en væg i Archicad, ændres de vægge, der er samlet med den, og vinduerne i den som regel også; Lapin læser dem igen og lader dem være, som de er, når intet i dem har ændret sig.

Hent seneste læser hele modellen og sammenligner hvert element i stedet, når den ikke kan spørge, hvad der ændrede sig: hvis Archicad blev genstartet, eller projektet blev lukket og åbnet igen (Archicad glemmer så sine mærker), hvis modellen blev modtaget før denne version, eller hvis projektet her ændrede sig siden (fortrydelse af en modtagelse eller af en opdatering). Hvis det åbne Archicad-projekt ikke er det modtagne (ingen af dets elementer findes dér), afvises det med besked om det: åbn det rigtige projekt i Archicad, eller modtag dette som en kopi.

Mens projektet er koblet til en Archicad-model og vinduet er synligt, spørger statuslinjen hvert 10. sekund Archicad, om modellen har ændret sig, uden at læse nogen elementer, og viser **Archicad-model ændret (N)**, når den har (N elementer oprettet, ændret eller slettet). Et klik på den kører Hent seneste fra Archicad. Der vises intet, mens Archicad er lukket eller optaget af en dialog, eller mens en modtagelse eller opdatering kører.

## Send til Atrium

**Archicad: Send til Atrium…** kræver, at projektet er forbundet til en server, og at du er logget ind på den (**Filer → Samarbejd…**). Vælg Archicad-instansen og:

- **IFC-oversætteren**, en af Archicads egne (den, der er lavet til forhåndsvisning, foreslås først);
- modellens **titel** (som standard Archicad-projektets navn);
- **mappen** på serveren, som standard referencemodellernes mappe;
- **disciplinen**, hvis du vil angive en;
- **filnavnet**.

Lapin får Archicad til at gemme IFC'en med oversætteren, lægger filen i projektets lager på serveren, opretter dens referencedokument dér (en model, modtaget) og opdaterer projektets register over referencedokumenter. Med **Foreslå også projektinformationen** (slået til som standard) sendes Archicads Project Info derefter til serveren som et **forslag** til projektets information: en ejer anvender det, helt eller delvist, under **Udgivelse → Projektinformation** ([CDE-server](cde-server.md#project-information)); intet på serveren ændres før da. Når Archicad ikke angiver noget, som serveren mangler, foreslås intet. Dialogen fortæller hvert trin og til sidst, hvor modellen ligger. En udgave af Archicad, der ikke kan gemme (en demo- eller uddannelsesudgave kan afvise; Archicad 29's demo gemte dog IFC, da dette blev testet), giver Archicads egen fejlmeddelelse, og dialogen tilbyder den anden vej: modtag modellen, og vælg derefter **Filer → Samarbejd → Gem til server**.

## Biblioteksobjekter

**Filer → Importér → Archicad-biblioteksobjekt…** læser ét eller flere Archicad-biblioteksobjekter (`.gsm`, som Archicad gemmer dem eller en producent udgiver dem) uden Archicad og viser, hvad hvert enkelt vil blive til i Lapin:

- en **dør** eller et **vindue** bliver til en dør- eller vinduestype i Lapins konfigurator: dens bredde (A) og højde (B), karmens bredde og dybde, rammens mål, dørbladets tykkelse og glasset, læst fra objektets parametre via navnetabellen (nedenfor); det åbner som objektets åbningstype angiver (Graphisofts Side Hung, Top Hung, Tilt-Turn…, og åbningssiden), uden greb når objektet ikke har noget;
- en **søjle** eller **bjælke** bliver til en søjle- eller bjælketype: af det katalogprofil, objektet navngiver (IPE 300, HEA 200…), eller ellers af dets mål (en søjle A × B, en bjælke B × ZZYZX). Et profil, Lapins katalog ikke har, springes over og nævnes;
- et **objekt** (møbler, udstyr), en makro, en etiket eller en markør listes med grunden til, at det ikke laves: et objekts legeme tegnes af dets GDL 3D-script, som Lapin ikke afvikler. Dets elementer kommer ind med Archicads egne legemer, når du modtager modellen fra Archicad eller via IFC.

![Dialogen Archicad-biblioteksobjekter: et vindue, en dør, en søjle og en bjælke der bliver til Lapin-typer, en stol listet med begrundelse, og vinduets formler i Lapins sprog](shots/archicad-library-parts.webp)

Klik på et objekt for at se dets formler: de parametre, som dets master- og parameterscripts beregner (`PARAMETERS clearWidth = A - 2 * gs_frame_width`), hver udtrykt i Lapins formelsprog, når det kan siges sikkert (aritmetik, sammenligninger, `AND`, `OR`, `NOT`, `IF … THEN … ELSE … ENDIF`, `SIN`, `COS`, `SQRT`, `MIN`, `MAX`, `INT`, `ROUND_INT`…), ellers dets GDL med grunden (det læser en Archicad-global som `WALL_THICKNESS`, spørger Archicad med `REQUEST`, kører i en løkke eller en subrutine eller sætter kun parameteren under en betingelse). **Tilføj biblioteksobjekter…** tilføjer flere; **Indlæs i projektets typer** opretter alle de typer, Lapin kan, i ét fortrydelsestrin. Hver type har objektets synlige parametre (navngivet som i GDL; en tekst med en liste af værdier bliver til en valgliste) med sine formler, så hvis du ændrer karmens bredde på en vinduestype lavet fra et objekt, flytter lysningsbredden sig ligesom i Archicad. Skjulte parametre, Archicads attributnumre (overflader, penne, fills, linjetyper) og arrays udelades og tælles op i dialogen.

**Navnetabellen.** Et biblioteksobjekt tilhører sin producent: Graphisofts karmdybde hedder `gs_frame_thk`, en anden producents hedder måske `FrameDepth`. Lapin læser objekterne gennem en navnetabel, en JSON-fil over de navne, hvert felt kan have, hvor Graphisofts standardbibliotek er indbygget. **Navnetabel…** vælger en tabel af din egen, som læses før Lapins:

```json
{ "format": "lapin-archicad-name-map", "version": 1,
  "joinery": { "frameDepth": ["FrameDepth"], "frameWidth": ["FrameWidth"] },
  "windowOperations": [{ "parameter": "OpenType", "equals": "Kipp", "operation": "bottom-hung" }] }
```

Dens felter: `joinery` (width, height, frameWidth, frameDepth, sashWidth, sashDepth, leafThickness, glassThickness, windowOperation, doorOperation, hand, windowHandle, doorHandle), `column` (width, depth, height, profile, diameter), `beam` (length, width, depth, profile) og regler for åbningen (`windowOperations`, `doorOperations`: en parameter, `equals` eller `contains`, og konfiguratorens åbningsmåde, såsom `side-left`, `tilt-turn-right`, `top-hung`, `swing-left`). Når der modtages fra Archicad, spørger Lapin Tapir om de samme navne.

## Begrænsninger

- Åbne morphs (flader) og skaller forbliver referencer, og det samme gør rækværk i flere segmenter, buede, skrå eller stigende langs en trappe, trapper med flere løb, reposer, svingtrin eller vanger, buede, polygonale og skrå facadeglasvægge samt de døre og vinduer selv, hvis dele Lapins konfigurator ikke laver dér, hvor Archicads står (deres åbninger er native). Se [Hvad der bliver nativt](#what-becomes-native).
- Buede og skrå vægge med døre eller vinduer, vægge der hælder forskelligt på deres to sider (Trapez), polygonale vægge og kompleks-profilvægge samt tage i flere niveauer, med huller eller buede kanter forbliver referencer.
- Af 2D'en udelades splines, symboletiketter samt radial-, vinkel- og kotemål (talt op i rapporten); markører og tegninger modtages ikke.
- Hotlinkede moduler fladgøres: deres elementer kommer ind som projektets egne.
- Modtag, Hent seneste og Send til Atrium kræver, at Archicad kører på samme computer med Tapir installeret; biblioteksobjekter gør ikke.
- Biblioteksobjekter: objekter listes, men laves ikke (Lapin afvikler ikke GDL's scripts); profiler, der ikke findes i Lapins katalog, springes over; ordbøgers standarder læses ikke; objekter gemt inde i et `.pla`-arkiv eller en `.lcf`-container læses ikke (gem dem som `.gsm` først).
- Findes kun i desktop-appen.
