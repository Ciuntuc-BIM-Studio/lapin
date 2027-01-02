# Bucla de optimizare a secțiunilor după calculul FEM (propus)

Cerut de utilizator (02.01.2027): „pentru calculul FEM trebuie să luăm în considerare loop-uri de optimizare: rulăm o analiză, primim un rezultat, ni se afișează în clar elementele supradimensionate și sugestii de optimizare (redimensionare) pentru a face mai economică execuția. La fel și pentru elementele structurale subdimensionate.” Decizia 5335. Se sprijină pe S1–S5 din `docs/plan-fem.md` (calculul, §12 verificările după normă) și pe bibliotecile de profile (`docs/plan-profile-libraries.md`). Totul în modulul deschis `analysis`, MIT, ca S0–S5 (decizia 742). Rezultatele rămân **orientative**; redimensionarea o hotărăște inginerul.

## 1. Ce există deja

- `analysis.checks` dă pentru fiecare bară, placă și perete **gradul de utilizare** (cea mai mare verificare), verificarea și combinația care guvernează, clauza și valorile intermediare (`DesignRun`, §12.1). La beton, armătura necesară (`analysis.reinforcement`), față de As,max și, când tipul are bare, față de cea pusă.
- Culorile după utilizare în 3D și în plan (0–1 verde–galben, peste 1 roșu), tabelul Checks, „Design checks” în Proprietăți, programul `designChecks` (`DesignSchedule`) pentru planșe.
- Secțiunea unui element vine din **tipul** lui: profilul metalic din bibliotecă (`section.profileId`), dreptunghiul de beton al tipului de stâlp sau grindă, secțiunea lemnului, grosimea peretelui și a plăcii din setul de straturi.
- Calculul e derivat după versiunea modelului (`AnalysisRun`, `DesignRun`); nimic nu schimbă modelul în afara comenzilor.

Ce lipsește: nimic nu spune **ce secțiune ar trebui** să aibă un element. Utilizarea 0,18 a unei grinzi și 1,40 a unui stâlp apar la fel de „colorate”, fără propunere, iar o schimbare de secțiune cere o nouă rulare pe care utilizatorul o face de mână, element cu element.

## 2. Ce face bucla

1. **Analizează**: calculul și verificările, ca azi.
2. **Clasează** fiecare element după utilizare, în benzile proiectului (§3): subdimensionat, strâns, economic, supradimensionat.
3. **Propune** pentru fiecare element care nu e în banda economică secțiunea cea mai economică care trece toate verificările (§4), cu utilizarea ei **recalculată**, nu estimată.
4. **Arată** clar: tabelul Optimizare, culorile pe benzi în 3D și plan, economia (kg de oțel, m³ de beton, kg de armătură, cofraj, lei/€ când proiectul are prețuri) (§6).
5. **Aplică** ce alege utilizatorul (una, un tip, toate), **un singur pas de undo**; modelul se schimbă, calculul se reface singur (e derivat după versiune), iar bucla arată noua stare.
6. **Repetă** până nu mai sunt propuneri sau până la numărul de runde ales: la o structură static nedeterminată forțele se redistribuie după rigidități, deci o grindă micșorată descarcă un stâlp și încarcă alt element. Fiecare rundă e vizibilă (runda, câte elemente s-au schimbat, masa totală, cea mai mare utilizare).

Bucla are două moduri:

- **Pas cu pas** (implicit): o rundă de propuneri; utilizatorul aplică ce vrea, calculul se reface, apar propunerile următoare.
- **Automat**: Lapin face rundele singur **pe o copie de calcul** (secțiunile schimbate doar în problema structurală, nu în model) până converge (nicio schimbare într-o rundă, sau un ciclu între două secțiuni oprit la cea mai mare), apoi arată rezultatul final ca propunere: ce tipuri se schimbă, cu ce utilizări, cu ce economie. Modelul se schimbă abia la **Aplică**, tot un pas de undo. Aceeași regulă ca la configuratoare: previzualizarea e a motorului, din același cod ca rezultatul.

## 3. Benzile de utilizare (ale proiectului, configurabile)

