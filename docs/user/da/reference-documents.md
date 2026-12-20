---
title: Referencedokumenter
order: 127
summary: Saml de dokumenter, dit projekt modtager (byplanattest, tilladelser og erklæringer, tingbogsudskrifter, undersøgelser, en rådgivers modeller), i ét register med mappe, nummer, datoer og gyldighed samt attestens tjekliste over tilladelser.
---

Et projekt **modtager** dokumenter lige så vel som det udsteder dem: byplanattesten, de tilladelser og erklæringer det søger om, tingbogsudskriften, landmålingen, den geotekniske undersøgelse, en rådgivers IFC. **Administrer → Referencedokumenter…** samler dem i et register inde i projektet ved siden af udgivelserne. Intet her er en container i ISO 19650-forløbet: et modtaget dokument flytter ikke fra WIP til Published. Det har sin egen status.

Registret virker i desktop-appen og i browseren, med eller uden server. Dokumenterne og deres filer opbevares i projektfilen.

![Mappen med tilladelser og tilladelsens mærkat](shots/reference-documents.webp)

## Vinduet

Til venstre ligger **mappetræet** med et antal ved hver mappe. De to mapper nederst, *Udstede skriftlige dokumenter* og *Udstede tegninger*, er gråtonede: de viser, hvad projektet har udstedt, og intet kan trækkes derind. I midten er **listen** (type, titel, udsteder, nummer, dato, gyldig indtil, status), som du filtrerer efter tekst, type, fase, status eller *Udløber inden for N dage*; klik på en kolonnes overskrift for at sortere. Til højre ses det valgte dokument.

## Tilføjelse af dokumenter

**Slip filer hvor som helst i vinduet**, eller brug **Tilføj filer…**. Hver fil bliver et dokument i den mappe, du ser på (eller i sin types mappe). En fil, der allerede findes i et andet dokument, tilføjes alligevel, og vinduet gør opmærksom på det. En fil over størrelsesgrænsen gemmes ikke i projektfilen (kun dens fingeraftryk): vinduet fortæller hvilke.

**Ny anmodning** opretter et dokument, du har bedt om og endnu ikke modtaget, uden fil. Når filen kommer, vedhæfter du den, og dokumentet bliver *Modtaget*.

Træk et dokument (eller flere med Ctrl eller Cmd holdt nede) over på en mappe for at flytte det. Når projektet har en mappe (Administrer → Projektindstillinger… → Projektmappe), kopieres hvert dokuments fil også ind i `Reference/` dér, i de samme mapper, og flytter med dokumentet.

## Dokumentet

Dets formular rummer titel, type, udsteder, nummer, dato, gyldighed, faser, rolle og mappe samt dets types ekstra felter. Dets filer kan forhåndsvises (en PDF side for side, et billede direkte), gemmes som kopi, tages af dokumentet eller suppleres. En IFC (eller en .ifczip) tilbyder **Åbn som link**: den åbner i projektet som et skrivebeskyttet link, ligesom Filer → Link IFC…. En fil, projektet ikke opbevarer (en over størrelsesgrænsen, på en server), hentes fra serveren først.

**Foreslå** læser filens tekst og foreslår nummer, dato, udsteder, type og gyldighed, hver med de ord den blev læst fra. Du sætter flueben ved det rigtige og anvender det; intet skrives uden dig. En scanning har ingen tekst og får intet forslag. På en CDE-servers fane **Dokumenter** spørger **Foreslå** serveren, som læser filens tekst efter de samme regler (en server, der er for gammel til det, siger det). En gyldighed, der kun kommer fra typens sædvanlige periode, markeres *vejledende*: de datoer, der står på dokumentet, er dem, der tæller.

![Foreslå, med de ord hver værdi blev læst fra](shots/reference-suggest.webp)

Intet slettes uden videre. **Erstattet af…** knytter et dokument til et nyere; **Træk tilbage…** spørger hvorfor og gemmer historikken. **Slet…** er til en fil tilføjet ved en fejl.

## Attestens tjekliste

Et dokument af typen *Byplanattest* (*Urbanism certificate*) har en fane **Tjekliste**: de tilladelser og undersøgelser, den kræver. Sæt flueben ved dem fra listen, eller skriv dine egne. Knyt hvert punkt til det dokument, der besvarer det, eller tryk på **Anmod** for at oprette et anmodet dokument og knytte det til. Hvert punkt er *mangler*, *anmodet*, *modtaget* eller *udløbet*, og oversigten fortæller, hvor mange der stadig mangler.

![Tjeklisten: én tilladelse modtaget, én anmodet, én mangler](shots/reference-checklist.webp)

Listen, der følger med Lapin, er vejledende. Normerne og gyldighedsperioderne er dine: Lapin påstår aldrig en lovbestemt frist.

Den tilbudte liste er projektets egen: **Mapper og typer → Tjekliste** redigerer den. Omdøb et punkt, giv det den mappe, et dokument anmodet for det lægges i, sortér listen, fjern punkter fra den, tilføj dine egne (**Nyt punkt**), og **Gem tjeklisten**. **Vejledende liste** henter Lapins liste igen. En attest beholder de punkter, den har afkrydset, uanset hvad listen bliver til. På en CDE-server er listen serverens og redigeres på samme måde af dens ejere.

