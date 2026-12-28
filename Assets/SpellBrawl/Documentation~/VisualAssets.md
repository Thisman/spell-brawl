# Как редактировать графику Spell Brawl

Откройте [сцену](Development.md) в Edit Mode. Выберите объект в Hierarchy и нажмите **F** в окне Scene, чтобы приблизиться к нему. Для правок всех экземпляров откройте исходный префаб в Project. Чтобы увидеть кадр без интерфейса, отключите **Spell Brawl → UI Preview → Show in Game View**.

См. также [разбор визуального стиля и ориентиры](ArtDirection.md).

## Примерочная и камера

В [Main](../Scenes/Game/Main.unity) и [ModelGallery](../Scenes/Debug/ModelGallery.unity) откройте [Dressing Room](../Prefabs/Environment/Dressing%20Room.prefab). В списке **Previews** компонента [DressingRoom](../Scripts/Core/DressingRoom.cs) 26 слотов. Каждый при первом выборе создаёт вложенный экземпляр своей модели. При возвращении к герою примерочная использует тот же экземпляр и сохранённую фазу анимации покоя. В [Wardrobe](../Scenes/Game/Wardrobe.unity) копия примерочной находится внутри **Editor Preview** для просмотра в редакторе. Во время игры экран выбора героя использует примерочную из Main.

Для кадрирования настройте **Focal Length** и **Lens Shift** на камере. В игре примерочная учитывает соотношение сторон окна. В Main, Wardrobe и ModelGallery герой стоит на поверхности вложенного префаба [Arena](../Prefabs/Environment/Arena.prefab) на уровне Y = 0 м. Под ногами видна тень. [MenuFocus](../Art/Shaders/Environment/Resources/BrawlArena/MenuFocus.shader) слегка размывает задний план с помощью копии кадра URP. Модель и интерфейс остаются резкими. В Lobby, Preparation и Settings тот же префаб расположен внутри **Editor Preview**. При запуске из Main камера примерочной продолжает показывать арену после скрытия героя. В бою размытие меню отключено.

## Пиксельный интерфейс

Палитра находится в [Controls.uss](../UI/Components/Controls.uss). Значение `--ground` совпадает с цветом камер и заливкой страницы WebGL. Кремовый текст, янтарное основное действие и мятное выделение общие для всех экранов. Для заголовка в [Home.uxml](../UI/Frontend/Home.uxml) используется игровой шрифт. Для кнопок и ячеек используются стили UI Toolkit. Портреты героев и значки меню находятся в [Icons/Menu](../Art/UI/Resources/Icons/Menu).

Светлая верхняя кромка и тень снизу придают кнопкам и ячейкам объём. При наведении и фокусе кнопка подсвечивается. При нажатии верхняя кромка темнеет, а нижняя светлеет, поэтому кнопка выглядит утопленной.

Заливка `page-fill` в [Game.uss](../UI/Game.uss) покрывает окно целиком. Вырезы экрана ограничивают только размещение элементов управления. В бою заливка скрыта вплоть до итогов. В [Hud.uss](../UI/Battle/Hud.uss) для кольца и центра сенсорного стика используются маски из атласа эффектов.

## Импорт героев OpenGame

