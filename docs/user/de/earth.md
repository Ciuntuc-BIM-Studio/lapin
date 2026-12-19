---
title: Lehmwände (experimentell)
order: 52.5
summary: Experimentell. Wände aus Stampflehm, Lehmziegeln (Adobe), Wellenlehm (Cob) und gepressten Lehmsteinen: ihr Material, ihre konstruktiven Regeln (Dicke, Schlankheit, Öffnungen, Wanddichte, Sockel, Ringanker) und ihre Nachweise auf Basis der Tragwerksberechnung, nach öffentlichen Verfahren mit Ihren eigenen Werten.
---

> **Experimentell.** Richtwerte und öffentliche Verfahren; kein Ersatz für eine Bemessung durch einen qualifizierten Tragwerksplaner; Ciuntuc BIM Studio übernimmt keine Haftung für die Ergebnisse.

**Lehmwände…** in der Gruppe **Lehm (experimentell)** der Registerkarte **Tragwerk** öffnet die Lehmwände des Projekts: jede mit ihren konstruktiven Regeln, gemessen am Modell, und ihren Bemessungsnachweisen, gerechnet auf Basis der [Tragwerksberechnung](analysis.md).

![Der Dialog Lehmwände](shots/earth-walls.webp)

Lapin liefert **keine Normwerte** und weder den Text noch eine Tabelle irgendeiner Norm mit. Die Nachweise sind öffentliche Ingenieurverfahren für unbewehrtes Mauerwerk, übertragen auf Lehm; jeder Beiwert und jeder Grenzwert stammt von Ihnen, eingegeben aus der Norm oder Richtlinie, nach der Sie bemessen. Wo Lapin einen Vorgabewert hat, ist es ein eigener runder Richtwert, und dies wird ausdrücklich vermerkt.

## Das Lehmmaterial

