---
title: Grădina și ferma mică (experimental)
order: 52.2
summary: Experimental. Straturi de grădină, rânduri de culturi și parcele semănate cu culturi obișnuite în România, solarii și sere simple deasupra lor, numărate și desenate în plan și în 3D. Valori orientative, gratuit și necomercial.
---

> **Experimental.** O primă etapă dintr-un plan mai mare (calendarul, soarele și solul, vecinii, apa, producția): valorile și comportamentul se vor schimba. Fiecare valoare a culturilor și a serelor este **orientativă**: verific-o pentru locul, soiul și furnizorul tău și schimb-o. O seră de aici **nu este un calcul de structură**: verifică structura, ancorarea și învelitoarea pentru vântul și zăpada din locul tău. Oferit gratuit și fără scop comercial.

Grupul **Grădină** din fila **Teren** desenează o grădină sau o fermă mică pe teren: straturi, rânduri și parcele semănate cu culturi, și solarii și sere deasupra lor. Lapin numără plantele, suprafețele și prima recoltă, și arcele, folia, plăcile și țărușii serelor, la fiecare cerere, din ce e desenat.

![O grădină: straturi pe zone, un rând de roșii, o parcelă de porumb și un solar umplut cu straturi](shots/garden-plan.webp)

## Straturi, rânduri și parcele

- **Strat de grădină** (GD): conturul lui, semănat în rânduri de-a curmezișul cu cultura aleasă.
- **Rând de cultură** (GW): un traseu, o cultură de-a lungul lui, unul sau mai multe rânduri alăturate.
- **Parcelă** (GF): un contur semănat cu o cultură de câmp (porumb, cartofi, grâu).

Cât timp un instrument e activ, Properties arată cultura pe care o seamănă. Un strat se seamănă în rânduri de-a lungul laturii celei mai lungi, sau pe direcția pe care o dai (**Direcția rândurilor**), la o jumătate de distanță de margini, cu atâtea plante câte încap la distanța culturii pe rând și între rânduri.

Un strat se poate împărți în **zone** alăturate: fiecare zonă o cultură, partea ei din lățimea stratului și distanțele ei proprii sau ale culturii. **Ridicat cu** înalță un strat înălțat, cu pământul desenat sub plante. **Data plantării** dă prima recoltă (data plus zilele culturii). **Sămânța** este varianta de așezare a stratului: aceeași sămânță crește stratul mereu la fel, alta mută puțin plantele, niciodată numărul lor.

![Zonele unui strat, plantele lui și prima recoltă](shots/garden-bed-properties.webp)

Plantele stau pe teren (vezi [Amplasamentul și datele lui](site.md)), altfel pe nivel. Trage mânerele de pe conturul unui strat ca să-l schimbi; fiecare schimbare este un singur pas de anulare.

## Ce se numără

Nimic nu se ține în proiect: plantele și suprafața fiecărei culturi, rândurile și lungimea lor și prima recoltă se calculează de fiecare dată când sunt cerute. Apar în Properties, în cantități (`Lapin_GardenQuantities`) și în tabelul **Calendarul grădinii** (Construcție → Extrase…): un rând pe strat și cultură, cu totalurile.

## Biblioteca de culturi

**Bibliotecă de culturi** cuprinde vreo șaptezeci și patru de culturi obișnuite în România: legume (porumb, cartofi, roșii, ardei, castraveți, fasole, ceapă, usturoi, varză, morcovi, pătrunjel, mărar, salată, dovlecei, dovleci, floarea-soarelui…), culturi de câmp, ierburi aromatice, flori (crăițe, gălbenele, cârciumărese, petunii, trandafiri, lalele, lavandă…) și căpșuni, fiecare cu numele în engleză, română și latină, familia, înălțimea, lățimea, distanțele, zilele până la recoltă, soarele, înghețul și pH-ul solului.

![Biblioteca de culturi](shots/garden-crop-library.webp)

