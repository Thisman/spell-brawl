# Разработка Spell Brawl

[Спецификация и карта систем](Specification/README.md) · [Изменение механики](Specification/Change.md) · [Проверки требований](Specification/Verification.md)

## Запуск в Unity

Откройте в Unity Hub папку `spell-brawl` в [Unity 6000.7.0f1](../../../ProjectSettings/ProjectVersion.txt). Выберите **Spell Brawl → Open game**, нажмите **Play** и выберите «Быстрая игра». Локальный бой с девятью ботами работает без сервера. Для вкладки **Game** подойдёт разрешение 1280 × 720. На компьютере минимальный размер окна веб-игры составляет 768 × 600. На телефоне и планшете нужна горизонтальная ориентация.

Unity Package Manager устанавливает зависимости из [Packages/manifest.json](../../../Packages/manifest.json). Проект использует Universal Render Pipeline 17.7.0 с MSAA 4×, Unity Input System 6.7.0, Unity Transport 6.7.0 и Unity Multiplayer Services 2.6.0. Для веб-сборки установите **Web Build Support**, для выделенного сервера на Linux — **Linux Dedicated Server Build Support**.

В **Project Settings → Player → Active Input Handling** выбран **Input System Package (New)**. Если редактор был открыт во время перехода с Input Manager, сохраните сцену и один раз перезапустите редактор.

## Сцены

В окне Project откройте [Scenes](../Scenes). В [Game](../Scenes/Game) находятся шесть экранов клиента, в [Debug](../Scenes/Debug) — три галереи для редактора, в [Server](../Scenes/Server) — сцена выделенного сервера. Иерархия, модели и камеры доступны в Edit Mode. Полный цикл игры запускается из **Main**. Для отдельной демонстрации выберите её в меню **Spell Brawl** и нажмите **Play**.

| Сцена | Как открыть | Состав и назначение |
| --- | --- | --- |
| [Main](../Scenes/Game/Main.unity) | Open game | Главное меню, подключение, камера с GameEntry и LocalGame, примерочная, навигация, диалоги и пауза |
| [Lobby](../Scenes/Game/Lobby.unity) | Создать игру или войти по коду | Состав комнаты, приглашение, команды и запуск |
| [Wardrobe](../Scenes/Game/Wardrobe.unity) | Изменить облик | Выбор цвета и экипировки. Для отдельного просмотра есть копия примерочной |
| [Preparation](../Scenes/Game/Preparation.unity) | Начать быструю игру или запустить матч из лобби | Семь шагов выбора карт |
| [Battle](../Scenes/Game/Battle.unity) | Завершить драфт | Отсчёт, бой, наблюдение и результаты. Под объектом World расположены три арены, десять магов и SpellView. В редакторе есть камера для просмотра арены |
| [Settings](../Scenes/Game/Settings.unity) | Открыть настройки | Звук, графика и управление с возвратом к предыдущему экрану |
| [SpellGallery](../Scenes/Debug/SpellGallery.unity) | Inspect spells | Арена и четыре мага. Демонстрации 33 заклинаний, включая базовую «Искру», 10 ульт и 16 предметов. Выбор карточки запускает демонстрацию. Её можно остановить и повторить |
| [EffectGallery](../Scenes/Debug/EffectGallery.unity) | Inspect effects | Арена и один маг для просмотра 12 эффектов. Режим «Вместе» позволяет сочетать несколько эффектов |
| [ModelGallery](../Scenes/Debug/ModelGallery.unity) | Inspect models | Примерочная с теми же моделями, что в Main. Отладка бега, атаки, исчезновения мага и падения шляпы |
| [DedicatedServer](../Scenes/Server/DedicatedServer.unity) | Open dedicated server | Комнаты, расчёт матчей и раздача собранной веб-игры |

### Загрузка экранов

При запуске клиента загружается только **Main**. Она остаётся загруженной на протяжении игры и отвечает за ввод, соединение и камеру. [ScreenLayers](../Scripts/Local/ScreenLayers.cs) и [DocumentView](../Scripts/Local/DocumentView.cs) загружают нужную сцену в режиме Additive при переходе на экран. Когда игрок покидает экран, клиент выгружает его сцену.

Сцена **Settings** открывается поверх текущего экрана. Пока игрок настраивает игру, исходная сцена остаётся загруженной. При закрытии настроек выгружается только Settings. Например, можно вернуться в Wardrobe к незавершённой примерке.

