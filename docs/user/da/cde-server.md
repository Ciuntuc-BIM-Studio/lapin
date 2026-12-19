---
title: Arbejde på en CDE-server
order: 126
summary: Log ind på tegnestuens CDE-server (Atrium Server, f.eks. cde.lapinbim.com), klon et projekt, gem dit arbejde til serveren og hent andres, hold bemærkningerne synkroniseret, forbind en AI-klient via serverens adresse eller med et adgangstoken, og administrér konti og projekter som administrator.
---

En CDE-server samler tegnestuens projekter ét sted: hver gemt version med forfatter og note, versioner og udgivelsesmærker, medlemmerne i hvert projekt og deres roller samt de sager (BCF-emner), alle besvarer. Lapin arbejder mod den både fra desktop-appen og fra browseren. Firmaets server ligger på **cde.lapinbim.com**; din tegnestue kan også køre sin egen Atrium Server, som er gratis.

Der er ingen selvoprettelse: serverens administrator opretter din konto og giver dig en første adgangskode, som du ændrer, når du er logget ind.

## Log ind

**I browseren** åbner du serverens adresse. Startskærmen beder om din e-mailadresse og adgangskode. Lukker du fanen, logges du ud; en genindlæsning holder dig logget ind.

**På desktoppen** åbner du **Filer → Samarbejd → Samarbejd…**, vælger **Server**, indtaster serverens adresse og logger ind. Når serveren tilbyder det, åbner **Log ind med browseren** serverens egen loginside i din browser: tjek at adresselinjen viser din server, log ind dér og giv Lapin adgang; adgangskoden skrives på serverens side og når aldrig Lapin, og Lapin fortsætter af sig selv, når browseren vender tilbage (**Annullér** stopper ventetiden). Formularen med e-mail og adgangskode bliver stående ved siden af. Appen gemmer loginnet til næste gang på denne computer, aldrig i projektet.

Når du er logget ind, sætter **Skift adgangskode…** din egen adgangskode; dine øvrige logins afsluttes.

## Projekter og deres sider

I browseren lister startskærmen de projekter, du er medlem af, med din rolle i hvert enkelt:

- en **Læser** ser med, beholder kopier og kommenterer på sager;
- en **Redaktør** gemmer også til serveren og opretter og ændrer sager;
- en **Ejer** kan alt og styrer projektets medlemmer og regler.

En projektside viser historikken for projektets hovedlinje (hvem der gemte, hvornår, med hvilken note samt versionerne og udgivelsesmærkerne lavet fra hvert gem), igangværende grene, **Aktivitet**, **Medlemmer** og **Regler**.

På desktoppen viser Filer → Samarbejd → Samarbejd… fanerne Udgivelse, Aktivitet og Regler for det projekt, filen er forbundet til.

Et **udgivelsesmærke** er en udgivelse lavet med **Manage → Udgiv…** (dens revision, status, container og filer), når den ligger på serveren; den ændrer sig aldrig.

**Aktivitet** lister, nyeste først, alle gem til serveren, versioner og udgivelsesmærker, indsendelser og deres afgørelser samt enhver ændring på en sag: hvem der oprettede den, kommenterede, ændrede status eller tildelte den. **Mere** henter ældre poster.

**Medlemmer**: ejere tilføjer en person, der har en konto på serveren (via e-mailadresse), ændrer en rolle eller fjerner et medlem. Et projekt beholder altid mindst én ejer.

**Regler** (ejere ændrer dem; de øvrige læser dem):

- hvem der gemmer til hovedlinjen: redaktører og ejere, eller kun ejere;
- hvem der opretter udgivelsesmærker direkte: kun ejere, eller redaktører og ejere;
- hvem der godkender indsendelser: kun ejere, eller redaktører og ejere;
- hvem der kommenterer på sager: alle, også læsere, eller redaktører og ejere;
- hvem der lukker en sag: dens forfatter og ejere, eller enhver der må ændre den;
- om **Løst** kræver en kommentar, der forklarer, hvordan den blev løst.

## Klon, gem til server, hent seneste

**Klon for at arbejde** henter projektet med dets historik. I browseren lever kopien i browseren, indtil du gemmer til serveren; på desktoppen lægges den i en ny fil.

