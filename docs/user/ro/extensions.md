---
title: Extensii
order: 126
summary: Adaugi mobilier, șabloane de proiect, tipuri de pereți, uși și ferestre, simboluri, tipuri de linie, standarde de desen, pachete de reguli, forme de bare, parametri comuni, familii (piese), profile, hașuri, cartușe și liste de prețuri făcute de alții din catalogul Lapin Extensions, și le scoți din nou.
---

## Catalogul

**Lapin Extensions** e un catalog gratuit de lucruri făcute pentru Lapin de utilizatorii lui și de noi: pachete de mobilier, șabloane de proiect, biblioteci de profile, hașuri, cartușe și liste de prețuri. Fiecare intră în biblioteca pe care Lapin o are deja pentru el, așa că îl folosești ca și cum l-ai fi făcut tu.

Deschide **Fișier → Extensii…**. **Răsfoiește** arată catalogul: cauți după nume, etichetă sau ce conține o extensie, ori alegi o categorie.

![Extensii: Răsfoiește, detaliile unui pachet de mobilier](shots/extensions-browse.webp)

Clic pe o extensie ca să-i vezi detaliile înainte s-o instalezi:

- **Autor** și **Licență**. Fiecare extensie are o licență, aleasă de autorul ei. Una *permisivă* (MIT, CC-BY, CC0…) te lasă să folosești ce conține în orice proiect; la alta, *citește-i condițiile* întâi.
- **Necomercială**: o extensie a cărei licență interzice folosirea comercială (CC-BY-NC, PolyForm Noncommercial…) e marcată așa în listă și în detalii. O poți instala și învăța din ea, dar nu o folosi în lucrări plătite.
- **Merge cu**: versiunile Lapin pentru care a fost făcută. Una care nu se potrivește cu Lapin-ul tău spune asta în loc să ofere **Instalează**.
- **Mărime**, fișierul și **SHA-256**-ul lui: amprenta fișierului verificat de catalog.
- **Ce conține**: elementele ei, când autorul le enumeră.
- **Pagina** și **Subiectul de pe forum**: unde îi poți scrie autorului.

## Instalare, actualizare, dezinstalare

Clic pe **Instalează**. Lapin descarcă fișierul, verifică dacă mărimea și SHA-256-ul lui sunt exact cele din catalog (un fișier schimbat pe drum e refuzat și nu se instalează nimic), apoi îl ia în biblioteca lui:

| Fel | Unde ajunge |
|---|---|
| Mobilier | **Interior → Mobilierul meu…** |
| Șabloane de proiect | **Fișier → Nou din șablon…** |
| Profile | bibliotecile de profile de pe acest calculator |
| Hașuri | Hașurile mele, oferite de **Gestionare → Materiale** |
| Cartușe | cartușele de pe acest calculator |
| Liste de prețuri | **Execuție → Liste de prețuri…**, marcate orientative: prețurile sunt ale autorului, verifică-le cu ale tale |
| Tipuri | proiectul deschis când o instalezi, într-un pas de anulat (**Gestionare → Setările proiectului… → Pachete de tipuri…** le exportă pe ale tale) |
| Simboluri | **Gestionare → Setările proiectului… → Simboluri…**, în biblioteca acestui calculator; **Adaugă în acest proiect** din Instalate le aduce în proiectul deschis |
| Tipuri de linie, Standarde de desen, Forme de bare, Parametri comuni, Familii (piese) | păstrate pe acest calculator; **Adaugă în acest proiect** din Instalate (și **Bibliotecă → Din biblioteci** din browserul proiectului) le aduce în proiectul deschis prin importul propriei biblioteci: tipurile de linie în tipurile de linie ale proiectului, standardele în **Standarde de desen**, formele de bare în **Forme de bare…** (ediția are nevoie de modulul rebar), parametrii în **Parametri comuni**, familiile în familiile din Studio (modulul studio) |
| Pachete de reguli | păstrate pe acest calculator; **Adaugă în acest proiect** adaugă un pachet de reguli al proiectului. Marcate orientative: valorile sunt ale autorului, verifică-le cu norma în vigoare |
| Corespondențe de tabele și de straturi | ținute minte de Lapin, ca **Importă tabel…** să găsească potrivirea coloanelor după titlurile tabelului și **Convertește desenul în…** convertorul fiecărui strat; la dezinstalare alegerile tale de dinainte revin |

Dacă biblioteca ta are deja o listă de prețuri, o bibliotecă de profile sau un fișier de hașuri cu același nume, dar diferit, **Previzualizarea importului** îți oferă să le păstrezi pe amândouă (cu (2) după nume), să-l înlocuiești sau să sari peste; pentru un șablon de proiect cu același nume, Lapin întreabă înainte să-l înlocuiască. Nimic din ce aduce o extensie nu se rulează: extensiile sunt conținut.