| Banda | Implicit | Înseamnă |
|---|---|---|
| Subdimensionat | η > 1,00 | nu trece: **propunere obligatorie** (roșu) |
| Strâns | 0,95 < η ≤ 1,00 | trece, fără rezervă (portocaliu) |
| Economic | 0,60 ≤ η ≤ 0,95 | ținta (verde) |
| Supradimensionat | η < 0,60 | trece, dar se poate mai ușor (albastru) |

- Pragurile se dau pe proiect și, separat, pe material (oțel, beton, lemn, zidărie) și pe fel (stâlp, grindă, placă, perete), în `analysisDesign` (`analysis.setDesign {optimisation: {...}}`, un pas de undo). Valorile implicite sunt **orientative**, practica birourilor (de confirmat de utilizator, §9).
- La **beton**, utilizarea de azi (armătura față de As,max) nu spune singură dacă secțiunea e prea mare. Supradimensionarea se citește și din **procentul de armare**: armătura minimă guvernează (As,min din 9.2.1.1 / 9.5.2) și procentul necesar e sub banda economică. Benzile de armare implicite (orientative, de confirmat): grinzi 0,8–1,5 %, stâlpi 1,0–2,5 %, plăci 0,3–0,6 %. Subdimensionarea se citește și din zona comprimată (x/d peste limită, armătură comprimată necesară), VEd > VRd,max, ρ > ρmax, aglomerarea barelor și raportul L/d (`SpanDepthTable`).
- **Verificarea care guvernează** rămâne spusă: o grindă poate fi „supradimensionată” la încovoiere și totuși dată de săgeată; propunerea nu coboară sub ce cere SLS, focul, seismul (deplasarea relativă de nivel, θ) sau ordinul doi.

## 4. Propunerea: secțiunea candidată

Pentru fiecare element (sau tip, §5) se caută, în ordinea costului, **prima secțiune care trece toate verificările** în banda economică; subdimensionatul urcă, supradimensionatul coboară.

- **Oțel**: profilele aceleiași familii (IPE 240 → IPE 220 / 270) din bibliotecile pe care proiectul le folosește; opțional alte familii permise (HEA în loc de IPE la stâlpi, RHS în loc de HEA), cu masa pe metru drept cost. Clasa secțiunii, flambajul și flambajul lateral se recalculează pe profilul nou.
- **Beton**: dimensiunile în **pasul modulului** (implicit 5 cm), în limitele date (implicit: stâlp min 25 cm, grindă lățime min 20 cm, înălțime după L/d), păstrând ce e fixat (lățimea grinzii = grosimea peretelui, fața stâlpului în fațadă). Costul: beton + armătura necesară + cofraj, nu doar volumul. Propunerea spune și armătura necesară nouă; nu pune bare (ca azi, Lapin nu pune bare singur).
- **Lemn**: secțiunile uzuale ale pieței (lista proiectului; implicit 20 mm pas la masiv, lamelele de 40 mm la GL) și clasa (C24 → C30, GL24h → GL28h) când e permis.
- **Plăci**: grosimea în pas de 1 cm, între limita L/d și cea de străpungere; armătura pe straturi recalculată.
- **Zidărie**: grosimea peretelui din setul de straturi al tipurilor existente, clasa blocului și a mortarului; adesea propunerea e „nu se poate mai subțire” sau „cere stâlpișori / centuri” (spusă ca notă, nu ca redimensionare).
- **Ce poate schimba o propunere** (răspunsul 9 al utilizatorului, §10): nu doar secțiunea, ci orice parametru de care depind verificările, fiecare ca o pereche `{parametru, de la, la}`, mai multe pe același rând:
  - **dimensiunile** (profilul, b × h, grosimea plăcii sau a peretelui);
  - **materialul și clasa lui**: betonul (C20/25 → C30/37), oțelul (S235 → S355), lemnul (C24 → C30, GL24h → GL28h), blocul și mortarul la zidărie, sau alt material când e permis;
  - **armătura**: diametrul barelor longitudinale, numărul lor, diametrul și pasul etrierilor, plasa plăcii (diametru și pas pe direcții), din setările tipului (`bars`, `stirrups`, modulul `rebar`); o propunere aplicată pune armătura propusă ca armătură a tipului, verificată apoi ca „necesară față de cea pusă”;
  - **altele** de care depinde o verificare și pe care proiectul le permite (de pildă acoperirea la foc, clasa de serviciu nu: aceea e a mediului, nu a proiectantului).
  Proiectul spune ce parametri are voie bucla să schimbe, pe material și fel (implicit: dimensiunile, clasa materialului și armătura); costul decide între combinații (o clasă de beton mai mare poate fi mai ieftină decât o secțiune mai mare). Pe rând, fiecare parametru propus se poate schimba de mână, iar rândul se recalculează.
