---
title: Regler
order: 53
summary: De grænser og valg, Lapins værktøjer foreslår ud fra, gemt som data du kan læse og ændre — trappegrænser, armeringsstål, diametre og kroge, tages mindste hældninger, boltkvaliteter, lastfaktorer og nyttelaster; en pakke til dit land; kontrolleret op mod projektet, aldrig påtvunget det.
---

Lapins værktøjer arbejder ud fra tal: hvor høj en stigning højst må være, hvilke ståltyper en stang kan laves af, en tagdæknings mindste hældning. **Administrer → Projektindstillinger… → Regler…** viser de tal som tabeller, så du kan se dem, tilpasse dem til dit lands norm eller din tegnestues praksis og beholde dem i projektet.

![Administrer → Projektindstillinger… → Regler](shots/rules-dialog.webp)

> Alle værdier i Regler er **vejledende**. Dem, Lapin leverer, er skrevet af Lapin, ikke hentet fra en normbog; dem, du selv angiver, er dine egne. Kontrollér dem op mod den gældende norm, før du baserer noget på dem.

## Intet nægtes

En regel er et forslag. Trappeværktøjet sigter mod den stigning, reglerne nævner, en ny stang tager det stål, de oplister, et tag under sin tagdæknings mindste hældning giver en advarsel. Du kan altid tegne, hvad du vil: værktøjerne foreslår og advarer, de nægter aldrig.

## Pakkerne

En **pakke** er et sæt regler med et navn: alle sammen eller kun nogle (det, den udelader, kommer fra pakkerne under den og derefter fra Lapins).

- **România (vejledende)** er Lapins egen pakke, markeret *Lapin, vejledende*. Den indeholder de værdier, værktøjerne altid har brugt (STAS 2965 og NP 063 for trapper, SR EN 1992-1-1 for stænger). Den er skrivebeskyttet: **Duplikér** laver en kopi i projektet til at ændre.
- **Dette projekt** viser de pakker, du har lavet. De rejser med i projektfilen.

Vælg en pakke i listen til venstre for at se den. **Brug i dette projekt** gør den til den, værktøjerne læser (*I brug* markerer den). **Duplikér** kopierer den viste pakke, **Slet** fjerner en af dine egne (projektet går tilbage til Lapins, hvis den var i brug), og **Navn** og **Beskrivelse** på dine egne pakker kan redigeres sammen med det, pakken siger om sig selv: dens **Land**, **Reglernes udgave** som dens værdier blev aflæst fra (regler ændrer sig: en pakke nævner den, den følger), dens **Sprog** (en tobogstavskode såsom sv) og dens **Kilder, én pr. linje**. De følger med pakken i dens fil.

**Eksportér…** skriver pakken som en `.lapinrules`-fil, og **Importér…** læser én ind igen som en pakke i projektet: sådan rejser en tegnestues eller en kollegas regler mellem projekter.

## Flere pakker på én gang

Et projekt kan læse flere pakker stablet oven på hinanden: et lands pakke nederst, en tegnestues ovenpå, og Lapins værdier under dem alle. Hver værdi kommer fra den øverste pakke, der har den, derefter dem nedenunder, derefter Lapins. Så en pakke behøver ikke rumme alt: en tegnestuepakke, der kun ændrer stigningen på boligtrapper, overlader enhver anden værdi til pakkerne nedenunder.

**Pakker dette projekt læser** viser stakken med den øverste først. **Stabl øverst** lægger den viste pakke oven på dem, projektet læser; pilene flytter en pakke op eller ned, og × tager den ud af stakken (pakken bliver i projektet). **Brug i dette projekt** gør den viste pakke til den eneste, projektet læser. Hver ændring er ét trin af fortryd.

**Hvor hver værdi kommer fra** viser, for den åbne fane, hver værdi, som projektet læser den, og den pakke den kommer fra (*Lapins værdier* for én, ingen pakke angiver). En af dine pakker, der indeholder en fane, kan opgive den med **Overlad til pakkerne nedenunder**: dens værdier kommer derefter fra pakkerne under den.

