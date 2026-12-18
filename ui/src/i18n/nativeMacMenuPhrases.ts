/** Translations for the opt-in native macOS menu pilot.
 * Kept together so this independent feature does not conflict with ongoing reviews of the main language files.
 * The normal language dictionary takes precedence through addPhrases().
 */
import type { Lang } from './index';

const EN = [
  "Use native macOS menus (experimental)",
  "Move File, Edit, Project and Tools to the macOS menu bar in the main workspace. Turn this off to restore the ribbon menus.",
  "Native menus could not be installed. The ribbon menus are still available.",
] as const;

const TRANSLATIONS: Record<Exclude<Lang, 'en'>, readonly [string, string, string]> = {
  "da": ["Brug indbyggede macOS-menuer (eksperimentel)", "Flyt Filer, Rediger, Projekt og Værktøjer til macOS-menulinjen i hovedarbejdsområdet. Slå dette fra for at gendanne båndets menuer.", "De indbyggede menuer kunne ikke installeres. Båndets menuer er stadig tilgængelige."],
  "de": ["Native macOS-Menüs verwenden (experimentell)", "Datei, Bearbeiten, Projekt und Werkzeuge im Hauptarbeitsbereich in die macOS-Menüleiste verschieben. Deaktivieren, um die Menüs im Menüband wiederherzustellen.", "Die nativen Menüs konnten nicht eingerichtet werden. Die Menüs im Menüband stehen weiterhin zur Verfügung."],
  "el": ["Χρήση εγγενών μενού macOS (πειραματική)", "Μετακινήστε τα μενού Αρχείο, Επεξεργασία, Έργο και Εργαλεία στη γραμμή μενού του macOS στον κύριο χώρο εργασίας. Απενεργοποιήστε την επιλογή για επαναφορά των μενού της κορδέλας.", "Δεν ήταν δυνατή η εγκατάσταση των εγγενών μενού. Τα μενού της κορδέλας παραμένουν διαθέσιμα."],
  "es": ["Usar menús nativos de macOS (experimental)", "Mueve Archivo, Editar, Proyecto y Herramientas a la barra de menús de macOS en el espacio de trabajo principal. Desactiva esta opción para restaurar los menús de la cinta.", "No se pudieron instalar los menús nativos. Los menús de la cinta siguen disponibles."],
  "fr": ["Utiliser les menus natifs de macOS (expérimental)", "Déplacez Fichier, Édition, Projet et Outils vers la barre de menus de macOS dans l’espace de travail principal. Désactivez cette option pour restaurer les menus du ruban.", "Impossible d’installer les menus natifs. Les menus du ruban restent disponibles."],
  "he": ["השתמש בתפריטי macOS מקוריים (ניסיוני)", "העבר את התפריטים קובץ, עריכה, פרויקט וכלים לשורת התפריטים של macOS בסביבת העבודה הראשית. בטל אפשרות זו כדי לשחזר את תפריטי רצועת הכלים.", "לא ניתן היה להתקין את התפריטים המקוריים. תפריטי רצועת הכלים עדיין זמינים."],
  "it": ["Usa i menu nativi di macOS (sperimentale)", "Sposta File, Modifica, Progetto e Strumenti nella barra dei menu di macOS nell’area di lavoro principale. Disattiva questa opzione per ripristinare i menu della barra multifunzione.", "Impossibile installare i menu nativi. I menu della barra multifunzione sono ancora disponibili."],
  "ja": ["macOSのネイティブメニューを使用（試験的）", "メインの作業領域でファイル、編集、プロジェクト、ツールをmacOSのメニューバーに移動します。この設定をオフにするとリボンのメニューに戻ります。", "ネイティブメニューを設定できませんでした。リボンのメニューは引き続き使用できます。"],
  "lo": ["ໃຊ້ເມນູດັ້ງເດີມຂອງ macOS (ທົດລອງ)", "ຍ້າຍເມນູ ໄຟລ໌, ແກ້ໄຂ, ໂຄງການ ແລະ ເຄື່ອງມື ໄປຫາແຖບເມນູ macOS ໃນພື້ນທີ່ເຮັດວຽກຫຼັກ. ປິດຕົວເລືອກນີ້ເພື່ອຄືນເມນູແຖບເຄື່ອງມື.", "ບໍ່ສາມາດຕັ້ງຄ່າເມນູດັ້ງເດີມໄດ້. ເມນູແຖບເຄື່ອງມືຍັງໃຊ້ໄດ້."],
  "lt": ["Naudoti savuosius macOS meniu (eksperimentinė funkcija)", "Perkelti meniu Failas, Redagavimas, Projektas ir Įrankiai į macOS meniu juostą pagrindinėje darbo srityje. Išjunkite šią parinktį, kad atkurtumėte juostos meniu.", "Nepavyko nustatyti savųjų meniu. Juostos meniu vis dar pasiekiami."],
  "pl": ["Używaj natywnych menu macOS (eksperymentalne)", "Przenieś menu Plik, Edycja, Projekt i Narzędzia na pasek menu macOS w głównym obszarze roboczym. Wyłącz tę opcję, aby przywrócić menu wstążki.", "Nie udało się zainstalować natywnych menu. Menu wstążki są nadal dostępne."],
  "pt-PT": ["Utilizar os menus nativos do macOS (experimental)", "Transfere Ficheiro, Editar, Projecto e Ferramentas para a barra de menus do macOS na área de trabalho principal. Desactive esta opção para repor os menus da faixa de opções.", "Não foi possível activar os menus nativos. Os menus da faixa de opções continuam disponíveis."],
  "pt": ["Usar menus nativos do macOS (experimental)", "Move Arquivo, Editar, Projeto e Ferramentas para a barra de menus do macOS na área de trabalho principal. Desative esta opção para restaurar os menus da faixa de opções.", "Não foi possível instalar os menus nativos. Os menus da faixa de opções continuam disponíveis."],
  "ro": ["Folosește meniurile native macOS (experimental)", "Mută meniurile Fișier, Editare, Proiect și Unelte în bara de meniuri macOS în spațiul de lucru principal. Dezactivează opțiunea pentru a reveni la meniurile panglicii.", "Meniurile native nu au putut fi instalate. Meniurile panglicii rămân disponibile."],
  "ru": ["Использовать системные меню macOS (экспериментально)", "Перемещает меню Файл, Правка, Проект и Инструменты в строку меню macOS в основной рабочей области. Отключите эту опцию, чтобы вернуть меню на ленту.", "Не удалось настроить системные меню. Меню на ленте по-прежнему доступны."],
  "sv": ["Använd inbyggda macOS-menyer (experimentellt)", "Flytta Arkiv, Redigera, Projekt och Verktyg till macOS-menyraden i huvudarbetsytan. Stäng av alternativet för att återställa menyfliksområdets menyer.", "Det gick inte att installera de inbyggda menyerna. Menyfliksområdets menyer är fortfarande tillgängliga."],
  "th": ["ใช้เมนูแบบเนทีฟของ macOS (ทดลอง)", "ย้ายเมนูไฟล์ แก้ไข โครงการ และเครื่องมือไปยังแถบเมนู macOS ในพื้นที่ทำงานหลัก ปิดตัวเลือกนี้เพื่อคืนค่าเมนูริบบอน.", "ไม่สามารถตั้งค่าเมนูแบบเนทีฟได้ เมนูริบบอนยังคงใช้งานได้."],
  "uk": ["Використовувати системні меню macOS (експериментально)", "Переносить меню Файл, Редагування, Проєкт та Інструменти в рядок меню macOS в основній робочій області. Вимкніть цей параметр, щоб відновити меню стрічки.", "Не вдалося налаштувати системні меню. Меню стрічки залишаються доступними."],
  "zh": ["使用 macOS 原生菜单（实验性）", "将主工作区的文件、编辑、项目和工具菜单移至 macOS 菜单栏。关闭此选项可恢复功能区菜单。", "无法安装原生菜单。功能区菜单仍然可用。"],
};

export const nativeMacMenuPhrases = Object.entries(TRANSLATIONS).map(([lang, values]) =>
  [lang, { phrases: Object.fromEntries(EN.map((phrase, i) => [phrase, values[i]])) }] as const);
