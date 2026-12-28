# Запуск и границы приложения

[Спецификация Spell Brawl](../README.md)

Состав экранов описан в [CHG-005](../Changes/CHG-005.md), структура папок и загрузка по требованию — в [CHG-007](../Changes/CHG-007.md).

Игрок входит через Main. GameEntry отвечает за параметры запуска, LocalGame управляет сессией. Состояние матча поступает через SoloSession либо RoomClient. WorldView отображает общий для обоих вариантов снимок. Клиентский код отделён от чистой библиотеки Simulation. DedicatedServer имеет собственную точку входа.

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| CORE-01 | PLAY | В Main разместить GameEntry и LocalGame на игровой камере. Обработать параметры запуска до инициализации клиента. Главное меню находится в Main. При обычном запуске загружена только Main. При переходе загрузить дополнительно нужную сцену Lobby, Wardrobe, Preparation или Battle, выгрузить предыдущую и освободить ссылки на её интерфейс. Настройки загружать по запросу поверх текущего экрана, отключая ввод под ними. При закрытии выгрузить Settings. При выгрузке Main освободить загруженные им сцены и их объекты. В клиентскую сборку входят только эти шесть сцен. | GameEntry LocalGame ScreenLayers DocumentView OverlayDocument WorldView ClientBuild | Gameplay.ClientBuildStartsWithMain SettingsUi.GuestLobbyLoadsOnlyUntilTheDraft SettingsUi.EscapeDoesNothingOnHomeAndClosesSettingsOpenedWithGear SettingsUi.CharacterPickerHidesNavigationAndClosesWithCross SceneStage.ScenesContainTheirStageBeforePlay DocumentScene.QuickPlayLoadsOnlyTheCurrentScreen |
| CORE-02 | ACCESS | При первом запуске параметр lang=en или lang=ru задаёт язык только при отсутствии сохранённого выбора. Тестовый режим testing=1 действует лишь на loopback. | GameEntry | review |
| CORE-03 | PLAY | После загрузки экрана должна быть видна ровно одна арена. До боя показывать арену примерочной, в бою и на экране итогов — арену из WorldView. При возврате домой восстанавливать примерочную. При уходе с арены выгружать Battle вместе с миром и боевым интерфейсом. Для повтора после нового драфта загружать Battle заново. Переход в другую галерею освобождает объекты предыдущей. Смена представления не запускает второй авторитетный бой. | WorldView DressingRoom LocalGame Gallery | Scene.MovingBetweenScenesReleasesThePreviousWorld Scene.QuickPlayCanDraftAndReturnToMain |
| CORE-04 | DEV | Ядро Simulation должно работать вне Unity и сетевого транспорта. Тестовой сборке открыт внутренний API клиента. Контракт зависимости проверять также сборкой консольного инструмента. | AssemblyInfo Match | SimulationRules.CoreCanRunWithoutUnityAndTransport |

## Переход между сценами

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| CORE-07 | PLAY | Пока сцена загружается, отображать «Загрузка…». При смене цели до завершения загрузки не показывать отменённую страницу и выгрузить её. При быстром повторном входе дождаться окончания выгрузки без создания дубликата. При закрытии Main завершить освобождение и для незаконченных загрузок. | DocumentView ScreenLayers LocalGame OverlayDocument | Scene.ReturningHomeDuringLoadingDiscardsThePendingScreen DocumentScene.QuickPlayLoadsOnlyTheCurrentScreen Scene.QuickPlayCanDraftAndReturnToMain |

## Отображение снимков

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| CORE-05 | PLAY | После получения первого снимка и загрузки Battle выбрать арену из сцены и назначить участникам готовые модели. Скрыть свободные места. В режиме без прогноза сглаживать смещения до 3 м по совпадающим идентификаторам. При активном прогнозе не добавлять второй слой этого сглаживания. | LocalGame ScreenLayers WorldView Prediction | Scene.QuickPlayCanDraftAndReturnToMain Prediction.ShortSwapBypassesSmoothingForBothCharacters |

## Состав сцен до запуска

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| CORE-06 | DEV | Сохранить в Main и ModelGallery примерочную с 26 местами для предпросмотра в порядке героев из SIM-04 и вложенным префабом Arena. Разместить героя на уровне земли без подставки. Фоновая арена использует собственное время и полный радиус 24 м независимо от состояния последнего боя. В Battle сохранить World с тремя аренами, десятью магами и SpellView. В SpellGallery и EffectGallery разместить по одной арене и SpellView, магов соответственно четыре и один. В пяти дополнительных сценах камеры и дубли навигации, в Wardrobe копия примерочной, а в Lobby, Preparation и Settings фоновые арены находятся под корнем EditorOnly. Они служат только для просмотра в редакторе. При игре из Main работает одна игровая камера. В DedicatedServer нет клиентского мира. | DressingRoom WorldView DocumentView LocalGame Gallery MageModel SpellView ArenaView | SceneStage.ScenesContainTheirStageBeforePlay SceneStage.MenuArenaStaysBehindThePreviewAndHasItsOwnClock SceneStage.PreviewFramesTheFeetAndRetainsEachSkinsPose SceneStage.EachPlayerSceneOwnsItsScreenBeforePlay Scene.QuickPlayCanDraftAndReturnToMain Scene.MovingBetweenScenesReleasesThePreviousWorld |

[Сцены и порядок запуска](../../Development.md) · [Профили клиентов](../../Platforms.md).
