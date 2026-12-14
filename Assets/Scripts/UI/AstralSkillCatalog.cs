using System;
using System.Globalization;

internal static class AstralSkillCatalog
{
    internal const int MaxMiningLevel = 9;

    private const string Blast = "Взрыв";
    private const string Shots = "Снаряды";
    private const string Mining = "Добыча";
    private const string Mage = "Маг и движение";
    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");

    // Positions are in the map's 960 × 800 coordinate space, starting at its top left.
    // The parent indices define both map links and purchase prerequisites.
    internal static readonly Skill[] Skills =
    {
        new Skill(SkillId.Core, "Уровень добычи", "",
            "Повышай уровень добычи за материалы, чтобы эффективнее разрушать плотные породы.",
            Mining, -1, 480, 390, MaxMiningLevel, "Характеристика", "+1 уровень добычи", level => "Уровень " + level),
        Stat(SkillId.Radius, "Радиус взрыва", "01_Blast_Radius", "Фаербол вскрывает больший участок породы за один взрыв.",
            Blast, 0, 480, 269, 5, 2m, 1m, "бл."),
        Bonus(SkillId.Echo, "Эхо взрыва", "02_Echo", "Через 0,3 секунды происходит следующий взрыв на 3 блока глубже предыдущего.",
            Blast, 1, 290, 156, 4, 1, "повт. взр.", "+1 повторный взрыв"),
        Bonus(SkillId.Cluster, "Кассетный взрыв", "03_Cluster", "При попадании разбрасывает маленькие взрывающиеся фаерболы.",
            Blast, 1, 480, 154, 3, 2, "оск.", "+2 осколка"),
        Milestones(SkillId.Acceleration, "Разгон", "04_Acceleration",
            "За пройденное расстояние фаербол получает +1 к радиусу, максимум +5. Значение ниже — расстояние для одной прибавки.",
            Blast, 1, 670, 156, "Короче шаг разгона", new[] { "20 бл.", "15 бл.", "10 бл.", "5 бл." }),
        Milestones(SkillId.Nova, "Сверхновая", "05_Supernova", "Каждый определённый выстрел получает +5 к радиусу взрыва.",
            Blast, 3, 560, 72, "Чаще срабатывает", new[] { "Каждый 10-й", "Каждый 8-й", "Каждый 6-й", "Каждый 4-й" }),
        Stat(SkillId.Speed, "Скорость фаербола", "06_Fireball_Speed", "Фаербол быстрее долетает до цели.",
            Shots, 0, 329, 390, 10, 24m, 3m, "бл/с"),
        Stat(SkillId.Rate, "Скорострельность", "07_Cast_Rate", "Увеличивает число выстрелов жезла в секунду.",
            Shots, 6, 213, 281, 10, 2m, 0.2m, "выстр/с"),
        Bonus(SkillId.Ricochet, "Рикошет", "08_Ricochet", "После взрыва фаербол отскакивает от поверхности и летит дальше.",
            Shots, 6, 213, 494, 3, 1, "отск.", "+1 отскок"),
        Bonus(SkillId.Multi, "Мультивыстрел", "09_Multishot", "Выпускает дополнительные фаерболы веером.",
            Shots, 7, 115, 173, 3, 2, "доп.", "+2 фаербола"),
        Bonus(SkillId.Burst, "Огненная очередь", "10_Burst",
            "После выстрела автоматически выпускает дополнительные бесплатные фаерболы с интервалом 0,2 секунды.",
            Shots, 8, 110, 585, 3, 1, "доп.", "+1 выстрел"),
        Milestones(SkillId.Luck, "Удача", "11_Luck",
            "Шанс удвоить или утроить добычу из блока руды. Одна проверка на блок; два бонуса одновременно не срабатывают.",
            Mining, 0, 631, 390, "Шансы ×2 / ×3", new[] { "5% / 1%", "10% / 2%", "15% / 3%", "20% / 4%", "25% / 5%" }),
        Milestones(SkillId.Alchemy, "Алхимия камня", "12_Alchemy",
            "При разрушении обычного камня есть шанс получить дополнительную случайную руду из текущей локации.",
            Mining, 11, 786, 274, "+1 п.п. к шансу", new[] { "1%", "2%", "3%", "4%", "5%" }),
        Milestones(SkillId.Jackpot, "Джекпот", "13_Jackpot",
            "Каждый указанный добытый блок руды приносит десятикратную награду: JACKPOT ×10.",
            Mining, 11, 801, 504, "Награда ×10", new[] { "500-я руда", "400-я руда", "300-я руда", "200-я руда", "100-я руда" },
            value => "Каждая " + value),
        Stat(SkillId.Stamina, "Запас стамины", "14_Stamina", "Увеличивает запас выносливости для полёта.",
            Mage, 0, 480, 501, 15, 40m, 3m, ""),
        Stat(SkillId.Recovery, "Регенерация стамины", "15_Stamina_Regen", "Ускоряет восстановление стамины после посадки.",
            Mage, 14, 318, 575, 10, 24m, 1m, "ед/с"),
        Stat(SkillId.Walk, "Скорость ходьбы", "16_Walk_Speed", "Ускоряет перемещение по земле.",
            Mage, 14, 642, 575, 10, 7m, 0.2m, "бл/с"),
        Stat(SkillId.Health, "Здоровье", "17_Health", "Увеличивает максимальный запас здоровья.",
            Mage, 15, 209, 673, 20, 100m, 10m, ""),
        Stat(SkillId.Mana, "Запас маны", "18_Mana", "Увеличивает максимальный запас маны для заклинаний.",
            Mage, 15, 395, 673, 20, 100m, 10m, ""),
        Stat(SkillId.Regen, "Регенерация маны", "19_Mana_Regen", "Мана быстрее возвращается после расхода.",
            Mage, 16, 565, 673, 15, 8m, 1m, "ед/с"),
        Stat(SkillId.Flight, "Скорость полёта", "20_Flight", "Увеличивает скорость горизонтального полёта. Скорость подъёма равна половине указанной.",
            Mage, 16, 751, 673, 12, 11m, 0.5m, "бл/с")
    };

