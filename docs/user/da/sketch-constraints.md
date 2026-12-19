---
title: Skitsebindinger
order: 88
summary: Hold en skitses former sammen med bindinger (vandret, tangent, ens, fast…) og mål, se hvor fri den stadig er, og lad et ændret mål flytte det legeme, der er bygget ud fra den.
---

## Hvad bindinger er

En skitse er den mængde former, der er tegnet i én visning: en plan, et snit, en facade eller et referenceplan. En **binding** (*constraint*) er en regel om disse former, der forbliver sand, mens du redigerer: *denne side er vandret*, *disse to er ens*, *dette punkt ligger på den cirkel*. Et **mål** er en binding med et tal: *denne side er 4 m*. Skitsen løses af motoren, hver gang noget ændres, så det, reglerne binder sammen, flytter sig sammen, og et legeme, et sweep eller en del bygget ud fra skitsen følger med.

Bindinger tilhører skitsen og gemmes med projektet. De skrives ikke til IFC; det gør formerne, som de er løst.

## Værktøjerne i Geometriske bånd

**Studio → Geometriske bånd**, og den samme gruppe på fanen **Tegning**, har ét værktøj for hver slags i to lister: **Geometriske** ▾ og **Mål** ▾; deres bogstaver (CNC, CNH…) starter dem som før. Hvert enkelt beder om det, det har brug for i visningen: klik på et punkt, en kant, en cirkel eller en bue. Den del under markøren lyser op og navngives (*hjørne*, *start*, *slut*, *centrum*, *kant*, *kurve*), og den fanger, som når du tegner. Når valgene er færdige, oprettes bindingen, og værktøjet forbliver aktivt til den næste; **Esc** afslutter det.

![Et værktøj lyser kanten under markøren op og navngiver den](shots/sketch-constraints-pick.webp)

![Gruppen Geometriske bånd på fanen Studio](shots/sketch-constraints-ribbon.webp)

| Værktøj | Du vælger | Resultat |
|---|---|---|
| Sammenfaldende | to punkter | ét punkt |
| Punkt på objekt | et punkt, derefter en linje, cirkel eller bue | punktet bliver på det |
| Vandret, Lodret | en linje, eller to punkter | vandret, lodret |
| Parallel, Vinkelret | to linjer | |
| Tangent | en linje og en bue, to buer eller to ender (en bueside af en polylinje tæller som en bue her og ved Ens, Punkt på objekt, Radius og Diameter) | rører hinanden, skærer ikke |
| Ens | to linjer, eller to cirkler eller buer | samme længde eller radius |
| Symmetrisk | to punkter, derefter en linje eller et punkt | spejlet om det |
| Midtpunkt | et punkt, derefter en linje | i dens midte |
| Fast | et punkt, en linje, en cirkel eller en hel polylinje | holdt fast, hvor den er |

Hvis det andet valg kan forstås på mere end én måde (to former mødes i et hjørne), betyder klikket den første forms del, der passer; klik igen på den anden for at vælge den. Et valg, der ikke kan danne bindingen, afvises på kommandolinjen med besked om, hvad det kræver.

At skrive en kommando virker også: `CNHORIZONTAL`, `CNFIX`, `CDIM`… står i hvert værktøjs værktøjstip.

Gruppen har også **Gør styrende**, **Gør styret**, **EQ** og **Optag bindinger** (nedenfor). De fungerer på samme måde på tegninger i en plan, et snit, en facade eller et referenceplan, på en skitse på en flade i 3D og i en dels skitse:

| Hvor | Bindinger | Styrende mål | Formler | EQ | Fast |
|---|---|---|---|---|---|
| Tegninger i en plan, et snit, en facade eller et referenceplan | gemmes | ja | tal | gemmes (Ens på kæden) | ja |
| En skitse på en flade i 3D | gemmes | ja | tal | gemmes | ja |
| En dels skitse | gemmes i delen | ja | delens parametre (`=W/2`) | gemmes | ja |
| Omrids-, trappe- og vægprofilbrædder | hjælper under tegning, droppes ved Afslut | ja | nej | ja | ja |

![Gruppen Geometriske bånd på fanen Tegning](shots/sketch-constraints-draft-ribbon.webp)

## Et tegnet mål, der styrer

Et mål tegnet med Tegnings værktøjer (`DIMLINEAR`, `DIMALIGNED`), hvis to ender sidder fast på tegnede punkter (en linjes ender, en polylinjes hjørner), kan gøres til et mål i skitsen: markér det og tryk på **Gør styrende** (også i højrekliksmenuen, eller skriv `DRIVING` og vælg det). Det bliver skitsens styrende mål med den værdi, det måler, tegnet dér, hvor det stod (vandrette og lodrette forbliver vandrette og lodrette); dobbeltklik på værdien for at ændre den, og formen følger med. Et mål på en væg eller et andet element forbliver elementets.