Проверить загрузку можно в **Hierarchy** в Play Mode. После каждого перехода дождитесь завершения загрузки и выгрузки.

| Действие | Загруженные сцены |
| --- | --- |
| Открыть игру без сохранённого места в комнате | Main |
| Начать быструю игру | Main, Preparation |
| Открыть настройки во время драфта | Main, Preparation, Settings |
| Закрыть настройки до завершения драфта | Main, Preparation |
| Завершить выбор карт и перейти к отсчёту | Main, Battle |
| Выйти в главное меню | Main |

В [примерочной](../Scripts/Core/DressingRoom.cs) стоят подставка и шесть моделей мага, по одной на цвет. Одновременно видна одна. Когда готовы Battle и первый снимок матча, [WorldView](../Scripts/Core/WorldView.cs) включает нужную арену и назначает участникам модели. При выходе из Battle клиент освобождает объекты боя вместе со сценой. При повторе одиночного матча снова открывается Preparation, при возврате сетевой комнаты в лобби — Lobby. Как менять внешний вид, см. в [руководстве по графике](VisualAssets.md).

### Галереи и сервер

В [серверную сборку](../Editor/ServerBuild.cs) входит только DedicatedServer. Галереи доступны в редакторе. У каждой есть встроенные настройки. Для камер Main и трёх галерей важен порядок двух AudioSource. Первый воспроизводит звуки интерфейса, второй — боя.

В **EffectGallery** и **SpellGallery** каталог занимает 45% ширины слева на всю высоту окна. Справа находятся сцена и кнопки воспроизведения. В **EffectGallery** вращайте модель мышью и меняйте масштаб колёсиком. Пробел ставит просмотр на паузу, `R` повторяет эффект. В **ModelGallery** клавиша `W` включает и выключает бег, пробел запускает атаку, а `D` показывает исчезновение мага и падение шляпы.

Поле **Death Duration** в инспекторе [MageAnimationSettings](../Settings/Resources/MageAnimationSettings.asset) задаёт длительность анимации смерти и задержку перед переходом к наблюдению. По умолчанию это 3 секунды. Ноль отключает анимацию и задержку. Настройка общая для арены и отладочной сцены ModelGallery.

[Боевые механики и комбо](mechanics.md) и [таблица для Excel](Spell-Brawl.xlsx) описывают эффекты, сочетания и параметры предметов.

## Устройство проекта

- [Simulation](../Scripts/Simulation) содержит боевую модель, карты и драфт. Сборка `SpellBrawl.Simulation` компилируется без UnityEngine. Её используют клиент, сервер и [утилита баланса](../../../Tools/Balance/README.md).
- В [Local](../Scripts/Local) находятся привязки UI Toolkit, ввод через Input System, звук и клиент комнат. [Galleries](../Scripts/Galleries) содержит контроллеры демонстраций заклинаний, эффектов и экипировки для редактора.
- [Networking](../Scripts/Networking) передаёт команды и снимки состояния через Unity Transport по WebSocket. Сервер подтверждает действия и пересылает быстрые команды другим игрокам. Если WebSocket на выделенном сервере недоступен, клиент переходит на UnityWebRequest и HTTP.
- [Server](../Scripts/Server) ведёт комнаты, сохраняет состояние и принимает статистику матчей. Закрытые каталоги данных хранятся вне `Web`. Для локальной игры они не нужны.
- [Settings](../Settings) хранит URP, настройки сети и анимации. [Art](../Art) содержит меши, материалы, шейдеры, шрифты и изображения. В [Audio](../Audio) находятся записи звуков, в [Plugins/WebGL](../Plugins/WebGL) браузерные адаптеры.
- [Prefabs](../Prefabs) содержит модели, арены, снаряды и элементы интерфейса. См. [работу с префабами](VisualAssets.md), [сетевой цикл](Networking.md) и [профили клиентов](Platforms.md).

## Интерфейс

Во вкладке **Scene** справа внизу виден уменьшенный макет 1280 × 720. В списке над ним выберите экран, затем нажмите **Открыть UXML**. Стрелка переносит макет в другой угол, кнопка рядом разворачивает его на всю доступную область с учётом пропорций окна или возвращает к прежнему размеру. Крестик скрывает макет. Вернуть его можно через **Spell Brawl → UI Preview → Show in Scene View**.