![To pakker stablet og hvor hver værdi kommer fra](shots/rules-stack.webp)

## Hvad en pakke indeholder

En fane for hver del af pakken, som projektets moduler læser:

- **Trapper.** Én kolonne for hvert **Trappesæt** (bolig, offentlig, indgang og rampe, samt de sæt du tilføjer med **Nyt sæts navn**): stigning, grund og trinlængde (2 stigninger + én grund), hver med sin mindste, tilstræbte og største værdi, mindste bredde, frihøjde, færreste og fleste stigninger i et løb og stejleste hældning. En mindste værdi over sin største afvises med besked herom. En trappetype vælger sit sæt på fanen **Regler** (se [Trapper og ramper](stairs.md)).
- **Armering.** De **Tilbudte stål** og **En ny stangs stål**; for hvert stål dets eget **Symbol**, **fyk** og **Duktilitet** (et stål med et symbol skriver sine stænger med det, så `4-RB9` og `4-DB16` kan stå i ét projekt, mens resten af etiketten er som notationen siger; dets fyk er det, betonkontrollerne tager, når Beregningsværdier siger *fyk fra stængernes stål*; tomt: notationens symbol, Lapins fyk for sine egne stål), de **Tilbudte diametre**, **Dornen** (bukkediameteren, en faktor af Ø efter stangens diameter) og **Krogene** (den lige ende, en faktor af Ø efter krogens vinkel) samt **Mindste krogende**. Listerne Stål og Diameter i stangværktøjerne og i Egenskaber er disse; en ny stang tager stålet, krogenderne og, når dornen afviger fra Lapins, bukkeradiussen herfra (se [Simpel armering](rebar.md)).

![Et ståls eget symbol, fyk og duktilitet](shots/rules-steels.webp)

- **Tage.** Den **Mindste hældning** for hver **Tagdækning**: et tag under den giver en advarsel, da det muligvis ikke afleder vand.
- **Belastninger.** De **faktorsæt**, som lastkombinationerne læser (se [Belastninger](loads.md)): Lapins `en` (EN 1990 Anneks A1, anbefalede værdier) og `cr0` (CR 0-2012), samt de sæt du tilføjer med **Nyt sæts navn** (hvert startet fra det viste). For det valgte sæt: dets **Etiket**, γG,sup, γG,inf, γQ, ξ og **Udtrykket** (6.10, eller 6.10a og 6.10b), som et projekt starter med; **γd efter sikkerhedsklasse**, til regler der lægger sikkerhedsklassen på lastsiden (γd ganger de ugunstige laster i brudgrænsetilstandskombinationerne; ingen klasse, γd 1); **ψ for sne efter stedets s0,k**, til regler der giver ψ for sne ud fra snelasten (ingen zone: tabellens ψ; med zoner tager stedets s0,k den sidste zone, den når); **ψ efter kategori**; og **Nyttelasterne, qk** for hver anvendelseskategori. Et projekt vælger sit sæt og sin sikkerhedsklasse under Belastninger → Kombinationer. Lapins to sæt rummer nøjagtigt de værdier, kombinationerne altid har brugt, så et projekt giver de samme kombinationer med Lapins pakke som med en kopi af den.

  Hvor dine regler skriver deres kombinationer som en liste i stedet for som EN 1990's udtryk (en faktor på hver gruppe af laster, såsom 1.5 (DL + LL) og 1.2 (DL + LL + WL)), skriver du dem under **Opførte kombinationer**, én pr. linje: `navn | G=1.5 Q=1.5`, eller `navn | sls-characteristic | G=1 Q=1` for en anvendelsesgrænsetilstand. G er de permanente laster, Q nyttelasterne, S sneen, W vinden; en gruppe, som en linje ikke nævner, deltager ikke. Et sæt med en liste danner sine brudgrænsetilstandskombinationer ud fra listen (én for hver vindretning eller snefordeling), ikke ud fra udtrykket og γ; uden anvendelseslinjer dannes disse stadig ud fra ψ. Seismiske kombinationer forbliver projektets egne.

