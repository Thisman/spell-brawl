# Арена и видимость

[Спецификация Spell Brawl](../README.md)

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| ENV-01 | PLAY | Использовать отдельные визуальные арены arena, isles и ruins с общими статическими сетками. Радиус меняется на экземпляре. Поверхность, горизонт и граница следуют состоянию мира и камеры. | ArenaView ArenaReference WorldView | ArenaAndEffects.SeededSurfaceAndHorizonFollowCameraAndRing VisualPrefab.SeparateArenasShareStaticMeshesButCanShrinkIndependently |
| ENV-02 | PLAY | На островах при сужении убирать сначала берега, затем мосты и центр. При перекрытии линии обзора гасить только мешающую арку. Видимость не меняет столкновения модели. | ArenaView ArenaReference | ArenaAndEffects.RecedingIslandsRetractShoresBridgesThenHub ArenaAndEffects.ArchFadesForABlockedSightlineOnly |
| ENV-03 | DEV | На всех уровнях качества использовать общий универсальный рендерер. Шейдеры должны импортироваться без ошибок. Для уменьшенных текстур рельефа сохранять независимость каналов. | ArenaView ArenaBuilder | RenderPipeline.ProjectAndAllQualityLevelsUseTheUniversalRenderer RenderPipeline.ArtShadersImportWithoutErrors ArenaAndEffects.TerrainMipmapsAverageLightWithoutMixingBlueAndAlpha |
