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
            Cm = "Условия и команды (Л)", Sd = "Seed (Л)", Mu = "Мутации (Л)", Sp = "Скорость (Л)";

        [Param(Wd, false, 64, 4096, "§2")] public int Width = 1024;
        [Param(Wd, false, 32, 2048, "§2")] public int Height = 256;
        [Param(Wd, false, 1, 2000, "§3.2")] public int TerrainMin = 10;
        [Param(Wd, false, 1, 2000, "§3.2")] public int TerrainMax = 30;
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
        [Param(Li, true, 0, 10000, "§4.4")] public int Upkeep = 2;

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

        public SimParams Clone() { return (SimParams)MemberwiseClone(); }
    }
}