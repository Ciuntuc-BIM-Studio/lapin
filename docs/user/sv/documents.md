---
title: Dokument
order: 105
summary: Projektets skriftliga delar – teknisk beskrivning, rumsbeskrivning och ritningsförteckning – skapade från mallar, ifyllda från modellen, redigerade på sidan, formgivna efter företagets profil och exporterade till DOCX, ODT och PDF utan något annat program.
---

## Vad ett dokument är

Ett projekt är mer än sina ritningar: det har sina skriftliga delar också, en teknisk beskrivning, en rumsbeskrivning, en förteckning över ritningarna. I Lapin är dessa **dokument**: vart och ett utgår från en mall och fylls i från projektet – dess information, dess ytor, dess våningar och rum, dess väggtyper, dess förteckningar och dess ritningsblad. Det som bara du vet (stommen, brandskyddet, arbetsplatsens organisation) skriver du i dokumentets indata. Ett dokument följer modellen: ändra en väggtyp eller lägg till ett rum, så anger dokumentet det nästa gång du öppnar det.

Lapin skriver själv ut filerna, i DOCX, ODT och PDF, utan Word eller LibreOffice på din dator, både i skrivbordsappen och i webbläsaren.

## Projektinformation

**Hantera → Projektinformation…** innehåller det som dokumenten frågar efter om projektet: dess namn, nummer och skede, beställaren och dess adress, tomtens adress, fastighetsnummer och fastighetsregister, projektören och dess adress, chefsarkitekten, vem som ritat och vem som granskat. Skriv in dem en gång: varje dokument läser dem, och ritningsbladens ritningshuvud hämtar vem som ritat och granskat härifrån när ett blad inte anger det. Varje fält sparas när du lämnar det.

![Projektinformation: projektets nummer, skede, beställare, tomt och projektör](shots/project-info.webp)

Samma fält finns på fliken **Projektinformation** i dialogrutan Dokument.

Eftersom ett ritningshuvud frågar efter mer än ett dokument är fälten grupperade – projektet, beställaren, tomten och dess bygglov, projektören (företag, adress, organisationsnummer, telefon, e-post) samt de personer som signerar (projektledare, chefsarkitekt, konstruktör och VVS-/el-projektör, ritad, granskad och godkänd av). Det som fortfarande saknas läggs under **Projektets egna parametrar**: en unik nyckel, en etikett, en typ (text, tal eller datum), en grupp och ett värde. Ett ritningshuvud läser den som `{project.key}`, ett dokument som `{{project.key}}`, och IFC exporterar alltihop tillsammans med projektet i egenskapsuppsättningen `Lapin_ProjectInformation` (och läser in det igen).

![Projektets egna parametrar: en nyckel, en etikett, en typ, en grupp och ett värde](shots/project-info-parameters.webp)

## Skapa ett dokument

**Hantera → Dokument…** (eller **+** bredvid **Dokument** i projektbläddraren) öppnar projektets dokument. Till vänster finns de dokument som redan är skapade och, under **Nytt från mall**, mallarna; klicka på en så skapas det nya dokumentet och fylls i direkt.

![Dokument: projektets dokument och mallarna, dokumentet på sina sidor, dess indata och det som återstår att komplettera](shots/documents.webp)

I mitten syns dokumentet som det kommer att skrivas ut, sida efter sida, med sin innehållsförteckning, sina tabeller och sina siffror. Ett fält som projektet ännu inte har markeras där det står. Projektbläddraren listar dokumenten under **Dokument**; ett klick öppnar dialogrutan på ett av dem.

## Indata

Fliken **Indata** innehåller de texter som bara projektören kan skriva, grupperade efter dokumentets kapitel. I de rumänska mallarna börjar varje sådan med en ledtext märkt **[De completat]** (att komplettera) som säger vad som ska stå där. Skriv över den: förhandsvisningen följer med ett ögonblick efter att du slutat skriva. **Återställ till standard** tar tillbaka mallens text.

![Indata: stommen skriven över mallens ledtext](shots/documents-inputs.webp)

## Att komplettera

**Att komplettera** listar det som dokumentet fortfarande saknar: ett projektfält som lämnats tomt, ett värde som modellen inte har. Klicka på en rad för att se var den finns i dokumentet och gå till fältet som fyller i den (ett projektfält öppnar fliken **Projektinformation**). Listan töms allt eftersom du fyller i den.