Во вкладке **Game** та же страница показана в размере игрового окна. Чтобы видеть только изображение с камеры, снимите флажок **Spell Brawl → UI Preview → Show in Game View**. Эта настройка действует в Edit Mode. При открытии Battle по умолчанию виден HUD на фоне арены. Для просмотра выбора карт откройте **Preparation**.

В меню макета выберите состояние открытой сцены. Например, в Main можно открыть ввод кода, в Lobby посмотреть экран гостя, в Battle переключиться на **Touch HUD** или итоги. **Default** возвращает исходный вид. Галереи открываются со своим интерфейсом. Для воспроизведения заклинаний и анимаций нажмите **Play**.

Открывайте документы из [UI](../UI) в **Window → UI Toolkit → UI Builder**. [Main](../UI/Main.uxml), [Lobby](../UI/Lobby.uxml), [Wardrobe](../UI/Wardrobe.uxml), [Preparation](../UI/Preparation.uxml), [Settings](../UI/Settings.uxml), [Battle](../UI/Battle.uxml) и [Overlay](../UI/Overlay.uxml) подключены к сценам через `UIDocument` и используют одну [панель](../UI/GamePanel.asset). Стили по умолчанию задаёт [Game.uss](../UI/Game.uss). Внутри экрана находятся отдельные шаблоны, например [выбор карт](../UI/Battle/Draft.uxml) и [настройки](../UI/Overlay/Settings.uxml). Имена элементов служат ключами привязки. Для изменения названия элемента обновите его обращения в контроллере и тестах.

В Main и трёх галереях размещены экземпляры [Overlay.prefab](../Prefabs/UI/Overlay.prefab). Префаб подключает навигацию, меню паузы и диалоги. [DocumentView](../Scripts/Local/DocumentView.cs) обрабатывает общий ввод и масштаб панели. Во время игры Overlay остаётся в Main поверх игровых экранов. В [галереях](../UI/Galleries) документ Gallery отображает содержимое конкретной сцены, а отдельный UIDocument открывает настройки без загрузки сцены Settings.

Оба экрана выбора экипировки открывают один [Outfit.uxml](../UI/Frontend/Outfit.uxml). Шапка, плащ и посох используют [OutfitRack.uxml](../UI/Frontend/OutfitRack.uxml). Переключатель [Switch.uxml](../UI/Overlay/Switch.uxml) общий для лобби и настроек.

### Кнопки и ячейки

Добавьте на экран нужный шаблон из таблицы. Все экземпляры размещены в UXML через `ui:Instance`. [PrefabSlot](../Scripts/Local/PrefabSlot.cs) заполняет примеры в редакторе. У префаба и шаблона один документ с содержимым кнопки. Чтобы изменить все экземпляры, откройте в UI Builder документ из последнего столбца. Положение конкретной кнопки и доступную ширину задайте на её экране.

| Назначение | Шаблон для вставки | Префаб | Содержимое |
|---|---|---|---|
| Кнопка действия, включая стрелки и закрытие окна | [Button](../UI/Components/Button.uxml) | [ActionButton](../Prefabs/UI/ActionButton.prefab) | [Action](../UI/Components/Action.uxml) |
| Ячейка в строке драфта, каталоге SpellGallery и гардеробе | [SelectionSlot](../UI/Components/SelectionSlot.uxml) | [SelectionSlot](../Prefabs/UI/SelectionSlot.prefab) | [SelectionCell](../UI/Components/SelectionCell.uxml) |
| Способность или предмет на панели боя | [HudSlot](../UI/Battle/HudSlot.uxml) | [GameplaySlot](../Prefabs/UI/GameplaySlot.prefab) | [GameplaySlot](../UI/Battle/GameplaySlot.uxml) |
| Крупная карточка предложения в драфте | [Card](../UI/Components/Card.uxml) | [SpellButton](../Prefabs/UI/SpellButton.prefab) | [Spell](../UI/Components/Spell.uxml) |

В [Controls.uss](../UI/Components/Controls.uss) меняйте общие размеры до масштабирования. Переменная `--control-size` задаёт высоту кнопки 48 и через `--slot-size` сторону ячейки и области иконки. Внутренние отступы `--control-padding` составляют по 10 со всех сторон. Для рисунка `--icon-side` остаётся 28 × 28. Кнопки с иконками и боевые ячейки используют общую рамку толщиной 2 внутри этих 48 × 48. Подпись клавиши располагается под рамкой. При изменении отступов пересчитайте размер рисунка и смещение `.command-icon`, чтобы отступы кнопки и иконки не складывались. Центр иконки на кнопке отстоит от левого края на 24 независимо от длины текста. Класс `square` подходит для кнопки без текста. Класс `primary` меняет только цвета. Подписи кнопок используют размер 16. Для всего игрового UI используется [SpellBrawl.ttf](../Art/Fonts/Resources/SpellBrawl.ttf). Сохраняйте регистр перевода.

