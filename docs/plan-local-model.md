# Un model local, ajustat pentru Lapin (propus, 16.12.2026)

Cerut de utilizator (16.12.2026): „am putea antrena un model mic AI pe acest Mac dedicat strict Lapin?”, cu **Mistral ca preferință** (un model european). Nimic din acest plan nu e construit. Completează `docs/plan-mcp-small-models.md` (decizia 2743: puntea MCP pentru modele mici, cu harnașamentul de evaluare din `scripts/mcp-eval/` deja făcut, §6–7a) și `docs/plan-assistant.md` (asistentul din aplicație, prin Ollama, doar local).

## 1. Scopul

Un model mic, local, care alege comenzile potrivite din catalogul Lapin (1.155 de comenzi, 475 de interogări), scrie scripturi `lapinbim` și răspunde din ghid, la cereri în engleză și în română. Cele două utilizări sunt (a) asistentul din aplicație și agenții prin MCP, pentru utilizatori, și (b) un ajutor local de scris scripturi, pentru dezvoltator. Fiecare cere date și evaluare diferite; planul le ține separate (§5).

## 2. Mașina și ce se poate face pe ea

Mac M1 Max, 64 GB memorie unificată, 32 de nuclee GPU, ~99 GB liberi (16.12.2026). Cu MLX (`mlx-lm`) se poate face **ajustare fină LoRA/QLoRA** a unui model deschis de ordinul a 7–24 de miliarde de parametri. Antrenarea de la zero nu are sens. Duratele și viteza de inferență **nu sunt măsurate**; se măsoară în S2 și S4.

## 3. Alegerea modelului: Mistral preferat

Preferința e un model **Mistral** (european, licențe în mare parte permisive la modelele mici). Candidați, în ordinea încercării; fiecare licență se citește pe cardul oficial de pe Hugging Face înainte de orice utilizare (căutarea din 16.12.2026 s-a bazat pe bloguri de comparație):

1. **Devstral Small 2** (Mistral, 24 de miliarde, dens): făcut pentru agenți de cod; Apache 2.0 (confirmat de o singură sursă secundară, de verificat). Baza preferată pentru ajustare: dens, deci LoRA e cel mai simplu pe MLX.
2. **Alt model mic Mistral** (un Mistral Small sau un Ministral, după ce se află ce există și sub ce licență în momentul alegerii): de măsurat la apelarea de unelte.
3. **Referință non-europeană:** Qwen3-Coder-30B-A3B-Instruct (Apache-2.0 pe cardul oficial; 30,5 miliarde de parametri, 3,3 miliarde activi): doar ca etalon în evaluare; se alege el numai dacă Mistral iese net sub el la sarcinile Lapin.
4. **Înțelegerea românei:** EuroLLM 9B (Apache 2.0 în surse) ca etalon de limbă; fără evaluări de cod găsite.

**Nu se folosesc în produs:** modelele OpenLLM-Ro (CC BY-NC 4.0, fără uz comercial) și Teuken 0.6 (CC BY-NC 4.0); Ciuntuc BIM Studio SRL și ediții ale Lapin sunt comerciale. Pentru cercetare internă a înțelegerii românei sunt permise. Modelele mari Mistral au licențe cu condiții (licență MIT modificată, prag de venit): nu intră în plan.

## 4. Datele (doar ce e al Lapin)

Sursele, toate MIT: catalogul de comenzi (`catalogue.json`), ghidul `docs/user` (engleză și română), `python/examples/`, testele ca perechi cerere-rezultat, secvențele recorder-ului, exemplele din `scripts/lapin-mcp-examples.json` (fiecare verificat de motor). Perechi sintetice făcute de un model mare, **filtrate prin motor**: se păstrează numai ce rulează și dă rezultatul cerut. **Nu intră:** proiectele utilizatorilor, rapoartele din aplicație, nimic din pluginurile Bubbles (rămân private), nimic din repo-urile private. Cererile în română vin din traducerea celor în engleză, verificate de un om pe un eșantion.

## 5. Etapele

- **L0. Licențe și alegerea bazei.** Citesc licențele cardurilor pentru candidații din §3; se alege baza (Devstral Small 2, dacă licența se confirmă). Fără cod.
- **L1. Linia de bază.** Harnașamentul din `scripts/mcp-eval/` (există, plan-mcp-small-models §7a) rulat pe candidații din §3, în profilul `small`, prin Ollama; trei rulări fiecare. Se adaugă cereri în română. Scop pus de plan: ≥ 80 % din sarcini rezolvate cu un model de 14 miliarde, fără sarcină peste 8 apeluri.
- **L2. Exportul datelor.** Un script (`scripts/model-data/`) care scoate perechile din §4, le filtrează prin motor și scrie un set de antrenare și unul de evaluare **separat** (sarcinile de evaluare nu intră niciodată în antrenare).
- **L3. Prima ajustare LoRA, numai pe ce greșește L1.** Cu `mlx-lm`, pe mașină; se măsoară durata, memoria, viteza de inferență. Hiperparametrii se scriu în doc.
- **L4. Reevaluare.** Aceleași sarcini ca L1, pe modelul ajustat, față de baza neajustată; plus o verificare de regresie (să nu fi uitat ce știa). Merge mai departe numai dacă ajută măsurabil.
- **L5. Integrare.** Modelul servit local prin Ollama pentru asistentul din aplicație și pentru puntea MCP; în Preferences, un model recomandat și un buton de descărcare. Nimic nu pleacă din calculator.
- **L6. Distribuire.** Se decide separat (§6): unde stau greutățile ajustate (lapinbim.com, Hugging Face, extensie din magazin), sub ce licență, cu ce marcaj „indicativ”.

## 6. Deciziile lui Ionuț (16.12.2026)

1. **Baza: Devstral Small 2** (24 de miliarde). Licența se citește totuși pe card în L0.
2. **Distribuire: întâi doar metoda** (scripturile de date și de antrenare, MIT), „care e mai ușor”; greutățile ajustate se distribuie mai târziu, dacă licența bazei o permite. *Interpretarea lui Claude a răspunsului „care e mai ușor”; de confirmat.*
3. **Scopul principal: asistentul din aplicație**, inclusiv modelarea (comenzi) și scripturile, nu numai întrebări.
4. **Mașina:** antrenarea se face seara, cu Mac-ul descărcat de alte lucruri (fără agenți în paralel pe durata ei). Duratele rămân de măsurat în L3.
5. **Primul experiment: română și engleză.** Setul de evaluare are cereri în ambele limbi, cu un eșantion în română verificat de un om (în L1).

## 7. Riscuri

- Un model ajustat poate uita ce știa; se măsoară în L4.
- Licența modelului de bază poate limita distribuirea greutăților ajustate; se citește în L0.
- Cifrele de durată și viteză sunt estimări până la L3.
- Catalogul se schimbă des: setul de date se regenerează din `catalogue.json`, nu se editează de mână (derivat, nu stocat).