Ein Material gilt als Lehm, wenn sein Name oder seine Kategorie dies besagt (rammed earth, pisé, Stampflehm, pământ bătut, tapial, taipa, adobe, mud brick, Lehmstein, chirpici, vălătuci, cob, bauge, CSEB, CEB, BTC, light earth, Leichtlehm, wattle and daub, earth plaster), oder wenn es Lapins eigenen Eigenschaftssatz **Lapin_Earth** trägt. Ein importiertes IFC-Material mit einem solchen Namen wird nur für die Nachweise als Lehm gelesen; den importierten Wänden wird nichts hinzugefügt. Solange Sie einem Lehmmaterial keine eigene Farbe geben, wird es in einem warmen Ocker (#b3875c, der Farbe einer Stampflehmwand) mit rauer, matter Optik in 3D und in Renderings dargestellt; die im Material eingestellte Farbe hat immer Vorrang.

Die Registerkarte **Materialien** des Dialogs listet die Lehmmaterialien und ihre Werte auf, jeweils mit der Angabe, woher sie gelesen wurden:

![Die Werte eines Lehmmaterials](shots/earth-material.webp)

- **Technik**: Stampflehm, Adobe (Lehmziegel), Wellenlehm (Cob), gepresste Lehmsteine (CSEB), Leichtlehm, Lehmfachwerk / Flechtwerk mit Lehmbewurf, Lehmputz. Die letzten drei sind nicht tragend.
- **fc**: die Druckfestigkeit (MPa), charakteristisch oder geprüft; **ft**: die Biegezugfestigkeit (0 oder leer: kein Zug); **c** und **μ**: die Kohäsion und die Reibung in den Lagerfugen oder Schüttlagen; **E** (MPa); die **Rohdichte** (kg/m³).
- **Stabilisator** (keiner, Zement, Kalk, sonstiger), **Geprüft** sowie die Festigkeits- und Anwendungsklassen nach Ihrer Benennung.
- **Richtwerte** füllt fc und die Rohdichte der Technik aus veröffentlichter Forschung: Stampflehm fc 0,9 MPa (Bui & Morel 2014: 0,9–1,35 MPa), Rohdichte 1900 kg/m³ (Gerard et al. 2015: 1732–2020 kg/m³); Adobe 0,77 MPa (Varum et al.: Prüfkörper 0,77–1,57 MPa); Cob 1,45 MPa und 1676 kg/m³ (Dissertationen Plymouth, ungeprüft); CSEB 1,5 MPa (Auroville Earth Institute, nass, ungeprüft). Ihre eigenen Werte haben immer Vorrang.

Ohne eigenen E-Modul ist das E des Materials **K_E · fc**, mit K_E standardmäßig 150 (das Verhältnis E/fc von Stampflehm nach Bui & Morel 2014, Richtwert; **Lehmwerte → K_E**). ν beträgt 0,22 (Bui & Morel 2014). Jede Änderung ist ein einzelner Rückgängig-Schritt (`earth.setMaterial`).

## In der Berechnung

Lehmwände werden wie Mauerwerkswände als Schalen berechnet: linear-elastisch, isotrop, mit dem E des Materials. Lehm nimmt keinen Zug auf; die elastischen Schalen bilden das nicht ab, und die nachfolgenden Nachweise übernehmen das. Das niedrige E von Lehm macht die Wände weich, sodass steifere Platten auf ihnen mehr Last anziehen: Die Hinweise des Rechenlaufs verweisen darauf. Eine Wand, die nichts über ihre Tragwirkung aussagt, wird als tragend angenommen, wenn sie aus Lehm besteht, wie bei Mauerwerk.

Die **Nachweise** der Berechnung führen die Lehmwände in der Wandtabelle auf, und **Modell nach Ausnutzung einfärben** färbt sie ein, mit dem Hinweis unter der Legende:

![Nach Ausnutzung eingefärbte Lehmwände](shots/earth-utilisation.webp)

## Die Nachweise und woher jeder stammt

Jeder Nachweis liest die Schnittgrößen jeder Wand an ihrem Fuß, in halber Höhe und am Kopf in jeder Kombination (den Grenzzuständen der Tragfähigkeit; den charakteristischen im Format zulässiger Spannungen) und behält den ungünstigsten Wert.

- **Bemessungswert der Festigkeit** f_d nach dem von Ihnen gewählten **Sicherheitsformat**: **Teilsicherheitsbeiwerte** f / γM (γM standardmäßig 2,0: Lapins runder Richtwert, kein Normwert), **Tragfähigkeitsabminderung** φ · f (φ für Druck, Schub und Biegung: Ihre Werte, keine Vorgabe), **Zulässige Spannungen** f / FS (FS Ihr Wert, keine Vorgabe; liest die charakteristischen Kombinationen). Ohne seinen Beiwert prüft ein Format nichts und meldet dies.
- **Druck am Kopf und am Fuß**: Ein Querschnitt ohne Zugfestigkeit trägt N bei einer Ausmitte e nur über die Breite t − 2e, daher N_Rd = Φ · f_d · l · t mit Φ = 1 − 2e/t, e = m/n + ea (ea standardmäßig t/30). Dies ist der klassische Spannungsblock eines zugfreien Werkstoffs (Heymans Analyse des Mauerwerks).
- **Druck mit Schlankheit in halber Höhe**, nach dem von Ihnen gewählten **Φ-Verfahren**: **Elastisches Knicken (wie Mauerwerk)**, die Abminderung, die Lapins Mauerwerksnachweise verwenden, analog auf Lehm angewandt; **Vereinfacht**: Φ = a − b (h_ef/t)², mit Ihren Werten a und b; **Ihre k-Tabelle**: Φ = k(h_ef/t, e/t), Ihre Tabelle, interpoliert. h_ef = ρ h, ρ standardmäßig 1 (die lichte Höhe).
- **Gleiten** in der Wandebene: Coulombsches Reibungsgesetz in einer Lagerfuge oder Schüttlage, τ = c + μσ über die überdrückte Länge (die volle Länge, solange e ≤ l/6, sonst 3(l/2 − e)); V_Rd = Faktor · τ · t · l_c. **Horizontalsperre am Fuß** setzt dort μ = 0 an; **Schubbegrenzung** begrenzt τ.
- **Biegung in der Wandebene** mit N: die Druckzone als rechteckiger Block von α f_d (α standardmäßig 0,85, Lapins Wert), x = N/(α f_d t), M_Rd = N (l − x)/2.
- **Biegung aus der Wandebene**, je Meter: derselbe Block über die Wanddicke, m_Rd = n (t − x)/2. **Geprüftes ft berücksichtigen** addiert Naviers elastisches m_Rd = f_t,d t²/6 + n t/6, und der größere Wert wird angesetzt.
- **Teilflächenpressung unter einem Stab**, der auf der Wand aufliegt (ein Balken, ein Sturz, ein Deckenbalken): σ = F/(b a) ≤ f_d, mit der gesamten Endkraft, b der Breite des Stabs und a der Auflagerlänge (standardmäßig die Wanddicke).

## Die konstruktiven Regeln

Bei jeder Abfrage am Modell gemessen, jeweils gegen den Grenzwert, den Sie unter **Lehmwerte → Grenzwerte der konstruktiven Regeln** angeben (keiner ist mitgeliefert: bleibt er leer, wird eine Regel gemessen und erhält keine Bewertung):

![Die Lehmwerte](shots/earth-values.webp)

- **Dicke**: die des tragenden Kerns.
- **Schlankheit h/t**: h ist die Wandhöhe abzüglich ihrer Ringankerzone.
- **Ungehaltene Länge L/t**: der längste Abschnitt zwischen Wänden, die sie aussteifen (unter 60° oder mehr anschließen und mindestens die **Länge der aussteifenden Wand** erreichen); die Regel nennt sie namentlich.
- **Geschosse** mit Lehmwänden und die **Wandhöhe**.
- **Öffnungen**: die breiteste, ihre Summe bezogen auf die Wandlänge, der kleinste Abstand zu einer Ecke, der schmalste Pfeiler zwischen zwei Öffnungen.
- **Wanddichte je Richtung**: die Grundrissfläche der Lehmwände (L · t) entlang X und entlang Y (±30°) bezogen auf die Geschossflächen.
- **Ringanker**: eine Ringankerzone am oberen Rand des Wandtyps oder ein Balken entlang ihres oberen Rands; **Ein Ringanker ist erforderlich** macht daraus eine Regel.
- **Sockelhöhe**: die unteren Schichten des Typs aus einem Material, das kein Lehm ist (eine Betonsockelzone).

Eine Lehmwand auf einem Betonsockel unter einem Ringanker ist ein gewöhnlicher geschichteter Wandtyp: **Richtwert-Wandtypen hinzufügen** fügt vier Richtwert-Typen hinzu: Stampflehm 450 auf Betonsockel, Adobe 400 + Lehmputz 2 × 20, Cob 500, CSEB 300 + Kalkputz.

## Eigenschaften der Wand und Bauteilliste

Eine ausgewählte Lehmwand zeigt **Lehmnachweise (experimentell)** in ihren Eigenschaften: ihre Regeln, ihre Nachweise und den Hinweis. Eine Bauteilliste der Art **Lehmwände (experimentell)** bringt die Tabelle auf einen Plan und in das PDF, mit dem Hinweis in ihrer letzten Zeile.

All dies wird bei jeder Abfrage aus dem Modell abgeleitet, niemals gespeichert. Jede Änderung der Lehmwerte ist ein einzelner Rückgängig-Schritt (`earth.setProject`); ein Gast einer geteilten Sitzung mit Bearbeitungsrecht darf sie ebenfalls ändern.