- **Recalculat, nu estimat**: fiecare candidat final se verifică pe problema structurală cu secțiunea schimbată (rigiditatea, masa și greutatea proprie noi). Căutarea folosește o estimare rapidă (aceleași eforturi, rezistența nouă) doar ca să ordoneze candidații; propunerea afișată are utilizarea din calculul refăcut.
- **Nimic găsit**: spus cu motivul („cel mai mare IPE din bibliotecă nu trece: 1,12 la flambaj”; „beton: x/d depășit și la 80 cm; mărește lățimea sau schimbă sistemul”).

## 5. Tipuri, grupuri și standardizare

Secțiunea e a tipului, deci:

- **Implicit, propunerea e pe element** (răspunsul 5 al utilizatorului, §10): fiecare element primește secțiunea lui; la Aplică, elementele care ajung la aceeași secțiune trec pe un tip existent cu acea secțiune (din aceeași familie și material) sau pe unul nou, numit după secțiune („IPE 220”, „Stâlp 30×30”), cu GlobalId-urile elementelor păstrate; tipul rămas fără elemente rămâne în proiect. Un pas de undo.
- **Pe tip** (opțiune): guvernează elementul cel mai solicitat al tipului; tabelul arată câte elemente are tipul și cât de risipite sunt celelalte.
- **Standardizarea**: numărul maxim de secțiuni diferite pe familie și nivel (implicit fără limită), pentru că pe șantier cinci profile diferite costă mai mult decât câteva kilograme de oțel. Bucla preferă atunci secțiunile deja folosite.
- **Blocat**: un element sau un tip se poate marca „nu se redimensionează” (arhitectura îl fixează); bucla îl verifică, dar nu-l propune.

## 6. Interfața

- În dialogul de rezultate, secțiunea **Optimisation** lângă Checks: rândurile grupate pe benzi (subdimensionate întâi), cu elementul sau tipul, secțiunea actuală și utilizarea ei, verificarea care guvernează, **secțiunea propusă și utilizarea ei recalculată**, diferența de masă / volum / cost, și o bifă; butoanele **Apply selected**, **Apply all undersized**, **Run automatic loop** (cu numărul maxim de runde), **Lock**. Sus: totalurile (masa de oțel, betonul, armătura, costul) înainte și după, runda, cea mai mare utilizare.
- Culorile pe **benzi** în 3D și plan (opțiunea „Optimisation bands” pe card, lângă „Utilisation”), prin `VisibilityGraphics`, deci și pe planșe.
- În Proprietăți, la elementul ales: banda, propunerea, „Apply” și „Lock”.
- Un program `optimisation` (ca `designChecks`) pentru planșe și export: ce s-a propus, ce s-a aplicat.
- Mențiunea „orientativ” pe fiecare ecran. Toate textele în toate limbile din `ui/src/i18n`; pagina din ghid (EN și RO) și o scenă în `scenes.mjs`.

## 7. Motorul

