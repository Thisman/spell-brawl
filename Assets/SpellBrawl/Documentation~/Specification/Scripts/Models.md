# Облик и анимация

[Спецификация Spell Brawl](../README.md)

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| MODEL-01 | ACCESS | Боевая модель и детальная примерочная поддерживают шесть палитр и одни коды шляпы, одежды и посоха. По два бита на слот, вариант одежды 2 без плаща. Перестановка ссылок меняет смысл старого кода. | MageModel MageParts OutfitEditor | OutfitDocument.OutfitNamesAndIconsExistForEverySkinAndEquipmentSlot MageModel.EveryOutfitCanWalkJumpAndCast |
| MODEL-02 | ACCESS | В меню поместить мага на подставку, сохранить характерную позу при смене палитры. В движении совмещать бег, прыжок и применение, учитывать опору посоха и кончик шарфа. | MageModel MageParts | MageModel.RunningCastMatchesStaffPivotAndScarfTip MageModel.PreviewFramesThePlatformAndRetainsEachSkinsPose |
| MODEL-03 | PLAY | Ускорение оставляет затухающие копии прошлых движущихся поз. Не тянуть их за моделью, очищать при телепорте и смерти. Бесплотность меняет непрозрачность, ярость меняет глаза и масштаб. | MageAfterimages MageModel | MageModel.SpeedTrailFreezesRealPosesAndFadesWithoutFollowingTheMage MageModel.TrailSkipsStationaryMagesAndClearsOnBlinkAndDeath |
| MODEL-04 | PLAY | При гибели зафиксировать последнюю позу, погасить тело и оставить шляпу на земле. Длительность берётся из настроек анимации, у игрока нет такого параметра. | MageAnimationSettings MageModel | MageModel.DeathLeavesOnlyTheHatOnTheGroundAndCanBeReplayed GameSettings.DeathDurationIsAnInspectorValueWithNoPlayerSetting |

[Префабы, картинки и порядок индексов](../../VisualAssets.md).