**Filer → Samarbejd → Gem til server…** beder om en kort note og sender dit arbejde. Statuslinjen viser **Ikke gemt på serveren**, så længe du har arbejde, som serveren ikke har fået; et klik åbner Gem til server.

**Filer → Samarbejd → Hent seneste fra server** henter de andres gemte arbejde ind i dit projekt i ét fortrydelsestrin.

**Åbn seneste, skrivebeskyttet** (i browseren) åbner det seneste gem for at se på det: intet sendes tilbage til serveren. Hvert gem kan også downloades som en `.lapin`-fil eller som sin IFC-kopi.

## Når to har gemt

Hvis en anden har gemt til serveren, siden du sidst hentede seneste, afvises dit gem, og **Filer → Samarbejd → Samarbejd…** åbner med valgene:

- **Behold mit arbejde som en gren** sender dit arbejde til serveren som en igangværende gren (opkaldt efter dig og datoen) og bringer derefter dit projekt frem til serverens seneste;
- **Kassér mine commits** bringer dit projekt frem til serverens seneste; dine commits bliver i filen som en lokal gren.

## Sager (BCF-bemærkninger)

På et projekt, hvis fjernlager er en CDE-server, viser **Manage → Bemærkninger til modellen…** serverens sager. Bemærkningerne i projektet og sagerne på serveren er de samme emner, holdt synkroniseret via deres GUID; serveren er referencen, og projektet gemmer en kopi til offline-arbejde.

**Synkroniser problemer** (i bemærkningsdialogen) henter det, der er ændret på serveren (i ét fortrydelsestrin), og sender det, du har ændret. I Filer → Samarbejd → Samarbejd… hedder knappen **Synkroniser problemer og dokumenter**: den synkroniserer også projektets [referencedokumenter](reference-documents.md) med serverens (serveren er sandheden, felt for felt, og den sidste, der skriver, vinder; filer over projektets størrelsesgrænse bliver på serveren og hentes, når de åbnes). Gem til server og Hent seneste synkroniserer også sagerne og dokumenterne. En server, der ikke gemmer referencedokumenter, giver besked, og intet andet sker.

- To personer, der ændrer **forskellige felter** på én sag (den ene prioriteten, den anden beskrivelsen), beholder begge deres ændring.
- Når to personer ændrer **det samme felt**, vinder den, der synkroniserer sidst. Aktivitet viser, hvem der ændrede hvad.
- En ny kommentar sendes til serveren før en statusændring, så **Løst** finder den kommentar, der forklarer den.
- En sag, du sletter, slettes på serveren, når din rolle tillader det (ejere); ellers kommer den tilbage ved næste synkronisering.

Det, din rolle ikke tillader, er nedtonet:

- læsere opretter ikke sager; en læser tildelt en sag ændrer kun dens status;
- redaktører ændrer de sager, de selv har oprettet eller er tildelt;
- kun sagens forfatter eller en ejer lukker den (medmindre projektets regler lader enhver, der må ændre den, lukke den);
- kun ejere sletter sager.

De tilbudte typer, statusser, prioriteter og mærkater er projektets egne på serveren, og **Tildelt** lister projektets medlemmer. Når serveren afviser en ændring, siger den hvorfor (for eksempel *Sig hvordan den blev løst: tilføj en kommentar, og sæt derefter Resolved.*): en værdi, din rolle ikke må sætte, kommer tilbage, som serveren har den; en status, der venter på sin kommentar, bliver i dit projekt, indtil du tilføjer kommentaren og synkroniserer igen.

## Udgivelse

På en CDE-server går en udgivelse fra Lapin til serveren på to måder, begge nederst i **Manage → Udgiv…**, under **På CDE-serveren**. I begge tilfælde gemmes projektet til serveren først, så udgivelsen følger med et gem, serveren har; de filer, projektet beholder (PDF'erne, følgebrevet og IFC'en når den beholdes), følger med.

- **Indsend til godkendelse** beder en godkender om at udgive udgivelsen. Den venter i projektets **Indsendelser**, indtil en godkender godkender den (serveren opretter så dens udgivelsesmærke) eller afviser den. Redaktører og ejere indsender.
- **Lav udgivelses-tagget nu** lægger udgivelsesmærket på serveren med det samme, uden godkendelse, hvor projektets regler tillader det (som standard ejere). På en projektmappe er dette den eneste måde.

