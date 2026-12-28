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

        static readonly string[] titlesRu = { "Лорд","Маг","Мистер","Сэр","Дед","Граф" };
        static readonly string[] titlesEn = { "Lord","Mage","Mister","Sir","Grandpa","Count" };
        static readonly string[] wordsRu = { "Пузырь","Тыквич","Кабачок","Хлоп","Кекс","Бублик","Сальто","Вжух","Укроп","Шмяк","Сырок" };
        static readonly string[] wordsEn = { "Bubble","Pumpkin","Squash","Pop","Muffin","Bagel","Flip","Whoosh","Dill","Splat","Cheddar" };
        static string RandomEntry(string[] entries) => entries[UnityEngine.Random.Range(0,entries.Length)];
        bool editingName;
    }
}
