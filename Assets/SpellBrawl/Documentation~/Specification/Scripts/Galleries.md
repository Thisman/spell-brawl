# Сцены проверки контента

[Спецификация Spell Brawl](../README.md)

Эти инструменты открываются отдельно в редакторе и не входят в список сцен клиента. Постоянные объекты доступны до запуска по [CORE-06](Core.md). Демонстрации включаются в Play Mode.

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| GAL-01 | DEV | В Spells показать три вкладки (заклинания, ульты, предметы), сетку выбора с ячейками по UI-26, локализованные карточки и повторяемую демонстрацию каждой карты на настоящей симуляции. Повтор ждёт окончания снарядов и визуальных следов. Перезапуск восстанавливает исходное состояние. | Gallery SpellGallery SpellDemo WorldView | SpellGallery.SpellTabsUseSharedButtonsAndKeepMixedCaseInBothLanguages SpellGallery.EveryCardPlaysInSpellsAndRestartsItsDemo SpellVisual.GalleryReplayWaitsUntilShotsAndScorchHaveFinished Gameplay.PreviewRunsRealAbilityAndSurvivesSerialization |
| GAL-02 | DEV | В Customization доступны общий гардероб с шестью цветами над экипировкой, просмотр движения, применения и повтор гибели с возвратом в покой. В домашнем гардеробе отладочные кнопки недоступны. | ModelGallery Gallery OutfitEditor LocalOutfit DressingRoom | ModelGallery.DeathPreviewStopsRunningCanReplayAndReturnsToIdle SettingsUi.MainCustomizationIgnoresDebugAnimationControls |
| GAL-03 | DEV | В Effects воспроизводить 12 состояний на одном маге отдельно или вместе без применения боевых заклинаний. | EffectGallery Gallery MageEffects WorldView | EffectGallery.PreviewPlaysAndCombinesEffectsWithoutCasting |
