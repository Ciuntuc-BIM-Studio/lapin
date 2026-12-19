---
title: Materialegrafik
order: 91
summary: Indstil, hvordan hvert materiale skraveres, udfyldes og optegnes i snit, planer og facader, i virkelig størrelse og efter målestok; vælg, redigér og del materialestandarder; grafiksæt pr. visningsstil; skraveringsmønstre du selv tegner.
---

En tegning er kun så god, som måden dens materialer ser ud på. Hvert materiale siger, hvordan det tegnes, og en **materialestandard** siger det for alle de materialer, der intet siger: murstenens skravering, betonens prikker, isoleringens sløjfer. Du kan indstille det hele i hånden, vælge en standard eller gøre begge dele.

## De tre slags visninger

Hvert materiale har sin grafik tre gange under **Administrer → Materialer → 2D-grafik**:

- **Snit (snitvisning)**: det, et snit og en vægs eller et dæks skårne lag viser alle steder.
- **Snit (plan)**: det samme i en plan. Det starter fra snitvisningens og ændrer kun de felter, du sætter.
- **Opstalt**: de flader, en facade eller et snit ser bag skæringen.

![Et materiales grafik: de tre slags visninger, forhåndsvisningen og skraveringen](shots/material-graphics-hatch.webp)

Det, du lader stå tomt, kommer fra materialets standard og derefter fra dets navn, som før. Et felt, du sætter, har en fed etiket og en pil til at føre det tilbage til standarden; standarden vises som feltets grå tekst.

![En vægtype skåret i et snit: mursten skraveret med 0,35 mm, et andet mønster under](shots/material-graphics-section.webp)

## Skravering

