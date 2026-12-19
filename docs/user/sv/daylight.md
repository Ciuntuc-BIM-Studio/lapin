---
title: Dagsljusstudier
order: 58.5
summary: Soltimmar, dagsljusfaktor och belysningsstyrka i dina rum och på ytor du väljer, beräknade av Lapins motor, ritade på planer och ritningsblad, visade i 3D, listade per rum och exporterade som CSV. Vägledande dimensioneringsvärden.
---

**Vy → Dagsljusstudier** beräknar hur mycket sol och dagsljus dina rum får. En studie lägger ut ett rutnät av celler över varje rums arbetsplan (0,70 m över golvet som standard) och över de ytor på element som du väljer (en terräng, en fasad, ett tak), och kastar sedan strålar från varje cell mot modellen: väggar, bjälklag, tak, fönsterkarmar, grannbyggnader och terräng. Glas släpper igenom ljus enligt sin synliga ljustransmittans.

Värdena är **vägledande dimensioneringsvärden**, bra för att jämföra alternativ tidigt: en geometrisk himmel och sol, en utvändig studs och en genomsnittlig reflektion inne i varje rum. De är inte en simulering för myndighetskontroll (Radiance och liknande verktyg modellerar ljuset i detalj).

![En dagsljusfaktorstudie och dess rum](shots/daylight-dialog.webp)

## Skapa en studie

Välj en förinställning under **Ny studie…**; varje förinställning fyller i vad den beräknar, dagen och ett mål, allt möjligt att ändra:

- **Förordning MS 119/2014, art. 3**: minst 1½ timmes sol i bostadsrummen vid vintersolståndet;
- **SR EN 17037, solexponering (minimum)**: 1,5 timme en dag mellan 1 februari och 21 mars;
- **Dagsljusfaktor på 2 %** över halva varje rum;
- **SR EN 17037, belysningsstyrka (minimum)**: 300 lx över halva rummet under hälften av dagsljustimmarna, en klar dag.

Dessa värden är förinställningarnas utgångspunkter, märkta som vägledande: de regler som gäller för ditt projekt, och deras exakta mätmetod, är upp till dig att kontrollera och ställa in.

Välj sedan:

- **Beräknar**: **Soltimmar** (timmar med direkt sol), **Dagsljusfaktor** (% av utomhusljuset under en mulen himmel) eller **Belysningsstyrka** (lux under en klar himmel, med solen).
- **Rum**: alla rum i projektet, alla rum på en våning eller de markerade rummen. **Ytor på → Använd markeringen** lägger till ytorna på de markerade elementen (vända uppåt eller åt sidan; ytor vända nedåt utelämnas).
- **Dag** och **Timmar** (soltimmar och belysningsstyrka), med ett steg på 5, 10 eller 15 minuter; varje provpunkt ligger i mitten av sitt steg. Soltimmar kan också ta ett intervall av dagar (**till**, **var** n:te dag): varje cell visar då medelvärdet timmar per dag.
- **Rutnät**: 100, 250, 500 eller 1000 mm. Ett rutnät börjar i projektets origo, så att rutnäten i intilliggande rum ligger i linje med varandra. En studie tar högst 80 000 celler.
- **Glas blockerar solen** (soltimmar): av som standard, så att solen når in i ett rum genom dess fönster.
- **Strålar** per cell (128, 256 eller 512) och rummets **Reflektansvärden** (innertak 0,7, väggar 0,5, golv 0,2 som standard) för dagsljusfaktorn och belysningsstyrkan.
- **Mål**: en cell klarar kravet när den når värdet (en belysningsstyrkecell under den andel av dagsljustimmarna du anger); ett rum klarar kravet när den andel av dess area du anger når målet (0: var som helst i rummet).

Solen är projektets: Hantera → **Plats** anger platsen, och dess tidszon och sommartid följer med den (utan plats antas Bukarest).

## Köra studien

**Kör** beräknar studien. En stor studie tar en stund: förloppet visas, och **Avbryt** stoppar den utan att ändra något. Resultaten stannar i projektet; inget körs om av sig självt. När modellen eller studien ändras säger dialogrutan att resultaten är **föråldrade**: kör den igen.

För varje rum ger tabellen **medelvärde**, **minimum** och **maximum**, **jämnhet** (minimum ÷ medelvärde), hur stor andel av arean som når målet samt om det blir godkänt. Under en studie av dagsljusfaktor eller belysningsstyrka visar varje rum också sin glasarea (W), glasets transmittans (τ), sin genomsnittliga reflektans (R) och sin invändigt reflekterade komponent (IRC).

**Visa i 3D** färgar cellerna i 3D-vyn, med teckenförklaringen i hörnet: Ladybugs tio färger från blått till rött (soltimmar 0–7 h, dagsljusfaktor 0–5 %, belysningsstyrka 0–2000 lx), eller grönt och rött när studien har ett mål.

![Dagsljusfaktorn i 3D, med taket dolt](shots/daylight-3d.webp)

## På planer, ritningsblad och i förteckningar

En studie ritas på planerna för sina rums våning, på varje rums golv, med sin teckenförklaring och varje rums medelvärde bredvid; eftersom motorn ritar den skrivs den också ut när en plan läggs på ett ritningsblad, även i PDF. Avmarkera **Kartan på rummens planer** för att lämna en studie utanför planerna; planerna visar den studie som kördes senast.

![Soltimmar vid vintersolståndet, på planen](shots/daylight-plan.webp)

Förteckningen **Dagsljus per rum** listar varje rum i den studie som kördes senast (eller i den studie som namnges i förteckningen): samma siffror som dialogrutan. **CSV** skriver ut varje cell: dess nummer, rum eller element, koordinater, normal, värde och, om ett mål finns, om den når målet.

## Så beräknas det

- **Soltimmar**: för varje tidssteg skickas en stråle från cellen mot solen (upp till 1500 m), som räknas när solen står över horisonten, inte stryker längs cellens yta och inte är blockerad.
- **Dagsljusfaktor**: cellens strålar sprids över dess halva himmel (cosinusviktat) under CIE:s standardiserade mulna himmel, vars luminans ökar från horisonten mot zenit som (1 + 2 sin α) / 3. En stråle som når himlen lägger till sin ytas luminans; en som når marken under horisonten lägger till markens ljus (reflektans 0,2); en som träffar en utvändig yta lägger till dess ljus (reflektans 0,2). Glas på vägen multiplicerar med sin synliga ljustransmittans. Strålar som slutar inne i cellens eget rum överlåts till den **invändigt reflekterade komponenten** som beräknas för hela rummet med BRE:s split-flux-formel: IRC = τ W / (A (1 − R)) × (39 Rfw + 5 Rcw), där W är den glasade arean, A alla rummets ytor, R deras genomsnittliga reflektans, Rfw den för golvet och väggarnas nedre halva, Rcw den för innertaket och väggarnas övre halva, och τ glasningens transmittans.
- **Belysningsstyrka**: samma strålar under CIE:s klara himmel för varje tidssteg, skalade till den klara himlens diffusa ljus, plus direkt sol genom glas och solen reflekterad från rummets golv (enligt samma split-flux-regel). En cells värde är dess medelvärde över dagsljustimmarna.

Ett materials **transmittans för synligt ljus** är glasets egen siffra: i **Material** anger du **Ljustransmittans (VLT)** enligt tillverkarens data. Utan ett angivet värde hämtar Lapin det från materialets utseende (klarglas: 0,70).