![Opførte kombinationer i et sæt](shots/rules-combinations.webp)

![Fanen Belastninger i en pakke](shots/rules-loads.webp)

- **Klima.** En liste over regioner, for Sverige kommunen, for et andet land dets amt, kommune eller lokalitet: **Regionerne er** navngiver dem (Kommune, Amt), og hver række giver en regions **sk** (den karakteristiske snelast på terræn, kN/m²) og **vb,0** (basisvindhastigheden, m/s; qb = ½ · 1,25 kg/m³ · vb,0² vises ved siden af) eller, hvor dine regler giver trykket, dens **qb** (kN/m²). Tilføj en region med **Ny regions navn**, eller **Indsæt en liste…** med linjer kopieret fra et regneark (navn, sk, vb,0, kolonnerne adskilt af tabulatorer eller semikolon; en overskriftslinje udelades, en allerede opført region tager de indsatte værdier). Et projekt vælger sin region under Belastninger → Sne og vind (se [Belastninger](loads.md)). Lapins egen pakke oplister ingen regioner.

![Fanen Klima i en pakke](shots/rules-climate.webp)

- **Tilgængelighed.** En dørs mindste frie bredde (indvendigt i dens karm, som dens mærker skriver `{clearWidth}`), en gangs mindste bredde (et rum af de funktioner, som **Gange er rum med funktionerne** nævner, Cirkulation som standard, på det smalleste sted, til dets overflader), **Vendediameter, diameter** som et rum af de nævnte funktioner skal kunne rumme (opholdsrum, soveværelser, køkkener, badeværelser, toiletter og gange som standard), og om **Ramper** kontrolleres op mod trappesættet rampe (dets stejleste hældning og mindste bredde, så grænsen skrives én gang). En tom værdi kontrolleres ikke: Lapins egen pakke kontrollerer ingen af disse, så et projekts kontrol forbliver, som den var, indtil en pakkes værdier siger andet.

![Fanen Tilgængelighed i en pakke](shots/rules-accessibility.webp)

- **Flugtveje.** Hvad dit brandreglement siger om udgange og bredder (trin 1 af flugtvejene: kapaciteter, ingen ruter sporet endnu). **Personer efter rumfunktion**: det gulvareal en person optager (m² pr. person) eller et fast antal, efter rummenes funktioner; tilføj en funktion, eller **Indsæt en liste…** (funktion, m² pr. person, eller personer i en tredje kolonne). **Bredder**: den frie bredde personerne kræver, pr. person og i trin (en mindste bredde op til så mange personer, derefter en bredde lagt til for hver så mange påbegyndte personer; den største af de to tages), en flugtvejsdørs mindste frie bredde, en beskyttet trappes mindste bredde, antal personer hvorfra et rums døre dimensioneres samlet, samt et stort rums døres mindste frie højde. **En etages udgange**: den bredeste regnet som blokeret, når en etage har to eller flere (den forsigtige standard, så længe ruterne ikke er sporet), eller alle talt med. **Afstande** (målt fra trin 3): langs ganglinjen, i en afstand fra væggene, eller lige × en faktor. **Bygningens klasser og deres gangafstandsgrænser**: de brandklasser og rutekategorier dit reglement skelner imellem, og for hver klasse (og kategori) den længste gangafstand med én udgang, med flere og den længste blinde gang. Lapins egen pakke rummer intet af dette, så intet kontrolleres, før din pakke siger det. Et eksempel på en ungarsk pakke (OTSZ, vejledende, fra en brugers værdier: breddetabellen, døren på 900 mm, dørene på 1,95 m for rum over 50 personer, klasserne A–E) ligger i `docs/examples/escape-routes/` i Lapins repositorium: importér den og udfyld personfaktorer og gangafstandsgrænser fra den gældende tekst.

