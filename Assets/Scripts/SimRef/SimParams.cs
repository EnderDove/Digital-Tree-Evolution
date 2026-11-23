// Р—РђРњРћР РћР–Р•РќРћ (СЌС‚Р°Рї 1): СЌС‚Р°Р»РѕРЅ СѓРїСЂР°РІР»СЏРµРјРѕР№ СЂРµР°Р»РёР·Р°С†РёРё. РќРµ РїСЂР°РІРёС‚СЊ. РЈРґР°Р»СЏРµС‚СЃСЏ РЅР° СЌС‚Р°РїРµ 6.
using System;

namespace DigitalTrees.SimRef
{
    /// Метаданные поля для UI (§15.5): секция, Л/П, диапазон, ссылка на раздел спеки.
    /// DEVIATION: диапазоны в спеке не заданы, выбраны разумные.
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class ParamAttribute : Attribute
    {
        public readonly string Section, Description;
        public readonly bool Live;
        public readonly double Min, Max;
        public ParamAttribute(string section, bool live, double min, double max, string r)
        { Section = section; Live = live; Min = min; Max = max; Description = r; }
    }

    /// §13: все параметры в одном объекте. Л (Live) меняются на лету, П применяются при перезапуске.
    [Serializable]
    public sealed class SimParams
    {
        const string Wd = "World (R)", Li = "Light and Content (L)", Gr = "Growth and Life (L)",
            Cm = "Conditions and Commands (L)", Sd = "Seed (L)", Mu = "Mutations (L)", Sp = "Speed (L)",
            Wa = "Water and Roots (L)", Wi = "Wind (L)", St = "Stability (L)";

        [Param(Wd, false, 64, 4096, "Ширина мира")] public int Width = 1024;
        [Param(Wd, false, 32, 2048, "Высота мира")] public int Height = 256;
        [Param(Wd, false, 1, 2000, "Минимальная высота рельефа")] public int TerrainMin = 40;
        [Param(Wd, false, 1, 2000, "Максимальная высота рельефа")] public int TerrainMax = 80;
        [Param(Wd, false, 10, 4096, "Длина волны рельефа")] public int TerrainWavelength = 150;
        [Param(Wd, false, int.MinValue, int.MaxValue, "Сид генератора случайных чисел для рельефа")] public int TerrainSeed = 12345;
        [Param(Wd, false, 1, 255, "Максимальное значение сенсора")] public int SensorMax = 63;
        [Param(Wd, false, 0, 1, "Создать только один Seed")] public bool OnlyOneSeed = false;
        [Param(Wd, false, 0, 100000, "Минимальное количество начальных Seed")] public int InitialSeedsMin = 50;
        [Param(Wd, false, 0, 100000, "Максимальное количество начальных Seed")] public int InitialSeedsMax = 150;
        [Param(Wd, false, 0, 1000000, "Минимальная энергия начального Seed")] public int InitialSeedEnergyMin = 250;
        [Param(Wd, false, 0, 1000000, "Максимальная энергия начального Seed")] public int InitialSeedEnergyMax = 300;
        [Param(Wd, false, 0, 2047, "Начальная позиция Seed по Y")] public int SeedStartY = 200;
        [Param(Wd, false, int.MinValue, int.MaxValue, "Сид генератора случайных чисел")] public int RngSeed = 1;

        [Param(Li, true, 1, 1000, "Максимальный уровень освещенности")] public int LightMax = 3;
        [Param(Li, true, 1, 1000, "Шаг уровня освещенности")] public int LevelStep = 8;
        [Param(Li, true, 0, 10000, "Стоимость содержания")] public int Upkeep = 4;
        [Param(Li, true, 0, 10000, "Стоимость содержания корневой клетки (Root, Rootlet)")] public int RootUpkeep = 4;

        [Param(Gr, true, 1, 10000, "Стоимость энергии для роста")] public int GrowCost = 12;
        [Param(Gr, true, 0, 10000, "Энергия новой клетки дерева")] public int SproutStartEnergy = 4;
        [Param(Gr, true, 1, 1000000, "Возраст, когда дерево умирает")] public int MaxAge = 400;

