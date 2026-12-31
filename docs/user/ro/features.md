---
title: Ce face Lapin și ce nu face
order: 11
summary: O listă sinceră, pe domenii, a ceea ce Lapin face complet, a ceea ce face cu limite pe care le numim și a ceea ce nu face încă.
---

# Ce face Lapin și ce nu face

Această pagină este o listă făcută să fie sinceră. Alegerea unui program de modelare costă luni de muncă, așa că trebuie să știi dinainte ce face Lapin bine, unde are limite și ce nu face deloc. Acolo unde ghidul descrie o limită, tabelul o repetă în câteva cuvinte și trimite la pagina care o explică.

Fiecare rând are o **Stare**:

- **da**: funcționează așa cum îl descrie ghidul.
- **mai simplu**: funcționează, cu limitele din note: o versiune mai mică a ceea ce oferă alte programe, sau o primă etapă.
- **nu**: Lapin nu face asta.

Îți lipsește ceva sau o limită îți oprește lucrul? Spune-ne. Scrie pe [forum](https://forum.lapinbim.com), în categoria **Ideas**, sau trimite un raport din Lapin (**Help → Report an issue…**). Cererile utilizatorilor hotărăsc ce se construiește mai departe.

## Pereți și goluri

| Domeniu | Stare | Note |
|---|---|---|
| [Pereți drepți și curbi](walls.md), îmbinări, straturi, tipuri | da | Tipuri cu straturi, îmbinări automate, capete teșite sau cu formă, profile și ancadramente. |
| Pereți înclinați, conici și cu grosime variabilă | da | Desenați printr-un profil sau cu înălțimea de sus și grosimea setate pe lungime. |
| Pereți sub acoperiș, pe ce se află sub ei | da | Capătul de sus urmează acoperișul, cel de jos terenul sau planșeul de dedesubt. |
| Pereți cortină | da | Grilă, montanți și panouri, editabile după generare. |
| Grile cortină pe planuri înclinate (acoperișuri vitrate, pergole) | mai simplu | Făcute pentru acoperișuri vitrate, copertine și pergole; unele setări mai fine ale peretelui cortină nu sunt încă comune. |
| [Uși și ferestre](doors-windows.md) dintr-un configurator | da | Geamuri, montanți, canaturi, mânere, solbancuri, obloane, uși de garaj, jaluzele, ferestre bay, bow și box. |
| Goluri fără ușă sau fereastră, goluri prin mai mulți pereți | da | |
| Rezistența termică și coeficientul U al unui perete | da | EN ISO 6946, condens după Glaser. |
| U cu montanți care străbat un strat | mai simplu | Straturile cu montanți se iau în calcul; un calcul complet al straturilor punțite pentru orice ansamblu nu se face. |
| Tipuri de perete partajate dintr-o bibliotecă | da | Tipurile sunt în proiect și pot fi distribuite ca extensii. |
| Pereți dintr-o scanare | mai simplu | O scanare poate sugera pereți, plăci, uși și ferestre; verifici tu ce găsește. |

## Planșee, acoperișuri și tavane

| Domeniu | Stare | Note |
|---|---|---|
| [Planșee](floors-roofs.md) după contur, margini curbe, goluri | da | Racordări, arce, trasare din pereți. |
| Planșee în pantă, pante spre un sifon | da | |
| Planșee cu grinzi și fâșii | da | |
| Acoperișuri: în patru ape, în două ape, cu cioc, într-o apă, mansardă, boltă, terasă | da | Reguli pe fiecare margine (streașină sau fronton, pantă, consolă). |
| Decupări în acoperiș, tăiere și tunsere | da | |
| Șarpantă de lemn | da | |
| [Panouri de acoperiș](roof-panels.md) (țiglă metalică, fals fald) | da | Ce se cumpără după lungime, resturi refolosite în coame, accesorii. |
| [Tavane false](ceilings.md) | da | Grilă de plăci sau gips-carton, cu panouri de lumină și difuzoare. |
| Plinte | da | |
| Cupole și acoperișuri libere | mai simplu | Se fac în Studio ca solide sau SubD; sunt solide Studio, nu acoperișuri cu regulile unui acoperiș. |

## Scări, rampe, balustrade

| Domeniu | Stare | Note |
|---|---|---|
| [Scări](stairs.md): dreaptă, în L, în U, în două rampe, spirală, curbă, bifurcată | da | Cu podest sau trepte balansate; tipuri gata făcute. |
| Scară în patru rampe în jurul unui gol pătrat | mai simplu | Toate cele trei colțuri se întorc la fel, pe podeste sau pe trepte balansate (numărul treptelor balansate poate diferi la fiecare colț); un podest la un colț și trepte balansate la altul nu se pot face. |
| Scară din schiță | da | |
| Scară la orice înălțime, trepte de intrare | da | |
| Scara întâlnește grindă, planșeu sau perete | da | Scara se oprește la fața structurii în care intră. |
| Tabel cu trepte și contratrepte, trepte numerotate | da | |
| Rampe | da | |
| Balustrade (stâlpi, vergele, sticlă, cabluri, plină) | da | Arce, racordări, șanfrene. |
| Balcoane | da | |
| [Lifturi](elevators.md), scări rulante și benzi rulante | mai simplu | Dimensionate după EN 81-20 și EN 115-1 cu valori orientative; fără calcul de trafic al liftului. |

## Structură

| Domeniu | Stare | Note |
|---|---|---|
| [Stâlpi, grinzi, fundații](structure.md) și tipurile lor | da | |
| Grinzi în pantă și stâlpi înclinați | mai simplu | O grindă curbă nu poate fi în pantă; un stâlp înclinat cu capitel, straturi de finisaj sau capete de oțel rămâne vertical. |
| Ferme și cadre desenate ca linii | mai simplu | Prima etapă. Încă nu: îmbinări cu întrerupere, plăci de îmbinare și cuie, ferme care urmează singure panta acoperișului, șabloane parametrice. |
| Piloți, radiere pe piloți, fundații continue | da | |
| [Oțel](steel.md): bare, capete, decupări, tăieri în unghi, îmbinări | da | |
| [Lemn](wood.md): pereți cu schelet de lemn | da | Montanți pe un modul, tălpi, rigle, goluri încadrate după reguli. |
| [Armături](rebar.md): bare în secțiuni, planuri, tabele | mai simplu | Armare simplă pentru desene și tabele de oțel; seturile de armături nu se exportă în IFC. |
| [Încărcări](loads.md), cazuri și combinații | da | CR 0-2012 sau EN 1990, cu factorii tăi. |
| [Analiză structurală](analysis.md): liniar statică, plăci și pereți ca elemente de înveliș, moduri, seism | mai simplu | Verificări după EN 1992, EN 1993 și celelalte norme din pagină, cu limitele pe care le listează; pentru un caz în afara lor, folosește un program de calcul dedicat. |
| Incendiu și căi de evacuare | mai simplu | Capacități de ocupare și lățimi de ieșiri după reguli; traseele, distanțele de parcurs și fundăturile nu se calculează încă. |
| [Pereți din pământ](earth.md) | mai simplu | Experimental; valori orientative. |

## Încăperi și suprafețe

| Domeniu | Stare | Note |
|---|---|---|
| [Încăperi](rooms.md) cu un clic, nume, numere, culori, legende | da | |
| Linii de separare, spații exterioare | da | |
| Finisaje de încăpere și pictorul de finisaje | da | |
| Planuri de suprafețe cu coeficienți și ținte | da | |
| Încăperi dintr-un fișier IFC | da | |
| [Planul încăperilor](space-layout.md), [Anvelopa](shell.md), [panoul de idei](ideation.md) | mai simplu | Încăperile și corpul clădirii din schițe rapide; corpul Anvelopei are deocamdată doar laturi drepte. |
| [Studii de lumină naturală](daylight.md) | da | Ore de soare, factor de lumină naturală, iluminare. |
| Export de model energetic | mai simplu | gbXML și EnergyPlus IDF; pereții curbi urmează coardele încăperii lor, pereții cortină se scriu opaci, un acoperiș în pantă peste o încăpere se scrie plat. |

## Teren și amplasament

| Domeniu | Stare | Note |
|---|---|---|
| [Coordonate reale](site.md), releveu, parcelă, vecini | da | Din DXF, CSV, GeoJSON, CityJSON și o imagine georeferențiată. |
| Teren din puncte și curbe de nivel, sistematizare | da | Platforme, pante, linii caracteristice, rigole, borduri. |
| Drumuri, alei și intersecțiile lor | da | |
| Pavaje | da | |
| Planuri de situație și de încadrare | da | |
| Copaci, arbuști, oameni, mașini | da | Colorați, machetă sau detaliați în vederea realistă. |
| Porți | da | |
| [Lucrări de șantier](site-works.md): schele și cofraje | da | |
| [Grădină și fermă mică](garden.md) | mai simplu | Experimental; culturi obișnuite în România. |

## Desen, adnotare și cote

| Domeniu | Stare | Note |
|---|---|---|
| [Linia de comandă](drafting.md) cu cuvintele din AutoCAD sau Rhino | da | Un singur set de [comenzi](commands.md) pentru Draft și Studio. |
| Prinderi, măsurare, selecție, copiere | da | |
| Linii, arce, polilinii, hașuri, text | da | |
| Cote: aliniate, liniare, în lanț, dintr-o cotă temporară | da | |
| Cote exterioare și cote de încăpere | da | Scrise după reguli, deci urmează modelul. |
| Cote care se regenerează pe un singur rând pe latură, cu grupuri | nu | Încă nu. |
| Etichete, tabele, axe | da | |
| Text îmbogățit | mai simplu | Aldin, cursiv, liste și câmpuri editate direct pe desen; nu e un procesor de text complet. |
| Simboluri desenate de tine, editor de simboluri | da | |
| Tipuri de linie și standarde de desen | da | Standardele tale ca bibliotecă. |
| Calcare peste un PDF sau o imagine | da | |
| Constrângeri într-o schiță | mai simplu | Orizontal, tangent, egal, fix și cote, în [schițele](sketch-constraints.md) solidelor și ale pieselor; desenul simplu le ține oprite. |
| Prinderi după gazdă și spațiere egală (EQ) | nu | Încă nu. |

## Vederi, secțiuni, planșe, PDF

| Domeniu | Stare | Note |
|---|---|---|
| Planuri, [secțiuni](views.md), fațade, vederi 3D | da | |
| Cutie de secțiune, raze X, un etaj odată, plimbare într-o încăpere | da | |
| Domeniul vederii, decupare, regiuni de plan, vederi inserate, detalii | da | |
| Vizibilitate / Grafică | da | Pe categorii, pe vedere, cu legături și importuri. |
| Rotirea unui plan | da | |
| Umbre de soare și 3D realist | da | |
| [Randare](render.md) a vederii 3D | da | Lumina urmărită așa cum se reflectă. |
| [Grafica materialelor](material-graphics.md): hașuri și umpleri | da | |
| [Planșe](sheets.md) cu cartuș | da | |
| Ieșire PDF și DXF | da | |
| Ieșire DWG | nu | Lapin citește DWG (AutoCAD 2004–2018) și scrie DXF. |
| Seturi de publicare | da | |
| [Desene de execuție](shop-drawings.md) ale unui element | da | |
| Variante de proiectare | da | Alternative într-un singur proiect, pe vedere și pe tabel. |
| Mouse 3D | da | |

## Tabele și cantități

| Domeniu | Stare | Note |
|---|---|---|
| [Tabele](schedules.md) de uși, ferestre, încăperi, orice | da | Rânduri și coloane proprii, formule, filtre. |
| Cantități, inclusiv pentru elementele IFC importate | da | |
| Grafice dintr-un tabel | da | |
| Import de tabele dintr-o foaie de calcul | da | [Import de tabele](tables.md). |
| [Clasificări](classifications.md): Uniclass, OmniClass, CCI, proprii | da | |
| [Deviz](cost.md) | mai simplu | Listele tale de prețuri înmulțite cu cantitățile; prețurile livrate de Lapin sunt orientative. |
| [Planificare](planning.md), grafic Gantt | mai simplu | Drum critic și legături cu decalaje; nu înlocuiește un program complet de management de proiect. |
| [Documente](documents.md): memorii și caiete de sarcini din șabloane | da | DOCX, ODT și PDF. |

## Grupuri, componente, legături, federare

| Domeniu | Stare | Note |
|---|---|---|
| [Grupuri](groups.md) | da | |
| Componente, seturi de detalii, tipuri de apartament, șiruri | da | O schimbare la o componentă schimbă toate copiile ei. |
| Legături la alt proiect Lapin, la un DXF, la un nor de puncte | da | |
| Modele foarte mari federate ca modele separate, pe dale | nu | Încă nu; un proiect Lapin legat intră ca modul doar pentru citire. |
| Ascunde pentru moment, selecție pe regiune sau lasou în 3D | da | |
| [Niveluri](levels.md), copiere pe etaje | da | |
| Calc al altui nivel sub un plan | mai simplu | Un nivel sub plan, cu culoare și opacitate; o vedere oarecare ca referință nu se oferă încă. |

## Studio și editorul de piese

| Domeniu | Stare | Note |
|---|---|---|
| Solide [Studio](studio.md): extrudare, împingere-tragere, rotunjire, golire, tăiere, repetare | da | |
| Mutarea muchiilor și vârfurilor unui solid în 3D | da | |
| Solide SubD și editarea cuștii | da | |
| Suprafețe NURBS | nu | |
| Plase din alte programe | mai simplu | Intră ca referințe; nu se editează ca solide. |
| Fișiere STEP | mai simplu | Suprafețele se citesc; ce Lapin desenează doar aproximativ se numără la import. |
| Operații booleene | da | |
| Din 3D în BIM: un solid devine element IFC | da | |
| [Editorul de piese](studio-parts.md) și [familiile](families.md) | mai simplu | Piese din schițe și formule, cu parametri; îmbinările cu pereți din afara piesei nu se păstrează când piesa se reconstruiește, iar un element importat sau un solid Studio nu poate fi adăugat. |
| [Corpuri tăietoare](cutter-bodies.md) | mai simplu | Fantoma corpului propriu al unei piese nu se poate ascunde separat încă; View → Cutters le ascunde pe toate. |
| Mobilier din tipuri parametrice | da | [Mobilier](furniture.md). |

## Instalații (MEP)

| Domeniu | Stare | Note |
|---|---|---|
| [Sisteme ca scheme](mep.md): încălzire, apă, canalizare, electrice, ventilație, gaz | da | Surse, capete și trasee, ca elemente IFC adevărate. |
| Jgheaburi de cabluri, ventilatoare | da | |
| Debite, dimensiuni, viteze și presiune pe trasee de apă, canalizare și canale de aer | mai simplu | Calculate din unități de debit și debitele terminalelor după regulile paginii, ca să verifici o schemă; nu e un program complet de proiectare hidraulică. |
| Detectarea coliziunilor, cu BCF | da | [Coliziuni](clash.md). |

## Schimb de date

| Domeniu | Stare | Note |
|---|---|---|
| Export IFC, IFC4 și IFC4X3 | da | [Import și export](import-export.md); nume, tipuri, straturi, GlobalId-uri și cantități păstrate. |
| Import IFC, recunoaște pereți, planșee, stâlpi, grinzi, uși, ferestre | da | Ce nu se recunoaște intră ca referință. |
| Import IFC: editarea a ce nu se recunoaște | mai simplu | O referință se poate muta, roti și copia, nu remodela. |
| Verificări IFC (IDS 1.0) | da | [Verificări IDS](ids.md). |
| Remarci BCF | da | |
| Fragments, BIM Open Schema | da | |
| Import și export DXF, import DWG | da | |
| Nori de puncte (LAS, LAZ, E57, PLY, XYZ, PTS, CSV) | da | Doar formate deschise. |
| Gaussian splats | mai simplu | Se văd și se măsoară; nu se exportă împreună cu modelul. |
| Export 3D: GLB, glTF, USD, USDZ, DAE, OBJ | da | |
| Import de plase: OBJ, STL, glTF, PLY, DAE | da | Ca referințe. |
| [Speckle](import-export.md#speckle): trimitere și primire | da | Doar în aplicația desktop. |
| [Archicad](archicad.md) prin add-on-ul Tapir | mai simplu | Doar în aplicația desktop; Lapin nu rulează scripturi GDL; piesele din bibliotecă sunt listate, nu create. |
| Fișiere Revit (.rvt, .rfa) citite direct | nu | Folosește IFC sau Speckle. |
| SDNF, JG Structures | da | |
| COBie | nu | |
| [Trimitere la Twinmotion sau D5](send-to-renderer.md), la Blender | da | Doar în aplicația desktop. |
| Lapin pentru browser (un fișier .html) | da | O instantanee: cine îl citește nu poate schimba proiectul. |

## Colaborare și CDE

| Domeniu | Stare | Note |
|---|---|---|
| [Lucru în comun](sharing.md) pe proiectul deschis | da | Criptat de la un capăt la altul; anularea e a fiecăruia. |
| [Dosarul proiectului și solicitările](cde.md), denumire ISO 19650, transmitale | da | |
| Lucru pe un [server CDE](cde-server.md) | mai simplu | Ai nevoie de serverul tău; Lapin nu îți găzduiește unul. |
| Registrul [documentelor de referință](reference-documents.md) | da | |
| Versiuni și recuperare după o cădere | da | [Fișiere](files.md). |

## Scripting și AI

| Domeniu | Stare | Note |
|---|---|---|
| [Scripturi Python](python.md) într-un caiet | da | Doar în aplicația desktop; Python-ul tău, 3.11 sau mai nou. |
| Înregistrarea a ce faci ca script | da | |
| [Grafuri vizuale](graphs.md) | mai simplu | Noduri din comenzile Lapin; un graf nu rulează cod și nu citește fișiere. |
| [Conectarea unui agent AI](mcp.md) (MCP) | da | Doar în aplicația desktop. |
| [Asistentul de model](assistant.md) | mai simplu | Un model local; propune valori pe care le aprobi tu. Doar în aplicația desktop. |
| [Extensii](extensions.md) și module de extensie | mai simplu | Modulele de extensie rulează doar în aplicația desktop. |

## Platforme și limbi

| Domeniu | Stare | Note |
|---|---|---|
| Aplicația desktop pentru macOS | da | Semnată și notarizată. |
| Aplicația desktop pentru Windows | mai simplu | Fiecare versiune se testează manual pe Windows înainte de publicare. |
| Aplicația desktop pentru Linux (.deb, .rpm, AppImage) | mai simplu | Pe plăci NVIDIA, Lapin pornește cu comutatoarele de care are nevoie fereastra; AppImage poate fi mai lent. |
| Actualizări | da | Doar în aplicația desktop. |
| [În browser](getting-started.md) | mai simplu | Aceeași aplicație, puțin mai lentă; lipsesc funcțiile marcate „doar în aplicația desktop”. |
| [Limbile interfeței](help.md) | da | Peste douăzeci, de la română și engleză la japoneză, ebraică și thailandeză; ghidul există în vreo douăsprezece. |
| Gratuit, cod deschis | da | Licență MIT. |
