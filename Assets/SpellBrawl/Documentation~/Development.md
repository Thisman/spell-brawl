# Разработка Spell Brawl

[Спецификация и карта систем](Specification/README.md) · [Изменение механики](Specification/Change.md) · [Проверки требований](Specification/Verification.md)

## Запуск в Unity

Откройте в Unity Hub папку `spell-brawl` в [Unity 6000.7.0f1](../../../ProjectSettings/ProjectVersion.txt). Выберите **Spell Brawl → Open game**, нажмите **Play** и выберите «Быстрая игра». Локальный бой с девятью ботами работает без сервера. Для вкладки **Game** подойдёт разрешение 1280 × 720. На компьютере минимальный размер окна веб-игры составляет 768 × 600. На телефоне и планшете нужна горизонтальная ориентация.

Unity Package Manager устанавливает зависимости из [Packages/manifest.json](../../../Packages/manifest.json). Проект использует Universal Render Pipeline 17.7.0 с MSAA 4×, Unity Input System 6.7.0, Unity Transport 6.7.0 и Unity Multiplayer Services 2.6.0. Для веб-сборки установите **Web Build Support**, для выделенного сервера на Linux — **Linux Dedicated Server Build Support**.

В **Project Settings → Player → Active Input Handling** выбран **Input System Package (New)**. Если редактор был открыт во время перехода с Input Manager, сохраните сцену и один раз перезапустите редактор.

## Сцены

Выберите сцену в меню **Spell Brawl**, перейдите на вкладку **Game** и нажмите **Play**.

| Сцена | Пункт меню | Что доступно после запуска |
| --- | --- | --- |
| [Main](../Scenes/Main.unity) | Open game | Камера, сессия, сетевой клиент и общий слой диалогов, паузы и настроек |
| [Frontend](../Scenes/Frontend.unity) | Загружается из Main | Главное меню, выбор облика, подключение и комната |
| [Battle](../Scenes/Battle.unity) | Загружается из Main | Драфт, интерфейс боя, наблюдение и результаты |
| [Spells](../Scenes/Spells.unity) | Inspect spells | Демонстрации 33 заклинаний, включая базовую «Искру», 10 ульт и 16 предметов. Выбор карточки запускает демонстрацию. Её можно остановить и повторить |
| [Effects](../Scenes/Effects.unity) | Inspect effects | Просмотр 12 эффектов на одном маге. Режим «Вместе» позволяет сочетать несколько эффектов |
| [Customization](../Scenes/Customization.unity) | Inspect models | Отладка модели и анимаций бега, атаки, исчезновения мага и падения шляпы |
| [DedicatedServer](../Scenes/DedicatedServer.unity) | Open dedicated server | Комнаты, расчёт матчей и раздача собранной веб-игры |

Клиент начинает с Main. [ScreenLayers](../Scripts/Local/ScreenLayers.cs) асинхронно подгружает два документа отдельными сценами в режиме Additive. При смене фазы меняется видимость документов. Камера, ввод и соединение принадлежат Main. В [серверную сборку](../Editor/ServerBuild.cs) входит только DedicatedServer. Отладочные сцены Spells, Effects и Customization доступны в редакторе.

В **Effects** вращайте модель мышью и меняйте масштаб колёсиком. Пробел ставит просмотр на паузу, `R` повторяет эффект. В **Customization** клавиша `W` включает и выключает бег, пробел запускает атаку, а `D` показывает исчезновение мага и падение шляпы.

Поле **Death Duration** в инспекторе [MageAnimationSettings](../Settings/Resources/MageAnimationSettings.asset) задаёт длительность анимации смерти и задержку перед переходом к наблюдению. По умолчанию это 3 секунды. Ноль отключает анимацию и задержку. Настройка общая для арены и отладочной сцены Customization.

[Боевые механики и комбо](mechanics.md) и [таблица для Excel](Spell-Brawl.xlsx) описывают эффекты, сочетания и параметры предметов.

## Устройство проекта

- [Simulation](../Scripts/Simulation) содержит боевую модель, карты и драфт. Сборка `SpellBrawl.Simulation` компилируется без UnityEngine. Её используют клиент, сервер и [утилита баланса](../../../Tools/Balance/README.md).
- В [Local](../Scripts/Local) находятся привязки UI Toolkit, ввод через Input System, звук и клиент комнат. [Galleries](../Scripts/Galleries) содержит контроллеры демонстраций заклинаний, эффектов и экипировки для редактора.
- [Networking](../Scripts/Networking) передаёт команды и снимки состояния через Unity Transport по WebSocket. Сервер подтверждает действия и пересылает быстрые команды другим игрокам. Если WebSocket на выделенном сервере недоступен, клиент переходит на UnityWebRequest и HTTP.
- [Server](../Scripts/Server) ведёт комнаты, сохраняет состояние и принимает статистику матчей. Закрытые каталоги данных хранятся вне `Web`. Для локальной игры они не нужны.
- [Settings](../Settings) хранит URP, настройки сети и анимации. [Art](../Art) содержит меши, материалы, шейдеры, шрифты и изображения. В [Audio](../Audio) находятся записи звуков, в [Plugins/WebGL](../Plugins/WebGL) браузерные адаптеры.
- [Prefabs](../Prefabs) содержит модели, арены, снаряды и кнопки. См. [работу с префабами](VisualAssets.md), [сетевой цикл](Networking.md) и [профили клиентов](Platforms.md).

## Интерфейс

