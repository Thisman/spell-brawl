using UnityEngine;
using static UnityEngine.Mathf;

namespace SpellBrawl
{
    public sealed partial class LocalGame
    {
        string KeyLabel(int i) => i == 0 ? T("ЛКМ","LMB") : i > 4 ? "+" : spells[i-1].ToString();
        static string Timer(double value)
        {
            int s = CeilToInt((float)value);
            return (s/60) + ":" + (s%60).ToString("00");
        }
        void SetName(string name)
        {
            playerName = name;
            defaultName = false;
            if (string.IsNullOrWhiteSpace(name)) PlayerPrefs.DeleteKey(Pref+"name");
            else PlayerPrefs.SetString(Pref+"name",name.Trim());
            preferencesDirty = true;
        }

        static readonly string[] namesRu = {
            "Лорд Пузырь", "Маг Тыквич", "Мадам Искра", "Граф Сальто", "Леди Молния", "Дед Вжух",
            "Шалфей", "Карамельга", "Сэр Бублик", "Фея Хлоп", "Мистер Кекс", "Чародей Шмяк",
            "Сова в плаще", "Тихий Гром", "Лунный Шмель", "Руна Репей"
        };
        static readonly string[] namesEn = {
            "Lord Bubble", "Mage Pumpkin", "Madam Spark", "Count Flip", "Lady Lightning", "Grandpa Zap",
            "Sage", "Caramella", "Sir Bagel", "Fairy Pop", "Mister Muffin", "Wizard Splat",
            "Cloaked Owl", "Quiet Thunder", "Moon Bumble", "Rune Burr"
        };
        internal static string[] Nicknames(bool english) => english ? namesEn : namesRu;

        void RandomNickname()
        {
            var names = Nicknames(english);
            SetName(names[UnityEngine.Random.Range(0,names.Length)]);
            Store();
        }
        bool editingName;
    }
}