Markér et skitsemål og tryk på **Gør styret** (eller **D**, eller **D**-mærket ved siden af det): et, der kom fra et tegnet mål, bliver til det mål igen, måler og sidder på samme objekt som før; ethvert andet bliver et referencemål, vist i parentes. **D** på et styret mål gør det styrende igen ved det, det måler. Hver gang er det ét fortryd-trin.

![Et tegnet mål gjort styrende, sat til 3 m](shots/sketch-constraints-driving.webp)

## EQ i en skitse

**EQ** på en tegnet målkæde, hvis hvert punkt sidder fast på tegnede punkter (højreklik **EQ: fordel ligeligt**, knappen **EQ** eller `EQ` med kæden markeret), fordeler dens punkter ligeligt, mens enderne bliver, og fastholder dem sådan: skitsen får en Ens-binding på hver tre punkter i træk, målt langs kæden, og enhver senere ændring bevarer afstanden. **EQ: vis værdierne** slår dem fra igen. På en kæde, der sidder på vægge eller andre elementer, fordeler EQ dem én gang, som før. Uden en markeret kæde er **EQ** værktøjet Ens: to linjer, eller to cirkler eller buer, holdt til samme længde eller radius.

## Mål

**Mål** er det smarte værktøj: det, du vælger, afgør, hvad det måler. To punkter, eller et punkt og en linje: afstanden. Én linje: dens længde (tryk på **Enter**), eller en anden linje for vinklen imellem dem. En cirkel eller en bue: dens radius. Skriv derefter værdien:

- et tal, med sin enhed hvis du vil (`4 m`, `250 mm`, `45°`);
- `=formel`, i parametrene for den del, hvis opskrift bruger skitsen (`=W / 2`);
- `Navn = værdi` (`Slot = 400`), i en dels skitse i Dele-editoren: delen får en parameter af det navn med den værdi, og målet bindes til den, i ét fortryd-trin. Hvis delen allerede har en parameter af det navn, overtager den værdien;
- **Enter** for at beholde den størrelse, formen har nu;
- `Driven` for et **referencemål**: det måler og styrer ikke.

Nøgleord efter et valg ændrer arten: `X` og `Y` for den vandrette eller lodrette afstand, `D` for diameteren. **Vandret afstand**, **Lodret afstand**, **Radius**, **Diameter** og **Vinkel** er det samme værktøj til én art hver.

Et mål tegnes som et tegnet mål med sin værdi. Et **styret** (reference) mål står i parentes og med stiplede linjer. Et formelmål viser sin værdi, og sin formel, når du peger på det. Vinkler har fortegn, mod uret, i grader.

## Symboler, markering og redigering

Hver anden binding har et lille symbol tæt på det, den holder: **H**, **V**, **∥**, **⊥**, en lås for fast, og tegninger for sammenfaldende, punkt på objekt, tangent og symmetrisk. Symboler, der står sammen, breder sig ud som en vifte, så intet skjuler et andet.

- Klik på et symbol eller et mål for at markere det (Shift tilføjer); **Delete** fjerner markeringen som ét fortryd-trin.
- **Dobbeltklik** på et mål for at redigere dets værdi direkte i det felt, der åbner: et tal eller `=formel`. Et styret mål bliver styrende, når du giver det en værdi, medmindre det ville overbestemme skitsen.
- **Træk** i et mål ved dets værdi eller dets linje for at placere det: det følger markøren og bliver der, hvor du slipper, som ét fortryd-trin. Et mål, du ikke har placeret, står uden for sine former på siden væk fra dem. Et placeret mål beholder sin plads i forhold til det, det måler, og flytter, drejer og spejler sig med sine former.
- Et mål, du har placeret, kan sættes tilbage: markér det og tryk på **A**, eller klik på den lille **A**-knap ved siden af dets værdi (*Automatisk placering*); det står uden for sine former igen, som ét fortryd-trin.
- Øjet på brikken nedenunder skjuler bindingerne i denne visning og viser dem igen. Det huskes for visningen.

![Et mål redigeret direkte](shots/sketch-constraints-edit.webp)

## Hvor fri skitsen er

En brik nederst i visningen siger, hvad løseren har fundet, mens visningen har bindinger, eller et bindingsværktøj er aktivt:

- **N frihedsgrader**: skitsen kan stadig flyttes eller ændres på N måder. De former, der stadig kan flyttes, er blå, og deres frie punkter har en blå prik.
- **Fuldt bundet**: intet flytter sig. Formerne tegnes med blæk.
- **Modstridende bindinger**: to regler kan ikke begge gælde. De involverede former og symboler er røde, og den sidste binding, du prøvede, blev afvist med en besked, der nævner dem.
- **Overflødige bindinger**: en regel, som en anden allerede gør sand; dens symbol er gult. Den gør ingen skade og kan slettes.