После клонирования проекта подготовьте модели перед первым запуском игры или галереи. Исходные GLB, промежуточные файлы в `Logs` и готовые ресурсы в `Assets/SpellBrawl/Art/OpenGame` остаются локальными. В Git хранится код импорта. При работе с файлами учитывайте [условия OpenGame](https://github.com/opengamehq/game-character-database/blob/main/LICENSE.md).

Подготовьте Blender 5.3, Python 3.9 или новее с NumPy и команду `curl`. В корне проекта выполните команды по порядку. Если Blender не добавлен в PATH, укажите путь к `blender.exe`.

```powershell
python Tools/Art/opengame_poses.py --fetch
blender --background --factory-startup --python-exit-code 1 -P Tools/Art/opengame_mesh.py
python Tools/Art/opengame_poses.py --mesh
```

Затем в Unity выйдите из Play Mode и выберите **Spell Brawl → Art → Import OpenGame heroes**. Эту команду выполняет [OpenGameBuilder](../Editor/VisualPrefabs/OpenGameBuilder.cs). В [ModelGallery](../Scenes/Debug/ModelGallery.unity) проверьте все 26 моделей. Стрелки переключают героя, `W` включает бег, `J` запускает прыжок, пробел — удар, `D` — гибель. Сравните силуэт с портретом и проверьте, что при приземлении ступни касаются земли.

### Обработка геометрии и движений

Имена файлов, рост и целевое число треугольников указаны в [opengame_roster.json](../../../Tools/Art/opengame_roster.json). Чтобы повторить обработку одного героя, к обеим командам Python добавьте, например, `--only Morrow`, а к команде Blender — `-- Morrow`. Для импорта в Unity в `Logs/OpenGame` должны быть готовы все 26 пар файлов сетки и поз.

[Первая команда](../../../Tools/Art/opengame_poses.py) загружает недостающие файлы и сверяет SHA-256 всех 52 GLB. Для каждого героя в `Logs` нужны `og-<slug>.glb` с моделью и `og-<slug>.animated.glb` с движениями. Значение `slug` совпадает с последней частью адреса карточки OpenGame.

[Скрипт Blender](../../../Tools/Art/opengame_mesh.py) перестраивает сетку через Voxel Remesh, уменьшает число треугольников, создаёт UV-развёртку и запекает цвет исходной поверхности в текстуру 256 × 256. Для каждого канала RGB используется 4 бита, то есть 16 уровней. Скрипт переносит веса костей, оставляет до четырёх самых сильных влияний на вершину и нормализует их. Результат записывается в `Logs/OpenGame/<Name>.mesh`.

Команда с `--mesh` пересчитывает контакт с землёй по упрощённой сетке и сохраняет в `Logs/OpenGame/<Name>.poses.json` скелет и пять клипов. У Морроу 22 кости, у остальных 25 героев по 52. После изменения сетки повторите эту команду перед импортом в Unity.

| Движение | Клип OpenGame | Позы |
|---|---|---:|
| Покой | `neutral_idle` | 105 |
| Бег | `standard_run` | 9 |
| Прыжок | `jump` | 27 |
| Удар | `magic_1h_forward` | 29 |
| Гибель | `standing_death` | 37 |

В таблице указано число поз в исходных данных [HeroMotion](../Scripts/Models/HeroMotion.cs) при частоте 12 поз в секунду. [MageModel](../Scripts/Models/MageModel.cs) удерживает позу до следующей смены. Для короткого удара он выбирает шесть поз из 29. Во время бега и прыжка [MageCharacter](../Scripts/Models/MageCharacter.cs) применяет удар от позвоночника и выше, сохраняя движение ног. Перемещение в бою и высоту прыжка задаёт симуляция.

## Префабы и портреты

[Боевая модель](../Prefabs/Models/Mage.prefab) и [модель примерочной](../Prefabs/Models/Mage%20Preview.prefab) используют один порядок героев. В поле **Characters** каждого корневого префаба хранятся ссылки на 26 префабов героев. При выборе [MageModel](../Scripts/Models/MageModel.cs) ищет экземпляр в **Body**, создаёт его при необходимости и отключает предыдущий. Индексы **Characters** и **Previews** начинаются с нуля. Номера героев в [OutfitCode.Hero](../Scripts/Simulation/State.cs) — с единицы. При сохранении профиля и обмене по сети используются коды `outfit` и `skin` из последнего столбца. См. [правила чтения прежних кодов](Networking.md#коды-героев).

| Индекс Unity | Герой | Карточка OpenGame | Name | outfit, skin |
|---:|---|---|---|---|
| 0 | Лотти | [Lotti Gillspark](https://opengame.io/gcd/stylized-axolotl-mascot-lotti) | `Lotti` | 170, 3 |
| 1 | Шеф Канноли | [Chef Rocco Cannoli](https://opengame.io/gcd/bakery-warrior-cannoli) | `Cannoli` | 220, 2 |
| 2 | Пугало | [Grimhay Gallows-Jack](https://opengame.io/gcd/cursed-scarecrow-grimhay) | `Grimhay` | 131, 0 |
| 3 | Пикселия | [Pixelia Scanline](https://opengame.io/gcd/crt-tv-girl-pixelia) | `Pixelia` | 132, 5 |
| 4 | Морроу | [Istra Morrow of Cistern](https://opengame.io/gcd/istra-morrow-of-cistern) | `Morrow` | 133, 0 |
| 5 | Пеббл | [Istra Pebble of Switchyard](https://opengame.io/gcd/istra-pebble-of-switchyard) | `Pebble` | 134, 1 |
| 6 | Отто | [Tea-Kettle Otto](https://opengame.io/gcd/brass-robot-kettle) | `Otto` | 135, 2 |
| 7 | Пиппик | [Pippik Azoth](https://opengame.io/gcd/pippik-azoth) | `Pippik` | 136, 3 |
| 8 | Вулкрел | [Vulkrel Skull-Anvil](https://opengame.io/gcd/bone-golem-vulk) | `Vulkrel` | 137, 4 |
| 9 | Кики | [Kiki Taniguchi](https://opengame.io/gcd/kiki-taniguchi) | `Kiki` | 138, 5 |
| 10 | Кранкбокс | [Crankbox Junior](https://opengame.io/gcd/box-robot-crank) | `Crankbox` | 139, 0 |
| 11 | Седрик | [Cedric Boxwood](https://opengame.io/gcd/cedric-boxwood) | `Cedric` | 140, 1 |
| 12 | Нора | [Nora Emberhearth](https://opengame.io/gcd/nora-emberhearth) | `Nora` | 141, 2 |
| 13 | Харуто | [Haruto Kawanishi](https://opengame.io/gcd/haruto-kawanishi) | `Haruto` | 142, 3 |
| 14 | Хепер-Сет | [Kheper-Set Dunewarden](https://opengame.io/gcd/jackal-guardian-anpu) | `Kheper` | 143, 4 |
| 15 | Орин | [Orin Tschudi](https://opengame.io/gcd/orin-tschudi) | `Orin` | 145, 0 |
| 16 | Пьетро | [Pietro Salto](https://opengame.io/gcd/pietro-salto) | `Pietro` | 146, 1 |
| 17 | Грабба | [Grubba Helt](https://opengame.io/gcd/grubba-helt) | `Grubba` | 147, 2 |
| 18 | Тован | [Tovan Flint of Glasshouse](https://opengame.io/gcd/tovan-flint-of-glasshouse) | `Tovan` | 148, 3 |
| 19 | Хэмиш | [Hamish MacAllister](https://opengame.io/gcd/hamish-macallister) | `Hamish` | 149, 4 |
| 20 | Мирелл | [Mirell Durnak](https://opengame.io/gcd/mirell-durnak) | `Mirell` | 150, 5 |
| 21 | Баззи | [Buzzy Cathode](https://opengame.io/gcd/crt-robot-buzzy) | `Buzzy` | 151, 0 |
| 22 | Пиппа | [Pippa Turnstile](https://opengame.io/gcd/pippa-turnstile) | `Pippa` | 152, 1 |
| 23 | Гаспар | [Gaspard Valais](https://opengame.io/gcd/gaspard-valais) | `Gaspard` | 153, 2 |
| 24 | Ромашка | [Chamomile Teaspout](https://opengame.io/gcd/cozy-teapot-fairy-chamomile) | `Chamomile` | 154, 3 |
| 25 | Моти | [Mochi Sakurazaka](https://opengame.io/gcd/magical-chef-apprentice-mochi) | `Mochi` | 155, 4 |

В `Assets/SpellBrawl/Art/OpenGame` для каждого имени из столбца **Name** импортёр создаёт префаб `<Name>.prefab`, сетку `<Name>.asset`, позы `<Name>.poses.asset`, текстуру `<Name>.png` и материал `<Name>.mat`. Повторный импорт обновляет ресурсы, ссылки **Characters** в обоих корневых префабах и слоты **Previews** примерочной. При переходе со старых моделей импортёр удаляет прежние вложенные экземпляры героев из **Body**.

### Пикселизация героев

В Unity откройте [MageAnimationSettings](../Settings/Resources/MageAnimationSettings.asset) и передвиньте **Character Pixelation**. Этот же параметр доступен в инспекторе **Mage Model** как **Pixelation (all heroes)**. Оба ползунка меняют один ресурс для всех 26 моделей в гардеробе, галерее и бою. Сохраните проект, чтобы включить выбранное значение в следующую сборку. В меню игры ползунка нет.

| Значение | Вид героя |
|---|---|
| 0 | Шейдер отключает пиксельную сетку, использует плавное освещение и билинейную выборку исходной текстуры 256 × 256. |
| 0,5 | Исходный вид, целевая высота 120 логических пикселей. |
| 1 | Самая крупная сетка, целевая высота 44 логических пикселя. |

У каждого героя один **Skinned Mesh Renderer**. В материале [PixelHero](../Art/Shaders/Models/Resources/PixelHero.shader) оставьте базовое значение **Target height in pixels** равным 120. Для импортированных текстур используйте фильтрацию **Point**. Разрешение интерфейса и частота анимации при изменении пикселизации сохраняются.

В инспекторе **Mage Model → Character preview** выберите героя в списке **Character**. Поверните модель ползунком **Rotation**, включите **Animate** и **Run**, нажмите **Cast**. Для сравнения освещения на боевой модели переключите **Daylight**. Просмотр не меняет профиль игрока.

[Портреты 16 × 16](../Art/UI/Resources/Icons/Menu) рисуются отдельно от 3D-моделей. Их имена совпадают со столбцом **Name**. После правок в [portraits.py](../../../Tools/Art/portraits.py) выполните из корня проекта `python Tools/Art/portraits.py`, чтобы перезаписать 26 PNG. В игре [OutfitEditor](../Scripts/Local/OutfitEditor.cs) связывает портреты с именами на русском и английском. Для проверки в UI Builder откройте [Outfit](../UI/Frontend/Outfit.uxml) и [OutfitRack](../UI/Frontend/OutfitRack.uxml). Сравните выбранный портрет с аватаром в лобби.

### След ускорения

В [EffectGallery](../Scenes/Debug/EffectGallery.unity) включите **Ускорение** и поверните камеру. За бегущим героем остаются до четырёх полупрозрачных силуэтов. [MageAfterimages](../Scripts/Models/MageAfterimages.cs) по очереди сохраняет текущую позу героя в сетках объектов **Afterimage**. [MageEcho](../Art/Shaders/Models/Resources/MageEcho.shader) использует исходную текстуру героя и подчёркивает светлый край. Базовая непрозрачность силуэта — 57 %. Каждый силуэт сохраняет положение, поворот и размер в мире и затухает за 0,33 с. На месте следа нет. При телепорте, гибели или смене героя след исчезает.

## Эффекты

В [EffectGallery](../Scenes/Debug/EffectGallery.unity) выберите **По одному**, чтобы сравнить эффекты на герое, или **Вместе**, чтобы проверить сочетания.

| Эффект | Что проверить |
|---|---|
| Бесплотность | Видимость героя падает до 20 %. Сквозь модель видно поле. |
| Берсерк, заморозка, щит и отражение | Контур героя светится соответственно красным, ледяным голубым, зелёным и ярко-белым. «Берсерк» удваивает рост. Его щит не добавляет отдельной ауры или иконки. |
| Оглушение, молчание и обезоруживание | Над головой кружатся две жёлтые звезды. У моделей нет отдельной позы оглушения. При молчании и обезоруживании видны перечёркнутый колокольчик и скрещённые мечи. Щит и зеркало дополняют тот же ряд, если включены соответствующие эффекты. Проверьте высоту значков на героях разного роста. |
| Отравление | При смене ракурса нижнее кольцо остаётся под ступнями. Над ним поднимается облако яда. |
| Обездвиживание и притяжение | Зелёное кольцо и дуги Warp лежат на земле, ступни в центре кольца. Стрелка движется по кругу на земле. В бою она показывает направление суммарной тяги и исчезает при нулевой тяге. |

### Атлас заклинаний

В [SpellSheet.png](../Art/Textures/Effects/SpellSheet.png) 8 столбцов и 26 строк по 64 × 64 пикселя. При замене текстуры оставьте фильтрацию **Point**. Индексы начинаются с нуля.

Основные кадры заклинаний взяты из **Super Pixel Effects Gigapack (Free Version) v3.4.0**. Автор — Will Tice / unTied Games, см. [лицензию](../Licenses/LICENSE-spell-fx.txt). По восемь кадров метеорита и чёрной дыры восстановлены из ревизии `fee9867` и хранятся в [MeteorHorizon.png](../../../Tools/Art/MeteorHorizon.png). Воронку, стрелку притяжения и четыре иконки над героем упаковщик берёт из [значков игры](../Art/UI/Resources/Icons). Для новой анимации выберите готовую последовательность PNG и внесите её в [описание кадров](../../../Tools/Art/pack_effects.py). Распакованный пак храните отдельно от исходного кода.

Для проверки из корня проекта нужны Python, Pillow и путь к папке с подкаталогом PNG. В примере файлы распакованы в `Logs/PixelEffects340/PNG`. Без `--check` команда пересобирает оба файла. С этим флагом побайтово сравнивает Sheet.bytes и SpellSheet.png и сверяет пиксели каждой из 208 ячеек с исходниками.

```powershell
python Tools/Art/pack_effects.py Logs/PixelEffects340 --check
```

| Адрес | Что находится в атласе |
|---|---|
| 0–105 сверху | Взрывы, молнии, лёд, яд, лечение, Warp |
| 106–121 сверху | 16 кадров звёзд оглушения из `status_confused_001_small_yellow` |
| 122–135 сверху | Одиночная последовательность для каждой точки «Горячих пяток» из stylized_explosion_003_small_yellow |
| 136 сверху | Запасной кадр огня |
| 137–140 сверху | Щит, отражение, молчание и обезоруживание из `Cards/aegis.png`, `Cards/mirror.png`, `Cards/mute.png` и `Menu/Swords.png` |
| 141–142 сверху | Голубая воронка из Cards/vortex.png и яд из Gigapack |
| 143 сверху | Стрелка притяжения из `ArrowRight.png` |
| Строки 0–1 снизу | Чёрная дыра с диском, падающий метеорит |
| Строка 2 снизу | Пять кадров `fire_looping_003A_small_orange` и три кадра бумеранга с воспроизведением вперёд и назад |
| Строки 3–5 снизу | Заряд, удар и сердце |
| Строка 6 снизу | Искра, ядро, пузырь, кольцо, вихрь, кольцо с лучами для обездвиживания, вспышка, луч |
| Строка 7 снизу | Восемь кадров `scifi_warp_001_small_green` с 2 по 9 для двух проёмов «Кротовой норы» |

Пять проходов спрайтов [SpellView](../Scripts/Effects/SpellView.cs) получают одну текстуру. Луч растягивает спрайт между двумя точками, зона проецирует кольцо на землю. «Убежище» даёт зелёное покрытие щита внутри общего купола. Асимметричные трещины льда и спирали под чёрной дырой лежат на плоскости арены. Ядро пламени находится на 14 пикселей ниже центра ячейки. Шейдер поворачивает огненный шар вокруг ядра. При упаковке этих кадров важно сохранить прозрачные поля. В HUD попадание и предупреждение об уроне используют ячейки 0 и 1 строки 6 снизу. Для проверки откройте SpellGallery и EffectGallery, затем посмотрите на прицел, границы зон и предупреждение об уроне в Battle.

## Снаряды

Откройте [Projectiles](../Prefabs/Projectiles) и выберите корневой объект префаба. В **Flight preview** можно остановить анимацию и выбрать момент ползунком. Инспектор берёт образец выстрела из симуляции. Для «Искры» откройте `Bolt`, для «Сдачи не надо» — `Rocket`, для заклинания с кодом `rock` — `Boulder`.

- **Shape** меняет форму. **Scale** и **Tint** задают визуальный масштаб и множитель цвета. Белый сохраняет исходные цвета.
- **Animation Speed** управляет анимацией частиц. **Shadow Opacity**, **Glow Intensity** и **Glow Size** меняют тень и свечение.
- **Trail Length**, **Trail Steps** и **Sparks** управляют длиной следа, числом сегментов и искр. У валуна, крюка и огненного шара секция следа скрыта. Для крюка также скрыты параметры свечения. В полёте и предпросмотре на конце серой цепи виден стальной [крюк](../Art/UI/Resources/Icons/Cards/hook.png) с золотым ушком. При попадании он исчезает. Цвет звеньев [поводка](../Art/UI/Resources/Icons/Cards/tether.png) фиолетовый. Угол поворота валуна в бою определяется положением вдоль направления движения, в инспекторе — временем полёта.

В Battle, [SpellGallery](../Scenes/Debug/SpellGallery.unity) и [EffectGallery](../Scenes/Debug/EffectGallery.unity) используется [SpellView](../Prefabs/SpellView.prefab). Префаб хранит ссылки на шаблоны, [атлас](../Art/Textures/Effects/SpellSheet.png), шейдер и пять MeshRenderer. Общие сетки декалей, лент, ореолов, спрайтов и значков состояний заполняются во время игры. [SpellModels](../Scripts/Effects/SpellModels.cs) при первом показе создаёт ещё одну общую сетку для крюка, звеньев цепей, валунов, сосулек и пятиконечных звёзд. При повторной привязке сетка используется заново. Для активных заклинаний есть 11 шаблонов. `Orb` сохраняет дополнительный вариант отображения, а `Ball` служит запасным вариантом для незнакомого типа. Скорость полёта, коллизии, дальность и урон задаёт [симуляция](../Scripts/Simulation/Spells.cs).

## Арены

Для обзора арены откройте [Battle](../Scenes/Game/Battle.unity) и выберите **World**. Внутри **Mages** находятся десять экземпляров боевого мага. Позиции в редакторе позволяют оценить расстояния и масштаб. Во время матча позиции и ориентацию задаёт состояние участников. При запуске из Main объект World появляется в Hierarchy после загрузки Battle и удаляется при её выгрузке. В SpellGallery и EffectGallery состав для демонстрации хранится в каждой сцене под тем же именем **World**.

[Arena](../Prefabs/Environment/Arena.prefab), [Ruins](../Prefabs/Environment/Ruins.prefab) и [Isles](../Prefabs/Environment/Isles.prefab) содержат землю, небо, растительность и объекты карты. В [Battle](../Scenes/Game/Battle.unity) все три префаба назначены компоненту **World View** на объекте World. Для просмотра другой арены включите её в иерархии и скройте предыдущую. В игре активную арену задаёт снимок матча. На корневом компоненте **Arena View** заданы цвет фона и дальность камеры. Объекты **Sky** и **Distant islands** включены на всех трёх картах. Небо следует за камерой. Раскройте **Distant islands**, чтобы увидеть горы **Peaks** и хвойный лес **Forest**. Оба слоя смещаются с параллаксом. **Meadow** и **Wildflowers** относятся к растительности. **Embers** на арене и руинах выводит спрайт искры из SpellSheet.

За текстуры грунта отвечает [TerrainPainting](../Editor/VisualPrefabs/TerrainPainting.cs). На арене и островах разбросаны камни, среди травы видны участки земли. На островах различимы дощатые мосты, в руинах — каменная кладка со мхом. Размер каждой текстуры 576 × 576, на метр поверхности приходится 12 пикселей.

[GroundMarks](../Scripts/Environment/GroundMarks.cs) хранит следы заклинаний на текущей арене в отдельной маске 384 × 384. Маску используют [Ground](../Art/Shaders/Environment/Resources/BrawlArena/Ground.shader) и [Foliage](../Art/Shaders/Environment/Resources/BrawlArena/Foliage.shader). После огня, взрывов и отдельных попаданий молнии грунт темнеет, трава и цветы исчезают. «Плюх!», «Личная граница», «Капкан» и «Землетрясение» не выжигают траву. Это изменение материала земли. Огонь и взрывы по-прежнему берут кадры из SpellSheet. Чтобы проверить частичное восстановление, поставьте круг «Мятного чая» на край выжженного участка. Растительность должна вернуться только внутри круга. [Правила для каждого типа заклинаний](Specification/Scripts/Environment.md).

Общие для трёх карт сетки гор и леса создаёт [AlpineLandscape](../Editor/VisualPrefabs/AlpineLandscape.cs) при сборке префабов в [ArenaBuilder](../Editor/VisualPrefabs/ArenaBuilder.cs). Вершины, деревья и уступы создаются в редакторе. Во время игры каждая карта использует по одной готовой сетке на слой. Для проверки дальнего плана поверните камеру у края поля и в центре. Вершины и кроны должны оставаться за игровой зоной, а опасная граница — хорошо различаться на фоне скал.

Границы безопасной зоны и столкновения зависят от [геометрии симуляции](../Scripts/Simulation/Maps.cs). При перемещении стен согласуйте с ней расположение препятствий и области заслонения камеры в **Blockers**. У островов меняется геометрия берегов и моста. При замене сеток нужно сохранить структуру вершин и групп берега.

## Исходники и тесты

В [Art](../Art) хранятся сетки, материалы и текстуры. При перемещении используйте окно Project, чтобы Unity сохранила GUID. [Editor/SourceAssets](../Editor/SourceAssets) содержит исходные бинарные данные для первоначального импорта арен и эффектов. Команда **Spell Brawl → Art → Create visual prefabs** проверяет ссылки на героев в обоих корневых префабах, наличие арен и SpellView. Для сборки моделей нужны импортированные префабы OpenGame. Сборщик создаёт тень под ногами героя и спрайты следа боевой модели. При отсутствии SpellView она создаёт его вместе с шаблонами снарядов. Для [импорта героев](#импорт-героев-opengame) есть отдельная команда. После обычной правки префаба достаточно сохранить его.

Для проверки в Edit Mode используйте `SceneStageTests`, `VisualPrefabTests`, `MageModelTests`, `ArenaAndEffectsTests`, `SpellVisualTests` и `OutfitDocumentTests`.