Valorile sunt tabelul propriu, orientativ, al lui Lapin, rotunjite din practica horticolă generală. Schimbă o cultură și apasă **Salvează în acest proiect**: proiectul își păstrează copia lui, pe care o folosesc apoi straturile; **Înapoi la valorile Lapin** le aduce înapoi pe ale lui Lapin. Adaugă culturi proprii și folosește **Exportă…** sau **Importă…** ca să duci culturile proiectului într-un fișier, în alt proiect.

## Solarii și sere

**Seră** (GH) desenează un solar sau o seră de tipul ales: două puncte pe o latură lungă, apoi al treilea pe partea pe care stă (lățimea). La sera lipită de perete, latura desenată este spatele. Cât timp instrumentul e activ, Properties arată tipul pe care îl desenează și previzualizarea lui făcută de motor.

Patru feluri: solar cu arc rotund (semicerc, sau semi-elipsă când înălțimea arcului nu e jumătate din lățime), solar cu arc gotic (ascuțit), seră în două ape și seră lipită de perete. **Tipuri de sere și solarii** deschide configuratorul: cele șase tipuri ale lui Lapin (un solar de 6 × 20 m cu arce la 1,5 m, unul eliptic de 4 × 10 m, unul gotic de 8 × 30 m, o seră din policarbonat de 3 × 4 m, una din sticlă și lemn de 3,2 × 6 m, o seră lipită de 2 × 4 m) și tipurile proiectului, cu previzualizarea motorului în plan, secțiune și 3D.

![Configuratorul de sere și solarii](shots/garden-greenhouse-types.webp)

Un tip dă lățimea, lungimea și înălțimea, picioarele sau pereții laterali, distanța dintre arce sau cadre, profilele (țeavă rotundă sau rectangulară, lemn), panele și traveile contravântuite, învelitoarea (folie de polietilenă într-un strat sau două, plăci de policarbonat sau geamuri), ușile din fiecare capăt, laturile rulante și ferestrele de aerisire, și ancorarea (țăruși, o talpă pe țăruși, o fundație continuă de beton). Sera desenată își păstrează lungimea și lățimea ei; mânerele îi mută capetele și laturile, iar **Rotește** sau **Rotire** o întorc.

Un strat al cărui mijloc este sub o seră este **protejat**. **Umple cu straturi** așază straturi de-a lungul serei cu poteci între ele, într-un singur pas.

![Cantitățile unui solar](shots/garden-greenhouse-properties.webp)

Ce măsoară o seră, orientativ: arcele sau cadrele, elementele pe rol și profil cu lungimea și masa lor, folia (lățimea ei peste arc cu îngroparea, rola de comandat, suprafața cu petrecerile și capetele) sau plăcile în care se taie fiecare față și foile din care vin, ușile, ferestrele și țărușii, suprafața acoperită, volumul de aer și straturile de sub ea. În Properties, în `Lapin_GreenhouseQuantities` și în tabelele **Tabelul serelor** și **Elementele serei**.

## În 3D

Plantele se desenează una câte una, altfel ca fâșii pe rânduri, altfel ca un bloc pe zonă la o parcelă mare. În vederea realistă, rândurile de legume, porumbul și florile cresc ca plante detaliate. O seră își arată cadrele, ușile și ferestrele, iar învelitoarea se vede prin ea.

![Grădina în 3D](shots/garden-3d.webp)

## În IFC

Un strat este un `IfcGeographicElement` (VEGETATION), ca plantările. O seră este un `IfcElementAssembly` (Polytunnel, Gothic polytunnel, Gable greenhouse, Lean-to greenhouse) din elementele ei, învelitori sau plăci, uși, ferestre (aerisiri), ancore și fundație; fiecare parte își păstrează GlobalId-ul când valorile serei se schimbă.

## Extensia Grădină

Grădina a fost oferită întâi ca extensia *Garden and small farm (experimental)*. Acum Lapin o are inclusă: proiectele făcute cu extensia se deschid neschimbate, iar extensia, dacă e instalată, rămâne oprită la pornire (**Extensii** spune de ce). Dezinstaleaz-o de acolo.