    internal static bool TryGetStatValue(SkillId id, int rank, out float value)
    {
        foreach (Skill skill in Skills)
        {
            if (skill.Id == id)
                return skill.TryGetStatValue(rank, out value);
        }

        value = 0f;
        return false;
    }

    private static Skill Stat(SkillId id, string name, string icon, string description, string branch, int parent,
        float x, float y, int max, decimal initial, decimal increment, string unit)
    {
        string Format(decimal amount) => amount.ToString("0.#", Russian) + (unit.Length == 0 ? "" : "\u00A0" + unit);
        return new Skill(id, name, icon, description, branch, parent, x, y, max, "Характеристика",
            "+" + Format(increment), level => Format(initial + level * increment),
            statValue: level => (float)(initial + level * increment));
    }

    private static Skill Bonus(SkillId id, string name, string icon, string description, string branch, int parent,
        float x, float y, int max, int increment, string unit, string step)
        => new Skill(id, name, icon, description, branch, parent, x, y, max, "Эффект", step,
            level => level == 0 ? "Не изучен" : "+" + (level * increment).ToString(Russian) + " " + unit);

    private static Skill Milestones(SkillId id, string name, string icon, string description, string branch, int parent,
        float x, float y, string step, string[] values, Func<string, string> rowValue = null)
    {
        var rows = new string[values.Length];
        for (int i = 0; i < values.Length; i++)
            rows[i] = (i + 1).ToString(Russian) + "    " + (rowValue == null ? values[i] : rowValue(values[i]));

        return new Skill(id, name, icon, description, branch, parent, x, y, values.Length, "Эффект", step,
            level => level == 0 ? "Не изучен" : values[level - 1], rows);
    }

    internal sealed class Skill
    {
        private readonly Func<int, string> formatValue;
        private readonly Func<int, float> statValue;

        internal SkillId Id { get; }
        internal string Name { get; }
        internal string Icon { get; }
        internal string Description { get; }
        internal string Branch { get; }
        internal int Parent { get; }
        internal float X { get; }
        internal float Y { get; }
        internal int Max { get; }
        internal string Type { get; }
        internal string Step { get; }
        internal string[] Progression { get; }

        internal Skill(SkillId id, string name, string icon, string description, string branch, int parent, float x,
            float y, int max, string type, string step, Func<int, string> formatValue,
            string[] progression = null, Func<int, float> statValue = null)
        {
            Id = id;
            Name = name;
            Icon = icon;
            Description = description;
            Branch = branch;
            Parent = parent;
            X = x;
            Y = y;
            Max = max;
            Type = type;
            Step = step;
            this.formatValue = formatValue;
            this.statValue = statValue;
            Progression = progression ?? Array.Empty<string>();
        }

        internal string Value(int level) => formatValue(Math.Max(0, Math.Min(Max, level)));

        internal bool TryGetStatValue(int rank, out float value)
        {
            value = statValue == null ? 0f : statValue(Math.Clamp(rank, 0, Max));
            return statValue != null;
        }
    }
}