![Att komplettera: fälten som dokumentet fortfarande saknar](shots/documents-missing.webp)

## Uppdatera, byta namn, kopiera

- **Uppdatera från mall** hämtar mallens text och layout igen, för ett dokument som skapats innan mallen ändrades. Dina indata behålls.
- **Byt namn**, **Duplicera** och **Ta bort** gäller det dokument som visas. En borttagning är ett ångrasteg.

## Redigera ett dokument

**Redigera**, längst ned i dialogrutan Dokument, gör om sidan i mitten till en editor för dokumentets egen text; **Förhandsvisning** visar det på sina sidor igen. Det du ändrar tillhör bara det här dokumentet: mallen förblir som den var (**Spara som mall…**, nedan, sparar dina ändringar som en mall).

![Redigera ett dokument: fälten som brickor med sina värden, en tabell från projektet markerad och dess inställningar till höger](shots/documents-editor.webp)

- **Verktygsfältet** har textens stilar: **Stycke**, **Rubrik 1**–**3**, fet, kursiv, punktlistor och numrerade listor, ångra och gör om. De vanliga tangenterna fungerar också (Ctrl+B, Ctrl+I, Ctrl+Z inne i editorn).
- **Fält** visas som brickor med sitt namn och sitt aktuella värde, till exempel beställaren, *Popescu Ion și Maria*. Ett fält som projektet ännu inte fyller i är orange.
- **Projektets block** – en tabell, en bild, innehållsförteckningen – ritas med sitt verkliga innehåll. Klicka på ett block för att markera det: dess inställningar visas till höger, i stället för flikarna.

Sparandet sker automatiskt: ett ögonblick efter att du slutat skriva, och när du går tillbaka till **Förhandsvisning**, blir varje ändring ett ångrasteg i projektet.

### Infoga

**Infoga** sätter in vid markören:

- **Fält…**: ett fält från projektet, sökbart på sitt namn; listan visar varje fälts värde. Inuti en upprepning erbjuds även dess posters fält (en vånings namn, ett rums area).

  ![Infoga → Fält…: ”client” sökt, fälten med sina värden](shots/documents-insert-field.webp)

