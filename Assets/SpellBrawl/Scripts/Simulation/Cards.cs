// Stable card identifiers, combat values and bilingual descriptions.
using System.Collections.Generic;

namespace SpellBrawl
{
    public sealed class Card
    {
        public readonly double cd;
        public readonly string id, color, category, nameRu, descRu, typeRu, nameEn, descEn, typeEn;
        internal Card(double cd, string id, string color, string category,
            string nameRu, string descRu, string typeRu, string nameEn, string descEn, string typeEn)
        {
            this.cd = cd; this.id = id; this.color = color; this.category = category;
            this.nameRu = nameRu; this.descRu = descRu; this.typeRu = typeRu;
            this.nameEn = nameEn; this.descEn = descEn; this.typeEn = typeEn;
        }
    }

    // The catalog is initialized once and never contains match or scene state.
    // The headless simulation has no dependency on Unity's lifecycle attributes.
#pragma warning disable UAL0010, UAL0013
    public static class Cards
    {
        public const int UltimateStart = 36, ItemStart = 47;
        public static readonly string[] BotNames = { "Гречка", "Чародед", "Магистр Жмых", "Пончик", "Пельмень", "Кусь", "Фокусник", "Мангал", "Шлёп" };
        public static readonly Card[] All =
        {
            new Card(0.82, "bolt", "#ffe875", "damage", "Искра", "Магический выстрел наносит 6 урона и отталкивает врага.", "Урон", "Spark", "Fire a magic bolt that deals 6 damage and knocks the enemy back.", "Damage"),
            new Card(5, "dash", "#45e1cf", "mobility", "Локтями!", "Рывок на 8 м. Расталкивает всех на пути и наносит 10 урона.", "Манёвр", "Elbows Out!", "Dash 8 m, knocking enemies aside and dealing 10 damage.", "Mobility"),
            new Card(8, "blink", "#72caff", "mobility", "Скачок", "Мгновенный телепорт в точку прицела на расстояние до 11 м.", "Манёвр", "Blink", "Instantly teleport up to 11 m to where you aim.", "Mobility"),
            new Card(17, "rewind", "#c785ff", "mobility", "Резинка", "Оставляет метку. Через 4 с возвращает вас к ней и лечит на 12.", "Манёвр", "Snapback", "Leave a mark. After 4 s, return to it and regain 12 health.", "Mobility"),
            new Card(10, "leap", "#45e1cf", "mobility", "Плюх!", "Прыжок до 10 м. Удар при посадке наносит 16 урона и подбрасывает врагов.", "Манёвр", "Splash!", "Leap up to 10 m. Landing deals 16 damage and launches enemies into the air.", "Mobility"),
            new Card(9, "rush", "#45e1cf", "mobility", "Попутный ветер", "На 3 с ускоряет бег на 75%.", "Манёвр", "Tailwind", "Run 75% faster for 3 s.", "Mobility"),
            new Card(15, "veil", "#c9aeff", "defense", "Бесплотность", "Атаки врагов проходят сквозь вас 1,8 с.", "Защита", "Ghost Form", "Enemy attacks pass through you for 1.8 s.", "Defense"),
            new Card(7, "recoil", "#ff9a54", "mobility", "Сдачи не надо", "Ракета наносит 18 урона. Отдача толкает вас назад.", "Манёвр", "Keep the Change", "Fire a rocket that deals 18 damage. The recoil pushes you back.", "Mobility"),
            new Card(9, "hook", "#ffc569", "control", "Крюк мясника", "Цепляет врага на расстоянии до 26 м и тащит к вам. Урон 10.", "Контроль", "Butcher’s Hook", "Hook an enemy up to 26 m away and pull them to you, dealing 10 damage.", "Control"),
            new Card(13, "swap", "#bd94ff", "control", "Рокировка", "Меняет вас местами с врагом на линии прицела в пределах 19 м.", "Контроль", "Switcheroo", "Swap places with an enemy in your sights up to 19 m away.", "Control"),
            new Card(12, "tether", "#bd94ff", "control", "На поводке", "Привязывает врага в прицеле на 5 с. Тянет его к вам, если он дальше 5 м.", "Контроль", "On a Leash", "Tether your target for 5 s. Pull them closer if they stray beyond 5 m.", "Control"),
            new Card(8, "repulse", "#ffe06e", "control", "Личная граница", "Мощно отталкивает всех врагов в радиусе 6 м. Урон 12.", "Контроль", "Personal Space", "Blast back all enemies within 6 m, dealing 12 damage.", "Control"),
            new Card(12, "vortex", "#6ba2ff", "control", "Водоворот", "Создаёт в точке прицела воронку на 3 с. Стягивает врагов с расстояния 6 м.", "Контроль", "Whirlpool", "A vortex forms where you aim, pulling in enemies within 6 m for 3 s.", "Control"),
            new Card(10, "rootfield", "#a6e959", "control", "Капкан", "В точке прицела сковывает ноги врагов на 1,7 с и наносит 9 урона.", "Контроль", "Snare", "Root enemies in the target area for 1.7 s and deal 9 damage.", "Control"),
            new Card(13, "mute", "#bd94ff", "control", "Тихий час", "На 3 с запрещает врагам в радиусе 7 м вокруг вас применять способности.", "Контроль", "Quiet Time", "Stop enemies within 7 m of you from using abilities for 3 s.", "Control"),
            new Card(5, "fireball", "#ff6236", "damage", "Огненный шар", "Снаряд взрывается при попадании или в точке прицела. Урон 18 в радиусе 3 м.", "Урон", "Fireball", "Explodes on impact or where you aim, dealing 18 damage in a 3 m radius.", "Damage"),
            new Card(6, "scatter", "#ff9361", "damage", "Дробовик", "Веер из 7 искр. Каждая наносит 6 урона и отталкивает. Дальность 13 м.", "Урон", "Shotgun", "Fire a fan of 7 sparks up to 13 m. Each deals 6 damage and knocks enemies back.", "Damage"),
            new Card(6, "ray", "#49fff1", "damage", "Прострел", "Мгновенный луч пронзает врагов на линии длиной 30 м. Урон 14.", "Урон", "Piercing Beam", "Fire an instant beam that pierces enemies in a 30 m line for 14 damage.", "Damage"),
            new Card(9, "chain", "#a198ff", "damage", "Цепная молния", "Бьёт цель в прицеле и скачет ещё к 3 врагам в радиусе 8 м. По 15 урона.", "Урон", "Chain Lightning", "Arcs from your target to 3 more enemies within 8 m. Deals 15 damage to each.", "Damage"),
            new Card(6, "boomerang", "#4bffee", "damage", "Бумеранг", "Летит вперёд и обратно. На каждом пролёте наносит по 12 урона.", "Урон", "Boomerang", "Flies out and back, dealing 12 damage on each pass.", "Damage"),
            new Card(9, "rock", "#ffb566", "damage", "Валун", "Медленный камень сносит всех на пути. Урон 20 и сильный отброс.", "Урон", "Boulder", "Roll a slow boulder that deals 20 damage and sends enemies flying.", "Damage"),
            new Card(6, "frost", "#83eeff", "control", "Сосулька", "Метает ледяное копьё. Урон 12, цель бежит на 55% медленнее 3 с.", "Контроль", "Icicle", "Throw an ice spear that deals 12 damage and slows the target by 55% for 3 s.", "Control"),
            new Card(8, "dart", "#a1ef44", "damage", "Ядовитая игла", "Дротик наносит 8 урона сразу и ещё 16 за 4 с.", "Урон", "Poison Dart", "Deal 8 damage on impact and another 16 over 4 s.", "Damage"),
            new Card(8, "ricochet", "#ff92de", "damage", "Пинбол", "Прыгающий шар отскакивает от границы до 4 раз. По 12 урона за попадание.", "Урон", "Pinball", "A ball bounces off the arena edge up to 4 times, dealing 12 damage per hit.", "Damage"),
            new Card(11, "ice", "#91ecff", "arena", "Каток", "Превращает участок радиусом 6 м в скользкий лёд на 8 с.", "Арена", "Ice Rink", "Cover a 6 m radius in slippery ice for 8 s.", "Arena"),
            new Card(9, "geyser", "#ff743d", "arena", "Гейзер", "Через 0,8 с подбрасывает и обжигает на 18 урона. Земля горит ещё 3 с.", "Арена", "Geyser", "Erupts after 0.8 s, launching enemies for 18 damage. The ground burns for 3 s.", "Arena"),
            new Card(8, "mine", "#ff599b", "arena", "Сюрприз", "Ставит мину на 18 с. При приближении врага подбрасывает и наносит 22 урона.", "Арена", "Surprise!", "Set a mine for 18 s. When an enemy gets close, it launches them for 22 damage.", "Arena"),
            new Card(10, "bomb", "#ff8e52", "arena", "Часовая бомба", "Через 1,6 с взрывается в точке прицела. Урон 28 и отброс в радиусе 5 м.", "Арена", "Time Bomb", "Explodes where you aim after 1.6 s. Deals 28 damage and knockback in a 5 m radius.", "Arena"),
            new Card(13, "trail", "#ff683e", "arena", "Горячие пятки", "Оставляете огненный след 4 с. Он горит 3 с и наносит 6 урона в секунду.", "Арена", "Hot Heels", "Leave a fiery trail for 4 s. It burns for 3 s, dealing 6 damage per second.", "Arena"),
            new Card(14, "portal", "#db89ff", "arena", "Кротовая нора", "На 7 с открывает двусторонний проход для всех.", "Арена", "Wormhole", "Open a two-way portal for 7 s. Anyone can use it.", "Arena"),
            new Card(14, "aegis", "#74e28d", "defense", "Пузырь", "На 5 с даёт щит на 26 урона.", "Защита", "Bubble", "Gain a shield that absorbs 26 damage for 5 s.", "Defense"),
            new Card(18, "heal", "#74e28d", "defense", "Мятный чай", "Создаёт круг на 5 с. Внутри вы восстанавливаете 5 здоровья в секунду.", "Защита", "Mint Tea", "Create a circle for 5 s. While inside, you recover 5 health per second.", "Defense"),
            new Card(12, "mirror", "#6ecaff", "defense", "Обратка", "На 2,5 с отражает снаряды врагов.", "Защита", "Return to Sender", "Reflect enemy projectiles for 2.5 s.", "Defense"),
            new Card(6, "slap", "#ffae6b", "damage", "Шлепок", "Удар перед собой на 3 м. Наносит 15 урона, высоко подбрасывает и отбрасывает врагов.", "Урон", "Slap", "Strike enemies up to 3 m in front of you for 15 damage, launching them high and far.", "Damage"),
            new Card(16, "sheep", "#fff0bd", "control", "Овечка", "На 3 с превращает врага в овечку. Она бежит в 1,5 раза быстрее, но не может атаковать и колдовать. Предметы не действуют.", "Контроль", "Sheep", "Turn an enemy into a sheep for 3 s. They run 50% faster but cannot attack or cast spells. Their items are disabled.", "Control"),
            new Card(12, "anvil", "#a9b5d1", "control", "Наковальня", "Через 1,5 с на выбранного врага падает наковальня и оглушает его на 2 с.", "Контроль", "Anvil", "After 1.5 s, an anvil falls on the targeted enemy and stuns them for 2 s.", "Control"),
            new Card(46, "blackhole", "#ba6bff", "ultimate", "Чёрная дыра", "Стягивает врагов в радиусе 10 м в течение 4 с, затем взрывается на 34 урона.", "Ульта", "Black Hole", "Pulls in enemies within 10 m for 4 s, then explodes for 34 damage.", "Ultimate"),
            new Card(42, "meteor", "#ff6635", "ultimate", "Метеорит", "Через 1,7 с бьёт на 50 урона в радиусе 7 м и поджигает землю на 5 с.", "Ульта", "Meteor", "After 1.7 s, deal 50 damage in a 7 m radius and set the ground on fire for 5 s.", "Ultimate"),
            new Card(38, "swarm", "#ffd051", "ultimate", "Звёздный рой", "Выпускает веером 9 самонаводящихся звёзд. Каждая наносит 7 урона.", "Ульта", "Star Swarm", "Fire a fan of 9 homing stars. Each deals 7 damage.", "Ultimate"),
            new Card(40, "tempest", "#89aaff", "ultimate", "Грозовой фронт", "Вас 7 с окружает гроза радиусом 6 м. Каждые полсекунды 5 урона и толчок.", "Ульта", "Storm Front", "For 7 s, a storm hits enemies within 6 m for 5 damage and knockback every half second.", "Ultimate"),
            new Card(36, "quake", "#ffb756", "ultimate", "Землетрясение", "Три толчка вокруг вас с интервалом 1 с. Каждый подбрасывает и наносит 16 урона.", "Ульта", "Earthquake", "Three tremors strike 1 s apart. Each launches nearby enemies and deals 16 damage.", "Ultimate"),
            new Card(52, "sanctuary", "#66ffd4", "ultimate", "Убежище", "Создаёт круг на 6 с. Внутри вы защищены от атак врагов.", "Ульта", "Sanctuary", "Create a circle for 6 s. While inside, you are safe from enemy attacks.", "Ultimate"),
            new Card(45, "juggernaut", "#ff715b", "ultimate", "Берсерк", "На 7 с вы получаете щит на 35 урона и стреляете искрами втрое чаще.", "Ульта", "Berserk", "Gain a 35-point shield and fire sparks three times as fast for 7 s.", "Ultimate"),
            new Card(35, "solar", "#ffd051", "ultimate", "Солнечная пушка", "Луч шириной 4 м пробивает всю арену. Наносит 36 урона и уносит врагов вдаль.", "Ульта", "Solar Cannon", "Fire a 4 m wide beam across the arena, dealing 36 damage and blasting enemies away.", "Ultimate"),
            new Card(36, "shuffle", "#ed7dff", "ultimate", "Пересадка", "Меняет вас и врагов в радиусе 16 м местами по кругу. Враги оглушены на 2 с.", "Ульта", "Musical Chairs", "Rotate positions with enemies within 16 m. Enemies are stunned for 2 s.", "Ultimate"),
            new Card(43, "blizzard", "#6bcfff", "ultimate", "Ледниковый период", "Наносит урон и покрывает землю льдом. Враги на льду постепенно замерзают.", "Ульта", "Ice Age", "Deal damage and cover the ground in ice. Enemies gradually freeze while on the ice.", "Ultimate"),
            new Card(40, "dance", "#ff83d2", "ultimate", "Танец", "Вы и все враги в радиусе 15 м танцуете 4 с. Во время танца нельзя двигаться, прыгать, атаковать и колдовать.", "Ульта", "Dance", "You and all enemies within 15 m dance for 4 s. Dancers cannot move, jump, attack or cast spells.", "Ultimate"),
            new Card(0, "heart", "#f6c873", "item", "Сердце тролля", "Максимум здоровья повышается на 30.", "Предмет", "Troll Heart", "Gain 30 maximum health.", "Item"),
            new Card(0, "boots", "#f6c873", "item", "Сапоги-скороходы", "Скорость бега выше на 18%.", "Предмет", "Seven-League Boots", "Run 18% faster.", "Item"),
            new Card(0, "feather", "#f6c873", "item", "Перо грифона", "Даёт второй прыжок в воздухе.", "Предмет", "Griffin Feather", "Jump a second time in midair.", "Item"),
            new Card(0, "watch", "#f6c873", "item", "Часы с кукушкой", "Перезарядка всех четырёх способностей короче на 15%.", "Предмет", "Cuckoo Clock", "Reduce cooldowns on all four abilities by 15%.", "Item"),
            new Card(0, "glove", "#f6c873", "item", "Перчатка дуэлянта", "Перезарядка базового выстрела короче на 25%.", "Предмет", "Duelist’s Glove", "Reduce your basic attack cooldown by 25%.", "Item"),
            new Card(0, "horn", "#f6c873", "item", "Бычий рог", "Ваши удары отбрасывают и подбрасывают врагов на 30% сильнее.", "Предмет", "Bull Horn", "Your hits knock enemies back and launch them with 30% more force.", "Item"),
            new Card(0, "anchor", "#f6c873", "item", "Карманный якорь", "Вражеские толчки и притяжения слабее на 35%.", "Предмет", "Pocket Anchor", "Enemy pushes and pulls are 35% weaker.", "Item"),
            new Card(0, "glass", "#f6c873", "item", "Зуб дракона", "Удары и заклинания наносят на 15% больше урона.", "Предмет", "Dragon Tooth", "Your attacks and spells deal 15% more damage.", "Item"),
            new Card(0, "fang", "#f6c873", "item", "Клык вампира", "Вы лечитесь на 15% от урона, нанесённого врагам.", "Предмет", "Vampire Fang", "Heal for 15% of the damage you deal to enemies.", "Item"),
            new Card(0, "moss", "#f6c873", "item", "Лечебный мох", "После 6 с без урона лечит по 1,5 здоровья в секунду.", "Предмет", "Healing Moss", "After 6 s without taking damage, regain 1.5 health per second.", "Item"),
            new Card(0, "potion", "#f6c873", "item", "Карманное зелье", "Если осталось меньше 25% здоровья, лечит на 35. Один раз за бой.", "Предмет", "Pocket Potion", "Regain 35 health when you drop below 25% health. Once per battle.", "Item"),
            new Card(0, "cloak", "#f6c873", "item", "Плащ странника", "За границей круга вы теряете на 40% меньше здоровья.", "Предмет", "Traveler’s Cloak", "Lose 40% less health outside the circle.", "Item"),
            new Card(0, "plate", "#f6c873", "item", "Зеркальная броня", "Снижает урон от врагов на 15%.", "Предмет", "Mirror Armor", "Take 15% less damage from enemies.", "Item"),
            new Card(0, "lens", "#f6c873", "item", "Око совы", "Искры летят на 35% быстрее и дальше.", "Предмет", "Owl Eye", "Your sparks fly 35% faster and farther.", "Item"),
            new Card(0, "spark", "#f6c873", "item", "Спичка великана", "Каждый третий базовый выстрел наносит двойной урон и сильнее толкает.", "Предмет", "Giant’s Matchstick", "Every third basic attack deals double damage and knocks enemies back harder.", "Item"),
            new Card(0, "plume", "#f6c873", "item", "Хвост кометы", "Прыжок ускоряет бег на 35% на 1 с.", "Предмет", "Comet Tail", "Run 35% faster for 1 s after jumping.", "Item")
        };
        static readonly Dictionary<string,int> Index = new Dictionary<string,int>();
        static Cards() { for (int i = 0; i < All.Length; ++i) Index.Add(All[i].id, i); }
#pragma warning restore UAL0010, UAL0013
        internal static bool IsSkill(string id) =>
            id != null && Index.TryGetValue(id,out int index) && All[index].category != "item";
        public static int IndexOf(string id) => Index[id];
        public static Card Get(string id) => All[Index[id]];
    }
}
