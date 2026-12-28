# Симуляция и правила боя

[Спецификация Spell Brawl](../README.md)

Общая библиотека не обращается к сцене и системным часам. SoloSession и сервер задают время, Match разрешает события. Прогноз строит временную копию. Для проверки совместных ограничений см. [матрицу статусов](../Control.md). Состав и численные параметры отдельных карт перечислены в [каталоге](../Cards.md), взаимодействия и комбо разобраны в [механиках](../../mechanics.md).

## Сборка мага

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| SIM-01 | BUILD | У мага всегда есть базовая Искра в слоте 0. Она исключена из предложений. Порядок семи выборов фиксирован. Сначала три обычных заклинания, затем одна ульта и три пассивных предмета. | Cards DraftRules | Gameplay.SevenDistinctChoicesAndTenSeatsReachBattle contract |
| SIM-02 | BUILD | До завершения драфта выдать три разные карты текущей категории без уже выбранных ID. При семи выборах вернуть пустой набор. Локальный бот берёт первую из каждой случайной тройки. | DraftRules | SimulationRules.BotAndHumanUseTheSameDraft contract |
| SIM-03 | BUILD | В соло принять только текущий шаг и ID из предложения. При истечении 20 с или поступлении допустимого выбора на границе срока выбрать первую карту. На следующий шаг дать новые 20 с. | SoloSession | Gameplay.LatePickAndTimeoutUseFirstCardAndFinishWithWinner |
| SIM-04 | PLAY | В быстром матче после седьмого выбора создать бой и объявить отсчёт 3 с. Ввод до фазы play не двигает мага. После появления победителя перейти к результатам. | SoloSession Match | Gameplay.SevenDistinctChoicesAndTenSeatsReachBattle |
| SIM-05 | BUILD | Для каждого стабильного ID каталог задаёт название, описание и тип на русском и английском, цвет и базовую перезарядку. Для каждой карты доступна иллюстрация. | Cards Icons | Gameplay.CompleteCatalogIsLocalizedWithUniqueArt |

## Время, ввод и перемещение

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| SIM-06 | PLAY | Штатный шаг равен 1/30 с. После финала или при неположительном шаге мир не меняется. При шаге обновить время и радиус, обработать перезарядки и применения, затем зоны, снаряды, движение и исход. Дочерняя зона получает первый такт со следующего шага. | Match State ProjectilesAndZones | CombatReplay.Replay |
| SIM-07 | PLAY | Для одного начального состава, конфигурации, seed и последовательности входов воспроизводить решения ботов. При восстановлении продолжать с сохранённой позиции генератора. | Match Movement | SimulationRules.SeedCoversStartupAndContinuationAfterCheckpoint |
| SIM-08 | PLAY | Команда игрока не управляет ботом, мёртвым или отсутствующим участником. Ограничить длину движения единицей. При нулевом направлении сохранить прошлый прицел. Нулевая дальность даёт 14 м, остальные ограничить 1…36 м. | Match | review |
| SIM-09 | PLAY | До шага хранить последнее прицеливание по каждому слоту. Разные слоты могут сработать в одном такте. В соло перед сменой ввода отработать накопленное время со старым вводом. | Match SoloSession | Gameplay.WebInputBetweenSlowFramesDoesNotErasePreviousMovement |
| SIM-10 | PLAY | Базовая скорость бега 6,4 м/с. При отсутствии ввода более 0,5 с целевая скорость равна нулю. Управляемая скорость и импульс суммируются. Лёд замедляет поворот и затухание толчка. | Movement | CombatReplay.Replay |
| SIM-11 | PLAY | Обычный прыжок с земли задаёт вертикальную скорость 9,5 м/с. Падение ускоряется на 24 м/с². Перо допускает второй прыжок. Приземление сбрасывает счётчик. Для Плюха проверять разрешение способности. | Spells Movement | StatusEffect.RootAllowsMovementSpells |
| SIM-12 | PLAY | Бот переоценивает цель через 0,16…0,34 с, выбирает ближайшего допустимого врага, отступает к центру у края, учитывает препятствия, дальность, здоровье и перезарядку. Ульта ждёт начальный таймер 18…33 с. | Movement Maps Match | SimulationRules.SeedCoversStartupAndContinuationAfterCheckpoint |