![Den tilbudte tjekliste under Mapper og typer](shots/reference-checklist-offered.webp)

## Gyldighed

Et modtaget dokument efter sin *gyldig indtil*-dato er **udløbet**; ét, der udløber inden for 30 dage, er *ved at udløbe*. Statuslinjen tæller dem; et klik åbner vinduet filtreret efter dem. Intet vises, når der ingen er.

![Statuslinjens tæller](shots/reference-expiring.webp)

## Mapper og typer

**Mapper og typer** redigerer projektets egen kopi af mappetræet (omdøb, tilføj, sortér, fjern: en mappe med dokumenter bliver, indtil du flytter dem), det sprog mapperne navngives på disken i, listen af dokumenttyper med deres mappe, sædvanlige gyldighed og ekstra felter samt den størrelse, over hvilken en fil ikke gemmes i projektfilen. Et projekt oprettet i en rumænsk brugerflade starter med rumænske mappenavne.

## Gennemsøg mappe

På desktoppen, når projektet har en mappe, lister **Scan mappe** de filer i dens `Reference/`, som registret ikke rummer, med den mappe og type deres sti peger på, klar til at tilføje. Den oplister også registrets kopier, der mangler dér eller ligger i en anden mappe. Registret er sandheden: en fil væk fra disken er en advarsel, aldrig en sletning.

## I skriftlige dokumenter

Dokumenterne læser registret (se [Dokumenter](documents.md#reference-documents-in-a-document)):

- **Felterne** `{{ref.<type>.number}}`, `.date`, `.issuer`, `.validUntil` og `.title` giver det seneste modtagne dokument af en type, der stadig er gyldigt (efter sin egen dato): `{{ref.cu.number}}` er byplanattestens nummer. Udløbne, erstattede, tilbagetrukne og anmodede dokumenter læses aldrig. `{{ref.<type>.count}}` siger, hvor mange gyldige der er. Datoer skrives på dokumentets sprog.
- **Gentag over** *Referencedokumenter* (`{{reference.title}}`, `.number`, `.issuer`, `.date`, `.status`, `.folderPath`, `.pages`, typens ekstra felter…) og over *Byplanattestens tjekliste* (`{{check.label}}`, `.stateText` samt nummer, dato og udsteder for det dokument, der besvarer punktet).
- **Tabeller**: *Tilladelser og erklæringer* (attestens tjekliste med de dokumenter, der besvarer den) og *Referencedokumenter* (filtreret efter type, mappe og status).

Den attest, disse læser, er den seneste modtagne attest, der stadig er gyldig.

![Listen af tilladelser og erklæringer, udfyldt fra registret](shots/documents-permits.webp)

## Afsendelse med en udgivelse

**Administrer → Udgivelse…** har **Medtag referencedokumenter**. Sæt flueben ved dokumenter ét ad gangen eller ved en mappe for at vælge dokumenterne i den og i dens undermapper (et anmodet dokument har ingen fil og kan ikke komme med; en mappe tager ikke erstattede eller tilbagetrukne med). Deres filer følger med udgivelsen som kopier under deres egne navne (en anden fil med samme navn får et nummer; dialogen viser de navne, filerne får, med nummererede markeret), opført i følgebrevet (art `REF`, med dokumentets nummer og titel) og i manifestet med deres SHA-256. På en CDE-server er de filer i udgivelsen, ikke dokumenter i registret.

![Udgivelse: attesten og tilladelsesmappen afkrydset](shots/issue-references.webp)

En fil over størrelsesgrænsen ligger ikke i projektfilen. Den hentes fra projektets server først. Uden server bruges kopien i projektmappen eller den fil, den blev tilføjet fra. Findes den ingen steder, udelades den fra udgivelsen, og Lapin fortæller hvilken.

## Med en server

På et projekt på en CDE-server opbevares dokumenterne også dér, og **serveren er sandheden**. **Synkroniser problemer og dokumenter** (Filer → Samarbejd → Samarbejd…) henter serverens dokumenter ind i projektet og sender dine; **Gem på serveren** og **Hent seneste** gør det samme sammen med emnerne. Dokumenter matches efter deres id og flettes felt for felt: når to personer har ændret det samme felt, bliver den seneste skribents værdi stående, og Lapin siger, hvor mange rettelser der mødte en andens. Det, andre har ændret, nævnes ved navn.

- En fil over størrelsesgrænsen bliver på serveren og ikke i din projektfil. Den hentes, når du åbner den, forhåndsviser den eller gemmer en kopi.
- Sletning følger rollerne: læsere læser, redaktører tilføjer og ændrer de dokumenter de selv har tilføjet, ejere ændrer ethvert dokument, sletter ét og redigerer mapper og typer. En ændring, serveren afviser (din rolle tillader den ikke), kommer tilbage, som den var, og Lapin fortæller hvorfor.
- Det samme register findes på projektets side i browseren, på fanen **Dokumenter**, uden overhovedet at åbne projektet: se [CDE-server](cde-server.md). Dér åbner en rådgivers IFC i browserens 3D skrivebeskyttet, alene eller linket ind i projektets seneste commit, med den IDS-rapport som serveren lavede over den.