        [Param(Cm, true, 1, 100000, "Множитель массы в условиях")] public int MassFactor = 4;
        [Param(Cm, true, 1, 100000, "Множитель жизни в условиях")] public int LifeFactor = 8;
        [Param(Cm, true, 1, 100000, "Множитель энергии в условиях")] public int EnergyFactor = 50;
         [Param(Cm, true, 1, 100000, "Множитель энергии клетки в условиях")] public int CellEnergyFactor = 8;
        [Param(Cm, true, 0, 1000, "Множитель передачи энергии в командах")] public int TransferFactor = 2;
        [Param(Cm, true, 0, 1000, "Множитель забирания энергии в командах")] public int PullFactor = 2;
        [Param(Cm, true, 0, 1000000, "Минимальная энергия для создания семени")] public int MinSeedEnergy = 40;

        [Param(Sd, true, 1, 1000000, "Минимальная продолжительность жизни семени")] public int SeedLifeMin = 512;
        [Param(Sd, true, 1, 1000000, "Максимальная продолжительность жизни семени")] public int SeedLifeMax = 1024;
        [Param(Sd, true, 0, 10, "Вероятность скатывания по Ground с единичным склоном")] public double RollFactor = 0.1;
        [Param(Sd, true, 0, 1, "Максимальная вероятность скатывания")] public double RollMax = 0.8;
        [Param(Sd, true, 0, 1, "Вероятность скатывания на дереве")] public double TreeRollFactor = 0.5;

        [Param(Mu, true, 0, 1, "Вероятность мутации")] public double MutationChance = 0.25;
        [Param(Mu, true, 1, 16, "Минимальное количество строк затронутых мутацией")] public int MutRowsMin = 1;
        [Param(Mu, true, 1, 16, "Максимальное количество строк затронутых мутацией")] public int MutRowsMax = 3;

        [Param(Sp, true, 1, 10000, "Количество тиков за кадр")] public int TicksPerFrame = 1;
        [Param(Sp, true, 1, 1000, "Рендерить каждые N кадров")] public int RenderEveryNFrames = 1;

        [Param(Wa, true, 0, 1, "Система воды включена")] public bool WaterEnabled = true;
        [Param(Wa, true, 0, 1000, "Максимальный приход воды на одну корневую клетку")] public int WaterIncome = 10;
        [Param(Wa, true, 0, 2047, "Y позиция пика распределения воды")] public int WaterPeakY = 30;
        [Param(Wa, true, 1, 1000, "Стандартное отклонение распределения воды")] public int WaterSigma = 12;
        [Param(Wa, true, 1, 100, "Вода, используемая в фотосинтезе")] public int WaterUse = 1;
        [Param(Wa, true, 0, 1, "Доля прихода клетки без воды (льготы полного света нет)")] public double DryIncomeFactor = 0.25;
        [Param(Wa, true, 0, 1, "Штраф за перенаселение для корней")] public double RootCrowdFactor = 0.5;

        [Param(Wi, true, 0, 1, "Система ветера включена")] public bool WindEnabled = true;
        [Param(Wi, true, 1, 100000, "Минимальное время изменения ветра")] public int WindTravelMin = 100;
        [Param(Wi, true, 1, 100000, "Максимальное время изменения ветра")] public int WindTravelMax = 500;
        [Param(Wi, true, 0, 1, "Сила ветра при нахождении семени на объекте")] public double WindForceOnObject = 0.1;

        [Param(St, true, 0, 1, "Система стабильности включена")] public bool StabilityEnabled = true;
        [Param(St, true, 0, 1, "Инвертировать стабильность")] public bool InvertStability = false;
        [Param(St, true, 0, 100, "Множитель стабильности")] public double StabilityMultiplier = 1.5;
        [Param(St, true, 1, 100, "Допуск стабильности для облома ветви")] public int StabilityTolerance = 1;
        [Param(St, true, 0, 100, "Фактор влияния ветра на стабильность")] public double WindStabilityFactor = 2.0;
        [Param(St, true, 1, 1000, "Ссылка на высоту ветра")] public int WindHeightRef = 10;

        public SimParams Clone() { return (SimParams)MemberwiseClone(); }
    }
}