Catalogul Lapin este și **semnat** de Lapin Extensions: catalogul și fiecare fișier al lui poartă o semnătură pe care Lapin o verifică înainte să citească lista sau să instaleze un fișier, așa că o copie schimbată pe drum este refuzată. O linie deasupra listei spune **Semnat de Lapin Extensions** când este.

**Instalate** arată ce are acest calculator. Fiecare rând deschide locul unde a ajuns (**Mobilierul meu…**, **Șabloane de proiect…**), oferă **Actualizează** când catalogul are o versiune mai nouă, și **Dezinstalează**.

![Instalate: pachetul de mobilier, cu butonul care deschide Mobilierul meu](shots/extensions-installed.webp)

![Tipurile de mobilier ale pachetului în Mobilierul meu](shots/extensions-my-furniture.webp)

**Dezinstalează** scoate din bibliotecile tale ce a adăugat extensia, și doar atât. Ce ai pus deja în proiecte rămâne în ele: un tip de mobilier inserat într-un proiect, un proiect pornit dintr-un șablon.

## Tipuri

O extensie de **tipuri** aduce tipuri de pereți, plăci, uși, ferestre, stâlpi, grinzi sau scări cu tot ce sunt făcute: straturile, materialele, profilele și parametrii lor. Instalată, tipurile ei intră în proiectul deschis acum, într-un pas de anulat: un material cu același nume deja în proiect e folosit, oricare altul e creat; un tip deja acolo exact la fel e refolosit, iar unul cu același nume dar diferit e adăugat lângă el cu (2) după nume. **Instalate → Adaugă-i tipurile în acest proiect** le aduce în alt proiect.

![Detaliile unei extensii de tipuri: licența ei marcată necomercială](shots/extensions-types.webp)

Tipurile tale intră într-un pachet din **Gestionare → Setările proiectului… → Pachete de tipuri…**: bifezi tipurile, dai pachetului un nume, iar **Exportă tipuri…** salvează un fișier `.lapintypes`. **Importă tipuri…** din același dialog citește unul, te lasă să-i alegi tipurile și le adaugă la fel. Un pachet duce orice fel de tip cu tot ce îl alcătuiește: straturi, materiale cu culorile și hașurile lor, profile și parametri (seturi de proprietăți IFC cu numele, felul, valorile și unitățile lor, cu valorile implicite pentru instanțe marcate). Înainte să le adauge, dialogul arată materialele și tipurile din pachet pe care proiectul le are deja cu același nume, definite altfel, cu ce diferă, și alegi pentru fiecare, ca la importul tipurilor de pereți: un material păstrat, actualizat pe loc din pachet sau păstrat alături ca *Nume (2)*; un tip păstrat alături (implicit), actualizat pe loc (elementele lui urmează) sau sărit. După import se arată ce s-a creat, refolosit, actualizat și sărit. O eroare la citirea unui pachet se arată întotdeauna.

![Gestionare → Setările proiectului… → Pachete de tipuri…: un tip de perete ales pentru export](shots/type-packs-export.webp)

### Tipuri din alt proiect

**Fișier → Importă → Importă tipuri dintr-un proiect…** ia tipuri direct din alt proiect Lapin, fără să mai exporți întâi un pachet. Alegi fișierul lui `.lapin`: dialogul arată toate tipurile pe care le are (pereți, planșee, acoperișuri, uși, ferestre, stâlpi, grinzi, scări și celelalte), cu felul lor, materialele de care au nevoie, câte elemente le folosesc acolo și ce sunt față de proiectul deschis acum (**Nou**, **La fel**, **Același nume**, **Același element, schimbat**). Bifezi tipurile de adus (**Toate** și **Niciunul** ajută) și apeși **Adaugă în proiect**: tipurile alese vin cu straturile, materialele, profilele și parametrii lor, într-un singur pas de anulat. Celălalt proiect este doar citit, niciodată schimbat sau salvat, chiar dacă a fost făcut de un Lapin mai vechi (e adus la zi în memorie, ca la deschidere).

Regulile sunt cele ale unui pachet de tipuri. Un material este al proiectului când acesta are unul cu același nume; un tip cu același nume care diferă este adăugat alături ca *Nume (2)*. Un tip își păstrează GlobalId-ul, așa că un tip pe care proiectul îl are deja cu același GlobalId (ambele proiecte pornite din același șablon, sau tipul adus mai devreme) este chiar acel tip: lăsat cum e când nu s-a schimbat nimic, înlocuit pe loc când s-a schimbat (elementele lui urmează), dacă nu alegi **Păstrează-le pe amândouă** sau **Sari peste**. Ce diferă se arată sub tipuri, cu aceleași alegeri ca mai sus. Într-o sesiune partajată doar gazda importă dintr-un proiect; un invitat poate aduce în schimb un `.lapintypes`.