## Арена и завершение

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| SIM-13 | PLAY | На обычной арене стартовый радиус расстановки 17 м. Маги распределены по кругу, каждый является соперником для всех остальных. Стартовый запас 120 HP, с сердцем 150. При создании матча разрешён только ffa. | Match Maps | SimulationRules.OnlyFreeForAllIsAccepted SimulationRules.EveryOtherMageIsAnOpponentUntilTheLastSurvivor CombatReplay.Replay |
| SIM-14 | PLAY | Для времени t в секундах радиус в метрах равен max(0, 24 − 0,2 × max(0, t − 90)). На границе положительного радиуса маг внутри. При нуле все снаружи, включая центр. | Match Movement | CombatReplay.Replay contract |
| SIM-15 | PLAY | За каждую накопленную четверть секунды снаружи снять четверть от 12 + 0,75 × max(0, t − 180) HP/с. Возврат внутрь сохраняет дробный остаток. Плащ умножает урон на 0,6. Щит от игрока лаву не останавливает. | Movement Combat | CombatReplay.Replay |
| SIM-16 | DEV | На isles вне суши и мостов при высоте ≤ 0 действует лава даже внутри круга. Для ruins учитывать 12 колонн, высоту, преграды для выстрелов, скольжение и обход ботом. Эти варианты доступны модели и экспериментам, обычное лобби их не предлагает. | Maps Movement ProjectilesAndZones Room | review |
| SIM-17 | PLAY | После разрешения шага побеждает последний живой маг. Пока живы хотя бы двое, бой продолжается. Отсутствие выживших даёт ничью. | Match LocalResults | SimulationRules.EveryOtherMageIsAnOpponentUntilTheLastSurvivor SimulationRules.NoSurvivorsIsADraw Metrics.EliminatedMageKeepsPlaceAndSoloFpsExcludesNetwork |