Открывайте документы из [UI](../UI) в **Window → UI Toolkit → UI Builder**. [Frontend](../UI/Frontend.uxml), [Battle](../UI/Battle.uxml) и [Overlay](../UI/Overlay.uxml) подключены к сценам через `UIDocument` и используют одну [панель](../UI/GamePanel.asset). Стили по умолчанию задаёт [Game.uss](../UI/Game.uss). Внутри экрана находятся отдельные шаблоны, например [выбор карт](../UI/Battle/Draft.uxml) и [настройки](../UI/Overlay/Settings.uxml). Имена элементов служат ключами привязки. Для изменения названия элемента обновите его обращения в контроллере и тестах.

В Main, Spells, Effects и Customization размещены экземпляры [Overlay.prefab](../Prefabs/UI/Overlay.prefab). Префаб подключает навигацию, меню паузы и настройки. [DocumentView](../Scripts/Local/DocumentView.cs) обрабатывает общий ввод и масштаб панели. Во время игры Overlay остаётся в Main поверх Frontend и Battle. В [галереях](../UI/Galleries) документ Gallery отображает содержимое конкретной сцены.

Оба экрана выбора экипировки открывают один [Outfit.uxml](../UI/Frontend/Outfit.uxml). Шапка, плащ и посох используют [OutfitRack.uxml](../UI/Frontend/OutfitRack.uxml). Переключатель [Switch.uxml](../UI/Overlay/Switch.uxml) общий для лобби и настроек.

[Button.uxml](../UI/Components/Button.uxml) и [Card.uxml](../UI/Components/Card.uxml) используют [префабы](../Prefabs/UI). Каждый префаб хранит ссылку на документ кнопки. Компонент [PrefabSlot](../Scripts/Local/PrefabSlot.cs) вставляет этот документ в родительскую панель. Для изменения содержимого отредактируйте [Action.uxml](../UI/Components/Action.uxml) или [Spell.uxml](../UI/Components/Spell.uxml). Для изменения конкретного экрана редактируйте его шаблон и USS. Тексты и динамические иконки подставляются при запуске. Геометрия сенсорных зон учитывает размер окна и безопасную область экрана.

В [Components](../UI/Components) лежат пиксельные рамки кнопок и панелей. Размеры углов сохраняются за счёт девятисегментного масштабирования в Game.uss. Золотую кнопку задаёт класс `primary`, компактную — `compact`, стрелку без рамки — `arrow`. На вкладках Spells класс `mixed-case` сохраняет регистр перевода при выборе вкладки.

При выборе заклинания в бою и просмотре ульт и предметов в Spells используется общий шаблон [CardArt.uxml](../UI/Components/CardArt.uxml). Панель способностей в бою и каталог Spells используют один стиль `spell-tile` для кнопок. Карточки получают изображение по идентификатору карты из [Icons/Cards](../Art/UI/Resources/Icons/Cards). Остальные папки [Icons](../Art/UI/Resources/Icons) отвечают за меню, экипировку и статусы. Для замены сохраните имя файла и его `.meta`. У изображений для шейдера статусов оставьте включённым Read/Write.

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

[DocumentSceneTests](../Tests/PlayMode/DocumentSceneTests.cs) проверяет путь от главного меню до боя и обратно, включая выгрузку сцен. [ResultFlowTests](../Tests/PlayMode/ResultFlowTests.cs) проходит повторный бой и выход с экрана результатов. Для сравнения двух вариантов параметров используйте [парные прогоны](../../../Tools/Balance/README.md).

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

После сборки **Web player** запустите в редакторе сцену **DedicatedServer**. На macOS можно собрать **Local macOS server** и запустить его отдельным процессом из корня проекта.

```sh
"Builds/LocalServer/SpellBrawl.app/Contents/MacOS/Spell Brawl" \
  -batchmode -nographics -webRoot "$PWD/Builds/Web" \
  -roomData "$PWD/Library/SpellBrawl/NativeRooms" -logFile -
```

Запускайте только один экземпляр сервера на пару портов. По умолчанию [сервер](../Scripts/Server/DedicatedServer.cs) слушает HTTP на `127.0.0.1:4174` и WebSocket на `127.0.0.1:7777`.

Откройте [локальную игру](http://127.0.0.1:4174/). Для дуэли на одном компьютере создайте комнату в первой вкладке, отключите заполнение свободных мест ботами и откройте ссылку-приглашение во второй. Для дополнительных игроков в одном профиле задайте разные имена мест, например `?room=ABCDE&seat=2` и `?room=ABCDE&seat=3`. Вкладки с одинаковым адресом используют одно место. Настройки облика и языка общие для профиля.

Чтобы проверить один клиент в редакторе и второй в браузере, запустите сервер отдельным процессом и откройте сцену **Main**. Для настройки адреса сервера нажмите **F8** в главном меню игры в редакторе.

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

- **Check Web player** запускает два независимых сеанса. Тест проверяет открытие главного меню по старым ссылкам на галереи, сохранение облика, быструю игру, приглашение, драфт, подтверждение действий и перезагрузку в лобби и бою.
- **Check two tabs** проводит ту же дуэль в одном временном профиле. Перед перезагрузками тест удаляет IndexedDB и local storage игры только в этом профиле. Гость должен восстановить своё место по cookie, сохранив карты и подтверждённые действия.
- **Check Unity Relay** запускает два отдельных профиля браузера, использует реальные службы Unity и требует доступа в интернет. Тест проверяет создание комнаты, вход гостя, драфт, действия в бою и восстановление места гостя. Проверка завершается ошибкой, если клиент обращается к локальному серверному API или использует незащищённое соединение с Relay.

Для проверки архива itch.io распакуйте его во вложенную папку локального статического сайта. До запуска редактора укажите адрес страницы в переменной окружения `SPELL_RELAY_TEST_URL`, например `http://127.0.0.1:4185/html/234/index.html`. В этом варианте **Check Unity Relay** вводит код комнаты с клавиатуры. Без переменной тест открывает ссылку-приглашение.