![Fișier → Importă → Importă tipuri dintr-un proiect…: cele două tipuri de pereți ale biroului, unul cu același nume de ales](shots/project-types.webp)

## Scripturi

Catalogul are și **scripturi Python**. În aplicația desktop poți instala unul de acum; rulează când Lapin va avea consola Python, și doar când îl rulezi tu. Înainte să-l instalezi, detaliile lui spun ce cere (să citească sau să schimbe proiectul deschis, să ajungă la fișiere sau la internet). Un script poate face pe calculatorul tău ce poți face tu, așa că instalează scripturi de la autori în care ai încredere. În browser se instalează doar pachete de conținut.

![Detaliile unui script: ce cere și că nu se poate rula încă](shots/extensions-script.webp)

## Module de extensie

Un **modul de extensie** adaugă unelte în Lapin însuși (file în panglică, vederi, dialoguri, cu cod în motor în spatele lor) și rulează **doar în aplicația desktop**, cu acces complet la calculatorul tău: sursa lui este verificată, iar pachetul reconstruit și semnat de Lapin Extensions, și Lapin îi verifică fiecare fișier la fiecare pornire. La instalare apar licența și acordul de licență, de acceptat; instalarea, actualizarea, oprirea și dezinstalarea au efect când Lapin repornește (**Repornește acum**). Cum instalezi unul, ce arată **Instalate** și de ce Lapin poate refuza să încarce unul: [Module de extensie](extension-modules.md).

## Formate de fișier

Unele extensii citesc sau scriu **fișierele altor programe**: pluginuri de format. Detaliile lor arată fiecare **format de fișier** pe care îl tratează, cu extensiile fișierelor, dacă îl **importă** (îl deschide sau îl aduce în proiect), îl **exportă** sau îl leagă ca **xref** (o referință externă recitită când fișierul se schimbă), și **limitele cunoscute** (versiuni, obiecte lăsate deoparte), spuse de autor.

![Detaliile unui plugin de format: formatele lui, Import, Exportă, Xref și limitele cunoscute](shots/extensions-formats-details.webp)

Tab-ul **Formate** listează toate formatele pe care le tratează extensiile din catalog, câte un rând pe format, cu extensiile care îl tratează și ce face fiecare; un clic pe numele unei extensii îi deschide detaliile în **Răsfoiește**. Căutarea găsește un format după nume, după extensia fișierului (`skp`, `gsi`) sau după numele extensiei, iar căutarea din **Răsfoiește** găsește o extensie și după formatele pe care le tratează.

![Tab-ul Formate: fiecare format și extensiile care îl importă, îl exportă sau îl leagă](shots/extensions-formats.webp)

Formatele proprii ale Lapin nu apar acolo: IFC, DXF, PDF și exporturile 3D sunt în **Fișier → Importă** și **Fișier → Exportă**. Un plugin de format este cod (un script sau un modul de extensie), deci se instalează în aplicația desktop.

## Extensii plătite

Unele extensii sunt **vândute de autorii lor**, prin propriul magazin (azi Gumroad). Sunt marcate **Plătită** în listă, cu prețul lor; prețul e *orientativ*: contează cel al vânzătorului, din pagina de plată. Lapin Extensions nu ia comision și nu e parte la vânzare: vânzătorul încasează plata, emite factura și se ocupă de rambursări, după termenii pe care îi deschide **Termenii vânzătorului**.

![Detaliile unei extensii plătite: vândută de autorul ei, Cumpără, cheia de licență](shots/extensions-paid.webp)

1. Apasă **Cumpără**: pagina de plată a vânzătorului se deschide în browser. După plată primești o **cheie de licență** (pe e-mail sau pe pagina chitanței).
2. Înapoi în **Fișier → Extensii…**, lipește cheia în **Cheie de licență** și apasă **Instalează**. Lapin trimite cheia magazinului, care o verifică la magazinul vânzătorului și apoi îi dă lui Lapin fișierul; Lapin îi verifică mărimea, SHA-256-ul și semnătura ca la oricare altul.

Cheia e păstrată **pe acest calculator** (în setările Lapin), deci o scrii o singură dată: actualizările o folosesc. Lapin o verifică din nou când e oferită o actualizare sau o dată pe săptămână; fără internet nu e blocat nimic, iar ce e instalat merge mai departe.