En WIP-udgivelse bliver i projektet: udgiv til Shared eller Published for at lægge den på serveren.

Når projektet har IDS-filer, kontrolleres de før **Indsend til godkendelse**, og en fejlende specifikation stopper indsendelsen, medmindre du forklarer hvorfor: se [IDS-kontroller](ids.md).

Udgiver du de samme ark igen, oprettes en **ny revision af den samme udgivelse** (Udgiv… foreslår det: **Udgiv som** → *Ny revision af udgivelse #n*, revisionen efter den sidste): indsendelsen og udgivelsesmærket bærer den udgivelses nummer og identitet, `#1 P01`, derefter `#1 P02`. Når den senere revision er udgivet, flytter den tidligere Published-udgave til **Archived**. **Ny udgivelse** giver i stedet dokumenterne et nyt nummer.

Projektsiden (i browseren) og **Filer → Samarbejd → Samarbejd… → Udgivelse** (på desktoppen) har disse faner:

- **Containere**: ISO 19650-containerne. **WIP** lister de igangværende grene; **Fælles** og **Publiceret** lister udgivelsesmærkerne med deres revision, status, dato og hvem der udgav dem (**godkendt**, når den kom gennem køen); en Published-revision går til **Archived**, når den samme udgivelse udgives igen i en senere revision. **Åbn** åbner en revision skrivebeskyttet; **.lapin** og **IFC** downloader den; **filer** lister de udgivne filer, hver til at downloade. En udgivelse af filer indsendt fra disk er markeret **Filer fra disken**: den har ingen egen model, så dens **IFC** er den IFC-fil, den udgav (ingen, hvis den ikke udgav nogen IFC), aldrig projektets model. **Gruppér efter mappe** (når serveren gemmer referencedokumenter) grupperer hver containers poster efter deres rolles mappe: rollen læses fra ISO 19650-navnet (det sjette felt, som i `PRJ-ORG-ZZ-XX-DR-A-0001`) og kobles gennem projektets mappe- og typeindstillinger (Dokumenter → Mapper og typer); en rolle, ingen mappe tager, lander under *Andet*.
- **Dokumenter**: projektets referencedokumenter, direkte på serveren uden at åbne projektet (kun i browseren og kun når serveren gemmer dem). Samme mapper, liste og formular som Manage → Referencedokumenter…: slip filer for at uploade dem, redigér et dokuments felter, vedhæft eller fjern filer, erstat eller træk ét tilbage, sæt flueben i certifikatets tjekliste. En fil læses i baggrunden (dens tekst, en IFC's header): dokumentet siger *Læser filerne…*, indtil det er færdigt. Læsere læser; redaktører tilføjer og ændrer de dokumenter, de selv har tilføjet; ejere ændrer ethvert dokument, sletter et og redigerer mapper og typer. Hvis nogen ændrede dokumentet samtidig, læses det igen, og du laver din ændring igen.
  - **En referencemodel** (en IFC eller en .ifczip fra en rådgiver, normalt af typen *Model*) viser, hvad serveren læste ud af den (dens skema, det program der skrev den, dens IFC-projekt) og, når projektets IDS-regel er slået til, dens **IDS**-optælling; **Vis rapporten** lister hver specifikation, der fejler, med dens elementer. **Åbn i fremviseren** åbner den i browserens 3D, skrivebeskyttet, som sit eget projekt: hvert element som filen har det. **Åbn med projektet** åbner projektets seneste commit skrivebeskyttet og linker modellen ind i det (et skrivebeskyttet link, tegnet i visningerne og i 3D: se [Links](import-export.md#links)). Intet går tilbage til serveren; Gem beholder en kopi på denne computer. Et bånd nederst til venstre navngiver modellen og åbner dens IDS-rapport ved siden af 3D'en; × lukker båndet.
- **Indsendelser**: køen med ventende først (**Vis** vælger de øvrige: godkendt, afvist, trukket tilbage, alle). **Indsend filer…** (redaktører og ejere) lægger et andet programs tegninger og modeller i køen, ligesom Lapins egne udgivelser: **Vælg filer…** vælger PDF'er, DXF'er og IFC'er fra denne computer, derefter **Revision** (P01, C01…), **Container** (Shared eller Published) og dens **Status** (S1–S7, eller A1–A9, B1–B9, CR), **Udgivelsesnummer** (tomt for det næste) og en **Note**; **Indsend til godkendelse** sender dem. Filerne beholder deres navne. Den udgivelse, de bliver til, henviser til projektets seneste commit på serveren, så et projekt kræver ét gem til serveren først. De går gennem de samme kontroller (en PDF's eller DXF's ark, hver fils navn mod navngivningsreglen, IFC'erne gennem projektets IDS-filer, ikke projektets egen model) og den samme godkendelsesport; køen markerer dem **Filer fra disken**. Klik på én for dens commit, dokumenter, filer og **port**: de åbne sager, der stopper den. En sag knyttes til et dokument med referencelinket `lapin-document:<dokumentnavn>`, som Lapin selv sætter: en bemærkning oprettet med et ark forrest knyttes til det arks dokument, og bemærkningsdialogen viser, tilføjer og fjerner en bemærknings dokumenter (se [Projektmappe og udgivelser](cde.md)); Synkronisér sager sender tilknytningerne til serveren. Uden dokumenter stopper enhver åben sag med prioritet Critical den. Klik på en sag i porten for at åbne den i Bemærkninger til modellen (i det åbne projekt her efter Synkronisér sager).
  - **Godkend** (eventuelt med en note) opretter udgivelsesmærket; de løste sager knyttet til indsendelsen lukkes. Mens porten fejler, kan kun en ejer godkende ved at sætte kryds ved **Godkend trods de åbne problemer** og skrive en note: tilsidesættelsen og dens note gemmes.
  - **Afvis** kræver begrundelsen.
  - **Træk tilbage** er forfatterens.
  - Det, som din rolle og projektets regler ikke tillader, er nedtonet; forfatteren godkender ikke sin egen indsendelse (medmindre vedkommende er projektets eneste ejer).
- **Overdragelsesforskel**: vælg to udgivne revisioner, **Sammenlign**: dokumenterne tilføjet, fjernet, ændret (en anden fil) og uændret imellem dem, og hvor mange modeldele der er ændret. **Eksportér til XLSX** skriver afleveringsrapporten med denne diff.
- **Projektinformation** (når serveren gemmer den; se [Projektinformation](#project-information) nedenfor).
- **Dokumentliste** (når serveren kontrollerer dokumenter): projektets dokumentregister. Ejere vælger **Importér et register (CSV eller XLSX)…**: dens første række navngiver kolonnerne, koden (påkrævet: `code`, `document`, `cod`…), titlen, den forventede revision og enhver værdi, som tegningshovedet skal vise (`client`, `beneficiar`…). Fanen viser dokumenterne, hvilke kolonner der blev læst, og **importadvarslerne** (en række uden kode, en kode mødt to gange). Importeres den igen, erstattes den; **Slet** fjerner den. Medlemmer læser den.

**Overdragelsesrapport (XLSX)** skriver en Excel-projektmappe for det åbne projekt her: et **Rapport**-ark (projekt, server, hvornår, af hvem, optællingerne), **Sager** (nummer, titel, type, status, prioritet, tildelt, frist, mærkater, datoer og forfattere, kommentarer), **Kommentarer**, **Journalen** (hver ændring på sagerne på serveren: hvem, hvornår, gammel og ny værdi) og, fra Afleveringsdiff, arket **Overdragelsesforskel**. Lapin skriver den selv; den åbner i Excel, LibreOffice og Numbers.

## Projektinformation

Serveren gemmer én **projektinformation**-post pr. projekt med de samme felter som Lapins **Manage → Projektinformation…**: projektets navn, nummer og fase, bygherren, grunden og dens byggetilladelse, rådgiveren, de personer der underskriver, samt projektets egne parametre. **Gem på serveren**, **Hent seneste** og **Synkroniser problemer og dokumenter** synkroniserer den med det projekt, der er åbent i Lapin, felt for felt: et felt ændret i Lapin går til serveren, et felt ændret på serveren kommer til Lapin (ét fortrydelsestrin), og når to har ændret det samme felt, vinder den, der gemte sidst. En synkronisering, der henter felter fra serveren, er ikke en ændring, der skal gemmes igen. Ved første synkronisering beholdes serverens værdier, og Lapin sender kun de felter, serveren mangler.

Fanen **Projektinformation** under Udgivelse (i browseren og i **Filer → Samarbejd → Samarbejd… → Udgivelse** på desktoppen) viser posten:

- **Felterne**: læsere læser dem; redaktører og ejere ændrer dem og klikker på **Gem**. Kun de felter, du ændrede, sendes. Hvis en anden ændrede posten samtidig, læses den igen, dine rettelser bliver i formularen, og du gemmer igen. På desktoppen overtager det åbne projekt ændringen med det samme.
- **Åbne forslag**: værdier, som Archicad ([Send til Atrium](archicad.md#send-til-atrium) eller [Archicad-til-Atrium-scriptet](archicad-to-atrium.md)) eller en IFC-model uploadet til projektet foreslår. Hver ændring viser den nuværende værdi og den foreslåede. Ejere sætter flueben ved de værdier, der skal overtages, og klikker på **Anvend de afkrydsede værdier**; ejere og den, der oprettede et forslag, kan **Afvis** det. Et nyere forslag fra samme kilde erstatter det åbne.
- **Fra modellerne**: det, Archicad eller IFC-modellerne angav, som intet felt optager (en beskrivelse, nøgleord, grundens navn…), skrivebeskyttet.

Projektets egne parametre er listet; dem ændrer du i Lapin.


En CDE-server såsom cde.lapinbim.com kontrollerer hvert PDF- og DXF-ark, en indsendelse udgiver, og som ofte kommer fra andre værktøjer, så snart det er indsendt. Kun **fejl** stopper godkendelsen; advarsler og bemærkninger vises.

- **V1**, navne og revisioner: filens kode matcher projektets navngivningsregel og findes i dokumentlisten; dens revision er indsendelsens og dokumentlistens og går ikke baglæns; tegningshovedets tegningsnummer og revision er filnavnets.
- **V2**, tegningshovedet: fundet, dets påkrævede felter er der, revision, målestok og dato skrevet som sådan, datoen ikke i fremtiden, samt de værdier dokumentlisten eller indstillingerne forventer. En side uden tekst (en scanning) kan ikke læses.
- **V3**, et tomt ark, eller tegningen forskudt ud over siden, da den blev udskrevet.
- **V4**, en pladsholder: et ark, der knap nok rummer andet end et kryds.
- **V5**, et andet projekts ark: dets tegningshoved nævner et andet projekt, en anden projektkode eller et andet projektnummer, eller et nøgleord fra et andet projekt står på siden.

Efter **Indsend til godkendelse** venter Manage → Udgiv… på kontrollerne og viser, hvad de fandt. I **Indsendelser** viser en indsendelse **Kontroller:** og optællingerne i køen og, når den åbnes, kontrollerne ved siden af portens sager og rapporten: hver fil, hvad der er galt med hele filen, derefter dens fejl, advarsler og bemærkninger, hver med sin side. **side n** viser siden med hvert fund tegnet ovenpå som en boks mærket med sin kode; peg på en boks for at se, hvad den siger; **−** og **+** zoomer. En DXF vises som sin side med det tegningshoved, serveren læste, ikke sin tegning.

Når kontrollerne finder fejl, skal du rette filen og indsende igen; eller, hvis dokumentlisten eller kontrolindstillingerne var forkerte, rette dem og klikke på **Kør kontrollerne igen** (forfatteren eller en godkender, mens indsendelsen venter): indsendelsen kontrolleres igen med dem. En ejer kan stadig godkende med **Godkend trods fejlene** og en note, ligesom for åbne sager.

**Regler → Kontroller på dokumenter** (ejere ændrer dem; de øvrige læser dem):

- **Navngivningsregel**: et regulært udtryk, som hele koden skal matche, såsom `(?<project>EL24)-[A-Z]{3}-L2-[A-Z0-9]{2}-[A-Z]{2}-[A-Z]-\d{4}` (gruppen `project` er kodens projektfelt). **Prøv en kode** siger med det samme, om en kode matcher.
- **Projektkode**, **Projektnummer**, **Projektnavn**: det, V5 sammenligner med; **Et andet projekts nøgleord**, ét pr. linje (en tidligere projektkode eller et stednavn).
- **Forventede værdier**: `felt = værdi`-linjer, som hvert arks tegningshoved skal vise (dokumentlistens kolonner vinder over dem).
- **En dato i fremtiden efter** så mange dage; **Kontroller, der køres**: V1 til V5, hver til eller fra.
- **Tegningshoved**: *Fundet ud fra sine etiketter* (standard: DRAWING NO, TITLE, REVISION, DATE, SCALE, PROJECT og deres rumænske former), eller *Beskrevet her*: et fast område i et hjørne af siden (dets størrelse og marginer i mm) og felterne, hvert med sin slags, de etiketter det skrives efter, om det er påkrævet, dets zone i området og de DXF-attributter, der giver det.

**Gem kontrolindstillingerne** sender dem; en værdi, serveren ikke godtager, vises ved siden af sit felt. Aktivitet viser hver kørsel af kontrollerne med det, de fandt.

## IDS på serveren

En server, der tilbyder det (Atrium Server fra W6b, såsom cde.lapinbim.com), kontrollerer også hver indsendelses model mod projektets **IDS-filer** (buildingSMART IDS 1.0, se [IDS-kontroller](ids.md)): den IFC-kopi, Lapin gemmer med hvert commit, og hver `.ifc`- eller `.ifczip`-fil, indsendelsen udgiver.

**Udgivelse → IDS på serveren** lister projektets IDS-filer med deres titel, version, IFC-versioner, hvor mange specifikationer de rummer, hvem der uploadede dem, og hvornår. Ejere klikker på **Tilføj en IDS-fil…** (en fil med samme navn erstatter den, der ligger der) og skraldespandsknappen for at slette én; de øvrige læser dem. Download-knappen gemmer en kopi; listeknappen åbner filens specifikationer: hvad hver gælder for, og hvad den kræver. En fil, der ikke er IDS 1.0, afvises med hvert problem, serveren fandt, og dets linjenummer.

Med et projekt åbent (Filer → Samarbejd → Samarbejd…) har ejere også **Læg dette projekts IDS-filer på serveren**: den lister de IDS-filer, der ligger i projektet (Manage → IDS…), hver som **Ny** på serveren, **Ens** med en dér eller **Ændret** (en fil med det navn på serveren med andet indhold). Sæt flueben ved dem, der skal sendes, og klik på **Kopiér de afkrydsede filer**; udskiftning af en ændret fil bekræftes først. Hver fil sendes for sig: én, som serveren afviser, viser sine problemer ved siden af sig, og de øvrige sendes stadig. Det omvendte, **Hent serverens IDS-filer ind i dette projekt**, findes i Manage → IDS… (redaktører og ejere).

**Regler** har to kontakter (ejere ændrer dem): **IDS-filer kører ved hver indsendelse**, og **En IDS-specifikation, der fejler, stopper godkendelsen** (slået fra er en fejlende specifikation en advarsel, ikke en fejl).

En indsendelses kontroller viser en **IDS**-gruppe efter dokumenterne: hvor mange specifikationer der består og fejler, og derefter hver IDS-fil over hver model, specifikation for specifikation, **Opfyldt**, **Fejler** eller **Sprunget over** (skrevet til en anden IFC-version). En fejlende specifikation viser, hvad den kræver, de fejlende elementer (GlobalId, klasse og navn, kravet, hvad elementet har, og hvad der forventes; de første 50 og hvor mange flere) samt **GlobalIds der fejler** med en knap, der kopierer dem. Bemærkninger og advarsler siger, når committet ingen IFC-kopi har på serveren, eller hvis en model ikke kunne læses, var for stor eller tog for lang tid.

Før du indsender, gemmer **Manage → Udgiv… → På CDE-serveren → Kontrollér på serveren** (redaktører og ejere) projektet til serveren og kører dens IDS-filer dér på det commit og viser samme rapport; intet indsendes. Det er serverens egen kontrol, den som godkendelsen regner med; projektets egne IDS-filer (Manage → IDS…) kører stadig her før Indsend til godkendelse, som de plejer.

## Kollisionstests på serveren

En server med Lapins motor (Atrium Server, hvor udrulningen har en) kører også projektets **kollisionstests** på hver indsendelse: de tests, du sætter op i Lapin (Manage → Kollisionskontrol: søgesættene, hårde tests, friafstandstests og åbningstests med deres tolerancer samt de statusser, du gav kollisionerne), kørt af den samme motor som desktoppen på det indsendte commit. Intet sættes op på serveren: ændr testene i Lapin og gem til serveren.

En indsendelses kontroller viser en gruppe **Kollisionstest på serveren**: hvor mange kollisioner der er åbne, hvor mange der er **nye siden forrige kørsel** (den forrige indsendelses kørsel på et andet commit) og hvor mange der er løst, derefter hver test med sine tal (en test, der er slået fra, viser **kørte ikke**). **Vis kollisionerne** lister dem med de nye først: testen og kollisionens nummer, dens status, begge elementer (navn, klasse, etage og GlobalId) og hvor dybt de skærer ind i hinanden. Knappen ved siden af tallene kører testene igen på serveren på det commit (redaktører og ejere); at afprøve et commit på den måde ændrer aldrig, hvad den næste indsendelse sammenlignes med. Ved projektets første kørsel på serveren er hver kollision ny.

**Regler** har to linjer mere, hvor serveren tilbyder det (ejere ændrer dem): **Kollisionstest kører ved hver indsendelse**, og **Nye hårde kollisioner stopper godkendelsen** med **Tilladte nye hårde kollisioner** (0 som standard). Slået til fejler en indsendelse med flere nye hårde kollisioner (fra hårde tests og åbningstests, nye eller aktive: ikke dem, du gennemgik eller godkendte i Lapin) end tilladt udgivelsesporten, ligesom en fejlende IDS-specifikation; en ejer kan stadig godkende den med en note. Hvis serverens motor ikke kan køre, siger kontrollerne det som en advarsel: det tilbageholder aldrig en indsendelse.

## Solstudie på serveren

Hvor serveren tilbyder det (dens udrulning har Lapins bymodul og en licens til det), kører **Udgivelse → Solstudie** et solstudie på projektets seneste commit: vælg **Dag** (næste vintersolhverv som standard) og **Timer** (lokale, `9, 12, 15` eller `9:30, 14`), og klik på **Kør solstudiet** (redaktører og ejere). Serveren beregner skyggerne på jorden for hver time på projektets sted (dets georeferering, Manage → Placering; Lapins standardsted når det intet har, hvilket studiet oplyser) og viser dem som et billede, hvor hver times skygger er udfyldt fra lys til mørk, med en tabel for hver time: solens højde og retning (azimut fra nord) samt skyggernes areal. De lavede studier bliver stående listet, nyeste først; samme dag og timer spurgt igen på det samme commit erstatter deres studie. Licensen er serverens: hvert medlem af projektet ser dem.

## Adgangstokens og AI-klienter

En AI-klient (Claude Code, Claude Desktop eller en anden klient til Model Context Protocol) kan arbejde på serverens projekter for dig: læse referencedokumenterne og teksten i deres filer, dokumentlisten, containerne, indsendelserne og sagerne, og – når du giver den skriverettigheder – tilføje og udfylde referencedokumenter og kommentere på sager. Den logger ind enten **via serverens adresse**, gennem en loginside på serveren i din browser (claude.ai's connectors og andre klienter, der logger ind af sig selv), eller med et **adgangstoken**, du opretter (Claude Code, scripts); den har så din kontos rolle i hvert projekt, ikke mere. At godkende og afvise indsendelser, erstatte, trække tilbage eller slette dokumenter samt ændre regler eller medlemmer forbliver hos mennesker.

**Adgangstokens…** (ved siden af **Skift adgangskode…** på startskærmen i browseren og i **Filer → Samarbejd → Samarbejd…** på desktoppen, når du er logget ind på serveren) lister dine tokens: deres navn, deres omfang, hvornår de udløber, og hvornår de sidst blev brugt. Det vises, når serveren tilbyder adgangstokens.

Sådan forbinder du en klient:

1. Skriv et navn til klienten (*Claude Code på kontorets bærbare*: det vises i projektets aktivitet ved siden af det, klienten ændrede), vælg **Kun læse** eller **Læse og skrive**, vælg hvor længe tokenet varer (30 dage til et år; 90 dage som standard), og klik på **Lav et token**.
2. Tokenet vises **én gang**. Kopiér det med knappen ved siden af; det kan ikke vises igen (mister du det, skal du tilbagekalde det og lave et nyt).
3. Indsæt det **kun i AI-klientens konfiguration**: aldrig i en chat, et dokument, en e-mail eller et projekt. Enhver, der har det, arbejder på serveren som dig, indtil det udløber, eller du tilbagekalder det. Til Claude Code viser panelet den kommando, der skal køres, med tokenet indsat:

   ```sh
   claude mcp add --transport http atrium https://cde.lapinbim.com/mcp --header "Authorization: Bearer <token>"
   ```

Skraldespandsknappen **tilbagekalder** et token: de klienter, der bruger det, stopper med det samme. Ændrer du din adgangskode, eller deaktiverer en administrator din konto, tilbagekaldes alle dine tokens også.

### At forbinde en app via serverens adresse

Klienter, der logger ind af sig selv (claude.ai's brugerdefinerede connectors, andre MCP-klienter der følger dens login), kræver intet token: giv dem serverens MCP-adresse, `https://cde.lapinbim.com/mcp` (listen **Forbundne apps** viser den med en kopiknap). I claude.ai: Settings → Connectors → **Add custom connector**, indsæt adressen, og forbind.

1. Klienten åbner **serverens loginside** i din browser. Tjek, at adresselinjen viser din server (`cde.lapinbim.com`), og log derefter ind med din e-mail og adgangskode. Adgangskoden sendes kun til serveren, aldrig til appen.
2. **Samtykkesiden** viser appens navn, det websted din browser vender tilbage til bagefter (`claude.ai` for claude.ai), din konto og hvad appen må: **læse** projekternes referencedokumenter, dokumentliste, containere, indsendelser og sager, og, hvis den beder om det, **ændre** dem (tilføje og udfylde referencedokumenter, kommentere på sager). En app, der har registreret sig selv, er markeret: dens navn er, hvad den selv påstår, så fortsæt kun, hvis du startede dette fra en app, du stoler på. En app, der kører på denne computer, får også en advarsel.
3. Klik på **Tillad**, **Tillad kun læsning** (så kan den intet ændre) eller **Afvis**. Din browser vender tilbage til appen, som nu er forbundet.

**Forbundne apps** (under **Adgangstokens…**, når serveren tilbyder det) lister de apps, du har forbundet: navnet, det websted den vender tilbage til, dens adgang, hvornår du forbandt den, og hvornår den sidst blev brugt. Skraldespandsknappen **tilbagekalder** en app: den stopper med det samme og virker kun igen, hvis du forbinder den på ny. Ændrer du din adgangskode, eller deaktiverer en administrator din konto, tilbagekaldes alle dine apps også. En app, der ikke har været brugt i 30 dage, skal logge ind igen.

Det, klienten ændrer, står i projektets **Aktivitet** som enhver anden ændring, markeret som foretaget via MCP med tokenets eller appens navn.

Alt, hvad en klient læser, sendes til dens modeludbyder: dokumenternes tekst og de personer, som certifikater, tingbogsattester og kontrakter navngiver. Brug en klient, din tegnestue må sende den slags til, giv et token **Kun læse** (en app **Tillad kun læsning**), medmindre den skal skrive, og tilbagekald det, når arbejdet er udført. For udviklere findes værktøjerne og et eksempel i docs/mcp.md.

## Administration

En serveradministrator ser **Administration** (på startskærmen i browseren; **Filer → Samarbejd → Samarbejd… → Administration…** på desktoppen):

- **Konti**: hver konto med dens projekter. **Opret konto** opretter én ud fra en e-mailadresse og et navn; serveren danner dens første adgangskode og viser den **én gang**: kopiér den og giv den til personen. **Deaktivér** afslutter en persons logins og afviser nye (deres projekter, gem og sager forbliver); **Aktivér** lukker dem ind igen. Nøgleknappen sætter en ny adgangskode, vist én gang. **Administrator** giver eller fjerner administratorrollen (du kan ikke fjerne din egen og heller ikke deaktivere dig selv).
- **Nyt projekt**: et projekt oprettet på serveren med dig som ejer. Åbn dets side for at tilføje medlemmerne.
- **E-mail-udbakke**: de mails, serveren skriver (en indsendelse til dens godkendere, dens godkendelse eller afvisning til dens forfatter, en sag til sin nye ansvarlige), med deres status. Afsendelse er slået fra, indtil serverens administrator opsætter dens SMTP-indstillinger; indtil da venter mailene i udbakken, og intet går tabt.

Browseren gemmer intet af adgangskoderne: de vises én gang og er væk.