- **Formel…**: ett värde beräknat från modellens data, som `areas.usable / areas.built | 0.00`: se [Formler](#formulas) nedan.
- **Tabell från projektet…**: en förteckning eller lista från projektet (snickeriförteckningen, rummen, materialen…). I dess inställningar: **Källa**, **Titel**, kolumnerna som ska visas och summaraden.
- **Bild av en vy…**: en plan, sektion, fasad eller 3D-vy. I dess inställningar: **Skala 1:** eller **Bredd (mm)** (aldrig bredare än texten) samt en **Bildtext**.
- **Anteckningsboksresultat…**: vad en cell i en av projektets Python-anteckningsböcker har räknat ut: se [Anteckningsboksresultat i ett dokument](#notebook-results-in-a-document) nedan.
- **Nyckel–värde-fält**: en tabell med två kolumner för etiketter och värden; ett värde kan innehålla fält, som `{{project.name}}`.
- **Upprepa över…**: texten inuti skrivs en gång för varje post i en samling: våningarna, rummen, taken, materialen, ritningsbladen, dokumenten… Ett band ovanför anger **För varje** och hur många poster det finns; dess **‹ ›** stegar genom den post editorn visar medan du skriver. I dess inställningar behåller **Endast de poster där** vissa av dem, och **Text när det inte finns några** lägger till det som skrivs när det inte finns några.
- **Villkor…**: texten inuti skrivs bara när ett fält har ett värde (eller, ikryssat, bara när det är tomt). **Annars: text när det inte gäller** lägger till en andra del, som skrivs i dess ställe.
- **Text att komplettera…**: en ny indata, med sin etikett, grupp och standardtext; du skriver dess text på fliken **Indata**, i förhandsvisningen.
- **Innehåll** och **Sidbrytning**.

![En upprepning över våningarna, ett villkor inuti den och våningens rum visade, stegade med ‹ ›](shots/documents-repeat.webp)

I ett blocks inställningar tar **Ta bort** bort det; för en upprepning eller ett villkor tar **Behåll bara innehållet** bort bandet och behåller det som ligger inuti.

### Formler

En formel beräknar ett värde från modellens data där den står i texten: en kvot, en procentsats, en summa över rummen. Den skrivs som i ett ritningshuvud eller en rittabell, mellan `{=` och `}`, med hur talet ska skrivas efter ett streck:

| Formel | Skriver |
|---|---|
| `{= areas.usable / areas.built \| 0.00}` | bruksarean delad med byggnadsarean, två decimaler: *1,42* |
| `{= areas.usable / areas.gross * 100 \| 0.0} %` | en procentsats: *71,3 %* |
| `{= sum(rooms.area) \| #,##0.00} m²` | rummens areor summerade |
| `{= count(rooms)}` | hur många rum projektet har |
| `{= room.area * 100 / sum(rooms.area) \| 0.0} %` | inuti en upprepning över rummen: detta rums andel |
| `{= upper(project.client)}` | beställarens namn med versaler |

- **Namn** är fältens nycklar, så som **Infoga → Fält…** visar dem (`areas.built`, `project.name`, `counts.doors`); inuti en upprepning även dess posts (`room.area`, `storey.name`). Ett värde som *120,50 m²* läses som sitt tal, 120.5.
- **En samling över alla sina poster** läggs inuti en funktion: `sum(rooms.area)`, `average(rooms.area)`, `max(storeys.height)`, `count(rooms)`.
- **Funktionerna** är desamma som i alla Lapin-formler: `round`, `min`, `max`, `abs`, `if`, `sum`, `average`, `count`, textfunktionerna `upper`, `lower`, `concat`… [Parametrar beräknade med formler](interface.md#parametrar-beraknade-med-formler) listar dem.
- **Formatet** efter strecket skriver talet med dokumentets decimaltecken: `0.00` ger *1,42* i ett rumänskt eller svenskt dokument och *1.42* i ett engelskt; `#,##0` grupperar tusentalen. Utan format har ett beräknat tal upp till tre decimaler, och ett fälts eget värde skrivs ut som det är.

**Infoga → Formel…** föreslår, medan du skriver, de fält, samlingar och funktioner som passar, och visar formelns aktuella värde; **Infoga** sätter in den vid markören. I texten är en formel en violett bricka med sitt värde; klicka på den för att ändra den i inställningarna till höger.

![Infoga → Formel…: fälten som passar det som skrivs](shots/documents-formula-suggest.webp)

![Formeln med sitt nuvarande värde, innan den infogas](shots/documents-formula.webp)

![I förhandsvisningen, kvoten och varje rums andel skrivna som tal](shots/documents-formula-preview.webp)

En formel som inte kan beräknas – ett fält som fortfarande är tomt, ett namn som inte finns, en division med noll – markeras som ett tomt fält och listas i **Att komplettera** med sin text; för du musen över den står det varför. Ingenting av den skrivs ut i DOCX, ODT eller PDF.

## Referensdokument i ett dokument

Ett dokument läser de handlingar som projektet har tagit emot (se [Referensdokument](reference-documents.md#i-skriftliga-dokument)): fälten `{{ref.cu.number}}`, `{{ref.cu.date}}`, `{{ref.cu.issuer}}` och liknande för varje typ, upprepningarna över *Referensdokument* och över *Stadsplaneringsintygets checklista*, samt två tabeller. **Infoga → Tabell från projektet…** erbjuder **Tillstånd och godkännanden** och **Referensdokument**; den senares inställningar har **Typ**, **Mapp** (med sina undermappar) och **Status** (som standard de dokument som varken är ersatta eller återkallade).

## Anteckningsboksresultat i ett dokument

En [resultatcell](python.md#resultatceller) i en anteckningsbok sparad i projektet – värden med sina enheter, tabeller, anteckningar, diagram, bilder av vyer – kan visas i ett dokument. **Infoga → Anteckningsboksresultat…** listar varje resultat som projektet behåller: dess anteckningsbok och id, cellen som skrev det, när, och en varningssymbol på det som är inaktuellt. Ett resultat från en anteckningsbok som inte sparats någonstans (i din mapp, eller en ny) behålls bara för sessionen, så det listas nedtonat: spara anteckningsboken i projektet först.

- Dokumentet visar resultatet **som det sparades**: dess värden med sina enheter (en längd i meter så som dokumentet skriver längder) och dokumentets decimaltecken, dess tabeller som dokumentets tabeller med sin summarad, dess anteckningar som dokumentets text, dess diagram och bilder av vyer som bilder, och en rad under som anger vilken cell som gjorde det, när och med vilket Lapin.
- I dess inställningar: **Resultat**, **Vad den visar** (värden, tabeller, diagram, bilder av vyer, Markdown-text) och **Ursprungsrad**.
- Ett resultat vars cells kod eller modellen har ändrats sedan det skapades visas med märket **inaktuellt** och listas i **Att komplettera**; ett som projektet inte längre behåller markeras som ett tomt fält. Ingetdera märket skrivs ut i DOCX, ODT eller PDF, och exporten anger hur många som återstår.
- **Uppdatera** (på blocket och i dess inställningar) öppnar anteckningsboken och kör cellen som skriver resultatet, och frågar först om du litar på skriptet precis som för alla projektskript. Ett dokument kör aldrig Python av sig självt.
- I en mall kan ett resultatblock stå inuti en upprepning eller ett villkor som vilket annat block som helst; det visar samma resultat i varje post.
- En hel anteckningsbok kan bli ett dokument: **Skapa ett dokument** i anteckningsboken ([En beräkningsanteckning](python.md#en-berakningshandling)). Ett sådant dokument görs om från sin anteckningsbok därifrån, så **Uppdatera från mall** gäller inte för det.

## Mallar

**Spara som mall…** behåller dokumentets text, layout, indata och stil som en mall. Ge den en titel och en beskrivning och välj var den ska sparas:

- **Det här projektet**: den följer med projektfilen till den som öppnar den.
- **Den här datorns bibliotek**: varje projekt på den här datorn erbjuder den.
- **Båda**.

**Spara som** kan ersätta en mall du sparat tidigare; dokument som redan gjorts från den behåller sin text tills **Uppdatera från mall**. Den nya mallen erbjuds genast under **Nytt från mall**.

![Spara som mall: titeln, beskrivningen och var den ska sparas](shots/documents-save-template.webp)

**Hantera → Projektinställningar… → Dokumentmallar…** listar mallarna i tre grupper: **Inbyggd** (Lapins), **Det här projektet** och **Den här datorn**. För den valda:

- **Byt namn** och **Ta bort** (borttagning av en projektmall är ett ångrasteg; dokument gjorda från den behåller sin text).
- **Duplicera till projektet** eller **Duplicera till biblioteket**: en inbyggd mall ändras bara genom en kopia.
- **Kopiera till biblioteket** eller **Kopiera till projektet**, för att flytta en från den ena platsen till den andra.
- **Exportera…** skriver mallen som en `.json`-fil; **Importera…** läser in en i det här projektet eller i den här datorns bibliotek. Så delar kollegor ett företags mallar.

![Dokumentmallar: de inbyggda mallarna, projektets och den här datorns, den valda med sin stil](shots/document-templates.webp)

## Företagsstil

Ett dokument, och en mall i projektet eller biblioteket, har en egen stil: fliken **Stil** i dialogrutan Dokument för det visade dokumentet, avsnittet **Stil** i Hantera → Projektinställningar… → Dokumentmallar… för en mall. Inbyggda mallar behåller Lapins utseende: duplicera en för att ge den ditt eget.

- **Teckensnitt (DOCX, ODT)**: Arial (Lapins), Calibri, Times New Roman, Georgia, Verdana eller Liberation Sans.
- **PDF-teckensnitt**: Helvetica eller Times, PDF:ens egna teckensnitt; som standard det som ligger närmast teckensnittet ovan.
- **Textstorlek (pt)**: brödtextens storlek, från 6 till 24 pt.
- **Rubrikernas färg**.
- **Logotyp i sidhuvudet**: **Välj logotyp…** tar en PNG eller JPEG (under 1 MB); ställ in dess **Bredd (mm)** och om den står **Till vänster** eller **Till höger**. Den skrivs ut likadant i DOCX, ODT och PDF.

Ett prov under fälten visar sidans topp så som filerna blir. **Lapins eget utseende** tar bort stilen. Varje ändring är ett ångrasteg.

![Fliken Stil: rubrikernas färg och en logotyp i sidhuvudet, med provet](shots/documents-style.webp)

## Exportera

- **Exportera DOCX** och **Exportera ODT** skriver en fil du kan öppna och redigera i Word eller LibreOffice, med dess rubriker som programmets egna stilar, innehållsförteckningen och sidnumren som fält samt projektets bilder.
- **Exportera PDF** skriver dokumentet layoutat av Lapin, färdigt att skriva ut eller skicka.

Ett fält som fortfarande är tomt lämnas blankt i filerna, så kontrollera **Att komplettera** innan du exporterar.

## Ge ut dokument

**Hantera → Utgåva…** tar med dokumenten tillsammans med ritningsbladen och modellen (se [Projektmapp och utgåvor](cde.md)). Under **Dokument, vart och ett som PDF:** är varje dokument ikryssat från början; kryssa i **Även som DOCX** för att få en redigerbar kopia också. Varje fil namnges enligt ISO 19650-konventionen (`RP` för en rapport/beskrivning, `SP` för en specifikation), hashas och listas i följesedeln, och dokumentet får utgåvans revision och status.

![Utgåva: dokumenten tillsammans med ritningsbladen och modellen](shots/issue-documents.webp)

## Mallarna

Lapin levereras med dessa mallar:

- **Memoriu tehnic de arhitectură** (den arkitektoniska tekniska beskrivningen, enligt lag 50/1991): allmänna uppgifter från Projektinformation, med stadsplaneringsintygets nummer, datum och utfärdare; höjdregim (till exempel `P+1E`) och högsta höjd; areor – byggd, brutto, bruksarea och källare – totalt och per våning; rummen på varje våning med sina areor; väggarna efter typ, med sina skikt; bjälklag och tak; snickeriförteckningen; rumsytor; indata för befintlig tomt, användning, stomme, fasader, installationer, brandskydd, tillgänglighet, energieffektivitet och arbetsplatsens organisation.
- **Caiet de sarcini: tâmplărie și finisaje** (arbetsbeskrivningen för snickerier och ytskikt): projektets material efter kategori, snickeriförteckningen med sina antal, ytskikten rum för rum samt indata för allmänna villkor, krav, utförande och godkännande, med standardtexter att anpassa.
- **Borderou de piese scrise și desenate** (förteckningen över skriftliga och ritade delar): projektets dokument och dess ritningsblad, med nummer, titlar, skalor och revisioner.
- **Borderou de avize și acorduri** och dess engelska version **List of permits and agreements**: stadsplaneringsintygets nummer, datum, utfärdare och giltighet, de tillstånd och godkännanden som krävs med de dokument som svarar på dem, samt mottagna tillstånd.
- **Opis dosar de autorizare** och **Building permit application index**: de mottagna referensdokumenten (med sina sidantal där de är kända: en PDF:s sidor, en för en bild), de skriftliga delarna och ritningarna.
- **Foaie de capăt** och **Cover page**: projektets namn, tomt, beställare, projektör, nummer och skede, stadsplaneringsintyget och signaturerna.

De tre sista, och deras engelska versioner, är märkta **Vägledande** i listan: de är en utgångspunkt, och vad en myndighet kräver är upp till dig att kontrollera. Lapin levererar inte den officiella blanketten för bygglovsansökan: dess aktuella lydelse finns i föreskrifternas bilaga. För att ha den skriver du den en gång i ett dokument (dess fält som `{{project.client}}`, `{{project.address}}`, `{{ref.cu.number}}`…), och väljer sedan **Spara som mall…** till projektet eller den här datorns bibliotek.

Utgå från en av dem och ändra den i editorn, och välj sedan **Spara som mall…** för att ha din egen.

## För AI-assistenter

En assistent som är ansluten via Lapins MCP-brygga kan skapa ett dokument, fylla i dess indata och exportera det med `lapin_document_export`: se [Lapin and AI agents](https://github.com/Ciuntuc-BIM-Studio/lapin-pro/blob/main/docs/mcp.md#documents).