![Skitsen efter Vandret og Lodret: fire frihedsgrader tilbage, og dens frie former er blå](shots/sketch-constraints-free.webp)

![Brikken](shots/sketch-constraints-chip.webp)

![Fuldt bundet: symbolerne, de to mål og brikken](shots/sketch-constraints-fixed.webp)

I Dele-editorens browser (**Studio → Dele → Dele-editor**) viser hver skitse sit antal bindinger og de samme ord.

## Et mål styrer legemet

Ændr et mål, og skitsen følger med, og det gør alt, hvad der er bygget ud fra den: her går bredden fra 4 m til 6 m, og den ekstruderede blok følger med.

![Den samme skitse, 6 m bred](shots/sketch-constraints-wide.webp)

![Legemet bygget ud fra den](shots/sketch-constraints-3d.webp)

## At trække

Træk et punkt på en bundet form i dets greb: resten af skitsen følger reglerne, mens du flytter, vist mens du trækker, og resultatet er ét fortryd-trin, når du slipper. Hvis reglerne ikke tillader punktet at gå derhen (et fast punkt, et mål, der ville blive brudt), vises trækket med rødt og årsagen, og det afvises. Andre redigeringer (flyt, trim, forlæng, forskyd, afrund) løses på samme måde. En regel, der ikke kan følge en redigering (dens form blev skåret væk), fjernes med en meddelelse om hvilken og hvorfor; den beholdes aldrig forkert.

**Træk frit**: hold **Alt** nede, mens du trækker et punkt, og trækket gennemføres, selv hvor reglerne ellers ville afvise det. De regler, der står i vejen, droppes (forhåndsvisningen nævner dem: *Træk frit dropper: afstand, fast*), og en meddelelse siger hvilke; de andre gælder stadig, så resten af skitsen beholder sin form. Én **Fortryd** bringer punktet og reglerne tilbage.

## Bindinger mens du tegner

I en skitse (en visning, hvis former bygger et Studio-legeme, en visning, der allerede har bindinger, en dels skitse, eller når du tegner med en rolle som *profil*), gemmes det, hjælperen finder, mens du klikker, som bindinger — slået til som standard. På almindelig tegning (en plan, et snit eller en facade, der endnu ikke er en skitse) er det slået fra som standard, så en CAD-tegning ikke fyldes med bindinger: slå **Optag bindinger** til (i gruppen Geometriske bånd, eller kontakten **CNSTR** på kommandolinjen) for at gemme dem der også. Kontakten læses for den visning, du tegner på: en skitses og almindelig tegnings er adskilte. Det, der gemmes:

- et fang til **slutpunkt** eller **centrum** gør punktet sammenfaldende med det; et fang til **midtpunkt** gør det til den kants midtpunkt; **på kant**, **kvadrant** og **skæring** sætter punktet på objektet; **vinkelret** sætter det på kanten og gør siden vinkelret på den;
- en side tegnet langs **ortho** eller en **polar**-linje er vandret eller lodret;
- en linje tegnet tæt på en anden tegnet linje, i en retning inden for få grader fra den, låser til den og viser et **Parallel**-tip: de to sider gøres parallelle. En linje begyndt på en bue eller cirkel og tegnet langs dens tangent, eller som slutter der, hvor den netop rører en, viser et **Tangent**-tip og gøres tangent til den (ende mod ende, når den starter ved en ende af buen). Ingen af delene tilbydes med ortho slået til;
- en længde eller vinkel, du skriver, bliver til et styrende mål; en indtastet radius bliver en radius; et rektangel indtastet som `@width,height` beholder begge størrelser som styrende afstande;
- **Bue → Tangent** (eller Enter ved første prompt) fortsætter fra enden af den sidste linje eller bue, du tegnede: kun slutpunktet vælges, tangenten, den forlader langs, vises, og samlingen gøres sammenfaldende og tangent ende mod ende;
- en regel, som løseren afviser, mens du tegner, udelades af tegningen, ikke selve tegningen, og en meddelelse siger hvilken og hvorfor (*2 bindinger udeladt: vandret — …*);
- et rektangel består af to vandrette og to lodrette sider, og en linje, der starter, hvor den sidste sluttede, kobles til den.

Hold **Ctrl** (⌘ på en Mac) nede ved et klik for at placere punktet uden bindinger. Kontakten **CNSTR** på kommandolinjen (Optag bindinger) slår det til og fra for det sted, du tegner i. Formen og dens bindinger er ét trin: én **Fortryd** fjerner begge dele. En binding, der ville komme i konflikt med skitsen, udelades; formen tegnes alligevel.

![En linje tegnet fra hjørnet langs ortho-linjen](shots/sketch-constraints-drawing.webp)

## Hvor du går hen herfra

Siden Dele fortæller, hvordan en skitse bliver til en del med parametre, som formlerne i mål bruger.