## Контакты и состояния

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| SIM-18 | PLAY | Применение требует существующий активный слот 0…4, готовность и разрешение действия. При отсутствии цели swap, chain или tether и при пустой группе shuffle отменить применение до расхода перезарядки. | Spells Combat | review |
| SIM-19 | BUILD | Для слотов 1…4 часы умножают перезарядку на 0,85. Для Искры перчатка даёт 0,75 и ярость ещё 1/3. Коэффициенты эксперимента меняют только выбранную способность конкретного матча. | Spells SpellTuning | SimulationRules.TuningIsLocalAndCountsSuccessfulBotShotsOnly |
| SIM-20 | PLAY | Враждебное попадание исключает самого атакующего, мёртвых и защищённых. Зуб и броня дают множители 1,15 и 0,85, затем расходуется щит. Фактический урон ограничен оставшимся HP. Клык лечит на 15% от него. | Combat | Prediction.ShieldAbsorbsDamageAndAttenuatesImpulseImmediately |
| SIM-21 | PLAY | После попадания HP ≤ 0 означает смерть до проверки зелья. Иначе при HP строго ниже четверти, доступном лечении и неизрасходованном зелье один раз добавить 35 HP с ограничением по максимуму. Лечение не превышает максимум и не оживляет. Зоны лечения и защиты действуют только на создавшего их мага. | Combat Status ProjectilesAndZones | StatusEffect.SupportZonesOnlyAffectTheirCaster StatusEffect.FreezeBlocksPotionBeforeImpactDamage contract |
| SIM-22 | PLAY | Убийство приносит одно очко атакующему. При смерти от среды последняя сохранённая атрибуция действует строго до истечения пяти секунд. После смерти обычные команды не принимаются. | Combat Match | review |
| SIM-23 | PLAY | Оглушение блокирует ходьбу, прыжок и все применения. Обезоруживание запрещает базовую атаку, молчание запрещает слоты 1…4. Обездвиживание запрещает ходьбу и обычный прыжок, оставляет заклинания перемещения и внешние силы. | Status Spells | StatusEffect.ControlRestrictsOnlyTheIntendedInputs StatusEffect.RootAllowsMovementSpells contract |
| SIM-24 | PLAY | С начала заморозки блокируется получение лечения. В метели за 2 с скорость снижается до нуля. Действует сильнейшее замедление. При выходе снять только вклад покинутой зоны. Полный холод сам по себе не запрещает магию. | Status Movement | StatusEffect.StrongestFreezeWinsAndLeavingOnlyRemovesThatZone StatusEffect.FreezeBlocksAllHealingSources contract |
| SIM-25 | PLAY | Бесплотность исключает тело из выбора целей, отражения и столкновений со снарядами. Сквозной выстрел может попасть в следующего противника. Защита убежища сохраняет возможность отражать. | Combat ProjectilesAndZones | GhostForm.AttackReachesTheNextEnemyThroughGhostFormAndMirror GhostForm.SanctuaryKeepsReflectingOnceGhostFormEndsEvenAfterRestore |
| SIM-26 | PLAY | Притяжения полей складываются как векторы. При компенсации не показывать произвольное направление. Поводок тянет только дальше 5 м с учётом позиции живого владельца. Защита прерывает действие тяги на время. | Status Combat | StatusEffect.EqualOppositePullsHaveNoPreferredDirection StatusEffect.TetherIsSlackWithinFiveMetres |
| SIM-27 | PLAY | Яд после первичного попадания даёт четыре попытки урона по 4 HP с интервалом 1 с. Посторонний контроль не снимает яд. Повторное продление обычного статуса не сокращает его срок. | Movement Combat ProjectilesAndZones | StatusEffect.PoisonSurvivesOtherControlAndEndsWithItsFourthTick |
| SIM-28 | PLAY | У снаряда сохраняются владелец, направление, время жизни и история контактов. Бумеранг допускает отдельное попадание на каждом проходе. Запрет новых атак не отменяет запущенную атаку. | ProjectilesAndZones State | StatusEffect.DisarmedCasterCanStillHitWithBothBoomerangPasses |
| SIM-29 | PLAY | Мина ждёт допустимую вражескую цель в радиусе активации до истечения срока. Бесплотный противник не расходует мину. Отложенные зоны и повторные импульсы продолжаются по игровым часам. | ProjectilesAndZones | Gameplay.MineWaitsForAnApproachingTarget GhostForm.MineWaitsUntilTheGhostIsTangible |
| SIM-30 | PLAY | Снаряд проверяет весь пройденный отрезок и вертикальное пересечение цели. При отражении сменить владельца и очистить контакты. Рикошет повторно поражает ту же цель спустя минимум 0,5 с. Рой корректирует направление к ближайшему врагу в пределах 25 м. | ProjectilesAndZones | GhostForm.SwarmDoesNotSteerTowardsAnOffAxisGhost CombatReplay.Replay |
| SIM-31 | PLAY | Портал переносит живых в обе стороны по входу с блокировкой 0,2 с, сохраняет накопленный импульс и не зацикливает стоящего внутри. Защита от атак не запрещает перенос. | ProjectilesAndZones Combat | CombatReplay.Replay |
| SIM-32 | PLAY | Тики огня идут с периодом 0,5 с по 3 HP. Высота более 0,7 м защищает от контакта. Уже полученное горение блокирует новый тик на 0,44 с. У мины отдельные пороги обнаружения и взрыва — 1,6 м при высоте менее 0,6 м и 3,8 м соответственно. | Spells ProjectilesAndZones | Gameplay.MineWaitsForAnApproachingTarget CombatReplay.Replay |
| SIM-33 | PLAY | Для входящего внешнего импульса применять множители 0,65 при якоре и 0,45 при положительном щите до поглощения урона. Рог усиливает толчок в 1,3 раза. Притяжение не получает этот бонус. При движении от собственной силы поправки не применять. | Combat Status | Prediction.ShieldAbsorbsDamageAndAttenuatesImpulseImmediately |
| SIM-34 | PLAY | При задержке кадров SoloSession ограничивает догоняющий интервал 0,25 с. В обычном цикле целевой интервал снимка 0,05 с. Снимки не определяют длительность шага симуляции. | SoloSession | Gameplay.WebInputBetweenSlowFramesDoesNotErasePreviousMovement |