- `analysis.optimisation {storeyId?, material?, scope?: "type" | "element"}` → `{bands, rounds?, members: [{id, typeId, band, utilisation, governing, current: {section, mass, cost}, proposal?: {section, utilisation, governing, mass, cost, why}, locked}], totals: {before, after}, notes, indicative: true}`. O **interogare**, derivată la fiecare cerere, ținută în memorie după versiunea modelului ca `DesignRun`; niciodată stocată.
- `analysis.optimise {rounds?, scope?}` → aceeași formă, după bucla automată pe copia de calcul (`StructuralProblem` cu secțiunile înlocuite; modelul neatins). Rulează în fundal, cu progres și anulare; reutilizează structura sistemului și factorizarea simbolică între runde (§14.21–14.22 din `plan-fem.md`: doar rigiditățile se schimbă, nu topologia).
- `analysis.applyOptimisation {items: [{id | typeId, section, split?}]}` → schimbă tipurile (sau face tipurile noi), **o comandă, un pas de undo**; `analysis.setDesign {ids, optimisationLock}` pentru blocare. Listate în `EngineDispatcher.AllowedRemote` ca `analysis.setDesign`, în catalogul de comenzi (`node scripts/command-catalogue.mjs`), deci și în Python (`lapinbim`) și MCP.
- Costul: din estimarea proiectului când există (modulul `cost`, prin un serviciu al platformei, fără dependență de modul, ca `IScheduleCosts`), altfel cantitățile (kg, m³, m²). Prețurile sunt ale utilizatorului; ce livrează Lapin e marcat orientativ.
- **Mari modele**: o rundă = un calcul + verificări; căutarea candidaților e locală (pe eforturile rundei), deci nu înmulțește calculele cu numărul de candidați. Ținta de confirmat: casa din ghid sub 2 s pe rundă, blocul P+4 sub 30 s.

## 8. Etapele

| Etapă | Ce |
|---|---|
| **O1. Benzile** (construit 02.01.2027) | Clasarea în benzi (utilizare + procentul de armare la beton), setările proiectului, culorile pe benzi, tabelul fără propuneri. Util singur: „ni se afișează în clar”. Construit: `analysis.optimisation`, `Lapin.Analysis/Design/Optimisation.cs`, `analysis.setDesign {optimisation}` și `{ids, optimisationLock}`, secțiunea Optimisation, „Optimisation bands” pe card, banda în Proprietăți. Fiecare rând spune și ce ar schimba o propunere (`drivers`: section, material, reinforcement, reinforcement.stirrups, după §4), iar O2 adaugă `current` și `proposal {changes: [{parameter, from, to}]}` lângă ele. Culorile sunt ale suprapunerilor de ecran (ca „Utilisation” azi), nu încă ale planșelor: programul `optimisation` pentru planșe e în O5. |
| **O2. Propunerea la oțel și lemn** (construit 02.01.2027) | Candidații din biblioteci, estimarea rapidă, verificarea pe calculul refăcut, Aplică pe tip, un pas de undo. Construit: `analysis.optimisation {proposals: true, scope?}` (`current`, `proposal {changes, utilisation, estimate, rechecked, band, mass, cost, why}` sau `noProposal {reason, why}`, `proposalTotals`, `choices`), `analysis.optimisationCheck {items}` pentru rândurile editate, `analysis.applyOptimisation {items: [{id, changes: [{parameter, to}]}]}` (o comandă, un pas de undo, tip existent de aceeași clasă și familie refolosit, altfel tip nou numit după secțiune, GlobalId păstrate); verificarea prin `IQueryContext.WhatIf` (comanda Aplică rulată pe o copie a modelului, până la 4 runde: mai greu peste bandă, mai ușor sub ea, înapoi la ultima variantă bună); tipurile schimbate prin `IMemberResizing` (Structure, Steel), prețurile prin `IElementCosts` (Cost); setările `parameters`, `families`, `grades`, `sizes`, `scope`; GL30h și GL32h adăugate. Alegeri: `proposals: true` păstrează O1 rapid; toate propunerile sunt reverificate împreună (ca „Aplică toate subdimensionatele”), deci o propunere ține cont de celelalte; lemnul din șarpantă (sursa acoperiș) nu are tip redimensionabil în O2 (`notResizable`); betonul e O3. `Lapin.Analysis/Design/Proposals.cs`, `OptimisationProposalTests.cs`. |
| **O3. Beton, plăci, zidărie** | Dimensiunile în pasul modulului, limitele, costul beton + armătură + cofraj, grosimile plăcilor, notele la zidărie. |
| **O4. Bucla automată** | Rundele pe copia de calcul, convergența și ciclurile, progresul și anularea, totalurile înainte/după. |
| **O5. Standardizarea și împărțirea tipurilor** | Numărul maxim de secțiuni, tipurile noi, blocarea; programul `optimisation`, ghidul și scena. |

