---
title: Python-skript
order: 127
summary: Styr Lapin med Python från panelen Skript, ett utvecklartillägg: en anteckningsbok med Python-, Markdown- och AI-celler som kör din egen Python, där varje körning är ett ångrasteg.
---

<!-- video python-automation -->

## Välj din Python

Lapin kan styras med Python: varje verktyg är ett kommando, och ett skript skickar samma kommandon. Panelen **Skript** är aktiverad från start: knappen **Skript** finns under **Vy → Utvecklare** och i snabbverktygsfältet vid fönstrets vänstra kant (efter de nio numrerade verktygen, bredvid **Grafer**), och den kräver ingen särskild växel. **Utvecklartillägg** under **Allmänt** i **Arkiv → Inställningar…** kan slå av och på den. Välj vilken Python som ska användas på sidan **Python** (**Python…** under växeln öppnar den).

![Inställningar → Avancerat: de Python-installationer som hittats på datorn](shots/python-preferences.webp)

- **Python**: den Python som panelen kör, din egen, **3.11 eller nyare**; Lapin installerar varken Python eller några paket. Sidan listar de Python-installationer som hittats på datorn, var och en med sin version: `python3`, från python.org och Homebrew, miljöer från **conda**, **mamba** och **micromamba** (`miniconda3`, `anaconda3`, `miniforge3`, `micromamba`), pyenv-versioner, virtuella miljöer samt sådana som använts tidigare. En äldre version än 3.11 visas i listan men kan inte väljas. Välj en, behåll **Hittade automatiskt**, eller skriv en sökväg eller ett kommando under **Övrigt** (till exempel en virtuell miljös `python`); **Leta igen** söker på nytt efter att du har installerat en. Hämta Python från [python.org](https://www.python.org/downloads/) om du saknar det.
- **Extern redigerare**: redigeraren som **Öppna i extern redigerare** använder, som ett kommando (`code` för Visual Studio Code). Lämnas det tomt används systemets textredigerare.

Python körs endast i skrivbordsappen: i Lapin för webbläsaren informerar panelen om detta.

## Panelen Skript: en anteckningsbok

Öppna **Vy → Skript**. Anteckningsboken öppnas som en vy bredvid planen eller 3D-vyn, så att fönstret delas i två delar; den kan flyttas till ett eget fönster precis som vilken vy som helst. Dess rubrikrad visar vilken Python den hittat, eller varför den inte hittat någon.

![Panelen Skript efter en körning: fyra väggar, ett ångrasteg](shots/python-panel.webp)

- **Mina** och **Projektets**, till vänster (den första knappen i rubrikraden visar eller döljer dem): dina egna skript och anteckningsböcker, vanliga `.py`-filer som sparas i Lapins mapp på den här datorn, samt projektets egna. Klicka på en för att öppna den; **Ny anteckningsbok** utgår från ett exempel.
- **Cellerna**, i mitten. En anteckningsbok är en lista med celler, var och en med sina egna knappar:
  - **Python**: kod, med färger och indrag. Skriv `lapin.` så föreslår den vad Lapin erbjuder (kommandona i varje modul för din utgåva, samt dess egna anrop); `lapin.architecture.` föreslår arkitekturkommandona med sina argument. Endast den cell du klickar i redigeras; övriga visar sin kod. En lång cell växer till ungefär två tredjedelar av fönstret och skrollar sedan inuti; dra i dess nedre högra hörn för att göra den högre eller lägre.
  - **Markdown**: anteckningar, rubriker, listor, tabeller och kod, formaterade; **Redigera** (eller dubbelklick) redigerar dem, **Förhandsvisning** eller **Shift+Enter** visar dem formaterade igen.
  - **AI-prompt → Python**: en begäran med dina egna ord, som en modell i din egen Ollama översätter till Python i cellen nedanför (se *AI-celler* nedan).

  **+ Kod**, **+ Text** och **+ AI-prompt** under den sista cellen lägger till en cell; pilarna flyttar en cell uppåt eller nedåt, och papperskorgen tar bort den.
- **Terminalen**, längst ned (dra i dess övre kant för att ändra höjden, **Visa eller dölj terminalen** i rubrikraden): **Terminal**, det som varje körning skriver ut, felmeddelanden med radnummer, samt en rad där du kan skriva Python direkt (**Enter** kör, **Shift+Enter** börjar en ny rad, **Upp** och **Ner** hämtar tidigare rader), och **Inspelare**.

En anteckningsbok sparas som en enda `.py`-fil, med cellerna markerade av `# %%`-rader (`# %% [markdown]` för anteckningar, `# %% [prompt]` för en begäran), på samma sätt som Jupytext och Visual Studio Code skriver dem. Ett skript utan sådana rader öppnas som en enda Python-cell och sparas som det var, så varje tidigare skrivet skript fungerar precis som förut; det cellerna skrev ut sparas inte i filen. Ge anteckningsboken ett namn och välj **Spara** under Mina; **Öppna i extern redigerare** öppnar filen i din redigerare, och det du sparar där läses in i panelen igen.

I panelen är `lapin` paketet `lapinbim` som redan finns laddat, och varje cell, terminalraden och nästa körning delar samma namnrymd. Samma skript kan köras från en terminal med `import lapinbim as lapin` medan Lapin är öppet.

```python
# %%
storey = next(s.id for s in lapin.model.storeys if s.elevation == 0)
corners = [(0, 0), (8, 0), (8, 6), (0, 6)]
for (x1, y1), (x2, y2) in zip(corners, corners[1:] + corners[:1]):
    lapin.architecture.add_wall(storey_id=storey, x1=x1, y1=y1, x2=x2, y2=y2, height=2.8)
len(lapin.model.walls)
```

Den sista raden i en cell visas under cellen om den ger ett värde, precis som i Jupyter. Längder anges i meter och vinklar i grader, oavsett vilken enhet projektet visar.

## Kör, Stoppa, Starta om, Ångra

- **Kör** på en cell (**Shift+Enter** eller **Ctrl+Enter** i den) kör den cellen. Allt den gör blir **ett ångrasteg**: ett **Ångra** tar bort alltihop. Det den skriver ut visas under den, och dess nummer (`[1]`, `[2]`…) visar i vilken ordning cellerna kördes; en cell som ändrats efter sin senaste körning markeras med `•`.
- **Kör alla** kör alla Python-celler uppifrån och ned som **ett ångrasteg** uppkallat efter anteckningsboken.

  ![Ett Ångra tog bort körningens fyra väggar](shots/python-undo.webp)

- Medan ett skript körs ägs modellen av skriptet: om du använder ett verktyg i fönstret nekas det med *Ett skript redigerar modellen*; vyer, markeringar och förteckningar fungerar som vanligt.
- En körning som misslyckas behåller **ingenting** av vad den gjorde: modellen förblir som den var före körningen, och cellen visar felet med den aktuella raden markerad.
- **Stoppa** avbryter körningen; inget av det den gjorde sparas. Ett skript som inte stannar inom två sekunder får sin Python-process avslutad.
- **Starta om** startar Python på nytt: de namn som cellerna och terminalen sparat glöms bort. **Starta om och kör allt** gör båda delarna, vilket är ett bra sätt att kontrollera att anteckningsboken körs rent uppifrån och ned på egen hand.

### Att köra igen ersätter det cellen skapade

En cell som körs en andra gång lägger inte till en andra kopia: i sitt enda ångrasteg tar den först bort det den skapade vid förra körningen, återställer de värden den ändrade på andra element, kör koden och ger det den nu skapar **samma id:n** som tidigare (den första nya väggen tar den första gamla väggens id och så vidare), så att etiketter, mått, ritningsblad och förteckningar som pekade på de gamla elementen fortsätter att fungera. **Ångra** tar tillbaka det föregående resultatet i sin helhet. **Kör alla** gör samma sak för varje cell, fortfarande som ett enda ångrasteg.

- En cell som ska lägga till varje gång (till exempel en pelare till per körning) markeras `# %% append`: då ackumuleras dess körningar.
- En cell som bygger ett hus via ett [skal](shell.md) behåller sitt hus när den körs igen: skalet och det som byggts tillhör skalet, inte cellen, så de tas inte bort; cellen som hämtar skalet via dess namn (`lapin.shell.get`, annars `create`) hittar det, och `build()` uppdaterar huset på plats med samma id:n.
- Om du för hand har ändrat ett element som cellen skapat (flyttat, bytt namn på eller redigerat det), frågar körningen först: **Ersätt dem** (cellens nya resultat), **Behåll mina** (ditt element blir kvar och tillhör dig hädanefter) eller **Avbryt körningen**.
- Ett värde som cellen ändrade på ett av dina element, och som någon har ändrat igen sedan dess, behålls som det är, och terminalen meddelar detta.
- På en kodcell kan **Markera det som den här cellen har skapat** markera dess element i vyerna, och **Ta bort vad denna cell skapade** tar bort dem (ett ångrasteg).
- Det varje cell skapat sparas i projektet för projektets egna skript (sparas i filen, skrivs aldrig på elementen eller i en IFC-export); för en anteckningsbok från din mapp eller en ny anteckningsbok sparas det bara under den pågående sessionen.

### Resultatceller

En cell kan visa vad den har räknat ut i en **resultatcell** under sig: värden med enheter, tabeller, anteckningar, små diagram och bilder av vyer, skrivna med `lapin.out`:

```python
lapin.out.value("A_slab", 84.2, "m²", label="Floor area")
lapin.out.table(rows, columns=["Mark", "Length", "Volume"], total=True)
lapin.out.md("All 12 beams pass")
lapin.out.chart(x=spans, y=moments, kind="bar", title="M_max per span")
lapin.out.view("Ground floor", scale=100)       # a picture of the view, drawn by Lapin as it prints
```

- Första körningen skapar resultatcellen under kodcellen; varje efterföljande körning rensar den och fyller den igen i cellens enda ångrasteg, så **Ångra** återställer föregående resultat. `lapin.out.to("loads")` skriver till en annan resultatcell.
- En längd i meter (enhet `m`) visas i projektets enheter; övriga enheter visas så som du skriver dem.
- Håll muspekaren över resultatets list för att se vilken cell som skapade det, när, med vilken version av Lapin och med vilken kod. **Inaktuellt** markerar ett resultat vars cellkod eller modell har ändrats sedan det skapades: kör cellen igen.
- En projektanteckningsbok behåller sina resultat i projektet (sparas i filen, läsbara utan Python, aldrig i en IFC-export); en anteckningsbok från din mapp eller en ny anteckningsbok behåller dem bara under sessionen.
- En AI-prompt under en resultatcell ser dess sammanfattning (första raden, värden med enheter, storleken på dess tabeller), aldrig hela tabellen.
- **Rensa resultatet** tar bort det (ett ångrasteg); cellen ligger kvar tom till nästa körning.
- Ett resultat från projektet kan visas i ett skriftligt dokument: **Infoga → Resultat från anteckningsbok…** i dokumentredigeraren ([Resultat från anteckningsbok i ett dokument](documents.md#anteckningsboksresultat-i-ett-dokument)). Dokumentet visar resultatet så som det sparades, markerar det när det är inaktuellt, och dess **Uppdatera** öppnar den här anteckningsboken och kör cellen.

### Beräkningsceller

**+ Beräkning** lägger till en cell med beräkningsrader med enheter, en per rad, precis som på papper:

```
# Beam B1
L = 6.0 m
q = 12 kN/m        # from the slab
M = q·L²/8 | kNm
```

Kör den (**Kör** eller **Shift+Enter**) så visas varje rad med sina värden insatta: `M = q·L²/8 = 12 kN/m · (6.0 m)² / 8 = 54.0 kNm`. Dubbelklicka på raderna för att redigera dem.

- **Enheter**: längder (m, cm, mm, km), areor och volymer (`m²`, `m³`), yttröghetsmoment (`cm⁴`, `mm⁴`), massor (kg, t), krafter (N, kN, MN), spänningar (Pa, kPa, MPa, GPa, `N/mm²`), moment (kNm, `kN·m`), laster (`kN/m`, `kN/m²`, `kN/m³`), tider (s, min, h), vinklar (°, rad) och `%`. Skriv `²` eller `^2`, `·` eller `*`, `√x` eller `sqrt(x)`.
- **Kontrollerade**: att addera en längd med en kraft ger ett felmeddelande som säger det; raden rödmarkeras där felet finns, och raderna efteråt fortsätter ändå.
- **Visas i en rimlig enhet**: ett resultat får enheten från det som skapade det (`kN/m · m²` ger `kNm`); begär en annan efter ett lodstreck: `σ = F/A | MPa`, eller ange antal decimaler: `| kNm 0.00`.
- En rad som börjar med `#` är en anteckning; `#` efter en formel är dess kommentar; en rad utan `=` visas med sitt värde.
- **Inget Python behövs**: Lapin beräknar raderna själv, så en beräkningscell fungerar även utan Python. En beräkningscell läser namnen från beräkningscellerna ovanför den.
- **Med Python**: vid **Kör alla** (och Kör, när Python väl har startats) blir namnen den definierar vanliga Python-tal i SI-enheter för cellerna nedanför (`M` blir `54000.0`, i N·m); `lapin.calc.values["M"]` innehåller dess enhet och hur den visas. Den läser tal från Python-cellerna ovanför den; ett Python-tal har ingen enhet, så ge det en på raden: `L = span · m`.
- Formlerna följer samma regler som parametrar och levande text, med tillägg för enheter; enheter fungerar endast i beräkningsceller.
- **Anteckningsvy** visar raderna med deras värden, och **Skapa ett dokument** skriver in varje rad i dokumentet så som den visas. En AI-prompt under en beräkningscell ser dess rader och värden.

### Rumsplaneringsceller

**+ Planlösning** lägger till en cell som beskriver ett hus planlösning som en kort text: stommens axlar, rummen du vill ha och hur konturen för varje våning delas in i rum. En liten AI-modell skriver sådan text bra, och du läser den med ett ögonkast:

```
x: A=0, B=+4.20, C=+3.60
y: 1=0, 2=+3.60, 3=+4.20

living  = room Living 16 "Living room"
kitchen = room Kitchen 13
hall    = room Circulation 7 "Hall"
stair   = stair
terrace = outdoor terrace

P: x@B [ y@2 [kitchen, living], y@2.40,4.80 [wc, hall, stair] ]
P edge kitchen|living: open
E: x@B [ y@2 [bed1, terrace], y@2.40,4.80 [bath, hall, stair] ]
```

- **Axlar**: `x:` är de vertikala axlarna, `y:` de horisontella; `+4.20` betyder 4,20 m efter föregående axel. Ett namn från en beräkningscell ovanför kan användas: `B=+bay`.
- **Rumsprogrammet**: en rad per utrymme, `id = room Function area "Name"`; `stair` för trappan, `outdoor terrace` (eller `loggia`, `balcony`, `porch`) för en uteplats. Ett utrymme som du bara namnger i en våning gissas utifrån sitt id (`bed2`, `wc`, `hall`).
- **En vånings snitt**: `x@B [a, b]` delar vid axel B i en västlig och en östlig del; `y@2.40,4.80 [a, b, c]` delar två gånger i tre delar, från söder till norr. En position är en axel, meter (snappat till 10 cm) eller `B+1.20`. `.` lämnar en del tom.
- **Block**: `E + terrace: A..B, 1..2` ger en rektangel till ett utrymme (en L-form är två block); `E - …` tömmer ett.
- **Kanter**: linjer mellan rum på en axel blir bärande väggar, andra blir mellanväggar, konturen blir ytterväggar; `P edge kitchen|living: open` lämnar ingen vägg där (en rumsavgränsningslinje), `glazed` ger en glasvägg och `railing` ett räcke.

**Kör** ritar upp planen under cellen: varje våning (flikarna **P**, **E**) med färglagda rum, deras namn och areor mot sina mål, väggarna efter roll, byggnadens kontur, och med streckad linje det som våningen ovanför lämnar otäckt (en terrass). Fel visas med sitt radnummer. När Python är startat innehåller cellens id (`house` här) planlösningen för cellerna nedanför. Ritningen är också en redigerare, med samma verktyg som Arkitektur → Rumsplanering (se Rum): dela, flytta en linje, måla, placera ett block, byt plats, lås, linjernas roller, våningar; varje åtgärd skriver om cellens text, **Ångra** under ritningen stegar tillbaka, och **Text** öppnar texten för handredigering.

**Justera** rätar upp en grov planlösning: den flyttar linjerna mellan rummen mot varje rums målarea (dess **nettoarea**, innanför väggarna, så som det byggda resultatet blir), samtidigt som vilka rum som gränsar till varandra bevaras. Väggar på axlar ligger kvar på sina axlar, medan andra linjer läggs på 10 cm-steg; rummen behåller en rimlig minsta bredd och proportion för sin funktion (standardvärdena är vägledande: skriv `width=2.70` eller `ratio=1.8` på ett rums programrad för att ange egna) och en dörrbredd på sin vägg mot hallen; ett rum markerat `locked` på sin rad flyttas inte, och trappan stannar på samma plats på alla våningar. Förslaget ritas streckat över din planlösning, med varje rums area före, efter och dess mål, samt vad som inte kunde uppfyllas och varför. **Godkänn** skriver in det i cellen; **Avbryt** behåller din planlösning som den var. I kod ger `adjust(house, rules)` samma förslag (`["text"]`, `["layout"]`) utan att ändra något. Den strävar även efter att uppfylla kraven (en dörrs 0,90 m, en bredd, en area: sådant som flyttade linjer kan lösa) och bryter aldrig ett krav som redan är uppfyllt; `["checks"]` anger hur många som brister före och efter, vilka den åtgärdar (`["fixed"]`) och vilka som fortfarande brister, samt `["unmet"]` med orsaken: `"cut"` när det krävs ett annat snitt (rum som rör vid varandra men inte borde göra det, eller tvärtom), `"role"` när en sida behöver en annan roll.

En kodcell nedanför bygger planen, som ett enda ångrasteg:

```python
for s in shell(house):          # each storey's outline, terraces proposed, overhangs flagged
    print(s["storey"], s["area"], s["terraces"])
built = build(house, {
    "types": {"shell": 0.38, "structural": 0.25, "partition": 0.10},   # thicknesses, or wall type names
    "slab": 0.20,
    "openings": {"living": [{"kind": "door", "toward": "hall"}, {"kind": "window", "facade": "S", "glazing": True}]},
    "entrance": "E",                                                   # the entrance door on the hall's east side
    "outdoor": {"terrace": {"edge": "parapet", "fall": 1.5}},
    "roof": {"kind": "hipped", "pitch": 30, "overhang": 0.6},
})
```

Den skapar väggarna (med sin axel på planlösningens linjer och ytterväggarna vända utåt), ett bjälklag på varje våning med öppning för trappan, rummen identifierade innanför sina väggar med namn och funktioner, terrassen som ett **uteutrymme** (ett yttre utrymme i IFC som räknas skilt från bruksarean) med eget golv och bröstning, trappan, taket samt dörrar och fönster. Kör den igen efter att ha ändrat en axel eller ett snitt: huset byggs om och dess element behåller sina id:n. Exemplet `python/examples/house_p1e.py` bygger ett tvåvåningshus på det här sättet, steg för steg: axlarna och tjocklekarna i en beräkning, uppdraget i en prompt, planlösningen med sina krav, Justera, bygget med sina regler och en resultatcell med nettoareor, fönsterglas och kraven ([Rumsplanering](space-layout.md#i-en-anteckningsbok-fran-en-brief-till-ett-hus)). Exemplet `python/examples/shell_house.py` gör samma sak med [Skalet](shell.md) i kod: axlarna, den indragna våningen, snittlinjerna, rummen, rollerna, stilen och bygget, där varje steg visas i Skalets fönster och en ändrad parameter bygger om huset med samma id:n.

**Dörrar och fönster** härleds från varje rums funktion om inte reglerna uttryckligen listar rummet (via dess id, eller `"E/bed1"` för en viss våning) eller dess funktion (`"bedroom"`): ett sovrum får en dörr mot hallen och fönster på sina ytterväggar tills deras area uppgår till minst en åttondel av golvarean; ett vardagsrum får fönster på sina fasader och en dörr till hallen (ingen där det är öppet mot köket eller hallen); ett badrum eller en WC får en dörr och, endast på yttervägg, ett litet högt sittande fönster (ett inre badrum får inget); bottenvåningens hall får entrédörren på den sida som `entrance` anger. En post anger `toward` ett rum (eller en lista, det första det rör vid, eller `outside`) eller en `facade` (N, S, E, W, any), dess `type` med namn, `offset` från sidans mitt eller `from` dess start eller slut, ett `count`, `glazing: True` för så många fönster som åttondelen kräver. Andelen är vägledande: ange din egen med `"glazing": 0.10`. `"openingDefaults": False` behåller bara de rum du listar. De utgör rummets [egna dörrar och fönster](rooms.md#dorrar-och-fonster-fran-rummet): rummets egenskaper visar dem. En dörr som du flyttat eller vänt för hand stannar kvar där du satte den när huset byggs om, ett fönster som du lagt till där stannar kvar, och en dörr som du placerat i en vägg med det vanliga verktyget stannar kvar så länge den väggen gör det (resultatets `warnings` talar om när någon måste tas bort).

**Trappans** block blir en trappa från sin våning till nästa, anpassad innanför sina väggar: rak i ett långt, smalt block, annars en svängd trappa med två lopp och ett vilplan; `"stair": {"shape": "straight", "width": 0.9}` eller namnet på en trapptyp, `False` för ingen. **Taket** läggs på den översta våningens kontur, med takfoten utanför väggarna (`hipped`, `gable`, `shed` eller `flat`, en `pitch` i grader, ett `overhang` i meter); ett L-format plan får sin ränndal från takmotorn, och gavelväggar reser sig upp till det. En del av våningen under som lämnas otäckt listas i `built["terraces"]`; `"terraces": "build"` gör den till en uteterrass med eget golv och bröstning. Inställningarna för ett uteutrymme finns i dess [egenskaper](rooms.md#uteutrymmen), eller under `"outdoor"` efter dess id eller slag.

#### Krav: vad planlösningen måste uppfylla

Rader som börjar med `need` anger vad du kräver av planen; Lapin kontrollerar varje rad varje gång cellen körs och listar dem bredvid ritningen, ✓ uppfyllt eller ✗ inte uppfyllt, med orsak:

```
need kitchen ~ living: open     the kitchen and the living share a side, with no wall
need bed1 !~ kitchen            the bedroom shares no side with the kitchen
need wc door hall               the WC has a side on the hall a door fits in (0.90 m)
need living facade S            the living has an outside side facing south
need bath over bath             the bathroom upstairs is over the one below
need hall width 1.20            at least 1.20 m wide at its narrowest, inside the walls
need living area 25..30         its net area (inside the walls) between 25 and 30 m²
need bed1 ratio 1.5             its long side at most 1.5 times its short one
```

I stället för ett rums id kan du skriva dess funktion så att regeln gäller alla sådana rum: `need bedroom door hall`, `need bedroom facade S,E` (någon av dem). Söder är nedåt i planen om inte projektets verkliga norr (Hantera → Plats) säger annat. Måtten är netto: varje vägg tar halva sin tjocklek från rummet (yttervägg 0,30, bärande 0,25, mellanvägg 0,10 m om inte byggets tjocklekar anges). Listan innehåller också varje rums målarea (uppfylld inom 10 %), att trappan ligger på samma plats på varje våning samt, markerat **vägledande**, de mått där ett rum ligger under Lapins egna grova minimimått (ett sovrum 2,40 m brett och 8 m², ett vardagsrum 3,00 m och 16 m², ett badrum 1,50 m och 3,5 m²…): detta är endast varningar, aldrig en norm, och en egen `need`-rad från dig ersätter dem. Håll muspekaren över en rad för att tända dess rum i ritningen.

I Python ger `lapin.layout.checks(house)` samma lista (`failing=True` ger bara de som brister; `walls={"shell": 0.38}` räknar med dina tjocklekar).

#### Att be om en planlösning

En promptcell kan skriva planlösningen åt dig. Beskriv huset: *ett P+1E-hus för 4 personer, tre sovrum på övervåningen, vardagsrum mot söder*. Svaret blir en planlösningscell (axlar, rummen med sina areor, krav, en första indelning av varje våning) och en kodcell som bygger den; Lapin läser planlösningen innan den sparas och ber modellen rätta en gång om någon rad inte går att läsa. Först sammanfattar modellen uppdraget i `brief`-rader överst i planlösningscellen (`brief E: 3 bedroom, bath, hall, stair`: vad varje våning måste innehålla), och kraven inleds med kontrollerna för uppdraget; en planlösning som missar dem begärs en gång till, med besked om vad uppdraget krävde och vad planlösningen innehåller ([uppdraget kontrollerat](space-layout.md#briefen-kontrollerad)). Under en planlösning skriver en prompt som *åtgärda de felande kontrollerna* om den planlösningscellen på plats, med kraven bevarade. Granska resultatet: en liten modells första förslag är en startpunkt som du sedan finjusterar för hand.

### En beräkningshandling

**Anteckningsvy**, längst upp i anteckningsboken, visar den så som en granskare läser den: textcellerna renderade, varje kodcell hopfälld till sin första rad (**Visa kod** öppnar den), referenscellerna som en kort lista med sina namn, beräknings- och resultatcellerna i sin helhet och AI-prompterna dolda. Klicka på **Anteckningsvy** igen för att ta fram cellerna.

**Skapa ett dokument** förvandlar en anteckningsbok som sparats i projektet till ett skriftligt dokument, öppnat i dokumentredigeraren (Hantera → Dokument…): dess textceller blir dokumentets rubriker, stycken och listor, dess beräkningsceller blir ett stycke per rad med insatta värden, och dess resultatceller blir [resultatblock](documents.md#anteckningsboksresultat-i-ett-dokument) med raden som anger vilken cell som skapade respektive block och när. Därifrån kan det skrivas ut och exporteras till PDF, DOCX och ODT som vilket dokument som helst. Koden och prompterna stannar i anteckningsboken.

Tryck på **Skapa ett dokument** igen efter att ha ändrat i anteckningsboken så skapas samma dokument på nytt: det du lade till för hand (en innehållsförteckning, ett stycke, en bild) ligger kvar efter den del det följde, och en del som du skrev om i dokumentet behåller din text (Lapin anger vilken). En kopia av dokumentet (Duplicera) är helt din egen och skapas inte om på nytt.

## AI-celler

En **AI-prompt**-cell ber en **Ollama**-modell på den här datorn om Python-koden för cellen nedanför: skriv vad den ska göra (*sex pelare med 4 m mellanrum längs X på bottenvåningen*) och klicka sedan på **Generera** (**Shift+Enter**). Koden skrivs in i cellen nedanför efter hand som den kommer; den **körs aldrig av sig själv**: läs igenom den och kör den sedan. **Stoppa** avbryter modellen.

- Modellen får det den behöver för att skriva Lapins anrop rätt: de kommandon i din utgåva som passar begäran (från kommandokatalogen), projektets våningar, typer och markering, cellerna ovanför och de namn som Python håller just nu. Det den skriver kontrolleras mot katalogen, och ett kommando eller argument som inte finns skickas tillbaka en gång för att rättas.
- En Python-cell som misslyckades har knappen **Rätta med AI**: modellen får koden och felet, och skriver en rättad cell.
- Modellen väljs i anteckningsbokens rubrikrad bland de som Ollama har; första gången väljs den första installerade kodmodellen. Vilka modeller som räknas som kodmodeller, i bästa-först-ordning, anges i fältet **Kodmodeller** i assistentens inställningar (**Vy → Assistent**, inställningsknappen); om fältet är tomt används Lapins egen lista (`qwen3-coder:30b`, `qwen2.5-coder`, `deepseek-coder-v2`, `gemma4:12b`). Ollas adress är också densamma som assistentens ([Assistenten](assistant.md)).

- **Allt ovanför prompten utgör dess sammanhang**, i ordning: dina anteckningar, varje tidigare begäran tillsammans med de celler den skrev (de bästa exemplen en modell kan få) och kodcellerna. Celler nedanför prompten skickas aldrig. De närmaste cellerna skickas i sin helhet; när modellens budget blir knapp krymps äldre celler till sin första rad och faller sedan bort, och modellen får veta hur många. Ögonknappen på en cells list är **Inte i sammanhanget**: cellen utelämnas från det som prompter nedanför ser (`# %% nocontext` i filen).
- **En begäran kan besvaras med flera celler** (en anteckning, koden, ett till steg). Prompten kommer ihåg vilka celler den skrev (`wrote="…"` på dess markör), och **Generera** igen ersätter exakt dessa. Ingenting körs någonsin av sig självt.
- **Cell-id:n.** Varje cell har ett kort id (`k7f2`) som visas i dess list och skrivs på dess markör (`# %% id="k7f2"`), skapat en gång och bevarat när cellen flyttas eller ändras. Klicka på det för att ge cellen ett eget namn (`loads`: bokstäver, siffror, `_` och `-`, som inte används av någon annan cell). En anteckningsbok utan id:n får dem första gången den sparas; ett vanligt skript utan `# %%`-rader sparas fortfarande som förut.

Inget lämnar den här datorn: Ollama körs lokalt på den. Utan Ollama meddelar AI-cellerna detta, medan resten av anteckningsboken fungerar precis som vanligt.

## En cell som en graf

**Till graf** på en Python-cell skapar en visuell graf av den ([Visuella grafer](graphs.md)) och öppnar den i panelen **Grafer**, sparad i projektet. Dess tal, texter och punkter blir parameternoder, `range(…)` blir ett intervall, aritmetik blir en formel, och varje `lapin.<module>.<command>(…)` blir det kommandots nod, kopplad till det den använder. En graf körs i Lapin självt, så den fungerar även i webbläsaren.

En cell med rader som saknar nod (en `if`-sats, ett eget bibliotek) talar om vilka: **Öppna den partiella grafen** öppnar det som gick att skapa, och **Konvertera med Ollama** ber modellen om hela grafen, som kontrolleras av Lapin innan den sparas.

## Spela in det du gör som ett skript

Fliken **Inspelare** i terminalen, bredvid **Terminal**, skriver det du gör i fönstret som Python, en rad per steg.

1. Klicka på **Spela in**. En röd prick på fliken visar att den spelar in.
2. Arbeta som vanligt: rita väggar, ändra en egenskap, ta bort något. Varje steg visas genast som en rad, till exempel `wall1 = lapin.architecture.add_wall(storey_id=storey1, x1=0, y1=0, x2=5, y2=0)`.
3. Klicka på **Stoppa** och välj sedan **Infoga som cell** (en ny Python-cell under den du står på), **Kopiera** (för att klistra in skriptet någon annanstans) eller **Spara som skript** (det sparas i Mina och öppnas i redigeraren).

![Inspelaren efter att två väggar ritats](shots/python-recorder.webp)

Skriptet skrivs så att det fungerar i ett annat projekt också:
- det som ett steg skapade sparas i en variabel (`wall1`), och senare steg använder den (`wall1.id`);
- våningen du ritade på hittas efter sitt namn, eller annars efter sin höjdnivå (`lapin.model.storey("Ground floor", 0)`), och en typ efter sitt namn (`lapin.model.find("IfcWallType", "Brick 250")`);
- ett annat element som redan fanns i projektet namnges med sitt id (`lapin.model["…"]`), så den raden fungerar bara i det här projektet;
- när **Markering som lapin.selection()** är ikryssat skrivs ett kommando på det du hade markerat som `lapin.selection()`: skriptet fungerar då på det som är markerat när du kör det.

Ett **Ångra** under inspelning tar bort det senaste steget ur skriptet, och **Gör om** sätter tillbaka det, så skriptet innehåller det du gjorde i slutändan. Det som ett skript själv gör spelas aldrig in, och inte heller frågor som inte ändrar något (läsning av en förteckning, en mätning).

![Det inspelade skriptet kört i ett nytt projekt: samma två väggar](shots/python-recorder-new.webp)

## Projektets skript

Ett skript kan sparas **i projektet**, så att det följer med filen: öppna eller skriv det i redigeraren och klicka på **Spara i projektet**. Det visas under **Projektets**, till vänster. Att spara, byta namn på och ta bort ett projektskript är varsitt ångrasteg, och projektets versioner bevarar dess skript. I `.lapin`-filen är vart och ett dessutom en vanlig textfil, `scripts/<name>.py`, så att den kan läsas utan Lapin.

**Ett projektskript körs aldrig av sig självt**, varken när projektet öppnas eller när det sparas. Första gången du kör det, och på nytt så snart koden har ändrats, frågar Lapin:
- **Kör en gång**: det körs den här gången, och nästa körning frågar igen;
- **Lita på**: det körs, och den här koden koms ihåg som betrodd på den här datorn (en ändring av den gör att frågan ställs igen);
- **Avbryt**: inget körs.

Ett skript som du själv sparar i projektet är betrott direkt när du sparar det. Dina egna skript (Mina) frågar aldrig.

## Det korta skrivsättet

Anteckningsboken känner till ett kortare sätt att skriva de vanliga sakerna, så att en cell nästan går att läsa som det du vill ha gjort:

```python
wall((0, 0), (5, 0), h=3)                        # a wall, 3 m high, on the current storey
slab([(0, 0), (5, 0), (5, 4), (0, 4)], t=20*cm)  # a 20 cm slab
column((2, 3), h=2.8)
beam((0, 0), (5, 0))
w = walls()[0]                                   # the first wall
door(w, at=1.2)                                  # a door 1.2 m along it
window(w, at=3.5, sill=0.9, width=1.2, height=1.2)
room([(0, 0), (4, 0), (4, 3), (0, 3)], name="Kitchen")

for c in columns(storey="Ground floor"):
    print(c.name)
selected(walls)                                  # what is selected, only the walls
```

- **Våningen** är den du ritar på, om du inte anger `storey="First floor"` (dess namn, eller dess höjdnivå som ett tal). **Typen** är standardtypen för sitt slag om du inte anger `type="Brick 250"`.
- **Enheter är tal**: `30*cm` är 0.3, `5*m` är 5, `12*kN/m` är 12000. Allt uttrycks i meter, newton och pascal. Tillgängliga: `m cm mm km m2 m3 deg rad N kN kg t Pa kPa MPa GPa`.
- `walls() slabs() columns() beams() doors() windows() rooms()` listar respektive element (hela modellen, eller en våning med `storey=`); `elements("IfcWall", where=lambda e: e.height > 3)`, `storey("Ground floor")` och `storeys()` hjälper dig att hitta fler.
- AI-cellerna skriver också i den här formen. De långa anropen (`lapin.architecture.add_wall(...)`) fungerar fortfarande och är vägen att gå för det som saknar kortnamn.
- Utanför anteckningsboken lägger du `from lapinbim.easy import *` överst i skriptet.

## Det som är markerat

`lapin.selection()` ger det som är markerat i fönstret, som element:

```python
for e in lapin.selection():
    print(e.name, e.type)
```

Ett elements fält läses med sina namn och ändras genom tilldelning: `wall.height = 3` ändrar väggen (ett ångrasteg, eller en del av körningen). `with lapin.step("Name"):` slår ihop flera kommandon till ett ångrasteg medan varje kommando ändå svarar direkt, så att ett senare kommando kan använda det som ett tidigare skapade.

## Referenser valda i modellen

Ett skript kan namnge det du pekar ut med musen i stället för id:n inskrivna för hand. På en kodcell startar **Välj** (eller Ctrl+Shift+R i cellen) valet i planen eller 3D-vyn; listen ovanför anteckningsboken visar vad du väljer:

- **Element**: klicka på dem (Shift lägger till), och tryck sedan på **Klar** eller Enter;
- **Punkt**: klicka på en punkt, med snappning;
- **Del**: håll muspekaren över ett element så tänds dess namngivna del under markören (en väggs axel eller utsida, ett taks nock); klicka på den. Dialogrutan som följer listar även elementets övriga delar.

Esc avbryter. Lapin föreslår sedan ett namn utifrån det du valde (`walls`, `beam_1`, `roof_ridge`, `p1`), som du kan ändra, och skriver in raden vid markören:

```python
north_walls = lapin.ref.elements("2O2Fr$t4X7Zf8NOew3FLOH", "1hOSvn6df7F8_7GcBWlRGQ")
ridge = lapin.ref.edge("3Bx…", "ridge")
roof_top = lapin.ref.face("0Kq…", "top")
p1 = lapin.ref.point(12.400, 3.050, 0.000, storey="Ground floor")
```

**+ Referens** under cellerna, eller **Välj** på den, lägger i stället raden i anteckningsbokens **referenscell** (`# %% [refs]`, som skapas överst första gången): Python precis som vilken annan cell som helst, som också kan köras från terminalen, visad med en bricka för varje referens. **Använd markering** gör om det som är markerat just nu till en referens.

- `north_walls` är en lista med elementen, precis som `lapin.selection()` ger dem. `ridge.points`, `ridge.start`, `ridge.length` ger en kant; `roof_top.outline`, `.normal`, `.plane`, `.area` ger en yta; en punkt är `(x, y, z)` i meter, där z räknas över dess våning.
- En del namnges efter vad den betyder: en väggs `axis`, `exterior`, `interior`, `top`, `bottom`, `start`, `end`; ett bjälklags `top`, `bottom`, `outline`, `side[0]`…; en balks `axis`, `top`, `left`…; en pelares `axis`, `top`, `side[0]`…; ett lutande taks `ridge`, `eave`, `top`. Därför förblir det samma del även efter att elementet ändrats. Där inget namn passar tar valet en rå yta (`face:3`), markerad som skör: dess nummer ändras när elementet byggs om.
- Håll muspekaren över en bricka så tänds det som referensen håller i vyerna. En referens vars element har tagits bort visas röd med **Välj igen**; när den körs anger dess cell vilket namn och hur många som fattas (`north_walls: 1 av 2 väggar finns inte längre`).
- En AI-prompt under referenscellen ser vad varje namn innehåller (klass, antal, elementens viktigaste fält), så den kan säga *en överliggare över varje öppning i `north_walls`*.

## Ett skript som ett verktyg

Ett skript kan vara ett **verktyg**: en knapp i **Mina verktyg** som kör det, för vem som helst, med Utvecklartillägg på eller av. Ange detta i skriptets första rader, dess *huvud*:

```python
# lapin: name="Perimeter walls", version="1.0.0", tool="Perimeter walls", icon="square", run="perimeter"
# lapin: tooltip="Four walls round a rectangle, one undo step"

def perimeter():
    v = lapin.ui.ask("Perimeter walls", {
        "width": lapin.ui.number(8.0, unit="m", min=0.5),
        "depth": lapin.ui.number(6.0, unit="m", min=0.5),
        "storey": lapin.ui.storey(),
    })
    if v is None:          # Cancel
        return
    w, d = v["width"], v["depth"]
    corners = [(0, 0), (w, 0), (w, d), (0, d)]
    for (x1, y1), (x2, y2) in zip(corners, corners[1:] + corners[:1]):
        lapin.architecture.add_wall(storey_id=v["storey"].id, x1=x1, y1=y1, x2=x2, y2=y2)
```

- **tool**: knappens namn; **run**: funktionen den anropar (utan den körs hela skriptet); **icon**: en av Lapins ikoner (`wall`, `door`, `stair`…) eller en vanlig ikon (`square`, `ruler`, `layers`, `grid`, `star`…), annars en bokstav (`icon="P"`, eller namnets första); **tooltip**: texten som knappen visar när du håller muspekaren över den.
- Spara skriptet i **Mina** (eller i projektet): dess verktyg dyker upp i **Mina verktyg**, i en grupp **Skript**, utan att skriptet körs. Flytta det, gör det litet eller ta bort det precis som vilket verktyg som helst; **Kommandon…** (Ctrl+K) hittar det också.

![Mina verktyg med ett skripts verktyg](shots/python-tools-tab.webp)

Ett klick kör skriptet som en **Dragning**: allt det gör blir **ett ångrasteg**, uppkallat efter verktyget. `lapin.ui.ask` visar en av Lapins egna dialogrutor, uppbyggd från de fält som skriptet anger: ett tal med sin enhet, en text, ett val, en kryssruta, ett element (det du markerar i modellen under tiden: **Använd markering**), en våning, en typ. **OK** ger skriptet värdena; **Avbryt** ger det ingenting.

![Verktygets fråga: måtten och våningen](shots/python-tools-ask.webp)

![Verktygets fyra väggar; ett Ångra tar bort dem](shots/python-tools-walls.webp)

Ett skript kan också skapa verktyg medan det körs: `@lapin.ui.tool("Name", icon="ruler")` ovanför en funktion, körd en gång från panelen, lägger det verktyget i Mina verktyg.

Varifrån verktyg kommer:
- **Mina**: alltid;
- **projektets skript**: bara när du har litat på deras kod på den här datorn, så ett projekt från någon annan lägger aldrig en knapp i ditt menyfliksområde; **Glöm förtroende** i panelen tar bort dem;
- **Lapin-tillägg**: ett skript du installerar visar sitt verktyg; första klicket frågar **Kör en gång / Lita på / Avbryt**, och **Kör skript** i **Tillägg → Installerade** kör det också.

Ett skript som tas bort, avinstalleras eller inte längre är betrott tar bort sina verktyg från Mina verktyg.

### Paneler, menyer och paletter

Ett skript kan lägga upp sin egen del av **Mina verktyg**, helt från kod, och Lapin ritar den; kör skriptet en gång från Skriptpanelen så dyker det som registreras upp:

```python
with lapin.ui.panel("Walls"):                      # a group of My tools named Walls
    @lapin.ui.tool("Perimeter", icon="square", size="small")
    def perimeter(): ...

    with lapin.ui.menu("Openings", icon="door"):   # one button with a list of tools
        lapin.ui.tool("Door here", run=door)
        lapin.ui.tool("Window here", run=window)

    p = lapin.ui.palette("Wall tools", icon="wall")
    p.heading("New wall")
    p.field("length", lapin.ui.number(5.0, unit="m", min=0.5))
    p.field("height", lapin.ui.number(2.8, unit="m"))
    p.field("storey", lapin.ui.storey())

    @p.button("Make wall", icon="hammer")
    def make(v):                                   # v holds the palette's values
        lapin.architecture.add_wall(storey_id=v["storey"].id, x1=0, y1=0, x2=v["length"], y2=0, height=v["height"])
```

- **En panel** är en grupp i Mina verktyg med skriptets namn på den: dess verktyg hamnar där i stället för i **Skript**, första gången de visas. I huvudet gör `panel="Walls"` samma sak för huvudets verktyg.
- **size="small"** gör ett verktyg litet: en rad med sin ikon, tre staplade ovanpå varandra.
- **En meny** är en knapp som öppnar en lista med dess verktyg. Vart och ett av dem är fortfarande ett eget verktyg: **Kommandon…** hittar det och **Anpassa Mina verktyg…** kan placera det ensamt.
- **En palett** är en liten flytande panel som dess knapp i Mina verktyg öppnar och stänger: rubriker, texter, avgränsare, fält (samma som i en fråga) och knappar (`with p.row():` lägger knappar sida vid sida). Flytta den i dess namnlist; den förblir öppen medan du arbetar, och kommer ihåg var den låg och vad du skrev in. En knapp är en **Dragning**, ett ångrasteg uppkallat efter knappen; dess funktion får palettens värden när den tar en parameter. Knapparna väntar medan ett skript körs.

![Ett skripts egen grupp i Mina verktyg: en meny och en palett](shots/python-tools-panel.webp)

![Menyns lista med verktyg](shots/python-tools-menu.webp)

![Paletten: dess fält och dess knapp](shots/python-tools-palette.webp)

Precis som för vilket verktyg som helst kan du flytta dem, göra dem små eller ta bort dem; när ett verktyg väl tagits bort förblir det borta.

### Visa en bild eller en sida

Ett skript kan visa vad det har skapat — ett diagram, en graf, en liten rapport — i en dialogruta av samma slag:

```python
lapin.ui.show("Beam 6 m, 10 kN/m", svg=svg, text="Shear force and bending moment.")
```

`svg=` tar texten till en SVG, `image=` tar byten till en PNG (`open("chart.png", "rb").read()`), `html=` tar en sida. Dialogrutan har en knapp, **Stäng**, och skriptet väntar tills du stänger den, precis som det väntar på ett svar. I en fråga lägger `lapin.ui.image(svg)` en bild bland fälten (`lapin.ui.image(png_bytes, "image/png")` för en PNG); den ger inget värde till skriptet.

![Ett skripts balkdiagram i sin dialogruta](shots/python-show.webp)

Det ett skript visar kan inte verka inne i Lapin: en bild visas som en ren bild (en SVG:s skript körs aldrig och inget den länkar till laddas), och en sida visas i en stängd ram utan skript. Text på valfritt språk ritas så som den skrivs. För att placera en bild i en vy eller spara den sparar skriptet den som en egen fil.

## Meddelanden

Längst ned i Skriptpanelen finns en meddelandelist med en rad per körning: startad, klar med tidsåtgång, stoppad eller misslyckad med felets sista rad och, när Pythons spårning ger dem, skriptets namn och rad (`Walls:12`). Klicka på en misslyckad rad för att öppna skriptet i redigeraren på den raden, när det är det öppna skriptet, ett av Mina eller ett av projektets. Den registrerar också körningar som startats från Mina verktyg och från palettknappar, även när panelen är stängd, så ett verktyg som misslyckades rapporteras när du öppnar den. Öppna den med dess pil, filtrera på Fel, Varningar eller Alla, kopiera raderna som ren text eller rensa dem. Terminalen är oförändrad: den visar fortfarande allt som ett skript skriver ut.

## Former skapade av ett skript

Ett skript, eller ett program på din dator såsom ett Python-skript i VS Code, kan skapa element vars form det beräknar: ett fackverk över ett rum, en fasadpanel, en form som ett annat verktyg utformar. De är vanliga element: de visas i planer, sektioner och 3D, mäts i förteckningar, exporteras till IFC, och du flyttar, roterar, kopierar, döljer eller tar bort dem som vilket annat element som helst. Egenskaper visar **Skapad av ett skript:** och vilket. Deras form tillhör skriptet: sådant som skulle omforma ett här nekas (*Den här formen är skapad av ett skript; ändra den i skriptet, eller flytta, rotera eller snitta den här.*).

Ett skript kan ange vad dess form består av och vad det är i IFC. Varje del kan namnge sitt material (en pelares betong, dess lagers elastomer); en del som inte namnger något får elementets material. Planer, sektioner och fasader skrafferar, fyller och fogar sedan dess snitt efter dessa material, precis som de gör för en vägg, och IFC-exporten skriver ut dem. Ett materials **Ritas som** (Hantera → Material) anger vad det ritas som oavsett vilket språk dess namn är på, så ett italienskt *Conglomerato bituminoso* är asfalt och inte ett membran; ett skript kan också ange det när det skapar materialet. Skriptet kan även ge elementet dess IFC-fördefinierade typ och objekttyp (en balk som är ett pelarok), och den IFC 4.3-brodel det ingår i (en pelare, brobanan, överbyggnaden); dessa, och inget av dess form, kan också ändras senare. Egenskaper visar elementets material och dess delars material, skrivskyddat, samt skriptets egna värden.

Ett skript kan följa det som det är byggt från. Kört utanför Lapin uppdaterar det självt sina element när du ändrar rummet eller väggen det bevakar. Ett projektskript som bevakar element körs igen av Lapin efter din ändring, dock bara om du litar på det på den här datorn, som ett eget ångrasteg med namnet *“<script> regenerated”*: Ctrl+Z ångrar enbart återskapandet. Ett skript som inte är betrott körs inte; Skriptpanelen meddelar detta.

## Använda topologicpy

[topologicpy](https://github.com/wassimj/topologicpy) arbetar med rum som celler som delar ytor: vilka rum som gränsar till varandra, grafer över en byggnad, energi- och rumsanalys. Lapin fungerar ihop med det, men **du måste själv installera det**: Lapin levererar det inte.

1. Installera det i en egen Python. Det bygger på PythonOCC, som kommer från conda-forge, så en conda-miljö är det enklaste sättet:

   ```sh
   conda create -n topology -c conda-forge python=3.11 pythonocc-core
   conda run -n topology python -m pip install topologicpy
   ```

2. I **Inställningar → Avancerat** väljer du den miljön (*conda: topology*).
3. I Skriptpanelen har `lapin` tre hjälpfunktioner:
   - `lapin.from_topologic(shape, "IfcBuildingElementProxy", name="…")` lägger in en form som topologicpy skapat i modellen som ett element: en Cell som ett element, ett CellComplex som ett element med en del per cell, en lista eller ett Cluster som varsitt element. Dess uppslagslista (dictionary) följer med som skriptets värden (Egenskaper visar dem). Ge det ett `global_id` skapat med `lapin.global_id("my-shape", "my-script")` så uppdaterar en ny körning av skriptet samma element, dess form och dess värden, i stället för att lägga till ännu ett.
   - `lapin.to_topologic(elements)` ger topologicpy-celler av Lapins element (väggar, bjälklag, rum…), var och en med sitt GlobalId, sin klass och sitt namn i sin uppslagslista; `kind="cellcomplex"` fogar samman dem i ett CellComplex där berörande ytor delas.
   - `lapin.topologic_adjacency(cellcomplex)` talar om vilka celler som delar en yta.

```python
from topologicpy.Cell import Cell
from topologicpy.Vertex import Vertex

prism = Cell.Prism(origin=Vertex.ByCoordinates(5, 5, 1.5), width=2, length=3, height=3)
lapin.from_topologic(prism, name="Prism", global_id=lapin.global_id("prism", "my-script"))

rooms = lapin.model.of("IfcSpace")
cc = lapin.to_topologic([*rooms, *lapin.model.walls], kind="cellcomplex")
lapin.topologic_adjacency(cc)
```

Rum slutar vid väggarnas ytor, så två rum med en vägg emellan rör inte vid varandra: ta med väggarna i CellComplexet också.

### Vilka rum som ligger intill vilka

För att veta vilka rum som är grannar behöver du inte topologicpy: `lapin.room_adjacency()` anger, för varje rum, rummen bredvid det och väggarna mellan dem, samt rummen ovanför och under det och bjälklaget mellan dem.

```python
names = {e.id: e.name for e in lapin.model}
for room, near in lapin.room_adjacency().items():
    for n in near:
        print(names[room], "→", names[n["room"]], [names[x] for x in n["through"]], n["direction"])
```

Varje granne kommer med `through` (väggarna, bjälklagen eller taken mellan de två; tomt när rummen rör vid varandra tvärs över en rumsavgränsning), `area` (hur många m² av dem som vetter mot varandra) och `direction` (`horizontal`, `up` eller `down`). Skicka med rum eller en våning för att bara titta på dem (`lapin.room_adjacency(lapin.model.storey())`). En vägg eller ett bjälklag tjockare än 1 m genomsöks inte (`max_gap=1.5` ändrar detta).

Exemplet `topologic_bridge.py` (i `python/examples` i Lapins arkiv) skriver ut varje rums grannar och väggarna mellan dem, skapar ett topologicpy CellComplex av samma rum och väggar och placerar en L-formad kropp skapad med topologicpy bredvid dem.

Exemplet `bridge_rebar.py` (i `python/examples` i Lapins arkiv) bygger en liten vägbro från grunden: två spann på 14 m, en brobana på 10 m bredd med en kantbalk på vardera sidan, två landfästen och en pelare med sitt pelarok, var och en en kropp som skriptet beräknar och fungerar som värd för armering i. Det fyller den sedan med fria järn, omkring 4 700 uppsättningar (omkring 14 000 stänger om man räknar kopiorna i varje grupp om tre): under- och överkantsarmering i brobanan, skjuvbyglar, byglar, ringbyglar, U-järn med 135°-krokar och bottenplattornas nät, allt med det stål, de diametrar och den bockningsradie som projektets regler anger. Stängerna läggs in i några få omgångar (ett ångrasteg vardera, med förlopp), och skriptet skriver ut tiden för varje omgång, den utvecklade längden och massan. `--dry-run` räknar stängerna utan motor, `--no-bars` skapar enbart betongen och `--density 0.05` skapar en glesare modell (omkring 1 200 stänger). Hela bron öppnas i ett fönster: kopiorna i ett set reser som en enda form och varsin placering, och planen ritas upp på några sekunder. Stängerna fortsätter in i angränsande byggnadsdel så som en konstruktionsritare ritar dem: pelarens stänger står på bottenplattans nät som ett L-järn och avslutas i oket med en 135°-krok, landfästets stänger är L-järn på sin bottenplattas nät och avslutas med en krok upptill, och underkantsarmeringen i brobanans ändspann viker ned i landfästmuren, 40 diametrar djupt. En sådan stång tillhör den byggnadsdel den armerar och är förankrad i de andra (`anchorHosts`, se [Förankrad i](rebar.md#fria-stanger-i-modellen)): var och en av dess punkter kontrolleras mot den byggnadsdel den ligger i, med den delens täckskikt, så körningens slutkontroll ("ingen flaggad") är en verklig kontroll även för dessa stänger, och den listar längden som var och en har i de byggnadsdelar den är förankrad i. Varje stång följer sin byggnadsdel: flytta en pelare så följer dess stänger med den, medan bottenplattans ligger kvar. `--group 40` gör uppsättningar om upp till 40 kopior, hela skikt, i stället för grupper om tre (omkring 430 uppsättningar för samma stänger), så att en plan eller en sektion kan visa en uppsättning genom bara några av dess stänger (se [Visade stänger](rebar.md#shown-bars-and-the-strings-ends)).

När ett skript importerar ett paket som dess Python inte har meddelar panelen detta: *topologicpy är inte installerat i den Python som Lapin använder (…). Installera det där, eller välj en annan Python i Inställningar → Avancerat.*, med uppgift om hur det installeras när Lapin känner till det, och **Välj en annan Python…** öppnar den sidan. Samma sak gäller alla paket (numpy, ifcopenshell…).

## Säkerhet

Ett skript kan göra allt som du själv kan göra på den här datorn: det körs i din egen Python, med dina rättigheter. Kör bara skript som du själv skrivit eller litar på; ett projektskript och ett installerat skript frågar först.

En gäst i en delad session kan inte köra skript på din dator, inte lägga in ett skript i ditt projekt och inte heller ta bort, byta namn på eller flytta något av projektets skript; ett skript ansluter bara till det Lapin som körs på den egna datorn, och dess frågor ställs enbart i ditt fönster.

## För utvecklare

Det som `lapin` erbjuder (kommandon, frågor, batcher, modellen, händelser) beskrivs i utvecklarguiden *Lapin from Python* (`docs/python.md` i Lapins arkiv); paketet finns på PyPI som `lapinbim`.

Ett program på din dator hittar Lapin på port **14912**; ett andra Lapin som är öppet samtidigt tar 14913, och så vidare. Med flera öppna frågar programmet vilket (`lapin.connect(project="House")`); för att tvinga ett visst, ange `LAPIN_PORT`.

### Jupyter-anteckningsböcker

En anteckningsbok utanför Lapin kan styra det Lapin som är öppet, utan Skriptpanelen: `pip install lapinbim` i anteckningsbokens Python (3.11 eller nyare), och sedan

```python
import lapinbim as lapin
lapin.info().product.name
with lapin.batch("From the notebook"):
    lapin.execute("architecture.addWall", {"x1": 0, "y1": 0, "x2": 3, "y2": 0})
```

Väggarna visas genast i fönstret och batchen är ett enda ångrasteg. Det fungerar i en Jupyter-kärna precis som i vilket program som helst (testat med ipykernel). Det fungerar endast med skrivbordsappen, inte Lapin i webbläsaren, och anteckningsbokens Python har dina rättigheter, enligt säkerhetsanmärkningen ovan.

En lång batch (till exempel tusentals stänger) visas i fönstret medan den körs: ett överlägg, "Ett skript redigerar modellen", med utförda steg av totalt antal, som försvinner när det är klart. I skriptet skriver `lapin.batch("Bars", progress=True)` ut samma antal, och `idle=60` slutar vänta först om Lapin inte säger något på en minut (en batch som körs skickar ett livstecken med några sekunders mellanrum).
