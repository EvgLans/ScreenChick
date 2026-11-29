using System.Globalization;
using ScreenChick.Model;

namespace ScreenChick.Localization;

public enum UiLanguage { Auto, Russian, English }

/// <summary>Every piece of interface text, in Russian and English. XAML reads these through x:Static.</summary>
public static class L
{
    private static bool _russian = true;

    /// <summary>Open windows keep their text, so a caller that gets true has to recreate them.</summary>
    public static bool Use(UiLanguage language)
    {
        var russian = IsRussian(language, CultureInfo.CurrentUICulture);
        var changed = russian != _russian;
        _russian = russian;
        return changed;
    }

    public static bool IsRussian(UiLanguage language, CultureInfo system) =>
        language == UiLanguage.Russian || (language == UiLanguage.Auto && system.TwoLetterISOLanguageName == "ru");

    private static string T(string russian, string english) => _russian ? russian : english;

    public static string Shots(int n) => _russian
        ? MessageFormatter.Plural(n, "снимок", "снимка", "снимков")
        : n == 1 ? "1 shot" : $"{n} shots";

    public static string Comments(int n) => _russian
        ? MessageFormatter.Plural(n, "комментарий", "комментария", "комментариев")
        : n == 1 ? "1 comment" : $"{n} comments";

    public static string ShotHeading => T("Снимок", "Shot");

    // Tray and notifications
    public static string StartedTitle => T("ScreenChick запущен!", "ScreenChick is running!");
    public static string StartedBody(string hotkey) => T(
        $"{hotkey}: новый снимок. Значок в трее: настройки и выход.",
        $"{hotkey}: new shot. Tray icon: settings and exit.");
    public static string StripFull(int max) => T(
        $"В ленте уже {max} снимков. Убери лишние или очисти ленту.",
        $"The strip already has {max} shots. Remove some or clear it.");
    public static string PasteStoppedFocus => T(
        "Вставка остановлена: ты переключил окно. Снимки остались в ленте.",
        "Paste stopped because you switched windows. Your shots are still in the strip.");
    public static string PasteStoppedClipboard => T(
        "Буфер обмена занят другой программой. Снимки остались в ленте, попробуй ещё раз.",
        "Another program is using the clipboard. Your shots are still in the strip, so try again.");
    public static string PasteConsoleElevated => T(
        "Эта консоль запущена от администратора. Нажми, чтобы перезапустить ScreenChick с такими же правами.",
        "This console runs as administrator. Click to restart ScreenChick with the same rights.");
    public static string PasteConsoleUnavailable => T(
        "Не удалось вставить в эту консоль. Снимки остались в ленте.",
        "Couldn't paste into this console. Your shots are still in the strip.");
    public static string MenuElevate => T("Перезапустить от администратора", "Restart as administrator");
    public static string TrayElevated => T("ScreenChick (администратор)", "ScreenChick (administrator)");
    public static string RestartLosesShots(int n) => T(
        $"После перезапуска лента станет пустой, а в ней {Shots(n)}. Перезапустить?",
        $"The strip will be empty after a restart, and it has {Shots(n)}. Restart?");
    public static string PasteFilesFailed => T(
        "Не удалось записать временные файлы для консоли. Проверь, есть ли место на диске.",
        "Couldn't write the temporary files for the console. Check that the disk has free space.");
    public static string SavedShots(int n) => T(
        $"Сохранено: {Shots(n)}. Нажми, чтобы открыть папку.",
        $"Saved {Shots(n)}. Click to open the folder.");
    public static string SavedTo(string path) => T($"Сохранено: {path}", $"Saved: {path}");
    public static string SaveFailed(string path) => T(
        $"Не удалось сохранить: {path}. Выбери другое место.",
        $"Couldn't save: {path}. Pick another place.");
    public static string SaveFileTitle => T("Сохранить снимок", "Save shot");
    public static string SaveFolderTitle(int n) => T($"Куда сохранить {Shots(n)}", $"Where to save {Shots(n)}");
    public static string MenuNewShot => T("Новый снимок", "New shot");
    public static string MenuClear => T("Очистить ленту", "Clear strip");
    public static string MenuSettings => T("Настройки…", "Settings…");
    public static string MenuExit => T("Выход", "Exit");

    // Strip
    public static string StripDrag => T("Перетащить", "Drag to move");
    public static string StripOpen => T("Открыть и поправить", "Open and edit");
    public static string StripRemove => T("Убрать снимок", "Remove shot");
    public static string StripNewShot => T("+ Новый снимок", "+ New shot");
    public static string StripPasteArmed => T("Вставить · Ctrl+V", "Paste · Ctrl+V");
    public static string StripPaste => T("Вставить", "Paste");
    public static string StripTerminal => T("В консоль", "To console");
    public static string StripTerminalTip => T(
        "Вставить в консоль, которую Ctrl+V сам не распознаёт, например внутри VS Code. Сначала поставь в неё курсор",
        "Paste into a console Ctrl+V doesn't recognize, such as the one inside VS Code. Put the cursor there first");
    public static string StripSave => T("Сохранить", "Save");
    public static string StripSaveTip => T("Сохранить все снимки на диск", "Save all shots to disk");
    public static string SaveClean => T("Без заметок", "No notes");
    public static string SaveWithComments => T("С заметками", "With notes");
    public static string StripClear => T("Очистить", "Clear");
    public static string StripCopiedNotice => T(
        "После снимка в другой программе был скопирован текст или файл, он сейчас в буфере обмена.\nCtrl+V вставит его. Снимки вставит кнопка «Вставить».",
        "After the shot, text or a file was copied in another program, and it is in the clipboard now.\nCtrl+V pastes it. The Paste button pastes the shots.");

