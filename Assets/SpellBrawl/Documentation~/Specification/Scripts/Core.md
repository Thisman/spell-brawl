# Запуск и границы приложения

[Спецификация Spell Brawl](../README.md)

Игрок входит через Main. GameEntry отвечает за параметры запуска, LocalGame управляет сессией. Состояние матча поступает через SoloSession либо RoomClient. WorldView отображает общий для обоих вариантов снимок. Клиентский код отделён от чистой библиотеки Simulation. DedicatedServer имеет собственную точку входа.

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| CORE-01 | PLAY | В Main разместить GameEntry и LocalGame на игровой камере. Обработать параметры запуска до инициализации клиента. Загрузить Frontend и Battle как дополнительные сцены. При выгрузке Main освободить загруженные им сцены и их объекты. В клиентскую сборку входят только эти три сцены. | GameEntry LocalGame ScreenLayers WorldView ClientBuild | Gameplay.MainBootsWithTheTwoAdditivePlayerScenes SceneStage.ScenesContainTheirStageBeforePlay DocumentScene.QuickPlayUsesBothDocumentsAndReleasesThemWhenMainUnloads |
| CORE-02 | ACCESS | При первом запуске параметр lang=en или lang=ru задаёт язык только при отсутствии сохранённого выбора. Тестовый режим testing=1 действует лишь на loopback. | GameEntry | review |
| CORE-03 | PLAY | При смене экрана переключать видимость примерочной и мира боя. При выходе из матча сбрасывать его визуальное состояние, сохраняя объекты до выгрузки их сцены. Переход в другую галерею освобождает объекты предыдущей. Смена представления не запускает второй авторитетный бой. | WorldView DressingRoom LocalGame Gallery | Scene.MovingBetweenScenesReleasesThePreviousWorld Scene.QuickPlayCanDraftAndReturnToMain |
| CORE-04 | DEV | Ядро Simulation должно работать вне Unity и сетевого транспорта. Тестовой сборке открыт внутренний API клиента. Контракт зависимости проверять также сборкой консольного инструмента. | AssemblyInfo Match | SimulationRules.CoreCanRunWithoutUnityAndTransport |

## Отображение снимков

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| CORE-05 | PLAY | После получения первого снимка и загрузки Battle выбрать арену из сцены и назначить участникам готовые модели. Скрыть свободные места. В режиме без прогноза сглаживать смещения до 3 м по совпадающим идентификаторам. При активном прогнозе не добавлять второй слой этого сглаживания. | LocalGame ScreenLayers WorldView Prediction | Scene.QuickPlayCanDraftAndReturnToMain Prediction.ShortSwapBypassesSmoothingForBothCharacters |

## Состав сцен до запуска

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| CORE-06 | DEV | Сохранить в Main и Customization примерочную с шестью моделями мага по числу палитр, подставкой и фоном. В Battle сохранить World с тремя аренами, десятью магами и SpellView. В Spells и Effects разместить по одной арене и SpellView, магов соответственно четыре и один. Камеры предпросмотра в Frontend и Battle и копия примерочной в Frontend нужны только редактору. При игре из Main работает одна игровая камера. В DedicatedServer нет клиентского мира. | DressingRoom WorldView DocumentView LocalGame Gallery MageModel SpellView ArenaView | SceneStage.ScenesContainTheirStageBeforePlay Scene.QuickPlayCanDraftAndReturnToMain Scene.MovingBetweenScenesReleasesThePreviousWorld |

[Сцены и порядок запуска](../../Development.md) · [Профили клиентов](../../Platforms.md).
