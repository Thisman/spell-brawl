# Арена и видимость

[Спецификация Spell Brawl](../README.md)

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| ENV-01 | PLAY | В Battle хранить экземпляры префабов arena, isles и ruins с общими статическими сетками. Для матча показывать только выбранную арену. Поверхность и граница следуют состоянию мира. Для каждой карты использовать однотонный фон камеры #182f32. Декоративное небо и дальние острова выключены, параллакс сохранён для повторного включения. Изменение радиуса одного экземпляра не затрагивает остальные. | ArenaView WorldView | SceneStage.ScenesContainTheirStageBeforePlay SceneStage.SwitchingMapsReusesTheRosterAndHidesFreeSlots ArenaAndEffects.SeededSurfaceAndHorizonFollowCameraAndRing VisualPrefab.SeparateArenasShareStaticMeshesButCanShrinkIndependently |
| ENV-02 | PLAY | На островах при сужении убирать сначала берега, затем мосты и центр. При повторной привязке восстановить начальный радиус и геометрию островов на тех же сетках. Если арка перекрывает линию обзора, гасить только её. Видимость не меняет столкновения модели. | ArenaView | ArenaAndEffects.RecedingIslandsRetractShoresBridgesThenHub ArenaAndEffects.ArchFadesForABlockedSightlineOnly VisualPrefab.RebindingRestoresIslandsAndReusesTheSceneMeshes |
| ENV-03 | DEV | На всех уровнях качества использовать общий универсальный рендерер. Шейдеры должны импортироваться без ошибок. Для уменьшенных текстур рельефа сохранять независимость каналов. | ArenaView ArenaBuilder | RenderPipeline.ProjectAndAllQualityLevelsUseTheUniversalRenderer RenderPipeline.ArtShadersImportWithoutErrors ArenaAndEffects.TerrainMipmapsAverageLightWithoutMixingBlueAndAlpha |
