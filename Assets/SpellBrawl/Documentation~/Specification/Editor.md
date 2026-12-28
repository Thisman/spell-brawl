# Редактор, поставка и эксперименты

[Спецификация Spell Brawl](README.md)

## Поставка

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| REL-01 | OPS | Единственная версия релиза хранится в PlayerSettings.bundleVersion в форме MAJOR.MINOR.PATCH без суффиксов и ведущих нулей. Клиент читает Application.version, редактор ReleaseVersion.Current. Префикс v допускается только при отображении. Заголовок спецификации повторяет номер игры. Команда Bump обновляет оба значения. Validate, предварительная проверка сборки и Tools/Spec/check.py отклоняют несовпадение. | ReleaseVersion LocalStatistics | ReleaseVersion.RejectsMalformedOrNonReleaseNumbers ReleaseVersion.RepeatedBuildChecksKeepTheVersionDisplayedInGame |
| REL-02 | OPS | Сопоставить весь набор изменений с предыдущим выпуском. Один раз поднять старшую затронутую часть, обнулить младшие. Исправление совместимо с patch, новая совместимая функция требует minor, несовместимость требует major. Проверки, сборка и упаковка номер сохраняют. | ReleaseVersion PackageBuild | ReleaseVersion.BumpOnlyResetsLowerComponents |
| REL-03 | OPS | Пять клиентских профилей используют только сцены из Scenes/Game в порядке Main, Lobby, Wardrobe, Preparation, Battle, Settings. Исключить Scenes/Debug и Scenes/Server. Цели WebGL, Windows x64, macOS, Android ARM64, проект Xcode для iOS и iPadOS. Неизвестная цель должна быть отвергнута до перезаписи сборки. | ClientBuild WebBuild | Gameplay.ClientBuildStartsWithMain Gameplay.NonPlayerScenesStayOutOfClientBuild ClientBuild.ProfilesShareOnlyPlayerScenesAndPreserveTheReleaseVersion ClientBuild.UnknownTargetCannotSilentlyOverwriteAnExistingBuild |
| REL-04 | OPS | Выделенная сборка Linux x64 и локальный macOS-сервер используют только Scenes/Server/DedicatedServer.unity. После смены версии пересобрать веб-клиент и сервер из одной ревизии и выполнить Validate до упаковки. | ServerBuild ReleaseVersion | review |
| REL-05 | OPS | Раздельно упаковывать сайт, itch.io и исходники проекта. Для itch.io проверять состав, уникальность и непустоту файлов, относительные ссылки и отсутствие базового URL. Архив исходников сохраняет версию выпуска. | PackageBuild | review |
| REL-06 | DEV | В редакторе доступны проверки Web, двух вкладок и Relay в Chromium с настоящим вводом. Сохранять результаты в Logs/Smoke. Прогон JS-мостов отдельно не проверяет сборку. | WebTests | review |
| REL-07 | DEV | Сборщик визуальных префабов восстанавливает недостающие модели, арены и снаряды. В инспекторах доступны предпросмотр мага и снаряда. Цветовое оформление мага в Edit Mode сохраняет исходные материалы. Параметры предпросмотра не записываются в профиль игрока. | VisualPrefabBuilder ArenaBuilder MageBuilder MageModelEditor ProjectileViewEditor MageModel MageParts | VisualPrefab.WardrobeAndBattleUseEditableMeshesForAllEquipment MageModel.ScenePreviewChangesColorWithoutReplacingMaterialAssets |
| REL-08 | DEV | До запуска в каждой из шести клиентских сцен показывать её экран, в SpellGallery, EffectGallery и ModelGallery из Scenes/Debug — соответствующую галерею. В Scene виден компактный макет с примерами подписей, иконок и карточек. Можно сменить страницу, открыть её UXML, перенести макет в другой угол, развернуть на всю доступную область с сохранением пропорций элементов и скрыть. В Game виден тот же экран поверх вида камеры. Окно ввода кода доступно в Main, выбор карт в Preparation, вкладки настроек в Settings. При отдельном открытии Battle видна арена. Видимость UI в Scene и Game переключается независимо. Предпросмотр не меняет файлы сцены и данные игрока. В DedicatedServer клиентского интерфейса нет. | SceneUiPreview PrefabSlot | SceneStage.EachPlayerSceneOwnsItsScreenBeforePlay ScreenDocument.DocumentsShowSampleContentBeforePlay HudDocument.DraftAndResultsShowTheirDataInEditMode DocumentScene.QuickPlayLoadsOnlyTheCurrentScreen |

## Анализ баланса

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| BAL-01 | DEV | Консольный проект использует ту же Simulation без Unity. verify проигрывает Battles.bin и проверяет повторяемость, параллелизм, возобновление серии, тайм-аут и изоляцию вариантов. | Program Verification Experiment Match SpellTuning | balance |
| BAL-02 | DEV | В run проводить бои от 2 до 10 ботов в режиме «Каждый сам за себя» с заданной картой и seed. Любой другой режим отклонять. В compare для двух вариантов сохранять идентичные исходные условия пары. Изменять коэффициенты урона и перезарядки выбранной активной карты у всех владельцев только в варианте B. | Program Experiment SpellTuning | balance |
| BAL-03 | DEV | Выгружать сводку JSON и по запросу строки CSV в порядке номеров. Тайм-аут исключает незавершённый бой и неполную пару из сравнения. Код выхода 2 при тайм-аутах, 1 при ошибке, 0 при успехе. Статистика ботов не измеряет опыт людей. | Report Program Experiment | balance |

[Регламент версий](../../../../AGENTS.md) · [Сборки](../Platforms.md) · [Публикация](../Development.md) · [Баланс](../../../../Tools/Balance/README.md).