Для предпросмотра в UI Builder удобно задать холст 1280 × 720. Задайте примеры в атрибутах `caption`, `icon`, `card` и `shortcut` у PrefabSlot. Во время игры контроллеры подставляют перевод, состояние и данные матча. GamePanel масштабирует одну разметку на ПК и телефоне с учётом безопасной области. Области нажатия следуют за элементами. Стики и кнопки сенсорного управления находятся в [Hud.uxml](../UI/Battle/Hud.uxml).

Для крупных иллюстраций в драфте и SpellGallery предназначен общий [CardArt.uxml](../UI/Components/CardArt.uxml). Карточки получают изображение по идентификатору карты из [Icons/Cards](../Art/UI/Resources/Icons/Cards). Остальные папки [Icons](../Art/UI/Resources/Icons) отвечают за меню, экипировку и статусы. Для замены сохраните имя файла и его `.meta`. У изображений для шейдера статусов оставьте включённым Read/Write.

## Быстрые проверки

При открытом проекте выполняйте команды из его корня. После завершения каждого сеанса тестов команда `test status` показывает результат и ошибки.

```sh
unity status --project-path "$PWD"
unity recompile --project-path "$PWD"
unity command --project-path "$PWD" test run --mode editor --async-tests
unity command --project-path "$PWD" test status --detail failures
unity command --project-path "$PWD" test run --mode playmode --async-tests
unity command --project-path "$PWD" test status --detail failures
node --test Assets/SpellBrawl/Tests/Browser~/*.cjs
dotnet run -c Release --project Tools/Balance -- verify
dotnet run -c Release --no-build --project Tools/Balance -- run --seed 42 --matches 10000 --workers 4
```

[SceneStageTests](../Tests/SceneStageTests.cs) проверяет состав сцен до запуска. [SceneTests](../Tests/PlayMode/SceneTests.cs) проверяет переключение между примерочной, боем и галереями. [DocumentSceneTests](../Tests/PlayMode/DocumentSceneTests.cs) проверяет путь от главного меню до боя и обратно, включая выгрузку сцен. [ResultFlowTests](../Tests/PlayMode/ResultFlowTests.cs) проходит повторный бой и выход с экрана результатов. Для сравнения двух вариантов параметров используйте [парные прогоны](../../../Tools/Balance/README.md).

## Версии и сборки

Перед выпуском один раз повысьте версию в меню **Spell Brawl → Version** по [правилам проекта](../../../AGENTS.md). Команда повышения версии обновляет и заголовок [спецификации](Specification/README.md). При расхождении сборка останавливается. Проверьте требования и выполните `python Tools/Spec/check.py --write`, затем `python Tools/Spec/check.py`. После изменения версии пересоберите веб-клиент и сервер из одной ревизии. Повторные сборки того же релиза сохраняют версию из Player Settings. Перед упаковкой выполните **Spell Brawl → Version → Validate**.

Выберите платформу в **File → Build Profiles**. Команды сборки и [упаковки](../Editor/PackageBuild.cs) находятся в меню **Spell Brawl → Build**.

| Команда | Результат | Содержимое |
| --- | --- | --- |
| Web player | `Builds/Web` | Веб-клиент |
| Linux Dedicated Server | `Builds/Server` | Выделенный сервер для Linux |
| Local macOS server | `Builds/LocalServer` | Приложение для локального запуска сервера на Mac |
| Pack website | `Builds/Spell-Brawl-Web.zip` | Готовые сборки Web и Linux для [размещения на Linux с HTTPS и WSS](Hosting.md) |
| Pack itch.io | `Builds/Spell-Brawl-Itch.zip` | Веб-клиент с `index.html` в корне архива |
| Export Unity project | `Builds/Spell-Brawl-Unity.zip` | Исходники, настройки, пакеты, тестовые данные и документация без кэша, локальных видеозаписей и готовых сборок |

После изменения кода пересоберите веб-клиент и сервер Linux перед **Pack website**.

