---
title: Lucrul împreună
order: 125
summary: Partajezi proiectul deschis și lucrați în el în timp real, din Lapin sau din browser.
---

<!-- video sharing -->

Mai mulți oameni pot lucra în același proiect în același timp, cum intră jucătorii pe serverul unui joc. Unul dintre voi partajează proiectul din Lapin, de pe calculatorul lui: el e **gazda**. Ceilalți intră ca **oaspeți**, din Lapin de pe calculatorul lor sau din browser, cu link-ul trimis de gazdă.

Proiectul rămâne pe calculatorul gazdei, iar Lapin-ul gazdei hotărăște fiecare modificare. Oaspeții văd modelul cum se schimbă, desenează cu aceleași unelte și văd unde sunt ceilalți.

## Partajezi proiectul

**Fișier → Colaborare → Partajează sesiunea…**, îți dai numele, alegi cum intră oaspeții, apoi apeși **Partajează**:

- **editorii** modelează ca tine;
- **vizitatorii** se uită și se plimbă prin model, fără să schimbe nimic.

Lapin îți arată un **link** și un **cod**. Trimiți link-ul celor care intră din browser și codul celor care intră din Lapin. Oricine le are poate intra până apeși **Oprește partajarea**. De fiecare dată când partajezi, link-ul și codul sunt noi.

![Partajarea: link-ul, codul și cine e în sesiune](shots/share-dialog.webp)

În același dialog poți face un oaspete editor sau vizitator, sau îl poți **ruga să iasă**. Închizi dialogul și sesiunea continuă. Iconița cu oameni de lângă participanți, în bara de sus, îl deschide din nou.

Cât proiectul e partajat și are fișier, Lapin îl salvează la fiecare 5 minute. Doar gazda salvează; oaspeții pot exporta pentru ei fișiere IFC și 3D.

## Intri într-o sesiune

- **Din browser**: deschizi link-ul, îți dai numele și apeși **Intră**. Nu instalezi nimic.
- **Din Lapin**: pe ecranul de start sau în **Fișier → Colaborare** alegi **Intră într-o sesiune…**, lipești link-ul sau codul și îți dai numele.

![Intrarea din Lapin](shots/join-dialog.webp)

O bară jos îți spune în sesiunea cui ești. **Ieși** te duce înapoi în Lapin-ul tău. Dacă gazda oprește partajarea sau închide Lapin, Lapin îți spune, iar **Înapoi în Lapin** te duce înapoi.

## Într-o rețea locală

Oamenii din același birou sau din aceeași rețea de acasă pot lucra împreună fără internet: Lapin-ul gazdei îi primește chiar el pe oaspeți.

**Fișier → Colaborare → Partajează sesiunea…**, alegi **În această rețea locală**, îți dai numele și apeși **Partajează**. Portul e 47830, dacă nu-l schimbi; când îl ține alt program, Lapin îl ia pe următorul liber.

![Partajarea în această rețea locală](shots/share-lan-choice.webp)

Lapin îți arată **adresa** și **portul** acestui calculator (de exemplu `192.168.0.31:47830`), **codul** și o **invitație** care le cuprinde pe amândouă. Dacă acest calculator e în mai multe rețele (Wi-Fi și cablu), alegi adresa celei în care sunt ceilalți.

![Adresa, portul și codul](shots/share-lan-dialog.webp)

Ceilalți deschid Lapin pe un calculator din aceeași rețea: **Fișier → Colaborare → Intră într-o sesiune…** (sau Intră într-o sesiune… pe ecranul de start), scriu codul la **Link sau cod** și adresa la **Adresa gazdei**, sau lipesc doar invitația, își dau numele și apasă **Intră**.

![Intrarea cu adresa gazdei și codul](shots/join-lan-dialog.webp)

- Restul e ca prin releu: editori și vizitatori, fiecare își anulează doar modificările lui, un oaspete nu ajunge la fișierele gazdei, iar cadrele sunt **criptate cap la cap** cu cheia invitației. De aceea trec prin rețeaua locală așa cum sunt: cine ascultă în rețea nu citește nimic.
- Lapin deschide portul doar cât partajezi și îl închide când apeși **Oprește partajarea**.
- **macOS** întreabă prima dată dacă Lapin (motorul lui, *Lapin.Host*) poate primi conexiuni: apeși **Permite**. Poate întreba și dacă Lapin poate găsi dispozitive în rețeaua locală: permiți și asta (și pe calculatoarele oaspeților). Te-ai răzgândit: System Settings → Network → Firewall → Options și System Settings → Privacy & Security → Local Network.
- **Windows** întreabă la fel prin Windows Defender Firewall: bifezi **Rețele private** și apeși **Permite accesul**. Dacă nu poate intra nimeni, verifici că rețeaua e setată ca privată, nu publică.
- Oaspeții intră din aplicația Lapin pentru desktop. Un browser de pe site-ul Lapin nu poate ajunge la o adresă dintr-o rețea locală (o pagină securizată nu poate deschide o legătură simplă), așa că un oaspete din browser are nevoie de un releu.

## Între birouri

Prin internet, gazda și oaspeții se întâlnesc la un releu.

- **Releul Lapin** e cel implicit: nu setezi nimic.
- **Releul tău**: o firmă poate rula programul releu al lui Lapin (*Lapin.Relay*, în sursele Lapin) pe un server al ei la care ajung ambele birouri, în spatele HTTPS, și îi pune adresa în **Fișier → Preferințe… → Partajare → Releul tău** (de exemplu `wss://relay.firma.ro/relay`). Orice Partajează sesiunea… prin releu trece atunci prin el; oaspeții nu setează nimic, invitația îl numește. Lași câmpul gol ca să revii la releul Lapin. (Variabila de mediu `LAPIN_RELAY`, dacă e setată, se folosește doar când câmpul e gol.)
- Când releul nu poate fi atins, Partajează sesiunea… îți spune și îți oferă **În această rețea locală** și **Releul tău…**.

![Preferințe → Biblioteci și partajare](shots/prefs-sharing.webp)

Un fișier de proiect dintr-un folder comun (un NAS, un disc din rețea) deschis de doi oameni deodată **nu** înseamnă lucru împreună: fiecare Lapin își ține copia lui în memorie, iar ultimul care salvează scrie peste munca celuilalt. Partajezi sesiunea în schimb: unul deschide fișierul și îl partajează, ceilalți intră.

## Cine unde e

Participanții sunt în bara de sus, fiecare cu culoarea lui. Dai clic pe unul ca să mergi în vederea la care se uită.

![Participanții](shots/participants.webp)

În plan vezi cursoarele celorlalți, cu numele lor, și ce au selectat, conturat în culoarea lor.

![Cursorul și selecția unui oaspete în planul gazdei](shots/sharing-plan.webp)

## Anularea e a ta

<kbd>Ctrl Z</kbd> anulează ultima ta modificare, nu pe a altcuiva. Dacă cineva a modificat-o după tine, Lapin o lasă cum e și îți spune cine. Atunci anularea ta nu merge mai înapoi de modificarea aceea.

## Sigur prin construcție

- Tot ce trece între gazdă și oaspeți trece prin releu (al lui Lapin, al tău sau, într-o rețea locală, chiar al gazdei), **criptat cap la cap** cu cheia invitației. Releul doar transmite și nu poate citi nimic.
- Un oaspete nu poate deschide, salva sau citi fișiere de pe calculatorul gazdei și nici nu poate deschide acolo alt proiect.
- Lapin nu deschide nimic spre rețea până nu partajezi și se oprește când oprești.