- **Notation.** De tekster, tegninger og skemaer skriver, for et land eller en tegnestue: stangsymbolet og hvordan en etiket skriver antallet (`4-DB16`), afstanden (`@ 150 c/c`), et skemas overskrifter, en kotes fortegn. Pakkens tekster ligger under projektets egne (blokken **Notation** i Armeringsindstillinger og i Koter: en forudindstilling eller en tekst valgt dér går forud for pakkens; en tekst, pakken giver, er markeret *Fra reglerne* dér). Hver notation (Armering, Koter…) viser pakkens **Forudindstilling** og et felt for hver tekst med de pladsholdere, den læser: skriv pakkens egen tekst dér, eller lad det stå tomt for forudindstillingens eller Lapins; **Ryd denne notation** fjerner pakkens forudindstilling og tekster. En tekst, der nævner en pladsholder, dens notation ikke læser, markeres med et rødt `{token} ?`, og reglernes kontrol melder om det. **Overtag projektets notation** kopierer det, projektets notation rummer, ind i pakken, så du også kan indstille notationen én gang dér, hvor du ser den tegnet, og derefter gemme den i pakken. En formel virker i en pakkes tekst som i projektets: `{= if(steel == 'SR24', 'RB', 'DB')}{d}` skriver RB før en glat stangs diameter og DB før de andre. Lapins egen pakke rummer ingen.

![Fanen Notation i en pakke](shots/rules-notation.webp)

- **Bolte.** De boltkvaliteter, en stålsamling kan tildeles (Lapins 4.6, 5.6, 8.8 og 10.9; dine egne, såsom A325 eller A490, tilføjet pakken). Fanen oplister kvaliteterne som en kolonne af navne: ændr et navn på stedet, **Fjern denne kvalitet fra listen** med × (én kvalitet bliver altid), eller skriv en **Ny kvalitet** og tryk på Enter eller **Tilføj kvaliteten**. En stålsamlings liste af kvaliteter i dens egenskaber og i hallens samlinger er denne liste (en kvalitet, en samling allerede har, forbliver tilbudt for den). Lapins egen pakke er skrivebeskyttet: Duplikér den for at ændre kvaliteterne.

## Kontrollér projektet

**Kontrollér projektet** oplister det, projektet har, som afviger fra de gældende regler, grupperet efter modul: en trappetype hvis stigning ikke er pakkens, en stang af et stål pakken ikke tilbyder, et tag under sin mindste hældning, en stålsamling med en boltkvalitet pakken mangler, og, når pakkens Tilgængelighed siger det, en dør smallere end dens mindste frie bredde, en rampe stejlere (eller smallere) end rampesættet, en gang smallere end dens mindste bredde, et rum der ikke kan rumme vendediameteren, samt, når pakkens Flugtveje siger det, en etage hvis udgange er for smalle til dens personer (eller som ingen har), en flugtvejsdør smallere end dens mindste bredde, et stort rums døre for smalle tilsammen eller for lave, en beskyttet trappe for smal, en brandklasse i projektet som pakken ikke oplister, og for hver kontrolleret etage en note om, at tilgængelighed til udgange og udganges uafhængighed endnu ikke er verificeret. Klik på en linje for at markere det element, den taler om. Kontrollen ændrer intet.

## Flugtvejskapaciteter

**Arkitektur → Rum → Flugtvejskapaciteter…** viser flugtvejenes trin 1 for hele projektet, udregnet ud fra de gældende regler, hver gang det åbnes (intet lagres):

- **Bygningen**: projektets **Brandklasse**, **Rutekategori** og **Sprinkleranlæg**, som reglernes gangafstandsgrænser læses efter; grænserne for den klasse vises (de kontrolleres, når ruterne er sporet). En klasse, pakken ikke oplister, beholdes, og Kontrollér projektet siger det.
- **Etager**: hver etages personer (rummene med en ikke-opført funktion vist som `+n ?`), dens udgange med deres frie bredder, den bredde dens personer kræver, hvad udgangene giver (minus den bredeste, når den regnes som blokeret), og om det er nok.
- **Skema over flugtvejskapaciteter** og **Skema over personbelastninger** opretter de to tabeller som skemaer (projektbrowseren, under Skemaer) til tegningsark og eksporter.