Dacă vânzătorul rambursează cumpărarea sau dezactivează cheia, extensia **nu mai primește actualizări**, iar Instalate spune asta; ce e instalat **rămâne**. **Uită cheia de licență** din Instalate șterge cheia păstrată pentru o extensie (următoarea actualizare o cere din nou). O extensie plătită se instalează și în browser, din magazin, cu aceeași cheie.

## Instalare din fișier

**Instalează din fișier…** din josul ferestrei (sau **Fișier → Instalează o extensie din fișier…**) primește de pe acest calculator un pachet `.lapinext` sau `.zip`, iar **Dintr-un dosar…** un dosar; tragerea unui `.lapinext` sau `.zip` peste fereastră face același lucru. Lapin îl **citește** mai întâi și arată ce conține (unelte Python, o parte de interfață, o parte de motor), ce cere să facă, SHA-256 și orice motiv pentru care nu poate fi instalat; nu se instalează nimic până nu bifezi că ai citit și ai încredere în sursa lui.

Un pachet instalat așa e marcat **Neverificat**: Lapin Extensions nu l-a verificat și nu l-a semnat, iar autorul este doar ce spune pachetul. Uneltele lui Python intră imediat în **Uneltele mele**; părțile de interfață și de motor se încarcă la repornirea Lapin. În **Instalate**, **Actualizează din fișier…** îl înlocuiește cu un pachet mai nou cu același id, iar iconița de dosar arată unde e păstrat. Uneltele lui Python sunt citite din acea copie instalată numai cât timp este pachetul pe care l-ai acceptat: dacă un fișier din el e schimbat după aceea, Lapin le refuză și spune de ce. Instalarea din fișier merge doar în aplicația desktop, iar ediția Lapin a unei firme o poate lăsa deoparte cu totul (atunci butoanele nu apar).

## Alt catalog

**Catalog…**, jos în dialog, setează adresa catalogului: o adresă https sau calea unui `index.json` de pe acest calculator ori dintr-un folder partajat (catalogul propriu al unui birou). Lasă-l gol pentru catalogul Lapin. Săgeata de lângă el citește catalogul din nou. Un catalog propriu nu trebuie să fie semnat: Lapin spune atunci deasupra listei că **nu e semnat de Lapin Extensions**, așa că instalează din el doar dacă ai încredere în cine îl ține. Un catalog a cărui semnătură nu se potrivește nu este citit niciodată.

## Publică-ți propriile extensii

Catalogul are propriul site, **[store.lapinbim.com](https://store.lapinbim.com)**: o pagină pentru fiecare extensie, cu imaginile, versiunile, licența și descărcările ei, și o pagină pentru fiecare autor.

Oricine poate publica o extensie. O exporți din Lapin (Mobilierul meu → Exportă, Salvează ca șablon…, o bibliotecă de profile, un cartuș), apoi:

- **Pe magazin**: intră pe store.lapinbim.com cu contul tău de pe [forum](https://forum.lapinbim.com), deschide **Your extensions** (extensiile tale), completează formularul și încarcă fișierul și câteva capturi de ecran. Magazinul verifică fișierul așa cum o va face Lapin și îl trimite la verificare; pagina ta arată verificarea și, după publicare, de câte ori a fost descărcat. O versiune nouă merge la fel.
- **Pe GitHub**: atașează fișierul la un release al unui depozit al tău și adaugă manifestul lui printr-un pull request pe [Ciuntuc-BIM-Studio/lapin-extensions](https://github.com/Ciuntuc-BIM-Studio/lapin-extensions). README-ul lui spune cum, și ce verifică testele automate.

**Ca să vinzi o extensie**, fă produsul cu chei de licență în magazinul tău de la Gumroad, apoi completează **Sold through your own shop** în formularul magazinului (furnizorul, id-ul produsului, pagina de plată, termenii tăi de vânzare și rambursare și un preț de arătat). Tu ești vânzătorul: magazinul o listează, îi păstrează fișierul privat și îl dă doar unei chei bune; nu ia comision ([termenii autorilor](https://store.lapinbim.com/legal/author-terms.html), secțiunea 5).

Un pachet de tipuri vine din **Gestionare → Setările proiectului… → Pachete de tipuri… → Exportă tipuri…** (sau **Salvează în bibliotecă** la configuratorul unui tip); un fișier de simboluri, tipuri de linie, standarde, reguli, forme de bare sau parametri din **Exportă** al dialogului lui (**Gestionare → Setările proiectului… → Simboluri…**, **Standarde de desen**, **Reguli…**, **Forme de bare…**, **Parametri comuni**; tipurile de linie ca `.lin`); o listă de prețuri din **Liste de prețuri…**, cu butonul de export al unei liste de pe acest calculator (un fișier `.lapinprices`, cu prețurile marcate orientative).