    public static string StripCopiedInTerminal => T(
        "После снимка в консоли был выделен и скопирован текст, он сейчас в буфере обмена.\nCtrl+V в консоли вставит снимки, в других программах вставит этот текст.",
        "After the shot, text was selected and copied in a console, and it is in the clipboard now.\nCtrl+V in a console pastes the shots, in other programs it pastes that text.");

    // Overlay
    public static string ToolMark => T("Метка · 1", "Mark · 1");
    public static string ToolMarkTip => T(
        "Обвести или ткнуть и написать. Повторное нажатие 1 меняет форму",
        "Circle or click a spot, then type. Press 1 again to change the shape");
    public static string ShapeRectangleTip => T("Прямоугольник. С Shift: квадрат", "Rectangle. Hold Shift for a square");
    public static string ShapeEllipseTip => T("Овал. С Shift: круг", "Oval. Hold Shift for a circle");
    public static string ShapeLassoTip => T(
        "Лассо: ставь точки кликами, клик по первой точке замыкает область",
        "Lasso: click to place points, then click the first one to close the area");
    public static string LassoHint => T(
        "Клик: точка · первая точка, двойной клик или Enter: замкнуть · Shift: ровная линия · Backspace: убрать точку · Esc: отмена",
        "Click: point · first point, double click or Enter: close · Shift: straight line · Backspace: remove point · Esc: cancel");
    public static string ToolRedact => T("Замазать · 2", "Redact · 2");
    public static string ToolRedactTip => T(
        "Провести по тому, что нужно скрыть. Колесо мыши меняет толщину",
        "Drag over what to hide. The mouse wheel changes the thickness");
    public static string ToolCrop => T("Обрезать · 3", "Crop · 3");
    public static string ToolCropTip => T("Выделить часть снимка, которую оставить", "Select the part of the shot to keep");
    public static string ToolBlur => T("Размыть · 4", "Blur · 4");
    public static string ToolBlurTip => T(
        "Размыть всё, кроме меток. Размытое иногда можно восстановить, поэтому пароли и личные данные замазывай",
        "Blur everything except the marks. Blur can sometimes be undone, so redact passwords and personal data instead");
    public static string BlurLevelTip => T("Сила размытия, можно колесом мыши", "Blur strength, the mouse wheel works too");
    public static string BlurNeedsMark => T(
        "Обведи область: размоется всё, кроме неё",
        "Circle an area: everything except it will be blurred");
    public static string UndoTip => T("Отменить (Ctrl+Z)", "Undo (Ctrl+Z)");
    public static string RedoTip => T("Вернуть (Ctrl+Y)", "Redo (Ctrl+Y)");
    public static string SaveTip => T("Сохранить этот снимок на диск", "Save this shot to disk");
    public static string Done => T("Готово · Enter", "Done · Enter");
    public static string CancelEsc => T("Отмена · Esc", "Cancel · Esc");
    public static string DeleteMark => T("Удалить метку", "Delete mark");
    public static string EditorHint => T(
        "Enter: сохранить · Shift+Enter: новая строка · Esc: отмена",
        "Enter: save · Shift+Enter: new line · Esc: cancel");
    public static string DiscardWarning => T(
        "Правки пропадут. Нажми Esc ещё раз, чтобы выйти без сохранения",
        "Your edits will be lost. Press Esc again to exit without saving");