Dataene kommer fra elementernes egenskaber i deres afsnit **Flugt**, hver ændring ét trin af fortryd: en dør er en **Etageudgang**, en **Slutudgang**, **Ikke en flugtvejsdør** (en elevators, et skabs: udeladt af kontrollerne) eller en almindelig dør på vejen, med dens frie åbning vist; et rum viser sine personer og hvor de kommer fra, tager sit eget antal (**Personer, indtastet**) og kan være et **Sikkert område** (en beskyttet forhal, det fri: det tæller ingen); en trappe kan være en **Beskyttet trappe**. I IFC skriver en udgangsdør `Pset_DoorCommon.FireExit`, en beskyttet trappe `Pset_StairCommon.FireExit`, et rum sit `Pset_SpaceOccupancyRequirements.OccupancyNumber`, og Lapins sæt `Lapin_Egress` udgangens art og det sikre område.

Om hvert rum når frem til en udgang, gangafstandene og de blinde gange kommer med de næste trin (docs/plan-escape-routes.md); indtil da siger kontrollen, at tilgængelighed til udgange og udganges uafhængighed ikke er verificeret.

## Anvend på trappetyper

En trappetype beholder de regler, den blev lavet med, så en ændring af pakken ikke flytter en trappe, der allerede er tegnet. **Anvend på trappetyper** kopierer de gældende regler ind i hver trappetype, hvor hver beholder sit sæt, i ét trin af fortryd. Lapin fortæller, hvor mange typer der ændrede sig, eller at hver allerede følger reglerne.

![Kontrollér projektet](shots/rules-check.webp)

## En pakke til dit land

Lapin leveres med én pakke, Rumæniens, og dens værdier er vejledende. For at arbejde efter et andet lands regler laver du en pakke af dem. Et lands regler kan komme som én pakke eller som små dele (belastninger, trapper, armering, notation…), der hver kun indeholder sine egne faner, så en bruger stabler de dele, der er brug for:

1. **Duplikér** *România (vejledende)* og navngiv kopien efter landet, delen og udgaven, såsom *India, loads (IS 875-2)*. Udfyld **Land**, **Reglernes udgave**, **Sprog** og **Kilder, én pr. linje** (reglementet, dets årstal, et link).
2. Ændr fanerne til dine regler: trappe-, rampe- og indgangssættene, stålene, diametrene og krogene, tagenes mindste hældninger, boltkvaliteterne, belastningerne (et eget faktorsæt med dets γd efter sikkerhedsklasse og dets ψ for sne efter s0,k, eller dets opførte kombinationer; nyttelasterne), klimaet (sk og vb,0 efter region), tilgængeligheden (dør- og gangbredder, vendediameteren, ramper kontrolleret) og notationen (skriv den på fanen Notation, eller indstil den i projektets Notation-blokke og brug derefter **Overtag projektets notation**). For en delpakke bruges **Overlad til pakkerne nedenunder** på hver fane, den ikke ændrer.
3. **Brug i dette projekt** (eller **Stabl øverst** over en anden del), vælg derefter det nye faktorsæt under Belastninger → Kombinationer og stedets region under Belastninger → Sne og vind, og klik på **Kontrollér projektet**.

Indtast værdierne selv, én efter én, fra den gældende udgave. Kopiér ikke en norms tekst eller hele tabeller ind i en pakke: visse myndigheders forskrifter er frie at citere, men standarder (EN og deres nationale udgaver) er ophavsretligt beskyttet, og en pakke forbliver lille med sine kilder nævnt. En pakke er altid markeret vejledende: dens værdier er dit ansvar at kontrollere.

For at dele pakken kan du **Eksportér…** den som en `.lapinrules`-fil til dine kolleger, eller tilbyde den til enhver Lapin-bruger gennem [udvidelsesbutikken](extensions.md): dens manifest er af arten `rules`, siger `"indicative": true`, angiver en licens såsom `CC0-1.0` eller `CC-BY-4.0` og sprogene i dens tekster (`"languages": ["sv"]`), og sendes som et pull request til kataloget. Den gennemgås, før den bliver optaget på listen.
