# Визуальная обратная связь

[Спецификация Spell Brawl](../README.md)

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| FX-01 | PLAY | Отображать события снимка и длительные зоны раздельно. После возврата восстановить действующую грозу и следы горения без воспроизведения истёкшего лечения. Телепорт показывать в двух точках в обратном и прямом порядке. | SpellView SpellTimeline SpellClips | ArenaAndEffects.RejoiningResumesStormSkipsExpiredHealAndReconstructsScorch ArenaAndEffects.TeleportPlaysReverseThenForwardFramesAtBothWorldPositions |
| FX-02 | PLAY | Метеор показывает падение, пять секунд огня и остывающий след. Чёрная дыра сжимается до подтверждённого взрыва. Отрисовка не создаёт собственное боевое попадание. | SpellTimeline SpellView | ArenaAndEffects.MeteorDescendsLeavesFiveSecondsOfFlamesThenACoolingMark ArenaAndEffects.SingularityContractsBeforeItsAuthoritativeBurst |
| FX-03 | PLAY | Привязать статусы к затронутому магу и завершать каждый независимо. Отображать корни, сломанный меч и молчание, снежные эффекты и направление суммарной тяги с поправкой на камеру. | MageEffects StatusSprites | SpellVisual.OverlappingEffectsExpireIndependently SpellVisual.ArrowTurnsWithTheCameraAndVanishesWhenForcesCancel SpellVisual.RootsOutlastTheHookWhenTheTargetIsAlsoSnared |
| FX-04 | PLAY | Щит окрашен по типу защиты. Исчерпание щита не завершает ярость. Прицел остаётся на земле и не занимает слот декали заклинания. Аддитивное смешивание использовать только для ореолов. | SpellView MageEffects | SpellVisual.BerserkOutlastsABrokenShieldWithoutAnExtraSprite SpellVisual.ReticleLeavesAllSpellDecalSlotsAvailable SpellVisual.OnlyHalosUseAdditiveBlending |
| FX-05 | DEV | Для каждого вида снаряда использовать визуальный префаб, общие пакеты отрисовки и редактируемые форму, свечение и след. Изменение сетки префаба не меняет снимок симуляции. | ProjectileView SpellView | VisualPrefab.EveryProjectileKindUsesAPrefabAndHundredsOfShotsShareFiveBatches VisualPrefab.EditingProjectileChangesTheRenderedMeshWithoutChangingTheSnapshot |