- **Mønster**, **Skala** og **Vinkel**. **Justering**: *Med elementet* (i en plan drejer skraveringen med hver væg: en væg på 30° har sine 45°-linjer på 75°, sine skifter langs med sig, og lagenes skraveringer løber videre fra det ene lag til det næste), *Fast i visningen* (skraveringen beholder sin vinkel på arket uanset væggens og løber videre fra det ene element til det næste) eller *Hvert lag* (den starter ved hvert bånd, langs dets længste kant). Med *Hvert lag* vælger **Start på**, hvor på tværs af laget den begynder: båndets **Længste kant** (som før), **Yderside** (siden mod elementets første lag: en vægs yderside, et dæks eller et tags overside) eller **Inderside**. Mønsteret lægges så fra den flade ind i laget, så et blokmønster i virkelig størrelse, hvis skifte er lige så højt som laget er tykt, udfylder det nøjagtigt, ét skifte pr. lag, i både planer og snit. Et lag uden et andet lag ved siden af sig i visningen (en væg af ét lag) starter på sin længste kant. **Vinkel** drejer det yderligere. Et projekt oprettet siden november 2026 justerer med elementet, medmindre et materiale siger andet; et projekt gemt før beholder sine skraveringer faste i visningen, som det tegnede dem, indtil du sætter et materiale til *Med elementet*. Dæk, søjler og alt i et snit har ingen akse i visningen og tegner *Med elementet* som *Fast i visningen*; en buet vægs skravering løber langs dens korde.
- **Isolering** (mønsteret BATT) er mineraluldens bølge- eller dråbemønster: en kæde af dråber, den ene med sit runde hoved mod lagets ene flade, den næste mod den anden flade. Hovederne på hver flade rører hinanden, og hver dråbes to lige sider løber tværs over laget til en skarp spids, hvor de to hoveder på den anden flade mødes, så siderne danner en zigzag af parallelle par. Hovederne er 0,4 af lagets bredde, og sløjfe­bredden tilpasses, så et helt antal sløjfer udfylder laget fra ende til ende uden nogen halv sløjfe i nogen af enderne. Kun hele sløjfer tegnes. Hvor to vægges lag af samme isolering og tykkelse mødes i et hjørne (gering eller stød, fra et svagt knæk til et skarpt 45°-hjørne), går isoleringen rundt om det i ét stykke: hver vægs kæde løber til det indre hjørne, og sløjferne drejer om det med spidserne om det indre hjørne og hovederne mod de ydre flader, med hver sløjfes sider parallelle med naboernes. Ved en ret vinkel er det én sløjfe på diagonalen, med hovedet der udfylder det ydre hjørne. Hvor et lag skæres af en åbning, ender frit, møder en anden væg i et T, eller møder et lag af en anden tykkelse eller et skarpere hjørne, slutter kæden på en hel sløjfe så tæt på enden, som der er plads til én. I en plan løber den langs hver vægs egen akse, i enhver vinkel og rundt om en buet væg (hovederne følger buen), mellem lagets flader uanset hvordan enderne er skåret. Det første hoved ligger mod lagets venstre flade, set fra væggens start (på et bånd for sig selv mod dets øverste flade, eller dets venstre flade når det løber op ad siden); en skraverings**vinkel** på 180 sætter det på den anden flade (i et hjørne afgør drejningen, hvilken flade hovederne ligger mod), og skraverings**skalaen** gør sløjferne bredere (op til 1,15) eller smallere (ned til 0,5). I IFC skrives den som den nærmeste linjeskravering med navnet BATT, som Lapin læser tilbage.
- **Andre isoleringsmønstre** kan vælges i skraveringslisten (intet gives ud fra et materiales navn; mineraluld forbliver BATT, EPS, XPS og PIR RIGID): FOAMBOARD (et gitter af cirkler), REFLECTIVE (rækker af zigzag), BLANKET (et tæt rombegitter), FIBERGLASS (rækker af skæl), BLOWNIN (en bikube), RIGIDFOAM (afrundede kvadrater med små romber ved hjørnerne), ACOUSTIC (sammenflettede rækker af spidse ovaler), RIGIDFIBER (bånd af linjer, der krydses i flade vinkler) og COTTONFIBER (et gitter af lange linser). Deres skala angiver størrelsen som på enhver skravering. FOAMBOARDs cirkler og RIGIDFOAMs kvadrater og romber tegnes hele eller slet ikke, hvor et lag ender, aldrig skåret midt over.
- **Farve**: automatisk er kategoriens farve.
- **Stregtykkelse, mm**: skraveringslinjernes bredde på papir, fra ISO-rækken (0,13, 0,18, 0,25, 0,35, 0,5, 0,7, 1,0) eller en vilkårlig værdi fra 0,05 til 5. Den vinder over **Pen**.
- **Linjetype**: fuldt optrukken, stiplet, prikket eller en af dine egne; **standard** fjerner materialets egen linjetype igen.
- **Uigennemsigtighed** og **Halvtone**: skraveringen i en lysere tone, som en baggrund.

![Hvert lag startet på ydersiden](shots/material-graphics-layer-face.webp)

![En blokvæg i snit: ét skifte blokke over laget fra dets yderside](shots/material-graphics-layer-face-section.webp)

![Baggrunden: udfyldning og et andet mønster](shots/material-graphics-background.webp)

## Baggrund, kontur og skillelinjer

- **Udfyldning**: *ingen*, *materialefarven* eller en farve efter eget valg med dens **uigennemsigtighed**. En udfyldning uden skravering er en ren fladefarve.
- **Andet mønster**: en skravering under den første med egen skala, vinkel, farve og tykkelse, ligesom Revits baggrunds- og forgrundsmønstre.
- **Snitkontur** og **Skillelinjer**: farve, tykkelse og linjetype for linjen rundt om et skåret element og linjen mellem to lag. Hvor to materialer mødes og begge angiver en tykkelse, vinder den kraftigste.

![Snitkontur og skillelinjer](shots/material-graphics-lines.webp)

**Forhåndsvisningen** øverst tegner materialet mellem to neutrale naboer (**Strimmel**) eller som et bånd mellem lag (**Bånd**), i den målestok du vælger, med samme kode som i en visning.

