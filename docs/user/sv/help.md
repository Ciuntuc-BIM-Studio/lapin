---
title: Hjälp och återkoppling
order: 130
summary: Fråga mig, vilka frågor den svarar på, att rapportera ett problem, språk och uppdateringar.
---

## Fråga mig

Klicka på **Fråga mig**, kaninen längst upp till höger, eller tryck på <kbd>F1</kbd> var som helst. Skriv din fråga med egna ord, på engelska eller rumänska; de vanligaste frågorna (enheter, spara, väggar, nivåer, sektioner, utskrift, guiden) hittas även på gränssnittets övriga språk och besvaras på engelska. Fråga mig svarar utifrån de frågor användare ställt tidigare, och en knapp tar dig direkt till rätt plats i appen.

![Fråga mig svarar på hur man kopierar en vägg](shots/ask-me.webp)

Om Fråga mig inte har något svar skickar **Skicka frågan** den till oss. Vi besvarar den och svaret läggs till i Fråga mig för alla. **Fråga på forumet** frågar i stället Lapins användare och entusiaster: det öppnar ett nytt ämne på forumet med din fråga som rubrik.

## Menyerna i översta raden

Menyerna i början av flikraden innehåller **Arkiv**, **Redigera** (ångra och gör om, markera och sök, ta bort, Inställningar), **Projekt** (projektinformation och inställningar, nivåer, plats, standarder, material, profiler, länkar, versioner, faser, kontroll, Spara som mall…) och **Verktyg** (Kommandon…, panelerna Skript och Grafer, Mina verktyg, Snabbverktyg, Tillägg…, Gränssnitt…, Kortkommandon…). De består av kommandon som redan finns och visar sina tangenter: [Menyerna Redigera, Projekt och Verktyg](interface.md#menyerna-redigera-projekt-och-verktyg) listar dem.

## Hjälpmenyn

Knappen **?** bredvid Fråga mig öppnar hjälpmenyn:

![Hjälpmenyn](shots/help-menu.webp)

- **Fråga Lapin…** öppnar Fråga mig.
- **Användarguide** öppnar den här guiden, på gränssnittets språk.
- **Kortkommandon…** öppnar listan över varje kommando som tangentbordet når, med de tangenter du har ställt in (se [Gränssnittet och kortkommandon](interface.md)). Den finns också under **Verktyg** i översta raden.
- **Rapportera ett problem…** talar om för oss vad som gick fel, eller skickar en idé eller fråga. Berätta vad som hände och vad du förväntade dig, och bifoga en skärmbild om det hjälper. Appens version, de senaste felmeddelandena och det som ritar Lapin på din dator (grafikkortet och dess drivrutin, skärmens skala och i skrivbordsappen systemet och dess webbvy) följer med rapporten.
- **Meddelanden…** visar svaren på dina rapporter. Den visas när du väl har bett om ett svar.
- **Forum** öppnar Lapins forum (forum.lapinbim.com), där användare och entusiaster pratar, visar sitt arbete och hjälper varandra. Forumet är på engelska, men du kan skriva på ditt eget språk.
- **Fråga på forumet…** öppnar ett nytt ämne på forumet, i Lapins kategori, med appens version ifylld under din text. Ingenting annat om din dator eller ditt projekt följer med. Du loggar in på forumet och publicerar ämnet där.
- **Community (Skool)** är platsen där kurserna och teamets övriga material finns.
- **Anslut en AI-agent…** (endast skrivbordsappen) ger de kommandon som ansluter Claude Code, Claude Desktop, Gemini CLI eller en annan MCP-klient till den öppna instansen av Lapin: se [Anslut en AI-agent](mcp.md).
- **Sök efter uppdateringar…** finns bara i skrivbordsappen.
- **Felsökning** är vägen tillbaka när Lapin krånglar efter en inställning eller ett tillägg:
  - **Starta om i felsäkert läge** startar Lapin igen utan tillägg (i skrivbordsappen laddar motorn inga heller) och med Lapins standardarbetsyta och standardinställningar. Dina egna inställningar rörs inte: de kommer tillbaka vid nästa vanliga start. En remsa längst ner i fönstret säger att felsäkert läge är på, med **Starta om normalt** och **Återställ inställningar…**.
  - **Återställ inställningar…** sätter tillbaka inställningarna och arbetsytan (paneler, menyfliksområde och fält, kortkommandon, visning, verktygens ihågkomna val) till Lapins standard och startar om Lapin. Dina bibliotek (ritningshuvuden, symboler, mönster, dokument, prislistor, Mina verktyg), de senaste projekten, språket, tilläggen och dina konton behålls.

  När Lapin inte ens kommer så långt som till menyn: efter två starter i rad som inte slutfördes startar nästa i felsäkert läge av sig själv. I webbversionen lägger du till `?safe=1` i adressen; skrivbordsappen startar också i felsäkert läge med `--safe` på kommandoraden eller `LAPIN_SAFE=1` i miljön.

  Om 3D-vyn säger att grafikkontexten inte är tillgänglig har datorn eller webbvyn fått slut på grafikkontexter (för många öppna 3D-fönster och förhandsvisningar) eller så har grafikdrivrutinen återställts. Lapin försöker två gånger, och om en kontext förloras medan du arbetar bygger den om vyn av sig själv, med kameran där du lämnade den. Stäng andra 3D-fönster och förhandsvisningar och tryck på **Försök igen**; om det fortsätter hända, starta om Lapin.
- **Om Lapin…** visar versionen, licensen, en länk till källkoden och vad helpware innebär. Under **Grafik och system** visas vad som ritar Lapin på den här datorn: grafikkortet och dess drivrutin, om ritningen sker i mjukvara (av processorn, utan grafikkort: mycket långsammare), skärmens skala och, i skrivbordsappen, systemet och webbvyn som fönstret ritar i. På Linux läggs sessionen (Wayland eller X11), skrivbordsmiljön, de WebKitGTK-växlar som är satta samt grafikkorten som systemet listar dem till (tillverkare, modell, drivrutin och vilket som startade skärmen). WebKitGTK talar inte om grafikkortets namn för webbsidor: den svarar *Apple GPU* på varje dator, så Lapin markerar det namnet som webbvyns platshållare, och raden med grafikkorten är den att lita på. Den visar också vad motorn håller i minnet (dess heap och vad systemet gav den, de element den har byggt) och, med en 3D-vy öppen, hur många element den ritar sammanslagna (och hur många av dem som kopior av en form, såsom delarna i en möbeltyp eller dörrar och fönster av en typ, och hur många kopior som är för få för att ritas ihop), hur många var för sig och varför, och hur lång tid en bildruta tar: precis vad en rapport om ett långsamt eller tungt projekt behöver. **Kopiera** kopierar allt som text. Klistra in det i din rapport eller ditt foruminlägg när Lapin är långsam eller ritar fel, särskilt på Linux: det visar ofta orsaken direkt.

  ![Om Lapin](shots/about.webp)
- **English · Română · Español · Deutsch · Français · Dansk · Italiano · Polski · Português (Brasil) · Português (Portugal) · ພາສາລາວ · 简体中文 · Ελληνικά · Svenska · ไทย · Русский · Українська · Lietuvių · 日本語 · עברית** väljer gränssnittets språk. Ditt val koms ihåg på denna dator. Den här guiden finns på de första nio (på lao, kinesiska, grekiska, svenska, thailändska, ryska, ukrainska, litauiska, japanska och hebreiska öppnas den på engelska), och **Användarguide** öppnar den på det språk du valt; menyn överst på varje sida i guiden växlar den till ett annat.

## Svar på dina rapporter

En rapport är anonym om du inte ber om ett svar. För att få ett bockar du i **Jag vill ha svar** i rapportformuläret. Du kan lägga till ett **Smeknamn (valfritt)** så att vi vet hur vi ska hälsa på dig.

![Rapportformuläret med begäran om svar](shots/report-reply.webp)

- **Vad som sparas.** Vi sparar ditt smeknamn och rapporten. Vi behöver aldrig ditt namn, din e-postadress eller ett konto. Precis som varje rapport bär den med sig appens version och dess senaste fel. Servern sparar också en krypterad (hashad) form av din nätverksadress, enbart för att begränsa hur många rapporter som kommer från samma plats. Svar visas bara i Lapin, aldrig via e-post. En konversation sparas i 12 månader efter det senaste meddelandet, varefter smeknamnet tas bort från den.
- **Inget konto.** Första gången du ber om ett svar skapar appen en privat nyckel och sparar den på denna dator. Endast nyckelns fingeravtryck skickas med rapporten, aldrig själva nyckeln. Skrivbordsappen och webbläsaren har var sin egen nyckel.
- **Läsa svar.** När ett svar kommer in visas en siffra på **?**-knappen och en avisering talar om det. **? → Meddelanden…** listar dina rapporter med varsin konversation. Skriv ditt svar under en konversation och klicka på **Skicka**. Att svara på en stängd rapport öppnar den igen. När svar är aktiverat kontrollerar appen om det kommit nya när den startar och var 15:e minut.
- **Inställningar**, längst ner i Meddelanden:
  - **Smeknamn**: ändra namnet som visas på dina rapporter.
  - **Sluta ta emot svar**: appen slutar kontrollera. Din nyckel behålls, så **Börja ta emot svar igen** tar tillbaka dem.
  - **Glöm mig…**: tar bort ditt smeknamn och din nyckel från alla dina rapporter på vår server, och raderar nyckeln från den här datorn. Rapporterna och deras meddelanden finns kvar utan namn kopplat till dem, och du kan inte längre läsa eller svara på dem.
  - **Använd på en annan enhet**: **Visa min kod** visar din nyckel som en kod att kopiera. På den andra datorn klistrar du in den under **En kod från en annan enhet** och klickar på **Använd den här koden**. Den som har koden kan läsa och svara på dina meddelanden, så förvara den som ett lösenord.

## Uppdateringar

Skrivbordsappen letar efter en nyare version när den startar och frågar innan den installerar en. Du kan också kontrollera med **? → Sök efter uppdateringar…**. Webbversionen är alltid den senaste.