## Локальная проверка сети

Нажмите **Play + Server** на панели Unity или выберите **Spell Brawl → Play with Local Server**. Если кнопка скрыта, включите **Play with Local Server** в списке элементов верхней панели.

Откроется Main. Если оба порта свободны, редактор запустит сервер на время Play Mode. Отдельная сборка сервера для этого не нужна. Если сервер уже запущен, игра использует его и оставит работать после Stop. Если занят только один порт, в Console появится предупреждение.

Для входа из браузера соберите **Web player** в `Builds/Web`. В редакторе нажмите «Создать игру» и откройте ссылку из лобби в браузере на этом же компьютере. Пока встроенный сервер работает, не ставьте редактор на паузу.

Обычный **Play** в Main запускает только клиент. Адрес для него задаётся через **F8** в главном меню. Отдельный запуск **Play + Server** начинает с локального адреса, а изменения через F8 действуют только до Stop.

Если нужны только клиенты в браузере, можно запустить в редакторе сцену **DedicatedServer**. На macOS можно собрать **Local macOS server** и запустить его отдельным процессом из корня проекта.

```sh
"Builds/LocalServer/SpellBrawl.app/Contents/MacOS/Spell Brawl" \
  -batchmode -nographics -webRoot "$PWD/Builds/Web" \
  -roomData "$PWD/Library/SpellBrawl/NativeRooms" -logFile -
```

Запускайте только один экземпляр сервера на пару портов. По умолчанию [сервер](../Scripts/Server/DedicatedServer.cs) слушает HTTP на `127.0.0.1:4174` и WebSocket на `127.0.0.1:7777`.