![Forhåndsvisningen i 1:50](shots/material-graphics-preview.webp)

## Flere materialer og kopiering

Sæt flueben i boksene ved flere materialer, så **går ændringerne til dem alle** i ét fortryd-trin. **Kopiér grafik fra…** overfører et andet materiales egen grafik (snit, plan og opstalt) til materialet eller de afkrydsede.

![To materialer afkrydset: en ændring gælder begge](shots/material-multi.webp)

![Kopiér grafik fra et andet materiale](shots/material-copy-graphics.webp)

Den samme editor åbner ved siden af et lags skraveringsprøve i **Vægtyper** og **Dæktyper**, så du kan ændre et materiale dér, hvor du vælger det.

![Grafikeditoren ved siden af et lags prøve](shots/layer-swatch-graphics.webp)

## Virkelig størrelse og tegningsmønstre

Et mønster er i **papir**millimeter (*Tegning*: samme afstand i enhver målestok, som til et snits skæring) eller i **virkelige** millimeter (*Virkelig størrelse*: et murstensskifte er 63 mm højt i 1:20, 1:50 og 1:100, så det bliver finere, jo mindre målestokken bliver). **Enheder** i materialets grafik vælger; *mønstrets egen* følger mønsteret. I virkelig størrelse er **Skala** 1 den virkelige genstands størrelse, 2 dobbelt så stor.

Så en skravering, der skal beholde sin proportion i forhold til tegningen, når visningens målestok ændres (indstillet i 1:50, det samme mønster på objektet i 1:100 og 1:10), er i **Virkelig størrelse**; en **Tegning**-skravering beholder i stedet sit udseende på papiret, med samme afstand i millimeter i enhver målestok. En skravering, du selv tegner (**Tegn → Skravering**), har de samme **Enheder** i sine egenskaber: vælger du en anden, ser den ud, som den gør i sin visnings målestok (skala 1 i tegningsenheder ved 1:50 bliver 50 i virkelig størrelse), og derfra følger den målestokken, som du har valgt.

Lapin leveres med mønstre i virkelig størrelse: facadesten i tre formater (240 × 63, 240 × 71 og 215 × 65), blokke, fliser på 300 og 600 mm, brædder, natursten, tagsten og et stående fals-metaltag. Et nyt projekts facader og gulvbelægninger tager dem ud fra materialernes navne; et projekt oprettet før beholder de tegningsskraveringer, det havde.

**Min. skraveringsafstand** (**Visningsindstillinger**, **Administrer → Visningsstile**) forhindrer en skravering i virkelig størrelse i at blive til én sort klat: linjer tættere på hinanden end dette på papiret (standard 0,7 mm) tegnes ikke, og området vises som en kontur med en ren udfyldning. 0 tegner alle linjer.

### Skraveringsudgangspunkt

Et mønster i virkelig størrelse starter sine skifter ved elementets bund, så murstenene på én væg løber videre ind i den næste. For at starte dem et andet sted vælges elementet: **Skraveringsudgangspunkt** i egenskabspanelet (dets fane **2D / Visning**) tager to længder, langs elementet og op fra dets bund, og **automatisk** er bunden.

![Rækken Skraveringsudgangspunkt i egenskabspanelet](shots/hatch-origin-panel.webp)

I en plan, en facade eller et snit viser et valgt element også et **udgangspunktgreb for skravering**: træk det derhen, hvor et skifte skal starte.

Udgangspunktet flytter også snitskraveringen i en plan: langs en vægs akse, når dens skravering løber med elementet, og, når skraveringen er *Fast i visningen*, fra det punkt grebet viser (langs aksen og til venstre for den for en væg eller bjælke, til højre og op fra nederste venstre hjørne for en søjle eller et dæk), så et eget mønster flugter med elementet i stedet for tegningens nulpunkt. I et snit, og for et dæk eller en søjle i en plan, gælder det samme for en skravering *Med elementet*, som lægges ud fra visningen dér: hvert lag i elementet flyttes med udgangspunktet, også dine egne mønstre. En skravering på *Hvert lag* flyttes langs laget fra udgangspunktet og bliver på sin egen kant eller flade på tværs af det. Uden et udgangspunkt tegnes skraveringen som før.