**Testele întâi** (ca la S1–S5, cifrele din teorie, calculate de mână în comentariul testului): grinda simplu rezemată IPE cu M cunoscut → cel mai mic IPE cu Wpl·fy/γM0 ≥ MEd; stâlpul HEB la flambaj → profilul cu χ·A·fy ≥ NEd; grinda de beton 30×60 cu armătură minimă guvernantă → propunerea 25×45 cu As recalculat; cadrul portal nedeterminat în care micșorarea riglei mută momentul în stâlpi (bucla converge în două runde); ciclul între două profile oprit la cel mai mare; elementul blocat rămâne; GlobalId-urile păstrate la împărțirea tipului.

## 9. De hotărât de utilizator

1. **Benzile implicite**: η economic 0,60–0,95, supradimensionat sub 0,60, strâns peste 0,95? Altele pe material?
2. **Betonul**: supradimensionarea citită din procentul de armare (benzile 0,8–1,5 % grinzi, 1,0–2,5 % stâlpi, 0,3–0,6 % plăci) și din armătura minimă guvernantă: de acord, sau alte valori?
3. **Pasul și limitele la beton**: 5 cm, stâlp min 25 cm, grindă lățime min 20 cm?
4. **Ce minimizează bucla**: masa / volumul, sau costul din estimare când există (și atunci cofrajul și manopera contează)?
5. **Pe tip sau pe element** implicit: propunerea pe tip (mai puține secțiuni) cu „împarte tipul” la cerere, sau invers?
6. **Bucla automată**: doar propune (modelul schimbat abia la Aplică), cum e scris, sau poate aplica singură subdimensionatele?
7. **Familiile permise**: doar aceeași familie implicit (IPE rămâne IPE), altele la alegere?
8. **Primul pas**: O1 (benzile, fără propuneri) întâi, apoi O2?

## 10. Răspunsurile utilizatorului (02.01.2027)

„De acord cu valorile propuse, începem cu O1 și continuă până termini.”

1. **Benzile**: cele propuse (economic 0,60–0,95, supradimensionat sub 0,60, strâns peste 0,95), configurabile pe material și fel.
2. **Betonul**: procentul de armare și armătura minimă guvernantă, cu benzile propuse (grinzi 0,8–1,5 %, stâlpi 1,0–2,5 %, plăci 0,3–0,6 %).
3. **Pasul și limitele**: 5 cm, stâlp min 25 cm, grindă lățime min 20 cm.
4. **Costul, dar și masa**: bucla minimizează costul când proiectul are prețuri (estimarea), iar masa se arată mereu lângă el; fără prețuri, masa (oțel, lemn) și volumul + armătura (beton) decid. Criteriul se poate schimba pe proiect (`cost` | `mass`).
5. **Pe element** implicit (§5); pe tip la alegere.
6. **Doar propune**, cu butonul Aplică după aprobare; fiecare rând se poate **debifa** (nu se aplică), iar pe fiecare rând se poate **schimba valoarea** propusă (alt profil din listă, alte dimensiuni la beton și lemn, altă grosime), utilizarea rândului schimbat recalculată înainte de Aplică.
7. **Alte familii se pot alege**: proiectul listează familiile permise pe fel (implicit aceeași familie), iar pe rând lista de profile arată și celelalte familii ale bibliotecilor.
8. **Primul pas**: O1, apoi O2–O5 fără altă întrebare.
9. **Nu doar dimensiunile** (02.01.2027, în completare): propunerile pot schimba și clasa betonului sau materialul, diametrul armăturii și alți parametri (§4, „Ce poate schimba o propunere”); fiecare se poate schimba pe rând.
