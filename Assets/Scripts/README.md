# Сборка «Цифровые деревья» в Unity

Документ самодостаточен: код читать не нужно. Спека (`Project Description.md`) задаёт, что должно получиться, этот файл задаёт, как собрать сцену. Скриптов в проекте 48: 21 в `Assets/Scripts/Sim` (чистый C#, без UnityEngine) и 27 в `Assets/Scripts/Unity`.

## 0. Версии и шаблон

- **Unity:** 2022.3 LTS или любой Unity 6 (6000.x). Проверялось по API, сборки не было.
- **Шаблон в Unity Hub:** «2D (Built-In Render Pipeline)». В 2022.3 он называется просто «2D». URP не нужен: весь интерфейс рисуется в Screen Space - Overlay.
- **Пакеты:** только входящие в шаблон. TextMeshPro входит в `com.unity.ugui`. Input System package не нужен.
- **Название проекта:** `DigitalTrees`.

## 1. Настройки проекта

1. **Edit > Project Settings > Player:**
   - Company Name = `DigitalTrees`, Product Name = `DigitalTrees`. От них зависит папка файлов (раздел 16).
   - Resolution and Presentation: Run In Background включить, Fullscreen Window, Resizable Window включить.
   - Other Settings > Active Input Handling = **Both** (или Input Manager (Old)). Скрипты используют `UnityEngine.Input`. Unity предложит перезапуск редактора, согласитесь.
   - Other Settings > Api Compatibility Level: оставьте `.NET Standard 2.1`. Если компилятор ругается на `System.Diagnostics.Process`, поставьте `.NET Framework`.
2. **Window > TextMeshPro > Import TMP Essential Resources > Import.** Без этого нельзя создать TMP-объекты.
3. **Main Camera:** Clear Flags = Solid Color, Background = `#0B1220`. Камеру не удаляйте.
4. **Папки в Project** (правый клик > Create > Folder):
   - `Assets/Scripts/Sim`
   - `Assets/Scripts/Unity`
   - `Assets/Resources` (код её не читает, оставлена под будущее)
   - `Assets/Prefabs`
   - `Assets/Fonts`
   - `SavedGenoms` в корне проекта, рядом с `Assets` (создаётся в проводнике). Код её не использует, там удобно хранить копии геномов; чтобы загрузить такой файл в игру, скопируйте его в папку из раздела 16.
5. Разложите 21 файл из частей 1–2 в `Assets/Scripts/Sim`, 27 файлов из частей 3–5 в `Assets/Scripts/Unity`, по путям из карты файлов в конце ответа. Дождитесь компиляции: Console должна быть без красных ошибок.

## 2. Шрифты (обязательно: кириллица)

Встроенный шрифт TMP кириллицы не содержит, без этого шага весь текст станет квадратами.

1. Скачайте два шрифта с кириллицей и положите `.ttf` в `Assets/Fonts`. Подойдут Roboto (Sans) и JetBrains Mono (Mono), оба свободные. Можно и DejaVu Sans + DejaVu Sans Mono.
2. Правый клик по каждому `.ttf` > Create > TextMeshPro > Font Asset. Получатся динамические ассеты. Назовите их **UI-Sans** и **UI-Mono**.
3. В инспекторе каждого ассета: Atlas Population Mode = Dynamic, включить Multi Atlas Textures. Остальное по умолчанию. Нужные символы (`• · × « » … —`) догружаются автоматически.
4. Edit > Project Settings > TextMeshPro > Settings > Default Font Asset = **UI-Sans**.
5. В таблицах ниже шрифт обозначен: **S** = UI-Sans (названия, подписи), **M** = UI-Mono (все числа, таблицы, пути). Если не указано иное, размер 12, цвет `#E5E7EB`.

## 3. Условные обозначения и рецепты

**Цвета.** Панель `#0F172A`. Кнопка и поле `#1E293B`. Фон карты `#0B1220`. Текст `#E5E7EB`. Тусклый текст `#94A3B8`. Акцент `#7DD3FC`. Предупреждение `#FBBF24`. Ошибка `#F87171`. Рамка `#334155`.

**Сокращения.**
- `VLG` и `HLG` это Vertical и Horizontal Layout Group.
- `Ctrl` это Control Child Size, `Exp` это Child Force Expand. Запись `Ctrl W✓H✓` значит, что включены оба.
- `LE` это Layout Element. `pw`, `ph` это Preferred Width и Height, `fw`, `fh` это Flexible Width и Height.
- `Stretch` значит anchors (0,0)-(1,1) и все offsets 0.
- `CSF` это Content Size Fitter.
- `RT` это RectTransform.

**Рецепты (создавать через правый клик в Hierarchy > UI).**
- **BTN:** Button - TextMeshPro. Image Color `#1E293B`. Navigation = **None**. У дочернего TMP: шрифт S, размер 12, Alignment Center, **Raycast Target выкл**, Wrapping выкл. Текст задаётся в таблицах.
- **TXT:** Text - TextMeshPro. Raycast Target **выкл**, если не сказано иное. Шрифт и размер из таблицы.
- **INP:** Input Field - TextMeshPro. Image Color `#1E293B`, Navigation = None, Line Type = Single Line. У Text: шрифт M, размер 12, Margins по 4. Текст Placeholder очистить, если не задан.
- **SLD:** Slider. Background `#1E293B`, Fill `#7DD3FC`, Handle белый, Navigation = None.
- **TGL:** Toggle - TextMeshPro. Navigation = None, Background `#1E293B`, Checkmark `#7DD3FC`.
- **SCR:** Scroll View. Удалить Horizontal Scrollbar, снять Horizontal, Movement Type = Clamped, Scroll Sensitivity 20, Vertical Scrollbar Visibility = Auto Hide And Expand Viewport. Image самого Scroll View сделать прозрачным (альфа 0). У **Content**: anchors top-stretch (0,1)-(1,1), Pivot (0.5, 1), VLG и CSF (Vertical = Preferred Size, Horizontal = Unconstrained), если не сказано иное.
- **PANEL:** Create Empty + Image с цветом из таблицы.

**Главное правило.** Любой Graphic, лежащий поверх карты или кнопки, должен иметь Raycast Target выкл, если он не кликабельный. Иначе клики и тултипы пропадут.

## 4. Каркас сцены

Целевая иерархия. Порядок братьев важен: чем ниже, тем выше слой.

- `Main Camera`
- `EventSystem` (создаётся с Canvas; оставьте **Standalone Input Module**. Если Unity предлагает «Replace with InputSystemUIInputModule», не соглашайтесь)
- `Systems` (пустой объект вне Canvas)
- `Canvas`
  - `Root`
    - `TopBar`
    - `Body`
      - `LeftColumn`
        - `MapView`
        - `StatusBar`
      - `SidePanel`
        - `TabStrip`
        - `Content` > `PageParams`, `PageStats`, `PageInspector`
  - `ToastRoot` > `ToastPanel`
  - `RestartDialog`, `SaveGenomeDialog`, `LoadGenomeDialog`, `HelpDialog` (контейнеры, у каждого дочерний `Window`)
  - `Tooltip` (**последний** ребёнок Canvas)

**Canvas.** Render Mode = Screen Space - Overlay, Pixel Perfect выкл. Компоненты: Canvas Scaler, **DpiScaler**, Graphic Raycaster. Canvas Scaler: UI Scale Mode = Constant Pixel Size (DpiScaler сам выставляет коэффициент по DPI и высоте экрана).

**Root.** Stretch. Image `#0B1220`. VLG: Ctrl W✓H✓, Exp W✓H✗, spacing 0, padding 0.
- `TopBar`: LE ph 48.
- `Body`: LE fh 1. HLG: Ctrl W✓H✓, Exp W✗H✓, spacing 0.

**LeftColumn.** LE fw 1. VLG: Ctrl W✓H✓, Exp W✓H✗, spacing 0.
- `MapView`: LE fh 1.
- `StatusBar`: LE ph 28.

**SidePanel.** LE: pw 380, min width 380. Image `#0F172A`. HLG: Ctrl W✓H✓, Exp W✗H✓, spacing 0. Остальное в разделе 9.

## 5. Верхняя панель (48 px)

Объект `TopBar`: Image `#0F172A`. HLG: padding 8/8/8/8, spacing 8, Ctrl W✓H✓, Exp W✗H✗, Child Alignment = Middle Left. Скрипт **TopBar** на этом же объекте. Дочерние по порядку:

| Объект | Рецепт | LE | Содержимое |
| --- | --- | --- | --- |
| `BtnRestartNew` | BTN | pw 40 | текст `R*` |
| `BtnRestartSame` | BTN | pw 40 | текст `R` |
| `BtnStep` | BTN | pw 40 | текст `>|` |
| `BtnPlay` | BTN | pw 40 | текст `\|\|` (скрипт переключает на `>` при паузе) |
| `TickText` | TXT, M 14 | pw 150 | `тик 0`, Alignment Left, Wrapping выкл |
| `SpeedLabel` | TXT, S 12, цвет `#94A3B8` | pw 70 | `скорость` |
| `SpeedSlider` | SLD | pw 220 | Min/Max/Whole Numbers оставить как есть, скрипт переопределит |
| `SpeedInput` | INP | pw 70 | Content Type любой, скрипт выставит Integer |
| `Spacer` | Create Empty | fw 1 | пустой |
| `FpsText` | TXT, M 12 | pw 80 | `FPS 0`, Alignment Right |

**Поля TopBar:**
- `runner` ← `Systems` (SimRunner)
- `restartDialog` ← `RestartDialog` (контейнер, компонент RestartDialog)
- `restartNewButton` ← `BtnRestartNew`
- `restartSameButton` ← `BtnRestartSame`
- `stepButton` ← `BtnStep`
- `playButton` ← `BtnPlay`
- `playImage` ← Image на `BtnPlay`
- `playLabel` ← дочерний TMP у `BtnPlay`
- `tickText` ← `TickText`
- `fpsText` ← `FpsText`
- `speedSlider` ← `SpeedSlider`
- `speedInput` ← `SpeedInput`

On Click в инспекторе **не заполнять**: обработчики вешаются из кода.

## 6. Карта

Объект `MapView`:
- Компоненты по порядку: **Raw Image**, **MapRenderer**, **MapCamera**.
- RawImage: Texture пусто (скрипт назначит), Color белый, **Raycast Target включить**.
- Дочерние:

| Объект | Параметры |
| --- | --- |
| `ZoomLabel` (TXT, M 11) | anchors bottom-right (1,0), Pivot (1,0), Pos (-8, 6), Size 220×18, Alignment Right, Raycast **выкл** |
| `BtnFit` (BTN) | anchors top-right (1,1), Pivot (1,1), Pos (-8,-8), Size 44×24, текст `fit`. Оставьте активным, скрипт спрячет сам |

**Поля MapRenderer:** `target` ← Raw Image на `MapView`.

**Поля MapCamera:**
- `runner` ← `Systems`
- `map` ← MapRenderer на `MapView`
- `view` ← Raw Image на `MapView`
- `canvas` ← корневой `Canvas`
- `zoomLabel` ← `ZoomLabel`
- `fitButton` ← `BtnFit`

## 7. Статус-строка и легенда (28 px)

Объект `StatusBar`: Image `#0F172A`, скрипт **StatusBar**. HLG: padding 10/10/0/0, spacing 10, Ctrl W✓H✓, Exp W✗H✓, Child Alignment = Middle Left. Дочерние по порядку:

| Объект | Параметры |
| --- | --- |
| `Legend` | Create Empty + HLG (spacing 12, Ctrl W✓H✓, Exp W✗H✗, Middle Left). Дочерних не создавать: пять элементов (воздух, земля, почка, ствол, семя) скрипт добавит сам |
| `Dot` | Image, Sprite = встроенный Knob (круг), LE pw 10 ph 10, Raycast выкл |
| `StatusText` | TXT, M 11, **Rich Text включить**, Wrapping выкл, Overflow = Ellipsis, LE fw 1 |

**Поля StatusBar:** `runner` ← `Systems`, `dot` ← `Dot`, `text` ← `StatusText`, `legendRoot` ← `Legend`.

## 8. Правая панель: вкладки и сворачивание

`SidePanel` (см. раздел 4) получает скрипт **SidePanel**. Дочерние:

| Объект | Параметры |
| --- | --- |
| `TabStrip` | Image `#0B1220`, LE pw 48, VLG: padding 4/4/6/4, spacing 4, Ctrl W✓H✓, Exp W✗H✗, Upper Center |
| `Content` | пустой RT, LE fw 1, без layout-группы |

Внутри `TabStrip` четыре BTN, каждая LE pw 40 ph 40:

| Объект | Текст (шрифт S, размер 16) |
| --- | --- |
| `TabBtn_Params` | `П` |
| `TabBtn_Stats` | `С` |
| `TabBtn_Inspector` | `И` |
| `Chevron` | `»` (ph 28) |

Внутри `Content` три страницы: `PageParams`, `PageStats`, `PageInspector`. Каждая Stretch, без Image. Скрипт переключает их через SetActive.

**Поля SidePanel:**
- `panelLayout` ← LE на самом `SidePanel`
- `content` ← `Content`
- `pages` (размер 3) ← `PageParams`, `PageStats`, `PageInspector` (именно в этом порядке)
- `tabButtons` (3) ← три кнопки вкладок
- `tabImages` (3) ← Image этих кнопок
- `tabLabels` (3) ← TMP этих кнопок
- `chevronButton` ← `Chevron`
- `chevronLabel` ← TMP на `Chevron`
- `expandedWidth` 380, `collapsedWidth` 48

## 9. Вкладка «Параметры»

### 9.1 Префаб ParamRow (`Assets/Prefabs/ParamRow.prefab`)

Соберите в сцене временный объект, затем перетащите в `Assets/Prefabs` и удалите из сцены.

Корень `ParamRow`: LE ph 28. HLG: padding 8/4/2/2, spacing 6, Ctrl W✓H✓, Exp W✗H✓, Middle Left. Скрипт **ParamRow**. Дочерние:

| Объект | Параметры |
| --- | --- |
| `PendingMark` | Image `#FBBF24`; LE **Ignore Layout** включить; anchors (0,0)-(0,1), Pivot (0,0.5), Width 3, offsets 0 |
| `Name` | TXT, S 12, Wrapping выкл, Overflow = Ellipsis, LE fw 1. **Raycast Target включить** (тултип) |
| `Input` | INP, шрифт M 12, LE pw 96 |
| `Toggle` | TGL без дочернего Label (удалить), LE pw 96, Background: anchors middle-left, Pivot (0,0.5), Size 20×20, Pos (0,0) |
| `Badge` | Image, LE pw 20 ph 20; дочерний TXT M 12 жирный, Alignment Center, текст `Л` |

**Поля ParamRow:**
- `nameLabel` ← `Name`
- `badgeLabel` ← TMP в `Badge`
- `badgeImage` ← Image на `Badge`
- `inputBackground` ← Image на `Input`
- `input` ← `Input`
- `toggle` ← `Toggle`
- `pendingMark` ← `PendingMark`

### 9.2 Префаб ParamSection (`Assets/Prefabs/ParamSection.prefab`)

Корень `ParamSection`: VLG spacing 2, Ctrl W✓H✓, Exp W✓H✗. Скрипт **ParamSection**. Дочерние:
- **`Header`**: BTN, LE ph 26. Внутри два TXT:
  - `Title`: S 12 жирный, Alignment Left, Stretch с Left 8.
  - `Chevron`: M 12, anchors right-stretch, Width 16, Pos X -8.
  
  Оба с Raycast выкл.
- **`Body`**: пустой RT. VLG: padding 4/0/2/6, spacing 2, Ctrl W✓H✓, Exp W✓H✗. Внутри `ResetButton`: BTN, LE ph 24, текст размера 11. На нём компонент **ConfirmButton** (`label` ← TMP кнопки, `idleText` = `Сбросить секцию`, `armedText` = `Нажмите ещё раз`).

**Поля ParamSection:**
- `header` ← кнопка `Header`
- `title` ← `Title`
- `chevron` ← `Chevron`
- `content` ← `Body`
- `resetButton` ← ConfirmButton на `ResetButton`

### 9.3 Страница `PageParams`

Скрипт **ParamsTab** на `PageParams`. VLG: padding 6/6/6/6, spacing 6, Ctrl W✓H✓, Exp W✓H✗. Дочерние:
- **`ParamsScroll`**: SCR, LE fh 1. Секции и строки создаются в `Content` во время Play, вручную их добавлять не надо.
- **`PendingBanner`**: Image `#3B2F0B`, LE ph 28, внутри TXT (S 11, цвет `#FBBF24`, Wrapping включить): `Есть изменённые поля П: применятся при перезапуске`. **Оставьте объект неактивным** (галочка в инспекторе снята).
- **`ResetAllButton`**: BTN, LE ph 28, компонент **ConfirmButton** (`label` ← TMP кнопки, `idleText` = `Сбросить всё к умолчанию`, `armedText` = `Нажмите ещё раз`).

**Поля ParamsTab:**
- `runner` ← `Systems`
- `toaster` ← `ToastRoot`
- `sectionPrefab` ← префаб `ParamSection` (из папки Prefabs, не из сцены)
- `rowPrefab` ← префаб `ParamRow`
- `contentRoot` ← `Content` у `ParamsScroll`
- `pendingBanner` ← `PendingBanner`
- `resetAllButton` ← ConfirmButton на `ResetAllButton`

Что строится автоматически: 7 секций (Мир, Свет и содержание, Рост и жизнь, Условия и команды, Seed, Мутации, Скорость) и по строке на параметр. Бейдж Л зелёный, П янтарный. Диапазон и раздел спеки показаны в тултипе.

## 10. Вкладка «Статистика»

Скрипт **StatsTab** на `PageStats`. Внутри `StatsScroll` (SCR, Stretch). У его **Content**: VLG padding 8/8/8/8, spacing 6, Ctrl W✓H✓, Exp W✓H✗. Дочерние Content:

| Объект | Параметры |
| --- | --- |
| `Hdr1`, `Hdr2`, `Hdr3` | TXT, S 12 жирный, цвет `#94A3B8`, LE ph 18. Тексты: `Сводка`, `Распределение возрастов`, `Время по фазам тика` |
| `Summary` | TXT, M 12, Alignment Top Left, **Wrapping выкл**, Overflow = Overflow, Rich Text включить |
| `AgeBars` | Create Empty + VLG (spacing 1, Ctrl W✓H✓, Exp W✓H✗) + CSF (Vertical = Preferred) + **MiniBars** |
| `PhaseBars` | то же, что `AgeBars` |

Порядок: Hdr1, Summary, Hdr2, AgeBars, Hdr3, PhaseBars.

**Поля MiniBars** (на обоих): `fontSource` ← `Summary` (не потомок самих полос), `rowHeight` 14, `labelWidth` 100, `valueWidth` 40.

**Поля StatsTab:** `runner` ← `Systems`, `summary` ← `Summary`, `ageBars` ← MiniBars на `AgeBars`, `phaseBars` ← MiniBars на `PhaseBars`, `charWidthEm` 0.6.

## 11. Вкладка «Инспектор»

Корень страницы `PageInspector`: VLG padding 8/8/8/8, spacing 6, Ctrl W✓H✓, Exp W✓H✗, Upper Left. **Скрипт InspectorTab здесь не вешать:** он на `Systems` (раздел 14), потому что должен работать при скрытой вкладке. Дочерние:

- **`Placeholder`**: TXT, S 12, цвет `#94A3B8`, текст `Кликните по клетке карты`.
- **`Card`**: Create Empty + VLG (spacing 6, Ctrl W✓H✓, Exp W✓H✗). **Оставьте неактивной.** Внутри:

| Объект | Параметры |
| --- | --- |
| `Header` | HLG (spacing 6, Ctrl W✓H✓, Exp W✗H✗, Middle Left), LE ph 20. Внутри `KindDot` (Image, LE pw 10 ph 10, Sprite Knob, Raycast выкл) и `Title` (TXT, M 13 жирный, Wrapping выкл, Overflow = Ellipsis, LE fw 1) |
| `Info` | TXT, M 12, **Wrapping включить**, LE min height 64 |
| `GenomeTable` | TXT, M 12, Alignment Top Left, **Wrapping выкл**, Overflow = Overflow, Rich Text включить. На этом же объекте компонент **GenomeTableView** (`text` ← его же TMP, `charWidthEm` 0.6) |
| `GenomeActions` | HLG (spacing 6, Ctrl W✓H✓, Exp W✓H✓), LE ph 30. Внутри `SaveButton` (BTN, текст `Сохранить геном…`, размер 11) и `CopyButton` (BTN, текст `Скопировать в буфер`, размер 11) |
| `EmptyActions` | VLG (spacing 6, Ctrl W✓H✓, Exp W✓H✗) |

Внутри `EmptyActions`:
- **`EnergyRow`**: HLG (spacing 6, Ctrl W✓H✓, Exp W✗H✓), LE ph 28. Содержит `EnergyLabel` (TXT S 12, текст `Энергия`, LE pw 70) и `EnergyInput` (INP, M 12, Content Type Standard, LE fw 1).
- **`LoadButton`**: BTN, LE ph 28, текст `Загрузить геном…`.
- **`RandomButton`**: BTN, LE ph 28, текст `Случайный геном`.
- **`PickedLabel`**: TXT, S 12, цвет `#94A3B8`, LE ph 18, текст `геном не выбран`.
- **`CreateButton`**: BTN, LE ph 30, текст `Создать Seed здесь`.

Активность `GenomeActions` и `EmptyActions` задаёт скрипт при первом выборе клетки.

## 12. Уведомление и тултип

**ToastRoot** (дочерний Canvas, скрипт **Toaster**): anchors bottom-left (0,0), Pivot (0,0), Pos (12, 36), Size 520×26. Оставьте активным. Дочерний `ToastPanel`: Stretch, Image (цвет задаёт скрипт, Raycast включить), компонент Button (Transition = None, Target Graphic = Image панели). Внутри `ToastLabel`: TXT, S 12, Stretch с offsets L/R 8, Alignment Middle Left, Raycast выкл.

**Поля Toaster:** `panel` ← `ToastPanel`, `background` ← Image на `ToastPanel`, `label` ← `ToastLabel`, `dismiss` ← Button на `ToastPanel`.

**Tooltip** (последний ребёнок Canvas, скрипт **TooltipView**, компонент Canvas Group автоматически):
- RT: anchors (0,0)-(0,0), Pivot (0,1), Size 260×30.
- Image `#0B1220` (альфа 240), Raycast **выкл**, плюс компонент Outline `#334155`.
- HLG: padding 6/6/4/4, Ctrl W✓H✓, Exp W✓H✓.
- **Content Size Fitter**: Horizontal = Unconstrained, Vertical = Preferred Size.
- Дочерний `TooltipLabel`: TXT, S 11, **Wrapping включить**, Raycast выкл.
- **Поле TooltipView:** `label` ← `TooltipLabel`. Объект оставьте активным (скрытие идёт через Canvas Group).

## 13. Диалоги

Общая схема для каждого из четырёх. Контейнер (`RestartDialog` и т.д.) это пустой RT со Stretch **без Image**, на нём скрипт диалога. Внутри `Window` с Image `#0F172A`, компонентом Outline `#334155`, anchors по центру (0.5,0.5), Pivot (0.5,0.5), VLG padding 12/12/12/12, spacing 8, Ctrl W✓H✓, Exp W✓H✗. Скрипт сам прячет `Window` при старте. Поле `window` в каждом диалоге ← его `Window`. Диалоги не затемняют экран и не останавливают симуляцию. Открыт максимум один.

### 13.1 RestartDialog (Window 420×230)

Дочерние `Window`:
- `Title`: TXT, S 14 жирный, `Перезапуск`.
- `InfoText`: TXT, S 11, Wrapping включить, LE ph 90.
- `SaveParamsToggle`: TGL с Label `сохранить параметры (params.json)`, LE ph 24.
- `ButtonsRow`: HLG (spacing 8, Ctrl W✓H✓, Exp W✓H✓), LE ph 32. Содержит `BtnSame` (текст `с тем же зерном`), `BtnNew` (`с новым зерном`), `BtnCancel` (`Отмена`), все BTN.

**Поля RestartDialog:**
- `runner` ← `Systems`
- `sameButton`, `newButton`, `cancelButton` ← три кнопки
- `sameImage`, `newImage` ← Image на `BtnSame` и `BtnNew`
- `sameLabel`, `newLabel` ← TMP этих кнопок
- `infoText` ← `InfoText`
- `saveParamsToggle` ← `SaveParamsToggle`

### 13.2 SaveGenomeDialog (Window 560×520)

Дочерние:
- `Title`: TXT, S 14 жирный, `Сохранить геном в SavedGenoms`.
- `NameRow`: HLG (spacing 6, Ctrl W✓H✓, Exp W✗H✓), LE ph 28. Внутри `NameLabel` (TXT S 12, `имя`, LE pw 40) и `NameInput` (INP, M 12, LE fw 1).
- `PathText`: TXT, M 10, цвет `#94A3B8`, Wrapping включить, LE ph 28.
- `StatusText`: TXT, S 11, LE ph 18.
- `PreviewScroll`: SCR, LE fh 1. Вместо стандартного Content используйте объект `PreviewText`: TXT, M 10, Wrapping выкл, Overflow = Overflow, anchors top-stretch, Pivot (0.5,1), с компонентом CSF (Vertical = Preferred). Назначьте его в Scroll Rect как Content, старый Content удалите.
- `ButtonsRow`: HLG (spacing 8), LE ph 32. Содержит `BtnSave` (`Сохранить`), `BtnCancel` (`Отмена`), `BtnOpenFolder` (`Открыть папку`).

**Поля SaveGenomeDialog:**
- `toaster` ← `ToastRoot`
- `nameInput` ← `NameInput`
- `nameBg` ← Image на `NameInput`
- `pathText` ← `PathText`
- `statusText` ← `StatusText`
- `previewText` ← `PreviewText`
- `saveButton` ← `BtnSave`
- `cancelButton` ← `BtnCancel`
- `openFolderButton` ← `BtnOpenFolder`

### 13.3 LoadGenomeDialog (Window 640×560)

Дочерние:
- `Title`: TXT, S 14 жирный, `Загрузить геном`.
- `SearchInput`: INP, M 12, LE ph 28, Placeholder `поиск…`.
- `Body`: HLG (spacing 8, Ctrl W✓H✓, Exp W✓H✓), LE fh 1.
  - Слева `ListScroll`: SCR, LE pw 220. Content: VLG spacing 2, Ctrl W✓H✓, Exp W✓H✗.
  - Справа `PreviewColumn`: LE fw 1, VLG (spacing 6, Ctrl W✓H✓, Exp W✓H✗). Внутри `GenomeTable` (TXT M 11, Wrapping выкл, Overflow = Overflow, Rich Text включить, Alignment Top Left, плюс **GenomeTableView** с `text` ← его TMP, `charWidthEm` 0.6) и `ErrorText` (TXT S 11, цвет `#F87171`, Wrapping включить, LE ph 48).
- `StatusText`: TXT, S 11, цвет `#94A3B8`, LE ph 18.
- `PathText`: TXT, M 10, цвет `#94A3B8`, Wrapping включить, LE ph 28.
- `ButtonsRow`: LE ph 32. Содержит `BtnSelect` (`Выбрать`), `BtnCancel` (`Отмена`), `BtnOpenFolder` (`Открыть папку`).

**Префаб элемента списка** (`Assets/Prefabs/GenomeListItem.prefab`): BTN, LE ph 24, Image `#1E293B`. Дочерний TMP: S 12, Alignment Left, Margins Left 8, Raycast выкл. Скриптов на нём нет.

**Поля LoadGenomeDialog:**
- `toaster` ← `ToastRoot`
- `searchInput` ← `SearchInput`
- `listScroll` ← Scroll Rect на `ListScroll`
- `listContent` ← его Content
- `itemPrefab` ← префаб `GenomeListItem` (из папки Prefabs, не из сцены)
- `pathText`, `statusText`, `errorText` ← соответствующие TXT
- `preview` ← GenomeTableView на `GenomeTable`
- `selectButton`, `cancelButton`, `openFolderButton` ← три кнопки

### 13.4 HelpDialog (Window 520×420)

Дочерние: `Title` (TXT S 14 жирный, `Горячие клавиши`), `HelpText` (TXT S 12, Wrapping выкл, Overflow = Overflow, Rich Text включить, LE fh 1), `BtnClose` (BTN, LE ph 30, `Закрыть`). **Поля:** `text` ← `HelpText`, `closeButton` ← `BtnClose`. Текст справки скрипт заполнит сам.

## 14. Объект Systems (вне Canvas)

На `Systems` три компонента.

**SimRunner:**
- `map` ← MapRenderer на `MapView`
- `toaster` ← `ToastRoot`
- `frameBudgetMs` 12 (максимум миллисекунд тиков за кадр, предохранитель от зависания UI)
- `targetFps` 60
- `runSelfTest` включить (при Play пишет результат проверок в Console)

**Hotkeys:**
- `runner` ← `Systems`
- `sidePanel` ← `SidePanel`
- `mapCamera` ← MapCamera на `MapView`
- `inspector` ← InspectorTab на `Systems`
- `restartDialog` ← `RestartDialog`
- `helpDialog` ← `HelpDialog`

**InspectorTab:**
- `runner` ← `Systems`
- `mapCamera` ← MapCamera на `MapView`
- `map` ← MapRenderer на `MapView`
- `sidePanel` ← `SidePanel`
- `toaster` ← `ToastRoot`
- `saveDialog` ← `SaveGenomeDialog`
- `loadDialog` ← `LoadGenomeDialog`
- `placeholder` ← `Placeholder`
- `card` ← `Card`
- `kindDot` ← `KindDot`
- `title` ← `Title`
- `info` ← `Info`
- `table` ← GenomeTableView на `GenomeTable` (в карточке)
- `genomeActions` ← `GenomeActions`
- `saveButton` ← `SaveButton`
- `copyButton` ← `CopyButton`
- `emptyActions` ← `EmptyActions`
- `energyInput` ← `EnergyInput`
- `energyInputBg` ← Image на `EnergyInput`
- `loadButton` ← `LoadButton`
- `randomButton` ← `RandomButton`
- `createButton` ← `CreateButton`
- `pickedLabel` ← `PickedLabel`

**Проверка ссылок.** После сборки нажмите Play. Любое пустое поле даст в Console `UnassignedReferenceException` или `NullReferenceException` с именем компонента. Заполните пропущенное и повторите.

## 15. Параметры при запуске

Значения по умолчанию взяты из спеки (§13). Поля П меняются в инспекторе вкладки «Параметры» и применяются при перезапуске. Если в диалоге перезапуска включён флажок «сохранить параметры», текущие значения пишутся в `params.json` и читаются при следующем старте.

## 16. Куда пишутся файлы

Все пути строятся от `Application.persistentDataPath`. Он зависит от Company Name и Product Name из раздела 1 (при значениях `DigitalTrees` / `DigitalTrees`):

- **Windows:** `C:\Users\<вы>\AppData\LocalLow\DigitalTrees\DigitalTrees\`
- **macOS:** `~/Library/Application Support/DigitalTrees/DigitalTrees/`
- **Linux:** `~/.config/unity3d/DigitalTrees/DigitalTrees/`

Внутри:
- `SavedGenoms/<имя>.json` лежат сохранённые геномы (§15.10). Занятое имя получает суффикс `-2`, `-3`, молча ничего не перезаписывается.
- `params.json` лежит параметры (если сохраняли).

**Как открыть папку.**
- Кнопкой «Открыть папку» в диалогах «Сохранить» и «Загрузить»: путь также показан в диалоге.
- Windows вручную: Win+R, вставить `%USERPROFILE%\AppData\LocalLow\DigitalTrees\DigitalTrees\SavedGenoms`.
- macOS вручную: Finder > Go > Go to Folder (Cmd+Shift+G), вставить `~/Library/Application Support/DigitalTrees/DigitalTrees/SavedGenoms`.

Папка `SavedGenoms` создаётся при первом сохранении.

## 17. Чек-лист после Play

1. **Console:** строка `SelfTest: ВСЕ ПРОВЕРКИ ПРОЙДЕНЫ` и строка `info: макс деревьев …`. Если есть красные `FAIL`, поведение симуляции не гарантировано.
2. **Карта:** тёмно-синее небо, коричневые холмы, 50–150 жёлтых точек (Seed) на высоте около 200, падающих вниз по 1 клетке за тик. Подвиньте слайдер скорости (или введите `20` в поле), чтобы не ждать.
3. **Ростки:** примерно через 170–200 тиков Seed долетают до земли, у земли появляются белые (Bud) и зелёные (Tree) пиксели. Многие случайные геномы не растут, это нормально.
4. **Статус-строка:** зелёная пульсирующая точка, «симуляция идёт», FPS, тик/с, счётчик деревьев и Seed. Тик в верхней панели растёт.
5. **Инспектор:** клик по зелёной клетке переключает панель на «Инспектор»: карточка `Tree #… · (x, y) · ген g`, строки `E`, `income`, `h`, таблица 16×8 с подсвеченной строкой `g`. Повторный клик по той же клетке или Esc закрывает карточку.
6. **Сохранить геном:** клавиша S или кнопка «Сохранить геном…», имя `tree-N`, «Сохранить». В статус-строке тост «Геном сохранён». Файл лежит по пути из раздела 16.
7. **Загрузить и создать Seed:** клик по пустой клетке (небо), «Загрузить геном…», выбрать файл, предпросмотр таблицы, «Выбрать», затем «Создать Seed здесь». На клетке появляется жёлтый пиксель и начинает падать. «Случайный геном» работает так же.
8. **Клавиши:** `1`/`2`/`3` меняют вкладки, `Tab` сворачивает панель (остаётся колонка 48 px с вкладками), `Space` пауза (точка янтарная), `.` или `N` один тик на паузе, `R` и `Shift+R` открывают диалог перезапуска, `+`/`-` зум, `0` вписать карту, `F1` или `?` справка, `Esc` закрывает диалог, затем инспектор.
9. **Параметры:** смените `Upkeep` (Л), нажмите Enter: применится на следующем тике. Смените `Width` (П): строка получает янтарную полоску, внизу появляется баннер, диалог перезапуска перечисляет это поле.
10. **Вымирание:** включите `OnlyOneSeed` (П) и перезапустите. Если единственный Seed не выживет, счётчик «вымираний» вырастет и покажется тост «Вымирание — посев заново».
11. **Замыкание по x:** увеличьте зум (`+`) и потяните карту ЛКМ вправо: камера перескакивает через край, холмы продолжаются без шва.
12. **Скорость:** в редакторе симуляция заметно медленнее, чем в билде. Меряйте на билде (File > Build Settings, Development Build выкл).

## 18. Если что-то не так

- **Вместо букв квадраты:** не выполнен раздел 2 или в TMP Settings не стоит Default Font Asset. Назначьте UI-Sans / UI-Mono вручную в каждом TMP.
- **Клики по карте не работают:** поверх `MapView` лежит Graphic с включённым Raycast Target (чаще всего `ZoomLabel`). Выключите.
- **Space или Enter срабатывают дважды, горячие клавиши молчат:** проверьте, что в сцене один `EventSystem` со Standalone Input Module и что Active Input Handling = Both.
- **Ошибка компиляции на `System.Diagnostics.Process`:** см. раздел 1, пункт про Api Compatibility Level.
- **Нет панелей или они не раскладываются:** проверьте Ctrl и Exp у layout-групп (раздел 3) и что `Content` у скроллов имеет CSF.
- **Вкладка «Параметры» пустая:** `sectionPrefab` и `rowPrefab` должны быть ссылками на префабы из `Assets/Prefabs`, а не на объекты сцены.
- **Тултипы не показываются:** `Tooltip` должен быть активен и быть последним ребёнком Canvas. Для строк параметров у `Name` Raycast Target должен быть включён.

## 19. Известные ограничения первой версии

- **Иконки кнопок текстовые** (`R*`, `R`, `>|`, `>`, `||`, `»`), потому что в базовых глифах TMP нет стрелок и значков. Подпись в тултипе содержит горячую клавишу.
- **Курсор «ладонь» при панораме** не делается.
- **Вне карты по вертикали** (в режиме «вписано» окно выше карты) `RawImage` растягивает крайние строки: сверху небо, снизу земля.
- **Пресеты параметров** (§15.5) не реализованы. Есть только `params.json` через флажок в диалоге перезапуска.
- **Редактора генома нет** (§15.7, сознательное решение спеки).
- **Тултип** фиксированной ширины 260 px. При масштабе интерфейса выше 1 проверка выхода за правый край приблизительна.
- **Горячие клавиши по `KeyCode`:** на нелатинской раскладке `R`, `N`, `S` могут не сработать, переключитесь на EN.
- **Фаза 1 (свет)** сканирует столбец сверху до последней клетки дерева, оптимизация §14.4 (старт от верхней клетки дерева) не делалась.
- **Seed от стартового посева** создаётся не ниже рельефа (`max(SeedStartY, height[x])`) и при занятой клетке пробует другой столбец до 64 раз.
- **Правая панель:** вкладки вертикальной полосой слева (48 px), под страницы остаётся 332 px, а не 380.
- **Jobs и Burst** не используются (§14.7). Профиль фаз на вкладке «Статистика» показывает, куда уходит время.
- **Код не прогонялся в Unity на момент написания:** возможны мелкие ошибки компиляции и сцены, смотрите раздел 18.