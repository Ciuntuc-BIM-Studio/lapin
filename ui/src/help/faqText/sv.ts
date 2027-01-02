/** Ask Lapin's FAQ in Swedish (see ../faq.ts): an entry's questions, answer, button and keywords; the UI names are the ones of i18n/sv.ts. */
import type { FaqTable } from '../faq';

const SV: FaqTable = {
  units: {
    q: ['Hur ändrar jag enheterna till meter, centimeter eller fot?', 'Kan jag arbeta i fot och tum?', 'Var ställer man in måttenheten?'],
    keywords: ['enhet', 'enheter', 'enheten', 'enheterna', 'meter', 'centimeter', 'millimeter', 'fot', 'tum', 'imperial', 'imperiska', 'metrisk', 'metriska', 'matt', 'mattenhet', 'langd', 'langder'],
    a: 'Hantera → Ritningsstandarder → Projekt → Enheter (eller klicka på Enheter nederst i fönstret): millimeter, centimeter, meter, fot och tum, eller tum. Alla längder i paneler, i direktinmatningen, på kommandoraden och i måtten följer den; projektet lagrar meter internt, så att ändra den ändrar aldrig modellen. En måttstil kan också ha en egen enhet.',
    label: 'Öppna Ritstandarder',
  },
  'copy-move': {
    q: ['Hur kopierar jag en vägg?', 'Hur flyttar jag ett element?', 'Jag drar i en vägg och ingenting händer'],
    keywords: ['kopiera', 'kopierar', 'kopiering', 'kopia', 'kopior', 'duplicera', 'duplicerar', 'flytta', 'flyttar', 'flyttning', 'forflytta', 'dra', 'drar', 'dragning', 'klistra', 'klona'],
    a: 'Markera elementet och sedan Kopiera (eller skriv CO och Enter): klicka på en baspunkt och en andra punkt; den fortsätter kopiera tills Enter eller Esc. Flytta (M) fungerar likadant. Eller dra: korset i mitten av ett markerat element flyttar det, och med Ctrl (⌘ på Mac) nedtryckt under dragningen släpper du en kopia. Tryck och släpp ger också ett kommando dess två punkter.',
    label: 'Starta Kopiera',
  },
  'import-dwg-pdf': {
    q: ['Kan jag importera en DWG eller en PDF?', 'Hur tar jag in en CAD-ritning?', 'Kan jag dra av en plan från AutoCAD?'],
    keywords: ['importera', 'importerar', 'import', 'dwg', 'dxf', 'pdf', 'autocad', 'cad', 'ritning', 'ritningen', 'ritningar', 'bakgrund', 'underlag', 'plan', 'lanka', 'bild'],
    a: 'DXF, ja: Rita → Importera DXF tar in dess linjer i planen som en ritning du kan fånga mot och redigera, och att kryssa i ”Som länk” i dialogrutan håller DXF:en länkad och skrivskyddad (Arkiv → Länka IFC gör detsamma för en IFC). DWG också: Arkiv → Importera DXF eller DWG… läser i samma dialogruta en DWG sparad av AutoCAD 2004 till 2018 (och av program som skriver de versionerna); dess skraffering, mått, ellipser och splines läses ännu inte från en DWG, så för dem, eller för en äldre DWG eller en från 2007, spara den som DXF från ditt CAD-program (Spara som → DXF) och importera den. PDF eller bild: Arkiv → Importera PDF eller bild… (eller Rita → PDF eller bild) tar in den för att ritas av; linjerna i en vektor-PDF kommer in som en ritning i den skala den ritades i (Ritad i 1:), dess bilder och alla PNG eller JPEG som genomskinliga bilder, och Rita → Skala bild anger en bilds storlek utifrån två punkter.',
    label: 'Importera DXF',
  },
  'roof-gables': {
    q: ['Hur gör jag en gavel på ett tak?', 'Hur gör jag ett mansardtak eller brutet tak?', 'Varför går en vägg genom taket?'],
    keywords: ['tak', 'taket', 'taken', 'gavel', 'gaveln', 'gavlar', 'mansard', 'mansardtak', 'brutet', 'sadeltak', 'takfot', 'takfoten', 'lutning', 'takvinkel', 'utsprang', 'vagg', 'vaggen', 'vaggar', 'genom'],
    a: 'Markera taket: dess avsnitt i inspektören har formen (valmat, sadeltak, pulpettak, mansardtak, platt), lutningen och varje kant med sin sort (takfot eller gavel), lutning och utsprång. Ett mansardtak med gavelkanter är ett brutet tak. Väggarna på takets nivå slutar under det och stiger av sig själva upp till dess gavlar; en vägg på en annan nivå följer det efter Arkitektur → Fäst vid tak (AR).',
    label: 'Gå till fliken Arkitektur',
  },
  levels: {
    q: ['Hur lägger jag till en nivå eller ändrar dess höjd?', 'Hur skapar jag en ny våning?', 'Var ställer man in nivåernas höjdvärden?'],
    keywords: ['niva', 'nivan', 'nivaer', 'nivaerna', 'vaning', 'vaningar', 'vaningsplan', 'hojd', 'hojden', 'hojder', 'kot', 'kotvarde', 'kallare', 'kallarvaning', 'bas', 'basniva', 'overkant'],
    a: 'I projektutforskaren lägger Nivåer → + till en nivå ovanför. Markera en nivå för att se dess basnivå och överkantsnivå i inspektören, över eller under ±0,00; dess höjd är det som ligger emellan. Att flytta basen låter överkanten ligga kvar.',
  },
  'sheets-pdf': {
    q: ['Hur skriver jag ut eller exporterar till PDF?', 'Hur gör jag ett ritningsblad?', 'Hur exporterar jag ritningarna?'],
    keywords: ['skriva', 'skriv', 'skrivut', 'utskrift', 'skriver', 'pdf', 'exportera', 'exporterar', 'export', 'ritningsblad', 'blad', 'bladet', 'papper', 'dxf', 'ritningar', 'layout'],
    a: 'I projektutforskaren skapar Ritningsblad → + ett ritningsblad; dra vyer till det. I ett ritningsblads verktygsfält exporterar PDF och DXF det. Vyerna behåller sin skala och förblir länkade till modellen.',
  },
  walls: {
    q: ['Hur ritar jag väggar?', 'Hur ändrar jag en väggtyp?'],
    keywords: ['vagg', 'vaggen', 'vaggar', 'vaggtyp', 'vaggtyper', 'rita', 'ritar', 'ritning', 'typ', 'typer', 'skikt', 'lager', 'tjocklek', 'tjockleken'],
    a: 'Arkitektur → Vägg (eller skriv WA): klicka på början och sedan på varje hörn; Enter eller Esc avslutar. Hörnen möts av sig själva. Typen (dess skikt och tjocklek) väljs i fältet medan du ritar, eller ändras för en markerad vägg i inspektören; Arkitektur → Väggtyper redigerar typerna.',
    label: 'Rita en vägg',
  },
  stairs: {
    q: ['Hur gör jag en trappa?', 'Hur ritar jag en trappa?', 'Hur ändrar jag formen eller stegen på en trappa?'],
    keywords: ['trappa', 'trappan', 'trappor', 'trapporna', 'trappsteg', 'steg', 'stegen', 'steghojd', 'stigning', 'sattsteg', 'trampsteg', 'trapplopp', 'lopp', 'vilplan', 'spiraltrappa', 'spiral', 'vindeltrappa', 'vandning'],
    a: 'Arkitektur → Trappa (ST): klicka på trappans fot (mitten av dess första sättsteg) och sedan på en punkt i den riktning den stiger; för en L- eller U-trappa anger ett tredje klick, till vänster eller höger, åt vilket håll den svänger. Den stiger från sin våning till den ovanför, och Lapin räknar ut sättstegen och trampsteg utifrån höjden och typens regler. Dess form (rak, med vilplan, L, U, med kilsteg, spiral, kurvad…), bredd, regler och räcke kommer från typen: Arkitektur → Trapptyper, och Trappa efter skiss ritar vilken kontur som helst.',
    label: 'Rita en trappa',
  },
  'save-open': {
    q: ['Hur sparar jag mitt projekt?', 'Var är min fil?', 'Hur öppnar jag ett projekt?'],
    keywords: ['spara', 'sparar', 'sparad', 'oppna', 'oppnar', 'fil', 'filen', 'filer', 'projekt', 'projektet', 'ladda', 'hamta', 'forlorad', 'forlorat', 'aterstalla', 'aterskapa'],
    a: 'Arkiv → Spara (Ctrl S) skriver en .lapin-fil. På skrivbordet sparar den där du valde; i webbläsaren sparar Chrome och Edge till samma fil, medan Safari och Firefox laddar ner den. Osparat arbete bevaras löpande: efter en krasch erbjuder startskärmen att återställa det.',
  },
  sections: {
    q: ['Hur gör jag en sektion?', 'Hur gör jag fasaderna?'],
    keywords: ['sektion', 'sektionen', 'sektioner', 'snitt', 'snittet', 'fasad', 'fasaden', 'fasader', 'vy', 'vyer', 'skarning', 'linje'],
    a: 'I projektutforskaren väljer du Sektioner → + och ritar snittlinjen i en plan (två klick och sedan åt vilket håll den tittar); Fasader → + skapar de fyra fasaderna. Var och en öppnas i en flik och ritas från modellen, alltid aktuell.',
  },
};

export default SV;
