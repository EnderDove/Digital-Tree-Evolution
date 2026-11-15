using System;

namespace DigitalTrees.Sim
{
    /// Метаданные поля для UI (§15.5): секция, Л/П, диапазон, ссылка на раздел спеки.
    /// DEVIATION: диапазоны в спеке не заданы, выбраны разумные.
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class ParamAttribute : Attribute
    {
        public readonly string Section, Ref;
        public readonly bool Live;
        public readonly double Min, Max;
        public ParamAttribute(string section, bool live, double min, double max, string r)
        { Section = section; Live = live; Min = min; Max = max; Ref = r; }
    }

    /// §13: все параметры в одном объекте. Л (Live) меняются на лету, П применяются при перезапуске.
    [Serializable]
    public sealed class SimParams
    {
        const string Wd = "Мир (П)", Li = "Свет и содержание (Л)", Gr = "Рост и жизнь (Л)",
            Cm = "Условия и команды (Л)", Sd = "Seed (Л)", Mu = "Мутации (Л)", Sp = "Скорость (Л)",
            Wa = "Вода и корни (Л)", Wi = "Ветер (Л)", St = "Устойчивость (Л)";

        [Param(Wd, false, 64, 4096, "§2")] public int Width = 1024;
        [Param(Wd, false, 32, 2048, "§2")] public int Height = 256;
        [Param(Wd, false, 1, 2000, "§3.2")] public int TerrainMin = 40;
        [Param(Wd, false, 1, 2000, "§3.2")] public int TerrainMax = 80;
        [Param(Wd, false, 10, 4096, "§3.2")] public int TerrainWavelength = 150;
        [Param(Wd, false, int.MinValue, int.MaxValue, "§3.2")] public int TerrainSeed = 12345;
        [Param(Wd, false, 1, 255, "§3.3")] public int SensorMax = 63;
        [Param(Wd, false, 0, 1, "§12.2")] public bool OnlyOneSeed = false;
        [Param(Wd, false, 0, 100000, "§12.2")] public int InitialSeedsMin = 50;
        [Param(Wd, false, 0, 100000, "§12.2")] public int InitialSeedsMax = 150;
        [Param(Wd, false, 0, 1000000, "§12.2")] public int InitialSeedEnergyMin = 250;
        [Param(Wd, false, 0, 1000000, "§12.2")] public int InitialSeedEnergyMax = 300;
        [Param(Wd, false, 0, 2047, "§12.2")] public int SeedStartY = 200;
        [Param(Wd, false, int.MinValue, int.MaxValue, "§14.6")] public int RngSeed = 1;

        [Param(Li, true, 1, 1000, "§4.2")] public int LightMax = 3;
        [Param(Li, true, 1, 1000, "§4.1")] public int LevelStep = 8;
        [Param(Li, true, 0, 10000, "§4.4")] public int Upkeep = 4;

        [Param(Gr, true, 1, 10000, "§5.1")] public int GrowCost = 12;
        [Param(Gr, true, 0, 10000, "§5.2")] public int SproutStartEnergy = 4;
        [Param(Gr, true, 1, 1000000, "§10.3")] public int MaxAge = 400;

        [Param(Cm, true, 1, 100000, "§7.4")] public int MassFactor = 4;
        [Param(Cm, true, 1, 100000, "§7.4")] public int LifeFactor = 8;
        [Param(Cm, true, 1, 100000, "§7.4")] public int EnergyFactor = 50;
        [Param(Cm, true, 0, 1000, "§8")] public int TransferFactor = 2;
        [Param(Cm, true, 0, 1000, "§8")] public int PullFactor = 2;
        [Param(Cm, true, 0, 1000000, "§8")] public int MinSeedEnergy = 40;

        [Param(Sd, true, 1, 1000000, "§11.1")] public int SeedLifeMin = 512;
        [Param(Sd, true, 1, 1000000, "§11.1")] public int SeedLifeMax = 1024;
        [Param(Sd, true, 0, 10, "§11.4")] public double RollFactor = 0.1;
        [Param(Sd, true, 0, 1, "§11.4")] public double RollMax = 0.8;
        [Param(Sd, true, 0, 1, "§11.4")] public double TreeRollFactor = 0.5;

        [Param(Mu, true, 0, 1, "§12.1")] public double MutationChance = 0.25;
        [Param(Mu, true, 1, 16, "§12.1")] public int MutRowsMin = 1;
        [Param(Mu, true, 1, 16, "§12.1")] public int MutRowsMax = 3;

        [Param(Sp, true, 1, 10000, "§14.7")] public int TicksPerFrame = 1;
        [Param(Sp, true, 1, 1000, "§14.7")] public int RenderEveryNFrames = 1;

        [Param(Wa, true, 0, 1, "§17.6")] public bool WaterEnabled = true;
        [Param(Wa, true, 0, 1000, "§17.4")] public int WaterIncome = 10;
        [Param(Wa, true, 0, 2047, "§17.4")] public int WaterPeakY = 30;
        [Param(Wa, true, 1, 1000, "§17.4")] public int WaterSigma = 12;
        [Param(Wa, true, 1, 100, "§17.6")] public int WaterUse = 1;
        [Param(Wa, true, 0, 1, "§17.5")] public double RootCrowdFactor = 0.5;

        [Param(Wi, true, 0, 1, "§16.1")] public bool WindEnabled = true;
        [Param(Wi, true, 1, 100000, "§16.2")] public int WindTravelMin = 100;
        [Param(Wi, true, 1, 100000, "§16.2")] public int WindTravelMax = 500;
        [Param(Wi, true, 0, 1, "§16.5")] public double WindForceOnObject = 0.1;

        [Param(St, true, 0, 1, "§18")] public bool StabilityEnabled = true;
        [Param(St, true, 0, 1, "§18.5")] public bool InvertStability = false;
        [Param(St, true, 0, 100, "§18.4")] public double StabilityMultiplier = 1.5;
        [Param(St, true, 1, 100, "§18.5")] public int StabilityTolerance = 1;
        [Param(St, true, 0, 100, "§18.3")] public double WindStabilityFactor = 2.0;
        [Param(St, true, 1, 1000, "§18.3")] public int WindHeightRef = 10;

        public SimParams Clone() { return (SimParams)MemberwiseClone(); }
    }
}