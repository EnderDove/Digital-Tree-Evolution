namespace DigitalTrees.Sim
{
    public struct Prm
    {
        public bool OnlyOneSeed, WaterEnabled, WindEnabled, StabilityEnabled, InvertStability, RandomizeUnreachable;
        public int InitialSeedsMin, InitialSeedsMax, InitialSeedEnergyMin, InitialSeedEnergyMax, SeedStartY;
        public int LightMax, LevelStep, Upkeep, RootUpkeep, GrowCost, SproutStartEnergy, MaxAge, MassFactor, LifeFactor, EnergyFactor,
            CellEnergyFactor, TransferFactor, PullFactor, MinSeedEnergy, SeedLifeMin, SeedLifeMax;
        public int MutRowsMin, MutRowsMax, WaterIncome, WaterPeakY, WaterSigma, WaterUse, WindTravelMin, WindTravelMax, StabilityTolerance, WindHeightRef;
        public double RollFactor, RollMax, TreeRollFactor, MutationChance, DryIncomeFactor, RootCrowdFactor, WindForceOnObject,
            StabilityMultiplier, WindStabilityFactor;

        public static Prm From(SimParams p)
        {
            var q = new Prm();
            q.OnlyOneSeed = p.OnlyOneSeed; q.WaterEnabled = p.WaterEnabled; q.WindEnabled = p.WindEnabled;
            q.StabilityEnabled = p.StabilityEnabled; q.InvertStability = p.InvertStability;
            q.InitialSeedsMin = p.InitialSeedsMin; q.InitialSeedsMax = p.InitialSeedsMax;
            q.InitialSeedEnergyMin = p.InitialSeedEnergyMin; q.InitialSeedEnergyMax = p.InitialSeedEnergyMax; q.SeedStartY = p.SeedStartY;
            q.LightMax = p.LightMax; q.LevelStep = p.LevelStep; q.Upkeep = p.Upkeep; q.RootUpkeep = p.RootUpkeep;
            q.GrowCost = p.GrowCost; q.SproutStartEnergy = p.SproutStartEnergy; q.MaxAge = p.MaxAge;
            q.MassFactor = p.MassFactor; q.LifeFactor = p.LifeFactor; q.EnergyFactor = p.EnergyFactor; q.CellEnergyFactor = p.CellEnergyFactor;
            q.TransferFactor = p.TransferFactor; q.PullFactor = p.PullFactor; q.MinSeedEnergy = p.MinSeedEnergy;
            q.SeedLifeMin = p.SeedLifeMin; q.SeedLifeMax = p.SeedLifeMax;
            q.MutRowsMin = p.MutRowsMin; q.MutRowsMax = p.MutRowsMax; q.RandomizeUnreachable = p.RandomizeUnreachable;
            q.WaterIncome = p.WaterIncome; q.WaterPeakY = p.WaterPeakY; q.WaterSigma = p.WaterSigma; q.WaterUse = p.WaterUse;
            q.WindTravelMin = p.WindTravelMin; q.WindTravelMax = p.WindTravelMax;
            q.StabilityTolerance = p.StabilityTolerance; q.WindHeightRef = p.WindHeightRef;
            q.RollFactor = p.RollFactor; q.RollMax = p.RollMax; q.TreeRollFactor = p.TreeRollFactor; q.MutationChance = p.MutationChance;
            q.DryIncomeFactor = p.DryIncomeFactor; q.RootCrowdFactor = p.RootCrowdFactor; q.WindForceOnObject = p.WindForceOnObject;
            q.StabilityMultiplier = p.StabilityMultiplier; q.WindStabilityFactor = p.WindStabilityFactor;
            return q;
        }
    }
}