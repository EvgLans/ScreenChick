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
        $"В ленте уже {max} снимков. Нужно убрать лишние или очистить ленту.",
        $"The strip already has {max} shots. Remove some or clear it.");
    public static string PasteStoppedFocus => T(
        "Вставка остановлена: фокус переключён на другое окно. Снимки остались в ленте.",
        "Paste stopped because focus switched to another window. The shots are still in the strip.");
    public static string PasteStoppedClipboard => T(
        "Буфер обмена занят другой программой. Снимки остались в ленте — можно повторить попытку.",
        "Another program is using the clipboard. The shots are still in the strip — try again.");
    public static string PasteConsoleElevated => T(
        "Эта консоль запущена от администратора. Клик по уведомлению перезапустит ScreenChick с такими же правами.",
        "This console runs as administrator. Click to restart ScreenChick with the same rights.");
    public static string PasteConsoleUnavailable => T(
        "Не удалось вставить в эту консоль. Снимки остались в ленте.",
        "Couldn't paste into this console. The shots are still in the strip.");
    public static string MenuElevate => T("Перезапустить от администратора", "Restart as administrator");
    public static string TrayElevated => T("ScreenChick (администратор)", "ScreenChick (administrator)");
    public static string RestartLosesShots(int n) => T(
        $"После перезапуска лента станет пустой, а в ней {Shots(n)}. Перезапустить?",
        $"The strip will be empty after a restart, and it has {Shots(n)}. Restart?");
    public static string PasteFilesFailed => T(
        "Не удалось записать временные файлы для консоли. Стоит проверить свободное место на диске.",
        "Couldn't write the temporary files for the console. Check available disk space.");
    public static string SavedShots(int n) => T(
        $"Сохранено: {Shots(n)}. Клик по уведомлению откроет папку.",
        $"Saved {Shots(n)}. Click to open the folder.");
    public static string SavedTo(string path) => T($"Сохранено: {path}", $"Saved: {path}");
    public static string SaveFailed(string path) => T(
        $"Не удалось сохранить: {path}. Стоит выбрать другое место.",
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
    public static string StripCollage => T("Собрать на холсте", "Assemble on canvas");
    public static string StripCollageTip => T(
        "Собрать несколько снимков из ленты в один на общем холсте",
        "Combine several shots from the strip onto one canvas");
    public static string StripPasteArmed => T("Вставить · Ctrl+V", "Paste · Ctrl+V");
    public static string StripPaste => T("Вставить", "Paste");
    public static string StripTerminal => T("В консоль", "To console");
    public static string StripTerminalTip => T(
        "Вставить в консоль, которую Ctrl+V сам не распознаёт (например, внутри VS Code). Сначала нужно поставить туда курсор",
        "Paste into a console Ctrl+V doesn't recognize, such as inside VS Code. Place the cursor there first");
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
        "Обвести область или поставить точку и добавить текст. Повторное нажатие 1 меняет форму",
        "Outline an area or click a spot to add a note. Press 1 again to change the shape");
    public static string ShapeRectangleTip => T("Прямоугольник. С Shift: квадрат", "Rectangle. Hold Shift for a square");
    public static string ShapeEllipseTip => T("Овал. С Shift: круг", "Oval. Hold Shift for a circle");
    public static string ShapeLassoTip => T(
        "Лассо: точки ставятся кликами, клик по первой точке замыкает область",
        "Lasso: click to place points, then click the first one to close the area");
    public static string LassoHint => T(
        "Клик: точка · первая точка, двойной клик или Enter: замкнуть · Shift: ровная линия · Backspace: убрать точку · Esc: отмена",
        "Click: point · first point, double click or Enter: close · Shift: straight line · Backspace: remove point · Esc: cancel");
    public static string ToolRedact => T("Замазать · 2", "Redact · 2");
    public static string ToolRedactTip => T(
        "Провести по области, которую нужно скрыть. Колесо мыши меняет толщину",
        "Drag over what to hide. The mouse wheel changes the thickness");
    public static string ToolCrop => T("Обрезать · 3", "Crop · 3");
    public static string ToolCropTip => T("Выделить часть снимка, которую оставить", "Select the part of the shot to keep");
    public static string ToolBlur => T("Размыть · 4", "Blur · 4");
    public static string ToolBlurTip => T(
        "Размыть всё, кроме меток. Размытие иногда можно восстановить, поэтому пароли и личные данные лучше замазывать",
        "Blur everything except the marks. Blur can sometimes be undone, so redact passwords and personal data instead");
    public static string BlurLevelTip => T("Сила размытия, регулируется и колесом мыши", "Blur strength, also adjustable with the mouse wheel");
    public static string BlurNeedsMark => T(
        "Нужно обвести область — размоется всё, кроме неё",
        "Outline an area: everything except it will be blurred");
    public static string ToolLine => T("Линия · 5", "Line · 5");
    public static string ToolLineTip => T(
        "Нарисовать линию от руки или прямую. Повторное нажатие 5 меняет режим, колесо мыши меняет толщину",
        "Draw a freehand or straight line. Press 5 again to switch mode, mouse wheel changes thickness");
    public static string LineFreehandTip => T("От руки. С Shift: прямая линия", "Freehand. Hold Shift for a straight line");
    public static string LineStraightTip => T("Прямая линия. С Shift: шаг 45°", "Straight line. Hold Shift for 45° steps");
    public static string ToolArrow => T("Стрелка · 6", "Arrow · 6");
    public static string ToolArrowTip => T(
        "Нарисовать прямую или дугообразную стрелку. Повторное нажатие 6 переключает прямую и дугу",
        "Draw a straight or curved arrow. Press 6 again to toggle straight and curved");
    public static string ArrowStraightTip => T("Прямая стрелка. С Shift: шаг 45°", "Straight arrow. Hold Shift for 45° steps");
    public static string ArrowCurvedTip => T(
        "Дугообразная стрелка: после рисования точки начала, конца и середины можно перетягивать",
        "Curved arrow: after drawing, start, end, and middle dots can be dragged");
    public static string ArrowStyleClassicTip => T("Классическая стрелка", "Classic arrow");
    public static string ArrowStyleOpenTip => T("Тонкая открытая стрелка", "Thin open arrow");
    public static string ArrowStyleDoubleTip => T("Двусторонняя стрелка", "Double-headed arrow");
    public static string ArrowStyleBlockTip => T("Объёмная блочная стрелка", "Block arrow");
    public static string ArrowEditHint => T(
        "Точки начала, конца и изгиба можно перетягивать · следующее рисование или Enter фиксируют стрелку",
        "Start, end, and bend dots can be dragged · drawing again or pressing Enter locks it in");
    public static string ThicknessTip => T("Толщина, регулируется и колесом мыши", "Thickness, also adjustable with the mouse wheel");
    public static string ColorTip => T("Цвет", "Color");
    public static string CustomColorTip => T("Свой цвет (HEX / RGB)", "Custom color (HEX / RGB)");
    public static string ColorPickerTitle => T("Выбор цвета (HEX / RGB)", "Pick color (HEX / RGB)");
    public static string ApplyColor => T("Применить", "Apply");
    public static string ToolSticker => T("Смайлик · 7", "Emoji · 7");
    public static string ToolStickerTip => T(
        "Клик: поставить смайлик (в том числе поверх другого) · перетягивание готового: переместить · колесо: размер · 7: смена набора",
        "Click: stamp emoji (even on top of another) · drag existing: move · wheel: size · 7: switch set");
    public static string StickerCategoryPopular => T("Популярные", "Popular");
    public static string StickerCategoryCute => T("Милые", "Cute");
    public static string StickerCategoryHoliday => T("Новогодние", "Holiday");
    public static string StickerCategoryCustom => T("Свои", "Custom");
    public static string UploadStickerTip => T("Загрузить свой смайлик (PNG, JPG, GIF, WEBP)", "Upload custom emoji (PNG, JPG, GIF, WEBP)");
    public static string CustomStickersEmpty => T("Кнопка + позволяет добавить свои картинки", "Click + to add custom images");
    public static string UploadFontTip => T("Загрузить свой шрифт (TTF, OTF)", "Upload custom font (TTF, OTF)");
    public static string ToolDelete => T("Удалить · 0", "Delete · 0");
    public static string ToolDeleteTip => T(
        "Наведение подсвечивает элемент на снимке, клик удаляет его",
        "Hovering highlights an element on the shot; clicking removes it");
    public static string DockButtonTip => T("Положение панели инструментов", "Toolbar position");
    public static string DockTop => T("Сверху (горизонтально)", "Top (horizontal)");
    public static string DockBottom => T("Снизу (горизонтально)", "Bottom (horizontal)");
    public static string DockLeft => T("Слева (вертикально)", "Left (vertical)");
    public static string DockRight => T("Справа (вертикально)", "Right (vertical)");
    public static string DockSettingLabel => T("Положение панели в редакторе", "Editor toolbar position");
    public static string SoundsLabel => T("Звуки отклика", "Feedback sounds");
    public static string EyedropperTip => T("Пипетка: взять цвет любого пикселя на снимке", "Eyedropper: pick the color of any pixel on the shot");
    public static string RecentColorsLabel => T("Недавние цвета", "Recent colors");
    public static string ToolShape => T("Фигура", "Shape");
    public static string ToolShapeTip => T("Нарисовать геометрическую фигуру (контур или заливка) · с Shift: равные стороны", "Draw a geometric shape (outline or filled) · hold Shift for equal sides");
    public static string ShapeGeoRectTip => T("Прямоугольник", "Rectangle");
    public static string ShapeGeoEllipseTip => T("Овал / круг", "Oval / circle");
    public static string ShapeGeoTriangleTip => T("Треугольник", "Triangle");
    public static string ShapeGeoDiamondTip => T("Ромб", "Diamond");
    public static string ShapeGeoStarTip => T("Звезда", "Star");
    public static string ShapeOutlineMode => T("Контур", "Outline");
    public static string ShapeFilledMode => T("Заливка", "Filled");
    public static string CropEditHint => T(
        "Границы обрезки можно тянуть за точки по краям · центральная ручка (или Ctrl) перемещает область целиком",
        "Drag edge handles to resize the crop · drag the center handle (or hold Ctrl) to move it");
    public static string CustomAssetsLabel => T("Свои смайлики и шрифты", "Custom emojis & fonts");
    public static string CustomAssetsSummary(int stickers, int fonts) => T(
        $"Загружено: смайликов — {stickers}, шрифтов — {fonts}.",
        $"Imported: {stickers} emojis, {fonts} fonts.");
    public static string AddStickerButton => T("+ Смайлик", "+ Emoji");
    public static string AddFontButton => T("+ Шрифт", "+ Font");
    public static string OpenStickersFolder => T("Папка смайликов", "Emojis folder");
    public static string OpenFontsFolder => T("Папка шрифтов", "Fonts folder");
    public static string StickerSizeTip => T("Размер смайлика, регулируется и колесом мыши", "Emoji size, also adjustable with the mouse wheel");
    public static string ToolText => T("Текст · 8", "Text · 8");
    public static string ToolTextTip => T(
        "Клик по снимку: написать текст · клик по готовому: править · перетягивание готового: переместить · колесо: размер",
        "Click shot: type text · click existing: edit · drag existing: move · wheel: size");
    public static string TextPlaceholder => T("Текст…", "Text…");
    public static string TextHint => T("Enter: готово · Shift+Enter: новая строка · Esc: отмена", "Enter: apply · Shift+Enter: new line · Esc: cancel");
    public static string TextSizeTip => T("Размер шрифта, регулируется и колесом мыши", "Font size, also adjustable with the mouse wheel");
    public static string TextBoldTip => T("Жирный шрифт", "Bold");
    public static string FontSans => T("Обычный", "Sans");
    public static string FontSerif => T("С засечками", "Serif");
    public static string FontMono => T("Моно", "Mono");
    public static string FontHandwriting => T("Рукописный", "Hand");
    public static string FontDisplay => T("Плакатный", "Impact");
    public static string ToolWatermark => T("Вотермарка · 9", "Watermark · 9");
    public static string ToolWatermarkTip => T(
        "Ввод текста и выбор способа наложения вотермарки · колесо мыши меняет размер",
        "Enter text and choose a watermark layout · mouse wheel changes size");
    public static string WatermarkTextPlaceholder => T("Текст вотермарки…", "Watermark text…");
    public static string WatermarkSingle => T("Штамп", "Stamp");
    public static string WatermarkSingleTip => T("Одинарная вотермарка: клик ставит в любое место (перетягивание перемещает)", "Single watermark: click anywhere to place (drag existing to move)");
    public static string WatermarkBand => T("Полоса", "Band");
    public static string WatermarkBandTip => T("Цикличная полоса: клик ставит на выбранной высоте (перетягивание сдвигает)", "Repeating band: click at any height (drag existing to move)");
    public static string WatermarkHorizontal => T("Сетка ≡", "Rows ≡");
    public static string WatermarkHorizontalTip => T("Цикличные горизонтальные полосы по всему снимку", "Repeating horizontal rows across the shot");
    public static string WatermarkDiagonal => T("Под 45°", "45° Grid");
    public static string WatermarkDiagonalTip => T("Цикличные полосы под наклоном 45° по всему снимку", "Repeating 45° diagonal rows across the shot");
    public static string WatermarkBlurred => T("С размытием", "Blur strips");
    public static string WatermarkBlurredTip => T("Включить размытие чередующихся полос для сетки или 45° (усложняет удаление вотермарки)", "Toggle alternating blurred strips for horizontal or 45° watermark grids");
    public static string WatermarkClear => T("Убрать сетку", "Clear grid");
    public static string WatermarkFrameNoneTip => T("Просто текст", "Plain text");
    public static string WatermarkFrameCircleTip => T("Текст в круге", "Text in a circle");
    public static string WatermarkFrameTriangleTip => T("Текст в треугольнике", "Text in a triangle");
    public static string WatermarkFrameSquareTip => T("Текст в квадрате", "Text in a square");
    public static string WatermarkOpacityTip => T("Прозрачность вотермарки", "Watermark opacity");
    public static string WatermarkNeedText => T("Сначала нужно ввести текст вотермарки в поле на панели", "Enter watermark text in the toolbar first");
    public static string BrushSizeTip => T("Толщина замазки, регулируется и колесом мыши", "Redaction thickness, also adjustable with the mouse wheel");

    // Collage builder
    public static string CollageTitle => T("ScreenChick: сборка на холсте", "ScreenChick: canvas assembly");
    public static string CollagePickTitle => T("Выбор снимков для сборки", "Select shots to assemble");
    public static string CollagePickHint => T("Отмеченные снимки попадут на общий холст (нужно минимум 2)", "Checked shots will be placed on the canvas (at least 2 required)");
    public static string CollageNext => T("Открыть холст →", "Open canvas →");
    public static string CollageBack => T("← Выбор снимков", "← Pick shots");
    public static string CollageFinish => T("Открыть в редакторе →", "Open in editor →");
    public static string CollageLayoutLabel => T("Шаблон", "Layout");
    public static string CollageLayoutRow => T("В ряд", "Row");
    public static string CollageLayoutColumn => T("Столбец", "Column");
    public static string CollageLayoutGrid => T("Сетка", "Grid");
    public static string CollageLayoutHeroLeft => T("Главный слева", "Hero left");
    public static string CollageLayoutHeroTop => T("Главный сверху", "Hero top");
    public static string CollageLayoutCascade => T("Каскад", "Cascade");
    public static string CollageBgLabel => T("Фон", "Background");
    public static string CollageBgSolid => T("Цвет", "Solid");
    public static string CollageBgTransparent => T("Прозрачный", "Transparent");
    public static string CollageBgTransparentTip => T(
        "Прозрачный фон сохраняется в PNG-файлах; некоторые чаты при Ctrl+V могут заливать его своим фоном",
        "Transparency is preserved in PNG files; some chats may fill it with a solid color on Ctrl+V");
    public static string CollageBgBrand => T("Стиль ScreenChick", "ScreenChick style");
    public static string CollageBgHoliday => T("Новогодний", "Holiday");
    public static string CollageGapLabel => T("Отступ", "Gap");
    public static string CollageRadiusLabel => T("Углы", "Corners");
    public static string CollageShadowLabel => T("Тень", "Shadow");
    public static string CollageFitCanvas => T("Подогнать холст", "Fit canvas");
    public static string CollageCanvasHint => T(
        "Перетаскивание: переместить снимок · жёлтый угол или колесо: размер · клик: на передний план",
        "Drag: move shot · yellow corner or wheel: resize · click: bring to front");

    public static string StickerName(StickerKind kind) => kind switch
    {
        StickerKind.DuckLogo => T("Утёнок ScreenChick", "ScreenChick duckling"),
        StickerKind.Smile => T("Улыбка", "Smile"),
        StickerKind.Laugh => T("Смех до слёз", "Tears of joy"),
        StickerKind.ThumbsUp => T("Класс", "Thumbs up"),
        StickerKind.Fire => T("Огонь", "Fire"),
        StickerKind.Check => T("Готово", "Check mark"),
        StickerKind.Cross => T("Крестик", "Cross mark"),
        StickerKind.Warning => T("Внимание", "Warning"),
        StickerKind.Idea => T("Идея", "Idea"),
        StickerKind.Blush => T("Смущение", "Blush"),
        StickerKind.HeartEyes => T("Влюблённый", "Heart eyes"),
        StickerKind.Cat => T("Котик", "Cat"),
        StickerKind.Paw => T("Лапка", "Paw"),
        StickerKind.Sparkles => T("Искорки", "Sparkles"),
        StickerKind.Heart => T("Сердечко", "Heart"),
        StickerKind.DuckHeart => T("Утёнок с сердечком", "Duckling with heart"),
        StickerKind.SantaDuck => T("Новогодний утёнок", "Santa duckling"),
        StickerKind.Tree => T("Новогодняя ёлка", "Christmas tree"),
        StickerKind.Snowman => T("Снеговик", "Snowman"),
        StickerKind.Gift => T("Подарок", "Gift"),
        StickerKind.Snowflake => T("Снежинка", "Snowflake"),
        StickerKind.SantaHat => T("Шапка Санты", "Santa hat"),
        StickerKind.Bell => T("Колокольчик", "Jingle bell"),
        StickerKind.Tinsel => T("Мишура (стыкуется в ленту)", "Tinsel (chains together)"),
        StickerKind.Garland => T("Гирлянда (стыкуется в ленту)", "Garland (chains together)"),
        _ => T("Смайлик", "Emoji"),
    };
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
        "Правки пропадут. Повторное нажатие Esc закроет редактор без сохранения",
        "Edits will be lost. Press Esc again to exit without saving");

    // Settings
    public static string SettingsTitle => T("ScreenChick: настройки", "ScreenChick: settings");
    public static string SettingsSectionGeneral => T("Интерфейс и клавиша", "Interface & shortcut");
    public static string SettingsSectionCapture => T("Вставка и файлы", "Paste & files");
    public static string SettingsSubtitle => T("Быстрые скриншоты с метками и заметками", "Quick annotated screenshots");
    public static string LanguageLabel => T("Язык интерфейса", "Interface language");
    public static string LanguageAuto => T("Как в системе", "System default");
    public static string HotkeyLabel => T("Клавиша снимка", "Capture key");
    public static string HotkeyChange => T("Изменить", "Change");
    public static string HotkeyRecording => T("Ожидание клавиши… (Esc: отмена)", "Press a key… (Esc: cancel)");
    public static string DelayLabel => T("Пауза между картинками при вставке", "Pause between images when pasting");
    public static string DelayHint => T(
        "Следует увеличить, если чат не успевает принять все снимки.",
        "Increase if the chat doesn't accept all images in time.");
    public static string Milliseconds(int n) => T($"{n} мс", $"{n} ms");
    public static string SaveFolderLabel => T("Папка по умолчанию при сохранении", "Default save folder");
    public static string TempLabel => T("Временные файлы", "Temporary files");
    public static string TempHint => T(
        "Консоль принимает только текст, поэтому при вставке в неё снимки ненадолго записываются на диск. " +
        "Через сутки они удаляются автоматически, а эта кнопка удаляет их сразу. Сохранённые на диск снимки и снимки в ленте останутся.",
        "A console only accepts text, so shots pasted into one are briefly written to disk. " +
        "They are deleted automatically after a day; this button removes them right away. Saved files and shots in the strip remain.");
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
        "Программа обращается к GitHub только по нажатию этой кнопки или при включённой проверке при запуске. Личные данные не отправляются.",
        "The app contacts GitHub only when this button is pressed or if startup checks are enabled. No personal data is sent.");
    public static string UpdateOnStart => T("Проверять обновления при запуске", "Check for updates at start");
    public static string UpdateNotice(Version version) => T(
        $"Вышла версия {version}. Клик по уведомлению откроет подробности и обновление.",
        $"Version {version} is out. Click to see details and update.");
    public static string UpdateCheck => T("Проверить обновления", "Check for updates");
    public static string UpdatePage => T("Что нового", "What's new");
    public static string UpdateChecking => T("Проверка…", "Checking…");
    public static string UpdateDownloading => T("Скачивание…", "Downloading…");
    public static string UpdateDownloaded => T("Скачано и проверено.", "Downloaded and checked.");
    public static string UpdateCurrent(Version version) => T($"Установлена версия {version}.", $"Version {version} is installed.");
    public static string UpdateLatest(Version version) => T(
        $"Установлена последняя версия, {version}.",
        $"Latest version {version} is installed.");
    public static string UpdateAvailable(Version version, Version current) => T(
        $"Вышла версия {version}, а установлена {current}. Программа скачает её, закроется, обновится и запустится снова.",
        $"Version {version} is out, and {current} is installed. The app will download it, close, update and start again.");
    public static string UpdateInstall(Version version) => T($"Обновить до {version}", $"Update to {version}");
    public static string UpdateByHand(Version version) => T(
        $"Вышла версия {version}. Эта копия не обновляется автоматически — новую версию можно скачать со страницы релиза.",
        $"Version {version} is out. This copy can't update itself — download the new one from the release page.");
    public static string UpdateUnreachable => T(
        "Не удалось узнать последнюю версию. Стоит проверить подключение к интернету и повторить попытку.",
        "Couldn't check the latest version. Check the internet connection and try again.");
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
        "Нужно только для работы в консоли или программах, запущенных от администратора. Windows будет запрашивать подтверждение " +
        "при каждом запуске ScreenChick; при отказе программа запустится с обычными правами.",
        "Needed only for working with consoles or programs running as administrator. Windows will ask to confirm " +
        "every time ScreenChick starts; if declined, the app starts with ordinary rights.");
    public static string AutostartLabel => T("Запускать вместе с Windows", "Start with Windows");
    public static string Save => T("Сохранить", "Save");
    public static string Cancel => T("Отмена", "Cancel");
}
