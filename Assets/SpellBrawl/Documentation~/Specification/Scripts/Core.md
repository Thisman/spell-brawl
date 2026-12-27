# Запуск и границы приложения

[Спецификация Spell Brawl](../README.md)

Игрок входит через Main. GameEntry создаёт LocalGame. Состояние матча поступает через SoloSession либо RoomClient. WorldView отображает общий для обоих вариантов снимок. Клиентский код отделён от чистой библиотеки Simulation. DedicatedServer имеет собственную точку входа.

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| CORE-01 | PLAY | При запуске Main загрузить Frontend и Battle как дополнительные сцены. После выгрузки Main освободить принадлежащие ему документы и мир. В сборке игрока остаются только эти три сцены. | GameEntry LocalGame ScreenLayers WorldView ClientBuild | Gameplay.MainBootsWithTheTwoAdditivePlayerScenes DocumentScene.QuickPlayUsesBothDocumentsAndReleasesThemWhenMainUnloads |
| CORE-02 | ACCESS | При первом запуске параметр lang=en или lang=ru задаёт язык только при отсутствии сохранённого выбора. Тестовый режим testing=1 действует лишь на loopback. | GameEntry | review |
| CORE-03 | PLAY | При переходе между мирами освободить прежние визуальные объекты. Смена представления не запускает второй авторитетный бой. | WorldView LocalGame | Scene.MovingBetweenScenesReleasesThePreviousWorld |
| CORE-04 | DEV | Ядро Simulation должно работать вне Unity и сетевого транспорта. Тестовой сборке открыт внутренний API клиента. Контракт зависимости проверять также сборкой консольного инструмента. | AssemblyInfo Match | SimulationRules.CoreCanRunWithoutUnityAndTransport |

[Сцены и порядок запуска](../../Development.md) · [Профили клиентов](../../Platforms.md).

## Отображение снимков

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| CORE-05 | PLAY | При первом снимке заменить предпросмотр миром выбранной арены. В режиме без прогноза сглаживать смещения до 3 м по совпадающим идентификаторам. При активном прогнозе не добавлять второй слой этого сглаживания. | LocalGame WorldView Prediction | Prediction.ShortSwapBypassesSmoothingForBothCharacters |