Откройте [локальную игру](http://127.0.0.1:4174/). Для дуэли на одном компьютере создайте комнату в первой вкладке, отключите заполнение свободных мест ботами и откройте ссылку-приглашение во второй. Для дополнительных игроков в одном профиле задайте разные имена мест, например `?room=ABCDE&seat=2` и `?room=ABCDE&seat=3`. Вкладки с одинаковым адресом используют одно место. Настройки облика и языка общие для профиля.

### Windows — отдельный процесс сервера

Для работы сервера независимо от Play Mode запустите его отдельным процессом. По умолчанию клиент в редакторе обращается к `http://127.0.0.1:4174/api`.

Для сборки сервера остановите Play, выберите Windows и выполните в PowerShell из корня проекта при открытом редакторе с Unity Pipeline. Дождитесь `completed` и `Succeeded` в ответе второй команды. Для гостя также соберите **Web player**.

```powershell
unity command build run --target StandaloneWindows64 --output-path Builds/LocalServerWindows/SpellBrawlServer.exe --scenes '["Assets/SpellBrawl/Scenes/Server/DedicatedServer.unity"]' --confirm true
unity command build status
```

Для повторной проверки с готовыми сборками достаточно запустить сервер и дождаться строки `Spell Brawl server ready` в `Logs/InviteCheckServer.log`.

```powershell
$server = Start-Process -FilePath .\Builds\LocalServerWindows\SpellBrawlServer.exe -WindowStyle Hidden -PassThru -ArgumentList "-batchmode -nographics -webRoot `"$PWD\Builds\Web`" -roomData `"$PWD\Library\SpellBrawl\InviteCheckRooms`" -logFile `"$PWD\Logs\InviteCheckServer.log`""
```

В редакторе запустите **Main**, нажмите «Создать игру» и откройте скопированную ссылку в браузере. В лобби должно стать два игрока без дополнительных нажатий гостя. После перезагрузки вкладки число игроков должно остаться прежним. Завершив проверку, выйдите из комнаты и остановите процесс из того же PowerShell командой `Stop-Process -Id $server.Id`.

## Публикация на itch.io

1. В меню **Spell Brawl → Build** выполните **Web player**, затем **Pack itch.io**. Проверить архив можно через **Spell Brawl → Tests → Check itch.io package**.
2. Загрузите `Builds/Spell-Brawl-Itch.zip` в проект типа **HTML** на itch.io. Укажите, что файл запускается в браузере. Для встроенной игры подойдёт окно 1280 × 720. Подробнее в [инструкции itch.io](https://itch.io/docs/creators/html5).
3. Создайте комнату и передайте код второму игроку. На доменах itch.io, itch.zone, itch.ovh и chatgpt.site игра автоматически [выбирает Unity Relay](../Scripts/Networking/RelayPlay.cs). Для проверки на другом сайте добавьте к адресу `?network=relay`. [Локальная проверка](http://127.0.0.1:4174/?network=relay) работает после запуска сервера раздачи файлов.

Для [Unity Relay](../Scripts/Networking/RelayAllocation.cs) используется проект Spell Brawl в Unity Cloud. Вход анонимный. При создании комнаты первый игрок запускает серверную симуляцию в памяти своей вкладки. До девяти гостей подключаются через Unity Transport по защищённому WebSocket.

Держите вкладку хоста открытой и активной. При её перезагрузке или выходе хоста комната закроется. Пока комната открыта, гость может вернуться, если браузер сохранил состояние игры. В режиме Relay отключены запросы к серверу статистики и резервное сохранение места в cookie.

### Яндекс Метрика на itch.io

При запуске игры [загрузчик Метрики](../Plugins/WebGL/Metrica.jslib) отправляет один просмотр [страницы Spell Brawl](https://melongeno.itch.io/spell-brawl). Адрес файла внутри iframe меняется после каждой загрузки сборки. В настройках счётчика используйте постоянный адрес `melongeno.itch.io/spell-brawl`. Простое открытие страницы без запуска игры не считается просмотром в этом счётчике.

Для [событий игры](../Scripts/Local/LocalStatistics.cs) используются семь целей типа «JavaScript-событие».

| Событие | Цель |
| --- | --- |
| Вход в комнату | `sb_room` |
| Выбор карты | `sb_pick` |
| Начало боя | `sb_round_start` |
| Игра с другими людьми | `sb_pvp` |
| Завершение боя | `sb_round_end` |
| Победа | `sb_win` |
| Досрочный выход | `sb_exit` |

Переподключение учитывается как параметр визита. Названия карт в [отчётах](../Scripts/Local/MetricaReport.cs) русские при любом языке игры.

Игра не включает в события имена игроков, адреса приглашений, коды комнат и ключи восстановления. Вебвизор, карты кликов и отслеживание форм в коде выключены. Локальные сборки и другие площадки не подключают этот счётчик.

Запустите тест из корня проекта, чтобы проверить загрузчик и очередь целей без отправки данных.

```sh
node --test Assets/SpellBrawl/Tests/Browser~/Metrica.test.cjs
```

## Тесты

В **Window → General → Test Runner** запустите **Edit Mode** и **Play Mode**. В Edit Mode [тест повторов](../Tests/CombatReplayTests.cs) сверяет состояние и события по тактам в 227 записанных боях. Участники, команды и ожидаемые результаты хранятся в [Battles.bin](../Tests/Fixtures~/Battles.bin). В [Play Mode](../Tests/PlayMode) проверяются переходы между сценами, одиночный матч и дуэль на отдельном порту Unity Transport. Этим тестам не нужен внешний сервер.

Для [браузерных тестов](../Editor/WebTests.cs) запустите локальный сервер с актуальной веб-сборкой. Нужен Chromium или Chrome. Путь к исполняемому файлу можно передать в переменной окружения `SPELL_CHROME`. Выберите проверку в меню **Spell Brawl → Tests**. Снимки сохраняются в `Logs/Smoke`.

- **Check Web player** запускает два независимых сеанса. Тест проверяет открытие главного меню по старым ссылкам на галереи, сохранение облика, быструю игру, автоматический вход по приглашению, драфт, подтверждение действий и перезагрузку в лобби и бою.
- **Check two tabs** проводит ту же дуэль в одном временном профиле. Перед перезагрузками тест удаляет IndexedDB и local storage игры только в этом профиле. Гость должен восстановить своё место по cookie, сохранив карты и подтверждённые действия.
- **Check Unity Relay** запускает два отдельных профиля браузера, использует реальные службы Unity и требует доступа в интернет. Тест проверяет создание комнаты, вход гостя, драфт, действия в бою и восстановление места гостя. Проверка завершается ошибкой, если клиент обращается к локальному серверному API или использует незащищённое соединение с Relay.

Для проверки архива itch.io распакуйте его во вложенную папку локального статического сайта. До запуска редактора укажите адрес страницы в переменной окружения `SPELL_RELAY_TEST_URL`, например `http://127.0.0.1:4185/html/234/index.html`. В этом варианте **Check Unity Relay** вводит код комнаты с клавиатуры. Без переменной тест открывает ссылку-приглашение.
