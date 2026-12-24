# PTICA — полный разбор проекта

> WPF-приложение для Windows: игровое пространство рендерится через OpenGL/OpenTK, а интерфейс построен на WPF и MVVM-подобных ViewModel.

---

## Содержание

- [1. Краткое описание](#1-краткое-описание)
- [2. Технологический стек](#2-технологический-стек)
- [3. Структура проекта](#3-структура-проекта)
- [4. Общая архитектура](#4-общая-архитектура)
- [5. Запуск приложения](#5-запуск-приложения)
- [6. Игровой цикл](#6-игровой-цикл)
- [7. Состояния приложения](#7-состояния-приложения)
- [8. Точка входа и главное окно](#8-точка-входа-и-главное-окно)
- [9. Core](#9-core)
- [10. Data](#10-data)
- [11. Gameplay](#11-gameplay)
- [12. Активности](#12-активности)
- [13. Rendering](#13-rendering)
- [14. ViewModels](#14-viewmodels)
- [15. Мини-игры](#15-mini-игры)
- [16. Редактор сцены](#16-редактор-сцены)
- [17. WPF-представления](#17-wpf-представления)
- [18. Текущая сцена](#18-текущая-сцена)
- [19. Координаты и отрисовка](#19-координаты-и-отрисовка)
- [20. Найденные расхождения и проблемы](#20-найденные-расхождения-и-проблемы)

---

## 1. Краткое описание

**PTICA** — небольшая 2D-игра для Windows на C#, WPF и OpenTK.

| Часть проекта | Ответственность |
|---|---|
| WPF | Главное окно, меню, пауза, HUD, Game Over |
| OpenTK / GLWpfControl | Контекст OpenGL 3.3 внутри WPF |
| ReactiveUI.WPF | Реактивные свойства и уведомления UI |
| OpenTK.Mathematics | Матрицы, векторы и геометрия |
| System.Text.Json | Сцены и таблица лидеров |
| WPF MediaPlayer | Музыка и звуковые эффекты |
| Собственный renderer | Команды рисования, шейдеры, батчинг |

Проект разделён на уровни:

```text
WPF Views
    ↓ привязки
ViewModels
    ↓
Gameplay / Data / Core
    ↓
Renderer / AssetManager
    ↓
OpenGL / файлы / MediaPlayer
```

---

## 2. Технологический стек

Технологии задаются в [PTICA.csproj](PTICA.csproj):

- **TargetFramework:** `net10.0-windows10.0.17763.0`
- **Nullable:** включён
- **ImplicitUsings:** включён
- **UseWPF:** включён
- **OpenTK:** `4.9.4`
- **OpenTK.GLWpfControl:** `4.3.6`
- **ReactiveUI.WPF:** `20.1.1`

---

## 3. Структура проекта

```text
PTICA
├── App.xaml
├── App.xaml.cs
├── AssemblyInfo.cs
├── MainWindow.xaml
├── MainWindow.xaml.cs
├── StringToVisibilityConverter.cs
├── Core/
├── Data/
├── Gameplay/
│   └── Activities/
├── Rendering/
├── ViewModels/
│   └── Editor/
├── Views/
│   └── Editor/
└── Assets/
    ├── Scenes/
    ├── Sprites/
    ├── Audio/
    └── Fonts/
```

### Назначение папок

| Папка | Назначение |
|---|---|
| `Core` | Ввод, состояния, анимация, команды и аудио |
| `Data` | Модели и загрузка сцен, лидерборд |
| `Gameplay` | Персонаж, мир, столкновения и рейтинг |
| `Gameplay/Activities` | Активные игровые задачи |
| `Rendering` | OpenGL, текстуры, шрифты, шум и команды рисования |
| `ViewModels` | Состояние приложения и связь с WPF |
| `ViewModels/Editor` | Логика редактора сцены |
| `Views` | Визуальные WPF-компоненты |
| `Assets` | Сцены, спрайты, музыка, звуки и шрифты |

---

## 4. Общая архитектура

```text
App.xaml
  └─ MainWindow
       ├─ WorldView
       │    ├─ GLWpfControl
       │    ├─ Renderer
       │    └─ AssetManager
       ├─ MainViewModel
       │    ├─ World
       │    │    ├─ Player
       │    │    ├─ RatingSystem
       │    │    └─ ActivityRuntime[]
       │    ├─ MiniGameHost
       │    ├─ MainMenuViewModel
       │    ├─ HudViewModel
       │    ├─ EditorViewModel
       │    ├─ SceneService
       │    ├─ LeaderboardService
       │    └─ AudioManager
       ├─ MainMenuView
       ├─ HudView
       ├─ GameOverView
       ├─ EditorOverlayView
       └─ CrtOverlayView
```

`MainViewModel` является главным координатором системы. Он связывает:

- состояние игры;
- игровый мир;
- меню;
- HUD;
- аудио;
- мини-игры;
- редактор;
- данные сцены;
- таблицу лидеров.

---

## 5. Запуск приложения

1. `App.xaml` запускает `MainWindow.xaml`.
2. `MainWindow` создаёт `MainViewModel`.
3. `WorldView` создаёт `Renderer` и `AssetManager`.
4. `MainViewModel` получает эти два объекта.
5. При первом кадре:
   - происходит инициализация OpenGL;
   - загружается шрифт;
   - создаются текстуры пятен;
   - запускается музыка меню;
   - предзагружается стандартная сцена;
   - запускается таймер кадра.

Точка входа приложения: [MainWindow.xaml.cs](MainWindow.xaml.cs).

---

## 6. Игровой цикл

Игровой цикл начинается в `WorldView.GlControl_OnRender`.

```text
GL-контрол
  → ограничение dt до 0.1 секунды
  → MainViewModel.Tick(dt)
  → switch по GameState
  → обновление мира или редактора
  → очистка и заполнение кадра
  → рендеринг мира
  → рендеринг overlay мини-игры при необходимости
  → EndFrame
  → InputState.EndFrame
```

### В состоянии `Playing`

Вызывается `World.Update(dt, Input)`:

1. обновляется персонаж;
2. обновляются активности;
3. ищется ближайшая активность;
4. при нажатии `E` запрашивается мини-игра;
5. обновляется рейтинг;
6. обновляется HUD.

### В состоянии `Minigame`

Вызываются:

- `World.UpdateDuringMinigame`;
- `MiniGames.Active.TickAnimation`;
- `MiniGames.Active.Update`;
- рендеринг мира;
- рендеринг экранного overlay мини-игры.

### В состоянии `Editor`

Вызывается `Editor.Update`, затем `Editor.Render`.

---

## 7. Состояния приложения

Тип `GameState` находится в [Core/GameState.cs](Core/GameState.cs).

| Состояние | Значение |
|---|---|
| `MainMenu` | Главное меню |
| `Loading` | Загрузка сцены |
| `Playing` | Обычная игровая игра |
| `Minigame` | Активная мини-игра |
| `Paused` | Пауза |
| `Editor` | Редактор сцены |
| `GameOver` | Завершение смены |

```text
MainMenu
  → Играть
  → Loading
  → Playing

Playing
  → E рядом с активностью
  → Minigame

Minigame
  → успех / неудача
  → Playing

Playing / Minigame
  → Escape
  → Paused

Paused
  → Продолжить
  → предыдущий игровой state

Playing
  → выполнение всех целей смены
  → GameOver
```

---

## 8. Точка входа и главное окно

### [App.xaml](App.xaml)

Задаёт общие ресурсы WPF:

- конвертеры видимости;
- глобальный шрифт;
- стили `TextBlock`, `Button`, `TextBox`, `ComboBox`, `ListBox`;
- стартовое окно `MainWindow`.

### [App.xaml.cs](App.xaml.cs)

Класс `App` наследуется от `Application`. Дополнительной логики запуска не содержит.

### [MainWindow.xaml](MainWindow.xaml)

Содержит слои:

- `WorldView`;
- HUD;
- loading overlay;
- главное меню;
- меню паузы;
- Game Over;
- редактор;
- CRT-overlay.

### [MainWindow.xaml.cs](MainWindow.xaml.cs)

#### Конструктор

- создаёт `MainViewModel`;
- передаёт ему `Renderer` и `AssetManager`;
- связывает модель с `WorldView`;
- подписывается на изменение состояния;
- подписывается на полноэкранный режим;
- обрабатывает клавиши;
- запускает обновление пропорций.

#### Методы

- `OnVmPropertyChanged` передаёт фокус OpenGL при переходе в Playing, Minigame или Editor;
- `UpdateAspect` сохраняет пропорцию 4:3;
- `OnPreviewKeyDown` обрабатывает `F11` и `Escape`;
- `ToggleFullscreen` переключает полноэкранный режим;
- `OnClosed` останавливает ViewModel и освобождает OpenGL.

### [AssemblyInfo.cs](AssemblyInfo.cs)

Настраивает `ThemeInfo` для ресурсных словарей WPF.

### [StringToVisibilityConverter.cs](StringToVisibilityConverter.cs)

| Метод | Назначение |
|---|---|
| `Convert` | Непустая строка → `Visible`, пустая → `Collapsed` |
| `ConvertBack` | Не поддерживается; выбрасывает `NotSupportedException` |

---

## 9. Core

### [Core/GameState.cs](Core/GameState.cs)

Перечисляет состояния приложения:

- `MainMenu`
- `Loading`
- `Playing`
- `Minigame`
- `Paused`
- `Editor`
- `GameOver`

### [Core/InputState.cs](Core/InputState.cs)

Единый объект ввода.

| Элемент | Назначение |
|---|---|
| `_keys` | Удерживаемые клавиши |
| `_justPressed` | Клавиши, нажаты только что |
| `MouseX`, `MouseY` | Положение мыши |
| `MouseLeft/Right/Middle` | Состояние удержания кнопок |
| `MouseLeftPressed` | Одноразовый флаг нажатия |

#### Методы

- `IsDown` — проверяет удержание клавиши;
- `WasPressed` — проверяет нажатие на текущем кадре;
- `KeyDown`, `KeyUp` — обновляют клавиатуру;
- `MouseDown`, `MouseUp` — обновляют кнопки мыши;
- `MiddleMouseDown`, `MiddleMouseUp` — средняя кнопка;
- `MouseMove` — обновляет координаты мыши;
- `EndFrame` — очищает одноразовые флаги;
- `Reset` — сбрасывает весь ввод.

### [Core/RelayCommand.cs](Core/RelayCommand.cs)

Простая реализация `ICommand`.

- `CanExecute` вызывает необязательную функцию доступности;
- `Execute` вызывает действие;
- `RaiseCanExecuteChanged` обновляет привязанные кнопки.

### [Core/Animation.cs](Core/Animation.cs)

Хранит:

- массив ID текстур кадров;
- длительность кадра;
- признак зацикливания.

### [Core/SpriteAnimator.cs](Core/SpriteAnimator.cs)

| Метод/свойство | Назначение |
|---|---|
| `CurrentTextureId` | Текущий кадр |
| `Play` | Переключает анимацию |
| `Update` | Пересчитывает кадр по времени |

### [Core/AudioManager.cs](Core/AudioManager.cs)

| Метод | Назначение |
|---|---|
| `PlayMusic` | Запускает повторяющуюся или однократную музыку |
| `PlayEffect` | Создаёт отдельный плеер эффекта |
| `SetMuted` | Устанавливает режим мьюта |
| `ToggleMute` | Переключает звук |
| `OnMusicEnded` | Зацикливает или перезапускает музыку |
| `Dispose` | Останавливает и закрывает плееры |

---

## 10. Data

### [Data/SceneData.cs](Data/SceneData.cs)

Модели сцены:

- `SceneData`;
- `SceneObjectData`;
- `PlayerSpawnData`;
- `SpriteAssetData`;
- `ActivitySpawnData`.

#### `SceneObjectData`

Имеет свойства:

- `Name`;
- `SpritePath`;
- `ActivityPointId`;
- `ActivitySpritePath`;
- `X`;
- `Z`;
- `Width`;
- `Height`;
- `FadeWhenPlayerBehind`;
- устаревшее поле `LegacyTexturePath`.

Указанное поле `LegacyTexturePath` поддерживает старое имя JSON-поля `TexturePath`.

#### Методы

- `CreateDefault` создаёт запасную пустую сцену;
- `CreateDefaultSpriteAssets` задаёт стандартные границы спрайтов.

### [Data/ScenePaths.cs](Data/ScenePaths.cs)

| Элемент | Назначение |
|---|---|
| `Root` | `Assets/Scenes` |
| `Default` | `Assets/Scenes/test-2d.json` |
| `Full` | Возвращает абсолютный путь |
| `Exists` | Проверяет существование файла |
| `EnsureRoot` | Создаёт каталог сцен |

### [Data/SceneSerializer.cs](Data/SceneSerializer.cs)

- `LoadAsync` читает JSON;
- `SaveAsync` сериализует и сохраняет JSON.

Сериализация выполняется с включённой записью полей и форматированием.

### [Data/SceneService.cs](Data/SceneService.cs)

Сохраняет загруженную сцену в кеше.

| Метод | Назначение |
|---|---|
| `PreloadAsync` | Загружает сцену один раз |
| `GetSceneAsync` | Возвращает кеш или загружает сцену |
| `SaveAsync` | Сохраняет сцену и обновляет кеш |
| `LoadOrCreateAsync` | Загружает JSON или создаёт fallback-сцену |

Доступ к загрузке защищён `SemaphoreSlim`.

### [Data/LeaderboardEntry.cs](Data/LeaderboardEntry.cs)

Модель записи лидерборда:

- имя;
- очки;
- время завершения;
- `DisplayText`.

### [Data/LeaderboardService.cs](Data/LeaderboardService.cs)

Хранит JSON в:

```text
%LOCALAPPDATA%\PTICA\leaderboard.json
```

| Метод | Назначение |
|---|---|
| `LoadAsync` | Загружает до 50 записей, сортирует |
| `AddAsync` | Добавляет, сортирует и сохраняет запись |

---

## 11. Gameplay

### [Gameplay/Player.cs](Gameplay/Player.cs)

Поля персонажа:

- `X`;
- `Z`;
- `Speed`;
- `FacingLeft`;
- `_idleAnim`;
- `_walkAnim`;
- `Animator`.

Константы:

```text
SpriteWidth = 1.5
SpriteHeight = 2
```

#### Метод `Update`

1. считывает WASD;
2. нормализует диагональное движение;
3. применяет скорость;
4. вызывает `resolve`, переданный из мира;
5. ограничивает координаты;
6. переключает анимацию;
7. обновляет кадр.

### [Gameplay/RatingSystem.cs](Gameplay/RatingSystem.cs)

| Элемент | Значение |
|---|---|
| `Max` | 10 |
| `Minimum` | 1 |
| `Current` | Текущий рейтинг |
| `IsGameOver` | Проверяет `Current <= 0` |

#### Методы

- `Reset` возвращает рейтинг к максимуму;
- `Update` суммирует штрафы активных задач.

Активности, поставленные на паузу мини-игрой, не дают штрафа.

### [Gameplay/World.cs](Gameplay/World.cs)

Главный runtime-класс игрового мира.

Управляет:

- персонажем;
- спрайтами сцены;
- точками активностей;
- спавном задач;
- коллизиями;
- сортировкой слоёв;
- рейтингом.

#### Основные константы

| Константа | Значение |
|---|---|
| `WorldHalf` | 18 |
| `GroundHalf` | 22 |
| `MaxConcurrentActivities` | 3 |
| `SpawnInterval` | 8 секунд |

#### Методы

| Метод | Назначение |
|---|---|
| `LoadScene` | Загружает объекты, спрайты, точки и spawn персонажа |
| `Update` | Обновляет персонажа, активности и обработку `E` |
| `UpdateDuringMinigame` | Продолжает таймеры активностей |
| `ConfigureShiftGoals` | Устанавливает цели смены |
| `RecordSuccessfulActivity` | Уменьшает остаток цели |
| `UpdateActivities` | Обновляет таймеры, спавн и ближайшую активность |
| `TrySpawnOne` | Создаёт одну доступную активность |
| `ResolveCollision` | Разрешает столкновения через hitbox |
| `Render` | Формирует батчи рендера |
| `GetWorldBox` | Переводит нормализованные границы в мир |

Внутренние структуры:

- `SceneObjectRuntime`;
- `RectF`;
- `WorldDrawItem`.

---

## 12. Активности

### [Gameplay/Activities/ActivityRuntime.cs](Gameplay/Activities/ActivityRuntime.cs)

Базовый runtime-класс активности.

#### Состояния

| Состояние | Значение |
|---|---|
| `WaitingGrace` | Активность ждёт grace-период |
| `Penalizing` | Активность списывает рейтинг |
| `Resolved` | Активность завершена |

#### Методы

- `Update` уменьшает grace-timer;
- `Render` реализуется наследником;
- `CreateMiniGame` создаёт конкретную мини-игру;
- `SetLinkedPoints` по умолчанию ничего не делает;
- `Resolve` переводит состояние в `Resolved`;
- `PauseForMiniGame` приостанавливает штраф;
- `ResumeFromMiniGame` возобновляет штатную работу.

### [Gameplay/Activities/ActivityRegistry.cs](Gameplay/Activities/ActivityRegistry.cs)

| Метод | Назначение |
|---|---|
| `Register` | Связывает ID активности с фабрикой |
| `Create` | Создаёт runtime-экземпляр |
| `RegisteredIds` | Возвращает зарегистрированные ID |

### [Gameplay/Activities/DirtActivity.cs](Gameplay/Activities/DirtActivity.cs)

- grace-период: 15 секунд;
- штраф: 0.05 в секунду.

Конструктор детерминированно создаёт:

- центральное пятно;
- средние пятна;
- мелкие брызги.

Методы:

- `Render` рисует пятна и красную пульсацию;
- `CreateMiniGame` создаёт `DirtCleanupMiniGameViewModel`.

### [Gameplay/Activities/ShelfSortingActivity.cs](Gameplay/Activities/ShelfSortingActivity.cs)

- grace-период: 15 секунд;
- штраф: 0.05 в секунду;
- в мире ничего не рисует;
- создаёт `ShelfSortingMiniGameViewModel`.

### [Gameplay/Activities/CheckoutActivity.cs](Gameplay/Activities/CheckoutActivity.cs)

- grace-период: 15 секунд;
- штраф: 0.08 в секунду;
- каждые 6 секунд добавляет покупателя;
- рисует покупателей в точках очереди;
- создаёт `CheckoutScanningMiniGameViewModel`.

Методы:

- `SetLinkedPoints` сохраняет точки очереди;
- `Update` увеличивает `CustomerCount`;
- `Render` рисует покупателей;
- `CreateMiniGame` передаёт текущее число покупателей.

---

## 13. Rendering

### [Rendering/DrawCommnd.cs](Rendering/DrawCommnd.cs)

Структура одной команды рисования:

- тип: sprite или rect;
- ID текстуры;
- координаты;
- размер;
- UV-масштаб;
- RGBA;
- отражение по X.

### [Rendering/AssetsPaths.cs](Rendering/AssetsPaths.cs)

Центральный реестр путей к:

- персонажу;
- окружению;
- аудио;
- кассе;
- коробке;
- сканеру;
- шрифтам.

### [Rendering/AssetManager.cs](Rendering/AssetManager.cs)

Кеширует:

- текстуры;
- одноцветные текстуры;
- текстурные пропорции;
- шрифты;
- текстуры пятен.

| Метод | Назначение |
|---|---|
| `GetTextureAspect` | Возвращает пропорцию изображения |
| `GetStain` | Создаёт или получает текстуру пятна |
| `LoadTexture` | Загружает PNG |
| `LoadTextureOrDefault` | Подставляет одноцветную текстуру при отсутствии файла |
| `Solid` | Создаёт одноцветную текстуру |
| `GetFont` | Загружает или кеширует атлас шрифта |
| `Dispose` | Освобождает все текстуры |

### [Rendering/TextureLoader.cs](Rendering/TextureLoader.cs)

| Метод | Назначение |
|---|---|
| `Load` | Декодирует PNG и загружает в OpenGL |
| `CreateSolid` | Создаёт texture 1×1 |
| `CreateStain` | Создаёт альфа-текстуру пятна |
| `FBm` | Формирует фрактальный шум |
| `ValueNoise` | Формирует gradient noise |
| `GetMaxAnisotropy` | Определяет максимум anisotropy |
| `ApplyAnisotropy` | Применяет anisotropic filtering |

### [Rendering/Renderer.cs](Rendering/Renderer.cs)

Основной низкоуровневый рендерер.

| Метод | Назначение |
|---|---|
| `Initialize` | Создаёт шейдеры и GPU-буферы |
| `Shutdown` | Удаляет ресурсы OpenGL |
| `Resize` | Обновляет размеры viewport |
| `SetWorldCamera` | Устанавливает мировую камеру |
| `ScreenToWorld` | Переводит координаты мыши в мир |
| `BeginFrame` | Начинает кадр |
| `EndFrame` | Завершает и отправляет кадр |
| `DrawBatch` | Отправляет draw-команды |
| `BeginOverlay2D` | Включает экранную проекцию |
| `EndOverlay2D` | Возвращает мировую проекцию |
| `DrawRect2D` | Рисует экранный прямоугольник |
| `DrawQuad2D` | Рисует текстурированный экранный квадрат |
| `DrawRotatedQuad2D` | Рисует повернутый квадрат |
| `DrawText2D` | Рисует текст |
| `MeasureText2D` | Измеряет текст |
| `EmitQuad` | Формирует два треугольника |
| `EnsureTexture` | Сбрасывает батч при смене texture |
| `EmitVertex` | Добавляет вершину |
| `Flush` | Загружает вершины в VBO и рисует |
| `CompileShaders` | Компилирует GPU-программу |
| `SetupBuffers` | Настраивает VAO/VBO |

Особенности рендера:

- буфер глубины отключён;
- батчи объединяются по текстуре;
- используется альфа-смешивание;
- экранный overlay временно заменяет мировую проекцию.

### [Rendering/FontAtlas.cs](Rendering/FontAtlas.cs)

Содержит:

- texture ID;
- размер атласа;
- высоту строки;
- метрики всех символов.

### [Rendering/FontAtlasLoader.cs](Rendering/FontAtlasLoader.cs)

| Метод | Назначение |
|---|---|
| `Load` | Создаёт атлас шрифта |
| `ResolveFontFamily` | Находит TTF/OTF или системный шрифт |
| `MakeText` | Создаёт `FormattedText` |
| `BuildCharset` | Создаёт ASCII и кириллический набор |

### [Rendering/Noise.cs](Rendering/Noise.cs)

Используется для генерации маски грязи.

- `GenerateDirtBlobs` размещает пятна;
- `ValueNoise` формирует связную кластерную маску.

---

## 14. ViewModels

### [ViewModels/MainViewModel.cs](ViewModels/MainViewModel.cs)

Главный координатор всего приложения.

#### Свойства

- `Input`;
- `Hud`;
- `Menu`;
- `Activities`;
- `Editor`;
- `World`;
- `Rating`;
- `Audio`;
- `Scenes`;
- `MiniGames`;
- `State`;
- производные свойства видимости UI.

#### Основные методы

| Метод | Назначение |
|---|---|
| Конструктор | Регистрирует активности и создаёт мир |
| `Initialize` | Загружает шрифт, пятна и предзагружает сцену |
| `StartGameAsync` | Загружает сцену и генерирует цели смены |
| `GenerateShiftGoals` | Случайно задаёт цели смены |
| `IncrementShiftProgress` | Обновляет прогресс конкретного типа |
| `IsShiftComplete` | Проверяет все ли цели завершены |
| `CompleteShift` | Переводит приложение в `GameOver` |
| `SubmitScoreAsync` | Сохраняет рекорд |
| `LoadLeaderboardAsync` | Загружает лидерборд |
| `StartEditor` | Запускает редактор |
| `PauseGame` | Сохраняет состояние и ставит паузу |
| `ResumeGame` | Возвращает предыдущее состояние |
| `Tick` | Обновляет и рендерит активное состояние |
| `UpdateHud` | Обновляет подсказку и рейтинг |
| `OnMinigameRequested` | Запускает мини-игру |
| `ReturnToMenu` | Возвращает главное меню |
| `Shutdown` | Освобождает аудио |
| `UpdateMusic` | Переключает трек |
| `CreatePlayer` | Загружает idle/walk анимации |

### Зарегистрированные активности

```text
dirt           → DirtActivity
checkout       → CheckoutActivity
shelf_sorting  → ShelfSortingActivity
```

### Случайные цели смены

| Тип | Диапазон |
|---|---|
| `dirt` | 3–5 |
| `shelf_sorting` | 3–4 |
| `checkout` | 2–3 |

Формула очков:

```text
Rating.Current * 1000
+ сумма всех целей * 100
```

### [ViewModels/MainMenuViewModel.cs](ViewModels/MainMenuViewModel.cs)

Содержит команды:

- начать игру;
- открыть редактор;
- выйти;
- переключить звук;
- открыть настройки;
- продолжить;
- вернуться в главное меню;
- переключить полный экран;
- открыть лидерборд.

Методы сеттеров:

- `SetMuted`;
- `SetPaused`;
- `SetFullscreen`;
- `CloseSettings`;
- `CloseLeaderboard`;
- `SetLeaderboardEntries`.

### [ViewModels/HudViewModel.cs](ViewModels/HudViewModel.cs)

Содержит:

- подсказку рядом с активностью;
- числовой рейтинг;
- звёздный рейтинг;
- текст результата смены;
- очки;
- имя игрока;
- прогресс целей.

Методы:

- `SetShiftGoals`;
- `SetGoalProgress`;
- `ResetShiftResult`;
- `GetGoalText`;
- `RaiseGoalProperties`.

### [ViewModels/MiniGameViewModel.cs](ViewModels/MiniGameViewModel.cs)

Базовый класс мини-игр.

Состояния анимации:

- `Loading`;
- `Playing`;
- `Exiting`.

Методы:

- `Finish`;
- `PrepareAsync`;
- `PrepareCoreAsync`;
- `Update`;
- `Render`;
- `TickAnimation`;
- `SetOverlayOffsetY`.

### [ViewModels/MiniGameHost.cs](ViewModels/MiniGameHost.cs)

Организует жизненный цикл мини-игры.

| Метод | Назначение |
|---|---|
| `LaunchAsync` | Создаёт и запускает активную мини-игру |
| `Cancel` | Очищает активную мини-игру |

При сбое подготовки хост сообщает о неудаче с `success=false`.

---

## 15. Мини-игры

### [ViewModels/DirtCleanupMiniGameViewModel.cs](ViewModels/DirtCleanupMiniGameViewModel.cs)

Мини-игра удаления грязи.

#### Методы

- `PrepareCoreAsync` генерирует маску грязи;
- `ApplyEllipseMask` ограничивает грязь эллипсом;
- `Update` стирает грязь у курсора при удержании ЛКМ;
- `Render` рисует пол и сетку грязи;
- `SampleBilinear` выполняет билинейную выборку;
- `GetDirt` защищённо получает значение маски.

Условие победы:

```text
remaining < initialTotal * 0.05
```

### [ViewModels/ShelfSortingMiniGameViewModel.cs](ViewModels/ShelfSortingMiniGameViewModel.cs)

Мини-игра сортировки товаров.

#### Методы

- `PrepareCoreAsync` загружает товары и создаёт слоты;
- `Update` берёт товар из коробки и размещает в слот;
- `Render` рисует полки, подписи и товар;
- `FindAvailableSlot` ищет ближайший подходящий слот;
- `IsInsideBox` проверяет попадание курсора в коробку;
- `GetBoxSize` масштабирует коробку;
- `GetShelfY`, `GetSlotX`, `GetProductSize` вычисляют геометрию;
- `DrawProductLabel` рисует наклонную подпись;
- `DrawCenteredText` центрирует текст.

### [ViewModels/CheckoutScanningMiniGameViewModel.cs](ViewModels/CheckoutScanningMiniGameViewModel.cs)

Мини-игра кассового сканирования.

#### Управление

- `Q` / `E` вращают луч;
- ЛКМ запускает сканирование;
- товары должны совпасть с углом луча.

#### Методы

- `PrepareCoreAsync` загружает товары и поверхность;
- `Update` обновляет луч и товары;
- `Render` рисует всё на экранном overlay;
- `GetRotatedPoint` вычисляет координаты луча;
- `CreateOrder` создаёт случайный набор товаров;
- `NormalizeAngle` нормализует угол;
- `Intersects` проверяет пересечение двух повернутых прямоугольников;
- `DistanceSquared` вычисляет расстояние;
- `RandomCentered` создаёт случайную позицию.

---

## 16. Редактор сцены

### [ViewModels/Editor/EditorViewModel.cs](ViewModels/Editor/EditorViewModel.cs)

Редактор позволяет:

- перемещать сцену средними кнопкой мыши;
- размещать объекты;
- размещать точки активности;
- перемещать объекты;
- изменять размер объектов;
- перемещать spawn персонажа;
- редактировать hitbox;
- редактировать texture box;
- сохранять JSON;
- отменять последние размещения;
- удалять элементы.

#### Основные методы

| Метод | Назначение |
|---|---|
| `LoadScene` | Загружает сцену в редактор |
| `EnsureSpriteCatalog` | Находит PNG в Assets |
| `CreateDefaultSpriteAsset` | Создаёт дефолтные границы |
| `RebuildItems` | Строит список элементов |
| `RefreshLabels` | Обновляет подписи |
| `Update` | Обрабатывает ввод |
| `BeginPointerAction` | Определяет действие по клику |
| `TryStartAssetBoxDrag` | Начинает редактирование границ |
| `UpdateDrag` | Применяет перемещение |
| `UpdateAssetBox` | Перемещает или ресайзит границу |
| `SetAssetBox` | Записывает новую границу |
| `FindObjectAt` | Находит объект под курсором |
| `FindActivityPointAt` | Находит точку активности |
| `TryFindResizeHandle` | Ищет ручку resize |
| `ResizeObject` | Изменяет объект |
| `PlaceSprite` | Размещает спрайт |
| `PlaceActivityPoint` | Размещает точку активности |
| `UndoLast` | Удаляет последний размещённый элемент |
| `DeleteSelected` | Удаляет выбранный элемент |
| `SaveAsync` | Сохраняет сцену |
| `Render` | Рисует редактор |

### [Views/Editor/EditorOverlayView.xaml](Views/Editor/EditorOverlayView.xaml)

Интерфейс включает:

- режим размещения;
- выбор спрайта;
- тип активности;
- сохранение;
- удаление;
- список сцены;
- свойства hitbox;
- свойства texture box;
- свойства объекта;
- свойства точки;
- spawn игрока.

### [Views/Editor/EditorOverlayView.xaml.cs](Views/Editor/EditorOverlayView.xaml.cs)

- `Save_Click` асинхронно сохраняет и показывает MessageBox;
- `Delete_Click` удаляет выбранный элемент.

---

## 17. WPF-представления

### [Views/WorldView.xaml.cs](Views/WorldView.xaml.cs)

Хостит `GLWpfControl` и преобразует ввод.

| Метод | Назначение |
|---|---|
| `BindViewModel` | Связывает ViewModel |
| `OnCompositionRendering` | Инвалидирует OpenGL-контрол |
| `TakeKeyboardFocus` | Передаёт фокус |
| `Shutdown` | Освобождает renderer и assets |
| `GetMousePhysical` | Получает координаты с учётом DPI |
| `GlControl_OnRender` | Инициализирует и запускает кадр |

Обрабатывает:

- клавиатуру;
- левую, правую и среднюю кнопки мыши;
- перемещение курсора;
- захват мыши.

### [Views/MainMenuView.xaml](Views/MainMenuView.xaml)

Отображает главное меню, настройки, паузу и лидерборд.

### [Views/HudView.xaml](Views/HudView.xaml)

Отображает:

- звёздный рейтинг;
- числовой рейтинг;
- подсказку активности;
- цели смены.

### [Views/GameOverView.xaml](Views/GameOverView.xaml)

Отображает:

- текст результата смены;
- рейтинг;
- очки;
- поле имени;
- кнопку сохранения;
- кнопку повторной игры;
- кнопку возврата в меню.

### [Views/CrtOverlayView.xaml](Views/CrtOverlayView.xaml)

Декоративный CRT-эффект с горизонтальными полосами.

Скрывается во время:

- обычной игры;
- редактора;
- загрузки.

---

## 18. Текущая сцена

[Assets/Scenes/test-2d.json](Assets/Scenes/test-2d.json) содержит:

- `shelf-map`;
- 12 размещённых объектов;
- 6 точек сортировки полок;
- несколько точек грязи;
- кассу;
- 3 точки очереди;
- точку появления игрока.

Связи `LinkedPointIds` используются кассовой активностью:

```text
checkout
  ├─ queue_1
  ├─ queue_2
  └─ queue_3
```

---

## 19. Координаты и отрисовка

### Оси

| Ось | Назначение |
|---|---|
| `X` | Горизонтальное положение |
| `Z` | Глубина / вертикальное положение |

Направление движения:

- `W` уменьшает `Z`;
- `S` увеличивает `Z`;
- меньший `Z` находится выше;
- спрайт привязан к центру нижнего края.

### Границы спрайта

`SpriteAssetData` хранит доли от 0 до 1:

- `HitboxX`;
- `HitboxY`;
- `HitboxWidth`;
- `HitboxHeight`;
- `TextureBoxX`;
- `TextureBoxY`;
- `TextureBoxWidth`;
- `TextureBoxHeight`.

### Рендеринг глубины

Буфер глубины не используется.

Порядок определяют:

1. глубина `Z`;
2. порядковый номер draw-команды.

### Камера

Камера устанавливается на:

```text
X = Player.X
Z = Player.Z - 2
Width = Renderer.DefaultWorldViewWidth - 10
```

Для стандартного world width это даёт обзор 14 мировых единиц.

---

## 20. Найденные расхождения и проблемы

### 1. Рейтинг не приводит к GameOver

В [Gameplay/RatingSystem.cs](Gameplay/RatingSystem.cs):

- минимальный рейтинг установлен в `1`;
- метод `Update` прекращает обработку при достижении минимального значения;
- события `GameOver` нет.

Сообщение README о GameOver при нулевом рейтинге не полностью соответствует текущему коду.

### 2. Нет реальной привязки к нулевому рейтингу

Фактически `MainViewModel` переводит игру в `GameOver` только после выполнения всех целей смены.

Падение рейтинга до `1` не завершает игру.

### 3. Проблема привязки редактора

В [EditorOverlayView.xaml](Views/Editor/EditorOverlayView.xaml) используется:

```xml
SelectedPoint.LinkedIdsCsv
```

Но в `ActivitySpawnData` нет свойства `LinkedIdsCsv`.

Связи редактируются только в C#-логике переименования и удаления точки.

### 4. Переименование точки частично обходит setter

Редактор содержит `SelectedPointId`, который обновляет связанные ссылки.

Однако XAML редактирует `SelectedPoint.Id` напрямую, поэтому при переименовании через поле:

- `ActivityPointId` объектов не обновляется;
- `LinkedPointIds` не обновляются;
- автоматически обновляются не все подписи списка.

### 5. Редактор доступен

Редактор реализован и присутствует в [ViewModels/Editor/EditorViewModel.cs](ViewModels/Editor/EditorViewModel.cs).

Кнопка редактора находится в настройках главного меню.

### 6. ShelfSortingActivity почти пустая

[Gameplay/Activities/ShelfSortingActivity.cs](Gameplay/Activities/ShelfSortingActivity.cs) содержит только базовые параметры и создание мини-игры.

Вся логика сортировки находится в `ShelfSortingMiniGameViewModel`.

### 7. В проекте нет тестового проекта

Unit и integration-тесты отсутствуют.