    // Settings
    public static string SettingsTitle => T("ScreenChick: настройки", "ScreenChick: settings");
    public static string LanguageLabel => T("Язык интерфейса", "Interface language");
    public static string LanguageAuto => T("Как в системе", "System default");
    public static string HotkeyLabel => T("Клавиша снимка", "Capture key");
    public static string HotkeyChange => T("Изменить", "Change");
    public static string HotkeyRecording => T("Нажми клавишу… (Esc: отмена)", "Press a key… (Esc: cancel)");
    public static string DelayLabel => T("Пауза между картинками при вставке", "Pause between images when pasting");
    public static string DelayHint => T(
        "Увеличь, если чат успевает принять не все снимки.",
        "Increase it if a chat doesn't accept all the images.");
    public static string Milliseconds(int n) => T($"{n} мс", $"{n} ms");
    public static string SaveFolderLabel => T("Папка, которую предлагать при сохранении", "Folder suggested when saving");
    public static string TempLabel => T("Временные файлы", "Temporary files");
    public static string TempHint => T(
        "Консоль принимает только текст, поэтому при вставке в неё снимки ненадолго записываются на диск. " +
        "Через сутки они удаляются сами, эта кнопка удаляет их сразу. Снимки, которые ты сохранил на диск, и снимки в ленте останутся.",
        "A console only accepts text, so when you paste into one, your shots are briefly written to disk. " +
        "They're deleted automatically after a day; this button deletes them now. Shots you saved to disk and shots in the strip stay.");
    public static string TempDelete => T("Удалить временные файлы", "Delete temporary files");
    public static string TempFolder => T("Открыть папку", "Open folder");
    public static string TempNone => T("Сейчас временных файлов нет.", "There are no temporary files right now.");
    public static string TempSize(int n, double megabytes) => _russian
        ? string.Create(CultureInfo.GetCultureInfo("ru-RU"), $"Сейчас: {Shots(n)}, {megabytes:0.0} МБ.")
        : string.Create(CultureInfo.InvariantCulture, $"Right now: {Shots(n)}, {megabytes:0.0} MB.");
    public static string TempDeleted(int n) => T($"Удалено: {Shots(n)}.", $"Deleted {Shots(n)}.");
    public static string TempLeft(int n) => T(
        $"Не удалось удалить: {Shots(n)}. Возможно, файлы открыты в другой программе.",
        $"Couldn't delete {Shots(n)}. They may be open in another program.");
    public static string UpdateLabel => T("Обновления", "Updates");
    public static string UpdateHint => T(
        "Программа обращается к GitHub, только когда ты нажимаешь эту кнопку или если включена проверка при запуске. О тебе ничего не отправляется.",
        "The app contacts GitHub only when you press this button or if the check at start is on. Nothing about you is sent.");
    public static string UpdateOnStart => T("Проверять обновления при запуске", "Check for updates at start");
    public static string UpdateNotice(Version version) => T(
        $"Вышла версия {version}. Нажми, чтобы посмотреть и обновить.",
        $"Version {version} is out. Click to see it and update.");
    public static string UpdateCheck => T("Проверить обновления", "Check for updates");
    public static string UpdatePage => T("Что нового", "What's new");
    public static string UpdateChecking => T("Проверяю…", "Checking…");
    public static string UpdateDownloading => T("Скачиваю…", "Downloading…");
    public static string UpdateDownloaded => T("Скачано и проверено.", "Downloaded and checked.");
    public static string UpdateCurrent(Version version) => T($"Установлена версия {version}.", $"Version {version} is installed.");
    public static string UpdateLatest(Version version) => T(
        $"Установлена последняя версия, {version}.",
        $"You have the latest version, {version}.");
    public static string UpdateAvailable(Version version, Version current) => T(
        $"Вышла версия {version}, а установлена {current}. Программа скачает её, закроется, обновится и запустится снова.",
        $"Version {version} is out, and you have {current}. The app will download it, close, update and start again.");
    public static string UpdateInstall(Version version) => T($"Обновить до {version}", $"Update to {version}");
    public static string UpdateByHand(Version version) => T(
        $"Вышла версия {version}. Эту копию программа обновить не может, скачай новую со страницы релиза.",
        $"Version {version} is out. This copy can't update itself, so download the new one from the release page.");
    public static string UpdateUnreachable => T(
        "Не удалось узнать последнюю версию. Проверь подключение к интернету и попробуй ещё раз.",
        "Couldn't find out the latest version. Check your internet connection and try again.");
    public static string UpdateDownloadFailed => T(
        "Не удалось скачать обновление, или файл не совпал с контрольной суммой. Ничего не установлено.",
        "Couldn't download the update, or the file didn't match its checksum. Nothing was installed.");
    public static string UpdateLosesShots(int n) => T(
        $"Программа закроется, и лента станет пустой, а в ней {Shots(n)}. Обновить сейчас?",
        $"The app will close and the strip will be empty, and it has {Shots(n)}. Update now?");
    public static string UpdateStartFailed => T(
        "Не удалось запустить установщик. Его мог остановить антивирус: программа не подписана. Установленная версия не изменилась, сейчас она запустится снова.",
        "Couldn't start the installer. An antivirus may have stopped it, as the app isn't signed. The installed version hasn't changed and will start again now.");
    public static string StartLabel => T("Запуск", "Start");
    public static string AdminLabel => T("Запускать от имени администратора", "Run as administrator");
    public static string AdminHint => T(
        "Нужно, только если ты работаешь в консоли или программах, запущенных от администратора. Windows будет спрашивать подтверждение " +
        "при каждом запуске ScreenChick. Откажешься, и программа запустится с обычными правами.",
        "Needed only if you work in a console or programs running as administrator. Windows will ask you to confirm " +
        "every time ScreenChick starts. If you decline, the app starts with ordinary rights.");
    public static string AutostartLabel => T("Запускать вместе с Windows", "Start with Windows");
    public static string Save => T("Сохранить", "Save");
    public static string Cancel => T("Отмена", "Cancel");
}
