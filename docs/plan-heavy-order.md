# Sarcinile grele: ordinea în care au sens (16.12.2026)

Sursa: triajul din 16.12.2026 al ideilor, rapoartelor din aplicație, issue-urilor GitHub și topicurilor de forum (lista celor neimplementate, de la ușor la greu). Ordinea de mai jos e judecata lui Claude, din dependențele dintre piese și din planurile existente; nu e o decizie a lui Ionuț în afara punctului „se implementează grupele 1 și 2”.

**Hotărât (16.12.2026):** se implementează acum grupa 1 și grupa 2. Grupa 3 și restul așteaptă.

## Grupa 1: piese închise, fără fundație nouă

1. **Pereți dubli cu montanți** (forum 519, M–L). Modulul de lemn (`WoodModule`), cantități, IFC. Nu atinge restul aplicației.
2. **Unealta Wipeout** (raport #310, M). Masca și fill-ul cu opacitate există (docs/user/drafting.md); lipsește unealta dedicată (fond, contur).

## Grupa 2: o fundație și ce se sprijină pe ea

3. **Group Manager și DXF legat selectabil** (rapoarte #269, #274, M–L). Refolosește Groups (docs/groups.md); dă vizibilitate underlay-urilor.
4. **Trace & Reference** (forum 270/436, XL; docs/plan-trace-reference.md). Underlay-ul cu culoare și opacitate e făcut; restul (categoria References, comutatorul Trace, referință în orice vedere) se sprijină pe punctul 3.
5. **Manipulator universal și gizmo pentru obiecte Studio** (raport #322, forum 541/506, L; docs/plan-3d-modelling.md). Înaintea celorlalte lucruri 3D, pentru că le folosesc toate.
6. **Editorul unic de profile** (forum 529, XL; docs/plan-profile-manager.md). Acoperă și balustrade, plinte, bile, profile de sertar, care azi n-au profile proprii.
7. **Billboard-uri cu bibliotecă de componente** (raport #312, L). Intră în regulile de instanțiere și de vedere 3D din CLAUDE.md; după ce gizmo-ul (5) stabilizează interacțiunea 3D.

## Grupa 3: ating nucleul sau mai multe unelte odată (nu acum)

8. **Strat mai lat decât peretele** (forum 508; designul în docs/plan-layer-extents.md). Cere întâi schimbarea nucleului îmbinărilor, cu teste, și o alegere pentru IFC: set de proprietăți de intenție sau `IfcBuildingElementPart`.
9. **Mapping Manager** (raport #318, L). Se leagă de numele din docs/plan-bim-bridge.md; ideea cere întâi o specificație.
10. **SpaceMouse** (forum 520). Pasul 1 (comenzi de vedere pe F13–F24) e mic și poate fi făcut oricând; pașii 2–3 (HID 6DOF) cer partea nativă a aplicației desktop.
11. **Un singur sistem de input pentru toate uneltele** (forum 498, XL). Atinge fiecare unealtă: la final; specificația merită scrisă devreme.
12. **BIM tradițional și modelare liberă într-unul** (raport #324, XL; docs/plan-studio-freeform.md, doar idei). Depinde de gizmo (5) și de editorul de profile (6).

## Lanțurile de cote (forum 415)

D1–D4 din docs/plan-dimension-chains.md sunt pe `main` din 15.12.2026; ce rămâne din lista A–F trebuie recitit față de plan înainte de a fi pus în coadă.

## Rămase din setul mediu, cer engine

- Modul „Greyed” pentru straturi (#326).
- Conducte la lățime reală în plan (#283).
- Alegerea unui corp în 2D în editorul de parts (#327).
- Opțiunea Z la renumerotarea axelor, mânerul de decalare a etichetei, pozițiile de etichetă pe etaj (forum 540).
- Profile editabile pentru deschideri (forum 528, punctul 3).
- Snap override în 3D (forum 154).
