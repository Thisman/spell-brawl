# Облик и анимация

[Спецификация Spell Brawl](../README.md)

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| MODEL-01 | ACCESS | Боевая модель и детальная примерочная поддерживают шесть палитр и одни коды шляпы, одежды и посоха. По два бита на слот, вариант одежды 2 без плаща. Перестановка ссылок меняет смысл старого кода. Перед повторным использованием модели восстановить исходные материалы и позу, очистить прошлые следы. | MageModel MageParts OutfitEditor | OutfitDocument.OutfitNamesAndIconsExistForEverySkinAndEquipmentSlot MageModel.EveryOutfitCanWalkJumpAndCast MageModel.ReconfigureRestoresAuthoredMaterialsAndPoseAfterDeath MageModel.ReconfigureRebuildsTheTrailFromTheNewOutfit |
| MODEL-02 | ACCESS | В меню поместить мага на подставку, сохранить характерную позу при смене палитры. В движении совмещать бег, прыжок и применение, учитывать опору посоха и кончик шарфа. | DressingRoom MageModel MageParts | MageModel.RunningCastMatchesStaffPivotAndScarfTip SceneStage.PreviewFramesThePlatformAndRetainsEachSkinsPose |
| MODEL-03 | PLAY | След ускорения использует четыре объекта боевого префаба. Они показывают затухающие копии прошлых движущихся поз с текущей экипировкой. Не тянуть след за моделью, очищать при телепорте и смерти. Бесплотность меняет непрозрачность, ярость меняет глаза и масштаб. | MageAfterimages MageModel | MageModel.SpeedTrailFreezesRealPosesAndFadesWithoutFollowingTheMage MageModel.TrailSkipsStationaryMagesAndClearsOnBlinkAndDeath MageModel.ReconfigureRebuildsTheTrailFromTheNewOutfit |
| MODEL-04 | PLAY | При гибели зафиксировать последнюю позу, погасить тело и оставить шляпу на земле. Длительность берётся из настроек анимации, у игрока нет такого параметра. | MageAnimationSettings MageModel | MageModel.DeathLeavesOnlyTheHatOnTheGroundAndCanBeReplayed GameSettings.DeathDurationIsAnInspectorValueWithNoPlayerSetting |

[Префабы, картинки и порядок индексов](../../VisualAssets.md).