Et rum har også et, til sin gulvbelægnings skravering i plan: til højre og op fra det nederste venstre hjørne af sit omrids, med **Ved hjørnet** til at starte fliserne ved dets hjørne (se [Rum](rooms.md#room-finishes)).

![Udgangspunktgrebet for skravering på en valgt væg](shots/hatch-origin-grip.webp)

## Efter målestok

En tegning i 1:200 bør ikke se ud som én i 1:20. **Efter målestok** nederst i grafikken rummer trin; hvert er et interval (*fra 1:*, *til 1:*) og de felter, det ændrer. Det første trin, der dækker visningens målestok, vinder og ændrer kun de felter, det sætter. **Forenkl ved små målestokke** tilføjer to trin (ren grå udfyldning fra 1:100, massiv fra 1:200) til redigering. Øjet på et trin viser forhåndsvisningen i dets målestok. Til at skille linjerne mellem kernen og beklædningen i én vægtype ad, uanset deres materialer, har et lags type sine egne **Penne efter målestok** i [Vægtyper](walls.md#wall-types).

![Trin efter målestok](shots/material-graphics-steps.webp)

### Snit i lille målestok

For en hel visning vælger **Snit i lille målestok** i **Visningsindstillinger** (og hver stil i **Visningsstile**), hvad skårne elementer tegner fra en bestemt målestok (**fra 1:**, standard 1:200):

- **Som materiale**: intet ændres.
- **Massiv**: hvert element som ét område i én farve.
- **Kun kontur**: ingen skravering, ingen udfyldning, kun elementets kontur.
- **Kun kerne**: kernelaget udfyldt, de øvrige lag tomme, alle linjer beholdt.

![Visningsindstillinger: min. skraveringsafstand, snit i lille målestok og materialegrafiksæt](shots/view-material-graphics.webp)

![Det samme i Visningsstile](shots/view-styles-material-graphics.webp)

## Materialestandarder

En standard er en liste af regler, der hver matcher materialenavne (på flere sprog eller en kategori) og giver grafik. **Administrer → Materialestandarder…** (også **Materialer → Materialestandarder…**) viser dem. En standards beskrivelse viser sin første linje; **Mere info** folder resten ud. Åbnet fra **Materialer** eller fra **Tegningsstandarder → Materialer** har dialogen **Tilbage til Materialer** (på det materiale du var på) eller **Tilbage til Tegningsstandarder** ved siden af titlen, og ligesom Materialer kan dens størrelse ændres i nederste højre hjørne.

![Standarderne: Lapins egen og fire normer](shots/material-standards.webp)

- **Indbyggede:** *Lapin* (1.2, standardudseendet, der også læser italienske navne og forhindrer, at asfalt og elastomerlejer navngivet på italiensk, spansk, fransk, tysk, portugisisk eller polsk tegnes som en membran eller som beton; 1.0 er det, projekter oprettet før 18.11.2026 beholder), *ISO 128-50*, *DIN 1356*, *România (SR ISO 128-50)* og *BS 8888 / BS 1192*. Normerne er tegnet af Lapin ud fra deres overordnede principper og markeret **Vejledende**: kontrollér dem op mod den standard, dine tegninger skal følge. En standard vælges aldrig for dig ud fra dit sprog eller land.
- **Vælg ved nyt projekt:** **Materialestandard** på startskærmen og under **Indstillinger → Sprog og nye projekter → Nye projekter** for hvert nyt projekt. Et tidligere oprettet projekt tegner som før.

![Valg af standard på startskærmen](shots/material-standard-start.webp)

![Under Indstillinger](shots/preferences-material-standard.webp)

- **Anvend…** viser en forhåndsvisning: for hvert materiale snit-, plan- og opstaltudseendet før og efter. Uden **Overskriv grafik sat i hånden** beholder et materiale med egen grafik denne, og standarden giver kun grafik til materialer uden. **Vis kun det, der ændres** skjuler resten. Ét fortryd-trin fortryder det hele.

![Anvendelse af en standard med forhåndsvisning](shots/material-standard-apply.webp)

- **Duplikér** en indbygget standard for at redigere den (de indbyggede er skrivebeskyttede). Editoren viser reglerne (den første, der matcher, vinder; træk, flyt op eller ned, duplikér, fjern), hver med sine navne pr. sprog, et kategorifilter og den grafik den giver, med de samme felter som et materiale. En standard bærer også sine egne **.pat**-mønstre.

![En standards regler](shots/material-standard-editor.webp)

- **Gem projektets grafik som standard…** laver en standard ud fra det, du har indstillet i hånden på projektets materialer.

![Gem projektets grafik som standard](shots/material-standard-from-project.webp)

- **Eksportér** og **Importér…** flytter en standard som en fil; filen **.lapinstandards** bærer den sammen med tegnestuens øvrige standarder.
- **Fra butikken**: søg i kataloget efter land og norm; **Forhåndsvis** tegner dens referenceark, **Installér** gemmer den på denne computer, **Opdatér** henter en nyere udgave (projektet ændres ikke, før du tager den i brug), **Brug den** henter den ind i projektet og åbner forhåndsvisningen. **Udgiv til butikken…** i en standards editor gemmer filerne og åbner forfattersiden.

![Fanen Butik](shots/material-standard-store.webp)

## Grafiksæt pr. visningsstil

Et **materialegrafiksæt** siger, hvordan materialer tegnes i de visninger, der bruger det, hen over hvad materialerne selv siger: beton som massiv grå i en konstruktionsvisning, overflader uden skravering, isolering i halvtone. **Administrer → Materialegrafiksæt** viser dem. *Structure* og *MEP* er indbyggede; lav dine egne med **Nyt sæt**, **Importér…**, **Omdøb**, duplikér, eksportér eller slet.

![Materialegrafiksættene](shots/material-graphics-sets.webp)

Hvert punkt matcher et materiale, et navneudtryk eller en kategori og giver grafik til de tre slags visninger; det mest specifikke punkt vinder. En visningsstil angiver sit sæt (**Materialegrafik** under **Visningsstile**), og en visning kan vælge et andet eller *ingen* (**Visningsindstillinger**). Nye projekters Konstruktions- og MEP-stile bruger *Structure* og *MEP*.

## Underkategorier og filtre i Synlighed / Grafik

Under **Synlighed / Grafik** kan du folde en kategori (en væg) ud for at se dens **underkategorier**: kerne, overflader, isolering, membraner og andre lag. Hver har **Linjefarve**, **Stregtykkelse**, **Udfyldning**, **Snitskravering** og **Halvtone**, så en visning kan tegne overfladerne uden skravering eller isoleringen lysere.

![En vægs underkategorier med deres grafik](shots/vg-subcategory-graphics.webp)

På fanen **Filtre** sætter et filter også **Snitskravering**, **Snitudfyldning**, **Skraveringsfarve**, **Skraveringshalvtone**, **Snitlinje** og, for facader, **Overfladeskravering** og **Overfladeudfyldning**. Det første filter på listen, der rammer et element, giver hvert felt.

![Et filter, der ændrer skravering og udfyldning](shots/vg-filter-hatch.webp)

Den stærkeste vinder: elementets egen, visningens filtre, underkategorien, visningens grafiksæt, snittet i lille målestok, væg- eller dæktypens lag (dets [penne efter målestok](walls.md#wall-types)), materialets trin, materialet og derefter standarden.

For kun at ændre ét elements skravering i én visning (et stribefundaments skraverings­skala, en facades skravering fjernet) vælger du det og bruger **Grafik i denne visning…** (højreklik, eller Egenskaber → **Grafik i visning**): det er det stærkeste niveau af alle. Se [Grafik i denne visning](views.md#graphics-in-this-view).

## Skraveringsmønstre

**Administrer → Skraveringsmønstre** viser de indbyggede mønstre, **Dette projekts** egne og **Mine mønstre**. Ud over **Importér .pat** og **Eksportér .pat** opretter **Nyt mønster** ét ud fra dets tal: en linjefamilie består af en **Vinkel**, et **Udgangspunkt** (x, y), et **Delta** (x, y: forskydningen til næste linje) og **Stiplinger** (**+ Streg**, **+ Mellemrum**, **+ Prik**); **Tilføj en familie** krydser en anden henover. Forhåndsvisningen og den virkelige afstand vises, mens du skriver, og **Enheder** samt **Skala** siger, hvordan det lægges ud. **Opret mønster** gemmer det; omdøbes et mønster, følger navnet med ind i hvert materiale, hver standard, hvert sæt og hvert filter, der nævner det. Et mønster i brug slettes ikke uden at spørge.

![Et mønster lavet ud fra dets tal](shots/hatch-patterns-family.webp)

Klik på et mønsters navn for at åbne det. **Dette projekts** egne mønstre redigeres direkte på stedet: ændr vinkel, udgangspunkt, deltaer og stiplinger, navn, beskrivelse eller enheder, og klik på **Gem**. De indbyggede er låst (deres felter er gråtonede); for at ændre et, brug det som udgangspunkt for dit eget:

- **Duplikér** (ethvert mønster med linjer eller en flise, indbygget eller dit eget) åbner et nyt mønster, der starter som en kopi af det, kaldet *NAVN-COPY*; ret det, og klik derefter på **Opret mønster**. Intet gemmes før det.
- **Nyt mønster → Start fra** gør det samme fra listen: vælg det mønster, du vil starte fra, eller *Tomt* for én linje ved 45°.

![Et nyt mønster startet fra et indbygget](shots/hatch-patterns-start-from.webp)

**Slet** (i editoren, eller papirkurven ved et projektmønster i listen) fjerner et af projektets mønstre efter bekræftelse. Et mønster i brug fortæller, hvor mange steder det nævnes: slettes det alligevel, mister materialer, standarder og sæt den skravering, og tegnede skraveringer tager 45°-linjerne (*LINES45*); selve elementerne forbliver som de er, og **Fortryd** bringer det hele tilbage i ét trin. De indbyggede mønstre kan ikke slettes.

### Gem som skraveringsmønster

Tegn mønsteret med linjer, polylinjer, buer og cirkler i en hvilken som helst visning (et murstensforbandt, en flisefuge), markér dem og vælg **Tegn → Udfyldning → Gem som skraveringsmønster** (eller skriv **SAVEHATCH**). Klik på to hjørner til cellen (eller <kbd>Enter</kbd> for tegningens ydre ramme), navngiv det derefter, og vælg enhederne **Tegning** eller **Virkelig størrelse**.

![Gem tegnede linjer som et mønster](shots/save-hatch.webp)

Rette linjer og prikker, der gentages langs cellen, bliver nøjagtige linjefamilier, som en **.pat**-fil til et andet program kan bære. Buer og cirkler danner et flisemønster, som Lapin tegner, DXF bærer som linjer og IFC som den nærmeste skravering.

![Mønsteret er i projektet](shots/save-hatch-result.webp)

**Åbn i editoren** viser det med dets familier.

![Det gemte mønster i listen](shots/hatch-patterns-saved.webp)

Se også [Materialer, teksturer og skraveringer](materials.md), [Snit, facader og 3D](views.md) og [Tegning](drafting.md).
